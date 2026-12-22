using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;

namespace GoldBox.Client.Tests;

/// <summary>A list page by mouse: "CLICK A ROW, THEN AN ACTION". Pointing at a row does nothing, a click picks it, a second
/// click or an action word runs it.</summary>
public class ListMouseTests
{
    private static readonly ListRequest List = new([new ListLine("TITLE")], ["ONE", "TWO", "THREE"], ["BUY", "EXIT"], 1, FirstRow: 4)
    {
        RowActions = new HashSet<int> { 0 },
    };

    private static ListAnswer? Frame(ListPage page, ListRequest r)
    {
        var input = new ActionInput(InputBindings.Defaults());
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        return page.Update(r, input);
    }

    private static ListAnswer? Click(ListPage page, ListRequest r, int col, int row)
    {
        page.Hover(r, col, row); // the game hovers before each click
        Assert.Null(page.Click(r, new ScreenClick(col * 8 + 4, row * 8 + 4, false)));
        return Frame(page, r);
    }

    [Theory]
    [InlineData(0)] // the row lit when the page opens
    [InlineData(2)]
    public void The_first_click_picks_and_the_second_runs(int row)
    {
        var page = new ListPage();
        Assert.Null(Click(page, List, 5, 4 + row));
        Assert.Equal(row, page.SelectedRow);
        var a = Click(page, List, 5, 4 + row);
        Assert.Equal((0, row), (a!.Action, a.Row));
    }

    [Fact]
    public void The_action_runs_on_the_picked_row_whatever_the_pointer_crossed()
    {
        var page = new ListPage();
        Assert.Null(Click(page, List, 5, 5));
        page.Hover(List, 5, 6);
        Assert.Equal(1, page.SelectedRow);
        var a = Click(page, List, 1, ListPage.ActionRow);
        Assert.Equal((0, 1), (a!.Action, a.Row));
    }

    [Fact]
    public void Another_row_or_a_new_page_starts_the_picking_again()
    {
        var page = new ListPage();
        Assert.Null(Click(page, List, 5, 4));
        Assert.Null(Click(page, List, 5, 5));
        Assert.Null(Click(page, List, 5, 4));
        Assert.Null(Click(page, List with { Selected = 0 }, 5, 4));
    }

    [Fact]
    public void Keys_that_leave_the_picked_row_start_the_picking_again()
    {
        var page = new ListPage();
        Assert.Null(Click(page, List, 5, 4));
        foreach (var key in new[] { Microsoft.Xna.Framework.Input.Keys.Down, Microsoft.Xna.Framework.Input.Keys.Up })
        {
            var input = new ActionInput(InputBindings.Defaults());
            input.Update(new Microsoft.Xna.Framework.Input.KeyboardState(key), default, default, TimeSpan.Zero, _ => null);
            Assert.Null(page.Update(List, input));
        }
        Assert.Equal(0, page.SelectedRow);
        Assert.Null(Click(page, List, 5, 4));
    }

    private sealed class Host : IScreenHost
    {
        public int Pops;
        public void Push(IScreen screen) { }
        public void Pop() => Pops++;
        public void Quit() { }
        public void SaveBindings() { }
    }

    [Fact]
    public void The_import_notice_fits_its_page_and_leaves_once_on_a_click()
    {
        var host = new Host();
        var many = Enumerable.Range(1, 12).Select(i => $"ECL{i}.DAX is missing: the parts of the game it holds cannot be played").ToList();
        var screen = new ImportNoticeScreen(MainMenuScreen.Font, "Champions of Krynn", many, host);
        Assert.Equal(15, screen.Lines.Count);
        Assert.Equal("AND 5 MORE", screen.Lines[^1]);
        Assert.All(screen.Lines, l => Assert.InRange(l.Length, 1, 38));
        Assert.Equal(2, new ImportNoticeScreen(MainMenuScreen.Font, "X", [many[0]], host).Lines.Count);
        screen.MapClick(new ScreenClick(5, 5, false));
        screen.MapClick(new ScreenClick(5, 5, false));
        Assert.Equal(1, host.Pops);
    }
}
