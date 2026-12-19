using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using GoldBox.Core.Qol;
using GoldBox.Data.Por;
using GoldBox.Data.Games;

namespace GoldBox.Client.Tests;

/// <summary>
/// SotSB's stitched areas in the Client (docs/automap.md "Stitched areas"): on save A, the running script set to a
/// stitched one (81) with the scripts' cells as its entry leaves them. MAP EVERYWHERE off: NO MAP HERE on the screen and
/// the panel, as the program; on: the area's big map with the party on the pair. Needs GOLDBOX_SOTSB_DIR.
/// </summary>
public class SotsbAutomapTests
{
    private static string? Dir()
    {
        var d = Environment.GetEnvironmentVariable("GOLDBOX_SOTSB_DIR");
        return string.IsNullOrWhiteSpace(d) || !Directory.Exists(d) ? null : d;
    }

    public sealed class SotsbDataFactAttribute : FactAttribute
    {
        public SotsbDataFactAttribute()
        {
            if (Dir() is null)
                Skip = "needs GOLDBOX_SOTSB_DIR";
        }
    }

    private sealed class Host : IScreenHost
    {
        public void Push(IScreen screen) { }
        public void Pop() { }
        public void Quit() { }
        public void SaveBindings() { }
    }

    [SotsbDataFact]
    public void Off_a_stitched_area_shows_no_map_and_on_its_big_map()
    {
        var dir = Dir()!;
        var content = new SotsbGameDirectory(dir);
        PorGame? game = null;
        using var runner = new ScriptRunner();
        var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game };
        var who = new PorPlayer(player, player, player, player, QuickFight: true);
        game = PorGame.LoadSotsbSave(content, PorViewArt.Load(content), Path.Combine(dir, "SAVGAMA.DAT"), who, 1);
        var settings = new ClientSettings { AutomapPanel = true };
        var session = new AutomapSession(settings, player.Qol, () => { },
            new GoldBox.Data.Module.ModuleFeatures { AutomapEverywhere = false }); // the scripts' limit first
        session.Attach(game);
        // Block 81's entry from block 80 (L808E): square 0,8, pair 49,87, the program's map off.
        var m = game.Memory;
        game.Vm.SetCurrentScript(81, 3);
        m.Write(m.Profile.Cells.ViewFlag, 1);
        m.Write(0x4BFB, 1);
        m.Write(0x4CFD, 49);
        m.Write(0x4CFE, 87);
        m.Position.X = 0;
        m.Position.Y = 8;
        m.Position.Facing = Facing.East;
        game.Loop.SetMap(content.LoadMap(content.MapDisk(81) ?? 3, 81)!); // as its LOADFILES #81

        // The position line shows the pair though $4BFB = 1, as DOSBox-X does ("49,87 E", tpov_0151:316a); $4CFF turns the facing.
        Assert.StartsWith("49,87 E ", ExploreScreen.StatusLine(game, false));
        m.Write(0x4CFF, 1);
        Assert.StartsWith("49,87 S ", ExploreScreen.StatusLine(game, false));
        m.Write(0x4CFF, 0);

        var host = new Host();
        var screen = new AutomapScreen(session, game, game.Art.Font, host); // records the square on opening
        Assert.Null(screen.Shown);
        Assert.Equal("NO MAP HERE", screen.Notice);
        Assert.Null(session.StitchedHere(game));
        var panel = session.Panel(null)!;
        Assert.DoesNotContain(panel.Pixels, p => p == AutomapRender.Blue); // no square drawn, only the words
        Assert.Equal([81], session.State.StitchedIds);                     // recorded all the same, as the 16 × 16 maps are
        Assert.Null(session.State.Map(game.Loop.Map!.Id));                  // and not on the 16 × 16 map's record

        settings.AutomapReveal = true;                                     // REVEAL MAP alone shows it too (decided s159)
        Assert.Equal(81, AutomapScreen.StitchedArea(new AutomapScreen(session, game, game.Art.Font, host).Shown));
        settings.AutomapReveal = false;

        session.Features = GoldBox.Data.Module.ModuleFeatures.All;
        screen = new AutomapScreen(session, game, game.Art.Font, host);
        Assert.Equal(81, AutomapScreen.StitchedArea(screen.Shown));
        Assert.Equal((49, 87), screen.Cursor);
        Assert.Equal((81, 49, 87, Facing.East), session.StitchedHere(game));
        Assert.True(session.State.Stitched(81)!.Visited(49, 87));
        var f = new IndexedFrame(320, 200);
        screen.Draw(f, new ActionInput(InputBindings.Defaults()));
        int cell = AutomapScreen.Cell;
        var (wx, wy) = screen.Window;
        Assert.Equal(AutomapRender.Blue, f[AutomapScreen.MapX + (49 - wx) * cell + 2, AutomapScreen.MapY + (87 - wy) * cell + 2]);
        Assert.Contains(session.Panel(null)!.Pixels, p => p == AutomapRender.Blue);
    }
}
