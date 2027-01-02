using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Client.Text;
using GoldBox.Core.Explore;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>Where the clear letters stand (docs/clear-letters.md): wrapping, and the cells menus and columns are read by.</summary>
public class ClearLayoutTests
{
    private readonly TextFont _font;
    private readonly IndexedFrame _frame = new(320, 200) { Text = new TextLayer() };
    private readonly ClearLayout _layout = new(ClearFont.Instance);

    public ClearLayoutTests()
    {
        var g = new byte[177 * 8];
        Array.Fill(g, (byte)0xF0);
        g.AsSpan(' ' * 8, 8).Clear();
        _font = new TextFont(g);
    }

    private List<ClearGlyph> Place() => _layout.Place(_frame.Text!.Resolve(_frame, out _));

    /// <summary>The rows' letters without spaces, by their baselines.</summary>
    private static string[] Rows(IEnumerable<ClearGlyph> glyphs) =>
        [.. glyphs.GroupBy(g => g.Baseline).OrderBy(g => g.Key).Select(g => string.Concat(g.OrderBy(x => x.X).Select(x => x.Char)))];

    [Fact]
    public void Wrapping_keeps_every_word_within_the_width()
    {
        const string text = "The wind drops and the old gate swings open on a yard full of dust, ropes and broken carts.";
        foreach (float width in new[] { 60f, 120f, 304f })
        {
            var lines = _layout.Wrap(text, width).Select(l => text.Substring(l.Start, l.Length)).ToList();
            Assert.Equal(text, string.Join(' ', lines));
            Assert.All(lines, l => Assert.True(_layout.Width(l) <= width, l));
        }
        Assert.Equal("WWWWWWWWWW", string.Concat(_layout.Wrap("WWWWWWWWWW", 30).Select(l => "WWWWWWWWWW".Substring(l.Start, l.Length)))); // cut
        Assert.Empty(_layout.Wrap("", 30));
    }

    [Fact]
    public void Menu_words_start_at_their_own_cells_with_the_hotkey_in_its_colour()
    {
        ExploreScreen.DrawLine(_frame, _font, ["AREA", "CAST", "VIEW"], 1, 0);
        var glyphs = Place();
        Assert.Equal("AreaCastView", Assert.Single(Rows(glyphs)));
        foreach (var (letter, column) in new[] { ('A', 0), ('C', 5), ('V', 10) })
            Assert.Equal(column * 8, glyphs.Single(g => g.Char == letter).X);
        Assert.Equal(Chrome.White, glyphs.Single(g => g.Char == 'V').Colour);
        Assert.All(glyphs.Where(g => g.X > 80), g => Assert.Equal(Chrome.Green, g.Colour));
        Assert.Equal(0, glyphs.Single(g => g.Char == 'C').Colour); // dark on the lit bar
    }

    [Fact]
    public void Every_letter_stays_inside_the_cells_of_its_menu_word()
    {
        string[] words = ["MMM", "WWWW", "ILL", "TOMORROW"];
        ExploreScreen.DrawLine(_frame, _font, words, 0, 0);
        var glyphs = Place();
        int col = 0, k = 0;
        foreach (var w in words)
        {
            Assert.All(glyphs.OrderBy(g => g.X).Skip(k).Take(w.Length), g => Assert.InRange(g.X, col * 8, (col + w.Length) * 8 + 4));
            (col, k) = (col + w.Length + 1, k + w.Length);
        }
    }

    [Fact]
    public void The_lit_bar_ends_before_a_word_with_its_hotkey_inside()
    {
        string[] words = ["REST", "daYs", "EXIT"];
        for (int lit = 0; lit < 2; lit++)
        {
            _frame.Clear(0);
            ExploreScreen.DrawLine(_frame, _font, words, lit, 0, i => i == 1 ? 'Y' : words[i][0]);
            Assert.Equal("RestDaysExit", Assert.Single(Rows(Place())));
            var cells = _frame.Text!.Resolve(_frame, out _);
            Assert.All(cells, c => Assert.Equal(c.X / 40 == lit, c.Ground));
            if (lit == 0)
                Assert.Equal(Chrome.White, cells.Single(c => c.Char == 'Y').Colour);
        }
    }

    [Fact]
    public void A_lit_line_of_several_words_reads_as_one_text()
    {
        ExploreScreen.DrawLine(_frame, _font, ["PRESS <ENTER> TO GO"], 0, 0);
        var glyphs = Place();
        Assert.Equal("Press<Enter>togo", Assert.Single(Rows(glyphs)));
        Assert.True(glyphs.Max(g => g.X) < 17 * 8);
    }

    [Fact]
    public void Columns_and_right_aligned_numbers_keep_their_edges()
    {
        Chrome.Text(_frame, _font, 2, 0, "ROPE      12", 15);
        Chrome.TextRight(_frame, _font, 38, 1, "7", 15);
        Chrome.TextRight(_frame, _font, 38, 2, "107", 15);
        var glyphs = Place();
        Assert.Equal(16, glyphs.Single(g => g.Char == 'R').X);
        float digit = _layout.Width("0");
        Assert.InRange(glyphs.Single(g => g.Char == '2').X, 14 * 8 - digit - 1, 14 * 8);
        var sevens = glyphs.Where(g => g.Char == '7').Select(g => g.X).ToList();
        Assert.Equal(sevens[0], sevens[1], 3);
        Assert.InRange(sevens[0], 39 * 8 - digit - 1, 39 * 8);
    }

    [Fact]
    public void The_sentence_of_the_page_after_a_fight_goes_on_two_rows_below()
    {
        Chrome.Text(_frame, _font, 1, 3, "THE PARTY HAS WON.", 10);
        Chrome.Text(_frame, _font, 1, 5, "EACH CHARACTER RECEIVES 108", 10);
        Chrome.Text(_frame, _font, 1, 7, "EXPERIENCE POINTS.", 10);
        Assert.Equal(["Thepartyhaswon.", "Eachcharacterreceives108", "experiencepoints."], Rows(Place()));
    }

    [Fact]
    public void A_fights_weapon_reads_as_one_text_and_stands_still_while_it_types()
    {
        const string name = "COMPOSITE LONG BOW +2 ";
        var box = new TextWindow(23, 7, 38, 9);
        box.PrintIn(23, 7, 38, 9, name, true, Chrome.Green);
        List<ClearGlyph> Typed(int cells)
        {
            _frame.Clear(0);
            CombatScreen.DrawWeapon(_frame, _font, box, name, cells);
            return Place();
        }
        var whole = Typed(int.MaxValue);
        Assert.Equal("Compositelongbow+2", string.Concat(whole.Select(g => g.Char)));
        float gap = whole.Single(g => g.Char == 'l').X - whole.Single(g => g.Char == 'e').X;
        Assert.Equal(_layout.Width("e "), gap, 3);
        for (int cells = 1; cells < name.Length; cells++)
            Assert.Equal(whole.Take(Typed(cells).Count), Typed(cells));
    }

    private string[] Window(TextWindow w)
    {
        _frame.Clear(0);
        Chrome.TextRuns(_frame, _font, w, TextWindow.Top, TextWindow.Bottom);
        return Rows(Place());
    }

    [Fact]
    public void A_windows_text_is_wrapped_anew_and_the_writers_own_breaks_stay()
    {
        var w = new TextWindow();
        w.Print("THE WIND DROPS AND THE OLD GATE SWINGS OPEN ON A YARD FULL OF DUST AND CARTS.");
        w.NewLine();
        w.Print("A DOG BARKS.");
        var rows = Window(w);
        Assert.Equal(3, rows.Length);
        Assert.Equal("Thewinddropsandtheoldgateswingsopenonayardfullofdustandcarts.", rows[0] + rows[1]);
        Assert.True(rows[0].Length > w.Lines[0].Replace(" ", "").Length); // more fits on a line than in cells
        Assert.Equal("Adogbarks.", rows[2]);
    }

    [Fact]
    public void Text_being_typed_never_moves_or_changes_its_letters()
    {
        var w = new TextWindow();
        var steps = new List<List<ClearGlyph>>();
        w.Typed = () =>
        {
            Window(w);
            steps.Add(Place());
        };
        w.Print("THE WIND DROPS AND THE OLD GATE NEAR PHLAN SWINGS OPEN ON A YARD FULL OF DUST AND CARTS.");
        var last = steps[^1].ToHashSet();
        Assert.True(steps.Count > 60);
        Assert.All(steps, s => Assert.Subset(last, s.ToHashSet()));
    }

    [Fact]
    public void A_page_that_goes_on_with_a_sentence_starts_small()
    {
        var w = new TextWindow();
        var pages = new List<string[]>();
        w.Pause = () => pages.Add(Window(w));
        for (int i = 0; i < 4; i++)
            w.Print("THE OLD GATE SWINGS OPEN AND THEN IT SWINGS SHUT AND OPEN AGAIN AND ");
        Assert.NotEmpty(pages);
        Assert.True(char.IsUpper(pages[0][0][0]));
        Assert.True(char.IsLower(Window(w)[0][0]));
    }

    [Fact]
    public void Printed_words_in_columns_keep_their_cells_but_not_wide_gaps()
    {
        var w = new TextWindow();
        w.Print("LONG SWORD      ROPE");
        Window(w);
        var glyphs = Place();
        float S = glyphs.Single(g => g.Char == 's').X, L = glyphs.Single(g => g.Char == 'L').X;
        Assert.Equal(_layout.Width("Long "), S - L, 2);
        Assert.Equal((1 + "LONG SWORD      ".Length) * 8, glyphs.Single(g => g.Char == 'R').X);
    }

    [Fact]
    public void Single_letter_menu_words_keep_their_cells()
    {
        string[] words = ["A", "B", "C", "D"];
        ExploreScreen.DrawLine(_frame, _font, words, 0, 0);
        Assert.Equal([0f, 16f, 32f, 48f], Place().Select(g => g.X).Order());
    }

    [Fact]
    public void A_sign_that_stays_pixels_keeps_the_printed_rows_as_they_stand()
    {
        var w = new TextWindow();
        w.Print("THE WIND DROPS AND THE OLD GATE SWINGS OPEN ON A YARD FULL OF DUST AND CARTS.");
        _frame.Clear(0);
        Chrome.TextRuns(_frame, _font, w, TextWindow.Top, TextWindow.Bottom, (col, row, _) => (col, row) == (TextWindow.Left, TextWindow.Top));
        var rows = Rows(Place());
        Assert.Equal(w.Lines[0].Replace(" ", "")[1..], rows[0], ignoreCase: true);
        Assert.Equal(w.Lines[1].Replace(" ", ""), rows[1], ignoreCase: true);
    }

    [Fact]
    public void Text_wider_than_its_cells_never_takes_more_rows_than_it_has()
    {
        var w = new TextWindow();
        w.Print("MAMMOTH WOMEN WARM MAMMA WOMBAT, WHO WARMS MEMMO MOMMSEN WHOM WE WOO.");
        w.NewLine();
        w.Print("END.");
        _frame.Clear(0);
        Chrome.TextRuns(_frame, _font, w, TextWindow.Top, TextWindow.Bottom);
        var cells = _frame.Text!.Resolve(_frame, out _);
        foreach (var c in cells)
            Assert.NotNull(c.Prose);
        var glyphs = new ClearLayout(ClearFont.Instance, 1.6f).Place(cells);
        var rows = Rows(glyphs);
        Assert.Equal(w.Lines.Count(l => l.Length > 0), rows.Length);
        Assert.Equal("End.", rows[^1]);
        Assert.All(glyphs, g => Assert.InRange(g.X, 0, 320));
    }
}
