using GoldBox.Characters;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Module.Sotsb;
using GoldBox.Data.Pod;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>
/// Pools of Darkness for the shell (docs/re/pod-explore.md section 5): its module (<c>--module DIR</c>, or a game folder
/// imported into the module cache as <c>pod-…</c>), its saves in <c>saves/pod/</c>, and what its rules ask of the Client
/// (the sound unit, the roster, the vault files, the slot menus). The player and the screens are the shell's
/// (<see cref="ClientPlayer"/>, <see cref="ExploreScreen"/>); only the view window's art is its own
/// (<see cref="PodViewWindow"/>).
/// </summary>
public sealed class PodModule
{
    /// <summary>The module cache folder prefix of a PoD game folder's import.</summary>
    public const string CachePrefix = "pod-";

    internal static string CachePath(string gameDir, string cacheRoot) =>
        Path.Combine(cacheRoot, CachePrefix + PorModuleCache.Key(gameDir));
    /// <summary>Written in the cached module after the Amiga art import ends (<see cref="Open"/>).</summary>
    public const string AmigaArtDone = ".amiga-art.done";

    public IGameContent Content { get; }
    public string ModuleDirectory { get; }
    public PodHooks Hooks { get; } = new();

    /// <summary>The game's own flow for a new game (introduction, title, start menu, ending), or null: straight to the map.</summary>
    public Func<PodGame, PodGameFlow>? Flow { get; set; }

    /// <summary>PoD's recalculations (the game folder's program), handed to each new game; null without the folder.</summary>
    public PodRecalc? Recalc { get; set; }

    /// <summary>The art setting (Original DOS / Best / Amiga) the view and the fights draw PoD's blocks in: read at each
    /// block's first load (<see cref="PodAmigaArtBlocks"/>; Best is DOS for PoD, pod-amiga-art.md section 4).</summary>
    public Func<PorArtChoice> ArtChoice { get; set; } = () => PorArtChoice.Dos;

    /// <summary>The blocks in the chosen variant (set by <see cref="Attach"/> for a module).</summary>
    public PodAmigaArtBlocks? Art { get; private set; }

    /// <summary>The VGA view (null: the module has no view tables).</summary>
    public IVgaView? View { get; private set; }

    /// <summary>PoD's sound unit (DS:92A8 and the song state) on the Client's output; Ctrl-S toggles it.</summary>
    public GoldBox.Core.Sound.PodSoundUnit? Sound { get; private set; }

    /// <summary>The Dark Queen's sound, which stands in the place of <see cref="Sound"/>.</summary>
    public DqkClientSound? DqkSound { get; private set; }

    /// <summary><see cref="Attach"/> has run.</summary>
    public bool Attached => Sound is not null || DqkSound is not null;

    /// <summary>PoD Amiga v1.0's sound in the module (<c>audio/amiga/pod-sound.json</c>, docs/re/sound.md section 12), or
    /// null: the Client's Amiga device plays it (<see cref="Audio.ClientAudio.OpenPod"/>).</summary>
    public (GoldBox.Core.Sound.CotabAmigaSoundImage Samples, GoldBox.Core.Sound.SotsbMxImage Music)? AmigaSound
        => (Content as GameModule)?.PodAmigaSound();

    /// <summary>PoD's roster beside the saves (null: no saves folder); it keeps every character.</summary>
    public IPodRoster? Roster { get; private set; }

    /// <summary>Where Dark Queen's Add and Load find Death Knights' characters (set before <see cref="Attach"/>; null: nowhere, and for Pools).</summary>
    public DqkDeathKnights? DeathKnights { get; set; }

    private ScreenPalette? _palette;
    private GameModule? Dqk => Content is GameModule m && m.Game == GameProfiles.Dqk ? m : null;

    internal PodModule(IGameContent content, string moduleDir)
    {
        Content = content;
        ModuleDirectory = moduleDir;
    }

    /// <summary>
    /// The PoD run this start asks for, or null: a PoD module (<c>--module</c>) or a PoD game
    /// folder (<paramref name="gameDir"/>, imported once per build into <paramref name="cacheRoot"/>). With
    /// <paramref name="amigaDir"/> (PoD Amiga v1.0's unpacked disks) the cached module also gets the Amiga sound
    /// (<c>audio/amiga/pod-sound.json</c>, <see cref="PodAmigaSoundImport"/>) and the Amiga art (<c>art/amiga</c>,
    /// <see cref="PodAmigaArtImport"/>) when it lacks them; a <c>--module</c> is
    /// read as it is.
    /// </summary>
    /// <param name="warn">Called with each problem an import of this run found (missing files).</param>
    public static PodModule? Open(ClientOptions options, string? gameDir, string cacheRoot, string? amigaDir = null, Action<string>? warn = null)
    {
        string? moduleDir = options.ModuleDirectory;
        if (moduleDir is null)
        {
            if (string.IsNullOrWhiteSpace(gameDir) || !Directory.Exists(gameDir)
                || GameDetector.Detect(gameDir).Game != GameProfiles.Pod)
                return null;
            moduleDir = CachePath(gameDir, cacheRoot);
            if (!File.Exists(Path.Combine(moduleDir, ModuleManifest.FileName)))
            {
                var temp = Path.Combine(cacheRoot, $".pod-import-{Guid.NewGuid():N}");
                Directory.CreateDirectory(cacheRoot);
                foreach (var warning in PodImporter.Import(gameDir, temp).Warnings)
                {
                    Console.Error.WriteLine($"{gameDir}: {warning}");
                    warn?.Invoke(warning);
                }
                Directory.Move(temp, moduleDir);
            }
            if (amigaDir is not null && !File.Exists(Path.Combine(moduleDir,
                    SotsbAmigaSoundDocument.PodRelativePath.Replace('/', Path.DirectorySeparatorChar))))
            {
                try
                {
                    PodAmigaSoundImport.Import(amigaDir, moduleDir);
                    Console.Error.WriteLine($"Amiga sound: {SotsbAmigaSoundDocument.PodRelativePath} from {amigaDir}");
                }
                catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException
                                           or GoldBox.Data.Dax.DaxFormatException)
                {
                    Console.Error.WriteLine($"Amiga sound not imported ({e.Message}): DOS sound only");
                }
            }
            // The Amiga art (art/amiga, PodAmigaArtImport) the same way: drawn when the art setting asks for it. The
            // marker is written last, so an import cut off part way is done again.
            var artDone = Path.Combine(moduleDir, AmigaArtDone);
            if (amigaDir is not null && !File.Exists(artDone))
            {
                try
                {
                    var art = PodAmigaArtImport.Import(amigaDir, moduleDir);
                    File.WriteAllText(artDone, $"{art.Pictures}\n");
                    Console.Error.WriteLine($"Amiga art: {art.Pictures} pictures from {amigaDir}");
                }
                catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException
                                           or GoldBox.Data.Dax.DaxFormatException)
                {
                    Console.Error.WriteLine($"Amiga art not imported ({e.Message}): DOS art only");
                }
            }
        }
        // A folder that is no module, or another game's: not PoD's, so the start goes on to the other games' module check
        // and its message.
        GameModule content;
        try
        {
            content = GameModule.OpenContent(moduleDir);
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or FormatException or IOException or InvalidDataException
                                   or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            return null;
        }
        return content.Game == GameProfiles.Pod ? new PodModule(content, moduleDir) : null;
    }

    // ---- Saves -----------------------------------------------------------------------------------------------------

    private static string Saves(string savesRoot, IGameContent content) => ModuleShell.Of(content.Game).SavesFolder(savesRoot);
    private static string SecretSaves(string savesRoot) => ModuleShell.Of(GameProfiles.Sotsb).SavesFolder(savesRoot);

    /// <summary>Silver Blades' roster in the Client (<c>saves/sotsb/characters</c>): Add &gt; Secret's folder DS:92D4.</summary>
    public static string SotsbRosterFolder(string savesRoot) => Path.Combine(SecretSaves(savesRoot), "characters");

    /// <summary>
    /// The save of slot <paramref name="slot"/> (or a file path): the player's own in <c>saves/pod/</c> (an extra slot's or an
    /// autosave's in its folder there, <see cref="SaveBook.PathIn"/>), else the module's shipped one; null when there is none
    /// (a new game then).
    /// </summary>
    public string? SavePath(string? slot, string savesRoot)
    {
        if (slot is null)
            return null;
        if (File.Exists(slot))
            return slot;
        char letter = slot.Length == 1 && SaveBook.IsAutosave(slot[0]) ? slot[0] : ClientOptions.SlotOf(slot);
        var own = SaveBook.PathIn(Saves(savesRoot, Content), letter);
        if (File.Exists(own))
            return own;
        if (!SaveBook.IsOriginalSlot(letter))
            return null;
        var shipped = Content.SaveFolder is { } f ? Path.Combine(f, PorEngineSave.FileName(letter)) : null;
        return shipped is not null && File.Exists(shipped) ? shipped : null;
    }

    /// <summary>Writes <paramref name="game"/>'s save for slot <paramref name="letter"/> into <c>saves/pod/</c>, the player's
    /// sections with it; returns the path.</summary>
    public static string WriteSave(PodGame game, char letter, string savesRoot)
    {
        Directory.CreateDirectory(Saves(savesRoot, game.Content));
        var path = Path.Combine(Saves(savesRoot, game.Content), PorEngineSave.FileName(letter));
        var save = game.Save(letter);
        ModuleJson.Write(path, game.Qol?.Attach(save) ?? save);
        return path;
    }

    /// <summary>The camp's, the start menu's and the adventure menu's Save: the save list while it is on, else PoD's slot menu
    /// A..J (PoD <c>tpov_006e:2989</c>), then the writer; a failed write shows DS:2059 and writes nothing.</summary>
    private static void Save(PodGame g, string savesRoot)
    {
        var player = g.Player as ClientPlayer;
        char? Menu() => PodSaveMenus.SaveSlot(g);
        if ((player is null ? Menu() : player.PickSaveSlot(Menu)) is not { } slot)
            return;
        try
        {
            var path = player is { Saves: not null } ? player.SaveModule(g, slot, g.Memory.GameMode == 0 ? "menu" : "camp")
                : WriteSave(g, slot, savesRoot);
            Console.Error.WriteLine($"PoD save {slot}: {path}");
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException)
        {
            g.Player.Print(g.Content.ModuleTexts()?.GetValueOrDefault("PodSave.DiskFull") ?? "can't save.  disk is full.", true);
            g.Player.WaitKey();
        }
    }

    /// <summary>One of this module's own saves to load: the save list while it is on, else PoD's slot menu; null: given up.</summary>
    private char? PickOwnSave(PodGame g, string savesRoot)
    {
        char? Menu() => PodSaveMenus.LoadPools(g, l => SavePath(l.ToString(), savesRoot) is not null);
        return g.Player is ClientPlayer player ? player.PickLoadSlot(Menu) : Menu();
    }

    /// <summary>
    /// Load &gt; Secret's slot <paramref name="letter"/> (PoD <c>tpov_006e:203e</c>, DS:AE83 = 0: <c>savgam?.dat</c> in the
    /// SotSB directory DS:92D4): the Client's own SotSB save (<c>saves/sotsb/x.json</c>, its original files rebuilt by
    /// <see cref="SotsbEngineSave.ToOriginalFiles"/>), else <c>SAVGAMx.DAT</c> in SotSB's game
    /// folder (<paramref name="sotsbGameDir"/>, the library's) with the members' files beside it; null when neither is there.
    /// </summary>
    public static (byte[] Savgam, Func<string, byte[]?> Read, EngineSaveDocument? Doc)? SecretSave(char letter, string savesRoot, string? sotsbGameDir,
        IReadOnlyList<string>? moduleSaves = null)
    {
        // the player's own save, then the imported SotSB modules' saves (their game folders' saved games, written at
        // import: AddRosters.ModuleSaves, newest first), as SotSB's Load in the Client resolves a slot (s211 lane G)
        foreach (var folder in (IEnumerable<string>)[SecretSaves(savesRoot), .. moduleSaves ?? []])
        {
            var path = Path.Combine(folder, PorEngineSave.FileName(letter));
            if (!File.Exists(path))
                continue;
            try
            {
                var doc = PorEngineSave.Read(path);
                if (SotsbEngineSave.IsSotsb(doc))
                {
                    var files = SotsbEngineSave.ToOriginalFiles(doc, letter);
                    return (files[0].Bytes, PodSecretLoad.Reader(files), doc); // doc: its hitPoints (wide HP)
                }
            }
            catch (Exception x) when (x is IOException or FormatException or System.Text.Json.JsonException or UnauthorizedAccessException)
            {
                // not a SotSB save the Client can read: the next folder's
            }
        }
        if (sotsbGameDir is null || !Directory.Exists(sotsbGameDir))
            return null;
        var read = PodSecretLoad.FolderReader(sotsbGameDir);
        return read(SotsbSaveGame.FileName(letter)) is { Length: SotsbSaveGame.Size } dat ? (dat, read, null) : null;
    }

    /// <summary>
    /// Add &gt; Secret's saved-game rows (the shell's, <see cref="PodStartFiles.SecretSaves"/>): for each slot A..J the save
    /// <see cref="SecretSave"/> finds, the members PoD's Load &gt; Secret would read (the stems after the member count, each
    /// <c>stem.SAV</c> of SotSB's 0x1B7 bytes with its <c>.STF</c> / <c>.SFX</c>), less NPCs (byte 0xFF above 0x7F, as the
    /// scan) and the names in the party; the note says the slot. One save per letter, the player's own first.
    /// </summary>
    public static List<PodAddCharacter> SecretSaveMembers(string savesRoot, string? sotsbGameDir, IReadOnlyList<string>? moduleSaves,
        IEnumerable<string> partyNames)
    {
        var party = partyNames.Select(n => n.TrimEnd()).ToHashSet(StringComparer.Ordinal);
        var list = new List<PodAddCharacter>();
        for (char slot = 'A'; slot <= 'J'; slot++)
        {
            if (SecretSave(slot, savesRoot, sotsbGameDir, moduleSaves) is not { } save)
                continue;
            foreach (var stem in new SotsbSaveGame(save.Savgam).PartyFileStems)
            {
                if (save.Read(stem + SotsbSaveGame.RecordExtension) is not { Length: 0x1B7 } who
                    || who[SotsbAddSources.NpcByte(SotsbAddSources.Mode.Secret)] > 0x7F)
                    continue;
                var name = System.Text.Encoding.Latin1.GetString(who, 1, Math.Min((int)who[0], 15)).TrimEnd();
                if (party.Contains(name))
                    continue;
                list.Add(new PodAddCharacter(name, "from saved game " + slot, 0, who,
                    save.Read(stem + SotsbSaveGame.ItemExtension) ?? [], save.Read(stem + SotsbSaveGame.EffectExtension) ?? [],
                    SavedHitPoints.Of(save.Doc, name)));
            }
        }
        return list;
    }

    /// <summary>
    /// PoD <c>tpov_006e:203e</c>(0), the start menu's Load Saved Game: "load from where?" and the slot menu
    /// (<see cref="PodSaveMenus.LoadSlot"/>) over the slots that have a save: Pools the Client's PoD saves
    /// (<see cref="SavePath"/>, the reader <see cref="PodGame.LoadSave"/>), Secret Silver Blades' saves
    /// (<see cref="SecretSave"/>, the party import <see cref="PodSecretLoad"/>).
    /// </summary>
    public void LoadSaved(PodGame g, string savesRoot, string? sotsbGameDir, IReadOnlyList<string>? sotsbModuleSaves = null)
    {
        if (g.IsDqk)
        {
            // Her Load (0x35FE7): her own saves, or a Death Knights party into a new game
            if (PodSaveMenus.LoadSlot(g, (source, letter) => source == PodSaveMenus.Pools ? SavePath(letter.ToString(), savesRoot) is not null
                    : DeathKnights?.Party(letter) is not null, () => PickOwnSave(g, savesRoot), ["Dark Queen", "Death Knights", "Exit"]) is not { } from)
                return;
            if (from.Source == PodSaveMenus.Secret)
            {
                if (DeathKnights?.Party(from.Letter) is { } party)
                    DqkCharacterLoad.LoadParty(g, party);
            }
            else
                LoadOwn(g, from.Letter, savesRoot);
            return;
        }
        if (PodSaveMenus.LoadSlot(g, (source, letter) => source == PodSaveMenus.Pools
                ? SavePath(letter.ToString(), savesRoot) is not null
                : SecretSave(letter, savesRoot, sotsbGameDir, sotsbModuleSaves) is not null, () => PickOwnSave(g, savesRoot)) is not { } pick)
            return;
        if (pick.Source == PodSaveMenus.Secret)
        {
            if (SecretSave(pick.Letter, savesRoot, sotsbGameDir, sotsbModuleSaves) is { } secret)
                PodSecretLoad.Load(g, secret.Savgam, secret.Read, secret.Doc);
        }
        else
            LoadOwn(g, pick.Letter, savesRoot);
    }

    private void LoadOwn(PodGame g, char letter, string savesRoot)
    {
        if (SavePath(letter.ToString(), savesRoot) is { } path)
            try
            {
                g.LoadSave(path);
            }
            catch (Exception x) when (x is IOException or FormatException or System.Text.Json.JsonException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"load {path}: {x.Message}"); // not a save this game can read: the start menu goes on
                g.Player.Print($"Save {letter} could not be loaded.", true);
                g.Player.WaitKey();
            }
    }

    // ---- The game --------------------------------------------------------------------------------------------------

    /// <summary>A new <see cref="PodGame"/> with the save loaded (when given).</summary>
    public PodGame NewGame(IPodPlayer player, uint seed, string? savePath)
    {
        var game = new PodGame(Content, player, seed, Hooks);
        game.UseRecalc(Recalc);
        if (DqkSound is { } sound)
            sound.Ground = () => game.Memory.PodGlobals[Core.Sound.DqkSoundUnit.StepCell - 1]; // the globals begin with cell 1
        game.Qol = (player as ClientPlayer)?.Qol;
        game.KeepTrainingExperience = () => PartyQol.KeepTrainingExperience;
        if (savePath is not null)
            game.LoadSave(savePath);
        return game;
    }

    /// <summary>Sets what PoD's flows ask of the Client: the sound, the save and load menus, the roster, the vault, the view.
    /// A hook already set stays.</summary>
    public void Attach(ScreenPalette? palette, string? savesRoot = null, Audio.ClientAudio? audio = null,
        string? gameDir = null, string? sotsbGameDir = null, CharacterLibrary? library = null,
        IReadOnlyList<string>? sotsbModuleSaves = null)
    {
        _palette = palette;
        bool dqk = Content.Game == GameProfiles.Dqk;
        if (dqk)
            (DqkSound = new DqkClientSound(audio, ModuleDirectory)).Attach(Hooks);
        else
            PodHostScreens.AttachSound(Hooks, Sound = new PodClientSound(audio, ModuleDirectory).Unit());
        IPodRoster? roster = savesRoot is null ? null : dqk ? new DqkRosterFolder(Path.Combine(Saves(savesRoot, Content), "characters"))
            : new PodRosterFolder(Saves(savesRoot, Content), SotsbRosterFolder(savesRoot));
        Roster = roster;
        Action<PodGame>? save = savesRoot is null ? null : g => Save(g, savesRoot);
        PodHostScreens.Attach(Hooks, save);
        if (savesRoot is not null)
            // The camp's LOAD: a slot of this module's saves; the running game ends and the screen opens the loaded one.
            Hooks.CampLoad ??= g => PickOwnSave(g, savesRoot) is { } slot ? throw new HallLoadException(slot) : false;
        // SHOP's stock tables live in GAME.EXE (not in the module yet): known when the game folder is PoD's.
        var program = gameDir is not null && Directory.Exists(gameDir) ? PodProgram.Open(gameDir) : null;
        Recalc ??= program is not null ? PodProgram.RecalcFor(gameDir!) : null;
        PodHostScreens.AttachTown(Hooks, program);
        if (dqk)
            PodHostScreens.AttachDqk(Hooks, Content.ModuleSpellNames());
        if (program is null)
            PodHostScreens.AttachItemWords(Content.ModuleTexts()); // the item names without the game folder
        if (savesRoot is not null)
        {
            // The start menu and the ending: slot Z (engine save "z") for PROGRAM 1's restart.
            var files = new PodStartFiles(roster!, Load: g => LoadSaved(g, savesRoot, sotsbGameDir, sotsbModuleSaves), Save: save)
            {
                DeathKnights = DeathKnights is { } dkk ? dkk.Characters : null,
                SecretSaves = names => SecretSaveMembers(savesRoot, sotsbGameDir, sotsbModuleSaves, names),
                Manager = library is null ? null : dqk ? names => DqkDeathKnights.Manager(library, names) : names => [.. new AddRosters { Library = library }
                    .Manager(PodCharacterCodec.FormatId, SotsbCharacterCodec.FormatId, "from Secret", names)
                    .Select(c => new PodAddCharacter(c.Name, c.Note, (byte)(c.Format == PodCharacterCodec.FormatId ? 1 : 0),
                        c.Native.Record, [.. c.Native.Items.SelectMany(i => i)], [.. c.Native.Effects.SelectMany(e => e)], c.WideHp))],
            };
            Flow ??= g => new PodGameFlow(g, files, program)
            {
                SaveSlotZ = game => WriteSave(game, 'Z', savesRoot),
                EraseSlotZ = path => File.Delete(path),
            };
        }
        if (Content is GameModule module)
        {
            if (module.Game == GameProfiles.Dqk)
            {
                View = DqkClientView.Open(module, palette);
                return;
            }
            // The choice is taken once: blocks already drawn and new ones never mix the two variants (no live toggle).
            var chosen = ArtChoice();
            Art = new PodAmigaArtBlocks(module, () => chosen);
            if (chosen == PorArtChoice.Amiga && !Directory.Exists(Path.Combine(module.Origin, "art", PodAmigaArtImport.Variant)))
                Console.Error.WriteLine("no Amiga art in the module (start with --amiga DIR): DOS art");
            View = PodClientView.Open(module, palette, Art.Block, Art.IsAmiga);
        }
    }

    /// <summary>The Client's words and names for PoD's texts: the module's.</summary>
    public static ClientResources Resources(IGameContent content)
    {
        var keyed = FightTexts(content.ModuleTexts());
        Func<int, string?> word = keyed is null ? _ => null
            : w => keyed.TryGetValue(Data.Cotab.CotabTextCatalog.ItemWordKey + w, out var t) ? t : w is >= 1 and <= 255 ? "" : null;
        var spells = content.ModuleSpellNames();
        Func<int, string?> Names(string key) => k => keyed?.GetValueOrDefault(key + k);
        return new ClientResources
        {
            // the info panels' words and the next level (PoD's hall's test on the module's tables)
            Race = Names(Data.Cotab.CotabTextCatalog.RaceKey),
            ClassName = Names(Data.Cotab.CotabTextCatalog.ClassKey),
            StatusName = Names(Data.Cotab.CotabTextCatalog.StatusKey),
            NextLevelOf = PodProgram.TrainingFor(content) is { } training ? c => NextLevel.OfPod(c, training) : null,
            Texts = keyed is null ? new() : new(keyed),
            CombatTexts = new CombatText(keyed),
            ItemWord = word,
            PodItemNames = true, // PoD's item naming tpov_00ec:0484 (PodItemNames, pod_names_oracle.py)
            ItemTypes = content.ItemTypes(), // the Items page's DETAILS, SORT ITEMS and WEAPON SETS marks (step 18d)
            SpellName = id => spells is { } sn && id >= 1 && id <= sn.Count && sn[id - 1] is { Length: > 0 } nm ? nm : null,
            LevelName = l => LevelHeading(keyed, l),
        };
    }

    /// <summary>A spell list's level heading: the module's text (Pools), else our words (a Dark Queen module holds none); level 0 is
    /// the spells of a cleric's deity (0x41D6E in her program).</summary>
    public static string? LevelHeading(IReadOnlyDictionary<string, string>? keyed, int level) =>
        keyed?.GetValueOrDefault(Data.Cotab.CotabTextCatalog.SpellLevelKey + level.ToString(System.Globalization.CultureInfo.InvariantCulture))
        ?? level switch
        {
            0 => "Special",
            1 => "1st Level",
            2 => "2nd Level",
            3 => "3rd Level",
            <= 9 and > 3 => $"{level}th Level",
            _ => null,
        };

    /// <summary>The module's texts with PoD's aim line in the fight's own keys (its program has the whole menu in one text).</summary>
    public static IReadOnlyDictionary<string, string>? FightTexts(IReadOnlyDictionary<string, string>? keyed)
    {
        if (keyed is null)
            return null;
        var t = new Dictionary<string, string>(keyed);
        if (CombatChooser.PodWords(keyed.GetValueOrDefault("PodCombat.AimMenu"), 6) is { } w)
        {
            t["CombatMsg.AimNextPrevManual"] = string.Join(' ', w[..3]);
            t["CombatMsg.Target"] = w[3];
            t["CombatMsg.AimCenterExit"] = string.Join(' ', w[4..]);
        }
        if (keyed.TryGetValue("PodCombat.AimPrompt", out var prompt))
            t["CombatMsg.AimPrompt"] = prompt;
        if (keyed.TryGetValue("PodCombat.WalkPrompt", out var walk))
            t["CombatMsg.UseCursorKeys"] = walk;
        return t;
    }

    /// <summary>A script text's colour from global byte 0x38 (PoD <c>root:4c88</c>'s callers): 0 and above 15 are the usual green.</summary>
    internal static byte ScriptColour(byte globalByte38) => globalByte38 is 0 or > 15 ? TextWindow.ScriptColour : globalByte38;

    /// <summary>A player for this module's game (<paramref name="game"/>: the running one, set once it is built).</summary>
    public ClientPlayer NewPlayer(ScriptRunner runner, Func<PodGame?> game, MenuHighlight highlight)
    {
        var resources = Resources(Content);
        var player = new ClientPlayer(runner, () => game()!.Memory)
        {
            Resources = resources,
            MenuHighlight = highlight,
            Features = GoldBox.Data.Module.ModuleFeatures.Of(Content), // the manifest's features block (step 18c)
            ScriptTextColour = () => ScriptColour(game()!.Memory.PodGlobals[0x38]),
            Movies = id => Dqk is { } m ? id == "ending" ? DqkEndingMovie.Open(m, _palette, ViewColours, DqkSound) : null
                : VaceMovie.Open(ModuleDirectory, id, _palette, ViewColours, Sound),
            TitlePages = intro => Dqk is { } m ? new DqkTitleMovie(m, _palette, ViewColours)
                : new TitlePagesMovie(ModuleDirectory, intro, _palette, ViewColours),
        };
        player.Chooser.Text = resources.CombatTexts;
        player.Chooser.SpellName = resources.SpellName;
        player.Chooser.PodSpeedWords = CombatChooser.PodWords(Content.ModuleTexts()?.GetValueOrDefault("PodCamp.Speed"), 3);
        player.Chooser.PodYesNo = true;
        player.InstallPaging();
        return player;

        void ViewColours()
        {
            if (View is { } v)
                _palette?.LoadVga(v.Colours);
        }
    }

    /// <summary>The info panels' effect labels for this module (process-wide, so only the Client's Program calls it).</summary>
    public void UseEffectLabels() => EffectLabels.Use(EffectLabelTable());

    internal Dictionary<byte, (string Name, EffectKind Kind, bool Resist)> EffectLabelTable() => Content.Game == GameProfiles.Dqk
        ? EffectLabels.DqkTable()
        : EffectLabels.PodTable(Content is GameModule m ? PorRulesTables.Read(m.Modules)?.Spells?.Spells : null, Content.ModuleSpellNames());

    /// <summary>The engine's save features on <paramref name="player"/>, as every game has them: the save book (the SAVES
    /// options), the autosaves and the journal. Before its game is made (<see cref="NewGame"/> hands a save's sections
    /// back).</summary>
    public void Features(ClientPlayer player, Func<IGameSession?> game, ClientSettings settings, string savesRoot)
    {
        player.Saves = new SaveBook(settings, Saves(savesRoot, Content))
        {
            OriginalSlot = l => SavePath(l.ToString(), savesRoot),
            ModuleArea = Content is GameModule m ? m.AreaDocument : null,
        };
        player.Saves.Register(player.Qol);
        player.Autosaves = new Autosave(settings);
        player.FightStarting = player.Autosaves.FightStarting;
        player.Journal.Follow(game, player.Qol);
    }

    /// <summary>
    /// The shell's explore screen on <paramref name="game"/>, its fights on the same combat screen as every module's, and the
    /// game started on the logic thread: its own flow (<see cref="Flow"/>), else the map at once.
    /// </summary>
    public ExploreScreen NewScreen(PodGame game, ClientPlayer player, ScriptRunner runner, IScreenHost host, TextFont font,
        MenuHighlight highlight, Func<ExploreScreenParts>? parts = null)
    {
        var art = CombatArt.Pod(game, (name, id) => Art?.Block(name, id) ?? (Content is GameModule m ? m.ArtData(name, id) : null),
            View is { } v ? v.LoadIconColours : null, Art is { } a ? a.IsAmiga : null);
        var flow = Flow?.Invoke(game);
        var p = parts?.Invoke() ?? new ExploreScreenParts();
        if (Hooks.Save is { } save)
            player.ModuleSave = () => save(game);
        var pages = PartyMenuFlow.PagesOnly(runner.Ask, player.Resources, highlight);
        // the Items page every game's Items uses, on the same overlay (its marks: ClientPlayer.ItemsListPage, step 18d)
        player.ItemsPage = (c, words, row, name) => pages.ItemsPage(c, words, row, name);
        var screen = new ExploreScreen(game, player, runner, host, null, new PodViewWindow(game, player, View, font), art, highlight)
        {
            // creation's, Modify's and the icon editor's pages: the party menu screen over this one
            PartyPages = () => new PartyMenuScreen(pages, runner, host, font, player.Resources, null, _ => throw new NotSupportedException("pages only"))
            {
                Combat = art, Overlay = true, OptionGroups = p.OptionGroups, Sound = p.Sound, MainMenu = p.MainMenu,
            },
            AfterAdventure = flow is null ? () => false : flow.AreaLoopEnded,
            PartyTools = p.PartyTools,
            OptionGroups = p.OptionGroups,
            Sound = p.Sound,
            MainMenu = p.MainMenu,
            LoadSave = p.LoadSave,
            Info = p.Info,
            PartyWatch = p.PartyWatch,
            Automap = p.Automap,
            AutomapOn = p.AutomapOn,
            Journal = p.Journal,
            ShareCoins = p.ShareCoins,
            DebugMonitor = p.DebugMonitor,
            DebugMonitorOn = p.DebugMonitorOn,
        };
        PodHostScreens.Chooser = player.Chooser;
        PodHostScreens.RunFight = fight => player.RunFight(fight, FightPlacement.PodDungeonArena(fight.Memory));
        PodHostScreens.AiKey = screen.Combat.TakeAiKey; // the AI turn's key check tpov_0062:10d1
        PodHostScreens.FightPage = up => player.PageOverFight = up;
        PodOutsideEffects.Attach(game, player.Chooser.Text);
        runner.Start(() =>
        {
            if (flow is { } f)
                f.Enter();
            else
                game.Begin();
        });
        return screen;
    }
}

/// <summary>The Client's own parts on a module's explore screen (its menus and pages outside the adventure).</summary>
public sealed record ExploreScreenParts
{
    public Func<IScreenHost, IScreen?>? PartyTools { get; init; }
    public IReadOnlyList<OptionGroup>? OptionGroups { get; init; }
    public Audio.SoundSetting? Sound { get; init; }
    public Action? MainMenu { get; init; }
    public Func<char, IScreen?>? LoadSave { get; init; }
    public InfoPanels? Info { get; init; }
    public Action<GoldBox.Core.Ecl.EclParty?, bool>? PartyWatch { get; init; }
    public Func<IScreen?>? Automap { get; init; }
    public Func<bool>? AutomapOn { get; init; }
    public Func<IScreen?>? Journal { get; init; }
    public Func<IScreen?>? ShareCoins { get; init; }
    public Func<IScreen?>? DebugMonitor { get; init; }
    public Func<bool>? DebugMonitorOn { get; init; }
}
