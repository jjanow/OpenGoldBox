using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Qol;
using GoldBox.Core.Game;
using GoldBox.Data.Module.Dqk;
using GoldBox.Data.Pod;

namespace GoldBox.Client.Tests;

/// <summary>The fight's view follows the fighters in a Dark Queen fight (Pools of Darkness runs the same code), and the
/// automap's export holds the whole of a long map.</summary>
[Collection("PodHostScreens")]
public sealed class DqkFightViewTests
{
    private sealed class Left : Exception;

    private static void Fought(Action<Fight, CombatMap, CombatView, CombatChooser> run)
    {
        var dir = TestImportCache.Import("dqk-module", DqkData.Dir!, importer: (g, o) => DqkImporter.Import(g, o)).Dir;
        var module = DqkModule.Open(ClientOptions.Parse(["--module", dir, "--unplayable"]), null, Path.GetTempPath())!;
        module.Attach(null);
        using var runner = new ScriptRunner();
        PodGame game = null!;
        game = module.NewGame(module.NewPlayer(runner, () => game, new MenuHighlight()), 1,
            module.SavePath("A", Path.Combine(Path.GetTempPath(), "goldbox-tests", "no-saves")));
        for (int k = 0; k < 2; k++)
        {
            var m = game.LoadMonster(1, 1, 8)!;
            game.Memory.Party!.Members.Add(m);
            game.Vm.PodMonsters.Add(m);
        }
        var before = PodHostScreens.RunFight;
        bool ran = false;
        PodHostScreens.RunFight = f =>
        {
            ran = true;
            var view = new CombatView { Fight = f, Speed = 0 };
            run(f, (CombatMap)f.Map!, view, new CombatChooser(_ => null, view));
            throw new Left(); // what follows a fight asks the player, and nobody answers here
        };
        try
        {
            PodHostScreens.Fight(game);
        }
        catch (Left)
        {
        }
        finally
        {
            PodHostScreens.RunFight = before;
        }
        Assert.True(ran);
    }

    private static void Origin(CombatMap map, int x, int y)
    {
        (map.Arena.ViewX, map.Arena.ViewY) = ((sbyte)x, (sbyte)y);
        map.PodSquares.ScreenOffsets();
    }

    /// <summary>0x272A3 passes - 1 to the list, which steps down past the headings (0x100D5): the first spell is lit, the first
    /// heading above it in the window.</summary>
    [DqkFact]
    public void The_cast_list_opens_on_the_first_spell() => Fought((f, map, view, _) =>
    {
        ListRequest? shown = null;
        var chooser = new CombatChooser(q =>
        {
            shown = q as ListRequest ?? shown;
            return null;
        }, view);
        var caster = f.List.First(c => c[FightRules.Hostile] == 0 && ((FightSpells)f.Spells!).Castable(f, c).Count > 1);
        Assert.Null(chooser.ChooseSpell(new FightMenu(f, caster, chooser), []));
        Assert.Contains(0, shown!.Labels);
        Assert.True(shown.Rows.Count > 3);
        var page = new ListPage { Shared = new MenuHighlight() };
        page.Sync(shown);
        Assert.Equal((1, 0), (page.SelectedRow, page.Top));
    });

    /// <summary>0x2B615(creature, 2) at a turn's start: a member off the view gets it; a foe nobody sees doesn't
    /// (DS:C3F5).</summary>
    [DqkFact]
    public void A_turn_brings_the_view_to_the_member_but_not_to_an_unseen_foe() => Fought((f, map, view, chooser) =>
    {
        var member = f.List.First(c => c[FightRules.Hostile] == 0 && map.OnMap(c));
        var foe = f.List.First(c => c[FightRules.Hostile] == 1 && map.OnMap(c));
        var (mx, my) = map.Position(member);
        int far = mx > 25 ? 0 : 43;
        Origin(map, far, 0);
        view.Rebuild(far + 3, 3, 3);
        Assert.False(view.InView(mx, my));

        chooser.TurnStarted(foe);
        Assert.Equal((far, 0), (view.ViewX, view.ViewY));

        chooser.TurnStarted(member);
        Assert.InRange(mx - view.ViewX, 1, 5);
        Assert.InRange(my - view.ViewY, 1, 5);
        Assert.True(map.PodSquares.IconInView(true, member)); // the slots' screen offsets came along
    });

    /// <summary>A spell's flight across the map takes the view with it, and the next turn brings it back.</summary>
    [DqkFact]
    public void A_turn_after_a_long_flight_is_in_view() => Fought((f, map, view, chooser) =>
    {
        var member = f.List.First(c => c[FightRules.Hostile] == 0 && map.OnMap(c));
        var (mx, my) = map.Position(member);
        chooser.TurnStarted(member);
        int tx = mx > 25 ? mx - 20 : mx + 20;
        chooser.Flight(FlightAnimation.Bolt(mx, my, tx, my));
        Assert.True(view.InView(tx, my));
        Assert.False(map.PodSquares.IconInView(false, member));
        chooser.TurnStarted(member);
        Assert.True(view.InView(mx, my));
    });

    /// <summary>The export of a 20 x 39 map (Kristophan) and of a 39 x 20 one is as wide and as high as the map.</summary>
    [Theory]
    [InlineData(20, 39)]
    [InlineData(39, 20)]
    public void The_map_export_is_as_big_as_its_map(int width, int height)
    {
        const int cell = 12;
        var map = new AreaMap(new byte[4 * width * height], width, height);
        var f = AutomapSession.ExportFrame(38, map, null, true, null, AutomapOverlay.None);
        Assert.Equal((width * cell + 128, height * cell + 8), (f.Width, f.Height));
        Assert.Equal(AutomapRender.DarkGrey, f[4 + width * cell - 1, 4 + height * cell - 1]); // its last square is drawn
    }
}
