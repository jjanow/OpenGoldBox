using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// The shell's questions (<see cref="IShellUi"/>, backlog step 18b merge step 1) on PoD's player (<see cref="IPodPlayer"/>):
/// each one answered through the PoD call the PoD screens use, so a flow written on the shell asks a PoD player as the
/// PoD host does.
/// </summary>
public class ShellUiPodTests
{
    private sealed class Player : IPodPlayer
    {
        public Queue<ushort> Answers { get; } = new();
        public List<string> Log { get; } = [];
        public (byte, int?) ListAnswer { get; set; } = (0x1B, null);
        public PodListWindowSpec? Spec { get; private set; }
        public List<IReadOnlyList<PodCharacterPage.Draw>> Pages { get; } = [];
        public string Typed { get; set; } = "";
        public void Print(string text, bool clearFirst) => Log.Add($"print {text} {clearFirst}");
        public void PrintReturn() { }
        public void ClearText() { }
        public void Pause(int milliseconds) => Log.Add($"pause {milliseconds}");
        public ushort Menu(string? prompt, IReadOnlyList<string> items, bool vertical)
        {
            Log.Add($"menu {prompt}|{string.Join("/", items)}|{(vertical ? "v" : "h")}");
            return Answers.Count > 0 ? Answers.Dequeue() : (ushort)0;
        }
        public int InputNumber() => 0;
        public long InputAmount(string prompt, long max, byte colour)
        {
            Log.Add($"amount {prompt} {max} {colour}");
            return max / 2;
        }
        public string InputString() => Typed;
        public void WaitKey() => Log.Add("key");
        public int? PickMember(string prompt)
        {
            Log.Add("pick " + prompt);
            return 2;
        }
        public void Refused(string what) { }
        public (byte Key, int? Row) ListKeys(string? prompt, IReadOnlyList<string> rows, PodListWindowSpec spec)
        {
            Spec = spec;
            Log.Add($"list {prompt}|{string.Join("/", rows)}");
            return ListAnswer;
        }
        public void Page(IReadOnlyList<PodCharacterPage.Draw> draws) => Pages.Add([.. draws]);
        public Queue<(int, bool)> Keys { get; } = new();
        public byte? Lit { get; private set; }
        public void SetMenuLit(byte lit) => Lit = lit;
        public (int Answer, bool Extended) KeyMenu(string? prompt, IReadOnlyList<string> words)
        {
            if (Keys.Count == 0)
                return (Menu(prompt, words, false), false);
            Log.Add($"keymenu {string.Join("/", words)}");
            return Keys.Dequeue();
        }
    }

    /// <summary>Step 18b merge step 2: the menu line with its own keys is PoD's key menu: the Confirm word lit first, the
    /// arrows' scan codes answered by the keys, Escape null.</summary>
    [Fact]
    public void The_menu_line_with_keys_is_the_pod_key_menu()
    {
        var p = new Player();
        IShellUi ui = p;
        var keys = new ShellMenuKeys(Up: 4, Down: 5, Left: -30, Right: -31, Confirm: 0);
        string[] words = ["Rest", "Days", "Hours", "Mins", "Add", "Subtract", "Exit"];
        p.Keys.Enqueue((2, false));
        p.Keys.Enqueue((0x48, true));
        p.Keys.Enqueue((0x50, true));
        p.Keys.Enqueue((0x4B, true));
        p.Keys.Enqueue((0x4D, true));
        p.Keys.Enqueue((0x1B, true));
        Assert.Equal(2, ui.MenuLine(null, words, keys));
        Assert.Equal((byte?)0, p.Lit);
        Assert.Equal(4, ui.MenuLine(null, words, keys));
        Assert.Equal(5, ui.MenuLine(null, words, keys));
        Assert.Equal(-30, ui.MenuLine(null, words, keys));
        Assert.Equal(-31, ui.MenuLine(null, words, keys));
        Assert.Null(ui.MenuLine(null, words, keys));
        Assert.Equal(6, p.Log.Count(l => l.StartsWith("keymenu Rest/Days", StringComparison.Ordinal)));
    }

    /// <summary>Step 18b merge step 3: a line with the member keys (the shell's Alter) is PoD's member key menu: the lit word
    /// set first, an extended key other than Escape answered as <see cref="ShellMenuKeys.Member"/>(its scan code).</summary>
    [Fact]
    public void The_menu_line_with_member_keys_is_the_pod_member_key_menu()
    {
        var p = new Player();
        IShellUi ui = p;
        string[] words = ["ORDER", "DROP", "EXIT"];
        var keys = new ShellMenuKeys { Members = true, Lit = 1 };
        p.Keys.Enqueue((0x50, true));
        p.Keys.Enqueue((0x1B, true));
        p.Keys.Enqueue((2, false));
        Assert.True(ShellMenuKeys.IsMember(ui.MenuLine(null, words, keys), out int code));
        Assert.Equal(0x50, code);
        Assert.Equal((byte?)1, p.Lit);
        Assert.Null(ui.MenuLine(null, words, keys));
        Assert.Equal(2, ui.MenuLine(null, words, keys));
    }

    [Fact]
    public void Text_keys_and_pauses_are_the_pod_calls()
    {
        var p = new Player();
        IShellUi ui = p;
        ui.Print("Hello", true);
        ui.WaitKey();
        ui.Pause(600);
        Assert.Equal(["print Hello True", "key", "pause 600"], p.Log);
    }

    [Fact]
    public void Menus_are_pod_menus_horizontal_and_vertical()
    {
        var p = new Player();
        p.Answers.Enqueue(2);
        p.Answers.Enqueue(1);
        IShellUi ui = p;
        Assert.Equal(2, ui.MenuLine("Camp:", ["Save", "View", "Exit"]));
        Assert.Equal(1, ui.VerticalMenu("Pick", ["A", "B"]));
        Assert.Null(ui.MenuLine("x", []));
        Assert.Equal(["menu Camp:|Save/View/Exit|h", "menu Pick|A/B|v"], p.Log);
    }

    [Fact]
    public void A_list_page_is_pods_list_with_the_words_as_its_word_table()
    {
        var p = new Player { ListAnswer = (1, 3) };
        IShellUi ui = p;
        Assert.Equal(new ShellListAnswer(1, 3), ui.ListPage("Items", ["a", "b", "c", "d"], ["Take", "View"]));
        var spec = Assert.IsType<PodListWindowSpec>(p.Spec);
        Assert.Equal("Take View", spec.Word);
        Assert.Equal([0, 1], spec.Shown);
        Assert.Equal(1, spec.Last);
        Assert.True(spec.OuterFrame);

        p.ListAnswer = (0x1B, null); // Escape or Exit
        Assert.Null(ui.ListPage("Items", ["a"], ["Take"]));
        Assert.Null(ui.ListPage("Items", [], ["Take"])); // nothing to list: not asked
    }

    [Fact]
    public void Member_amount_yes_no_and_typing_go_through_pods_questions()
    {
        var p = new Player { Typed = "a long answer" };
        p.Answers.Enqueue(1);
        IShellUi ui = p;
        Assert.Equal(2, ui.ChooseMember("Who?"));
        Assert.Equal(50, ui.Amount("How much?", 100));
        Assert.False(ui.YesNo("Sure?"));
        Assert.Equal("a long", ui.InputText("Name:", 6));
        Assert.Equal(["pick Who?", "amount How much? 100 10", "menu Sure?|Yes/No|h", "print Name: False"], p.Log);
    }

    [Fact]
    public void A_text_page_is_pods_page_until_a_key_then_taken_down()
    {
        var p = new Player();
        IShellUi ui = p;
        ui.TextPage(["One", "Two"]);
        Assert.Equal(2, p.Pages.Count);
        Assert.Equal(["frame", "draw,1,1,10,One", "draw,1,2,10,Two"], p.Pages[0].Select(d => d.ToString()));
        Assert.Empty(p.Pages[1]);
        Assert.Equal(["key"], p.Log);
    }
}
