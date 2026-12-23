using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Module.Pod;

namespace GoldBox.Core.Tests;

/// <summary>NEW NAME FOR CHARACTER (ours, <see cref="ShellRename"/>): the names taken and refused, and the hall's entry.</summary>
public class ShellRenameTests
{
    private sealed class Ui(params object?[] answers) : IShellUi
    {
        private readonly Queue<object?> _answers = new(answers);
        public List<IReadOnlyList<string>> Menus { get; } = [];
        public int MaxLength;

        public int? VerticalMenu(string? prompt, IReadOnlyList<string> items, ShellMenuKeys keys)
        {
            Menus.Add(items);
            return (int?)_answers.Dequeue();
        }

        public string InputText(string prompt, int maxLength)
        {
            MaxLength = maxLength;
            return (string)_answers.Dequeue()!;
        }

        public int? VerticalMenu(string? prompt, IReadOnlyList<string> items) => throw new NotSupportedException();
        public int? MenuLine(string? prompt, IReadOnlyList<string> words) => throw new NotSupportedException();
        public bool YesNo(string prompt) => throw new NotSupportedException();
        public void Print(string text, bool clearFirst) => throw new NotSupportedException();
        public void WaitKey() => throw new NotSupportedException();
        public void Pause(int milliseconds) => throw new NotSupportedException();
        public ShellListAnswer? ListPage(string? prompt, IReadOnlyList<string> rows, IReadOnlyList<string> words) => throw new NotSupportedException();
        public int? ChooseMember(string prompt) => throw new NotSupportedException();
        public long? Amount(string prompt, long max) => throw new NotSupportedException();
        public void TextPage(IReadOnlyList<string> lines) => throw new NotSupportedException();
    }

    private static readonly EclCharacter Ann = new() { Name = "ANN" }, Bob = new() { Name = "BOB THE GREAT" };

    /// <summary>Renames a fresh ANN beside BOB THE GREAT; the roster holds <paramref name="roster"/>'s files.</summary>
    private static (string? Note, string Name, List<string> Moved) Try(string typed, params string[] roster)
    {
        var who = new EclCharacter { Name = Ann.Name };
        var moved = new List<string>();
        var note = ShellRename.Run(new Ui(typed), new RenameRules
        {
            Who = who,
            Party = [who, Bob],
            Stem = PodSaveRules.RosterStem,
            InRoster = n => roster.Contains(PodSaveRules.RosterStem(n)),
            Accepts = PodCharacterCreation.NameAccepted,
            Renamed = (old, now) => moved.Add($"{old}>{now}"),
        });
        return (note, who.Name, moved);
    }

    [Fact]
    public void A_free_name_is_taken_in_capitals_and_what_is_kept_by_name_is_told()
    {
        var (note, name, moved) = Try("  Sir Roland ");
        Assert.Equal("SIR ROLAND", name);
        Assert.Equal(["ANN>SIR ROLAND"], moved);
        Assert.Equal("ANN IS NOW SIR ROLAND.", note);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ann")]
    public void Nothing_typed_or_the_same_name_changes_nothing(string typed)
    {
        var (note, name, moved) = Try(typed);
        Assert.Null(note);
        Assert.Equal("ANN", name);
        Assert.Empty(moved);
    }

    [Theory]
    [InlineData("bob the great")]       // another member's name
    [InlineData("BOB THE GREEK")]       // another name, the same roster file (BOBTHEGR)
    [InlineData("ROLAND", "ROLAND")]    // someone in the roster
    [InlineData("SIR ROLAND II", "SIRROLAN")]
    [InlineData("...")]                 // no file name left
    [InlineData("9LIVES")]              // PoD's own rule for a new name
    public void A_name_that_would_cost_someone_a_file_is_refused(string typed, params string[] roster)
    {
        var (note, name, moved) = Try(typed, roster);
        Assert.NotNull(note);
        Assert.InRange(note.Length, 1, 40); // the bottom line
        Assert.Equal("ANN", name);
        Assert.Empty(moved);
    }

    [Fact]
    public void A_name_on_the_characters_own_roster_file_is_no_clash()
    {
        var (note, name, _) = Try("A.N.N", "ANN");
        Assert.Equal("A.N.N", name);
        Assert.NotNull(note);
    }

    [Fact]
    public void The_hall_offers_it_only_when_the_game_can_and_the_longest_name_is_the_records()
    {
        var who = new EclCharacter { Name = "ANN" };
        bool can = false;
        var ui = new Ui(0, 1, "ABCDEFGHIJKLMNO", 2);
        HallRules rules = null!;
        rules = new HallRules
        {
            Offered = e => e is HallEntry.Modify or HallEntry.Exit,
            Modify = () => can = true,
            CanRename = () => can,
            Rename = () => ShellRename.Run(ui, new RenameRules { Who = who, Party = [who], Stem = n => n, InRoster = _ => false }),
        };
        Assert.Equal(HallEnd.Quit, ShellHall.Run(ui, rules));
        Assert.DoesNotContain("NEW NAME FOR CHARACTER", ui.Menus[0]);
        Assert.Contains("NEW NAME FOR CHARACTER", ui.Menus[1]);
        Assert.Equal(EclCharacter.MaxNameLength, ui.MaxLength);
        Assert.Equal("ABCDEFGHIJKLMNO", who.Name);
        // Each entry's first letter picks it: none shares NEW NAME's.
        Assert.Single(ShellHall.Words, w => w[0] == 'N');
    }
}
