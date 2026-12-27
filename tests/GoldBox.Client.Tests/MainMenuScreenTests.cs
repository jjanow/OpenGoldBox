using System.Buffers.Binary;
using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>
/// The main menu and the game library (backlog step 17): the settings' library and the move of a pre-s168 settings
/// file into it, ADD A GAME's scan (nested folders, a broken folder, hidden folders skipped), the menu's rows, its
/// picks, its automatic ADD A GAME when nothing is set up, mouse and Cancel, and the --last / --characters switches.
/// </summary>
public class MainMenuScreenTests : IDisposable
{
    private readonly string _root = GoldBox.Core.Tests.Support.TestTemp.Track(Path.Combine(Path.GetTempPath(), "goldbox-tests", "mainmenu-" + Guid.NewGuid().ToString("N")[..8]));

    public MainMenuScreenTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private sealed class Host : IScreenHost
    {
        public int Quits;
        public List<IScreen> Pushed { get; } = [];
        public void Push(IScreen screen) => Pushed.Add(screen);
        public void Pop() { }
        public void Quit() => Quits++;
        public void SaveBindings() { }

        public sealed class Dummy : IScreen
        {
            public GameAction? MapClick(ScreenClick click) => null;
            public void Update(ActionInput input) { }
            public void Draw(Core.Explore.IndexedFrame frame, ActionInput input) { }
        }
    }

    private static void Press(IScreen s, ActionInput input, GameAction a)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        input.Inject(a);
        s.Update(input);
    }

    private static void Idle(IScreen s, ActionInput input)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        s.Update(input);
    }

    /// <summary>A DOS game folder <see cref="Data.Games.GameDetector"/> takes as the game whose configuration file
    /// START.EXE names.</summary>
    private string Game(string rel, string cfg)
    {
        var dir = Path.Combine(_root, rel);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "START.EXE"), $"... {cfg} ...");
        File.WriteAllText(Path.Combine(dir, "GAME.OVR"), "");
        File.WriteAllText(Path.Combine(dir, "ECL1.DAX"), "");
        return dir;
    }

    [Fact]
    public void The_library_round_trips_and_an_old_settings_file_moves_into_it()
    {
        var curse = Game("curse", "curse.cfg");
        var old = ClientSettings.FromJson($$"""{"GameDirectory": {{System.Text.Json.JsonSerializer.Serialize(curse)}}, "Sound": "off"}""");
        Assert.True(old.MigrateLibrary(_ => null));
        Assert.Equal(curse, old.Games["cotab"].Folder);
        Assert.Equal("cotab", old.LastGame);
        Assert.Null(old.GameDirectory);
        var json = old.ToJson();
        Assert.DoesNotContain("GameDirectory", json);
        Assert.DoesNotContain("CurrentGame", json);
        var back = ClientSettings.FromJson(json);
        Assert.Equal(curse, back.ReadyFolder("cotab"));
        Assert.Equal("off", back.Sound);
        Assert.False(back.MigrateLibrary(_ => null));

        // A folder that is gone stays where it was (nothing lost); an Amiga folder goes to the game its disks hold.
        var gone = ClientSettings.FromJson("""{"GameDirectory": "/no/such/folder", "AmigaDirectory": "/tmp"}""");
        Assert.True(gone.MigrateLibrary(_ => "por"));
        Assert.Equal("/no/such/folder", gone.GameDirectory);
        Assert.Equal("/tmp", gone.Games["por"].AmigaFolder);
        Assert.Null(gone.ReadyFolder("por"));
    }

    [Fact]
    public void The_running_games_amiga_folder_is_its_library_entrys()
    {
        var s = new ClientSettings();
        s.CurrentAmigaDirectory = "/x"; // no game running: nothing to set
        Assert.Empty(s.Games);
        s.CurrentGame = "sotsb";
        s.CurrentAmigaDirectory = "/x";
        Assert.Equal("/x", s.Games["sotsb"].AmigaFolder);
        Assert.Equal("/x", s.CurrentAmigaDirectory);
    }

    [Fact]
    public void The_scan_finds_games_under_the_picked_folder_and_names_what_it_cannot_match()
    {
        var curse = Game("gog/curse", "curse.cfg");
        var blades = Game("gog/more/blades", "blades.cfg");
        Game(".hidden/pool", "pool.cfg");
        var broken = Path.Combine(_root, "broken");
        Directory.CreateDirectory(broken);
        File.WriteAllText(Path.Combine(broken, "ECL1.DAX"), "");
        var scan = GameLibraryScan.Scan(_root);
        Assert.Equal([("cotab", curse), ("sotsb", blades)], scan.Found.Select(f => (f.Id, f.Folder)).Order().ToArray());
        Assert.Equal(broken, Assert.Single(scan.NotMatched).Folder);
        Assert.False(scan.Truncated);

        var s = new ClientSettings();
        var lines = GameLibraryScan.Apply(scan, s);
        Assert.Equal(["FOUND:", "CURSE OF THE AZURE BONDS (DOS)", "SECRET OF THE SILVER BLADES (DOS)"], lines.Take(3));
        Assert.Contains(lines, l => l.StartsWith("NOT MATCHED: ", StringComparison.Ordinal));
        Assert.Equal(curse, s.ReadyFolder("cotab"));
        Assert.Null(s.ReadyFolder("por"));
    }

    /// <summary>The Dark Queen's test looks into every folder and its DISK folders: one that may not be read must not end the scan.</summary>
    [Fact]
    public void A_folder_that_may_not_be_read_does_not_end_the_scan()
    {
        if (OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess)
            return; // needs folders the user may not read
        var curse = Game("gog/curse", "curse.cfg");
        string locked = Path.Combine(_root, "a-locked"), disk = Path.Combine(_root, "b", "DISK1");
        Directory.CreateDirectory(locked);
        Directory.CreateDirectory(disk);
        File.WriteAllText(Path.Combine(_root, "b", "DQK.EXE"), "");
        File.SetUnixFileMode(locked, UnixFileMode.None);
        File.SetUnixFileMode(disk, UnixFileMode.None);
        try
        {
            Assert.Equal(curse, Assert.Single(GameLibraryScan.Scan(_root).Found).Folder);
        }
        finally
        {
            foreach (var d in new[] { locked, disk })
                File.SetUnixFileMode(d, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    [Fact]
    public void Pools_of_darkness_is_found_and_listed()
    {
        var pod = Game("gog/pools", "pool4.cfg"); // Pools of Darkness: playable since s185 (step 3)
        var scan = GameLibraryScan.Scan(_root);
        var found = Assert.Single(scan.Found);
        Assert.Equal(("pod", pod), (found.Id, found.Folder));
        Assert.Contains(MainMenuScreen.Listed, g => g.Id == "pod");
        var s = new ClientSettings();
        GameLibraryScan.Apply(scan, s);
        Assert.Equal(pod, s.ReadyFolder("pod"));
    }

    [Fact]
    public void Champions_of_krynn_is_found_and_offered()
    {
        var cok = Game("gog/krynn", "krynn.cfg"); // playable since s227 (step 4 G6)
        var scan = GameLibraryScan.Scan(_root);
        Assert.Empty(scan.NotMatched);
        Assert.Equal("cok", Assert.Single(scan.Found).Id);
        Assert.Contains(MainMenuScreen.Listed, g => g.Id == "cok");
        var s = new ClientSettings();
        GameLibraryScan.Apply(scan, s);
        Assert.Equal(cok, s.ReadyFolder("cok"));
        // The most rows the menu can have (CONTINUE is on rows 2-3) stay above the note.
        var menu = new MainMenuScreen(new Host(), s, _ => { }, _ => { }, start: _root,
            options: () => throw new InvalidOperationException());
        Assert.True(menu.RowLines.Max() < menu.NoteRow);
        Assert.Equal(menu.RowLines.Count(), menu.RowLines.Distinct().Count());
    }

    [Fact]
    public void Death_knights_of_krynn_is_found_and_offered()
    {
        var dkk = Game("gog/death", "dkk.cfg"); // playable since s232 (step 5)
        var scan = GameLibraryScan.Scan(_root);
        Assert.Empty(scan.NotMatched);
        Assert.Equal("dkk", Assert.Single(scan.Found).Id);
        Assert.Equal(GameProfiles.All.Where(g => g.Importable), MainMenuScreen.Listed); // every playable game is offered
        var s = new ClientSettings();
        GameLibraryScan.Apply(scan, s);
        Assert.Equal(dkk, s.ReadyFolder("dkk"));
    }

    [Fact]
    public void Gateway_to_the_savage_frontier_is_found_and_offered()
    {
        // no START.EXE: known by its own programs
        var gtsf = Path.Combine(_root, "gog", "gateway");
        Directory.CreateDirectory(gtsf);
        foreach (var f in new[] { "GAME.EXE", "START1.EXE", "TANSLTL.EXE", "GAME.OVR", "ECL2.DAX" })
            File.WriteAllText(Path.Combine(gtsf, f), "");
        var scan = GameLibraryScan.Scan(_root);
        Assert.Empty(scan.NotMatched);
        Assert.Equal("gtsf", Assert.Single(scan.Found).Id);
        Assert.Contains(MainMenuScreen.Listed, g => g.Id == "gtsf"); // playable since s244 (step 7)
        var s = new ClientSettings();
        GameLibraryScan.Apply(scan, s);
        Assert.Equal(gtsf, s.ReadyFolder("gtsf"));
    }

    /// <summary>The Dark Queen has no DAX files: she is known by her program and the script library in DISK1.</summary>
    [Fact]
    public void The_dark_queen_of_krynn_is_found_and_offered()
    {
        var dqk = Path.Combine(_root, "gog", "queen");
        foreach (var disk in new[] { "DISK1", "DISK2", "DISK3" })
            Directory.CreateDirectory(Path.Combine(dqk, disk));
        File.WriteAllText(Path.Combine(dqk, Data.Dqk.DqkFiles.Program), "");
        File.WriteAllText(Path.Combine(dqk, "DISK1", "ECL.GLB"), "");
        var scan = GameLibraryScan.Scan(_root);
        Assert.Empty(scan.NotMatched);
        Assert.Equal(("dqk", dqk), Assert.Single(scan.Found) is var f ? (f.Id, f.Folder) : default);
        Assert.Contains(MainMenuScreen.Listed, g => g.Id == "dqk"); // playable since s239 (step 6)
        var s = new ClientSettings();
        Assert.Contains("THE DARK QUEEN OF KRYNN (DOS)", GameLibraryScan.Apply(scan, s));
        Assert.Equal(dqk, s.ReadyFolder("dqk"));
    }

    /// <summary>All the games and more under one folder: the report is cut to the note's rows, every line accounted for
    /// (s227's live check: the fifth game's line was dropped without a word).</summary>
    [Fact]
    public void A_long_scan_report_fits_the_note()
    {
        List<string> games = ["FOUND:", .. MainMenuScreen.Listed.Select(g => g.Title.ToUpperInvariant() + " (DOS)")];
        int count = MainMenuScreen.Listed.Count, rows = MainMenuScreen.NoteFor(count).Rows;
        Assert.Equal(count + 1, games.Count);
        Assert.Equal([$"FOUND {count} GAMES", "NOT MATCHED: BROKEN"], MainMenuScreen.Shortened([.. games, "NOT MATCHED: BROKEN"], rows));
        var many = MainMenuScreen.Shortened([.. games, .. Enumerable.Range(0, 9).Select(i => "NOT MATCHED: F" + i)], rows);
        Assert.Equal(rows, many.Count);
        Assert.Equal($"AND {10 - rows + 1} MORE LINES", many[^1]);
    }

    /// <summary>Eight games: every row above the note, the note above the frame, every row's explanation inside it, and no title
    /// under its state word.</summary>
    [Fact]
    public void Eight_games_fit()
    {
        Assert.Equal((18, 6), MainMenuScreen.NoteFor(8));
        Assert.Equal((19, 5), MainMenuScreen.NoteFor(9));
        var s = new ClientSettings();
        GameLibraryScan.Apply(GameLibraryScan.Scan(Path.GetDirectoryName(Game("a folder with a rather long name/and another one below/pools", "pool4.cfg"))!), s);
        var menu = new MainMenuScreen(new Host(), s, _ => { }, _ => { }, start: _root, options: () => throw new InvalidOperationException(),
            games: MainMenuScreen.Listed);
        Assert.Equal(12, menu.RowLines.Count());
        Assert.Equal(menu.RowLines.Count(), menu.RowLines.Distinct().Count());
        Assert.True(menu.RowLines.Max() < menu.NoteRow);
        Assert.All(menu.Explanations, lines => Assert.InRange(lines.Count, 1, menu.NoteRows));
        Assert.All(MainMenuScreen.Listed, g => Assert.InRange(3 + g.Title.Length, 4, MainMenuScreen.StateColumn - 1));
        Assert.All(MainMenuScreen.Listed, g => Assert.InRange(MainMenuScreen.StateColumn + menu.StateWord(g.Id).Length, 1, 39));
    }

    [Fact]
    public void A_second_copy_of_a_game_is_reported_not_used()
    {
        var first = Game("a", "pool.cfg");
        Game("b/c", "pool.cfg");
        var s = new ClientSettings();
        var lines = GameLibraryScan.Apply(GameLibraryScan.Scan(_root), s);
        Assert.Equal(first, s.ReadyFolder("por"));
        Assert.Contains("ALSO FOUND, NOT USED: POOL OF RADIANCE", lines);
    }

    [Fact]
    public void With_nothing_set_up_add_a_game_opens_and_its_scan_sets_the_games_up()
    {
        var curse = Game("games/curse", "curse.cfg");
        var host = new Host();
        string? played = null;
        int saves = 0;
        var s = new ClientSettings();
        var menu = new MainMenuScreen(host, s, id => played = id, _ => { }, start: _root, saved: () => saves++);
        Assert.Equal("ADD A GAME", menu.SelectedLabel);
        Assert.Equal("NOT SET UP", menu.State("cotab"));
        var input = new ActionInput(InputBindings.Defaults());
        Idle(menu, input);
        var picker = Assert.IsType<FolderPickerScreen>(Assert.Single(host.Pushed));
        Assert.Equal("USE THIS FOLDER", picker.SelectedLabel);
        Press(picker, input, GameAction.Confirm); // the start folder: the scan looks under it
        Assert.NotNull(menu.Scanning);
        menu.Scanning!.Wait(TimeSpan.FromSeconds(30));
        Idle(menu, input);
        Assert.Null(menu.Scanning);
        Assert.Equal(1, saves);
        Assert.Contains("CURSE OF THE AZURE BONDS (DOS)", menu.Report);
        Assert.Equal(curse, s.ReadyFolder("cotab"));
        Assert.Equal("READY", menu.State("cotab"));
        Assert.Equal("CURSE OF THE AZURE BONDS", menu.SelectedLabel);
        Press(menu, input, GameAction.Confirm);
        Assert.Equal("cotab", played);
        Assert.Single(host.Pushed); // the picker did not open again
    }

    [Fact]
    public void The_cursor_starts_on_the_last_game_and_the_rows_go_round()
    {
        var s = new ClientSettings { LastGame = "sotsb" };
        s.Entry("por").Folder = Game("pool", "pool.cfg");
        s.Entry("sotsb").Folder = Game("blades", "blades.cfg");
        s.Entry("sotsb").AmigaFolder = _root;
        s.Entry("cotab").Folder = Path.Combine(_root, "gone");
        var host = new Host();
        string? played = null;
        var menu = new MainMenuScreen(host, s, id => played = id, _ => { }, options: () => new Host.Dummy(), saved: () => { });
        Assert.Equal("SECRET OF THE SILVER BLADES", menu.SelectedLabel);
        Assert.Equal("READY, AMIGA ART", menu.State("sotsb"));
        Assert.StartsWith("FOLDER MISSING", menu.State("cotab"));
        Assert.Equal(("READY", "GONE", "UNSET"), (menu.StateWord("sotsb"), menu.StateWord("cotab"), menu.StateWord("dqk")));
        var input = new ActionInput(InputBindings.Defaults());
        Idle(menu, input);
        Assert.Empty(host.Pushed); // a game is ready: no automatic ADD A GAME
        string[] order = ["POOLS OF DARKNESS", "CHAMPIONS OF KRYNN", "DEATH KNIGHTS OF KRYNN", "THE DARK QUEEN OF KRYNN", "GATEWAY TO THE SAVAGE FRONTIER", "ADD A GAME", "CHARACTER MANAGER", "OPTIONS", "QUIT", "POOL OF RADIANCE", "CURSE OF THE AZURE BONDS"];
        foreach (var label in order)
        {
            Press(menu, input, GameAction.MenuDown);
            Assert.Equal(label, menu.SelectedLabel);
        }
        // A game whose folder is gone opens ADD A GAME rather than play.
        Press(menu, input, GameAction.Confirm);
        Assert.Null(played);
        Assert.IsType<FolderPickerScreen>(Assert.Single(host.Pushed));
        Press(menu, input, GameAction.MenuUp);
        Press(menu, input, GameAction.Confirm);
        Assert.Equal("por", played);
    }

    [Fact]
    public void The_character_manager_opens_with_the_last_ready_game_or_says_to_add_one()
    {
        var host = new Host();
        string? with = null;
        var empty = new ClientSettings();
        empty.Entry("por").Folder = "/no/such/folder"; // set but gone: not ready, so no automatic picker test here
        var menu = new MainMenuScreen(host, empty, _ => { }, id => with = id, saved: () => { });
        Assert.Null(menu.CharacterGame());
        var s = new ClientSettings { LastGame = "cotab" };
        s.Entry("cotab").Folder = Path.Combine(_root, "missing");
        s.Entry("por").Folder = Game("pool", "pool.cfg");
        menu = new MainMenuScreen(host, s, _ => { }, id => with = id, saved: () => { });
        Assert.Equal("por", menu.CharacterGame());
        var input = new ActionInput(InputBindings.Defaults());
        Idle(menu, input);
        while (menu.SelectedLabel != "CHARACTER MANAGER")
            Press(menu, input, GameAction.MenuDown);
        Press(menu, input, GameAction.Confirm);
        Assert.Equal("por", with);
    }

    [Fact]
    public void A_click_on_a_games_row_picks_it_and_cancel_quits()
    {
        var s = new ClientSettings();
        s.Entry("cotab").Folder = Game("curse", "curse.cfg");
        var host = new Host();
        string? played = null;
        var menu = new MainMenuScreen(host, s, id => played = id, _ => { }, saved: () => { });
        var input = new ActionInput(InputBindings.Defaults());
        Idle(menu, input);
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        // Row 4: Pool of Radiance; row 5: Curse, its state word at the right too; row 12 is empty.
        Assert.Null(menu.MapClick(new ScreenClick(40, 12 * 8 + 3, false)));
        Assert.Equal(GameAction.Confirm, menu.MapClick(new ScreenClick(33 * 8, 5 * 8 + 3, false)));
        input.Inject(GameAction.Confirm);
        menu.Update(input);
        Assert.Equal("cotab", played);
        Assert.Null(menu.MapClick(new ScreenClick(40, 1 * 8, false)));
        Press(menu, input, GameAction.Cancel);
        Assert.Equal(1, host.Quits);
    }

    [Fact]
    public void A_problem_is_shown_at_the_bottom()
    {
        var s = new ClientSettings();
        s.Entry("por").Folder = Game("pool", "pool.cfg");
        var menu = new MainMenuScreen(new Host(), s, _ => { }, _ => { }, problem: "could not load the game files: broken", saved: () => { });
        Assert.Equal("COULD NOT LOAD THE GAME FILES: BROKEN", string.Join(" ", menu.Report));
    }

    private static readonly string[] DataVars =
        ["GOLDBOX_POR_DIR", "GOLDBOX_POR_AMIGA_DIR", "GOLDBOX_COTAB_DIR", "GOLDBOX_COTAB_AMIGA_DIR", "GOLDBOX_SOTSB_DIR", "GOLDBOX_SOTSB_AMIGA_DIR"];

    public sealed class AllGamesFactAttribute : FactAttribute
    {
        public AllGamesFactAttribute()
        {
            if (DataVars.FirstOrDefault(v => string.IsNullOrEmpty(Environment.GetEnvironmentVariable(v))) is { } missing)
                Skip = "needs " + missing;
        }
    }

    /// <summary>The real folders (tools/scripts/test_data.sh puts them side by side): links to each in one folder, as a
    /// player's games folder, are found as the three games and their Amiga disks.</summary>
    [AllGamesFact]
    public void The_scan_finds_the_three_games_and_their_amiga_disks_in_one_folder()
    {
        var games = Path.Combine(_root, "games");
        Directory.CreateDirectory(games);
        var expect = new List<(string, string, bool)>();
        foreach (var v in DataVars)
        {
            var dir = Environment.GetEnvironmentVariable(v)!;
            var copy = Path.Combine(games, Path.GetFileName(dir.TrimEnd('/')) + "-" + v.ToLowerInvariant());
            CopyTree(dir, copy);
            string id = v.Contains("COTAB") ? "cotab" : v.Contains("SOTSB") ? "sotsb" : "por";
            expect.Add((id, copy, v.Contains("AMIGA")));
        }
        var scan = GameLibraryScan.Scan(games);
        Assert.Equal(string.Join("\n", expect.Order()), string.Join("\n", scan.Found.Select(f => (f.Id, f.Folder, f.Amiga)).Order()));
        var s = new ClientSettings();
        GameLibraryScan.Apply(scan, s);
        Assert.All(new[] { "por", "cotab", "sotsb" }, id =>
        {
            Assert.NotNull(s.ReadyFolder(id));
            Assert.NotNull(s.Games[id].AmigaFolder);
        });
    }

    private static void CopyTree(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from))
            File.Copy(f, Path.Combine(to, Path.GetFileName(f)));
        foreach (var d in Directory.GetDirectories(from))
            CopyTree(d, Path.Combine(to, Path.GetFileName(d)));
    }

    /// <summary>A readable Curse save (area 1) written to <paramref name="path"/> with the write time <paramref name="written"/>.</summary>
    private static void CurseSave(string path, DateTime written)
    {
        var d = new byte[CotabSaveGame.Size];
        BinaryPrimitives.WriteUInt16LittleEndian(d.AsSpan(1 + 2 * (0x4BF2 - 0x4B00)), 1);
        var save = CotabEngineSave.FromOriginal(d, null, new SaveModuleRef { Id = "cotab" },
            source: new SourceRef { Container = "SAVGAMA.DAT" });
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        PorEngineSave.Write(path, save);
        File.SetLastWriteTime(path, written);
    }

    [Fact]
    public void Continue_loads_the_last_games_newest_save_of_the_players()
    {
        var saves = Path.Combine(_root, "saves");
        var s = new ClientSettings { LastGame = "cotab" };
        s.Entry("cotab").Folder = Game("curse", "curse.cfg");
        s.Entry("por").Folder = Game("pool", "pool.cfg");
        var host = new Host();
        (string, string)? resumed = null;
        MainMenuScreen Menu() => new(host, s, _ => { }, _ => { }, saved: () => { }, savesRoot: saves,
            resume: (id, save) => resumed = (id, save));
        // No save of Curse's: no CONTINUE row (PoR's saves in the root and an unreadable Curse file do not count).
        CurseSave(Path.Combine(saves, "a.json"), DateTime.Now);
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(saves, "cotab")).FullName, "b.json"), "{");
        Assert.Null(Menu().Continue);
        Assert.Equal("CURSE OF THE AZURE BONDS", Menu().SelectedLabel);
        // Slot A, an autosave (newest) and a backup (left out): the autosave is loaded.
        CurseSave(Path.Combine(saves, "cotab", "a.json"), DateTime.Now.AddHours(-2));
        CurseSave(Path.Combine(saves, "cotab", SaveBook.AutoFolder, "auto-2.json"), DateTime.Now.AddHours(-1));
        CurseSave(Path.Combine(saves, "cotab", SaveBook.BackupFolder, "a-1.json"), DateTime.Now);
        var menu = Menu();
        Assert.Equal(Path.Combine(saves, "cotab", SaveBook.AutoFolder, "auto-2.json"), menu.Continue?.Save.Path);
        Assert.Equal("CONTINUE", menu.SelectedLabel); // the cursor starts on it
        var input = new ActionInput(InputBindings.Defaults());
        Idle(menu, input);
        var f = new IndexedFrame(320, 200);
        menu.Draw(f, input);
        Press(menu, input, GameAction.Confirm);
        Assert.Equal(("cotab", Path.Combine(saves, "cotab", SaveBook.AutoFolder, "auto-2.json")), resumed);
        // The mouse: CONTINUE's game line (row 3) picks it too; up from CONTINUE wraps to QUIT.
        resumed = null;
        Press(menu, input, GameAction.MenuDown);
        Assert.Equal(GameAction.Confirm, menu.MapClick(new ScreenClick(40, 3 * 8 + 2, false)));
        Assert.Equal("CONTINUE", menu.SelectedLabel);
        Press(menu, input, GameAction.MenuUp);
        Assert.Equal("QUIT", menu.SelectedLabel);
        // Another game played last, with no save: no row.
        s.Entry("sotsb").Folder = Game("blades", "blades.cfg");
        s.LastGame = "sotsb";
        Assert.Null(Menu().Continue);
        // Without a resume action (a module run): no row.
        s.LastGame = "cotab";
        Assert.Null(new MainMenuScreen(host, s, _ => { }, _ => { }, saved: () => { }, savesRoot: saves).Continue);
    }

    [Fact]
    public void The_highlighted_games_title_picture_is_drawn_dimmed_behind_the_menu()
    {
        var s = new ClientSettings { LastGame = "por" };
        s.Entry("por").Folder = Game("pool", "pool.cfg");
        s.Entry("cotab").Folder = Game("curse", "curse.cfg");
        var picture = new PorArtImage("dos", [Data.Dax.DaxPicture.Create(320, 200, 0, 0, [Enumerable.Repeat((byte)9, 320 * 200).ToArray()])],
            IndexedPng.EgaPalette);
        var asked = new List<string>();
        var runs = new List<byte[]>();
        var menu = new MainMenuScreen(new Host(), s, _ => { }, _ => { }, saved: () => { },
            title: id => { lock (asked) asked.Add(id); return id == "por" ? picture : null; },
            titleRun: rgb => { runs.Add(rgb); return 32; });
        var input = new ActionInput(InputBindings.Defaults());
        Idle(menu, input);
        var f = new IndexedFrame(320, 200);
        for (int i = 0; i < 100 && menu.TitleShown is null; i++)
        {
            Thread.Sleep(10);
            menu.Draw(f, input);
        }
        Assert.Same(picture, menu.TitleShown);
        Assert.Equal(32 + 9, f[100, 120]);                       // the picture in the dimmed run
        Assert.Equal(MenuTitles.Dimmed(IndexedPng.EgaPalette), Assert.Single(runs));
        Assert.True(runs[0].Max() <= 255 * MenuTitles.Dim + 1);
        menu.Draw(f, input);
        Assert.Single(runs);                                     // the palette is put in once per picture
        Press(menu, input, GameAction.MenuDown);                 // Curse: not imported, no picture
        menu.Draw(f, input);
        Assert.Null(menu.TitleShown);
        Assert.Equal(0, f[100, 120]);
        for (int i = 0; i < 500; i++)                            // the reads run off the UI thread: wait for both
        {
            lock (asked)
                if (asked.Count >= 2)
                    break;
            Thread.Sleep(10);
        }
        lock (asked)
            Assert.Equal(["cotab", "por"], asked.Order());       // only ready games are asked for
    }

    [Fact]
    public void A_title_picture_comes_only_from_a_module_already_imported()
    {
        var pool = Game("pool", "pool.cfg");
        var cache = Path.Combine(_root, "cache");
        Assert.Null(PorModuleCache.Find(pool, cache));            // no cache root: nothing made
        Assert.False(Directory.Exists(cache));
        Directory.CreateDirectory(cache);
        Assert.Null(MenuTitles.Load(new LibraryGame { Folder = pool }, cache, PorArtChoice.Best));
        Assert.Empty(Directory.EnumerateFileSystemEntries(cache)); // nothing imported, nothing pruned
        var module = Path.Combine(cache, "por-" + PorModuleCache.Key(pool));
        Directory.CreateDirectory(module);
        File.WriteAllText(Path.Combine(module, ModuleManifest.FileName), "{}");
        Assert.Equal(module, PorModuleCache.Find(pool, cache));
        Assert.Null(PorModuleCache.Find(pool, cache, amigaDir: _root)); // not Amiga disks: their files cannot be read
    }

    /// <summary>The real modules: PoR's DOS title (TITLE block 2), its Amiga painting under Best / Amiga; Curse's and
    /// SotSB's DOS title without their Amiga folder, the Amiga's TITLE block 2 with it (s170).</summary>
    [AllGamesFact]
    public void The_title_pictures_of_the_real_modules()
    {
        string Env(string v) => Environment.GetEnvironmentVariable(v)!;
        var por = GameModule.OpenContent(Core.Tests.Support.TestImportCache.ClientModule(Env("GOLDBOX_POR_DIR")));
        var dos = MenuTitles.Pick(por, PorArtChoice.Dos);
        Assert.Equal("dos", dos?.Variant);
        Assert.Equal(320, dos!.Frames[0].Width);
        var porAmiga = GameModule.OpenContent(Core.Tests.Support.TestImportCache.ClientModule(Env("GOLDBOX_POR_DIR"), Env("GOLDBOX_POR_AMIGA_DIR")));
        Assert.Equal(PorAmigaArt.Variant, MenuTitles.Pick(porAmiga, PorArtChoice.Best)?.Variant);
        Assert.Equal("dos", MenuTitles.Pick(porAmiga, PorArtChoice.Dos)?.Variant);
        foreach (var (v, name) in new[] { ("GOLDBOX_COTAB_DIR", "cotab"), ("GOLDBOX_SOTSB_DIR", "sotsb") })
        {
            var (dir, _) = Core.Tests.Support.TestImportCache.Import(name + "-module", Env(v), importer: name == "cotab"
                ? (g, o) => CotabImporter.Import(g, o)
                : (g, o) => Data.Module.Sotsb.SotsbImporter.Import(g, o));
            Assert.Equal("dos", MenuTitles.Pick(GameModule.OpenContent(dir), PorArtChoice.Amiga)?.Variant);
            string amigaDir = Env(name == "cotab" ? "GOLDBOX_COTAB_AMIGA_DIR" : "GOLDBOX_SOTSB_AMIGA_DIR");
            var (withAmiga, _) = Core.Tests.Support.TestImportCache.Import(name + "-amiga-art", Env(v), null, name == "cotab"
                ? (g, o) => CotabImporter.Import(g, o, amigaDir)
                : (g, o) => Data.Module.Sotsb.SotsbImporter.Import(g, o, amigaDir));
            var content = GameModule.OpenContent(withAmiga);
            var best = MenuTitles.Pick(content, PorArtChoice.Best);
            Assert.Equal(PorAmigaArt.Variant, best?.Variant);
            Assert.Equal((320, 200), (best!.Frames[0].Width, best.Frames[0].Height));
            Assert.Equal("dos", MenuTitles.Pick(content, PorArtChoice.Dos)?.Variant);
        }
    }

    [Core.Tests.Support.PodFact]
    public void Pools_uses_its_own_cache_and_title_page()
    {
        string folder = Core.Tests.Support.PodData.Dir!;
        var entry = new LibraryGame { Folder = folder };
        Assert.Null(MenuTitles.Load(entry, _root, PorArtChoice.Best));
        Assert.NotNull(PodModule.Open(ClientOptions.Parse([]), folder, _root));
        var title = MenuTitles.Load(entry, _root, PorArtChoice.Best);
        CheckVgaTitle(title);
        // The page with the game's name and the painting (block 2), not the credits (block 3)
        long Off(int block)
        {
            var page = TitlePagesMovie.Load(PodModule.CachePath(folder, _root), block)!.Value;
            byte[] full = page.Dac.Rgb8(), ours = title!.AllRgb, px = title.Frames[0].Items[0];
            return Enumerable.Range(0, px.Length).Sum(i => Enumerable.Range(0, 3).Sum(c =>
                (long)Math.Abs(full[3 * page.Pixels[i] + c] - ours[3 * px[i] + c])));
        }
        long name = Off(2), credits = Off(3);
        Assert.True(name * 4 < credits, $"off by {name} from block 2, by {credits} from block 3");
    }

    [Core.Tests.Support.DqkFact]
    public void Dark_Queen_uses_the_composite_title()
    {
        string folder = Core.Tests.Support.DqkData.Dir!;
        PorModuleCache.Ensure(folder, _root);
        CheckVgaTitle(MenuTitles.Load(new LibraryGame { Folder = folder }, _root, PorArtChoice.Dos));
    }

    private static void CheckVgaTitle(PorArtImage? picture)
    {
        Assert.NotNull(picture);
        var frame = Assert.Single(picture.Frames);
        Assert.Equal((320, 200), (frame.Width, frame.Height));
        var px = Assert.Single(frame.Items);
        Assert.Equal(320 * 200, px.Length);
        Assert.Equal(96, picture.AllRgb.Length);
        Assert.InRange(px.Distinct().Count(), 16, 32);
        Assert.True(px.Max() < 32);
        Assert.True(MenuTitles.Dimmed(picture.AllRgb).Max() > 40);
    }

    [Fact]
    public void Last_and_characters_parse()
    {
        var o = ClientOptions.Parse(["--last", "--characters"]);
        Assert.True(o.Last);
        Assert.True(o.Characters);
        Assert.False(ClientOptions.Parse([]).Last);
    }
}
