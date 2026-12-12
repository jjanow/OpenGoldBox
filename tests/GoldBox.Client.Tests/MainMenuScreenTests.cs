using GoldBox.Client.Input;
using GoldBox.Client.Screens;

namespace GoldBox.Client.Tests;

/// <summary>
/// The main menu and the game library (backlog step 17): the settings' library and the move of a pre-s168 settings
/// file into it, ADD A GAME's scan (nested folders, a broken folder, hidden folders skipped), the menu's rows, its
/// picks, its automatic ADD A GAME when nothing is set up, mouse and Cancel, and the --last / --characters switches.
/// </summary>
public class MainMenuScreenTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "goldbox-tests", "mainmenu-" + Guid.NewGuid().ToString("N")[..8]);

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
        var input = new ActionInput(InputBindings.Defaults());
        Idle(menu, input);
        Assert.Empty(host.Pushed); // a game is ready: no automatic ADD A GAME
        string[] order = ["ADD A GAME", "CHARACTER MANAGER", "OPTIONS", "QUIT", "POOL OF RADIANCE", "CURSE OF THE AZURE BONDS"];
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
    public void A_click_on_a_games_state_line_picks_it_and_cancel_quits()
    {
        var s = new ClientSettings();
        s.Entry("cotab").Folder = Game("curse", "curse.cfg");
        var host = new Host();
        string? played = null;
        var menu = new MainMenuScreen(host, s, id => played = id, _ => { }, saved: () => { });
        var input = new ActionInput(InputBindings.Defaults());
        Idle(menu, input);
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        // Rows 4 / 5: Pool of Radiance and its state; 6 / 7: Curse.
        Assert.Equal(GameAction.Confirm, menu.MapClick(new ScreenClick(40, 7 * 8 + 3, false)));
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

    [Fact]
    public void Last_and_characters_parse()
    {
        var o = ClientOptions.Parse(["--last", "--characters"]);
        Assert.True(o.Last);
        Assert.True(o.Characters);
        Assert.False(ClientOptions.Parse([]).Last);
    }
}
