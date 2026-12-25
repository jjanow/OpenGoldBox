using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Dax;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Patches;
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
    /// play (<see cref="Playable"/>: PoR's, Curse's, SotSB's, PoD's, CoK's, Death Knights' and the Dark Queen's) is refused. False opens any known profile's module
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
        // An add-on that names no game plays its base's (the first module in the dependsOn chain that names one).
        Game = GameProfiles.ById(modules.Chain.Select(m => m.Manifest.Game).FirstOrDefault(g => g is not null))
            ?? GameProfiles.Por;
        Features = ModuleFeatures.Resolve(modules.Chain.Select(m => m.Manifest));
    }

    /// <summary>The 1992 features the module allows, its <c>dependsOn</c> chain applied (<see cref="ModuleFeatures.Resolve"/>).</summary>
    public ModuleFeatures Features { get; }

    /// <summary>
    /// The handler sets the game host plays: PoR's, Curse's since its host loads a save into play
    /// (<c>PorGame.FromCotabSave</c>; how far each Curse routine is ported: docs/re/cotab-routine-ledger.md, Curse St), and
    /// SotSB's since its G6 checks closed (s157: <c>PorGame.FromSotsbSave</c>, <c>SotsbNewGame</c>, the fight, town, camp
    /// and start menu; PLAN step 2), and PoD's since its G6 ledger closed (s185: no game routine P or U,
    /// docs/re/pod-routine-ledger.md; the Client hosts it through <c>PodModule</c>; PLAN step 3), and
    /// CoK's since its own closed (s227: docs/re/cok-routine-ledger.md; PLAN step 4), and Death Knights' since its own
    /// closed (s232: docs/re/dkk-routine-ledger.md; PLAN step 5), and the Dark Queen's (s239; her gate:
    /// docs/re/dqk-g9-gate.md, docs/re/dqk-routine-ledger.md; the Client hosts her through <c>DqkModule</c>; PLAN step 6),
    /// and Gateway's (s244; docs/re/gtsf-g9-gate.md, docs/re/gtsf-routine-ledger.md; the Client hosts it through <c>GtsfModule</c>; step 7).
    /// </summary>
    public static bool Playable(EclProfile profile) =>
        profile.Handlers is EclHandlerSet.Por13 or EclHandlerSet.Cotab or EclHandlerSet.Sotsb or EclHandlerSet.Pod
            or EclHandlerSet.Cok or EclHandlerSet.Dkk or EclHandlerSet.Dqk;

    /// <summary>A module the game host plays (<see cref="Playable"/>; <see cref="EclProfileNotRunnableException"/> otherwise).</summary>
    public static GameModule Open(string moduleRoot, IEnumerable<string>? searchFolders = null) =>
        new(ModuleResolver.Open(moduleRoot, searchFolders));

    /// <summary>Any known game's module as content (scripts, maps, records, art), whether or not the host can play it.</summary>
    public static GameModule OpenContent(string moduleRoot, IEnumerable<string>? searchFolders = null) =>
        new(ModuleResolver.Open(moduleRoot, searchFolders), playable: false);

    /// <summary>As <see cref="Open"/>, the game's own scripts and maps without the repairs of <see cref="ScriptPatches"/>
    /// (to compare a run with the original files).</summary>
    public static GameModule OpenUnrepaired(string moduleRoot) => new(ModuleResolver.Open(moduleRoot, null)) { _repair = false };

    private bool _repair = true;

    private IEnumerable<ScriptPatch> Repairs(PatchTarget target, int block) =>
        _repair ? ScriptPatches.For(Game.Id, target, block) : [];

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

    /// <summary>The script as the DAX block the VM loads (prefix + bytecode) with the repairs that fit it
    /// (<see cref="ScriptPatches"/>), or null (none, or not on this disk).</summary>
    public byte[]? LoadBlock(int disk, int script) =>
        OriginalBlock(disk, script) is { } b
            ? ScriptPatches.Apply(Repairs(PatchTarget.Script, script), b, VmProfile.ScriptPrefix, VmProfile.ScriptBase, VmProfile.ScriptAreaSize)
            : null;

    /// <summary>As <see cref="LoadBlock"/>, the game's own bytes (the round trip compares these).</summary>
    public byte[]? OriginalBlock(int disk, int script) =>
        Script(script) is { } s && DiskMatches(ResourceKind.Script, s.Sidecar.Meta, disk) ? PorModuleCodec.ScriptBlock(s.Ecl, s.Sidecar) : null;

    public void RepairSavedScript(int script, Span<byte> area) =>
        ScriptPatches.ApplyToArea(Repairs(PatchTarget.Script, script), area, VmProfile.ScriptBase);

    public int? ScriptDisk(int script) => Script(script) is { } s ? s.Sidecar.Meta?.Disk ?? 0 : null;

    // ---- maps ------------------------------------------------------------------------------------------------------

    /// <summary>Map <paramref name="id"/> with the repairs that fit it (<see cref="ScriptPatches"/>), or null.</summary>
    public MapDocument? MapDocument(int id)
    {
        if (!_maps.TryGetValue(id, out var m))
        {
            m = OriginalMapDocument(id);
            if (m is not null && Repairs(PatchTarget.Map, id).ToList() is { Count: > 0 } patches)
            {
                var block = PorModuleCodec.GeoBlock(m);
                var repaired = ScriptPatches.Apply(patches, block, 0, 0, block.Length);
                if (!ReferenceEquals(repaired, block))
                    m = m with
                    {
                        Layers = PorModuleCodec.MapFromPlanes(repaired, block.Length - 4 * m.Width * m.Height, m.Width, m.Height,
                            m.Meta?.Disk ?? 0, m.Source ?? new SourceRef { Container = "", Block = id }).Layers,
                    };
            }
            _maps[id] = m;
        }
        return m;
    }

    /// <summary>As <see cref="MapDocument"/>, the game's own map.</summary>
    public MapDocument? OriginalMapDocument(int id) =>
        Modules.Find(ResourceKey.Map(id), ".json") is { } f ? ModuleJson.Read<MapDocument>(f.Path) : null;

    public AreaMap? LoadMap(int disk, int id)
    {
        if (MapDocument(id) is not { } m || !DiskMatches(ResourceKind.Map, m.Meta, disk))
            return null;
        // Dark Queen's maps have their own size and one-bit barriers; every other program reads 16 × 16.
        if (Game == GameProfiles.Dqk)
            return new AreaMap(PorModuleCodec.MapPlanes(m), m.Width, m.Height, id)
            {
                OneBitBarriers = true, Header = m.Raw?.Header ?? [],
            };
        return m is { Width: AreaMap.Size, Height: AreaMap.Size } ? new AreaMap(PorModuleCodec.MapPlanes(m), id)
            : throw new FormatException($"map {id} is {m.Width} × {m.Height}: {Game.Title}'s maps are 16 × 16");
    }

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
                _itemsFile = Game == GameProfiles.Gtsf ? [.. d.Header ?? [0, 0], .. PorModuleCodec.ItemTable(d)] : PorModuleCodec.ItemsFile(d);
        }
        if (_itemsFile is not { Length: > 2 } f)
            return null;
        // PoD's ITEMS and DQK's ITEMS.DAT have no header (2048 bytes, type 0 at offset 0: tpov_0079:0837 reads it whole into DS:94D6)
        var table = Game == GameProfiles.Pod || Game == GameProfiles.Dqk ? new BaseItemTable(f) : BaseItemTable.FromItemsFile(f);
        return Game == GameProfiles.Sotsb ? table.WithSotsbTypes() : // SotSB's arrow, bolt and scroll types
            Game == GameProfiles.Pod || Game == GameProfiles.Dqk ? table.WithPodTypes() :
            Game == GameProfiles.Cok || Game == GameProfiles.Dkk ? table.WithCokTypes() : table; // PoD's: SotSB's and the second bolt type 0x4A
    }

    // ---- program tables and texts ------------------------------------------------------------------------------------

    private PorProgramData? _program;
    private bool _programRead;

    private PorRulesSet? _rules;

    /// <summary>
    /// The decoded rules files (<c>rules/*.json</c>) of a game read without <c>rules/program.json</c> (Curse, SotSB, CoK), or
    /// null for the others (theirs are laid over the program's data segment in <see cref="Program"/>). CoK's are read for
    /// its random item maker (<c>rules/randomItems.json</c>: the table and the scroll spell lists); its fight kit reads
    /// its own (<see cref="Cok.CokFight.Kit(GameModule)"/>), so every other caller gates on Curse or SotSB.
    /// </summary>
    public PorRulesSet? RulesTables() =>
        Game.CurseProgram || Game == GameProfiles.Sotsb || Game == GameProfiles.Cok || Game == GameProfiles.Dkk
            ? _rules ??= PorRulesTables.Read(Modules) : null;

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

    /// <summary>
    /// The 3D view's tables: <c>rules/program.json</c>'s, else <c>rules/view.json</c> (a game whose other program
    /// tables are not located: Curse), else null.
    /// </summary>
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

    private GoldBox.Core.Sound.CokMusicImage? _cokMusic;
    private bool _cokMusicRead;

    /// <summary><c>audio/dos/cokSound.json</c> with its driver and song files (CoK's title music, docs/re/sound.md section
    /// 13), or null: a module without them, or with a damaged one, plays no title music.</summary>
    public GoldBox.Core.Sound.CokMusicImage? CokMusic()
    {
        if (!_cokMusicRead)
        {
            _cokMusicRead = true;
            try
            {
                if (Modules.File(Cok.CokSoundDocument.RelativePath) is { } p)
                    _cokMusic = Cok.CokSound.MusicFrom(ModuleJson.Read<Cok.CokSoundDocument>(p),
                        rel => Modules.File(rel) is { } f ? File.ReadAllBytes(f) : null);
            }
            catch (Exception e) when (e is IOException or FormatException or InvalidDataException or UnauthorizedAccessException
                                          or System.Text.Json.JsonException)
            {
                _cokMusic = null;
            }
        }
        return _cokMusic;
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

    /// <summary><c>audio/amiga/cotab-sound.json</c> (Curse's Amiga sound, docs/re/sound.md section 8, or Gateway's, section 17), or null.</summary>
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

    private (GoldBox.Core.Sound.CotabAmigaSoundImage, GoldBox.Core.Sound.SotsbMxImage)? _podAmigaSound;
    private bool _podAmigaSoundRead;

    /// <summary><c>audio/amiga/pod-sound.json</c> (PoD Amiga v1.0's sound in SotSB's shape, docs/re/sound.md section 12;
    /// <c>PodAmigaSoundImport</c>), or null.</summary>
    public (GoldBox.Core.Sound.CotabAmigaSoundImage Samples, GoldBox.Core.Sound.SotsbMxImage Music)? PodAmigaSound()
    {
        if (!_podAmigaSoundRead)
        {
            _podAmigaSoundRead = true;
            if (Modules.File(SotsbAmigaSoundDocument.PodRelativePath) is { } p)
                _podAmigaSound = ModuleJson.Read<SotsbAmigaSoundDocument>(p).ToImages();
        }
        return _podAmigaSound;
    }

    private GoldBox.Core.Sound.CokAmigaSoundImage? _cokAmigaSound;
    private bool _cokAmigaSoundRead;

    /// <summary><c>audio/amiga/cok-sound.json</c> (Champions Amiga v1.0's sound, docs/re/sound.md section 14;
    /// <c>CokAmigaSoundImport</c>), or null.</summary>
    public GoldBox.Core.Sound.CokAmigaSoundImage? CokAmigaSound()
    {
        if (!_cokAmigaSoundRead)
        {
            _cokAmigaSoundRead = true;
            if (Modules.File(Cok.CokAmigaSoundDocument.RelativePath) is { } p)
                _cokAmigaSound = ModuleJson.Read<Cok.CokAmigaSoundDocument>(p).ToImage();
        }
        return _cokAmigaSound;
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

    /// <summary>The sidecar of a DOS art block (its see-through colour, colour cycles, frame places), or null.</summary>
    public ArtDocument? ArtSidecar(string file, int id) => Art(file, id)?.Doc;

    public byte[]? ArtData(string file, int id) => Art(file, id) is { } a ? PorArtCodec.Block(a.Doc, a.Path) : null;

    /// <inheritdoc/>
    public byte[]? WallLayout(int disk, int id, PorArtChoice choice) =>
        AmigaChosen("8X8D", choice)
        && Modules.File(ArtDocument.PathOf(PorAmigaArt.Variant, "walldef", disk, id) + ".json") is { } p
        && ModuleJson.Read<ArtDocument>(p).Raw is { } record
            ? record : ArtData($"WALLDEF{disk}", id);

    private readonly Dictionary<(string, int, int), PorArtImage?> _amiga = [];

    /// <summary>
    /// The asset in the variant <paramref name="choice"/> picks (Best: <c>module.json</c> <c>art.defaults</c> per
    /// category), falling back to DOS. Amiga art has no disk digit: bank 0 serves every DOS bank (section 10).
    /// </summary>
    public PorArtImage? Art(string file, int id, PorArtChoice choice)
    {
        file = file.ToUpperInvariant();
        var (container, bank) = ArtDocument.SplitName(file);
        bool amiga = AmigaChosen(container, choice);
        if (amiga && (AmigaArt(container, bank, id) ?? (bank != 0 ? AmigaArt(container, 0, id) : null)) is { } a)
            return a;
        return Picture(file, id) is { } f ? PorArtImage.Dos(f) : null;
    }

    /// <summary>
    /// Whether <paramref name="choice"/> asks for the Amiga variant of <paramref name="container"/>'s art: Amiga always,
    /// Best when <c>module.json</c> <c>art.defaults</c> names it for the container's category (a missing default is DOS).
    /// </summary>
    public bool AmigaChosen(string container, PorArtChoice choice) => choice switch
    {
        PorArtChoice.Amiga => true,
        PorArtChoice.Best => ArtCategory(container) is { } c
            && Modules.Main.Manifest.Art?.Defaults.GetValueOrDefault(c) == PorAmigaArt.Variant,
        _ => false,
    };

    /// <summary>The art category of a container in this game (<c>art.defaults</c>' keys), or null.</summary>
    private string? ArtCategory(string container) =>
        Game == GameProfiles.Pod ? Pod.PodAmigaArtImport.Category(container)
        : Game == GameProfiles.Cotab ? Cotab.CotabAmigaArtImport.Category(container)
        : Game == GameProfiles.Sotsb ? Cotab.CotabAmigaArtImport.Category(container, Cotab.CotabAmigaArtImport.Sotsb)
        : Game == GameProfiles.Cok ? Cok.CokAmigaArtImport.Category(container)
        : Game == GameProfiles.Dkk ? Dkk.DkkAmigaArtImport.Category(container)
        : Game == GameProfiles.Gtsf ? Gtsf.GtsfAmigaArtImport.Category(container)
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

    private Dictionary<int, string>? _mapPlaces;

    /// <summary>
    /// The place map <paramref name="map"/> shows, for a map looked at without its script running (the automap's pages and
    /// exports): the one name of the areas that list the map (<c>mapNames</c>, else <c>name</c>), with "MAP n" after it
    /// when another map has the same name. Null: no name, or areas of different names share the map.
    /// </summary>
    public string? MapPlace(int map)
    {
        if (_mapPlaces is null)
        {
            var names = Modules.Chain.Select(m => Path.Combine(m.Root, "areas")).Where(Directory.Exists)
                .SelectMany(d => Directory.EnumerateFiles(d, "*.json")).Select(f => Path.GetFileNameWithoutExtension(f))
                .Where(s => int.TryParse(s, out _)).Select(int.Parse).Distinct().Select(AreaDocument).OfType<AreaDocument>()
                .SelectMany(a => a.Maps.Select(m => (Map: m, Name: MapNameIn(a, m))))
                .Where(p => p.Name is not null).GroupBy(p => p.Map, p => p.Name!)
                .Where(g => g.Distinct().Count() == 1).ToDictionary(g => g.Key, g => g.First());
            var shared = names.Values.GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
            _mapPlaces = names.ToDictionary(p => p.Key, p => shared.Contains(p.Value) ? $"{p.Value} MAP {p.Key}" : p.Value);
        }
        return _mapPlaces.GetValueOrDefault(map);
    }

    private static string? MapNameIn(AreaDocument a, int map) =>
        a.MapNames?.GetValueOrDefault(map) is { Length: > 0 } n ? n : Module.AreaDocument.PlaceName(a.Name);

    /// <summary>The area's <c>overland.column</c> (null for a script with no area document or no overland).</summary>
    public int? OverlandColumn(int script) => AreaDocument(script)?.Overland?.Column;

    /// <summary>The area's <c>noWrapOffMap</c> (false for a script with no area document).</summary>
    public bool NoWrapOffMap(int script) => AreaDocument(script)?.NoWrapOffMap ?? false;

    // ---- saves -----------------------------------------------------------------------------------------------------

    /// <summary>The module's <c>saves/</c> folder (the shipped saves as engine saves <c>x.json</c>, section 15), or null.</summary>
    public string? SaveFolder =>
        Path.Combine(Modules.Main.Root, "saves") is var d && Directory.Exists(d) ? d : null;
}
