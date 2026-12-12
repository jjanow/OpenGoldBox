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

    private static string? Save()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cotab", "stitched", "SAVGAMB.DAT");
            if (File.Exists(p))
                return p;
        }
        return null;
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
        var settings = new ClientSettings { Automap = true, AutomapPanel = true };
        var session = new AutomapSession(settings, player.Qol, () => { });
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

        settings.AutomapEverywhere = true;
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
