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
//   closes; the Client opens the party menu again instead (standard since s207).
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
GoldBox.Core.Game.RaceLimitCheat.IgnoreWhen(() => settings.IgnoreRaceLimits); // before any game thread starts: they inherit it
GoldBox.Core.Game.PorKnights.OfferWhen(() => settings.PaladinsAndRangers);
// Settings from before s168 held one game folder and one Amiga folder: into the game library (backlog step 17).
if (settings.MigrateLibrary(GameLibraryScan.AmigaGame))
    settings.Save();
if (options.Stretch43 is not null
    || options.Art is not null || options.Sound is not null || options.AnimationSpeed is not null
    || options.DebugTools is not null || options.KeyHints is not null)
{
    settings.KeyHints = options.KeyHints ?? settings.KeyHints;
    settings.DebugTools = options.DebugTools ?? settings.DebugTools;
    if (options.AnimationSpeed is { } anim)
        settings.AnimationSpeedChoice = anim;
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
            // A game the engine knows but cannot host yet (none now): refused, not taken as PoR's.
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
bool gameFolderIsGtsf = options.ModuleDirectory is null && !string.IsNullOrWhiteSpace(gameDir) && Directory.Exists(gameDir)
    && GoldBox.Data.Games.GameDetector.Detect(gameDir).Game == GameProfiles.Gtsf;
// Secret of the Silver Blades' folder: imported into the cache as Curse's (PorModuleCache, sotsb-); playable since s157
// (GameModule.Playable). The folder also gives the
// recalculations their data segment (SotsbProgram.RecalcFor: a module does not carry it).
bool gameFolderIsSotsb = options.ModuleDirectory is null && !string.IsNullOrWhiteSpace(gameDir) && Directory.Exists(gameDir)
    && GoldBox.Data.Games.GameDetector.Detect(gameDir).Game == GoldBox.Data.Games.GameProfiles.Sotsb;
// Pools of Darkness's folder: its Amiga disks give the Amiga sound and art (PodModule.Open imports them into the cache).
bool gameFolderIsPod = options.ModuleDirectory is null && !string.IsNullOrWhiteSpace(gameDir) && Directory.Exists(gameDir)
    && GoldBox.Data.Games.GameDetector.Detect(gameDir).Game == GameProfiles.Pod;
// Champions of Krynn's folder: its Amiga disks give the Amiga art (CokImporter) and sound (CokAmigaSoundImport, into the cached module).
bool gameFolderIsCok = options.ModuleDirectory is null && !string.IsNullOrWhiteSpace(gameDir) && Directory.Exists(gameDir)
    && PorModuleCache.IsCok(gameDir);
bool gameFolderIsDkk = options.ModuleDirectory is null && !string.IsNullOrWhiteSpace(gameDir) && Directory.Exists(gameDir)
    && GoldBox.Data.Games.GameDetector.Detect(gameDir).Game == GameProfiles.Dkk;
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
        // SotSB's Amiga disks (s160): the art overlay (docs/re/sotsb-amiga-art.md) and the Amiga sound (sound.md section 10).
        if (SettingToggle.LooksLikeSotsbAmiga(amigaDir) is { } why)
        {
            Console.Error.WriteLine($"Amiga folder {amigaDir}: {why}: DOS art only");
            amigaDir = null;
        }
    }
    else if (gameFolderIsPod)
    {
        // PoD's Amiga disks: the Amiga sound (s214, docs/re/sound.md section 12) and the Amiga art (s215, drawn when the
        // art setting asks for it: --art amiga; Best is DOS for PoD, pod-amiga-art.md section 4).
        if (SettingToggle.LooksLikePodAmiga(amigaDir) is { } why)
        {
            Console.Error.WriteLine($"Amiga folder {amigaDir}: {why}: DOS art and sound only");
            amigaDir = null;
        }
    }
    else if (gameFolderIsCok)
    {
        if (SettingToggle.LooksLikeCokAmiga(amigaDir) is { } why)
        {
            Console.Error.WriteLine($"Amiga folder {amigaDir}: {why}: DOS art and sound only");
            amigaDir = null;
        }
    }
    else if (gameFolderIsDkk)
    {
        // Death Knights' Amiga disks: the art and the sound (sound.md section 15).
        if (SettingToggle.LooksLikeDkkAmiga(amigaDir) is { } why)
        {
            Console.Error.WriteLine($"Amiga folder {amigaDir}: {why}: DOS art and sound only");
            amigaDir = null;
        }
    }
    else if (gameFolderIsGtsf)
    {
        // Gateway's Amiga disks: the art (gtsf-art.md section 3) and the sound (sound.md section 17).
        if (SettingToggle.LooksLikeGtsfAmiga(amigaDir) is { } why)
        {
            Console.Error.WriteLine($"Amiga folder {amigaDir}: {why}: DOS art and sound only");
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
GoldBox.Data.Pod.PodGame? podGame = null; // Pools of Darkness's running game (its own rules host)
IGameSession? Running() => (IGameSession?)game ?? podGame;
ClientPlayer? player = null;
ClientAudio? audio = null;
AutomapSession? automap = null; // QoL automap (lane B): its state in the engine save's qol section
var raceHack = new RaceHackStore(); // the race hack's races (docs/party-tools.md section 5), in the qol section too
// The debug tools (lane J, docs/debug-tools.md): read only with DEBUG TOOLS on.
var debug = new DebugSession(settings, runner, Running, () => player?.FightView);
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
// The PoR family game's module (PoR, Curse, SotSB): its start menu, hall, loads, recalculations and title screens.
PorFamilyModule? module = null;
// The game this run plays, its saves folder and family of flows (ModuleShell).
var shell = ModuleShell.Of((GameProfile?)null);
PorViewArt? menuContent = null;
// The journal entry from the player's own PDF (docs/journal.md): the game's id (null: a module of no known game, no
// printed journal) and, once the game is known, its reader.
string? journalGame = null;
GoldBox.Client.Paper.JournalReader? journalReader = null;
bool podJumped = false; // --area has been used (PodScreenFor)
GoldBox.Core.Explore.TextFont? podTextFont = null; // PoD's 8X8D0 font once a PoD game runs (PodScreenFor)
byte[]? amigaIconPairs = null; // the Amiga program's icon pair bytes, for the character manager's DOS ⇄ Amiga moves
PorProgramData? menuProgram = null;
GoldBox.Core.Game.BaseItemTable? menuItems = null;
string? problem = null;
// Problems this run's import found in the game folder (ImportNoticeScreen).
var importWarnings = new List<string>();
Func<PartyMenuFlow>? makeFlow = null;
PartyMenuFlow? hallFlow = null;
// The start-up party menu's flow (or the one after a wipe) while that menu is in front; null in a game. The side panels
// read it: the party HUD shows this menu's party, not the destroyed game's (docs/info-panels.md).
PartyMenuFlow? menuFlow = null;
// A load in the game: the slot and the hook called with the loaded game before its entry runs.
Func<char, Action<PorGame>, PorGame>? loadSlot = null;
// Pools of Darkness: its own rules host (PodModule, PodGame) behind the same player and screens as every game.
PodModule? pod = null;
try
{
    pod = showMainMenu ? null : PodModule.Open(options, gameDir, ClientSettings.ModuleCacheFolder,
        gameFolderIsPod ? amigaDir : null, importWarnings.Add)
        ?? DqkModule.Open(options, gameDir, ClientSettings.ModuleCacheFolder, importWarnings.Add); // The Dark Queen on Pools' host
}
catch (Exception e) when (e is IOException or InvalidDataException or FormatException or ArgumentException or UnauthorizedAccessException
                               or GoldBox.Data.Dax.DaxFormatException)
{
    problem = "could not load the game files: " + e.Message; // a damaged game folder: the main menu says so
}
if (showMainMenu || problem is not null)
{
    // The main menu: no game loaded.
}
else if (pod is not null)
{
    shell = ModuleShell.Of(pod.Content.Game);
    journalGame = pod.Content.Game?.Id;
}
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
                return PorModuleCache.Ensure(gameDir!, ClientSettings.ModuleCacheFolder, warn: importWarnings.Add);
            try
            {
                return PorModuleCache.Ensure(gameDir!, ClientSettings.ModuleCacheFolder, amigaDir, importWarnings.Add);
            }
            catch (Exception e) when (e is GoldBox.Data.Dax.DaxFormatException or FormatException or IOException)
            {
                // A broken or other Amiga version: play with the DOS art rather than not at all.
                Console.Error.WriteLine($"Amiga art not imported ({e.Message}): DOS art only");
                return PorModuleCache.Ensure(gameDir!, ClientSettings.ModuleCacheFolder, warn: importWarnings.Add);
            }
        }
        var moduleDir = options.ModuleDirectory ?? ImportGame();
        if (gameFolderIsCok && amigaDir is not null
            && GoldBox.Data.Module.Cok.CokAmigaSoundImport.AddToCache(amigaDir, moduleDir) is { } noAmigaSound)
            Console.Error.WriteLine($"Amiga sound not imported ({noAmigaSound}): DOS sound only");
        if (gameFolderIsDkk && amigaDir is not null
            && GoldBox.Data.Module.Dkk.DkkAmigaSoundImport.AddToCache(amigaDir, moduleDir) is { } noDkkSound)
            Console.Error.WriteLine($"Amiga sound not imported ({noDkkSound}): DOS sound only");
        // --unplayable (developer): a module the host does not play yet opened as content, for smoke tests.
        IGameContent content = options.Unplayable ? GameModule.OpenContent(moduleDir) : GameModule.Open(moduleDir);
        Console.Error.WriteLine($"content: {content.Origin}");
        shell = ModuleShell.Of(content.Game);
        journalGame = content.Game?.Id;
        // The game's own wiring: Curse's (CotabModule), SotSB's (SotsbModule), PoR's.
        var family = PorFamilyModule.For(shell, content, options, gameDir, gameFolderIsSotsb, CotabProgram);
        module = family;
        // The player's own saves: each game's in a folder of its own, so a PoR save never loads into Curse or SotSB.
        string ownSaves = shell.SavesFolder(ClientSettings.SavesFolder);
        var art = PorViewArt.Load(content);
        menuContent = art;
        amigaIconPairs = content.AmigaIconPairs();
        family.UseEffectLabels();
        // The art setting (Original DOS / Best / Amiga) applies before the area entry loads its wall sets.
        clientArt = new ClientArt(content, art, palette, settings.ArtChoice);
        // The list routine's window top after start-up (DOS 1, Amiga 0): a change of art later keeps the running value.
        sharedHighlight.ListTop = MenuHighlight.DosListTop;
        clientArt.Changed = c =>
        {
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
            Features = GoldBox.Data.Module.ModuleFeatures.Of(content), // the manifest's features block (step 18c)
            PlaySong = PlayAmigaSong,
            ProgramWord = options.StartWord, // --param (dev flag, this session only)
        };
        player.Journal.Follow(Running, player.Qol); // the journal (docs/journal.md), standard since s207
        player.Quests.Follow(Running, player.Qol);
        player.Bestiary.Follow(Running, player.Qol);
        // The Amiga pages' wordings and pens (s43): the program's menu spelling, its own strings and call-site pens.
        // Then the words of SotSB's Alter > Level (DIFFICULTY on; lane G), in its program's own spelling (DS:0429 /
        // DS:0452), which PoR's lines lack: the first spelling of a word wins, so PoR's words keep theirs.
        var endArt = clientArt;
        player.EndArt = (disk, block) => endArt.Pictures.Find("FINAL", block, disk, anyDisk: true);
        player.RecoveryArt = clientArt.Overland;
        player.InstallPaging();
        automap = new AutomapSession(settings, player.Qol, features: player.Features);
        runner.Answered = player.MenuEnded; // every program menu clears VM $4AFF at its end (0x2CFAD)
        runner.Asking = player.MenuAsked;   // and draws the loaded picture on every pass while it is set (0x2CDD6)
        // Sound (docs/re/sound.md): the program's driver data from the content, on the device the setting names.
        audio = content.Game == GameProfiles.Gtsf ? ClientAudio.OpenPod(ClientAudio.Parse(settings.Sound), curse: content.CotabAmigaSound())
            : ClientAudio.Open(content.Sound(), ClientAudio.Parse(settings.Sound), content.AmigaSound(), content.CotabAmigaSound(),
            content.SotsbAmigaSound(),
            cokAmiga: rate => content.CokAmigaSound() is { } c ? new GoldBox.Core.Sound.CokAmigaSound(c, rate)
                : content.Game == GameProfiles.Dkk && GoldBox.Data.Module.Dkk.DkkAmigaSoundImport.FromModule(content.Origin) is { } dk
                    ? new GoldBox.Core.Sound.DkkAmigaSound(dk, rate) : null);
        Console.Error.WriteLine($"sound: {(audio?.Device ?? audio?.PodDevice)?.ToString().ToLowerInvariant() ?? "off"}");
        if (audio is not null)
        {
            // Champions: every sound through one place, as its sound unit's command numbers (sound.md section 13.7).
            player.Sound = content.Game == GameProfiles.Gtsf ? new GtsfClientSound(audio, content.Origin)
                : content.Game == GameProfiles.Dkk // music and effects in turn (sound.md section 15)
                ? new DkkClientSound(audio, song => GoldBox.Data.Module.Dkk.DkkSound.Song(content.Origin, song))
                : family is CokModule ? new CokClientSound(audio, content.CokMusic) : audio;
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
        // The saves (docs/saves-qol.md): the save list page, slots A–Z, backups and autosaves.
        player.Saves = new SaveBook(settings, ownSaves)
        {
            OriginalSlot = l => ClientOptions.ResolveSave(l.ToString(), ownSaves, content.SaveFolder),
            ModuleArea = content is GoldBox.Data.Module.GameModule pm ? pm.AreaDocument : null,
        };
        player.Saves.Register(player.Qol);
        // Before the game is made: a start with --save (the main menu's Continue) hands the save's sections back then.
        raceHack.Register(player.Qol);
        var weaponPlayer = player;
        WeaponSetQol.Register(player.Qol, () => weaponPlayer.PartyMembers);
        player.RegisterPorVault(content.VmProfile);
        player.Autosaves = new Autosave(settings);
        player.FightStarting = player.Autosaves.FightStarting;
        player.DebugOn = () => settings.DebugTools; // the START WORD row only with DEBUG TOOLS (s207)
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
            reset: () => { }); // a load without the section, or an area jump, keeps the chosen level
        player.Qol.NewGameStarted = () => settings.ResetDifficulty(); // a new game starts at the module's difficulty.default (s207)
        var who = new PorPlayer(player, player, player, player, FightMenu: player.Chooser, QuickFight: true, Qol: player.Qol,
            Difficulty: () => settings.DifficultyFor(player.Features), // never null: none chosen or not allowed reads as the module's default
            ConfigureVm: family.ConfigureVm,
            KeepCastSpells: ShellStandards.KeepCast(player.Features), OwnSaves: ownSaves); // rest re-memorising, the game's own state (step 18c)
        // The game seeds its generator from the DOS clock at start-up.
        uint seed = options.Seed ?? (uint)Environment.TickCount64;
        GoldBox.Data.Por.PorGame.CombatSeed = options.CombatSeed;
        string? savePath = null;
        // The menu pages' item types (Curse and SotSB: the content's ITEMS table, PoR's codec, records/itemTypes.json),
        // and PoR's party menu tables, checked before anything is wired.
        var items = family.MenuItems();
        family.Prepare(startAtMenu, program, items);
        PorGame WithSound(PorGame g)
        {
            g.Loop.Sound = player.Sound;
            g.Encounter.Sound = player.Sound;
            player.ShowOutsideEffects(g);
            // Curse ADDNPC's slot pictures belong to the game that loaded them; a Curse Load loads its NPC members' own
            player.FightView.ResetPartySlotIcons(g.CotabLoaded ? g.Memory.Party?.Members : null, g.Memory.Disk);
            // The Amiga program's INPUTSTR and text COMPARE under the Amiga pages (read live: the art may change).
            automap?.Attach(g);
            return g;
        }
        var roster = new PorRoster(Path.Combine(ClientSettings.SavesFolder, "characters"));
        // The roster keeps every character: the programs' roster deletes on Save, Load and Drop are not followed
        // (ROSTER DELETES removed, user s193).
        // Curse's roster: the program's own NAME.GUY / .SWG / .FX files in a folder of their own (beside Curse's saves).
        string cotabRoster = Path.Combine(ownSaves, "characters");
        // ADD FROM WHERE: the other games' rosters in the Client and the character manager.
        var addFrom = new AddRosters
        {
            PorSaves = ClientSettings.SavesFolder,
            PorModuleSaves = AddRosters.ModuleSaves(ClientSettings.ModuleCacheFolder, GameProfiles.Por.Id),
            CotabRoster = Path.Combine(ModuleShell.Of(GameProfiles.Cotab).SavesFolder(ClientSettings.SavesFolder), "characters"),
            Library = new GoldBox.Characters.CharacterLibrary(GoldBox.Characters.CharacterPaths.Library),
            AmigaIconPairs = amigaIconPairs,
        };
        IReadOnlyList<char> Slots() => [.. "ABCDEFGHIJ".Where(l => ClientOptions.ResolveSave(l.ToString(), ownSaves, content.SaveFolder) is not null)];
        string SlotPath(char slot) => player.Saves.PathOf(slot)
            ?? ClientOptions.ResolveSave(slot.ToString(), ownSaves, content.SaveFolder)
            ?? throw new FileNotFoundException($"save {slot} not found");
        menuItems = items;
        family.Wire(new PorFamilyWiring
        {
            Runner = runner,
            Player = player,
            Art = art,
            Who = who,
            Seed = seed,
            Program = program,
            Roster = roster,
            CotabRoster = cotabRoster,
            AddFrom = addFrom,
            Champions = new DkkChampions(ClientSettings.SavesFolder, settings.ReadyFolder(GameProfiles.Cok.Id),
                AddRosters.ModuleSaves(ClientSettings.ModuleCacheFolder, GameProfiles.Cok.Id)),
            OwnSaves = ownSaves,
            Slots = Slots,
            SlotPath = SlotPath,
            Highlight = sharedHighlight,
            WithSound = WithSound,
            Game = () => game,
            SetGame = g => game = g,
            PartyPages = menuContent is not null,
            PlaySong = PlayAmigaSong,
            ClientArt = clientArt,
            Palette = palette,
            Audio = () => audio,
        });
        makeFlow = family.MakeFlow;
        hallFlow = family.HallFlow;
        loadSlot = family.LoadSlot;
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
        // The entry runs on the logic thread, so its menus or text (if any) wait for the window; the game is handed over
        // before it runs (the player's hosts read it: an entry may open the hall).
        if (!startAtMenu)
        runner.Start(() =>
        {
            game = options.Area is { } script && options.At is var (x, y, f)
                ? family.Enter(script, x, y, f)
                : family.FromSave(savePath!);
        });
        if (runner.Fault is { } fault)
            throw fault;
        if (game is null && runner.Pending is null && !startAtMenu)
            throw new InvalidOperationException("the area entry did not finish");
        if (game is not null)
            Console.Error.WriteLine($"area: script {game.Vm.CurrentScript} map {game.Loop.Map?.Id} at {game.Memory.Position.X},{game.Memory.Position.Y}; entry {(runner.Pending is null ? game.EntryRun.Reason.ToString() + (game.EntryRun.Message is { } em ? ": " + em : "") : "waiting for the player")}");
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
if (journalGame is not null)
    journalReader = new GoldBox.Client.Paper.JournalReader(settings, journalGame, options.ModuleDirectory is null ? gameDir : null);
IReadOnlyList<OptionGroup> optionGroups = OptionGroups.Build(settings, new OptionHooks
{
    Animation = s =>
    {
        runner.AnimationSpeed = s;
        if (audio is not null)
            audio.Instant = s == AnimationSpeed.Instant;
    },
    RunningAmigaFolder = startAmigaSetting,
    UpdateScreen = (font, host) => UpdateScreenFor(font, host),
    Scaling = v => { if (windowRef is not null) windowRef.Scaling = v; },
    ShrinkToFit = v => { if (windowRef is not null) windowRef.ShrinkToFit = v; },
    Stretch = v => { if (windowRef is not null) windowRef.Stretch43 = v; },
    SkipPauses = v => { if (windowRef is not null) windowRef.Input.SkipPauses = v; },
    Font = v =>
    {
        ReadableFontFor(menuContent?.Font, v);
        ReadableFontFor(podTextFont, v);
        if (windowRef is not null)
            windowRef.ClearLetters = v == FontChoice.Clear;
    },
    Debug = debug.Apply,
    Pads = () => windowRef?.Pads ?? [],
    PadState = i => windowRef?.PadState(i) ?? default,
    ActivePad = () => windowRef?.ActivePad,
    PadChoice = c => { if (windowRef is not null) windowRef.PadChoice = c; },
});
GoldBox.Client.Screens.KeyHints.Settings = settings; // option KEY HINTS (decided s135)
PartyQol.Settings = settings; // lanes E and H (docs/party-tools.md)
// The running module's features (step 18c) behind the process-wide weapon sets switch (rest memorising is per game).
WeaponSetQol.Allowed = () => player?.Features.WeaponSets ?? true;
SettingToggle.DifficultyModule = () => player?.Features; // the OPTIONS row's default and fixed level (s207)
// SotSB, CoK and PoD: the row reads and sets the running game's own level (camp Alter > LEVEL's), one value (s210)
SettingToggle.DifficultyGame = () => podGame is { } pg ? GoldBox.Core.Game.DifficultyRule.Pod(pg.Memory)
    : game is { } sg && sg.Content.Game == GameProfiles.Sotsb ? new GoldBox.Core.Game.DifficultyRule(() => sg.SotsbLevel, l => sg.SotsbLevel = l)
    : game is { } cg && (cg.IsDkk || cg.Content.Game == GameProfiles.Cok) ? new GoldBox.Core.Game.DifficultyRule(() => cg.CokLevel, l => cg.CokLevel = l)
    : null;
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
    CharactersScreenFor(host, SotsbTransfer());
IScreen CharactersScreenFor(IScreenHost host, (byte[] Ds, GoldBox.Core.Game.SotsbRecalc? Recalc)? sotsbTransfer) =>
    new CharactersScreen(menuContent?.Font ?? podTextFont ?? MainMenuScreen.Font, host, new GoldBox.Characters.CharacterLibrary(GoldBox.Characters.CharacterPaths.Library),
        Path.Combine(ClientSettings.SavesFolder, "characters"), ClientSettings.SavesFolder, RulesCheck())
    {
        Context = new GoldBox.Characters.TransferContext { Cotab = CotabProgram(), AmigaIconPairs = amigaIconPairs, PodRecalcs = PodRecalcs(),
            SotsbDs = sotsbTransfer?.Ds, SotsbRecalc = sotsbTransfer?.Recalc,
            DkkRecalc = DkkChampions.Recalculations(module?.Content, DkkFolder()),
            DqkRecalc = DqkDeathKnights.Recalculations(pod?.Content, settings.ReadyFolder(GameProfiles.Dqk.Id)) },
        SpellName = player!.Resources.SpellName,
        ItemName = it => GoldBox.Core.Game.ItemNames.Compose(it, player!.Resources.ItemWord, cotab: player.Resources.CotabItemNames, sotsb: player.Resources.SotsbItemNames, pod: player.Resources.PodItemNames, cok: player.Resources.CokItemNames).Trim(),
        CotabCheck = CotabProgram() is { } cp ? new GoldBox.Characters.CotabRulesCheck(cp) : null,
        CokCheck = CokRulesCheck,
        DkkCheck = DkkRulesCheck,
        GtsfCheck = GatewayRulesCheck,
        SotsbCheck = () => RulesOn(GameProfiles.Sotsb, GoldBox.Characters.SotsbCharacterCodec.FormatId, d => new GoldBox.Data.Games.SotsbGameDirectory(d), GoldBox.Characters.SotsbRulesCheck.For),
        PodCheck = () => RulesOn(GameProfiles.Pod, GoldBox.Characters.PodCharacterCodec.FormatId, d => new GoldBox.Data.Games.PodGameDirectory(d), GoldBox.Characters.PodRulesCheck.For),
        CokNames = player.Resources.CokItemNames && module?.Content.Game != GameProfiles.Dkk,
        DkkNames = module?.Content.Game == GameProfiles.Dkk,
        NamesFormat = module?.Content.Game is not { } running ? null
            : running == GameProfiles.Cotab ? GoldBox.Characters.CotabCharacterCodec.FormatId
            : running == GameProfiles.Gtsf ? GoldBox.Characters.GtsfCharacterCodec.FormatId
            : running == GameProfiles.Sotsb ? GoldBox.Characters.SotsbCharacterCodec.FormatId
            : running == GameProfiles.Pod ? GoldBox.Characters.PodCharacterCodec.FormatId : null,
        GameSaves = [.. ModuleShell.All.Select(s => s.SavesFolder(ClientSettings.SavesFolder))],
        GameFolders = GameFolders(),
    };
// Death Knights of Krynn's folder: this run's when it is Death Knights', else the library's.
string? DkkFolder() => gameFolderIsDkk ? gameDir : settings.ReadyFolder(GameProfiles.Dkk.Id);
// The game folders the character manager reads and writes original character files in: each game's library folder
// (backlog step 17), this run's folder for its own game.
Dictionary<string, string> GameFolders()
{
    var d = new Dictionary<string, string>();
    string? por = shell.Game == GameProfiles.Por && options.ModuleDirectory is null && !string.IsNullOrWhiteSpace(gameDir) ? gameDir
        : settings.ReadyFolder(GameProfiles.Por.Id);
    if (por is not null)
        d[GoldBox.Characters.PorCharacterCodec.FormatId] = por;
    if (CotabFolder() is { } cotab)
        d[GoldBox.Characters.CotabCharacterCodec.FormatId] = cotab;
    if (GatewayFolder() is { } gateway)
        d[GoldBox.Characters.GtsfCharacterCodec.FormatId] = gateway;
    string? cok = shell.Game == GameProfiles.Cok && options.ModuleDirectory is null && !string.IsNullOrWhiteSpace(gameDir) ? gameDir
        : settings.ReadyFolder(GameProfiles.Cok.Id);
    if (cok is not null)
        d[GoldBox.Characters.CokCharacterCodec.FormatId] = cok;
    if ((gameFolderIsSotsb ? gameDir : settings.ReadyFolder(GameProfiles.Sotsb.Id)) is { } sotsb)
        d[GoldBox.Characters.SotsbCharacterCodec.FormatId] = sotsb;
    if ((gameFolderIsPod ? gameDir : settings.ReadyFolder(GameProfiles.Pod.Id)) is { } pools)
        d[GoldBox.Characters.PodCharacterCodec.FormatId] = pools;
    if (DkkFolder() is { } dkk)
        d[GoldBox.Characters.DkkCharacterCodec.FormatId] = dkk;
    if ((options.ModuleDirectory is null && pod?.Content.Game == GameProfiles.Dqk ? gameDir : settings.ReadyFolder(GameProfiles.Dqk.Id)) is { } dqk)
        d[GoldBox.Characters.DqkCharacterCodec.FormatId] = dqk;
    return d;
}
// Champions of Krynn's rules for the character manager's check: this run's module when it is Champions', else the
// library's game folder.
GoldBox.Characters.IRulesCheck? CokRulesCheck()
{
    var tables = (module?.Content is { } running && running.Game == GameProfiles.Cok ? CokModule.ModuleTables(running) : null)
        ?? CokModule.FolderTables(GameFolders().GetValueOrDefault(GoldBox.Characters.CokCharacterCodec.FormatId));
    return tables is { } t ? new GoldBox.Characters.CokRulesCheck(t.Ds, t.Recalc, t.Training) : null;
}
// Death Knights of Krynn's, the same way.
GoldBox.Characters.IRulesCheck? DkkRulesCheck()
{
    if (module?.Content is { } running && running.Game == GameProfiles.Dkk && DkkModule.Tables(running) is { } t)
        return new GoldBox.Characters.CokRulesCheck(t.Ds, t.Recalc, t.Training);
    try
    {
        return DkkFolder() is { } dir && Directory.Exists(dir) ? GoldBox.Characters.CokRulesCheck.DkkFromGame(dir) : null;
    }
    catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException or GoldBox.Data.Dax.DaxFormatException
                                  or ArgumentException or IndexOutOfRangeException)
    {
        return null;
    }
}
// Silver Blades' or Pools of Darkness' rules for the character manager's check: this run's module or folder when it is that
// game's, else the library's folder.
GoldBox.Characters.IRulesCheck? RulesOn(GameProfile game, string format, Func<string, IGameContent> open, Func<IGameContent, GoldBox.Characters.IRulesCheck?> check)
{
    try
    {
        var content = module?.Content is { } running && running.Game == game ? running
            : game == GameProfiles.Pod && pod is not null ? pod.Content
            : GameFolders().GetValueOrDefault(format) is { } d ? open(d) : null;
        return content is null ? null : check(content);
    }
    catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException or GoldBox.Data.Dax.DaxFormatException
                                  or ArgumentException or IndexOutOfRangeException) // a damaged game folder: no check
    {
        return null;
    }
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
// SotSB's program for the character manager's Curse → SotSB move (s210: the context had none, so the move always
// asked for START.EXE): this run's folder when it is SotSB's, else the library's.
(byte[] Ds, GoldBox.Core.Game.SotsbRecalc? Recalc)? SotsbTransfer()
{
    string? dir = gameFolderIsSotsb ? gameDir : settings.ReadyFolder(GameProfiles.Sotsb.Id);
    if (dir is null)
        return null;
    try
    {
        var game = new GoldBox.Data.Games.SotsbGameDirectory(dir);
        return GoldBox.Data.Sotsb.SotsbProgram.Open(game) is { } p ? (p.Program.Ds.ToArray(), GoldBox.Data.Sotsb.SotsbProgram.RecalcFor(game)) : null;
    }
    catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException)
    {
        return null;
    }
}
// Gateway's folder: this run's when it is Gateway's, else the library's.
string? GatewayFolder() => gameFolderIsGtsf ? gameDir : settings.ReadyFolder(GameProfiles.Gtsf.Id);
GoldBox.Characters.IRulesCheck? GatewayRulesCheck()
{
    try
    {
        return GatewayFolder() is { } d
            && GoldBox.Characters.CotabProgram.FromContent(new GoldBox.Data.Games.GtsfGameDirectory(d)) is { } p
            ? new GoldBox.Characters.CotabRulesCheck(p) : null;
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
// QoL FONT: the readable glyphs on the game's one text font (every screen draws with it), or the game's own. Under the clear
// letters they stand where a text is partly covered.
// Pools of Darkness: the save (--save, the player's saves/pod/ first, then the module's; none: a new game through the
// introduction, title and start menu) on the shell's player and explore screen.
IScreen PodScreenFor(PodModule p, IScreenHost host, string? save)
{
    // PoD's own font (8X8D0 block 201, the module's copy); QoL FONT puts the readable glyphs on it.
    podTextFont ??= p.Content.ArtData(GoldBox.Data.Pod.PodFont.Container, GoldBox.Data.Pod.PodFont.Block) is { Length: > 0 } glyphs
        && (p.Content.Game == GameProfiles.Dqk ? GoldBox.Data.Dqk.DqkFont.Shell(glyphs) : glyphs) is { } rows && rows.Length % 8 == 0
        ? new GoldBox.Core.Explore.TextFont(rows) : null;
    ReadableFontFor(podTextFont, settings.FontChoice);
    if (!p.Attached)
    {
        // PoD Amiga's sound on the Amiga device: a game folder's needs its Amiga folder set (the cache keeps the file);
        // a --module plays its own.
        audio ??= ClientAudio.OpenPod(ClientAudio.Parse(settings.Sound), gameFolderIsPod && amigaDir is null ? null : p.AmigaSound);
        // The effect a sound call waits out (PodClientSound.PlaySample) ends only as buffers are filled, so the UI thread
        // keeps the audio serviced while it waits on the worker; without it every AI step waited its 3 s cap (s213).
        if (audio is not null)
            runner.ServiceWhileWaiting = audio.Update;
        p.UseEffectLabels();
        p.ArtChoice = () => settings.ArtChoice; // the art setting (--art): Amiga draws the module's art/amiga blocks
        Console.Error.WriteLine($"art: {ClientArt.Label(settings.ArtChoice)}");
        if (p.Content.Game == GameProfiles.Dqk) // Add and Load: Death Knights' characters
            p.DeathKnights = new DqkDeathKnights(ClientSettings.SavesFolder, DkkFolder(), AddRosters.ModuleSaves(ClientSettings.ModuleCacheFolder, GameProfiles.Dkk.Id));
        p.Attach(palette, ClientSettings.SavesFolder, audio, options.GameDirectory ?? gameDir,
            settings.Games.TryGetValue(GameProfiles.Sotsb.Id, out var sotsbEntry) ? sotsbEntry.Folder : null, // Load > Secret: SotSB's folder
            new GoldBox.Characters.CharacterLibrary(GoldBox.Characters.CharacterPaths.Library), // Add > Manager
            AddRosters.ModuleSaves(ClientSettings.ModuleCacheFolder, GameProfiles.Sotsb.Id)); // Add / Load > Secret: imported SotSB saves
    }
    // Each start and load has a player of its own with the engine's save features on it (the save book, autosave, journal,
    // automap), all in place before the game is made: the save it loads hands their sections back.
    GoldBox.Data.Pod.PodGame? made = null;
    var podPlayer = p.NewPlayer(runner, () => made, sharedHighlight);
    p.Features(podPlayer, () => made, settings, ClientSettings.SavesFolder);
    podPlayer.DebugOn = () => settings.DebugTools; // the START WORD row only with DEBUG TOOLS (s207; PoD s211)
    podPlayer.ProgramWord = player is { } before ? before.ProgramWord : options.StartWord; // kept over a Load
    var podRaces = RaceHackStore.For(podPlayer.Qol);
    WeaponSetQol.Register(podPlayer.Qol, () => podPlayer.PartyMembers);
    var podMap = new AutomapSession(settings, podPlayer.Qol, features: podPlayer.Features);
    // --area enters a script with save A's party, once: a load after it goes to its own place.
    var jump = podJumped ? null : options.Area;
    podJumped = true;
    if (jump is not null)
        save = "A";
    var g = made = p.NewGame(podPlayer, options.Seed ?? (uint)Environment.TickCount, save is null ? null : p.SavePath(save, ClientSettings.SavesFolder));
    if (jump is { } script && options.At is var (jumpX, jumpY, jumpFacing))
        g.JumpTo(script, jumpX, jumpY, jumpFacing);
    podMap.Attach(g);
    g.Memory.KeepCastSpells = ShellStandards.KeepCast(podPlayer.Features); // rest re-memorising, false empties the slot on PoD too
    podPlayer.Features.Enforce(GoldBox.Core.Game.DifficultyRule.Pod(g.Memory)); // a level the module does not allow: its default
    (podGame, player, automap) = (g, podPlayer, podMap); // the side panels and the debug tools read these
    var podFont = podTextFont ?? MainMenuScreen.Font;
    Console.Error.WriteLine($"PoD: save {save ?? "none"}, party {g.Memory.Party?.Members.Count ?? 0}");
    return p.NewScreen(g, podPlayer, runner, host, podFont, sharedHighlight, () => new ExploreScreenParts
    {
        // the GBC party tools on PoD's routines (docs/party-tools.md section 6c)
        PartyTools = h => settings.AnyPartyTool ? new PartyToolsScreen(MainMenuScreen.Font, h,
            PartyToolsContext.ForPod(g, settings, podRaces, id => g.Content.ModuleSpellNames() is { } n
                && id >= 1 && id <= n.Count ? n[id - 1] : null, podPlayer.RefreshRoster)) : null,
        OptionGroups = optionGroups,
        Sound = soundSetting,
        MainMenu = () => BackToMainMenu(host),
        LoadSave = slot =>
        {
            try
            {
                return PodScreenFor(p, host, slot.ToString());
            }
            catch (Exception e) when (e is IOException or FormatException or System.Text.Json.JsonException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"load {slot}: {e.Message}");
                return null;
            }
        },
        Automap = () => podMap.On ? new AutomapScreen(podMap, g, podFont, host) { Debug = debug } : null,
        AutomapOn = () => podMap.On,
        Journal = () => new JournalScreen(podFont, host, podPlayer.Journal, journalReader),
        ShareCoins = () => g.Memory.Party is { } coinParty ? new CoinsScreen(podFont, host, coinParty, podPlayer.Resources,
            c => { if (g.Recalc is { } r) GoldBox.Core.Game.PodPartyTools.Recalculate(c, r, g.PartyModifier); }, podPlayer.RefreshRoster) : null,
        DebugMonitor = () => debug.On ? new EclMonitorScreen(debug, podFont, host) : null,
        DebugMonitorOn = () => debug.On,
        Info = new InfoPanels(podFont, host, podPlayer.Resources, () => settings.PartyHud)
        {
            Fight = podPlayer.FightView,
            Party = () => g.Memory.Party,
        },
        PartyWatch = (party, fighting) => partyWatch.Tick(party, fighting, settings,
            c => { if (g.Recalc is { } r) GoldBox.Core.Game.PodPartyTools.Recalculate(c, r, g.PartyModifier); }),
    });
}

static void ReadableFontFor(GoldBox.Core.Explore.TextFont? font, FontChoice choice)
{
    if (font is not null)
        font.Readable = choice != FontChoice.Game ? GoldBox.Core.Explore.ReadableFont.Instance : null;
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
    // After the party is destroyed: the party menu again (standard since s207; the program quits to DOS).
    PartyMenu = () => NewMenu(host),
    CotabMenu = module?.MenuAfter(g, host, () => NewMenu(host)),
    Automap = () => automap?.On == true ? new AutomapScreen(automap, g, g.Art.Font, host, clientArt?.Overland) { Debug = debug } : null,
    AutomapOn = () => automap?.On == true,
    Journal = () => player is not null ? JournalWithQuests.Of(new JournalScreen(g.Art.Font, host, player.Journal, journalReader), g.Art.Font, host, player.Quests, player.Bestiary, clientArt?.Combat) : null,
    ShareCoins = () => player is not null && g.Memory.Party is { } coinParty ? new CoinsScreen(g.Art.Font, host, coinParty, player.Resources,
        module?.WatchRecalc(player.Game()), player.RefreshRoster) : null,
    // The quick menu's DEBUG MONITOR (held Back): the same monitor as Ctrl+D / Guide, listed only with DEBUG TOOLS on.
    DebugMonitor = () => debug.On ? new EclMonitorScreen(debug, g.Art.Font, host) : null,
    DebugMonitorOn = () => debug.On,
    OptionGroups = optionGroups,
    Sound = soundSetting,
    MainMenu = () => BackToMainMenu(host),
    PartyTools = h => settings.AnyPartyTool && player is not null ? new PartyToolsScreen(menuContent?.Font ?? g.Art.Font, h, PartyToolsContext.For(player, settings, raceHack, module?.PartyToolsProgram(), module?.Training)) : null,
    PartyWatch = (party, fighting) => partyWatch.Tick(party, fighting, settings, module?.WatchRecalc(player?.Game())),
    Info = new InfoPanels(g.Art.Font, host, player!.Resources, () => settings.PartyHud)
    {
        Fight = player.FightView,
        Party = () => g.Memory.Party,
    },
};

// The main menu (backlog step 17): with no game named, and when the game or the --module named cannot be played (its problem shown).
// A pick starts the Client again into that game (a fresh process rather than a second game in this one).
string? menuProblem = problem;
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
        // Two runs one after the other: CoK's Amiga title has 32 colours.
        int run = palette.Reserve("menu-title"), high = palette.Reserve("menu-title-high");
        palette.SetRun(run, rgb);
        if (rgb.Length >= 2 * 3 * ScreenPalette.RunLength)
            palette.SetRun(high, rgb[(3 * ScreenPalette.RunLength)..]);
        return run;
    });

IScreen? FirstScreen(IScreenHost host)
{
    if (showMainMenu || menuProblem is not null)
        return MainMenu(host);
    if (pod is not null)
    {
        var pools = PodScreenFor(pod, host, options.Save);
        if (!options.Characters)
            return pools;
        host.Push(pools); // the character manager over Pools' start menu, as over the other games' party menu below
        return CharactersFor(host);
    }
    if (partyMenu is not null && player is not null && menuContent is not null)
    {
        var menu = MenuScreen(partyMenu, host);
        // The main menu's CHARACTER MANAGER: this game's party menu with the manager over it (no introduction).
        if (options.Characters)
        {
            host.Push(menu);
            return CharactersFor(host);
        }
        // The game's introduction or title before its start menu (Curse's, SotSB's, PoR's: the module's).
        return module?.StartScreen(host, menu) ?? menu;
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
}

using var window = new GoldBoxGame(
    host =>
    {
        var first = FirstScreen(host);
        if (first is null || importWarnings.Count == 0)
            return first;
        host.Push(first);
        return new ImportNoticeScreen(menuContent?.Font ?? podTextFont ?? MainMenuScreen.Font, shell.Game.Title, importWarnings, host);
    },
    ClientSettings.LoadBindings(), options.Scale)
{
    Problem = problem,
    GameTitle = showMainMenu ? "OpenGoldBox" : shell.Game.Title,
    Stretch43 = settings.Stretch43,
    Scaling = settings.ScalingChoice,
    ShrinkToFit = settings.ShrinkToFit,
    Palette = palette,
    PadChoice = settings.PadChoice,
    ClearLetters = settings.FontChoice == FontChoice.Clear,
    People = () => [.. PartyHud.PartyShown(menuFlow?.Party, Running()?.Memory.Party, player?.FightView.Fight, Running()?.FightMonsters).Select(c => c.Name)],
};
window.Input.SkipPauses = settings.SkipPauses;
ReadableFontFor(menuContent?.Font, settings.FontChoice);
windowRef = window;
// The party HUD first (beside the frame), then the automap (docs/info-panels.md, docs/automap.md).
// At the party menu (start-up or after a wipe) the strip shows that menu's party and the automap panel nothing: the
// game in memory there is a destroyed one, or none.
var partyHud = new PartyHud(() => game?.Art.Font ?? menuContent?.Font ?? podTextFont, () => settings.PartyHud && (menuFlow is not null || player?.SidePanels != false),
    () => PartyHud.PartyShown(menuFlow?.Party, Running()?.Memory.Party, player?.FightView.Fight, Running()?.FightMonsters), () => player?.Resources,
    () => menuFlow is not null ? null : player?.FightView.Active == true ? player.FightView.Current : Running()?.Memory.Party?.Current);
window.SidePanels.Add(partyHud.Picture);
window.SidePanels.Add(() => menuFlow is not null || player?.SidePanels == false ? null : automap?.Panel(clientArt?.Overland));
window.Hotkeys.Add((top, input) => debug.Hotkey(top, input, window, menuContent?.Font ?? game?.Art.Font ?? podTextFont));
window.Hotkeys.Add((top, input) =>
{
    if (launchCheck is not { IsCompleted: true } done)
        return false;
    launchCheck = null;
    if (!done.IsCompletedSuccessfully || done.Result.Outcome != GoldBox.Client.Updates.UpdateCheckOutcome.Available)
        return false;
    window.Push(UpdateScreenFor(menuContent?.Font ?? game?.Art.Font ?? podTextFont ?? MainMenuScreen.Font, window, done.Result));
    return true;
});
// The journal entry the game has just named, from the player's PDF (docs/journal.md "The entry from the PDF").
if (journalReader is not null)
{
    var offer = new JournalOffer(() => player?.Journal, journalReader);
    GoldBox.Core.Explore.TextFont JournalFont() => game?.Art.Font ?? menuContent?.Font ?? podTextFont ?? MainMenuScreen.Font;
    window.FrameNotes.Add((top, frame, input) => offer.Draw(top, frame, input, JournalFont()));
    window.Hotkeys.Add((top, input) => offer.Take(top, input, window, JournalFont()));
    journalReader.Open(); // looked for now, so the first entry named is offered at once
}
window.Input.ToggleSound = () =>
{
    soundSetting.ToggleMute();
    pod?.Sound?.ToggleSound(); // PoD root:6887's Ctrl-S on its own sound mode (null outside PoD)
    pod?.DqkSound?.Unit.Play(pod.DqkSound.Unit.On ? 0 : 1);
};
if (audio is not null) // does nothing but on a SotSB Amiga sound
    window.Input.ToggleMusic = audio.SotsbToggleMusic; // SotSB Amiga's Ctrl-T h0:31e56 (sound.md section 10.1)
if (player is not null)
    player.Quit = window.Exit;
window.Run();
runner.Dispose();
journalReader?.Dispose();
audio?.Dispose();
return problem is null ? 0 : 1;
