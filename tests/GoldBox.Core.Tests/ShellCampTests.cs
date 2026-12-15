using GoldBox.Core.Shell;

namespace GoldBox.Core.Tests;

/// <summary>
/// The shell's camp (<see cref="ShellCamp"/>, backlog step 18b merge step 6): one line SAVE LOAD VIEW MAGIC REST ALTER FIX
/// EXIT on every game, LOAD where the front end can load, REST and FIX left out where the game says, the last command lit.
/// </summary>
public class ShellCampTests
{
    private sealed class Ui(params int?[] answers) : IShellUi
    {
        private readonly Queue<int?> _answers = new(answers);
        public List<IReadOnlyList<string>> Words { get; } = [];
        public List<ShellMenuKeys> Keys { get; } = [];
        public List<string> Asked { get; } = [];
        public bool YesAnswer { get; init; }

        public int? MenuLine(string? prompt, IReadOnlyList<string> words, ShellMenuKeys keys)
        {
            Words.Add(words);
            Keys.Add(keys);
            return _answers.Dequeue();
        }

        public bool YesNo(string prompt)
        {
            Asked.Add(prompt);
            return YesAnswer;
        }

        public int? MenuLine(string? prompt, IReadOnlyList<string> words) => throw new InvalidOperationException("keys expected");
        public void Print(string text, bool clearFirst) { }
        public void WaitKey() => throw new NotSupportedException();
        public void Pause(int milliseconds) => throw new NotSupportedException();
        public int? VerticalMenu(string? prompt, IReadOnlyList<string> items) => throw new NotSupportedException();
        public ShellListAnswer? ListPage(string? prompt, IReadOnlyList<string> rows, IReadOnlyList<string> words) => throw new NotSupportedException();
        public int? ChooseMember(string prompt) => throw new NotSupportedException();
        public long? Amount(string prompt, long max) => throw new NotSupportedException();
        public string InputText(string prompt, int maxLength) => throw new NotSupportedException();
        public void TextPage(IReadOnlyList<string> lines) => throw new NotSupportedException();
    }

    private static CampRules Rules(List<string> log, bool load = true, bool rest = true, bool fixEnds = false) => new()
    {
        Save = () => log.Add("save"),
        Load = load ? () => { log.Add("load"); return true; } : null,
        View = () => log.Add("view"),
        Magic = () => { log.Add("magic"); return false; },
        Rest = () => { log.Add("rest"); return false; },
        Alter = () => log.Add("alter"),
        Fix = () => { log.Add("fix"); return fixEnds; },
        RestOffered = () => rest,
        MemberKey = k => log.Add($"member {k}"),
    };

    [Fact]
    public void The_line_is_the_1992_encamp_line_and_each_word_runs_its_command()
    {
        var log = new List<string>();
        // VIEW, MAGIC, a member key, ALTER, EXIT
        var ui = new Ui(2, 3, ShellMenuKeys.Member(5), 5, 7);
        Assert.False(ShellCamp.Run(ui, Rules(log)));
        Assert.Equal(["view", "magic", "member 5", "alter"], log);
        Assert.Equal(ShellCamp.Words, ui.Words[0]);
        Assert.Equal("SLVMRAFE", ui.Keys[0].Hotkeys);
        Assert.True(ui.Keys[0].Members);
        Assert.Null(ui.Keys[0].Lit);
        Assert.Equal(2, ui.Keys[1].Lit);                                   // the line back with VIEW lit
        Assert.Equal(5, ui.Keys[^1].Lit);                                  // ALTER
    }

    [Fact]
    public void No_load_without_one_and_no_rest_or_fix_where_the_game_leaves_them_out()
    {
        var log = new List<string>();
        var ui = new Ui((int?)null);
        ShellCamp.Run(ui, Rules(log, load: false, rest: false));
        Assert.Equal(["SAVE", "VIEW", "MAGIC", "ALTER", "EXIT"], ui.Words[0]);
        Assert.Empty(log);                                                 // Escape leaves
    }

    [Fact]
    public void Load_asks_while_unsaved_and_a_fix_that_was_interrupted_ends_the_camp()
    {
        var log = new List<string>();
        var no = new Ui(1, 7);                                             // LOAD, (No), EXIT
        Assert.False(ShellCamp.Run(no, Rules(log)));
        Assert.Equal([ShellCamp.LoadQuestion], no.Asked);
        Assert.Empty(log);
        var yes = new Ui(1) { YesAnswer = true };                          // LOAD, Yes: the load ends the camp
        Assert.False(ShellCamp.Run(yes, Rules(log)));
        Assert.Equal(["load"], log);
        log.Clear();
        var saved = new Ui(1);
        Assert.False(ShellCamp.Run(saved, new CampRules { Load = () => { log.Add("load"); return true; }, Saved = () => true }));
        Assert.Empty(saved.Asked);                                         // saved in this camp: no question
        Assert.True(ShellCamp.Run(new Ui(6), Rules(log, fixEnds: true)));  // FIX interrupted
    }
}
