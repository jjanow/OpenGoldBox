using GoldBox.Client.Play;
using GoldBox.Core.Shell;

namespace GoldBox.Client.Tests;

/// <summary>
/// The shell's questions (<see cref="IShellUi"/>, backlog step 18b merge step 1) on the Client's <see cref="Dialog"/>
/// (PoR, Curse, SotSB): the requests each question puts to the screens and how their answers come back.
/// </summary>
public class ShellUiDialogTests
{
    private static (IShellUi Ui, List<PlayerRequest> Asked) Rig(Func<PlayerRequest, object?> answer, Func<string, int?>? members = null)
    {
        var asked = new List<PlayerRequest>();
        var d = new Dialog(r =>
        {
            asked.Add(r);
            return answer(r);
        }, new TextWindow()) { Members = members };
        return (d, asked);
    }

    [Fact]
    public void The_menu_line_answers_the_index_and_escape_null()
    {
        var (ui, asked) = Rig(_ => 1);
        Assert.Equal(1, ui.MenuLine("CAMP: ", ["SAVE", "VIEW", "EXIT"]));
        var c = Assert.IsType<ChoiceRequest>(Assert.Single(asked));
        Assert.False(c.Vertical);
        Assert.Equal("CAMP:", c.MenuPrompt);
        Assert.Equal(-1, c.CancelIndex);

        (ui, _) = Rig(r => ((ChoiceRequest)r).CancelIndex);
        Assert.Null(ui.MenuLine(null, ["SAVE", "EXIT"]));
        Assert.Null(ui.VerticalMenu("PICK", ["A", "B"]));
    }

    /// <summary>Step 18b merge step 2: the menu line with its own keys puts them on the request (the rest-time menu's
    /// Up / Down / Left / Right / Return) and hands a key's answer back; any other answer outside the words is null.</summary>
    [Fact]
    public void The_menu_line_with_keys_answers_the_keys()
    {
        var keys = new ShellMenuKeys(Up: 4, Down: 5, Left: -30, Right: -31, Confirm: 0) { Hotkeys = "RYHMIDE" };
        string[] words = ["Rest", "daYs", "Hours", "Mins", "Inc", "Dec", "Exit"];
        var (ui, asked) = Rig(_ => -30);
        Assert.Equal(-30, ui.MenuLine(null, words, keys));
        var c = Assert.IsType<ChoiceRequest>(Assert.Single(asked));
        Assert.Equal((4, 5, -30, -31, 0), (c.UpAnswer, c.DownAnswer, c.LeftAnswer, c.RightAnswer, c.ConfirmAnswer));
        Assert.Equal("RYHMIDE", c.Hotkeys);
        (ui, _) = Rig(r => ((ChoiceRequest)r).CancelIndex);
        Assert.Null(ui.MenuLine(null, words, keys));
        (ui, _) = Rig(_ => 3);
        Assert.Equal(3, ui.MenuLine(null, words, keys with { Hotkeys = "RY" })); // hotkeys of another length: first letters
    }

    /// <summary>Step 18b merge step 3: a line with the member keys (the shell's Alter) is the camp's party selection, the
    /// extended keys picking first; a member answer comes back as <see cref="ShellMenuKeys.Member"/>(the request's answer);
    /// the lit word is the request's selected one.</summary>
    [Fact]
    public void The_menu_line_with_member_keys_answers_the_member_pick()
    {
        string[] words = ["ORDER", "DROP", "EXIT"];
        var (ui, asked) = Rig(_ => ChoiceRequest.NextMember);
        var a = ui.MenuLine(null, words, new ShellMenuKeys { Members = true, Lit = 2 });
        Assert.True(ShellMenuKeys.IsMember(a, out int code));
        Assert.Equal(ChoiceRequest.NextMember, code);
        var c = Assert.IsType<ChoiceRequest>(Assert.Single(asked));
        Assert.True(c.PartySelect && c.ExtendedKeysPickFirst && c.SelectedAlways);
        Assert.Equal(2, c.Selected);
        (ui, _) = Rig(_ => ChoiceRequest.NextMember);
        Assert.Null(ui.MenuLine(null, words, new ShellMenuKeys())); // no member keys: not an answer
        (ui, _) = Rig(_ => 1);
        Assert.Equal(1, ui.MenuLine(null, words, new ShellMenuKeys { Members = true }));
    }

    [Fact]
    public void A_vertical_menu_is_the_text_window_list()
    {
        var (ui, asked) = Rig(_ => 0);
        Assert.Equal(0, ui.VerticalMenu("PICK", ["A", "B"]));
        var c = Assert.IsType<ChoiceRequest>(Assert.Single(asked));
        Assert.True(c.Vertical);
        Assert.Equal("PICK", c.Prompt);
    }

    [Fact]
    public void A_list_page_is_a_full_screen_list()
    {
        var (ui, asked) = Rig(_ => new ListAnswer(1, 2));
        Assert.Equal(new ShellListAnswer(1, 2), ui.ListPage("ITEMS", ["a", "b", "c"], ["TAKE", "EXIT"]));
        var l = Assert.IsType<ListRequest>(Assert.Single(asked));
        Assert.Equal(["ITEMS"], l.Lines.Select(x => x.Text));
        Assert.Equal(["a", "b", "c"], l.Rows);
        Assert.Equal(["TAKE", "EXIT"], l.Actions);

        (ui, _) = Rig(_ => new ListAnswer(-1, 0));
        Assert.Null(ui.ListPage(null, ["a"], ["TAKE"]));
    }

    [Fact]
    public void The_member_pick_is_the_hosts()
    {
        var (ui, _) = Rig(_ => null, p => p == "WHO?" ? 3 : null);
        Assert.Equal(3, ui.ChooseMember("WHO?"));
        (ui, _) = Rig(_ => null);
        Assert.Null(ui.ChooseMember("WHO?")); // no host pick: nobody
    }

    [Fact]
    public void An_amount_is_typed_digits_clamped_and_empty_is_null()
    {
        var (ui, asked) = Rig(_ => "250");
        Assert.Equal(100, ui.Amount("HOW MUCH? ", 100));
        var t = Assert.IsType<TextRequest>(Assert.Single(asked));
        Assert.True(t.Numeric);
        Assert.Equal("HOW MUCH?", t.Prompt);
        Assert.Equal(3, t.MaxLength);
        Assert.Equal((ushort)100, t.Maximum);

        (ui, _) = Rig(_ => "");
        Assert.Null(ui.Amount("HOW MUCH?", 100));
    }

    [Fact]
    public void Yes_no_typing_pauses_and_the_text_page()
    {
        var (ui, asked) = Rig(r => r switch
        {
            ChoiceRequest => 0,
            TextRequest => "BOB",
            _ => null,
        });
        Assert.True(ui.YesNo("SURE?"));
        Assert.Equal("BOB", ui.InputText("NAME:", 15));
        ui.Pause(220);
        ui.TextPage(["ONE", "TWO"]);
        ui.WaitKey();
        Assert.Equal(["YES", "NO"], Assert.IsType<ChoiceRequest>(asked[0]).Items);
        Assert.Equal(15, Assert.IsType<TextRequest>(asked[1]).MaxLength);
        Assert.Equal(TimeSpan.FromMilliseconds(220), Assert.IsType<DelayRequest>(asked[2]).Duration);
        var page = Assert.IsType<ListRequest>(asked[3]);
        Assert.Equal(["ONE", "TWO"], page.Lines.Select(x => x.Text));
        Assert.Empty(page.Rows);
        Assert.Equal(["EXIT"], page.Actions);
        Assert.IsType<KeyRequest>(asked[4]);
    }

    [Fact]
    public void Print_goes_to_the_text_window()
    {
        var (ui, asked) = Rig(_ => null);
        ui.Print("HELLO", true);
        Assert.Empty(asked);
    }
}
