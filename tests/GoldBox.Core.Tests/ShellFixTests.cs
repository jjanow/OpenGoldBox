using GoldBox.Core.Ecl;
using GoldBox.Core.Shell;

namespace GoldBox.Core.Tests;

/// <summary>
/// The shell's FIX (<see cref="ShellFix"/>, backlog step 18b merge step 5): standard on every game, the game's FIX as its
/// rule (<see cref="FixRules"/>), nothing while nobody is hurt or the game does not allow it, each cure named a moment,
/// the text window cleared at the end.
/// </summary>
public class ShellFixTests
{
    private sealed class Ui : IShellUi
    {
        public List<string> Log { get; } = [];
        public void Print(string text, bool clearFirst) => Log.Add($"print '{text}' {clearFirst}");
        public void Pause(int milliseconds) => Log.Add($"pause {milliseconds}");
        public void WaitKey() => throw new NotSupportedException();
        public int? MenuLine(string? prompt, IReadOnlyList<string> words) => throw new NotSupportedException();
        public int? VerticalMenu(string? prompt, IReadOnlyList<string> items) => throw new NotSupportedException();
        public ShellListAnswer? ListPage(string? prompt, IReadOnlyList<string> rows, IReadOnlyList<string> words) => throw new NotSupportedException();
        public int? ChooseMember(string prompt) => throw new NotSupportedException();
        public long? Amount(string prompt, long max) => throw new NotSupportedException();
        public bool YesNo(string prompt) => throw new NotSupportedException();
        public string InputText(string prompt, int maxLength) => throw new NotSupportedException();
        public void TextPage(IReadOnlyList<string> lines) => throw new NotSupportedException();
    }

    [Fact]
    public void Nothing_happens_while_nobody_is_hurt_or_where_the_game_forbids_it()
    {
        var ui = new Ui();
        int runs = 0;
        var healthy = new FixRules { Missing = () => 0, Run = _ => { runs++; return false; } };
        Assert.Equal(ShellFix.Outcome.NotHurt, ShellFix.Fix(ui, healthy));
        var forbidden = new FixRules { Missing = () => 5, Allowed = () => false, Run = _ => { runs++; return false; } };
        Assert.Equal(ShellFix.Outcome.NotAllowed, ShellFix.Fix(ui, forbidden));
        Assert.Equal(0, runs);
        Assert.Empty(ui.Log);                                              // the text window untouched
    }

    [Fact]
    public void The_games_fix_runs_its_cures_are_named_and_the_window_is_cleared()
    {
        var ui = new Ui();
        var cleric = new EclCharacter { Name = "SEAN" };
        var rules = new FixRules
        {
            Missing = () => 12,
            Run = say =>
            {
                say(cleric, "IS MADE WHOLE.");
                return false;
            },
        };
        Assert.False(ShellFix.Run(ui, rules));
        Assert.Equal(["print 'SEAN IS MADE WHOLE.' True", $"pause {ShellFix.MessageMilliseconds}", "print '' True"], ui.Log);
        var interrupted = new FixRules { Missing = () => 12, Run = _ => true };
        Assert.Equal(ShellFix.Outcome.Interrupted, ShellFix.Fix(ui, interrupted));
    }
}
