using GoldBox.Core.Shell;
using GoldBox.Core.Shell.Rules1992;

namespace GoldBox.Core.Tests;

/// <summary>
/// The shell's adventure menu (<see cref="ShellAdventure"/>, backlog step 18b merge step 12): one line on every game, each
/// word offered by the game's rules (<see cref="AdventureRules"/>), and INV's list.
/// </summary>
public class ShellAdventureTests
{
    private sealed class Ui : IShellUi
    {
        public List<string> Printed { get; } = [];
        public List<IReadOnlyList<string>> Pages { get; } = [];
        public void Print(string text, bool clearFirst) => Printed.Add(text);
        public void Pause(int milliseconds) { }
        public void TextPage(IReadOnlyList<string> lines) => Pages.Add(lines);
        public void WaitKey() => throw new NotSupportedException();
        public int? MenuLine(string? prompt, IReadOnlyList<string> words) => throw new NotSupportedException();
        public int? VerticalMenu(string? prompt, IReadOnlyList<string> items) => throw new NotSupportedException();
        public ShellListAnswer? ListPage(string? prompt, IReadOnlyList<string> rows, IReadOnlyList<string> words) => throw new NotSupportedException();
        public int? ChooseMember(string prompt) => throw new NotSupportedException();
        public long? Amount(string prompt, long max) => throw new NotSupportedException();
        public bool YesNo(string prompt) => throw new NotSupportedException();
        public string InputText(string prompt, int maxLength) => throw new NotSupportedException();
    }

    [Fact]
    public void The_line_is_the_1992_words_without_move_and_save_is_standard()
    {
        var line = ShellAdventure.Words(ShellAdventure.Line(new AdventureRules()));
        Assert.Equal(["AREA", "CAST", "VIEW", "ENCAMP", "SEARCH", "LOOK", "SAVE"], line);
        Assert.True(ShellAdventure.Columns(ShellAdventure.Line(new AdventureRules())) <= ShellAdventure.Width);
        Assert.DoesNotContain("SAVE", ShellAdventure.Words(ShellAdventure.Line(new AdventureRules { Save = false })));
    }

    [Fact]
    public void The_overland_keeps_each_games_words()
    {
        bool overland = true;
        Assert.DoesNotContain("AREA", ShellAdventure.Words(ShellAdventure.Line(new AdventureRules { NoArea = () => true })));
        var por = new AdventureRules { Overland = () => overland, OverlandCommands = ShellAdventure.PorOverland };
        var pod = new AdventureRules { Overland = () => overland, OverlandCommands = ShellAdventure.PodOverland };
        Assert.Equal(["CAST", "VIEW", "ENCAMP", "SEARCH", "LOOK", "SAVE"], ShellAdventure.Words(ShellAdventure.Line(por)));
        Assert.Equal(["ENCAMP", "SAVE"], ShellAdventure.Words(ShellAdventure.Line(pod)));
        overland = false;
        Assert.Equal(7, ShellAdventure.Line(por).Count);
        Assert.Equal(7, ShellAdventure.Line(pod).Count);
    }

    [Fact]
    public void Inv_is_offered_only_with_a_list_and_left_off_when_the_row_is_full()
    {
        var rules = new AdventureRules { SpecialItems = () => ["SILVER KEY"] };
        var line = ShellAdventure.Line(rules);
        // AREA ... LOOK INV SAVE is 42 columns: INV gives way to SAVE (a module with special items needs a wider row [?])
        Assert.DoesNotContain(AdventureCommand.Inv, line);
        var noSave = new AdventureRules { SpecialItems = () => ["SILVER KEY"], Save = false };
        Assert.Equal(AdventureCommand.Inv, ShellAdventure.Line(noSave)[^1]);
        bool overland = true;
        var pod = new AdventureRules { Overland = () => overland, OverlandCommands = ShellAdventure.PodOverland, SpecialItems = () => [] };
        Assert.Equal(["ENCAMP", "INV", "SAVE"], ShellAdventure.Words(ShellAdventure.Line(pod)));
    }

    [Fact]
    public void Each_word_maps_back_to_its_command()
    {
        foreach (var c in ShellAdventure.Order)
            Assert.Equal(c, ShellAdventure.Of(ShellAdventure.Word(c)));
        Assert.Null(ShellAdventure.Of("MOVE"));
    }

    [Fact]
    public void Inv_shows_the_items_on_a_page_or_says_there_are_none()
    {
        var ui = new Ui();
        ShellAdventure.Inv(ui, ["SILVER KEY", "CROWN"]);
        Assert.Equal([ShellAdventure.InvPrompt, "", "SILVER KEY", "CROWN"], ui.Pages.Single());
        ShellAdventure.Inv(ui, []);
        Assert.Equal([ShellAdventure.NoItems], ui.Printed);
    }
}

/// <summary>The shell's status panel (<see cref="ShellStatus"/>, merge step 12): one wording on every game, each game's
/// fields as its rule; the place line from the module's name.</summary>
public class ShellStatusTests
{
    [Fact]
    public void Pods_fields_give_its_position_line_in_the_shells_case()
    {
        // The program's lines (tpov_00ec:301c, as its routine builds them), in capitals.
        var g = new byte[0x50];
        string Line(int x, int y, int facing, byte mode) => ShellStatus.Line(StatusLine1992.Pod(g, x, y, facing, mode)!.Value);
        g[5] = 1;
        Assert.Equal("0,5 W 00:01", Line(0, 5, 6, 4));
        g[7] = 13; g[5] = 7; g[6] = 4;
        Assert.Equal("12,3 NE 13:47 CAMPING", Line(12, 3, 1, 2));
        g[0x18] = 1;
        Assert.Equal("12,3 NE 13:47 SEARCH", Line(12, 3, 1, 4));
        g[0x19] = 1; // no square
        Assert.Equal("NE 13:47 SEARCH", Line(12, 3, 1, 4));
        g[0x40] = 1; g[0x42] = 1; // TotSF's boat and no-facing bytes: not read on PoD
        Assert.Equal("NE 13:47 SEARCH", Line(12, 3, 1, 4));
        Assert.Null(StatusLine1992.Pod(g, 1, 1, 0, 3)); // combat: no line
    }

    [Fact]
    public void The_line_and_the_place()
    {
        var f = new StatusLine1992.Fields(15, 4, ShellStatus.FacingName(2), 8, 5, StatusLine1992.Activity.Camping);
        Assert.Equal("15,4 E 08:05 CAMPING", ShellStatus.Line(f));
        Assert.Equal("NE", ShellStatus.FacingName(1));
        Assert.Null(ShellStatus.FacingName(8));
        Assert.Null(ShellStatus.Place(null));
        Assert.Null(ShellStatus.Place("  "));
        Assert.Equal("NEW PHLAN", ShellStatus.Place("New Phlan"));
        Assert.Equal(ShellStatus.Width, ShellStatus.Place(new string('x', 30))!.Length);
    }

    [Fact]
    public void Special_items_are_the_nonzero_flag_bytes_in_order()
    {
        // DQK's INV (file 0x43CA1): byte 0x6F + k nonzero = item k held; any nonzero value counts, the list is in k order.
        var bytes = new Dictionary<int, int> { [0x6F] = 1, [0x71] = 0, [0x72] = 0xFF, [0x96] = 2, [0x97] = 1 };
        string[] names = [.. Enumerable.Range(0, 40).Select(k => $"N{k}")];
        var list = ShellAdventure.SpecialItemList(a => bytes.GetValueOrDefault(a), names, 0x6F);
        Assert.Equal(["N0", "N3", "N39"], list);
        Assert.Empty(ShellAdventure.SpecialItemList(_ => 0, names, 0x6F));
    }
}
