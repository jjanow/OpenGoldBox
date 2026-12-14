// The Client's start follows the program's main program (START 0x0006, read whole s51; docs/re/start-menu.md section 1):
// - the unit inits (START 0x0006–0x00F1): devices, memory and the configuration START 0x4354 (START 0x2E): the settings
//   and the controls screen here; the HeapError set-up 0x00B4 (START 0xF1) is not ported (no fixed heap);
// - the start-up 0xE600 (PorGame.NewGame / the module's start values);
// - its one branch: ParamStr(1) against the word at START CS:0000 (START 0x116; byte-equal to the hall's and Alt-X's
//   copies, GAME.OVR 0x16374): equal skips the introduction 0x06FB and the code wheel 0x0AA9, else both run; the code
//   wheel is not ported (copy protection), so the introduction goes straight to the party menu (the window below);
// - the party menu 0x19AE0 (PartyMenuFlow), whose Exit quits (0x19E25 → 0899:0000);
// - the view colours 0x2EA4C(11, 0, 7, 6) (START 0x138): never drawn, the loop's script init recomputes them
//   (BackdropRule);
// - the game loop 0x403E; when it returns (the party destroyed) 0899:0000 and Halt(0) (START 0x142, 0x14C): the window
//   closes, or the party menu when the AFTER DEFEAT option is on (off = the original).
using GoldBox.Data.Module;
using GoldBox.Client;
using GoldBox.Client.Audio;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;
using GoldBox.Data.Games;

ClientOptions options;
try
{
    options = ClientOptions.Parse(args);
}
catch (Exception e) when (e is ArgumentException or FormatException)
{
    Console.Error.WriteLine(e.Message);
    Console.Error.WriteLine(ClientOptions.Usage);
    return 2;
}

var settings = ClientSettings.Load();
// Settings from before s168 held one game folder and one Amiga folder: into the game library (backlog step 17).
if (settings.MigrateLibrary(GameLibraryScan.AmigaGame))
    settings.Save();
if (options.Stretch43 is not null
    || options.Art is not null || options.Sound is not null || options.ProgramWord is not null || options.AnimationSpeed is not null
    || options.AmigaAltKeys is not null || options.AmigaGridOffText is not null || options.RosterDeletes is not null
    || options.DebugTools is not null || options.EndingPagesWait is not null || options.KeyHints is not null)
{
    settings.KeyHints = options.KeyHints ?? settings.KeyHints;
    settings.EndingPagesWait = options.EndingPagesWait ?? settings.EndingPagesWait;
    settings.DebugTools = options.DebugTools ?? settings.DebugTools;
    settings.RosterDeletes = options.RosterDeletes ?? settings.RosterDeletes;
    settings.AmigaAltKeys = options.AmigaAltKeys ?? settings.AmigaAltKeys;
    settings.AmigaGridOffText = options.AmigaGridOffText ?? settings.AmigaGridOffText;
    if (options.AnimationSpeed is { } anim)
        settings.AnimationSpeedChoice = anim;
    if (options.ProgramWord is not null)
        settings.ProgramWord = options.ProgramWord.Length > 0 ? options.ProgramWord : null;
    if (options.Sound is not null)
        settings.Sound = options.Sound;
    if (options.Art is { } choice)
        settings.ArtChoice = choice;
    settings.Stretch43 = options.Stretch43 ?? settings.Stretch43;
    settings.Save();
}
// The game this run plays (backlog step 17): --game DIR (put in the library under the game it holds; the main menu
// starts the Client again this way), or the last game played for --last, --save, --area and --characters (the
// environment variable GOLDBOX_POR_DIR when the library has none). --module plays a module. Anything else: the main menu.
string? gameDir = null;
if (options.ModuleDirectory is null)
{
    string? playId = null;
    if (options.GameDirectory is { } given)
    {
        gameDir = Path.GetFullPath(given);
        if (Directory.Exists(gameDir) && GameDetector.Detect(gameDir).Game is { Importable: false } notYet && !options.Unplayable)
        {
            // A game the engine knows but cannot host yet (none since PoD, s185): refused, not taken as PoR's.
            Console.Error.WriteLine($"{gameDir} is {notYet.Title}: this version cannot play it yet");
            return 1;
        }
        // A game the Client cannot host yet is not recorded in the library.
        playId = Directory.Exists(gameDir) && GameDetector.Detect(gameDir).Game is { Importable: true } known ? known.Id : null;
        if (playId is not null)
            settings.Entry(playId).Folder = gameDir;
    }
    else if (options.Last || options.Save is not null || options.Area is not null || options.Characters)
    {
        playId = settings.LastGame is { } l && settings.Games.TryGetValue(l, out var le) && le.Folder is not null ? l
            : GameProfiles.All.FirstOrDefault(g => g.Importable && settings.ReadyFolder(g.Id) is not null)?.Id;
        gameDir = playId is not null ? settings.Games[playId].Folder : Environment.GetEnvironmentVariable("GOLDBOX_POR_DIR");
        if (playId is null && !string.IsNullOrWhiteSpace(gameDir) && Directory.Exists(gameDir))
        {
            if (GameDetector.Detect(gameDir).Game is { Importable: false } notYetEnv)
            {
                Console.Error.WriteLine($"{gameDir} is {notYetEnv.Title}: this version cannot play it yet");
                return 1;
            }
            playId = GameDetector.Detect(gameDir).Game?.Id;
        }
    }
    if (options.AmigaDirectory is { } amigaGiven)
    {
        var full = Path.GetFullPath(amigaGiven);
        if ((playId ?? GameLibraryScan.AmigaGame(full)) is { } aid)
            settings.Entry(aid).AmigaFolder = full;
    }
    if (playId is not null && gameDir is not null)
    {
        settings.CurrentGame = playId;
        settings.LastGame = playId;
        settings.Entry(playId).LastPlayed = DateTime.UtcNow;
    }
    if (options.GameDirectory is not null || options.AmigaDirectory is not null || playId is not null)
        settings.Save();
}
// No game named: the main menu (MainMenuScreen); nothing is loaded.
bool showMainMenu = options.ModuleDirectory is null && gameDir is null;
// Curse of the Azure Bonds' DOS folder is taken as Pool of Radiance's is: imported into the cache (PorModuleCache).
bool gameFolderIsCotab = options.ModuleDirectory is null && !string.IsNullOrWhiteSpace(gameDir) && Directory.Exists(gameDir)
    && PorModuleCache.IsCotab(gameDir);
// Secret of the Silver Blades' folder: imported into the cache as Curse's (PorModuleCache, sotsb-); playable since s157
// (GameModule.Playable). The folder also gives the
// recalculations their data segment (SotsbProgram.RecalcFor: a module does not carry it).
bool gameFolderIsSotsb = options.ModuleDirectory is null && !string.IsNullOrWhiteSpace(gameDir) && Directory.Exists(gameDir)
    && GoldBox.Data.Games.GameDetector.Detect(gameDir).Game == GoldBox.Data.Games.GameProfiles.Sotsb;
var startAmigaSetting = settings.CurrentAmigaDirectory; // the AMIGA FOLDER row says "(NEXT START)" once it is changed
var amigaDir = showMainMenu ? null : settings.CurrentAmigaDirectory ?? Environment.GetEnvironmentVariable("GOLDBOX_POR_AMIGA_DIR");
if (string.IsNullOrWhiteSpace(amigaDir) || !Directory.Exists(amigaDir))
{
    if (!string.IsNullOrWhiteSpace(amigaDir))
        Console.Error.WriteLine($"Amiga folder {amigaDir} not found: DOS art only");
    amigaDir = null;
}
else
{
    // The overlay is optional: a folder that is not the unpacked Amiga disks (no program or pic.dax; for Curse no
    // Amiga program "Curse" or ALWAYS.TLB) leaves DOS art.
    if (gameFolderIsSotsb)
    {
        // SotSB's Amiga disks (s160): the art overlay (docs/re/sotsb-amiga-art.md); no Amiga sound yet.
        if (SettingToggle.LooksLikeSotsbAmiga(amigaDir) is { } why)
        {
            Console.Error.WriteLine($"Amiga folder {amigaDir}: {why}: DOS art only");
            amigaDir = null;
        }
    }
    else if (gameFolderIsCotab)
    {
        if (SettingToggle.LooksLikeCotabAmiga(amigaDir) is { } why)
        {
            Console.Error.WriteLine($"Amiga folder {amigaDir}: {why}: DOS art only");
            amigaDir = null;
        }
    }
    else
    {
        try
        {
            PorAmigaArt.Locate(amigaDir);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"{e.Message}: DOS art only");
            amigaDir = null;
        }
    }
}
// A Curse folder given as the game folder (PLAN step 1 G9) is also the program data --cotab names (the character
// manager, Create / Modify / Train, the end game's pages), unless --cotab names another.
if (gameFolderIsCotab && options.ModuleDirectory is null && options.CotabDirectory is null)
    options = options with { CotabDirectory = gameDir };
var palette = new ScreenPalette();
var updates = GoldBox.Client.Updates.UpdateService.ForThisBuild();
// An update left the old files as *.update-old (a running program's files can be renamed, not deleted): remove them.
if (GoldBox.Client.Updates.AppVersion.IsRelease)
    GoldBox.Client.Updates.UpdateInstaller.CleanUp(GoldBox.Client.Updates.UpdateInstaller.InstallRoot(AppContext.BaseDirectory));
var launchCheck = settings.CheckUpdatesAtStart && GoldBox.Client.Updates.AppVersion.IsRelease
    ? Task.Run(() => updates.CheckAsync()) : null;
ClientArt? clientArt = null;

// Load the player's files before the window opens; any problem is shown in the window title and on stderr.
// The game logic runs on its own thread (ScriptRunner); the area entry (vector 4) already runs through it.
var runner = new ScriptRunner { AnimationSpeed = settings.AnimationSpeedChoice };
PorGame? game = null;
ClientPlayer? player = null;
ClientAudio? audio = null;
AutomapSession? automap = null; // QoL automap (lane B): its state in the engine save's qol section
// The debug tools (lane J, docs/debug-tools.md): read only with DEBUG TOOLS on.
var debug = new DebugSession(settings, runner, () => game, () => player?.FightView);
debug.Apply(settings.DebugTools);
var soundSetting = new SoundSetting(settings, device => { audio?.SetDevice(device); audio?.SetPodDevice(device); }, hasAmiga: () => audio?.HasAmigaEffects == true);
void PlayAmigaSong(int song)
{
    if (clientArt is { Choice: not PorArtChoice.Dos } || audio?.Device == ClientSoundDevice.Amiga)
        audio?.PlaySong(song);
}
// No --save and no --area: the party menu, the original's first screen (create, add, load, begin).
PartyMenuFlow? partyMenu = null;
// The program's one menu highlight cell DS:6B2B, shared by the party menu, the hall and the game's menus.
var sharedHighlight = new MenuHighlight();
bool startAtMenu = options.Area is null && options.Save is null;
bool isCotab = false;
// The game this run plays (ClientGame): PoR, Curse, or SotSB on Curse's path where its program is Curse's.
var gameKind = ClientGameKind.Por;
// The next Curse new game's start (tpov_0060:0054 at start-up; tpov_0060:06e5 after an area loop).
var cotabNext = GoldBox.Data.Por.CotabStartState.StartUp;
// The title menu (Play / Demo) before the next Curse start menu: START's main program shows it at start-up and after a
// demo run (root:017f, root:02d1), by its time-out; null: none.
TimeSpan? cotabTitle = GoldBox.Core.Game.CotabTitle.TimeOut(startUp: true, afterDemo: false);
IReadOnlyDictionary<string, string> cotabTexts = new Dictionary<string, string>();
// SotSB's title music (SOUND.DAX song 0, sound.md section 9.5), from the module; null: none.
GoldBox.Core.Sound.SotsbMusicImage? sotsbMusic = null;
SotsbMenuHooks? sotsbMenu = null; // SotSB's start menu hooks (its title time-out is set again after an area loop)
// The Amiga keys as SotSB's start menu takes them (its writer and Drop): the roster deletes of its save and load follow
// the same switch (the Amiga program's load and save delete no roster file, s170).
bool SotsbAmigaKeys() => sotsbMenu?.AmigaKeys() ?? AmigaView.On;
PorViewArt? menuContent = null;
GoldBox.Core.Explore.TextFont? podTextFont = null; // PoD's 8X8D0 font once a PoD game runs (PodScreenFor)
byte[]? amigaIconPairs = null; // the Amiga program's icon pair bytes, for the character manager's DOS ⇄ Amiga moves
PorProgramData? menuProgram = null;
GoldBox.Core.Game.BaseItemTable? menuItems = null;
string? problem = null;
Func<PartyMenuFlow>? makeFlow = null;
PartyMenuFlow? hallFlow = null;
// The start-up party menu's flow (or the one after a wipe) while that menu is in front; null in a game. The side panels
// read it: the party HUD shows this menu's party, not the destroyed game's (docs/info-panels.md).
PartyMenuFlow? menuFlow = null;
// A load in the game: the slot and the hook called with the loaded game before its entry runs.
Func<char, Action<PorGame>, PorGame>? loadSlot = null;
// Pools of Darkness (PLAN step 3; playable since s185): its own host and screen (PodClient, PodExploreScreen).
PodClient? pod = showMainMenu ? null : PodClient.Open(options, gameDir, ClientSettings.ModuleCacheFolder);
if (showMainMenu)
{
    // The main menu: no game loaded.
}
else if (pod is not null)
    gameKind = ClientGameKind.Pod;
else if (options.ModuleDirectory is null && (string.IsNullOrWhiteSpace(gameDir) || !Directory.Exists(gameDir)))
    problem = string.IsNullOrWhiteSpace(gameDir) ? "Game folder not set" : $"Game folder {gameDir} not found";
else
{
    try
    {
        // --module: an imported module (no game folder needed); otherwise the player's folder, imported into the cache
        // first, so every run plays through a module.
        string ImportGame()
        {
            if (amigaDir is null)
                return PorModuleCache.Ensure(gameDir!, ClientSettings.ModuleCacheFolder);
            try
            {
                return PorModuleCache.Ensure(gameDir!, ClientSettings.ModuleCacheFolder, amigaDir);
            }
            catch (Exception e) when (e is GoldBox.Data.Dax.DaxFormatException or FormatException or IOException)
            {
                // A broken or other Amiga version: play with the DOS art rather than not at all.
                Console.Error.WriteLine($"Amiga art not imported ({e.Message}): DOS art only");
                return PorModuleCache.Ensure(gameDir!, ClientSettings.ModuleCacheFolder);
            }
        }
        var moduleDir = options.ModuleDirectory ?? ImportGame();
        // --unplayable (developer): a module the host does not play yet opened as content, for smoke tests.
        IGameContent content = options.Unplayable ? GameModule.OpenContent(moduleDir) : GameModule.Open(moduleDir);
        Console.Error.WriteLine($"content: {content.Origin}");
        // Curse of the Azure Bonds (PLAN step 1, G6): its start menu tpov_00a7:01cc (PartyMenuFlow.Cotab), a save into
        // play on the game host (PorGame.FromCotabSave), an --area jump (PorGame.EnterCotab); its screens are PoR's
        // until G8.
        bool cotab = content.Game == GoldBox.Data.Games.GameProfiles.Cotab;
        isCotab = cotab;
        gameKind = ClientGame.Of(content.Game);
        // Secret of the Silver Blades (PLAN step 2 G6): Curse's path where its program is Curse's (curse below), its own
        // saves (PorGame.FromSotsbSave / SaveSotsb), its start menu (PartyMenuFlow.Sotsb), --area (PorGame.EnterSotsb).
        bool sotsb = gameKind == ClientGameKind.Sotsb;
        bool curse = ClientGame.CurseProgram(gameKind);
        // The player's own saves: each game's in a folder of its own, so a PoR save never loads into Curse or SotSB.
        string ownSaves = ClientGame.SavesFolder(gameKind, ClientSettings.SavesFolder);
        var art = PorViewArt.Load(content);
        menuContent = art;
        amigaIconPairs = content.AmigaIconPairs();
        Chrome.FrameSymbols = art.Symbols;
        Chrome.InverseLit = curse; // Curse's lit menu entry (tpov_0104:01e9); SotSB's tpov_016b:01d0 the same (read s173: the entry's range in 0 on the lit colour)
        if (sotsb)
            EffectLabels.UseSotsb(content.RulesTables()?.Spells?.Spells, content.ModuleSpellNames()); // SotSB's own ids
        else if (curse)
            EffectLabels.UseCotab(content.RulesTables()?.Spells?.Spells, content.ModuleSpellNames()); // the info panels' names
        else
            EffectLabels.UsePor();
        Chrome.CurseFrame = curse ? content.WindowFrame() : null; // Curse's stone frame (root:1330), else the braid
        Chrome.LineFrame = sotsb ? content.LineFrame() : null; // SotSB's frame symbols (root:19d0, root:1a90)
        // The art setting (Original DOS / Best / Amiga) applies before the area entry loads its wall sets.
        clientArt = new ClientArt(content, art, palette, settings.ArtChoice);
        Chrome.AmigaFrame = clientArt.Frame;
        Chrome.AmigaGadget = clientArt.Gadget;
        AmigaView.On = clientArt.Frame is not null;
        // The list routine's window top after start-up (DOS 1, Amiga 0): a change of art later keeps the running value.
        sharedHighlight.ListTop = AmigaView.On ? MenuHighlight.AmigaListTop : MenuHighlight.DosListTop;
        clientArt.Changed = c =>
        {
            Chrome.AmigaFrame = clientArt.Frame;
            Chrome.AmigaGadget = clientArt.Gadget;
            AmigaView.On = clientArt.Frame is not null;
            if (c == PorArtChoice.Dos && audio?.Device != ClientSoundDevice.Amiga)
                audio?.PlaySong(0);
            settings.ArtChoice = c;
            settings.Save();
        };
        Console.Error.WriteLine($"art: {ClientArt.Label(settings.ArtChoice)}");
        player = new ClientPlayer(runner, () => game!.Memory)
        {
            MenuHighlight = sharedHighlight,
            Resources = ClientResources.Load(content),
            Game = () => game,
            PlaySong = PlayAmigaSong,
            EndingPagesWait = () => settings.EndingPagesWait,
        };
        JournalSetup(player, () => game, settings.Journal);
        // The Amiga pages' wordings and pens (s43): the program's menu spelling, its own strings and call-site pens.
        // Then the words of SotSB's Alter > Level (DIFFICULTY on; lane G), in its program's own spelling (DS:0429 /
        // DS:0452), which PoR's lines lack: the first spelling of a word wins, so PoR's words keep theirs.
        AmigaView.LearnMenuLines(player.Resources.MenuLines.Append(CampCare.LevelMenu).Append(CampCare.LevelWord));
        AmigaView.CallPens = content.AmigaCallPens() ?? new Dictionary<string, int>();
        AmigaView.Strings = content.AmigaStrings() ?? new Dictionary<string, string>();
        var endArt = clientArt;
        player.EndArt = (disk, block) => endArt.Pictures.Find("FINAL", block, disk, anyDisk: true);
        player.RecoveryArt = clientArt.Overland;
        player.InstallPaging();
        automap = new AutomapSession(settings, player.Qol);
        runner.Answered = player.MenuEnded; // every program menu clears VM $4AFF at its end (0x2CFAD)
        runner.Asking = player.MenuAsked;   // and draws the loaded picture on every pass while it is set (0x2CDD6)
        // Sound (docs/re/sound.md): the program's driver data from the content, on the device the setting names.
        audio = ClientAudio.Open(content.Sound(), ClientAudio.Parse(settings.Sound), content.AmigaSound(), content.CotabAmigaSound(),
            content.SotsbAmigaSound());
        Console.Error.WriteLine($"sound: {audio?.Device?.ToString().ToLowerInvariant() ?? "off"}");
        if (audio is not null)
        {
            player.Sound = audio;
            if (content.CotabAmigaSound() is not null)
            {
                player.CotabAmigaCommand = audio.CotabCommand;
                TextRequest.Refused = audio.CotabBeep; // the Amiga's key beep on a refused key (sound.md section 8.4)
            }
            else if (content.SotsbAmigaSound() is not null)
            {
                player.CotabAmigaCommand = audio.CotabCommand; // SotSB's Amiga words (sound.md section 10.1)
                TextRequest.Refused = audio.CotabBeep; // SotSB's key beep h0:3de30, Curse's routine (section 10.1)
            }
            audio.Instant = settings.AnimationSpeedChoice == AnimationSpeed.Instant;
            runner.ServiceWhileWaiting = audio.Update;
        }
        player.SaveFolder = ownSaves;
        player.CampCare = CampCare.Options(settings, player.Qol); // lane A: FIX, spell sets, rest re-memorising
        // CLASS CONVERSIONS: a converted paladin or ranger sweeps as a fighter of its level (docs/party-tools.md).
        GoldBox.Core.Game.PartyTools.ConvertedSweeps = () => settings.ToolClassConversion;
        // The SAVES options (docs/saves-qol.md; all off = the original's slots A–J and menus).
        player.Saves = new SaveBook(settings, ownSaves)
        {
            OriginalSlot = l => ClientOptions.ResolveSave(l.ToString(), ownSaves, content.SaveFolder),
            ModuleArea = content is GoldBox.Data.Module.GameModule pm ? pm.AreaDocument : null,
        };
        player.Saves.Register(player.Qol);
        player.Autosaves = new Autosave(settings);
        player.FightStarting = player.Autosaves.FightStarting;
        player.ProgramWord = settings.ProgramWord;
        player.ProgramWordChanged = w =>
        {
            settings.ProgramWord = w;
            settings.Save();
        };
        var program = content.Program();
        menuProgram = program;
        // A game without PoR's program (Curse): the module's texts by key (EffectTexts.CotabAll) and its spell names
        player.Chooser.Text = program is not null ? new CombatText(program) : new CombatText(content.ModuleTexts());
        if ((program?.SpellNames ?? content.ModuleSpellNames()) is { Count: > 0 } names)
        {
            var spells = new SpellNames(names);
            player.Chooser.SpellName = id => spells[id];
        }
        player.Qol.Register(ClientSettings.DifficultySection, settings.WriteDifficulty, n => settings.ReadDifficulty(n),
            reset: () => { }); // lane G; a new game keeps the level chosen (docs/qol-plan.md lane G)
        // Curse's recalculations behind ADDNPC and the loader (CotabVmHooks) read Curse's program: --cotab DIR.
        // Without it, the recalculations' tables come from the content (a module imported since s117, or the folder):
        // GoldBox.Characters.CotabProgram.FromContent; the menu's Create, Modify and Train still need --cotab.
        var cotabProgram = cotab ? CotabProgram() : null;
        var cotabRecalc = cotab ? cotabProgram ?? GoldBox.Characters.CotabProgram.FromContent(content) : null;
        // SotSB played from the cache: the recalculations' data segment from the game folder, else the module's rules
        // files (SotsbProgram.RecalcFor). One instance for the VM and the start menu's hooks (its equipment table).
        var sotsbFolderRecalc = !sotsb ? null : gameFolderIsSotsb
            ? GoldBox.Data.Sotsb.SotsbProgram.RecalcFor(new GoldBox.Data.Games.SotsbGameDirectory(gameDir!))
            : GoldBox.Data.Sotsb.SotsbProgram.RecalcFor(content);
        Action<GoldBox.Core.Ecl.EclVm>? SotsbRecalcHook() => sotsbFolderRecalc is null ? null : vm => sotsbFolderRecalc.Attach(vm);
        var who = new PorPlayer(player, player, player, player, FightMenu: player.Chooser, QuickFight: true, Qol: player.Qol,
            Difficulty: () => settings.DifficultyChoice,
            ConfigureVm: !cotab ? SotsbRecalcHook() : vm =>
            {
                if (cotabRecalc is not null)
                    GoldBox.Characters.CotabVmHooks.Attach(vm, cotabRecalc);
                else
                    vm.Diagnostics.Add("Curse's record recalculations (ADDNPC, the loader) need its tables: re-import the module (goldbox-import cotab) or start with --cotab DIR");
            });
        // The game seeds its generator from the DOS clock at start-up.
        uint seed = options.Seed ?? (uint)Environment.TickCount64;
        GoldBox.Data.Por.PorGame.CombatSeed = options.CombatSeed;
        string? savePath = null;
        // The party menu's pieces (the menu at start-up and after a destroyed party; the training hall's roster entries).
        var tables = program?.CreationTables();
        // Curse: the menu pages take the content's ITEMS table (PoR's codec, records/itemTypes.json).
        var items = curse ? content.ItemTypes() : PorFight.Kit(content)?.Items;
        if (startAtMenu && tables is null && !curse)
            throw new InvalidOperationException("the party menu's tables were not found (not Pool of Radiance DOS v1.3?)");
        if (startAtMenu && items is null && !curse)
            throw new InvalidOperationException("no item types");
        PorGame WithSound(PorGame g)
        {
            g.Loop.Sound = player.Sound;
            g.Encounter.Sound = player.Sound;
            player.ShowOutsideEffects(g);
            // Curse ADDNPC's slot pictures belong to the game that loaded them; a Curse Load loads its NPC members' own
            player.FightView.ResetPartySlotIcons(g.CotabLoaded ? g.Memory.Party?.Members : null, g.Memory.Disk);
            // The Amiga program's INPUTSTR and text COMPARE under the Amiga pages (read live: the art may change).
            g.Vm.AmigaTextRules = () => AmigaView.On;
            automap?.Attach(g);
            return g;
        }
        var roster = new PorRoster(Path.Combine(ClientSettings.SavesFolder, "characters"));
        // The roster deletes of the game Save (0x1FD3E) and Load (0x1F5E8): an option, off by default (user s61), in the
        // engine's roster folder only. Save: after the save is written. Load: once the party is joined, before the entry.
        player.GameSaved = party =>
        {
            if (settings.RosterDeletes)
                roster.RemoveSaved(party.Members);
        };
        // Curse's roster: the program's own NAME.GUY / .SWG / .FX files in a folder of their own (beside Curse's saves).
        string cotabRoster = Path.Combine(ownSaves, "characters");
        player.CotabSaved = files =>
        {
            if (settings.RosterDeletes)
                GoldBox.Data.Por.CotabRosterFiles.Erase(cotabRoster, files.ErasedFiles); // the writer's tpov_00a1:0c90
        };
        void RosterLoaded(PorGame g)
        {
            if (settings.RosterDeletes && g.CotabLoad is { } cl)
                GoldBox.Data.Por.CotabRosterFiles.Erase(cotabRoster, cl.ErasedFiles); // Curse's tpov_00a1:0c90
            else if (g.SotsbLoad is { } sl)
            {
                // SotSB's tpov_00f8:0c33; under the Amiga keys nothing goes (the Amiga's load deletes no roster file).
                GoldBox.Data.Por.CotabRosterFiles.SotsbLoadSaveErase(settings.RosterDeletes, SotsbAmigaKeys(), cotabRoster,
                    sl.ErasedFiles);
            }
            else if (settings.RosterDeletes && g.Memory.Party is { } party)
                roster.RemoveLoaded(party.Members);
        }
        IReadOnlyList<char> Slots() => [.. "ABCDEFGHIJ".Where(l => ClientOptions.ResolveSave(l.ToString(), ownSaves, content.SaveFolder) is not null)];
        string SlotPath(char slot) => player.Saves.PathOf(slot)
            ?? ClientOptions.ResolveSave(slot.ToString(), ownSaves, content.SaveFolder)
            ?? throw new FileNotFoundException($"save {slot} not found");
        menuItems = items;
        if (cotab)
        {
            // Curse's start menu (tpov_00a7:01cc) on the same screen as PoR's party menu, and its hall (PROGRAM 0).
            var texts = new PartyMenuTexts(program, player.Resources);
            var moduleTexts = content.ModuleTexts() ?? new Dictionary<string, string>();
            cotabTexts = moduleTexts;
            CotabMenuHooks Hooks(GoldBox.Data.Por.CotabStartState start) => new()
            {
                NewGame = (party, st) => game = WithSound(PorGame.CotabNewGame(content, art, party, who, seed, st)),
                Load = slot =>
                {
                    var g = PorGame.LoadCotabSave(content, art, SlotPath(slot), who, seed);
                    game = WithSound(g);
                    RosterLoaded(g);
                    return g;
                },
                Save = (slot, g) => player.SaveCotab(slot, g, "menu"),
                RosterFolder = cotabRoster,
                Texts = moduleTexts,
                RosterDeletes = () => settings.RosterDeletes,
                Start = start,
                Program = cotabProgram,
                TitleTimeOut = cotabTitle,
            };
            makeFlow = () => new PartyMenuFlow(runner.Ask, texts, null, null, roster, seed)
            {
                Cotab = Hooks(cotabNext),
                ProgramWord = () => player.ProgramWord,
                SaveSlots = Slots,
                Saves = player.Saves,
                SaveGame = (slot, party, g) => g is null ? texts.NotBuilt("SAVE") : player.SaveCotab(slot, g, "menu"),
                Highlight = sharedHighlight,
                Resources = player.Resources,
            };
            hallFlow = makeFlow();
            var hf = hallFlow;
            // The camp's Alter Icon (tpov_009d:1dcd) runs the same icon editor tpov_00a7:3ec6 on the current character.
            player.IconEditor = hf.EditIcon;
            // PROGRAM 0: the same menu routine on the running game (Train and H offered while $7EA8 is set).
            if (options.CotabDirectory is { } endDir && new GoldBox.Data.Games.CotabGameDirectory(endDir).Find("GAME.OVR") is { } ovrPath)
            {
                var ovr = File.ReadAllBytes(ovrPath);
                player.CotabEndText = off => GoldBox.Core.Game.CotabEndGame.Text(ovr, off); // tpov_00ac:111c's pages
                if (GoldBox.Core.Game.CotabEndGame.SaveQuestion(ovr) is { } endQuestion)
                    player.CotabEndSave = () =>
                    {
                        if (game is not null)
                            hf.Cotab!.Hall = game;
                        hf.CotabEndSaveQuestion(endQuestion);
                    };
            }
            player.CotabHall = () =>
            {
                if (game is null)
                    return;
                hf.Cotab!.Hall = game;
                hf.Run();
            };
            if (menuContent is not null)
                player.ViewPage = (c, entries) =>
                {
                    if (game is { } g)
                        hf.GameMemory = g.Memory;
                    return hf.ViewPage(c, entries);
                };
            if (menuContent is not null)
            {
                player.ItemsPage = (c, entries, row, name) => hf.ItemsPage(c, entries, row, name);
                player.ItemsFrame = hf.ItemsFrameDrawn;
                player.ItemsTalk = w => hf.TextOverPage = w;
                player.ItemsTalkFramed = on => hf.TextOverPageFramed = on;
                player.Coins = (c, kinds, words) => hf.Coins(c, kinds, words);
            }
            loadSlot = (slot, started) => game = WithSound(PorGame.FromCotabSave(content, art, SlotPath(slot), who, seed, g =>
            {
                game = WithSound(g);
                RosterLoaded(g);
                started(g);
            }));
        }
        else if (sotsb)
        {
            // SotSB: START's title menu and start menu tpov_00ef:01a1 (PartyMenuFlow.Sotsb), which PROGRAM 0 runs as the
            // training hall. A Load in the game is SotSB's loader (tpov_00f8:2813) into the area loop. Create, Modify,
            // Train, H and Add's Curse import read the program's data segment: the game folder's START.EXE, else the
            // module's rebuilt one (SotsbProgram.StartMenuSegment: its rules files and rules/startMenu.json).
            var sotsbDs = gameFolderIsSotsb
                ? GoldBox.Data.Sotsb.SotsbProgram.StartMenuSegment(new GoldBox.Data.Games.SotsbGameDirectory(gameDir!))
                : GoldBox.Data.Sotsb.SotsbProgram.StartMenuSegment(content);
            var sotsbMenuRecalc = sotsbFolderRecalc;
            player.SotsbSaved = files =>
            {
                // The writer's tpov_00f8:0c33; the Amiga's save deletes none (s170).
                GoldBox.Data.Por.CotabRosterFiles.SotsbLoadSaveErase(settings.RosterDeletes, SotsbAmigaKeys(), cotabRoster,
                    files.ErasedFiles);
            };
            var sotsbTexts = new PartyMenuTexts(program, player.Resources);
            var sotsbModuleTexts = content.ModuleTexts() ?? new Dictionary<string, string>();
            sotsbMusic = (content as GoldBox.Data.Module.GameModule)?.Music(); // a module's audio/dos/music.json
            cotabTexts = sotsbModuleTexts;
            var sotsbHooks = sotsbMenu = new SotsbMenuHooks
            {
                NewGame = (party, demo) => game = WithSound(PorGame.SotsbNewGame(content, art, party, who, seed, demo)),
                Load = slot =>
                {
                    var g = PorGame.LoadSotsbSave(content, art, SlotPath(slot), who, seed);
                    game = WithSound(g);
                    RosterLoaded(g);
                    return g;
                },
                Save = (slot, g) => player.SaveSotsb(slot, g, "menu"),
                RosterFolder = cotabRoster,
                Texts = sotsbModuleTexts,
                RosterDeletes = () => settings.RosterDeletes,
                TitleTimeOut = GoldBox.Core.Game.CotabTitle.StartTimeOut, // DS:8A63 = 3000 hundredths
                Training = sotsbDs is not null && sotsbMenuRecalc is not null ? new GoldBox.Core.Game.SotsbTraining(sotsbDs) : null,
                ChangeClass = sotsbDs is not null ? new GoldBox.Core.Game.SotsbClassChange(sotsbDs) : null,
                Recalc = sotsbMenuRecalc,
                ProgramDs = sotsbDs,
                AmigaWord = w => player.CotabAmigaCommand?.Invoke(w),
            };
            makeFlow = () => new PartyMenuFlow(runner.Ask, sotsbTexts, null, null, roster, seed)
            {
                Sotsb = sotsbHooks,
                SaveSlots = Slots,
                Saves = player.Saves,
                SaveGame = (slot, party, g) => g is null ? sotsbTexts.NotBuilt("SAVE") : player.SaveSotsb(slot, g, "menu"),
                Highlight = sharedHighlight,
                Resources = player.Resources,
                SotsbEquipment = c => (game?.SotsbRecalc ?? sotsbFolderRecalc)?.Equipment(c) ?? [],
            };
            // PROGRAM 0 (tpov_0050:3596): the same start menu on the running game (Train and H offered while $7EA8 is set)
            hallFlow = makeFlow();
            var sotsbHall = hallFlow;
            // The camp's, loot's, shop's, temple's and vault's View call the same tpov_0100:0041 as the start menu's: its
            // page on the explore screen's PartyPages overlay (s156 Y2).
            if (menuContent is not null)
                player.ViewPage = (c, entries) =>
                {
                    if (game is { } g)
                        sotsbHall.GameMemory = g.Memory;
                    return sotsbHall.ViewPage(c, entries);
                };
            // Its Items page tpov_0100:136a (Curse's page, ItemsPages) on the same overlay; without it View's Items fell
            // back to the Client's own list (s158 B: DOSBox-X draws the framed page).
            if (menuContent is not null)
            {
                player.ItemsPage = (c, entries, row, name) => sotsbHall.ItemsPage(c, entries, row, name);
                player.ItemsFrame = sotsbHall.ItemsFrameDrawn;
                player.ItemsTalk = w => sotsbHall.TextOverPage = w;
                player.ItemsTalkFramed = on => sotsbHall.TextOverPageFramed = on;
            }
            player.SotsbHall = () =>
            {
                if (game is null)
                    return;
                sotsbHooks.Hall = game;
                sotsbHall.Random = game.Rng;
                try
                {
                    sotsbHall.Run();
                }
                finally
                {
                    sotsbHooks.Hall = null;
                }
            };
            // The Amiga camp's Load (h0:2516): the same menu on the running game, opening with the removal and the load
            // (SotsbMenuHooks.CampLoad), then the start-up menu's passes; its Begin hands the loaded game over.
            player.SotsbLoadQuestion = sotsbHall.SotsbAmigaLoadQuestion;
            player.SotsbCampLoad = () =>
            {
                sotsbHooks.CampLoad = true;
                try
                {
                    player.SotsbHall?.Invoke();
                }
                finally
                {
                    sotsbHooks.CampLoad = false;
                }
            };
            loadSlot = (slot, started) => game = WithSound(PorGame.FromSotsbSave(content, art, SlotPath(slot), who, seed, g =>
            {
                game = WithSound(g);
                RosterLoaded(g);
                started(g);
            }));
        }
        else if (tables is not null && items is not null)
        {
            var texts = new PartyMenuTexts(program, player.Resources);
            makeFlow = () => new PartyMenuFlow(runner.Ask, texts, tables, items, roster, seed)
            {
                NewGame = (party, s) => game = WithSound(PorGame.NewGame(content, art, party, who, s)),
                SaveSlots = Slots,
                Saves = player.Saves,
                // DS:6DDC (the overland marker's counter) is not saved: a load goes on from the session's. The player's
                // hosts read `game`, so it is the loaded one before vector 4 runs (the entry may open the hall).
                LoadGame = (slot, s, started) =>
                {
                    try
                    {
                        return game = WithSound(PorGame.LoadAtPartyMenu(content, art, SlotPath(slot), who, s,
                            game?.Memory.MarkerCounter ?? 0, g =>
                            {
                                game = WithSound(g);
                                RosterLoaded(g);
                                // vector 4 draws over the party menu's page until START 0x3379 runs (DOSBox-X s42)
                                player.PartyMenuUnder = g.LoadedInterfaceState != 0;
                                started(g);
                            }, game?.Loop.Map)); // the map buffer keeps the session's map when the save reads none
                    }
                    finally
                    {
                        player.PartyMenuUnder = false; // the entry ended (DS:49F3 = 3: the first command draws the interface)
                    }
                },
                SaveGame = (slot, party, loaded) => player.SaveAtPartyMenu(slot, party, content, loaded),
                Highlight = sharedHighlight,
                // J and Train at the start-up menu (the hall's, on the menu's party).
                Resources = player.Resources,
                ProgramWord = () => player.ProgramWord,
                PlaySong = PlayAmigaSong,
            };
            // The training hall (PROGRAM 0) runs the same menu routine 0x19AE0 on the game's party: its Create, Drop,
            // Add, Remove and Load are the party menu's, drawing from the game's generator.
            hallFlow = makeFlow();
            var hf = hallFlow;
            void OnGame(Action a)
            {
                if (game is { } g)
                {
                    hf.Party = g.Memory.Party ??= new GoldBox.Core.Ecl.EclParty();
                    hf.Random = g.Rng;
                    hf.GameMemory = g.Memory;
                }
                a();
            }
            player.HallHooks.Create = () => OnGame(hf.Create);
            player.HallHooks.Drop = () => OnGame(hf.Drop);
            player.HallHooks.Modify = () => OnGame(hf.Modify);
            player.HallHooks.Add = () => OnGame(hf.Add);
            player.HallHooks.Remove = () => OnGame(hf.Remove);
            player.HallHooks.View = () => OnGame(hf.View);
            player.HallHooks.Load = () =>
            {
                if (hf.PickSlot() is not { } slot)
                    return;
                // Load copies the save over the running game (PorGame.LoadInHall). 0x19D8A: a save with interface state 0
                // keeps the hall's menu up, and the script goes on at its PC after Begin; any other leaves the menu at
                // once and the running script goes on at its PC in the loaded script area (DOSBox-X s39).
                if (game is { } g && g.Memory.Party is { } party)
                {
                    try
                    {
                        // A save of another area enters it afresh (user decision s39), as HallLoadException does below.
                        switch (g.LoadInHall(SlotPath(slot), party))
                        {
                            case GoldBox.Data.Por.HallLoad.StayInMenu:
                                RosterLoaded(g);
                                return;
                            case GoldBox.Data.Por.HallLoad.CarryOn:
                                RosterLoaded(g);
                                if (player.Hall is { } hallState)
                                    hallState.LeaveAfterLoad = true;
                                return;
                        }
                    }
                    catch (Exception e) when (e is FormatException or IOException or System.Text.Json.JsonException)
                    {
                        Console.Error.WriteLine($"load {slot}: {e.Message}");
                        hf.CouldNotLoad(slot);
                        return;
                    }
                }
                throw new HallLoadException(slot);
            };
            player.HallHooks.Notice = hf.TakeNotice;
            // The camp's Alter Icon runs the same icon editor 0x1D1AC on the current character.
            player.IconEditor = hf.EditIcon;
            // The camp's, shop's, temple's and loot menu's View call the same 0x21AED: the party menu's page (drawn by
            // the explore screen's PartyPages overlay, so only when that exists), with the game's memory for the
            // portrait rule (disk byte and portraits flag).
            if (menuContent is not null)
                player.ViewPage = (c, entries) =>
                {
                    if (game is { } g)
                        hf.GameMemory = g.Memory;
                    return hf.ViewPage(c, entries);
                };
            if (menuContent is not null)
            {
                // Its Items page (0x21F32) and Drop's coin list (0x234E1), on the same overlay.
                player.ItemsPage = (c, entries, row, name) => hf.ItemsPage(c, entries, row, name);
                player.ItemsFrame = hf.ItemsFrameDrawn;
                player.ItemsTalk = w => hf.TextOverPage = w;
                player.ItemsTalkFramed = on => hf.TextOverPageFramed = on;
                player.Coins = (c, kinds, words) => hf.Coins(c, kinds, words);
            }
            loadSlot = (slot, started) =>
            {
                // DS:84E1 (the picture animation's arm) is not in the save and Load (0x1F5E8) does not write it: the
                // loaded game goes on with the running one's. So does the typing flag DS:4A00 (only the start-up, PRINT,
                // ENCMENU and the after-combat end write it).
                bool armed = game?.Memory.PictureArmed ?? false;
                bool typing = game?.Memory.TypesText ?? true;
                return game = WithSound(PorGame.FromSave(content, art, SlotPath(slot), who, seed,
                    game?.Memory.MarkerCounter ?? 0, g =>
                    {
                        g.Memory.PictureArmed = armed;
                        g.Memory.TypesText = typing;
                        game = WithSound(g);
                        RosterLoaded(g);
                        started(g);
                    }, game?.Loop.Map));
            };
        }
        if (startAtMenu)
        {
            partyMenu = makeFlow!();
            runner.Start(partyMenu.Run);
            if (runner.Fault is { } menuFault)
                throw menuFault;
        }
        else if (options.Area is null)
        {
            // The player's own saves (written by the camp) come first, then the module's shipped saves; engine saves
            // before original files, which are converted on load.
            savePath = ClientOptions.ResolveSave(options.Save ?? "A", ownSaves, content.SaveFolder)
                ?? throw new FileNotFoundException($"save {options.Save ?? "A"} not found in {ownSaves} or {content.Origin}");
            Console.Error.WriteLine($"save: {savePath}");
        }
        // SotSB's --area: the party of save A (the player's, else the module's shipped one), since the area loop leaves
        // at once with nobody in play (tpov_0050:3d56); none when there is no save A.
        GoldBox.Core.Ecl.EclParty? SotsbJumpParty() =>
            ClientOptions.ResolveSave("A", ownSaves, content.SaveFolder) is { } a && PorGame.IsSotsbSave(a)
                ? PorGame.LoadSotsbSave(content, art, a, who, seed).Memory.Party : null;
        // The entry runs on the logic thread, so its menus or text (if any) wait for the window; the game is handed over
        // before it runs (the player's hosts read it: an entry may open the hall).
        if (!startAtMenu)
        runner.Start(() =>
        {
            game = options.Area is { } script && options.At is var (x, y, f)
                ? cotab
                    ? PorGame.EnterCotab(content, art, script, x, y, f, who, seed, g => game = WithSound(g))
                    : sotsb
                    ? PorGame.EnterSotsb(content, art, script, x, y, f, who, seed, g => game = WithSound(g), SotsbJumpParty())
                    : PorGame.Enter(content, art, script, x, y, f, who, seed, g => game = WithSound(g))
                : cotab
                    ? PorGame.FromCotabSave(content, art, savePath!, who, seed, g =>
                    {
                        game = WithSound(g);
                        RosterLoaded(g); // the loader's roster erase, before the entry (ROSTER DELETES, decided s61)
                    })
                : sotsb
                    ? PorGame.FromSotsbSave(content, art, savePath!, who, seed, g =>
                    {
                        game = WithSound(g);
                        RosterLoaded(g);
                    })
                    : PorGame.FromSave(content, art, savePath!, who, seed, started: g => game = WithSound(g));
        });
        if (runner.Fault is { } fault)
            throw fault;
        if (game is null && runner.Pending is null && !startAtMenu)
            throw new InvalidOperationException("the area entry did not finish");
        if (game is not null)
            Console.Error.WriteLine($"area: script {game.Vm.CurrentScript} map {game.Loop.Map?.Id} at {game.Memory.Position.X},{game.Memory.Position.Y}; entry {(runner.Pending is null ? game.EntryRun.Reason.ToString() : "waiting for the player")}");
    }
    catch (Exception e) when (e is IOException or FormatException or ArgumentException or InvalidOperationException
                                   or UnauthorizedAccessException or GoldBox.Data.Dax.DaxFormatException
                                   or GoldBox.Core.Ecl.EclVmFault or System.Text.Json.JsonException
                                   or GoldBox.Core.Ecl.Profiles.UnknownEclProfileException
                                   or GoldBox.Core.Ecl.Profiles.EclProfileNotRunnableException
                                   or GoldBox.Data.Module.ModuleHasNoVmException)
    {
        problem = "could not load the game files: " + e.Message;
    }
}
if (problem is not null)
    Console.Error.WriteLine(problem);

// The screens a game hands over to: the explore screen (with the hall's creation pages, a hall Load and the party menu
// after a destroyed party), and the party menu (a new menu on an empty party, as after the program's game loop ends).
// The general QoL settings (off = original), saved on each change: the OPTIONS page's GENERAL group.
GoldBoxGame? windowRef = null; // the window, once made (the toggles apply to its input)
// The self-updater (docs/updates.md): UPDATE NOW on the OPTIONS page, and the check at start (release builds only, CHECK
// UPDATES AT START on), whose newer release opens the update screen over whatever is in front. A failed check says nothing.
GoldBox.Client.Screens.UpdateScreen UpdateScreenFor(GoldBox.Core.Explore.TextFont font, IScreenHost host,
    GoldBox.Client.Updates.UpdateCheckResult? found = null) =>
    new(font, host, c => updates.CheckAsync(c), InstallUpdate, GoldBox.Client.Updates.AppVersion.IsRelease, Restart, found);
async Task InstallUpdate(GoldBox.Client.Updates.UpdateRelease release, IProgress<double> progress)
{
    var root = GoldBox.Client.Updates.UpdateInstaller.InstallRoot(AppContext.BaseDirectory);
    if (!GoldBox.Client.Updates.UpdateInstaller.CanWrite(root))
        throw new UnauthorizedAccessException($"cannot write to {root}");
    var program = Environment.ProcessPath ?? throw new InvalidOperationException("no program path");
    var archive = Path.Combine(root, GoldBox.Client.Updates.UpdateInstaller.WorkFolder, release.AssetName);
    await updates.DownloadAsync(release, archive, progress).ConfigureAwait(false);
    progress.Report(1.0);
    GoldBox.Client.Updates.UpdateInstaller.Install(archive, root, Path.GetRelativePath(root, program));
}
// The phase 6 QoL options (docs/qol-plan.md), one group per lane, on the controls screen's OPTIONS page
// (OptionGroups.Build; each lane adds its group there).
IReadOnlyList<OptionGroup> optionGroups = OptionGroups.Build(settings, new OptionHooks
{
    Animation = s =>
    {
        runner.AnimationSpeed = s;
        if (audio is not null)
            audio.Instant = s == AnimationSpeed.Instant;
    },
    AmigaAltKeys = v => { if (windowRef is not null) windowRef.Input.AmigaAltKeys = v; },
    AmigaGridOffText = v => AmigaView.GridOffText = v,
    RunningAmigaFolder = startAmigaSetting,
    UpdateScreen = (font, host) => UpdateScreenFor(font, host),
    Scaling = v => { if (windowRef is not null) windowRef.Scaling = v; },
    ShrinkToFit = v => { if (windowRef is not null) windowRef.ShrinkToFit = v; },
    Font = v => { ReadableFontFor(menuContent?.Font, v); ReadableFontFor(podTextFont, v); },
    Journal = v => { if (player is not null) player.Journal.Recording = v; },
    Debug = debug.Apply,
    Pads = () => windowRef?.Pads ?? [],
    PadState = i => windowRef?.PadState(i) ?? default,
    ActivePad = () => windowRef?.ActivePad,
    PadChoice = c => { if (windowRef is not null) windowRef.PadChoice = c; },
});
GoldBox.Client.Screens.KeyHints.Settings = settings; // option KEY HINTS (decided s135)
PartyQol.Settings = settings; // lanes E and H (docs/party-tools.md)
WeaponSetQol.Settings = settings; // option WEAPON SETS (docs/qol-plan.md "Melee and missile weapons")
if (player is not null)
    WeaponSetQol.Register(player.Qol, () => player.PartyMembers);
var raceHack = player is null ? new RaceHackStore() : RaceHackStore.For(player.Qol);
var partyWatch = new PartyWatch();
IScreen MenuScreen(PartyMenuFlow flow, IScreenHost host) =>
    new PartyMenuScreen(menuFlow = flow, runner, host, menuContent!.Font, player!.Resources, clientArt!, g => ExploreFor(g, 'A', host))
    {
        Program = menuProgram,
        Items = menuItems,
        OptionGroups = optionGroups,
        Sound = soundSetting,
        StartWord = player.ProgramWordSetting,
        Characters = () => CharactersFor(host),
        MainMenu = () => BackToMainMenu(host),
    };
IScreen CharactersFor(IScreenHost host) =>
    new CharactersScreen(menuContent!.Font, host, new GoldBox.Characters.CharacterLibrary(GoldBox.Characters.CharacterPaths.Library),
        Path.Combine(ClientSettings.SavesFolder, "characters"), ClientSettings.SavesFolder, RulesCheck())
    {
        Context = new GoldBox.Characters.TransferContext { Cotab = CotabProgram(), AmigaIconPairs = amigaIconPairs, PodRecalcs = PodRecalcs() },
        SpellName = player!.Resources.SpellName,
        ItemName = it => GoldBox.Core.Game.ItemNames.Compose(it, player!.Resources.ItemWord, cotab: player.Resources.CotabItemNames, sotsb: player.Resources.SotsbItemNames).Trim(),
        CotabCheck = CotabProgram() is { } cp ? new GoldBox.Characters.CotabRulesCheck(cp) : null,
        GameFolders = GameFolders(),
    };
// The game folders the character manager reads and writes original character files in: each game's library folder
// (backlog step 17), this run's folder for its own game.
Dictionary<string, string> GameFolders()
{
    var d = new Dictionary<string, string>();
    string? por = gameKind == ClientGameKind.Por && options.ModuleDirectory is null && !string.IsNullOrWhiteSpace(gameDir) ? gameDir
        : settings.ReadyFolder(GameProfiles.Por.Id);
    if (por is not null)
        d[GoldBox.Characters.PorCharacterCodec.FormatId] = por;
    if (CotabFolder() is { } cotab)
        d[GoldBox.Characters.CotabCharacterCodec.FormatId] = cotab;
    return d;
}
// PoD's import recalculations for the character manager's SotSB → PoD move (PoD tpov_006e:10ba): this run's PoD content,
// else the library's PoD folder; null: the record keeps the import's bytes.
GoldBox.Core.Game.PodSotsbRecalcs? PodRecalcs()
{
    try
    {
        var content = pod?.Content ?? (settings.ReadyFolder(GameProfiles.Pod.Id) is { } d ? new GoldBox.Data.Games.PodGameDirectory(d) : null);
        return content is null ? null : GoldBox.Data.Pod.PodProgram.RecalcFor(content)?.ImportRecalcs();
    }
    catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException)
    {
        return null;
    }
}
// Curse's program for the character manager: --cotab DIR, this run's folder when it is Curse's, else the library's.
string? CotabFolder() => options.CotabDirectory ?? settings.ReadyFolder(GameProfiles.Cotab.Id);
GoldBox.Characters.CotabProgram? CotabProgram()
{
    try
    {
        return CotabFolder() is { } d ? GoldBox.Characters.CotabProgram.Open(d) : null;
    }
    catch (Exception e) when (e is IOException or FormatException)
    {
        Console.Error.WriteLine("--cotab: " + e.Message);
        return null;
    }
}
GoldBox.Characters.IRulesCheck? RulesCheck()
{
    try
    {
        return menuProgram is { } p ? new GoldBox.Characters.PorRulesCheck(p) : null;
    }
    catch (FormatException)
    {
        return null;
    }
}
// Curse after its area loop (DS:4FE0): the new-game reset tpov_0060:06e5 (party emptied, facing east, DS:4FD7 / 4FD8
// kept), then START's main loop shows the start menu again.
IScreen? CotabMenuAfter(PorGame ended, IScreenHost host)
{
    cotabNext = new GoldBox.Data.Por.CotabStartState(Facing: 2, Pictures: ended.CotabPictures, Animation: ended.CotabAnimation);
    // After a demo run (DS:4FD5 still set): the introduction again, then the title menu with the shorter time-out
    // (root:02c7–031f); after a played game the start menu at once.
    bool afterDemo = ended.Vm.NewGameAlternate;
    cotabTitle = GoldBox.Core.Game.CotabTitle.TimeOut(startUp: false, afterDemo);
    if (NewMenu(host) is not { } menu)
        return null;
    return afterDemo && CurseIntroScreen(host, () => host.Replace(menu)) is { } intro ? intro : menu;
}
// SotSB after its area loop (DS:67F5): the new-game reset tpov_00a1:07c2 (the next menu's new game is made fresh), then
// START's loop: after a demo run (DS:67E9 still set) the title and the title menu with DS:8A63 = 1000 (10 s), else the
// start menu at once (root:008b).
IScreen? SotsbMenuAfter(PorGame ended, IScreenHost host)
{
    bool afterDemo = ended.Vm.NewGameAlternate;
    if (sotsbMenu is not null)
    {
        sotsbMenu.TitleTimeOut = afterDemo ? GoldBox.Core.Game.CotabTitle.AfterDemoTimeOut : null;
        sotsbMenu.TitleAfterDemo = afterDemo;
    }
    if (NewMenu(host) is not { } menu)
        return null;
    return afterDemo && SotsbTitleScreen(host, () => host.Replace(menu)) is { } title ? title : menu;
}
// Curse's introduction tpov_0039:0632 (TITLE blocks 1–4, tune 12, the credits page), or null when the module lacks its
// pictures or texts (an older import).
CotabIntroScreen? CurseIntroScreen(IScreenHost host, Action done)
{
    if (clientArt is null || menuContent is null || player is null)
        return null;
    var blocks = clientArt.CotabIntroBlocks();
    var texts = cotabTexts;
    var intro = new CotabIntroScreen(blocks, [.. blocks.Select(b => b is null ? 0 : palette.Base(b.PaletteRgb))], menuContent.Font,
        i => texts.GetValueOrDefault(GoldBox.Data.Cotab.CotabTextCatalog.IntroKey + i.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        () => player.Sound.Cue(GoldBox.Core.Sound.SoundCue.Title), done);
    return intro.Empty ? null : intro;
}
// SotSB's title tpov_0047:0571 (TITLE blocks 1–4, the credits page, song 0), or null when the module lacks its
// pictures or texts.
SotsbTitleScreen? SotsbTitleScreen(IScreenHost host, Action done)
{
    if (clientArt is null || menuContent is null || player is null)
        return null;
    var blocks = clientArt.CotabIntroBlocks();
    var texts = cotabTexts;
    bool music = audio?.StartTitleMusic(sotsbMusic) == true;
    var title = new SotsbTitleScreen(blocks, [.. blocks.Select(b => b is null ? 0 : palette.Base(b.PaletteRgb))], menuContent.Font,
        i => texts.GetValueOrDefault("PartyMsg.SotsbCredit" + i.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        music, () =>
        {
            audio?.StopTitleMusic(); // tpov_0047:006f: function 3
            done();
        });
    if (title.Empty)
    {
        audio?.StopTitleMusic();
        return null;
    }
    return title;
}
IScreen? NewMenu(IScreenHost host)
{
    if (makeFlow is null || menuContent is null || player is null)
        return null;
    var flow = makeFlow();
    runner.Start(flow.Run);
    if (runner.Fault is { } f)
    {
        Console.Error.WriteLine("party menu: " + f);
        return null;
    }
    return MenuScreen(flow, host);
}
IScreen? LoadInto(char slot, IScreenHost host)
{
    if (loadSlot is null)
        return null;
    // The loaded game is handed over before its entry runs, so an entry that waits for the player (the hall, a menu)
    // goes on under the new screen; a load that fails leaves the running game as it was.
    PorGame? previous = game, loaded = null;
    runner.Start(() => loadSlot(slot, g => loaded = g));
    if (runner.Fault is { } f)
    {
        Console.Error.WriteLine("load: " + f);
        game = previous;
        return null;
    }
    return loaded is null ? null : ExploreFor(loaded, slot, host);
}
// Curse: Begin in the hall's menu after its Load (the running script ended with HallBeginLoadedException): the loaded
// game's Begin on a new script thread, handed over before it ends as LoadInto's is.
IScreen? HallBeginInto(HallBeginLoadedException begin, IScreenHost host)
{
    game = begin.Game;
    if (begin.Begin(runner) is { } f)
    {
        Console.Error.WriteLine("hall load, begin: " + f);
        return null;
    }
    return ExploreFor(begin.Game, begin.Slot, host);
}
// QoL JOURNAL (docs/journal.md): the player's journal records while the option is on, with the game's place and time,
// and is kept in the engine save's qol.journal section.
static void JournalSetup(ClientPlayer p, Func<PorGame?> game, bool on)
{
    p.Journal.Recording = on;
    p.Journal.Where = () => game() is { } g ? JournalPlace.Of(g) : null;
    p.Journal.Register(p.Qol);
}
// QoL FONT: the readable glyphs on the game's one text font (every screen draws with it), or the game's own.
// Pools of Darkness (PLAN step 3): the save (--save, the player's saves/pod/ first, then the module's),
// the game on the logic thread and its exploring screen.
IScreen PodScreenFor(PodClient p, IScreenHost host)
{
    var podPlayer = new PodClientPlayer(runner, p.Content.ModuleTexts());
    // PoD's own font (8X8D0 block 201, the module's copy) for the explore and fight screens' text, as Curse and SotSB
    // draw with their game's font; QoL FONT puts the readable glyphs on it. Without it the menu font stands in.
    podTextFont = p.Content.ArtData(GoldBox.Data.Pod.PodFont.Container, GoldBox.Data.Pod.PodFont.Block) is { Length: > 0 } glyphs
        && glyphs.Length % 8 == 0 ? new GoldBox.Core.Explore.TextFont(glyphs) : null;
    ReadableFontFor(podTextFont, settings.ReadableFont);
    if ((options.GameDirectory ?? gameDir) is { } podDir && GoldBox.Data.Pod.PodArtFiles.Open(podDir, "8X8D0")?.Block(201) is { } podFont)
        podPlayer.UseText(podFont); // lane B2's PodText for the text window (the game folder's font)
    audio ??= ClientAudio.OpenPod(ClientAudio.Parse(settings.Sound));
    PodClientWiring.Attach(p, palette, ClientSettings.SavesFolder, ClientOptions.SlotOf(options.Save ?? "A"), audio, options.GameDirectory ?? gameDir,
        settings.Games.TryGetValue(GoldBox.Data.Games.GameProfiles.Sotsb.Id, out var sotsbEntry) ? sotsbEntry.Folder : null, // Load > Secret: SotSB's game folder
        rosterDeletes: () => settings.RosterDeletes); // ROSTER DELETES (s61): PoD's roster erase tpov_006e:09f2 // the lanes' screens, sound and the VGA view (docs/re/pod-explore.md "Host wiring")
    var podRaces = new RaceHackStore();
    string save = options.Save ?? "A";
    // No --save: a new game through the intro, title and start menu (PodGameFlow; Load Saved Game reads slot A).
    var podGame = p.NewGame(podPlayer, options.Seed ?? (uint)Environment.TickCount, options.Save is null ? null : p.SavePath(save, ClientSettings.SavesFolder));
    if (options.Save is not null && GoldBox.Client.Play.PodClientWiring.Roster is { } podRoster)
        GoldBox.Data.Pod.PodRosterErase.Members(podRoster, podGame.Memory.Party); // the loader's :09f2 (ROSTER DELETES, s61)
    podPlayer.TextColour = () => podGame.Memory.PodGlobals[0x38];
    podPlayer.Party = () => podGame.Memory.Party; // the member pick (PickMember)
    Console.Error.WriteLine($"PoD: save {save}, party {podGame.Memory.Party?.Members.Count ?? 0}");
    return new PodExploreScreen(p, podGame, podPlayer, runner, host, podTextFont ?? MainMenuScreen.Font, ClientSettings.SavesFolder,
        ClientOptions.SlotOf(save))
    {
        // the GBC party tools on PoD's routines (docs/party-tools.md section 6c); RESTORE RACES lasts the session
        PartyTools = h => settings.AnyPartyTool ? new PartyToolsScreen(MainMenuScreen.Font, h,
            PartyToolsContext.ForPod(podGame, settings, podRaces, id => podGame.Content.ModuleSpellNames() is { } n
                && id >= 1 && id <= n.Count ? n[id - 1] : null)) : null,
    };
}

static void ReadableFontFor(GoldBox.Core.Explore.TextFont? font, bool on)
{
    if (font is not null)
        font.Readable = on ? GoldBox.Core.Explore.ReadableFont.Instance : null;
}
// One highlight cell (DS:6B2B) for every screen, the party pages over the explore screen too (View's Exit leaves the
// shop menu on that entry): with --save it starts at the slot's place among the saves present, as the explore
// screen's own did.
MenuHighlight SharedHighlightFor(PorGame g, char letter)
{
    if (partyMenu is null)
        sharedHighlight.Index = ExploreScreen.SaveStartIndex(g, letter);
    return sharedHighlight;
}
// A game in front: the party menu's flow is no longer the side panels' party.
ExploreScreen ExploreFor(PorGame g, char letter, IScreenHost host)
{
    menuFlow = null;
    return NewExplore(g, letter, host);
}
ExploreScreen NewExplore(PorGame g, char letter, IScreenHost host) => new(g, player!, runner, host, letter, clientArt,
    // One cell DS:6B2B for every menu, the camp's icon editor (a party-menu page) too (D s39: Alter's I lights Icon,
    // the 4th, and the editor's line opens on its 4th, Size). A --save start seeds it as the load menu would.
    SharedHighlightFor(g, letter))
{
    PartyPages = hallFlow is { } hf && menuContent is not null
        ? () => new PartyMenuScreen(hf, runner, host, menuContent.Font, player!.Resources, clientArt!, _ => null!)
        {
            Program = menuProgram,
            Items = menuItems,
            Overlay = true,
            OptionGroups = optionGroups,
            Sound = soundSetting,
            StartWord = player!.ProgramWordSetting,
            MainMenu = () => BackToMainMenu(host),
        }
        : null,
    LoadSave = slot => LoadInto(slot, host),
    HallBegin = begin => HallBeginInto(begin, host),
    // Read when the party is destroyed, so a change on the controls screen applies at once (null: quit, the original).
    PartyMenu = () => settings.AfterDefeatMenu ? NewMenu(host) : null,
    CotabMenu = isCotab ? () => CotabMenuAfter(g, host) : gameKind == ClientGameKind.Sotsb ? () => SotsbMenuAfter(g, host) : null,
    Automap = () => settings.Automap && automap is not null ? new AutomapScreen(automap, g, g.Art.Font, host, clientArt?.Overland) { Debug = debug } : null,
    AutomapOn = () => settings.Automap && automap is not null,
    Journal = () => settings.Journal && player is not null ? new JournalScreen(g.Art.Font, host, player.Journal) : null,
    // The quick menu's DEBUG MONITOR (held Back): the same monitor as Ctrl+D / Guide, listed only with DEBUG TOOLS on.
    DebugMonitor = () => debug.On ? new EclMonitorScreen(debug, g.Art.Font, host) : null,
    DebugMonitorOn = () => debug.On,
    OptionGroups = optionGroups,
    Sound = soundSetting,
    MainMenu = () => BackToMainMenu(host),
    PartyTools = h => settings.AnyPartyTool && player is not null ? new PartyToolsScreen(menuContent?.Font ?? g.Art.Font, h, PartyToolsContext.For(player, settings, raceHack, isCotab ? CotabProgram() : null, sotsbMenu?.Training)) : null,
    PartyWatch = (party, fighting) => partyWatch.Tick(party, fighting, settings, player?.Game()?.Kit is { Program: GoldBox.Core.Game.FightProgram.Cotab, Sotsb: false } ck ? ck.Recalculate
        : gameKind == ClientGameKind.Sotsb ? player?.Game()?.Vm.SotsbStatRecalc ?? (_ => { }) : null), // SotSB: tpov_0151:2141, never PoR's weight word
    Info = new InfoPanels(g.Art.Font, host, player!.Resources, () => settings.CombatInfo, () => settings.PartyHud)
    {
        Fight = player.FightView,
        Party = () => g.Memory.Party,
    },
};

// The main menu (backlog step 17): with no game named, and when the game named cannot be played (its problem shown).
// A pick starts the Client again into that game (a fresh process rather than a second game in this one).
string? menuProblem = problem is not null && options.ModuleDirectory is null ? problem : null;
// The update screen's restart: the same command line.
void Restart() => StartAgain(args);
// The main menu's picks: the command line without the arguments that name a game or a start, plus the pick's.
void RestartInto(params string[] extra)
{
    var again = new List<string>();
    for (int i = 0; i < args.Length; i++)
    {
        if (args[i] is "--game" or "--module" or "--amiga" or "--save" or "--area" or "--at")
            i++;
        else if (args[i] is not ("--last" or "--characters"))
            again.Add(args[i]);
    }
    StartAgain([.. again, .. extra]);
}
void StartAgain(IReadOnlyList<string> again)
{
    var self = Environment.ProcessPath;
    if (self is null)
        return;
    var start = new System.Diagnostics.ProcessStartInfo(self) { UseShellExecute = false };
    // Under `dotnet GoldBox.Client.dll` (play.sh) the process is dotnet: start the same assembly again.
    if (Path.GetFileNameWithoutExtension(self).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        start.ArgumentList.Add(typeof(GoldBoxGame).Assembly.Location);
    foreach (var a in again)
        start.ArgumentList.Add(a);
    try
    {
        System.Diagnostics.Process.Start(start);
    }
    catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException)
    {
        Console.Error.WriteLine($"could not start again ({e.Message}): start the Client by hand");
    }
}
// The controls screen's MAIN MENU row in a game: the Client starts again with no game named (the main menu).
void BackToMainMenu(IScreenHost host)
{
    RestartInto();
    host.Quit();
}
IScreen MainMenu(IScreenHost host) => new MainMenuScreen(host, settings,
    play: id =>
    {
        RestartInto("--game", settings.Games[id].Folder!);
        host.Quit();
    },
    characters: id =>
    {
        RestartInto("--game", settings.Games[id].Folder!, "--characters");
        host.Quit();
    },
    options: () => new ControlsScreen(MainMenuScreen.Font, host)
    {
        BackLabel = "BACK TO THE MENU",
        Options = optionGroups is { Count: > 0 } groups ? () => new OptionsScreen(MainMenuScreen.Font, host, groups) : null,
    },
    problem: menuProblem,
    // CONTINUE: the last game with its newest save (backlog step 17, s169).
    resume: (id, save) =>
    {
        RestartInto("--game", settings.Games[id].Folder!, "--save", save);
        host.Quit();
    },
    // Each game's title picture from the module this build imported (none when not imported), dimmed in a run of its own.
    title: id => settings.Games.TryGetValue(id, out var entry)
        ? MenuTitles.Load(entry, ClientSettings.ModuleCacheFolder, settings.ArtChoice) : null,
    titleRun: rgb =>
    {
        int run = palette.Reserve("menu-title");
        palette.SetRun(run, rgb);
        return run;
    });

using var window = new GoldBoxGame(
    host =>
    {
        if (showMainMenu || menuProblem is not null)
            return MainMenu(host);
        if (pod is not null)
            return PodScreenFor(pod, host);
        if (partyMenu is not null && player is not null && menuContent is not null)
        {
            var menu = MenuScreen(partyMenu, host);
            // The main menu's CHARACTER MANAGER: this game's party menu with the manager over it (no introduction).
            if (options.Characters)
            {
                host.Push(menu);
                return CharactersFor(host);
            }
            // Curse: the introduction tpov_0039:0632 unless ParamStr(1) is the program's start word (root:0169), then
            // the title menu (the flow's first request, PartyMenuFlow.CotabTitleMenu) on the menu's screen.
            if (isCotab)
            {
                if (!GoldBox.Core.Game.CotabTitle.PlaysIntro(GoldBox.Core.Game.CotabTitle.ParamStr(player.ProgramWord, 1),
                        cotabTexts.GetValueOrDefault(GoldBox.Data.Cotab.CotabTextCatalog.StartWordKey))
                    || CurseIntroScreen(host, host.Pop) is not { } curseIntro)
                    return menu;
                host.Push(menu);
                return curseIntro;
            }
            // SotSB: the title tpov_0047:0571 unless ParamStr(1) is the start word (root:0000), then the title menu
            // (the flow's first request, PartyMenuFlow.SotsbTitleMenu).
            if (gameKind == ClientGameKind.Sotsb)
            {
                if (!GoldBox.Core.Game.CotabTitle.PlaysIntro(GoldBox.Core.Game.CotabTitle.ParamStr(player.ProgramWord, 1),
                        cotabTexts.GetValueOrDefault("PartyMsg.StartWord"))
                    || SotsbTitleScreen(host, host.Pop) is not { } sotsbTitle)
                    return menu;
                host.Push(menu);
                return sotsbTitle;
            }
            // The introduction first (GAME.OVR 0x6FB: logo, title, credits), as the program runs it before the code
            // wheel and the party menu. A start from a save or an area skips it, as the program's debug start does, and
            // so does the start word when it is the program's debugging word (START 0x116: ParamStr(1) equal skips the
            // introduction and the code wheel; DOSBox-X s24, START STING: straight to the party menu).
            if (clientArt is null || GoldBox.Client.Play.HallScreens.IsProgramWord(player.Resources.HallTexts, player.ProgramWord))
                return menu;
            // Best / Amiga with the Amiga intro's pages: the Amiga intro (its credits panels and the painting, faded).
            if (clientArt.AmigaIntroPages() is { } pages)
            {
                host.Push(menu);
                // Song 1 plays while the intro runs and stops after it (hunk 10 +0x580 / +0x59A, docs/re/sound.md section 5.3).
                audio?.PlaySong(1);
                return new AmigaIntroScreen(pages, palette, host) { Done = () => audio?.PlaySong(0) };
            }
            var logo = clientArt.IntroLogo();
            var titlePage = clientArt.IntroTitle();
            var intro = new IntroScreen(logo, logo is null ? 0 : palette.Base(logo.PaletteRgb),
                titlePage, titlePage is null ? 0 : palette.Base(titlePage.PaletteRgb), menuContent.Font,
                i => menuProgram?.Texts.GetValueOrDefault("Intro." + i.ToString(System.Globalization.CultureInfo.InvariantCulture)), host);
            if (intro.Empty)
                return menu;
            host.Push(menu);
            return intro;
        }
        if (game is null || player is null)
            return null;
        char letter = options.Area is null ? ClientOptions.SlotOf(options.Save ?? "A") : 'A';
        var explore = ExploreFor(game, letter, host);
        // Best / Amiga: the title painting first (any key, button or click goes on to the game).
        if (clientArt?.Title() is not { } title)
            return explore;
        host.Push(explore);
        return new TitleScreen(title, palette.Base(title.PaletteRgb), host);
    },
    ClientSettings.LoadBindings(), options.Scale)
{
    Problem = problem,
    GameTitle = showMainMenu ? "OpenGoldBox" : ClientGame.Title(gameKind),
    Stretch43 = settings.Stretch43,
    Scaling = settings.ScalingChoice,
    ShrinkToFit = settings.ShrinkToFit,
    Palette = palette,
    PadChoice = settings.PadChoice,
};
window.Input.SkipPauses = settings.SkipPauses;
ReadableFontFor(menuContent?.Font, settings.ReadableFont);
windowRef = window;
// The party HUD first (beside the frame), then the automap (docs/info-panels.md, docs/automap.md).
// At the party menu (start-up or after a wipe) the strip shows that menu's party and the automap panel nothing: the
// game in memory there is a destroyed one, or none.
var partyHud = new PartyHud(() => game?.Art.Font ?? menuContent?.Font, () => settings.PartyHud,
    () => PartyHud.PartyShown(menuFlow?.Party, game?.Memory.Party, player?.FightView.Fight), () => player?.Resources,
    () => menuFlow is not null ? null : player?.FightView.Active == true ? player.FightView.Current : game?.Memory.Party?.Current);
window.SidePanels.Add(partyHud.Picture);
window.SidePanels.Add(() => menuFlow is not null ? null : automap?.Panel(clientArt?.Overland));
window.Hotkeys.Add((top, input) => debug.Hotkey(top, input, window, menuContent?.Font ?? game?.Art.Font));
window.Hotkeys.Add((top, input) =>
{
    if (launchCheck is not { IsCompleted: true } done)
        return false;
    launchCheck = null;
    if (!done.IsCompletedSuccessfully || done.Result.Outcome != GoldBox.Client.Updates.UpdateCheckOutcome.Available)
        return false;
    window.Push(UpdateScreenFor(menuContent?.Font ?? game?.Art.Font ?? MainMenuScreen.Font, window, done.Result));
    return true;
});
window.Input.AmigaAltKeys = settings.AmigaAltKeys;
AmigaView.GridOffText = settings.AmigaGridOffText;
window.Input.ToggleSound = () =>
{
    soundSetting.ToggleMute();
    PodClientWiring.Sound?.ToggleSound(); // PoD root:6887's Ctrl-S on its own sound mode (null outside PoD)
};
if (audio is not null) // does nothing but on a SotSB Amiga sound
    window.Input.ToggleMusic = audio.SotsbToggleMusic; // SotSB Amiga's Ctrl-T h0:31e56 (sound.md section 10.1)
if (player is not null)
    player.Quit = window.Exit;
window.Run();
runner.Dispose();
audio?.Dispose();
return problem is null ? 0 : 1;
