using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Por;
using Xunit;
using Xunit.Abstractions;
using static GoldBox.Client.Tests.CotabCommandLineTests;

namespace GoldBox.Client.Tests;

/// <summary>
/// Saves made in the camps of the overland's scripts 80 and 81 (<c>PROGRAM 9</c> at 80 $84DB / $879B and 81 $85DB;
/// DOSBox-X s130, <c>tests/fixtures-private/cotab/camp-saves/</c>): loaded, vector 4 runs as the game's init.
/// </summary>
public class CotabCampSaveTests(ITestOutputHelper output)
{
    private sealed class NoHost : IScreenHost
    {
        public void Push(IScreen screen) { }
        public void Pop() { }
        public void Quit() { }
        public void SaveBindings() { }
    }

    private static string? Fixture(string name)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var dir = Path.Combine(d.FullName, "tests", "fixtures-private", "cotab", "camp-saves", name);
            if (Directory.Exists(dir))
                return Directory.GetFiles(dir, "SAVGAM?.DAT").FirstOrDefault();
        }
        return null;
    }

    private sealed class Session : IDisposable
    {
        public required ScriptRunner Runner { get; init; }
        public required PorGame Game { get; init; }
        public required ExploreScreen Screen { get; init; }
        public required Rig Rig { get; init; }
        public required ClientPlayer Player { get; init; }
        public void Dispose() => Runner.Dispose();
    }

    private static Session Load(string name)
    {
        var save = Fixture(name)!;
        var dir = Environment.GetEnvironmentVariable("GOLDBOX_COTAB_DIR")!;
        var content = new CotabGameDirectory(dir);
        var art = PorViewArt.Load(content);
        var runner = new ScriptRunner();
        PorGame? game = null;
        var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game, TypesText = false };
        var who = new PorPlayer(player, player, player, player, QuickFight: true,
            ConfigureVm: vm => GoldBox.Characters.CotabVmHooks.Attach(vm, GoldBox.Characters.CotabProgram.Open(dir)));
        runner.Start(() => game = PorGame.FromCotabSave(content, art, save, who, 1, g => game = g));
        for (int guard = 0; game is null && runner.Fault is null && guard < 2000; guard++)
            Thread.Sleep(5);
        Assert.Null(runner.Fault);
        var input = new ActionInput(InputBindings.Defaults());
        var screen = new ExploreScreen(game!, player, runner, new NoHost(), highlight: new MenuHighlight());
        return new Session { Runner = runner, Game = game!, Screen = screen, Rig = new Rig(screen, game!, runner, input, player), Player = player };
    }

    /// <summary>Runs the script until it waits for the player (or ends).</summary>
    private static PlayerRequest? Settle(Session s)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int idle = 0;
        while (clock.Elapsed < TimeSpan.FromSeconds(60))
        {
            if (s.Runner.Pending is { } p && p is not DelayRequest)
                return p;
            Idle(s.Rig);          // a keyless pass of the area loop starts on an idle frame
            Thread.Sleep(1);
            if (s.Runner.Pending is null && !s.Runner.Busy && ++idle > 20)
                return null;
        }
        throw new TimeoutException("the script neither waited nor ended");
    }

    private static string Describe(Session s, PlayerRequest? p)
    {
        var g = s.Game;
        return $"{p?.GetType().Name} {(p as ChoiceRequest is { } c ? string.Join("/", c.Items) : "")} | script {g.Vm.CurrentScript} mode {g.Memory.GameMode} pos {g.Memory.Position.X},{g.Memory.Position.Y} | $4C9C={g.Memory.Read(0x4C9C)} $4C0C={g.Memory.Read(0x4C0C)} $4C13={g.Memory.Read(0x4C13)} $4BF2={g.Memory.Read(0x4BF2)}";
    }

    private static void Choose(Session s, int index)
    {
        for (int i = 0; i < index; i++)
            Press(s.Rig, GameAction.MenuRight);
        Press(s.Rig, GameAction.Confirm);
    }


    private static readonly string[] CampItems = ["SAVE", "VIEW", "MAGIC", "REST", "ALTER", "FIX", "EXIT"];
    private static readonly string[] Prompt = ["ENTER CITY", "JOURNEY ON", "CAMP"];

    private static ChoiceRequest Choice(PlayerRequest? p) => Assert.IsType<ChoiceRequest>(p);

    /// <summary>The camp menu's Exit: the shell's menu opens on its first word.</summary>
    private static PlayerRequest? ExitCamp(Session s)
    {
        Assert.Equal(CampItems, Choice(Settle(s)).Items);
        Choose(s, 6);
        return Settle(s);
    }

    private static void AssertOverland(Session s, int script, int location)
    {
        Assert.Equal(script, s.Game.Vm.CurrentScript);
        Assert.Equal(3, s.Game.Memory.GameMode);        // DOSBox-X s130: the big picture, no 3D view
        Assert.Equal(location, s.Game.Memory.Read(0x4C9C));
    }

    /// <summary>The camp's own effect engine (its Dispel Magic, FIX) gives an enfeebled cleric's slots back too (s236).</summary>
    [CotabStartMenuFlowTests.CotabFixtureFact("cotab", "camp-saves", "80-prompt")]
    public void The_camps_engine_gives_the_slots_of_a_feeblemind_back()
    {
        using var s = Load("80-prompt");
        Settle(s);
        var c = new EclCharacter(new byte[CreatureLayout.Cotab.RecordSize], CreatureLayout.Cotab.RecordSize, CreatureLayout.Cotab);
        for (int i = 0; i < 6; i++)
            c[CreatureField.Abilities + i] = c[CreatureField.AbilitiesPermanent + i] = 18;
        c[CreatureField.Levels] = 9;
        s.Game.Vm.CotabClassRecalc!(c);
        byte slots = c[0x12D];
        EffectHandlers.AddEffect(c, 0x44, 0, 9, false);
        c[CreatureField.Abilities + 1] = c[CreatureField.Abilities + 2] = 7;
        s.Game.Vm.CotabClassRecalc!(c);
        Assert.True(c[0x12D] < slots);
        s.Player.CampEffects(s.Game.Memory.Party!).RemoveEffect(c, 0x44);
        Assert.Equal(slots, c[0x12D]);
    }

    // DOSBox-X s130 (the same saves, made by the camp's Save): the prompt comes back after Exit with the first word
    // lit (the camp's Exit left the shared cell past the three words), and Return enters the city.
    [CotabStartMenuFlowTests.CotabFixtureFact("cotab", "camp-saves", "80-prompt")]
    public void A_save_made_at_the_overlands_prompt_camp_comes_back_to_the_prompt()
    {
        foreach (var (name, script, location, town) in new[]
        {
            ("80-prompt", 80, 3, new[] { "INN", "STORE", "BAR", "LEAVE" }),
            ("81-prompt", 81, 5, new[] { "INN", "STORE", "HALL", "TEMPLE", "BAR", "LEAVE" }),
        })
        {
            using var s = Load(name);
            Assert.Equal(Prompt, Choice(Settle(s)).Items);
            AssertOverland(s, script, location);
            Choose(s, 2);                                // CAMP
            Assert.Equal(Prompt, Choice(ExitCamp(s)).Items);
            Assert.Equal(0, s.Game.Memory.Read(0x4C0C));
            Choose(s, 0);
            Assert.Equal(town, Choice(Settle(s)).Items);
        }
    }

    // DOSBox-X s130: loaded, the patrol menu of the Standing Stones; its camp ends the run, vector 1 runs again and
    // shows the menu with the text window cleared; Journey on opens the route menu.
    [CotabStartMenuFlowTests.CotabFixtureFact("cotab", "camp-saves", "80-forest")]
    public void A_save_made_at_the_forest_patrol_camp_comes_back_to_the_patrol_menu()
    {
        using var s = Load("80-forest");
        string[] forest = ["PATROL FOREST", "JOURNEY ON", "CAMP"];
        Assert.Equal(forest, Choice(Settle(s)).Items);
        AssertOverland(s, 80, 4);
        Choose(s, 2);
        Assert.Equal(CampItems, Choice(Settle(s)).Items);
        Choose(s, 6);                                    // Exit
        // DOSBox-X s134: between the camp's Exit and vector 1's menu the program reads no key and draws no command
        // line (row 24 blank while the map is drawn); the Client drew the 3D command line and its help for a frame.
        for (int guard = 0; (s.Runner.Busy || s.Runner.Pending is not null) && guard < 4000; guard++)
            Thread.Sleep(1);
        Assert.True(s.Game.Loop.ReadsNoKey);
        var f = new IndexedFrame(320, 200);
        s.Screen.Draw(f, s.Rig.Input);
        Assert.All(f.Pixels.Skip(24 * 8 * f.Width).Take(8 * f.Width), px => Assert.Equal(0, px));
        Assert.All(f.Pixels.Skip(17 * 8 * f.Width).Take(6 * 8 * f.Width).Where((_, i) => i % f.Width is >= 8 and < 312),
            px => Assert.Equal(0, px));                  // no help lines in the text window either
        Assert.Equal(forest, Choice(Settle(s)).Items);  // no encounter: the camp's PROGRAM 9 ended the run
        Assert.Equal(0, s.Game.Memory.Read(0x4C13));
        Choose(s, 1);
        Assert.Equal(["ASHABENFORD", "ESSEMBRA", "HILLSFAR"], Choice(Settle(s)).Items);
    }

    // DOSBox-X s130: loaded with $4C0C = 1, the script goes straight to the town menu; after the inn's camp the run
    // ends and vector 1 returns to the town menu.
    [CotabStartMenuFlowTests.CotabFixtureFact("cotab", "camp-saves", "80-inn")]
    public void A_save_made_at_an_inns_camp_loads_into_the_town_menu_and_returns_to_it()
    {
        foreach (var (name, script, location, town) in new[]
        {
            ("80-inn", 80, 3, new[] { "INN", "STORE", "BAR", "LEAVE" }),
            ("81-inn", 81, 5, new[] { "INN", "STORE", "HALL", "TEMPLE", "BAR", "LEAVE" }),
        })
        {
            using var s = Load(name);
            Assert.Equal(town, Choice(Settle(s)).Items);
            AssertOverland(s, script, location);
            Choose(s, 0);                                // INN: the keeper's words, then the camp
            PlayerRequest? p = Settle(s);
            for (int guard = 0; p is not ChoiceRequest { Items.Count: 7 } && guard < 10; guard++)
            {
                Press(s.Rig, GameAction.Confirm);
                p = Settle(s);
            }
            Assert.Equal(CampItems, Choice(p).Items);
            Assert.EndsWith(" CAMPING", s.Screen.ShownStatusLine());
            Choose(s, 6);
            Assert.Equal(town, Choice(Settle(s)).Items);
            // DOSBox-X s132: the camp's way out (tpov_009d:242b → tpov_00ed:2b66) draws the line without CAMPING
            // while the town menu runs on in the same script run.
            Assert.DoesNotContain("CAMPING", s.Screen.ShownStatusLine());
        }
    }
}
