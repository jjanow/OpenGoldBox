using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Pod;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>Pools of Darkness played on the shell's explore screen with keys, pad and mouse: the bowyer's shop (test save
/// <c>shop</c>: a step onto the door), the View page, the camp, the member pick, the amounts.</summary>
[Collection("PodHostScreens")] // the rig sets the host's static hooks
public class PodClientInputTests
{
    private static void ToBuyList(PodRig r)
    {
        r.Step(GameAction.Forward); // onto the bowyer's door
        var question = r.NextLine(null, "the bowyer's question");
        r.Step(GameAction.Confirm); // Yes
        r.NextLine(question, "the shop menu");
        r.Step(GameAction.Confirm); // Buy
        r.Until(() => r.Runner.Pending is ListRequest, "the Buy list");
    }

    private static string Row(ListRequest l, int i) => l.Rows[i].Trim();

    [Fact]
    public void The_adventure_menu_frame_party_and_status_are_the_shells()
    {
        using var r = PodRig.OnSave("shop");
        if (r is null)
            return;
        var f = r.Frame();
        Assert.Equal(ShellFrame.Pixel(ShellFrame.Piece.Corner, 1, 0), f[1, 0]);
        Assert.Equal(ShellFrame.Pixel(ShellFrame.Piece.Vertical, 3, 0), f[16 * 8 + 3, 8 * 8]);
        Assert.Contains(Enumerable.Range(0, 22 * 8), x => f[17 * 8 + x, 4 * 8 + 3] != 0);  // the first member's row
        Assert.Contains(Enumerable.Range(0, 22 * 8), x => f[17 * 8 + x, 15 * 8 + 3] != 0); // the status line
        Assert.Matches(@"^\d+,\d+ [NESW]+ \d\d:\d\d$", ExploreScreen.StatusLine(r.Game, false));
        Assert.Contains(Enumerable.Range(0, 320), x => f[x, 24 * 8 + 3] != 0);
    }

    /// <summary>SAVE from the adventure menu (the 1992 shell's, on PoD as elsewhere): the slot menu, then the save file.</summary>
    [Fact]
    public void Save_is_on_the_adventure_menu_and_writes_the_slot()
    {
        var saves = GoldBox.Core.Tests.Support.TestTemp.Track(Path.Combine(Path.GetTempPath(), "goldbox-tests", "pod-save-" + Guid.NewGuid().ToString("N")[..8]));
        Directory.CreateDirectory(saves);
        try
        {
            using var r = PodRig.OnSave("shop", savesRoot: saves);
            if (r is null)
                return;
            r.Step(GameAction.SaveAnywhere);
            r.NextLine(null, "the slot menu");
            r.Step(key: Microsoft.Xna.Framework.Input.Keys.C);
            r.Until(() => r.AtCommands, "the adventure menu again");
            Assert.True(File.Exists(Path.Combine(saves, "pod", "c.json")));
        }
        finally
        {
            Directory.Delete(saves, true);
        }
    }

    [Fact]
    public void A_row_of_the_buy_list_is_picked_by_click_and_bought()
    {
        using var r = PodRig.OnSave("shop", rate: 20);
        if (r is null)
            return;
        ToBuyList(r);
        var list = (ListRequest)r.Runner.Pending!;
        string third = Row(list, 2);
        third = third[..third.IndexOf("  ", StringComparison.Ordinal)];
        int items = r.Game.Memory.Party!.Members.Sum(m => m.Items.Count);
        r.Click(30, (list.FirstRow + 2) * 8 + 4);
        if (ReferenceEquals(r.Runner.Pending, list))
            r.Step(GameAction.Confirm); // the row lit: the lit word Buy on it
        r.Until(() => r.Player.Text.Lines.Any(l => l.Contains(third, StringComparison.OrdinalIgnoreCase)), "the purchase line");
        Assert.Equal(items + 1, r.Game.Memory.Party!.Members.Sum(m => m.Items.Count));
    }

    [Fact]
    public void Escape_leaves_the_buy_list_to_the_shop_menu()
    {
        using var r = PodRig.OnSave("shop");
        if (r is null)
            return;
        ToBuyList(r);
        r.Step(GameAction.Cancel);
        Assert.Contains(r.NextLine(null, "the shop menu again").Items, w => w.Equals("BUY", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void A_click_on_the_party_list_picks_the_member()
    {
        using var r = PodRig.OnSave("shop");
        if (r is null)
            return;
        var party = r.Game.Memory.Party!;
        Assert.Equal(0, party.CurrentIndex);
        r.Click(0x12 * 8, 7 * 8 + 4); // row 7: the fourth member
        Assert.Equal(3, party.CurrentIndex);
        r.Step(GameAction.PreviousMember);
        Assert.Equal(2, party.CurrentIndex);
    }

    [Fact]
    public void View_shows_the_page_and_its_items_list_and_escape_leaves_both()
    {
        using var r = PodRig.OnSave("shop", rate: 20);
        if (r is null)
            return;
        var who = r.Game.Memory.Party!.Current!;
        r.Step(GameAction.View);
        r.Until(() => r.Player.PageDraws.Count > 0 && r.Line is not null, "the View page");
        var menu = r.Line!;
        var page = r.Frame();
        Assert.Contains(Enumerable.Range(8, 100), x => page[x, 8 + 3] != 0); // the name on row 1
        r.Step(GameAction.Confirm); // Items
        // the shell's Items page (s210: PoD's is the one page of every game)
        r.Until(() => r.Runner.Pending is CharacterPageRequest { ItemsPage: true }, "the Items page");
        byte ready = who.Items[0][0x34];
        var first = (CharacterPageRequest)r.Runner.Pending!;
        int readyEntry = Array.FindIndex(first.Entries.ToArray(), e => e.Trim().StartsWith("READY", StringComparison.OrdinalIgnoreCase));
        Assert.True(readyEntry >= 0, $"no READY on the page: {string.Join(",", first.Entries)}");
        r.Runner.Answer(new ListAnswer(readyEntry, 0)); // Ready on the first row
        r.Until(() => r.Runner.Pending is KeyRequest || (r.Runner.Pending is CharacterPageRequest p && !ReferenceEquals(p, first)), "Ready's answer");
        Assert.True(r.Runner.Pending is KeyRequest || who.Items[0][0x34] != ready, "Ready did not act on the first item");
        if (r.Runner.Pending is KeyRequest)
            r.Step(GameAction.Confirm);
        r.Until(() => r.Runner.Pending is CharacterPageRequest { ItemsPage: true }, "the page again");
        var again = (CharacterPageRequest)r.Runner.Pending!;
        r.Runner.Answer(new ListAnswer(again.CancelEntry, 0)); // EXIT leaves the page
        r.NextLine(menu, "the View menu again");
        r.Step(GameAction.Cancel);
        r.Until(() => r.AtCommands, "the adventure menu again");
        Assert.Empty(r.Player.PageDraws);
    }

    [Fact]
    public void The_camp_menu_has_the_shells_line_and_picks_the_member_by_key_pad_and_click()
    {
        var saves = Path.Combine(Path.GetTempPath(), "goldbox-tests", "pod-no-saves");
        using var r = PodRig.OnSave("shop", savesRoot: saves);
        if (r is null)
            return;
        var party = r.Game.Memory.Party!;
        party.CurrentIndex = 0;
        r.Step(GameAction.Encamp);
        var camp = r.NextLine(null, "the camp menu");
        Assert.Equal(["SAVE", "LOAD", "VIEW", "MAGIC", "ALTER", "EXIT"], camp.Items); // no REST / FIX where its encounter is certain
        r.Step(GameAction.NextMember); // End / the right trigger
        var again = r.NextLine(camp, "the line after End");
        Assert.Equal(1, party.CurrentIndex);
        r.Step(GameAction.MenuDown);
        again = r.NextLine(again, "the line after Down");
        Assert.Equal(2, party.CurrentIndex);
        r.Step(GameAction.PreviousMember);
        again = r.NextLine(again, "the line after Home");
        Assert.Equal(1, party.CurrentIndex);
        r.Click(0x12 * 8, 7 * 8 + 4); // row 7: the fourth member
        again = r.NextLine(again, "the line after the click");
        Assert.Equal(3, party.CurrentIndex);
        r.Step(GameAction.Cancel); // Escape = Exit
        r.Until(() => r.AtCommands, "the camp's end");
    }

    /// <summary>The camp's LOAD in every module: the unsaved question, the slot menu, then the screen opens the save.</summary>
    [Fact]
    public void The_camps_load_hands_the_slot_to_the_screen()
    {
        var saves = GoldBox.Core.Tests.Support.TestTemp.Track(Path.Combine(Path.GetTempPath(), "goldbox-tests", "pod-camp-load-" + Guid.NewGuid().ToString("N")[..8]));
        Directory.CreateDirectory(saves);
        try
        {
            using var r = PodRig.OnSave("shop", savesRoot: saves);
            if (r is null)
                return;
            PodModule.WriteSave(r.Game, 'B', saves);
            r.Step(GameAction.Encamp);
            var camp = r.NextLine(null, "the camp menu");
            r.Step(key: Microsoft.Xna.Framework.Input.Keys.L);
            var unsaved = r.NextLine(camp, "load anyway?");
            Assert.Equal(2, unsaved.Items.Count);
            r.Step(key: Microsoft.Xna.Framework.Input.Keys.Y);
            var slots = r.NextLine(unsaved, "the slot menu");
            Assert.Contains(slots.Items, w => w.Trim().Equals("B", StringComparison.OrdinalIgnoreCase));
            r.Step(key: Microsoft.Xna.Framework.Input.Keys.B);
            for (int i = 0; i < 200 && r.Runner.Busy; i++)
                Thread.Sleep(5);
            Assert.Equal('B', Assert.IsType<HallLoadException>(r.Runner.Fault).Slot);
        }
        finally
        {
            Directory.Delete(saves, true);
        }
    }

    [Fact]
    public void The_member_pick_answers_by_key_and_click()
    {
        using var r = PodRig.OnSave("shop");
        if (r is null)
            return;
        var party = r.Game.Memory.Party!;
        var player = (IPodPlayer)r.Player;
        party.CurrentIndex = 0;
        int? picked = -1;
        var words = new[] { "Select", "Exit" };
        bool Lit(int k) => r.Player.RosterLitOverride(out var lit) && ReferenceEquals(lit, party.Members[k]);
        r.Runner.Start(() => picked = player.PickMember("Cast Spell on whom", words, PodPickArgs.Target(0)));
        var line = r.NextLine(null, "the pick");
        Assert.Equal("Cast Spell on whom", line.MenuPrompt);
        r.Step(GameAction.NextMember);
        line = r.NextLine(line, "the pick moved");
        Assert.True(Lit(1));
        Assert.Equal(0, party.CurrentIndex); // the pick is not the current member
        r.Step(GameAction.Confirm); // Select
        r.Until(() => !r.Runner.Busy, "the answer");
        Assert.Equal(1, picked);
        Assert.False(r.Player.RosterLitOverride(out _));
        r.Runner.Start(() => picked = player.PickMember("Trade with Whom?", words, PodPickArgs.Target(0)));
        line = r.NextLine(null, "the second pick");
        r.Click(0x12 * 8, 6 * 8 + 4);
        r.NextLine(line, "the click lights");
        Assert.True(Lit(2));
        r.Click(0x12 * 8, 6 * 8 + 4);
        r.Until(() => !r.Runner.Busy, "the click's answer");
        Assert.Equal(2, picked);
        r.Runner.Start(() => picked = player.PickMember("Trade with Whom?", words, PodPickArgs.Target(0)));
        r.NextLine(null, "the third pick");
        r.Step(GameAction.Cancel);
        r.Until(() => !r.Runner.Busy, "Escape");
        Assert.Null(picked);
        r.Runner.Start(() => picked = player.PickMember("Who?", words, PodPickArgs.Who(1)));
        r.NextLine(null, "WHO's pick");
        r.Step(GameAction.Cancel);
        r.Until(() => !r.Runner.Busy, "WHO's Escape");
        Assert.Equal(1, picked); // WHO's Escape answers the lit member
    }

    /// <summary>A script's damage lines page a full text window; until s239 they went on at its top over the script's text.</summary>
    [Theory]
    [InlineData(20, 0, 21)] // room below: the next row
    [InlineData(22, 1, 17)] // the last row used: a key, the window cleared
    [InlineData(23, 1, 17)] // the text just before filled it
    public void A_damage_line_never_overwrites_the_text(int cursorRow, int keys, int row)
    {
        using var r = PodRig.OnSave("shop");
        if (r is null)
            return;
        var text = r.Player.Text;
        int asked = 0;
        text.Clear();
        for (int k = 17; k <= Math.Min(cursorRow, 22); k++)
            text.Put(k, 1, new string('x', 38));
        text.MoveTo(1, cursorRow);
        text.Pause = () => asked++;
        r.Runner.Start(() => ((IPodPlayer)r.Player).HitLine("  Someone is hit"));
        r.Until(() => !r.Runner.Busy, "the line");
        Assert.Equal(keys, asked);
        Assert.Equal("SOMEONE IS HIT", text.Lines[row - 17].Trim());
        Assert.Equal(keys > 0 ? 0 : 4, text.Lines.Count(l => l.Contains("xxx", StringComparison.Ordinal)));
    }

    [Fact]
    public void The_amount_question_is_the_shells_and_escape_answers_nothing()
    {
        using var r = PodRig.OnSave("shop");
        if (r is null)
            return;
        long got = -1;
        r.Runner.Start(() => got = ((IPodPlayer)r.Player).InputAmount("Take: ", 250, 10));
        r.Until(() => r.Runner.Pending is TextRequest { Numeric: true, Maximum: 250 }, "the amount question");
        foreach (var k in new[] { Microsoft.Xna.Framework.Input.Keys.D4, Microsoft.Xna.Framework.Input.Keys.D2 })
        {
            r.Step(key: k);
            r.Step();
        }
        r.Step(key: Microsoft.Xna.Framework.Input.Keys.Enter);
        r.Until(() => !r.Runner.Busy, "Return");
        Assert.Equal(42, got);
        r.Runner.Start(() => got = ((IPodPlayer)r.Player).InputAmount("Take: ", 250, 10));
        r.Until(() => r.Runner.Pending is TextRequest, "the amount question again");
        r.Step();
        r.Step(key: Microsoft.Xna.Framework.Input.Keys.Escape);
        r.Until(() => !r.Runner.Busy, "Escape");
        Assert.Equal(0, got);
    }

    [Fact]
    public void The_rest_time_menu_fits_the_bottom_row()
    {
        using var r = PodRig.OnSave("shop");
        if (r is null)
            return;
        var menu = RestTimeMenu.Pod(r.Game.Camp, r.Game.Memory.Party!.Members);
        bool? result = null;
        r.Runner.Start(() => result = ShellRest.ChooseRestTime(r.Game.Player, menu, h => PodHostScreens.ShowRestTimeLine(r.Game, h)));
        var line = r.NextLine(null, "the rest-time menu");
        Assert.Equal(7, line.Items.Count);
        Assert.True(string.Join(' ', line.Items).Length <= 40);
        Assert.Contains(r.Player.Text.Lines, l => l.TrimStart().StartsWith("Rest Time", StringComparison.OrdinalIgnoreCase));
        int before = r.Game.Camp.RestTime[CampTime.Minutes] + 10 * r.Game.Camp.RestTime[CampTime.TenMinutes];
        r.Step(GameAction.MenuUp); // Up = Add: +5 minutes
        r.NextLine(line, "the menu again");
        Assert.NotEqual(before, r.Game.Camp.RestTime[CampTime.Minutes] + 10 * r.Game.Camp.RestTime[CampTime.TenMinutes]);
        r.Step(GameAction.Cancel);
        r.Until(() => !r.Runner.Busy, "Exit");
        Assert.False(result);
    }

    [Fact]
    public void View_clicks_step_and_turn_on_the_3d_window()
    {
        Assert.Equal(GameAction.Forward, ViewWindow.ViewClick(24 + 44, 24 + 20));
        Assert.Equal(GameAction.TurnAround, ViewWindow.ViewClick(24 + 44, 24 + 80));
        Assert.Equal(GameAction.TurnLeft, ViewWindow.ViewClick(24 + 5, 24 + 44));
        Assert.Equal(GameAction.TurnRight, ViewWindow.ViewClick(24 + 80, 24 + 44));
        Assert.Null(ViewWindow.ViewClick(10, 10)); // the frame, not the view
        Assert.Null(ViewWindow.ViewClick(24 + 88, 50));
        using var r = PodRig.OnSave("shop");
        if (r is null)
            return;
        r.Click(24 + 44, 24 + 20);
        r.NextLine(null, "the bowyer's question");
    }
}
