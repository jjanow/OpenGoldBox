using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;

namespace GoldBox.Core.Tests;

/// <summary>
/// The shell's training hall (<see cref="ShellHall"/>, backlog step 18b merge step 11): one list CREATE ADD REMOVE MODIFY
/// TRAIN (HUMAN CHANGE CLASS) VIEW DELETE LOAD SAVE BEGIN EXIT through <see cref="IShellUi"/> with each game's entries and
/// routines (<see cref="HallRules"/>), and the shell's icon editor (<see cref="ShellIcon"/>).
/// </summary>
public class ShellHallTests
{
    private sealed class Ui(params object?[] answers) : IShellUi
    {
        private readonly Queue<object?> _answers = new(answers);
        public List<ShellMenuKeys> Keys { get; } = [];
        public List<IReadOnlyList<string>> Items { get; } = [];
        public List<string> Asked { get; } = [];

        public int? VerticalMenu(string? prompt, IReadOnlyList<string> items, ShellMenuKeys keys)
        {
            Keys.Add(keys);
            Items.Add(items);
            return (int?)_answers.Dequeue();
        }

        public int? MenuLine(string? prompt, IReadOnlyList<string> words, ShellMenuKeys keys)
        {
            Items.Add(words);
            Keys.Add(keys);
            return (int?)_answers.Dequeue();
        }

        public bool YesNo(string prompt)
        {
            Asked.Add(prompt);
            return (bool)_answers.Dequeue()!;
        }

        public int? MenuLine(string? prompt, IReadOnlyList<string> words) => throw new InvalidOperationException("keys expected");
        public int? VerticalMenu(string? prompt, IReadOnlyList<string> items) => throw new InvalidOperationException("keys expected");
        public void Print(string text, bool clearFirst) => throw new NotSupportedException();
        public void WaitKey() => throw new NotSupportedException();
        public void Pause(int milliseconds) => throw new NotSupportedException();
        public ShellListAnswer? ListPage(string? prompt, IReadOnlyList<string> rows, IReadOnlyList<string> words) => throw new NotSupportedException();
        public int? ChooseMember(string prompt) => throw new NotSupportedException();
        public long? Amount(string prompt, long max) => throw new NotSupportedException();
        public string InputText(string prompt, int maxLength) => throw new NotSupportedException();
        public void TextPage(IReadOnlyList<string> lines) => throw new NotSupportedException();
    }

    private static HallRules Rules(List<string> log, Func<HallEntry, bool>? offered = null, bool begins = true,
        bool quits = true, bool changeClass = false) => new()
    {
        Offered = offered ?? (_ => true),
        Picked = e => log.Add($"picked {e?.ToString() ?? "none"}"),
        Create = () => log.Add("create"),
        Add = () => log.Add("add"),
        Remove = () => log.Add("remove"),
        Modify = () => log.Add("modify"),
        Train = () => log.Add("train"),
        ChangeClass = changeClass ? () => log.Add("change") : null,
        View = () => log.Add("view"),
        Delete = () => log.Add("delete"),
        Load = () => log.Add("load"),
        Save = () => log.Add("save"),
        Begin = () =>
        {
            log.Add("begin");
            return begins;
        },
        Exit = () =>
        {
            log.Add("exit");
            return quits;
        },
        MemberKey = k => log.Add($"member {k}"),
    };

    [Fact]
    public void The_list_offers_the_games_entries_in_the_halls_order_and_runs_each()
    {
        var log = new List<string>();
        // no current member: PoR's rule (Create, Add, Load, Exit)
        var rules = Rules(log, e => e is HallEntry.Create or HallEntry.Add or HallEntry.Load or HallEntry.Exit or HallEntry.Begin);
        var ui = new Ui(1, 2, 0, 3);
        Assert.Equal(HallEnd.Begun, ShellHall.Run(ui, rules));
        Assert.Equal(["CREATE CHARACTER", "ADD CHARACTER", "LOAD SAVED GAME", "BEGIN ADVENTURING", "EXIT"], ui.Items[0]);
        Assert.Equal(["picked Add", "add", "picked Load", "load", "picked Create", "create", "picked Begin", "begin"], log.Take(8));
        Assert.True(ui.Keys.All(k => k.Members));
    }

    [Fact]
    public void Human_change_class_is_offered_only_where_the_rules_have_it()
    {
        var log = new List<string>();
        var ui = new Ui(10);
        ShellHall.Run(ui, Rules(log));
        Assert.DoesNotContain("HUMAN CHANGE CLASS", ui.Items[0]);
        var ui2 = new Ui(11);
        ShellHall.Run(ui2, Rules(log, changeClass: true));
        Assert.Contains("HUMAN CHANGE CLASS", ui2.Items[0]);
        Assert.Equal(ShellHall.Words.Count - 1, ui2.Items[0].Count); // no NEW NAME without its routine
    }

    [Fact]
    public void The_list_opens_on_the_entry_last_picked_and_escape_runs_nothing()
    {
        var log = new List<string>();
        var ui = new Ui(3, null, ShellMenuKeys.Member(7), 9, 10);
        Assert.Equal(HallEnd.Quit, ShellHall.Run(ui, Rules(log, begins: false)));
        Assert.Null(ui.Keys[0].Lit);
        Assert.Equal(3, ui.Keys[1].Lit); // MODIFY CHARACTER
        Assert.Equal(["picked Modify", "modify", "picked none", "member 7", "picked Begin", "begin", "picked Exit", "exit"], log);
        Assert.Equal(9, ui.Keys[4].Lit); // BEGIN, refused, lit again
    }

    [Fact]
    public void The_hidden_key_is_offered_only_with_a_routine()
    {
        var log = new List<string>();
        int hidden = 0;
        var r = Rules(log);
        var rules = new HallRules
        {
            Offered = r.Offered, Begin = r.Begin, Exit = r.Exit, Picked = r.Picked, HiddenKey = () => hidden++,
        };
        var ui = new Ui(ShellMenuKeys.HiddenAnswer, 1);
        Assert.Equal(HallEnd.Quit, ShellHall.Run(ui, rules));
        Assert.Equal(1, hidden);
        Assert.DoesNotContain("picked none", log); // no entry: the game's routine clears its saved flag itself
        Assert.True(ui.Keys[0].Hidden);
        Assert.Equal(["BEGIN ADVENTURING", "EXIT"], ui.Items[0]); // no routine: no entry
        var ui2 = new Ui(10);
        ShellHall.Run(ui2, Rules(log));
        Assert.False(ui2.Keys[0].Hidden);
    }

    [Fact]
    public void A_routine_that_ends_the_hall_ends_it()
    {
        var log = new List<string>();
        var r = Rules(log);
        bool loaded = false;
        var rules = new HallRules
        {
            Offered = r.Offered, Load = () => loaded = true, Ended = () => loaded ? HallEnd.Begun : null,
        };
        Assert.Equal(HallEnd.Begun, ShellHall.Run(new Ui(0), rules));
    }

    [Fact]
    public void The_icon_editor_steps_the_head_keeps_it_and_asks()
    {
        var rec = new byte[0x1FE];
        var c = new EclCharacter(rec, 0x1FE, CreatureLayout.Pod);
        c[IconEditor.Head] = 4;
        // PARTS, HEAD, NEXT, KEEP, EXIT (parts), EXIT (main), no; then EXIT (main), yes
        var ui = new Ui(0, 0, 0, 2, 2, 4, false, 4, true);
        ShellIcon.Run(ui, c);
        Assert.Equal(5, c[IconEditor.Head]);
        Assert.Equal(["PARTS", "COLOR-1", "COLOR-2", "SIZE", "EXIT"], ui.Items[0]);
        Assert.Equal(["HEAD", "WEAPON", "EXIT"], ui.Items[1]);
        Assert.Equal([ShellIcon.OkQuestion, ShellIcon.OkQuestion], ui.Asked);
    }

    [Fact]
    public void Escape_in_the_icon_editor_puts_the_step_back()
    {
        var c = new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod);
        c[IconEditor.Head] = 4;
        // PARTS, HEAD, NEXT, Escape (the head back), Escape (parts), Escape (main), yes
        ShellIcon.Run(new Ui(0, 0, 0, null, null, null, true), c);
        Assert.Equal(4, c[IconEditor.Head]);
    }
}
