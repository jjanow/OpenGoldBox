using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Qol;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>
/// Curse's stitched areas in the Client (docs/automap.md "Curse's stitched areas"): the DOSBox-X test save B (block 21's
/// first entry, tests/fixtures-private/cotab/stitched). MAP EVERYWHERE off: NO MAP HERE, as the program (its init sets
/// $4BFB = 1); on: the part's big map with the party on the pair. The position line keeps Curse's form (no x,y).
/// Block 53 (s173): part 2 per level (saves N), part 1 its 16 × 16 map (save I).
/// </summary>
public class CotabAutomapTests
{
    private sealed class Host : IScreenHost
    {
        public void Push(IScreen screen) { }
        public void Pop() { }
        public void Quit() { }
        public void SaveBindings() { }
    }

    private sealed class AreaUi : IAreaUi
    {
        public GoldBox.Core.Doors.DoorAction? ChooseDoorAction(GoldBox.Core.Doors.DoorBarrier barrier,
            IReadOnlyList<GoldBox.Core.Doors.DoorAction> choices) => null;
        public void Bump() { }
        public void Hold(TimeSpan time) { }
        public void Message(AreaMessage message) { }
        public bool Camp() => false;
    }

    private static string? Save(string name = "SAVGAMB.DAT")
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cotab", "stitched", name);
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    private static (PorGame Game, AutomapSession Session, ClientSettings Settings) Load(string save, ScriptRunner runner)
    {
        var dir = Environment.GetEnvironmentVariable("GOLDBOX_COTAB_DIR")!;
        var content = new CotabGameDirectory(dir);
        PorGame? game = null;
        var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game };
        var who = new PorPlayer(new ScriptedEclHost { StopWhenInputMissing = true },
            new ScriptedEncounterUi { StopWhenInputMissing = true }, new RecordingCombatRunner(), new AreaUi(),
            ConfigureVm: vm => GoldBox.Characters.CotabVmHooks.Attach(vm, GoldBox.Characters.CotabProgram.Open(dir), faithful: true));
        game = PorGame.FromCotabSave(content, PorViewArt.Load(content), Save(save)!, who, 1);
        var settings = new ClientSettings { AutomapPanel = true };
        var session = new AutomapSession(settings, player.Qol, () => { });
        session.Attach(game);
        return (game, session, settings);
    }

    [CotabStartMenuFlowTests.CotabFixtureFact("cotab", "stitched")]
    public void Block_53_part_2_shows_each_level_as_its_own_big_map()
    {
        // Save N: block 53 part 2's entry (2,4 N, pair 3,10, level 0). DOSBox-X's first 25 keys (s173): four door moves to
        // 2,5, then its north stairs down to 2,4 on level 1 with the pair 2,10.
        using var runner = new ScriptRunner();
        var (game, session, settings) = Load("SAVGAMN.DAT", runner);
        foreach (var k in "UUUURUURULULUURULUURUUULU")
            game.Loop.Execute(k switch { 'U' => AreaCommand.Forward, 'L' => AreaCommand.TurnLeft, _ => AreaCommand.TurnRight });
        Assert.Equal((2, 4, 1), (game.Memory.Position.X, game.Memory.Position.Y, (int)game.Memory.Read(0x4C07)));
        var host = new Host();
        var screen = new AutomapScreen(session, game, game.Art.Font, host);
        Assert.Equal(53011, AutomapScreen.StitchedArea(screen.Shown));
        Assert.Equal(["AREA 53 PART 2", "LEVEL 2"], screen.TitleLines); // wrapped onto row 1, not off the screen
        Assert.Equal((2, 10), screen.Cursor);
        Assert.Equal((53011, 2, 10, Facing.North), session.StitchedHere(game));
        Assert.Equal([53010, 53011], session.State.StitchedIds.Order());
        Assert.Null(session.State.Map(game.Loop.Map!.Id));
        var f = new IndexedFrame(320, 200);
        screen.Draw(f, new ActionInput(InputBindings.Defaults()));

        // With the options off the program's NO MAP HERE stands (the init sets $4BFB = 1).
        session.Features = new GoldBox.Data.Module.ModuleFeatures { AutomapEverywhere = false };
        screen = new AutomapScreen(session, game, game.Art.Font, host);
        Assert.Null(screen.Shown);
        Assert.Equal("NO MAP HERE", screen.Notice);
    }

    [CotabStartMenuFlowTests.CotabFixtureFact("cotab", "stitched")]
    public void Block_53_part_1_shows_its_16_by_16_map()
    {
        // Save I: block 53 part 1's entry ($4C08 = 0): not a map by its pair, so MAP EVERYWHERE shows the 16 × 16 map.
        using var runner = new ScriptRunner();
        var (game, session, _) = Load("SAVGAMI.DAT", runner);
        game.Loop.Execute(AreaCommand.Forward);
        var screen = new AutomapScreen(session, game, game.Art.Font, new Host());
        Assert.Null(AutomapScreen.StitchedArea(screen.Shown));
        Assert.Equal(game.Loop.Map!.Id, screen.Shown);
        Assert.Null(session.StitchedHere(game));
        Assert.Empty(session.State.StitchedIds);
    }

    [CotabStartMenuFlowTests.CotabFixtureFact("cotab", "stitched")]
    public void Off_block_21_shows_no_map_and_on_its_big_map()
    {
        var dir = Environment.GetEnvironmentVariable("GOLDBOX_COTAB_DIR")!;
        var content = new CotabGameDirectory(dir);
        PorGame? game = null;
        using var runner = new ScriptRunner();
        var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game };
        // The game runs here on scripted hosts (vector 4 exits at once: $4BF2 = 21; $4C06 = 9 stops the encounters).
        var who = new PorPlayer(new ScriptedEclHost { StopWhenInputMissing = true },
            new ScriptedEncounterUi { StopWhenInputMissing = true }, new RecordingCombatRunner(), new AreaUi(),
            ConfigureVm: vm => GoldBox.Characters.CotabVmHooks.Attach(vm, GoldBox.Characters.CotabProgram.Open(dir), faithful: true));
        game = PorGame.FromCotabSave(content, PorViewArt.Load(content), Save()!, who, 1);
        var settings = new ClientSettings { AutomapPanel = true };
        var session = new AutomapSession(settings, player.Qol, () => { },
            new GoldBox.Data.Module.ModuleFeatures { AutomapEverywhere = false }); // the scripts' limit first
        session.Attach(game);
        for (int i = 0; i < 4; i++)
            game.Loop.Execute(AreaCommand.Forward); // 8,12 E → 12,12, pair 1,20 → 5,20 (DOSBox-X's walk)
        Assert.Equal((12, 12), (game.Memory.Position.X, game.Memory.Position.Y));
        Assert.StartsWith("E ", ExploreScreen.StatusLine(game, false)); // no x,y: $4BFB = 1, as DOSBox-X ("E 00:04")

        var host = new Host();
        var screen = new AutomapScreen(session, game, game.Art.Font, host);
        Assert.Null(screen.Shown);
        Assert.Equal("NO MAP HERE", screen.Notice);
        Assert.Null(session.StitchedHere(game));
        Assert.Equal([21000], session.State.StitchedIds);    // recorded all the same
        Assert.Null(session.State.Map(game.Loop.Map!.Id));     // not on the 16 × 16 map's record

        session.Features = GoldBox.Data.Module.ModuleFeatures.All;
        screen = new AutomapScreen(session, game, game.Art.Font, host);
        Assert.Equal(21000, AutomapScreen.StitchedArea(screen.Shown));
        Assert.Equal((5, 20), screen.Cursor);
        Assert.Equal((21000, 5, 20, Facing.East), session.StitchedHere(game));
        var f = new IndexedFrame(320, 200);
        screen.Draw(f, new ActionInput(InputBindings.Defaults()));
        var (wx, wy) = screen.Window;
        for (int x = 2; x <= 5; x++) // the squares stepped on, 2,20 to 5,20
            Assert.Equal(AutomapRender.Blue, f[AutomapScreen.MapX + (x - wx) * AutomapScreen.Cell + 2, AutomapScreen.MapY + (20 - wy) * AutomapScreen.Cell + 2]);
    }
}
