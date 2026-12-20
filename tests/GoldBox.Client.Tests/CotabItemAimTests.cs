using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Por;
using Microsoft.Xna.Framework.Input;
using Xunit;
using static GoldBox.Client.Tests.CotabCommandLineTests;

namespace GoldBox.Client.Tests;

/// <summary>Curse's menu cell DS:72AE is shared by every menu, so an item's Aim menu opens on the cell the Items menu
/// left (docs/re/cotab-fight.md "Aim").</summary>
public class CotabItemAimTests
{
    private sealed class NoHost : IScreenHost
    {
        public void Push(IScreen screen) { }
        public void Pop() { }
        public void Quit() { }
        public void SaveBindings() { }
    }

    private static string? Fixture()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cotab", "wand-fight");
            if (Directory.Exists(p))
                return p;
        }
        return null;
    }

    private static void Key(Rig r, Keys k)
    {
        r.Input.Update(new KeyboardState(k), default, default, TimeSpan.Zero, _ => null);
        r.Screen.Update(r.Input);
        r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
    }

    /// <summary>DOSBox-X s127 (a readied wand): Use, then U on the wand, and the Aim menu "NEXT PREV
    /// MANUAL TARGET CENTER EXIT" comes up with PREV lit; the Items menu's lit entry, Use, was its second. The Client
    /// matches (the cell stays on the second entry).</summary>
    private static void OnTheFightsItemsPage(Action<Rig, ExploreScreen, IndexedFrame> then)
    {
        var dir = Environment.GetEnvironmentVariable("GOLDBOX_COTAB_DIR")!;
        var temp = Directory.CreateTempSubdirectory("cotab-wand");
        foreach (var f in Directory.GetFiles(Fixture()!))
            File.Copy(f, Path.Combine(temp.FullName, Path.GetFileName(f)));
        var content = new CotabGameDirectory(dir);
        var art = PorViewArt.Load(content);
        var runner = new ScriptRunner();
        PorGame? game = null;
        var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game, TypesText = false };
        var who = new PorPlayer(player, player, player, player, FightMenu: player.Chooser,
            ConfigureVm: vm => GoldBox.Characters.CotabVmHooks.Attach(vm, GoldBox.Characters.CotabProgram.Open(dir)));
        try
        {
            runner.Start(() => game = PorGame.FromCotabSave(content, art, Path.Combine(temp.FullName, "SAVGAMD.DAT"), who, 1, g => game = g));
            for (int guard = 0; game is null && runner.Fault is null && guard < 2000; guard++)
                Thread.Sleep(5);
            Assert.Null(runner.Fault);
            var input = new ActionInput(InputBindings.Defaults());
            var screen = new ExploreScreen(game!, player, runner, new NoHost(), highlight: new MenuHighlight());
            var r = new Rig(screen, game!, runner, input, player);
            var seen = new List<string>();
            var frame = new IndexedFrame(320, 200);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (!(player.FightView.Active && runner.Pending is ChoiceRequest { Items: ["MOVE", ..], Vertical: false }) && clock.Elapsed < TimeSpan.FromSeconds(25))
            {
                if (runner.Pending is null or DelayRequest)
                {
                    Thread.Sleep(1);
                    screen.Draw(frame, input);
                    Idle(r);
                }
                else
                {
                    seen.Add(runner.Pending is ChoiceRequest cc ? "C:" + string.Join(",", cc.Items) : runner.Pending is ListRequest lq ? "L:" + string.Join(",", lq.Actions) + "|" + string.Join(",", lq.Rows.Take(3)) : runner.Pending!.GetType().Name);
                    Press(r, GameAction.Confirm);
                }
            }
            Assert.True(player.FightView.Active && runner.Pending is ChoiceRequest, string.Join(" | ", seen.Take(6)) + " pending " + runner.Pending + " fault " + runner.Fault + " fight " + player.FightView.Active + " busy " + runner.Busy);
            var menu = Assert.IsType<ChoiceRequest>(runner.Pending);
            Assert.Equal(["MOVE", "AIM", "USE"], menu.Items.Take(3)); // the shell's line
            Key(r, Keys.U);                                // Use: the Items page
            Assert.IsType<PageRequest>(runner.Pending);
            then(r, screen, frame);
        }
        finally
        {
            runner.Dispose();
            temp.Delete(true);
        }
    }

    [CotabStartMenuFlowTests.CotabFixtureFact("cotab", "wand-fight")]
    public void An_items_aim_menu_opens_on_prev_because_use_left_the_cell_on_the_second_entry() =>
        OnTheFightsItemsPage((r, screen, frame) =>
        {
            var runner = r.Runner;
            var input = r.Input;
            Key(r, Keys.U);                                // Use on the wand
            for (int g = 0; g < 400 && !(runner.Pending is ChoiceRequest c && c.Items.Contains("PREV")); g++)
            {
                if (runner.Pending is null or DelayRequest)
                {
                    Thread.Sleep(1);
                    screen.Draw(frame, input);             // the item message's pause
                    Idle(r);
                }
                else
                    Press(r, GameAction.Confirm);
            }
            var aim = Assert.IsType<ChoiceRequest>(runner.Pending);
            Assert.Equal(["NEXT", "PREV"], aim.Items.Take(2));
            Idle(r);
            Assert.Equal(1, r.Screen.MenuHighlight);       // PREV lit (DOSBox-X s127, the Client s130)
        });

    /// <summary>Ours (ITEM DETAILS, s211): the fight's Items page is the shell's Items page, DETAILS mark included; L opens
    /// the details page over the fight and Escape brings the Items page back.</summary>
    [CotabStartMenuFlowTests.CotabFixtureFact("cotab", "wand-fight")]
    public void The_fights_items_page_has_the_shells_details_page() =>
        OnTheFightsItemsPage((r, screen, frame) =>
        {
            var page = Assert.IsType<PageRequest>(r.Runner.Pending);
            Assert.True(page.ItemDetails);
            Assert.Contains(r.Player.FightView.Page!.Texts, t => t.Text == PartyQol.DetailsWord);
            Key(r, Keys.L);
            var details = Assert.IsType<PageRequest>(r.Runner.Pending);
            Assert.Single(details.Entries);
            Assert.Contains(r.Player.FightView.Page!.Texts, t => t.Text.StartsWith("ITEM DETAILS", StringComparison.Ordinal));
            Key(r, Keys.Escape);
            Assert.True(Assert.IsType<PageRequest>(r.Runner.Pending).ItemDetails); // the Items page again
            // the pad's X opens it as well
            r.Input.Update(default, new GamePadState(default, default, new GamePadButtons(Buttons.X), default), default, TimeSpan.Zero, _ => null);
            r.Screen.Update(r.Input);
            r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
            Assert.Single(Assert.IsType<PageRequest>(r.Runner.Pending).Entries);
            Key(r, Keys.Escape);
            Assert.True(Assert.IsType<PageRequest>(r.Runner.Pending).ItemDetails);
        });
}
