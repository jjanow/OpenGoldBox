using GoldBox.Core.Game;
using GoldBox.Core.Shell;

namespace GoldBox.Core.Tests;

/// <summary>
/// The shell's Magic (<see cref="ShellMagic"/>, backlog step 18b merge step 4): one line CAST MEMORIZE SCRIBE DISPLAY REST
/// EXIT through <see cref="IShellUi"/> with each game's commands (<see cref="MagicRules"/>), and the shell's spell list.
/// </summary>
public class ShellMagicTests
{
    private sealed class Ui(params object?[] answers) : IShellUi
    {
        private readonly Queue<object?> _answers = new(answers);
        public List<ShellMenuKeys> Keys { get; } = [];
        public List<IReadOnlyList<string>> Words { get; } = [];
        public List<(string? Prompt, IReadOnlyList<string> Rows, IReadOnlyList<string> Words)> Lists { get; } = [];

        public int? MenuLine(string? prompt, IReadOnlyList<string> words, ShellMenuKeys keys)
        {
            Keys.Add(keys);
            Words.Add(words);
            return (int?)_answers.Dequeue();
        }

        public ShellListAnswer? ListPage(string? prompt, IReadOnlyList<string> rows, IReadOnlyList<string> words)
        {
            Lists.Add((prompt, rows, words));
            return (ShellListAnswer?)_answers.Dequeue();
        }

        public int? MenuLine(string? prompt, IReadOnlyList<string> words) => throw new InvalidOperationException("keys expected");
        public void Print(string text, bool clearFirst) => throw new NotSupportedException();
        public void WaitKey() => throw new NotSupportedException();
        public void Pause(int milliseconds) => throw new NotSupportedException();
        public int? VerticalMenu(string? prompt, IReadOnlyList<string> items) => throw new NotSupportedException();
        public int? ChooseMember(string prompt) => throw new NotSupportedException();
        public long? Amount(string prompt, long max) => throw new NotSupportedException();
        public bool YesNo(string prompt) => throw new NotSupportedException();
        public string InputText(string prompt, int maxLength) => throw new NotSupportedException();
        public void TextPage(IReadOnlyList<string> lines) => throw new NotSupportedException();
    }

    private static MagicRules Rules(List<string> log, bool restOffered = true, bool restEnds = false) => new()
    {
        Cast = () => log.Add("cast"),
        Memorize = () => log.Add("memorize"),
        Scribe = () => log.Add("scribe"),
        Display = () => log.Add("display"),
        Rest = () =>
        {
            log.Add("rest");
            return restEnds;
        },
        RestOffered = () => restOffered,
        MemberKey = k => log.Add($"member {k}"),
    };

    [Fact]
    public void The_line_runs_each_command_and_comes_back_with_it_lit()
    {
        var log = new List<string>();
        // CAST, SCRIBE, a member key, DISPLAY, REST (not ending), EXIT
        var ui = new Ui(0, 2, ShellMenuKeys.Member(0x48), 3, 4, 5);
        Assert.False(ShellMagic.Run(ui, Rules(log)));
        Assert.Equal(["CAST", "MEMORIZE", "SCRIBE", "DISPLAY", "REST", "EXIT"], ui.Words[0]);
        Assert.Equal("CMSDRE", ui.Keys[0].Hotkeys);
        Assert.All(ui.Keys, k => Assert.True(k.Members));
        Assert.Null(ui.Keys[0].Lit);
        Assert.Null(ui.Keys[1].Lit);         // after CAST: word 0, the front end's own first word
        Assert.Equal(2, ui.Keys[2].Lit);     // after SCRIBE
        Assert.Equal(2, ui.Keys[3].Lit);     // a member key keeps it
        Assert.Equal(4, ui.Keys[5].Lit);     // after REST
        Assert.Equal(["cast", "scribe", "member 72", "display", "rest"], log);
    }

    [Fact]
    public void Rest_is_left_out_when_the_game_says_so_and_a_rest_that_ends_ends_magic()
    {
        var log = new List<string>();
        var ui = new Ui(4); // EXIT (word 4 without REST)
        Assert.False(ShellMagic.Run(ui, Rules(log, restOffered: false)));
        Assert.Equal(["CAST", "MEMORIZE", "SCRIBE", "DISPLAY", "EXIT"], ui.Words[0]);
        Assert.Equal("CMSDE", ui.Keys[0].Hotkeys);
        var ends = new Ui(4);
        Assert.True(ShellMagic.Run(ends, Rules(log, restEnds: true)));
        Assert.Equal(["rest"], log);
        Assert.False(ShellMagic.Run(new Ui((int?)null), Rules(log))); // Escape
    }

    [Fact]
    public void The_spell_list_is_the_list_page_with_the_actions_word()
    {
        var rows = new List<CampSpellRow>
        {
            new(1, false, null, 1) { Count = 2 },
            new(7, true, null, null),
        };
        string Name(int id) => $"S{id}";
        var ui = new Ui(new ShellListAnswer(0, 1), new ShellListAnswer(0, null), null);
        Assert.Equal(1, ShellMagic.ChooseSpell(ui, rows, Name, ShellMagic.ListAction.Memorize));
        Assert.Equal("CHOOSE SPELL:", ui.Lists[0].Prompt);
        Assert.Equal(["S1 (2)", "S7 *"], ui.Lists[0].Rows);
        Assert.Equal(["MEMORIZE"], ui.Lists[0].Words);
        Assert.Equal(0, ShellMagic.ChooseSpell(ui, rows, Name, ShellMagic.ListAction.Keep)); // no lit row: the first
        Assert.Equal("SPELLS OK?", ui.Lists[1].Prompt);
        Assert.Equal(["KEEP"], ui.Lists[1].Words);
        Assert.Null(ShellMagic.ChooseSpell(ui, rows, Name, ShellMagic.ListAction.Cast)); // left
        Assert.Null(ShellMagic.ChooseSpell(ui, [], Name, ShellMagic.ListAction.Cast)); // no rows: no page
        Assert.Equal(3, ui.Lists.Count);
    }
}
