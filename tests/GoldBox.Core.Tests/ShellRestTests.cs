using GoldBox.Core.Game;
using GoldBox.Core.Shell;

namespace GoldBox.Core.Tests;

/// <summary>
/// The shell's rest-time menu (<see cref="ShellRest"/>, backlog step 18b merge step 2): one flow asked through
/// <see cref="IShellUi"/> on <see cref="RestTimeMenu"/>, with the game's clock as its rule (<see cref="CampTime"/> for PoR,
/// Curse and SotSB; <see cref="RestTimeMenu.Pod"/> for Pools of Darkness).
/// </summary>
public class ShellRestTests
{
    private sealed class Ui(params int?[] answers) : IShellUi
    {
        private readonly Queue<int?> _answers = new(answers);
        public List<ShellMenuKeys> Keys { get; } = [];
        public List<IReadOnlyList<string>> Words { get; } = [];

        public int? MenuLine(string? prompt, IReadOnlyList<string> words, ShellMenuKeys keys)
        {
            Keys.Add(keys);
            Words.Add(words);
            return _answers.Dequeue();
        }

        public int? MenuLine(string? prompt, IReadOnlyList<string> words) => throw new InvalidOperationException("keys expected");
        public void Print(string text, bool clearFirst) => throw new NotSupportedException();
        public void WaitKey() => throw new NotSupportedException();
        public void Pause(int milliseconds) => throw new NotSupportedException();
        public int? VerticalMenu(string? prompt, IReadOnlyList<string> items) => throw new NotSupportedException();
        public ShellListAnswer? ListPage(string? prompt, IReadOnlyList<string> rows, IReadOnlyList<string> words) => throw new NotSupportedException();
        public int? ChooseMember(string prompt) => throw new NotSupportedException();
        public long? Amount(string prompt, long max) => throw new NotSupportedException();
        public bool YesNo(string prompt) => throw new NotSupportedException();
        public string InputText(string prompt, int maxLength) => throw new NotSupportedException();
        public void TextPage(IReadOnlyList<string> lines) => throw new NotSupportedException();
    }

    [Fact]
    public void The_menu_sets_the_time_by_its_words_and_arrows_then_rests()
    {
        var s = new CampState();
        var menu = new RestTimeMenu(s, null);
        // Hours (2), Add (4) twice, Left (hours → days), Up (Add on days), Right (days → hours), Down (Subtract), Rest (0)
        var ui = new Ui(2, 4, 4, ShellRest.LeftAnswer, ShellRest.Up, ShellRest.RightAnswer, ShellRest.Down, 0);
        var shown = new List<int>();
        Assert.True(ShellRest.ChooseRestTime(ui, menu, shown.Add));
        Assert.Equal((1, 1, 0), menu.Shown);
        Assert.Equal(CampTime.Hours, menu.Selected);
        Assert.Equal(9, shown.Count);                       // before each of the 8 picks, once after the last
        Assert.Equal(CampTime.TenMinutes, shown[0]);        // the minutes lit first
        Assert.All(ui.Words, w => Assert.Equal(ShellRest.Words, w)); // no words given: the 1992 line
        var k = ui.Keys[0];
        Assert.Equal((4, 5, ShellRest.LeftAnswer, ShellRest.RightAnswer, 0), (k.Up, k.Down, k.Left, k.Right, k.Confirm));
    }

    [Fact]
    public void Escape_or_exit_leaves_and_the_words_and_hotkeys_go_to_the_front_end()
    {
        var s = new CampState();
        string[] por = ["Rest", "daYs", "Hours", "Mins", "Inc", "Dec", "Exit"];
        var ui = new Ui(4, null);
        Assert.False(ShellRest.ChooseRestTime(ui, new RestTimeMenu(s, null), _ => { }, por, "RYHMIDE"));
        Assert.Equal(5, s.RestTime[CampTime.Minutes]);       // Add on the minutes: +5
        Assert.Same(por, ui.Words[0]);
        Assert.Equal("RYHMIDE", ui.Keys[0].Hotkeys);
        Assert.False(ShellRest.ChooseRestTime(new Ui(6), new RestTimeMenu(s, null), _ => { }));
        Assert.Equal(RestTimeMenu.Key.Exit, ShellRest.Key(7));
    }

    [Fact]
    public void Pools_of_darkness_rests_on_its_own_clock()
    {
        var s = new CampState();
        var menu = RestTimeMenu.Pod(s, []);
        // Add twelve times on the minutes (60 minutes carry into an hour on PoD's limits too), Subtract once, Rest.
        var answers = Enumerable.Repeat<int?>(4, 12).Append(5).Append(0).ToArray();
        Assert.True(ShellRest.ChooseRestTime(new Ui(answers), menu, _ => { }));
        Assert.Equal((0, 0, 55), menu.Shown);
        // Subtract with nothing left does nothing (tpov_00b2:038a).
        Array.Clear(s.RestTime);
        Assert.True(ShellRest.ChooseRestTime(new Ui(5, 0), menu, _ => { }));
        Assert.False(s.RestTimeLeft);
    }
}
