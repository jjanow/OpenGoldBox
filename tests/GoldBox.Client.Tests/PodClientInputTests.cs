using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Pod;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>
/// s185 lane H, the Client check before PoD is declared Playable: mouse input on the PoD explore screen. A click on a
/// vertical list's row takes that row and a click on its menu words answers them (before: the lit row was taken and the
/// words did nothing); a click skips the intro; a click on the party list picks the member; the View page's Items list is
/// drawn over the page (before: hidden from every input).
/// </summary>
[Collection("PodHostScreens")] // PodClientWiring.Attach sets the host's static hooks
public class PodClientInputTests
{
    private sealed class Host : IScreenHost
    {
        public void Push(IScreen screen) { }
        public void Pop() { }
        public void Quit() { }
        public void SaveBindings() { }
    }

    /// <summary>The explore screen on a test save (or a new game) as the Client wires it, driven by injected actions and
    /// clicks the way GoldBoxGame hands them over (MapClick, then the answer injected).</summary>
    private sealed class Rig : IDisposable
    {
        public readonly ScriptRunner Runner = new();
        public readonly PodClientPlayer Player;
        public readonly PodGame Game;
        public readonly PodExploreScreen Screen;
        private readonly ActionInput input = new(InputBindings.Defaults());

        public Rig(string? pty)
        {
            var dir = TestImportCache.Import("pod-module", PodData.Dir!, importer: (g, o) => PodImporter.Import(g, o)).Dir;
            var pod = PodClient.Open(ClientOptions.Parse(["--module", dir, "--unplayable"]), null, Path.GetTempPath())!;
            PodClientWiring.Attach(pod, null, null, 'A', null, PodData.Dir);
            var glyphs = ((GoldBox.Data.Module.GameModule)pod.Content).ArtData(PodFont.Container, PodFont.Block)!;
            Player = new PodClientPlayer(Runner, pod.Content.ModuleTexts());
            Player.UseText(glyphs);
            Game = pod.NewGame(Player, 1, null);
            var game = Game;
            Player.TextColour = () => game.Memory.PodGlobals[0x38];
            if (pty is not null) // else a new game: the flow's intro (Attach sets PodClient.Flow)
                Game.LoadOriginal(File.ReadAllBytes(pty), n => File.Exists(Path.Combine(PodData.Dir!, n)) ? File.ReadAllBytes(Path.Combine(PodData.Dir!, n)) : null, 'A');
            Screen = new PodExploreScreen(pod, Game, Player, Runner, new Host(), new TextFont(glyphs),
                Path.Combine(Path.GetTempPath(), "goldbox-tests", "no-saves"), 'A');
        }

        public IndexedFrame Step(GameAction? a = null)
        {
            input.Update(default, default, default, TimeSpan.Zero, _ => null);
            if (a is { } x)
                input.Inject(x);
            Screen.Update(input);
            var f = new IndexedFrame(320, 200);
            Screen.Draw(f, input);
            return f;
        }

        /// <summary>A left click at 320 × 200 coordinates, as GoldBoxGame passes it: MapClick, its action injected.</summary>
        public void Click(int x, int y) => Step(Screen.MapClick(new ScreenClick(x, y, false)));

        public void Until(Func<bool> done, string what)
        {
            var end = DateTime.UtcNow.AddSeconds(30);
            while (!done())
            {
                Assert.True(DateTime.UtcNow < end, "waiting for " + what + ", pending " + Runner.Pending);
                Step();
                Thread.Sleep(5);
            }
        }

        public void Dispose() => Runner.Dispose();
    }

    private static Rig? Shop()
    {
        if (!PodData.Present || Fixture("saves", "shop", "SAVGAMA.PTY") is not { } pty)
            return null;
        var r = new Rig(pty);
        r.Until(() => r.Game.Loop.ReadsKeys && !r.Runner.Busy, "the area loop");
        return r;
    }

    private static void ToBuyList(Rig r)
    {
        r.Step(GameAction.Forward); // onto the bowyer's door
        r.Until(() => r.Runner.Pending is ChoiceRequest { Vertical: false }, "the bowyer's question");
        r.Step(GameAction.Confirm); // Yes
        r.Until(() => r.Runner.Pending is PodKeyMenuRequest or ChoiceRequest { Vertical: false }, "the shop menu");
        r.Step(GameAction.Confirm); // Buy
        r.Until(() => r.Runner.Pending is ChoiceRequest { Vertical: true }, "the Buy list");
    }

    [Fact]
    public void A_click_on_a_list_row_buys_that_row()
    {
        using var r = Shop();
        if (r is null)
            return;
        ToBuyList(r);
        var list = (ChoiceRequest)r.Runner.Pending!;
        string third = list.Items[2].Trim(); // "20 Bolts ... 20": the Buy list's window starts at row 1 (DS:2AC0, 1, 1, 0x26, 0x12)
        third = third[..third.IndexOf("  ", StringComparison.Ordinal)];
        r.Click(30, 3 * 8 + 4); // row 3: the third entry (the lit one is the first)
        r.Until(() => r.Runner.Pending is KeyRequest, "the purchase line");
        Assert.Contains(r.Player.Lines, l => l.Contains(third, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void A_click_on_a_lists_exit_word_leaves_it()
    {
        using var r = Shop();
        if (r is null)
            return;
        ToBuyList(r);
        // the menu row "items : Buy Exit" (tpov_0108:1d45's words after its prompt): a click on Exit
        int col = "items : Buy ".Length;
        r.Click(8 * col + 4, 24 * 8 + 4);
        r.Until(() => r.Runner.Pending is not ChoiceRequest { Vertical: true }, "the shop menu again");
        Assert.True(r.Runner.Pending is PodKeyMenuRequest or ChoiceRequest { Vertical: false });
    }

    [Fact]
    public void A_click_on_the_party_list_picks_the_member()
    {
        using var r = Shop();
        if (r is null)
            return;
        var party = r.Game.Memory.Party!;
        Assert.Equal(0, party.CurrentIndex);
        r.Click(0x12 * 8, 7 * 8 + 4); // row 7: the fourth member (names from row 4, column 0x11)
        Assert.Equal(3, party.CurrentIndex);
    }

    [Fact]
    public void The_view_pages_items_list_is_drawn_over_the_page()
    {
        using var r = Shop();
        if (r is null)
            return;
        r.Step(GameAction.View);
        r.Until(() => r.Player.PageDraws.Count > 0 && r.Runner.Pending is PodKeyMenuRequest or ChoiceRequest { Vertical: false }, "the View page");
        r.Step(GameAction.Confirm); // Items (lit first)
        r.Until(() => r.Runner.Pending is ChoiceRequest { Vertical: true }, "the Items list");
        Assert.NotEmpty(r.Player.PageDraws); // the page is still up under the list
        var f = r.Step();
        // the lit first row (tpov_0108:192d: ink 0 on the bright paper 15) on row 17 of the text window
        int lit = 0;
        for (int y = 17 * 8; y < 18 * 8; y++)
            for (int x = 8; x < 8 * 8; x++)
                if (f[x, y] == 15)
                    lit++;
        Assert.True(lit > 100, $"the Items list's lit row is not drawn ({lit} bright pixels)");
    }

    [Fact]
    public void A_click_skips_the_intro_pictures()
    {
        using var r = Shop();
        if (r is null)
            return;
        // the flow's VACE intro and the introduction's pages take any key (PodExploreScreen.Pictures.cs): a click too
        r.Runner.Start(() => r.Player.Animation("intro"));
        Assert.IsType<PodVaceRequest>(r.Runner.Pending);
        Assert.Equal(GameAction.Confirm, r.Screen.MapClick(new ScreenClick(160, 100, false)));
        r.Runner.Answer(null);
        r.Runner.Start(() => r.Player.Introduction(new GoldBox.Core.Game.PodIntro()));
        Assert.IsType<PodIntroRequest>(r.Runner.Pending);
        Assert.Equal(GameAction.Confirm, r.Screen.MapClick(new ScreenClick(160, 100, false)));
    }

    [Fact]
    public void Escape_answers_the_exit_word_of_a_word_line()
    {
        using var runner = new ScriptRunner();
        var player = new PodClientPlayer(runner, null);
        ushort answer = 0xFFFF;
        runner.Start(() => answer = player.Menu(null, ["Items", "Trade", "Drop", "Exit"], false));
        Assert.Equal(3, Assert.IsType<ChoiceRequest>(runner.Pending).CancelIndex);
        runner.Answer(3);
        Assert.Equal(3, answer);
        runner.Start(() => player.Menu(null, ["Yes", "No"], false));
        Assert.Null(Assert.IsType<ChoiceRequest>(runner.Pending).CancelIndex); // no Exit word: Escape is read again
        runner.Answer(0);
    }

    [Fact]
    public void Escape_leaves_the_view_page()
    {
        using var r = Shop();
        if (r is null)
            return;
        r.Step(GameAction.View);
        r.Until(() => r.Player.PageDraws.Count > 0 && r.Runner.Pending is ChoiceRequest { Vertical: false }, "the View page");
        r.Step(GameAction.MenuRight); // Right lights the next word: no answer
        r.Step(GameAction.MenuDown); // Down on a one-row line: an extended key the View loop ignores, not Exit
        r.Step();
        Assert.IsType<ChoiceRequest>(r.Runner.Pending);
        Assert.NotEmpty(r.Player.PageDraws);
        r.Step(GameAction.Cancel); // tpov_00aa:0c9d with DS:AAE6 set: Escape is Exit
        r.Until(() => !r.Runner.Busy && r.Game.Loop.ReadsKeys, "the area loop again");
    }

    /// <summary>s185 lane J: the camp menu's extended keys go to the member keys tpov_00aa:2f7b: Up / Down, the Client's
    /// member keys (Home / End, the pad's triggers) and a click on a name pick the member while the menu stays up.</summary>
    [Fact]
    public void The_camp_menu_picks_the_member_by_key_pad_and_click()
    {
        using var r = Shop();
        if (r is null)
            return;
        var party = r.Game.Memory.Party!;
        party.CurrentIndex = 0;
        r.Runner.Start(() => PodHostScreens.Camp(r.Game));
        r.Until(() => r.Runner.Pending is PodKeyMenuRequest { Members: true }, "the camp menu");
        r.Step(GameAction.NextMember); // End / the right trigger
        r.Until(() => party.CurrentIndex == 1 && r.Runner.Pending is PodKeyMenuRequest, "the next member");
        r.Step(GameAction.MenuDown); // Down: tpov_00aa:2f7b 0x50
        r.Until(() => party.CurrentIndex == 2 && r.Runner.Pending is PodKeyMenuRequest, "Down");
        r.Step(GameAction.PreviousMember);
        r.Until(() => party.CurrentIndex == 1 && r.Runner.Pending is PodKeyMenuRequest, "the previous member");
        r.Click(0x12 * 8, 7 * 8 + 4); // row 7: the fourth member (game mode 2: names from column 0x11)
        r.Until(() => party.CurrentIndex == 3 && r.Runner.Pending is PodKeyMenuRequest { Members: true }, "the click");
        r.Step(GameAction.Cancel); // Escape = Exit
        r.Until(() => !r.Runner.Busy, "the camp's end");
    }

    /// <summary>s185 lane J: the member pick (the cast's target, Trade, the paladin) on the Client: the pick lit in the
    /// party list moves with the member keys, Select answers it, a click on a name picks that member, Exit nobody.</summary>
    [Fact]
    public void The_member_pick_answers_by_key_and_click()
    {
        using var r = Shop();
        if (r is null)
            return;
        var party = r.Game.Memory.Party!;
        party.CurrentIndex = 0;
        r.Player.Party = () => r.Game.Memory.Party;
        int? picked = -1;
        r.Runner.Start(() => picked = r.Player.PickMember("Cast Spell on whom"));
        r.Until(() => r.Runner.Pending is PodKeyMenuRequest { Members: true }, "the pick");
        Assert.Equal("Cast Spell on whom ", ((PodKeyMenuRequest)r.Runner.Pending!).Prompt);
        r.Step(GameAction.NextMember);
        r.Until(() => r.Player.PickLit == 1 && r.Runner.Pending is PodKeyMenuRequest, "the pick moved");
        Assert.Equal(0, party.CurrentIndex); // the pick is not the current member
        r.Step(GameAction.Confirm); // Select (lit first)
        r.Until(() => !r.Runner.Busy, "the answer");
        Assert.Equal(1, picked);
        Assert.Null(r.Player.PickLit);
        r.Runner.Start(() => picked = r.Player.PickMember("Trade with Whom?"));
        r.Until(() => r.Runner.Pending is PodKeyMenuRequest, "the second pick");
        r.Click(0x12 * 8, 6 * 8 + 4);
        r.Until(() => !r.Runner.Busy, "the click's answer");
        Assert.Equal(2, picked);
        r.Runner.Start(() => picked = r.Player.PickMember("Trade with Whom?"));
        r.Until(() => r.Runner.Pending is PodKeyMenuRequest, "the third pick");
        r.Step(GameAction.Cancel);
        r.Until(() => !r.Runner.Busy, "Escape");
        Assert.Null(picked);
    }

    /// <summary>s185 lane J: the rest-time menu (tpov_00b2:05f1) has its seven words alone on the bottom row (they fit in
    /// 40 columns) and the rest-time line in the text window's first row; Up adds 5 minutes, Escape leaves.</summary>
    [Fact]
    public void The_rest_time_menu_fits_the_bottom_row()
    {
        using var r = Shop();
        if (r is null)
            return;
        var rest = PodHostScreens.NewRest(r.Game);
        var menu = new GoldBox.Core.Game.PodRestTimeMenu(r.Game.Camp, r.Game.Memory.Party!.Members);
        bool? result = null;
        r.Runner.Start(() => result = rest.ChooseRestTime!(menu));
        r.Until(() => r.Runner.Pending is PodKeyMenuRequest, "the rest-time menu");
        var k = (PodKeyMenuRequest)r.Runner.Pending!;
        Assert.Null(k.Prompt);
        Assert.Equal(7, k.Items.Count);
        Assert.True(string.Join(' ', k.Items).Length <= 40);
        Assert.StartsWith("Rest Time", r.Player.Lines[0], StringComparison.OrdinalIgnoreCase);
        int before = r.Game.Camp.RestTime[GoldBox.Core.Game.CampTime.Minutes];
        r.Step(GameAction.MenuUp); // Up = Add: +5 minutes (minutes highlighted)
        r.Until(() => r.Game.Camp.RestTime[GoldBox.Core.Game.CampTime.Minutes] != before || r.Game.Camp.RestTime[GoldBox.Core.Game.CampTime.TenMinutes] != 0, "Add");
        r.Until(() => r.Runner.Pending is PodKeyMenuRequest, "the menu again");
        r.Step(GameAction.Cancel);
        r.Until(() => !r.Runner.Busy, "Exit");
        Assert.False(result);
    }

    /// <summary>s185 lane J: the view's click zones are the 88 × 88 window at (24, 24), split as the other games'.</summary>
    [Fact]
    public void View_clicks_step_and_turn_on_the_3d_window()
    {
        Assert.Equal(GameAction.Forward, PodExploreScreen.ViewClick(24 + 44, 24 + 20));
        Assert.Equal(GameAction.TurnAround, PodExploreScreen.ViewClick(24 + 44, 24 + 80));
        Assert.Equal(GameAction.TurnLeft, PodExploreScreen.ViewClick(24 + 5, 24 + 44));
        Assert.Equal(GameAction.TurnRight, PodExploreScreen.ViewClick(24 + 80, 24 + 44));
        Assert.Null(PodExploreScreen.ViewClick(10, 10)); // the frame, not the view
        Assert.Null(PodExploreScreen.ViewClick(24 + 88, 50));
    }

    /// <summary>s185 lane J: a click in the view's middle steps forward, as the Up key (the shop save: the bowyer's door).</summary>
    [Fact]
    public void A_click_on_the_view_steps_forward()
    {
        using var r = Shop();
        if (r is null)
            return;
        r.Click(24 + 44, 24 + 20);
        r.Until(() => r.Runner.Pending is ChoiceRequest { Vertical: false }, "the bowyer's question");
    }

    private static string? Fixture(params string[] rel)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine([d.FullName, "tests", "fixtures-private", "pod", "dosbox-v1.10", .. rel]);
            if (File.Exists(p))
                return p;
        }
        return null;
    }
}
