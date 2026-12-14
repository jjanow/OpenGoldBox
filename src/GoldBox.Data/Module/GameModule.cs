using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Dax;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Data.Module;

/// <summary>
/// A module opened as Pool of Radiance content names no VM profile (<c>vm</c>), itself or through a dependency. A
/// module without <c>vm</c> runs no ECL (docs/module-format.md section 4: event-only modules); PoR's areas are ECL scripts.
/// </summary>
public sealed class ModuleHasNoVmException(string moduleId)
    : Exception($"module \"{moduleId}\" names no VM profile (\"vm\" in module.json, or in a module it depends on): " +
                $"Pool of Radiance content runs ECL scripts and needs one (this engine has: {string.Join(", ", EclProfiles.Names)})")
{
    public string ModuleId { get; } = moduleId;
}

/// <summary>
/// A game's content read from an imported module (plus its dependencies, <see cref="ModuleResolver"/>): PoR's, Curse's
/// (its <see cref="Game"/> and VM profile say which; named <c>PorModule</c> until s139).
/// Lookups bank by disk the kinds the VM profile names (<see cref="EclProfile.BankedKinds"/>; <c>ecl-por-1.3</c>:
/// monsters and placed treasure; a monster's item and effect lists are reached through its document's keys, which
/// carry their bank), and bank 0 the rest (docs/module-format.md section 2, section 16).
/// <para>
/// For the kinds in the profile's <see cref="EclProfile.DiskCheckedKinds"/> (<c>ecl-por-1.3</c>: scripts and maps), the
/// disk a resource was imported from (<c>meta.disk</c>) is checked against the disk the program would read, and a
/// mismatch answers null: the program opens <c>ECL&lt;disk&gt;</c> / <c>GEO&lt;disk&gt;</c> of the current disk and fails
/// when the block is not there, and the module must fail the same way. A resource without <c>meta.disk</c> (a
/// hand-made module) is found on any disk.
/// </para>
/// </summary>
public sealed class GameModule : IGameContent
{
    public ModuleResolver Modules { get; }

    public string Origin => Modules.Main.Root;

    private readonly Dictionary<int, (byte[] Ecl, ScriptSidecar Sidecar)?> _scripts = [];
    private readonly Dictionary<int, MapDocument?> _maps = [];
    private readonly Dictionary<ResourceKey, RecordListDocument?> _lists = [];
    private readonly Dictionary<ResourceKey, MonsterDocument?> _monsters = [];
    private byte[]? _itemsFile;
    private bool _itemTypesRead;

    /// <summary>The profile the module's <c>vm</c> names (<see cref="ModuleResolver.Vm"/>: its own, else a dependency's).</summary>
    public EclProfile VmProfile { get; }

    /// <summary>
    /// The game the module plays by: its manifest's <c>game</c> (<see cref="GameProfiles.ById"/>; none = PoR, as every
    /// module written before s84). An id the engine does not know reads as PoR's.
    /// </summary>
    public GameProfile Game { get; }

    /// <param name="modules">The module and its dependencies.</param>
    /// <param name="playable">True for the game host (the Client, saves): a profile whose handler set the host does not
    /// play (<see cref="Playable"/>: PoR's, Curse's, SotSB's and PoD's) is refused. False opens any known profile's module
    /// as content only (the headless VM, the importer's check).</param>
    /// <exception cref="UnknownEclProfileException">The manifest names a VM profile the engine does not have.</exception>
    /// <exception cref="ModuleHasNoVmException">No module in the chain names a <c>vm</c>: PoR content is ECL scripts.</exception>
    /// <exception cref="EclProfileNotRunnableException">With <paramref name="playable"/>: the host does not play the
    /// profile.</exception>
    public GameModule(ModuleResolver modules, bool playable = true)
    {
        Modules = modules;
        VmProfile = EclProfiles.ForVm(modules.Vm) ?? throw new ModuleHasNoVmException(modules.Main.Manifest.Id);
        if (playable && !Playable(VmProfile))
            throw new EclProfileNotRunnableException(VmProfile);
        Game = GameProfiles.ById(modules.Main.Manifest.Game) ?? GameProfiles.Por;
    }

    /// <summary>
    /// The handler sets the game host plays: PoR's, Curse's since its host loads a save into play
    /// (<c>PorGame.FromCotabSave</c>; how far each Curse routine is ported: docs/re/cotab-routine-ledger.md, Curse St), and
    /// SotSB's since its G6 checks closed (s157: <c>PorGame.FromSotsbSave</c>, <c>SotsbNewGame</c>, the fight, town, camp
    /// and start menu; PLAN step 2), and PoD's since its G6 ledger closed (s185: no game routine P or U,
    /// docs/re/pod-routine-ledger.md; the Client hosts it through <c>PodClient</c>; PLAN step 3).
    /// </summary>
    public static bool Playable(EclProfile profile) =>
        profile.Handlers is EclHandlerSet.Por13 or EclHandlerSet.Cotab or EclHandlerSet.Sotsb or EclHandlerSet.Pod;

    /// <summary>A module the game host plays (<see cref="Playable"/>; <see cref="EclProfileNotRunnableException"/> otherwise).</summary>
    public static GameModule Open(string moduleRoot, IEnumerable<string>? searchFolders = null) =>
        new(ModuleResolver.Open(moduleRoot, searchFolders));

    /// <summary>Any known game's module as content (scripts, maps, records, art), whether or not the host can play it.</summary>
    public static GameModule OpenContent(string moduleRoot, IEnumerable<string>? searchFolders = null) =>
        new(ModuleResolver.Open(moduleRoot, searchFolders), playable: false);

    /// <summary>
    /// The bank a lookup of <paramref name="kind"/> uses on disk <paramref name="disk"/>: the disk when the VM profile
    /// banks the kind (<see cref="EclProfile.BankedKinds"/>), else 0 (docs/module-format.md section 2, section 5.1).
    /// </summary>
    private int Bank(ResourceKind kind, int disk) => VmProfile.BankedKinds.Contains(ResourceKey.KindName(kind)) ? disk : 0;

    /// <summary>
    /// True when a resource of <paramref name="kind"/> imported from disk <c>meta.disk</c> may be read on
    /// <paramref name="disk"/>: always, unless the profile checks the kind's disk (<see cref="EclProfile.DiskCheckedKinds"/>);
    /// then a resource without <c>meta.disk</c> (a hand-made module) is found on any disk.
    /// </summary>
    private bool DiskMatches(ResourceKind kind, ResourceMeta? meta, int disk) =>
        !VmProfile.DiskCheckedKinds.Contains(ResourceKey.KindName(kind)) || meta?.Disk is not { } d || d == disk;

    // ---- scripts ---------------------------------------------------------------------------------------------------

    private (byte[] Ecl, ScriptSidecar Sidecar)? Script(int id)
    {
        if (!_scripts.TryGetValue(id, out var s))
        {
            var key = ResourceKey.Script(id);
            if (Modules.Find(key, ".ecl") is { } ecl)
            {
                // The sidecar comes from the same module as the bytecode.
                var side = ecl.Module.Find(key, ".json") is { } sp ? ModuleJson.Read<ScriptSidecar>(sp) : new ScriptSidecar();
                s = (File.ReadAllBytes(ecl.Path), side);
            }
            _scripts[id] = s;
        }
        return s;
    }

    /// <summary>The script as the DAX block the VM loads (prefix + bytecode), or null (none, or not on this disk).</summary>
    public byte[]? LoadBlock(int disk, int script) =>
        Script(script) is { } s && DiskMatches(ResourceKind.Script, s.Sidecar.Meta, disk) ? PorModuleCodec.ScriptBlock(s.Ecl, s.Sidecar) : null;

    public int? ScriptDisk(int script) => Script(script) is { } s ? s.Sidecar.Meta?.Disk ?? 0 : null;

    // ---- maps ------------------------------------------------------------------------------------------------------

    public MapDocument? MapDocument(int id)
    {
        if (!_maps.TryGetValue(id, out var m))
        {
            m = Modules.Find(ResourceKey.Map(id), ".json") is { } f ? ModuleJson.Read<MapDocument>(f.Path) : null;
            _maps[id] = m;
        }
        return m;
    }

    public AreaMap? LoadMap(int disk, int id) =>
        MapDocument(id) is { } m && DiskMatches(ResourceKind.Map, m.Meta, disk) ? new AreaMap(PorModuleCodec.MapPlanes(m), id) : null;

    public int? MapDisk(int id) => MapDocument(id) is { } m ? m.Meta?.Disk ?? 0 : null;

    // ---- records ---------------------------------------------------------------------------------------------------

    public RecordListDocument? RecordList(ResourceKey key)
    {
        if (!_lists.TryGetValue(key, out var d))
        {
            d = Modules.Find(key, ".json") is { } f ? ModuleJson.Read<RecordListDocument>(f.Path) : null;
            _lists[key] = d;
        }
        return d;
    }

    public MonsterDocument? MonsterDocument(int disk, int id)
    {
        var key = ResourceKey.Monster(Bank(ResourceKind.Monster, disk), id);
        if (!_monsters.TryGetValue(key, out var d))
        {
            d = Modules.Find(key, ".json") is { } f ? ModuleJson.Read<MonsterDocument>(f.Path) : null;
            _monsters[key] = d;
        }
        return d;
    }

    public MonsterData? Monster(int disk, int id)
    {
        if (MonsterDocument(disk, id) is not { } m)
            return null;
        List<byte[]> List(KeyRef? k) => k is not null && RecordList(k.ToKey()) is { } l ? PorModuleCodec.Records(l) : [];
        return new MonsterData([.. m.Raw], List(m.Items), List(m.Effects));
    }

    public IReadOnlyList<byte[]>? TreasureList(int disk, int id) =>
        RecordList(ResourceKey.TreasureList(Bank(ResourceKind.TreasureList, disk), id)) is { } l ? PorModuleCodec.Records(l) : null;

    public ItemTypesDocument? ItemTypesDocument() =>
        Modules.File(Module.ItemTypesDocument.RelativePath) is { } p ? ModuleJson.Read<ItemTypesDocument>(p) : null;

    /// <summary><c>records/itemTypes.json</c>'s <c>classBits</c> by class 0..7, or null unless all eight are there.</summary>
    public IReadOnlyList<int>? ItemClassBits() =>
        ItemTypesDocument()?.ClassBits is { Classes: { Count: 8 } c } && c.Select(x => x.Class).Order().SequenceEqual(Enumerable.Range(0, 8))
            ? [.. c.OrderBy(x => x.Class).Select(x => x.Bit)] : null;

    /// <summary>A fresh table on each call (the table is mutable), as the folder source reads the file each time.</summary>
    public BaseItemTable? ItemTypes()
    {
        if (!_itemTypesRead)
        {
            _itemTypesRead = true;
            if (ItemTypesDocument() is { } d)
                _itemsFile = PorModuleCodec.ItemsFile(d);
        }
        if (_itemsFile is not { Length: > 2 } f)
            return null;
        // PoD's ITEMS has no header (2048 bytes, type 0 at offset 0: tpov_0079:0837 reads it whole into DS:94D6)
        var table = Game == GameProfiles.Pod ? new BaseItemTable(f) : BaseItemTable.FromItemsFile(f);
        return Game == GameProfiles.Sotsb ? table.WithSotsbTypes() : // SotSB's arrow, bolt and scroll types
            Game == GameProfiles.Pod ? table.WithPodTypes() : table; // PoD's: SotSB's and the second bolt type 0x4A
    }

    // ---- program tables and texts ------------------------------------------------------------------------------------

    private PorProgramData? _program;
    private bool _programRead;

    private PorRulesSet? _rules;

    /// <summary>
    /// The decoded rules files (<c>rules/*.json</c>) of a game read without <c>rules/program.json</c> (Curse, SotSB), or null
    /// for the others (theirs are laid over the program's data segment in <see cref="Program"/>).
    /// </summary>
    public PorRulesSet? RulesTables() =>
        Game == GameProfiles.Cotab || Game == GameProfiles.Sotsb ? _rules ??= PorRulesTables.Read(Modules) : null;

    /// <summary><c>rules/program.json</c> with <c>text/en.json</c>, or null when the module has no program rules.</summary>
    public PorProgramData? Program()
    {
        if (!_programRead)
        {
            _programRead = true;
            if (Modules.File(ProgramRulesDocument.RelativePath) is { } rp)
            {
                var r = ModuleJson.Read<ProgramRulesDocument>(rp);
                var t = Modules.File(TextDocument.RelativePath) is { } tp ? ModuleJson.Read<TextDocument>(tp) : new TextDocument();
                // The decoded rules files (rules/spells.json …), when present, are laid over the raw data segment.
                var (ds, offsets) = PorRulesTables.Load(Modules, r.DataSegment, r.Offsets);
                _program = new PorProgramData
                {
                    Ds = ds,
                    Offsets = offsets,
                    GnomeDefenseNames = r.GnomeDefenseNames,
                    View = r.View?.ToTables(),
                    Texts = t.Strings,
                    SpellNames = t.SpellNames,
                    PagePrompt = t.PagePrompt,
                    Overland = Modules.File(OverlandDocument.RelativePath) is { } op
                        ? PorModuleCodec.Overland(ModuleJson.Read<OverlandDocument>(op)) : null,
                };
            }
        }
        return _program;
    }

    private IReadOnlyDictionary<string, string>? _texts;

    /// <summary><c>text/en.json</c>'s strings (with or without <c>rules/program.json</c>), or null without the file.</summary>
    public IReadOnlyDictionary<string, string>? ModuleTexts() =>
        _texts ??= Modules.File(TextDocument.RelativePath) is { } tp ? ModuleJson.Read<TextDocument>(tp).Strings : null;

    /// <summary><c>text/en.json</c>'s page prompt (with or without <c>rules/program.json</c>), or null.</summary>
    public string? ModulePagePrompt() =>
        Program()?.PagePrompt ?? (Modules.File(TextDocument.RelativePath) is { } tp ? ModuleJson.Read<TextDocument>(tp).PagePrompt : null);

    private IReadOnlyList<string>? _spellNames;

    /// <summary><c>text/en.json</c>'s spell names (with or without <c>rules/program.json</c>), or null.</summary>
    public IReadOnlyList<string>? ModuleSpellNames() =>
        _spellNames ??= Modules.File(TextDocument.RelativePath) is { } tp ? ModuleJson.Read<TextDocument>(tp).SpellNames : null;

    /// <summary>
    /// The 3D view's tables: <c>rules/program.json</c>'s, else <c>rules/view.json</c> (a game whose other program
    /// tables are not located: Curse), else null.
    /// </summary>
    private WindowFrameDocument? _windowFrame;
    private bool _windowFrameRead;

    /// <summary><c>rules/windowFrame.json</c> (Curse's stone frame tables), or null.</summary>
    public WindowFrameDocument? WindowFrame()
    {
        if (!_windowFrameRead)
        {
            _windowFrameRead = true;
            _windowFrame = Modules.File(WindowFrameDocument.RelativePath) is { } p
                ? ModuleJson.Read<WindowFrameDocument>(p) : null;
        }
        return _windowFrame;
    }

    private LineFrameDocument? _lineFrame;
    private bool _lineFrameRead;

    /// <summary><c>rules/lineFrame.json</c> (SotSB's frame symbols), or null.</summary>
    public LineFrameDocument? LineFrame()
    {
        if (!_lineFrameRead)
        {
            _lineFrameRead = true;
            _lineFrame = Modules.File(LineFrameDocument.RelativePath) is { } p ? ModuleJson.Read<LineFrameDocument>(p) : null;
        }
        return _lineFrame;
    }

    private OverlandPictureDocument? _overlandPicture;
    private bool _overlandPictureRead;

    /// <summary><c>rules/overlandPicture.json</c> (Curse's overland marker places), or null.</summary>
    public OverlandPictureDocument? OverlandPicture()
    {
        if (!_overlandPictureRead)
        {
            _overlandPictureRead = true;
            _overlandPicture = Modules.File(OverlandPictureDocument.RelativePath) is { } p
                ? ModuleJson.Read<OverlandPictureDocument>(p) : null;
        }
        return _overlandPicture;
    }

    public PorViewTables? ViewTables() =>
        Program()?.View ?? (Modules.File(ViewTablesDocument.RelativePath) is { } p ? ModuleJson.Read<ViewTablesDocument>(p).ToTables() : null);

    // ---- sound -----------------------------------------------------------------------------------------------------

    private PorSound? _sound;
    private bool _soundRead;

    /// <summary><c>audio/dos/pcsound.json</c> with its own cue words (Curse) or those in the program's data segment, or
    /// null.</summary>
    public PorSound? Sound()
    {
        if (!_soundRead)
        {
            _soundRead = true;
            if (Modules.File(PcSoundDocument.RelativePath) is { } sp)
            {
                var doc = ModuleJson.Read<PcSoundDocument>(sp);
                if (doc.CueWords is { Length: PorSound.CueCount } own)
                    _sound = new PorSound(doc.ToImage(), own, doc.CommandUnit());
                else if (doc.CueTable is { } at && Program() is { } prog && PorSound.CueWordsAt(prog.Ds, at) is { } words)
                    _sound = new PorSound(doc.ToImage(), words, doc.CommandUnit());
            }
        }
        return _sound;
    }

    private GoldBox.Core.Sound.SotsbMusicImage? _music;
    private bool _musicRead;

    /// <summary><c>audio/dos/music.json</c> (SotSB's title music, docs/re/sound.md section 9.5), or null.</summary>
    public GoldBox.Core.Sound.SotsbMusicImage? Music()
    {
        if (!_musicRead)
        {
            _musicRead = true;
            if (Modules.File(MusicDocument.RelativePath) is { } p)
                _music = ModuleJson.Read<MusicDocument>(p).ToImage();
        }
        return _music;
    }

    private GoldBox.Core.Sound.AmigaSoundImage? _amigaSound;
    private bool _amigaSoundRead;

    /// <summary><c>audio/amiga/sound.json</c> (the Amiga players' data), or null.</summary>
    public GoldBox.Core.Sound.AmigaSoundImage? AmigaSound()
    {
        if (!_amigaSoundRead)
        {
            _amigaSoundRead = true;
            if (Modules.File(AmigaSoundDocument.RelativePath) is { } p)
                _amigaSound = ModuleJson.Read<AmigaSoundDocument>(p).ToImage();
        }
        return _amigaSound;
    }

    private GoldBox.Core.Sound.CotabAmigaSoundImage? _cotabAmigaSound;
    private bool _cotabAmigaSoundRead;

    /// <summary><c>audio/amiga/cotab-sound.json</c> (Curse's Amiga sound, docs/re/sound.md section 8), or null.</summary>
    public GoldBox.Core.Sound.CotabAmigaSoundImage? CotabAmigaSound()
    {
        if (!_cotabAmigaSoundRead)
        {
            _cotabAmigaSoundRead = true;
            if (Modules.File(CotabAmigaSoundDocument.RelativePath) is { } p)
                _cotabAmigaSound = ModuleJson.Read<CotabAmigaSoundDocument>(p).ToImage();
        }
        return _cotabAmigaSound;
    }

    private (GoldBox.Core.Sound.CotabAmigaSoundImage, GoldBox.Core.Sound.SotsbMxImage)? _sotsbAmigaSound;
    private bool _sotsbAmigaSoundRead;

    /// <summary><c>audio/amiga/sotsb-sound.json</c> (SotSB's Amiga sound, docs/re/sound.md section 10), or null.</summary>
    public (GoldBox.Core.Sound.CotabAmigaSoundImage Samples, GoldBox.Core.Sound.SotsbMxImage Music)? SotsbAmigaSound()
    {
        if (!_sotsbAmigaSoundRead)
        {
            _sotsbAmigaSoundRead = true;
            if (Modules.File(SotsbAmigaSoundDocument.RelativePath) is { } p)
                _sotsbAmigaSound = ModuleJson.Read<SotsbAmigaSoundDocument>(p).ToImages();
        }
        return _sotsbAmigaSound;
    }

    // ---- art -------------------------------------------------------------------------------------------------------

    private GoldBox.Core.Explore.AmigaOverlandRecoveryTables? _amigaRecovery;
    private bool _amigaRecoveryRead;

    /// <summary><c>art/amiga/overland-recovery.json</c>'s tables, or null (no Amiga overlay, or not the routine's shape).</summary>
    public GoldBox.Core.Explore.AmigaOverlandRecoveryTables? AmigaOverlandRecovery()
    {
        if (!_amigaRecoveryRead)
        {
            _amigaRecoveryRead = true;
            if (Modules.File(AmigaOverlandRecoveryDocument.RelativePath) is { } p)
                _amigaRecovery = ModuleJson.Read<AmigaOverlandRecoveryDocument>(p).ToTables();
        }
        return _amigaRecovery;
    }

    private byte[]? _iconPairs;
    private bool _iconPairsRead;

    /// <summary><c>art/amiga/icon-colours.json</c>'s six pair bytes, or null (no Amiga overlay, or not six bytes).</summary>
    public byte[]? AmigaIconPairs()
    {
        if (!_iconPairsRead)
        {
            _iconPairsRead = true;
            if (Modules.File(AmigaIconColoursDocument.RelativePath) is { } p
                && ModuleJson.Read<AmigaIconColoursDocument>(p).Pairs is { Length: 6 } pairs && pairs.All(b => b is >= 0 and <= 255))
                _iconPairs = [.. pairs.Select(b => (byte)b)];
        }
        return _iconPairs;
    }

    private (byte[] Game, byte[] Fight)? _cotabPalettes;
    private bool _cotabPalettesRead;

    /// <summary><c>art/amiga/cotab-palettes.json</c> (Curse's Amiga game and fight palettes, EGA order), or null.</summary>
    public (byte[] Game, byte[] Fight)? CotabAmigaPalettes()
    {
        if (!_cotabPalettesRead)
        {
            _cotabPalettesRead = true;
            if (Modules.File(CotabAmigaPalettesDocument.RelativePath) is { } p
                && ModuleJson.Read<CotabAmigaPalettesDocument>(p) is { Game.Length: 48, Fight.Length: 48 } d
                && d.Game.Concat(d.Fight).All(b => b is >= 0 and <= 255))
                _cotabPalettes = ([.. d.Game.Select(b => (byte)b)], [.. d.Fight.Select(b => (byte)b)]);
        }
        return _cotabPalettes;
    }

    private int[]? _textPens, _textHighlight, _row24;
    private Dictionary<string, int>? _callPens;
    private Dictionary<string, string>? _amigaStrings;

    /// <summary><c>art/amiga/text-pens.json</c>'s call-site pens, or null.</summary>
    public IReadOnlyDictionary<string, int>? AmigaCallPens()
    {
        AmigaTextPens();
        return _callPens;
    }

    /// <summary><c>art/amiga/text-pens.json</c>'s Amiga wordings, or null.</summary>
    public IReadOnlyDictionary<string, string>? AmigaStrings()
    {
        AmigaTextPens();
        return _amigaStrings;
    }

    /// <summary><c>art/amiga/text-pens.json</c>'s row-24 colours (register, 12-bit colour pairs), or null.</summary>
    public int[]? AmigaRow24()
    {
        AmigaTextPens();
        return _row24;
    }
    private bool _textPensRead;

    /// <summary><c>art/amiga/text-pens.json</c>'s highlight (bar, text and pass-2 pen), or null.</summary>
    public int[]? AmigaTextHighlight()
    {
        AmigaTextPens();
        return _textHighlight;
    }

    private byte[]? _sotsbAmigaFont;
    private bool _sotsbAmigaFontRead;

    /// <summary><c>art/amiga/sotsb-font.json</c>'s 768 bytes (SotSB Amiga's <c>SECRET.FON</c>), or null.</summary>
    public byte[]? SotsbAmigaFont()
    {
        if (!_sotsbAmigaFontRead)
        {
            _sotsbAmigaFontRead = true;
            if (Modules.File(SotsbAmigaFontDocument.RelativePath) is { } p
                && ModuleJson.Read<SotsbAmigaFontDocument>(p) is { Rows: { Length: SotsbAmigaFontDocument.Size } rows }
                && rows.All(v => v is >= 0 and <= 255))
                _sotsbAmigaFont = [.. rows.Select(v => (byte)v)];
        }
        return _sotsbAmigaFont;
    }

    /// <summary><c>art/amiga/text-pens.json</c>'s 16 pens (registers 16–30, even), or null (no Amiga text font).</summary>
    public int[]? AmigaTextPens()
    {
        if (!_textPensRead)
        {
            _textPensRead = true;
            if (Modules.File(AmigaTextPensDocument.RelativePath) is { } p
                && ModuleJson.Read<AmigaTextPensDocument>(p) is { Pens: { Length: 16 } pens } doc && pens.All(v => v is >= 16 and < 31))
            {
                _textPens = pens;
                if (doc.Highlight is [>= 16 and < 32, >= 0 and < 16, >= 0 and < 16] lit)
                    _textHighlight = lit;
                if (doc.Row24 is { Length: > 0 } r && r.Length % 2 == 0
                    && r.Select((v, i) => i % 2 == 0 ? v is >= 0 and < 32 : v is >= 0 and <= 0xFFF).All(b => b))
                    _row24 = r;
                if (doc.CallPens is { Count: > 0 } cp && cp.Values.All(v => v is >= 0 and <= 30))
                    _callPens = cp;
                if (doc.Strings is { Count: > 0 } st)
                    _amigaStrings = st;
            }
        }
        return _textPens;
    }

    private readonly Dictionary<(string, int), (ArtDocument Doc, string Path)?> _art = [];

    private (ArtDocument Doc, string Path)? Art(string file, int id)
    {
        file = file.ToUpperInvariant();
        if (!_art.TryGetValue((file, id), out var a))
        {
            var (container, bank) = ArtDocument.SplitName(file);
            // Picture/ArtData are the DOS art (parity); the Amiga overlay is reached through Art(file, id, choice).
            a = Modules.File(ArtDocument.PathOf("dos", container, bank, id) + ".json") is { } p
                ? (ModuleJson.Read<ArtDocument>(p), p) : null;
            _art[(file, id)] = a;
        }
        return a;
    }

    public IReadOnlyList<DaxPicture>? Picture(string file, int id) =>
        Art(file, id) is { } a ? PorArtCodec.ReadFrames(a.Doc, a.Path) : null;

    public byte[]? ArtData(string file, int id) => Art(file, id) is { } a ? PorArtCodec.Block(a.Doc, a.Path) : null;

    private readonly Dictionary<(string, int, int), PorArtImage?> _amiga = [];

    /// <summary>
    /// The asset in the variant <paramref name="choice"/> picks (Best: <c>module.json</c> <c>art.defaults</c> per
    /// category), falling back to DOS. Amiga art has no disk digit: bank 0 serves every DOS bank (section 10).
    /// </summary>
    public PorArtImage? Art(string file, int id, PorArtChoice choice)
    {
        file = file.ToUpperInvariant();
        var (container, bank) = ArtDocument.SplitName(file);
        bool amiga = choice switch
        {
            PorArtChoice.Amiga => true,
            PorArtChoice.Best => ArtCategory(container) is { } c
                && Modules.Main.Manifest.Art?.Defaults.GetValueOrDefault(c) == PorAmigaArt.Variant,
            _ => false,
        };
        if (amiga && (AmigaArt(container, bank, id) ?? (bank != 0 ? AmigaArt(container, 0, id) : null)) is { } a)
            return a;
        return Picture(file, id) is { } f ? new PorArtImage("dos", f, IndexedPng.EgaPalette) : null;
    }

    /// <summary>The art category of a container in this game (<c>art.defaults</c>' keys), or null.</summary>
    private string? ArtCategory(string container) =>
        Game == GameProfiles.Cotab ? Cotab.CotabAmigaArtImport.Category(container)
        : Game == GameProfiles.Sotsb ? Cotab.CotabAmigaArtImport.Category(container, Cotab.CotabAmigaArtImport.Sotsb)
        : PorAmigaArt.Category(container);

    /// <summary>
    /// The Amiga document of <paramref name="container"/> bank <paramref name="bank"/> block <paramref name="id"/>: PoR's
    /// overlay is all bank 0 (it serves every DOS bank); Curse's has a bank where the DOS files differ (section 10).
    /// </summary>
    private PorArtImage? AmigaArt(string container, int bank, int id)
    {
        if (!_amiga.TryGetValue((container, bank, id), out var img))
        {
            img = null;
            if (Modules.File(ArtDocument.PathOf(PorAmigaArt.Variant, container, bank, id) + ".json") is { } p
                && ModuleJson.Read<ArtDocument>(p) is { Frames: { Count: > 0 } } doc
                && PorArtCodec.ReadFrames(doc, p) is { } frames)
            {
                var rel = p[..^".json".Length];
                int first = Enumerable.Range(0, doc.Frames.Count).FirstOrDefault(i => doc.Frames[i].Items > 0);
                var png = PorArtCodec.FramePath(rel, doc.Animation, first);
                var palette = File.Exists(png) ? IndexedPng.Palette(File.ReadAllBytes(png)) : null;
                img = new PorArtImage(PorAmigaArt.Variant, frames, palette ?? IndexedPng.EgaPalette,
                    doc.Layout == Cotab.CotabAmigaArtImport.DosLayout);
            }
            _amiga[(container, bank, id)] = img;
        }
        return img;
    }

    // ---- areas -----------------------------------------------------------------------------------------------------

    private readonly Dictionary<int, AreaDocument?> _areas = [];

    public AreaDocument? AreaDocument(int id)
    {
        if (!_areas.TryGetValue(id, out var a))
        {
            a = Modules.Find(ResourceKey.Area(id), ".json") is { } f ? ModuleJson.Read<AreaDocument>(f.Path) : null;
            _areas[id] = a;
        }
        return a;
    }

    /// <summary>The area's <c>overland.column</c> (null for a script with no area document or no overland).</summary>
    public int? OverlandColumn(int script) => AreaDocument(script)?.Overland?.Column;

    /// <summary>The area's <c>noWrapOffMap</c> (false for a script with no area document).</summary>
    public bool NoWrapOffMap(int script) => AreaDocument(script)?.NoWrapOffMap ?? false;

    // ---- saves -----------------------------------------------------------------------------------------------------

    /// <summary>The module's <c>saves/</c> folder (the shipped saves as engine saves <c>x.json</c>, section 15), or null.</summary>
    public string? SaveFolder =>
        Path.Combine(Modules.Main.Root, "saves") is var d && Directory.Exists(d) ? d : null;
}
