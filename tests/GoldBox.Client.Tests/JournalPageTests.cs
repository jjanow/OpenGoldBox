using System.Text;
using GoldBox.Client.Input;
using GoldBox.Client.Paper;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using Xunit.Abstractions;

namespace GoldBox.Client.Tests;

/// <summary>
/// The journal entry from the player's own PDF (docs/journal.md "The entry from the PDF"): the table of the known PDFs,
/// opening and searching a PDF (small ones written here; the known ones where they are, private), what the game's texts
/// offer, the journal list and the page viewer over it, and the two options.
/// </summary>
public class JournalPageTests : IDisposable
{
    private readonly ITestOutputHelper _output;
    private readonly string _root = GoldBox.Core.Tests.Support.TestTemp.Track(Path.Combine(Path.GetTempPath(), "goldbox-tests", "paper-" + Guid.NewGuid().ToString("N")[..8]));

    public JournalPageTests(ITestOutputHelper output)
    {
        _output = output;
        Directory.CreateDirectory(_root);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private sealed class Host : IScreenHost
    {
        public int Pops;
        public List<IScreen> Pushed { get; } = [];
        public void Push(IScreen screen) => Pushed.Add(screen);
        public void Pop() => Pops++;
        public void Quit() { }
        public void SaveBindings() { }
    }

    /// <summary>The folder of the private journal PDFs (docs/manuals), or null.</summary>
    private static string? Manuals()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "docs", "manuals", "por")))
                return Path.Combine(d.FullName, "docs", "manuals");
        return null;
    }

    public sealed class ManualsFactAttribute : FactAttribute
    {
        public ManualsFactAttribute()
        {
            if (Manuals() is null)
                Skip = "needs the private journal PDFs (docs/manuals)";
        }
    }

    /// <summary>A PDF of 300 x 400 point pages, each with its lines of text down from the top and a black square at the bottom left.</summary>
    private string Pdf(string name, params string[][] pages)
    {
        var objects = new List<string>();
        string kids = string.Join(" ", Enumerable.Range(0, pages.Length).Select(i => $"{4 + i * 2} 0 R"));
        objects.Add("<< /Type /Catalog /Pages 2 0 R >>");
        objects.Add($"<< /Type /Pages /Kids [{kids}] /Count {pages.Length} >>");
        objects.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>");
        foreach (var lines in pages)
        {
            string text = string.Concat(lines.Select((l, i) => $"BT /F1 12 Tf 20 {370 - i * 20} Td ({l}) Tj ET\n")) + "0 0 0 rg 0 0 50 50 re f\n";
            objects.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 400] /Resources << /Font << /F1 3 0 R >> >> /Contents {objects.Count + 2} 0 R >>");
            objects.Add($"<< /Length {text.Length} >>\nstream\n{text}endstream");
        }
        var sb = new StringBuilder("%PDF-1.4\n");
        var at = new List<int>();
        for (int i = 0; i < objects.Count; i++)
        {
            at.Add(sb.Length);
            sb.Append($"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }
        int xref = sb.Length;
        sb.Append($"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        foreach (int a in at)
            sb.Append($"{a:0000000000} 00000 n \n");
        sb.Append($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        string path = Path.Combine(_root, name);
        File.WriteAllText(path, sb.ToString(), Encoding.ASCII);
        return path;
    }

    private JournalReader Reader(string? pdf, bool on = true, string? folder = null)
    {
        var settings = new ClientSettings { JournalPages = on, CurrentGame = "por" };
        if (pdf is not null)
            settings.Entry("por").JournalPdf = pdf;
        var r = new JournalReader(settings, "por", folder);
        r.Wait();
        return r;
    }

    private static TextFont Font() => new(new byte[177 * 8]);

    private static void Press(IScreen s, ActionInput input, GameAction a)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        input.Inject(a);
        s.Update(input);
    }

    private static JournalPlace At(int x) => new(1, 1, x, 4, Facing.West, 0, 0, 2, 14, 5);

    private static JournalLog Named(params int[] entries)
    {
        var log = new JournalLog { Where = () => At(1) };
        foreach (int n in entries)
            log.Printed($"ENTRY {n}", clear: true);
        return log;
    }

    // ---- The table -------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("por", JournalKind.Entry, 1, 58)]
    [InlineData("por", JournalKind.TavernTale, 1, 23)]
    [InlineData("cotab", JournalKind.Entry, 1, 59)]
    [InlineData("cotab", JournalKind.TavernTale, 1, 62)]
    [InlineData("sotsb", JournalKind.Entry, 1, 72)]
    [InlineData("pod", JournalKind.Entry, 1, 100, 13)]
    [InlineData("cok", JournalKind.Entry, 1, 88)]
    [InlineData("cok", JournalKind.TavernTale, 1, 57)]
    [InlineData("dkk", JournalKind.Entry, 1, 66, 13)]
    [InlineData("dqk", JournalKind.Entry, 1, 68, 13)]
    public void Both_printings_of_each_journal_have_every_number(string game, JournalKind kind, int first, int last, int notPrinted = 0)
    {
        var books = JournalBooks.All.Where(b => b.Game == game).ToList();
        Assert.Equal(2, books.Count);
        Assert.All(books, b => Assert.Equal(Enumerable.Range(first, last - first + 1).Where(n => n != notPrinted),
            b.Items.Keys.Where(k => k.Kind == kind).Select(k => k.Number).Order()));
    }

    [Fact]
    public void Both_printings_have_the_council_s_proclamations() =>
        Assert.All(JournalBooks.All.Where(b => b.Game == "por"), b => Assert.Equal(
            [59, 64, 78, 101, 109, 110, 114, 120, 126, 129, 134, 154, 156, 170, 190, 201, 204, 214],
            b.Items.Keys.Where(k => k.Kind == JournalKind.Proclamation).Select(k => k.Number).Order()));

    [Fact]
    public void Every_piece_lies_on_its_page_and_no_two_pieces_of_an_item_overlap()
    {
        Assert.Equal(14, JournalBooks.All.Count);
        foreach (var b in JournalBooks.All)
            foreach (var (key, pieces) in b.Items)
            {
                string at = $"{b.Name} {key}";
                Assert.True(pieces.Count is > 0 and < 5, at);
                foreach (var p in pieces)
                {
                    Assert.True(p.Page >= 1 && p.Page <= b.Pages.Count, at);
                    var (w, h) = b.Pages[p.Page - 1];
                    Assert.True(p.X0 >= 0 && p.Y0 >= 0 && p.X1 <= w + 1 && p.Y1 <= h + 1, $"{at}: {p} on {w} x {h}");
                    Assert.True(p.Width > 100 && p.Height > 12, $"{at}: {p}");
                }
                for (int i = 0; i < pieces.Count; i++)
                    for (int j = i + 1; j < pieces.Count; j++)
                        Assert.False(pieces[i].Page == pieces[j].Page && Math.Min(pieces[i].X1, pieces[j].X1) - Math.Max(pieces[i].X0, pieces[j].X0) > 12
                            && Math.Min(pieces[i].Y1, pieces[j].Y1) - Math.Max(pieces[i].Y0, pieces[j].Y0) > 6, $"{at}: {pieces[i]} and {pieces[j]}");
            }
    }

    [Fact]
    public void A_known_PDF_is_told_by_its_pages_sizes_and_no_two_are_alike()
    {
        foreach (var b in JournalBooks.All)
        {
            Assert.Same(b, JournalBooks.Match(b.Pages));
            Assert.Same(b, JournalBooks.Match([.. b.Pages.Select(p => (p.W + 0.3f, p.H - 0.3f))]));
            Assert.Null(JournalBooks.Match([.. b.Pages.Skip(1)]));
        }
    }

    // ---- Opening a PDF ----------------------------------------------------------------------------------------------

    [Fact]
    public void An_unknown_PDF_is_searched_for_its_headings_and_shows_that_page_and_the_next()
    {
        using var pdf = new JournalPdf(Pdf("mine.pdf", ["Contents", "see entry 5 for more"], ["Journal Entry 5", "words"], ["TAVERN TALE 5", "ENTRY 6:"]));
        Assert.Null(pdf.Book);
        Assert.Equal([2, 3], pdf.Find(JournalKind.Entry, 5)!.Select(p => p.Page));
        Assert.Equal([3], pdf.Find(JournalKind.Entry, 6)!.Select(p => p.Page));
        Assert.Equal([3], pdf.Find(JournalKind.TavernTale, 5)!.Select(p => p.Page));
        Assert.Null(pdf.Find(JournalKind.Entry, 7));
        Assert.Null(pdf.Find(JournalKind.Proclamation, 5));
    }

    [Fact]
    public void A_piece_is_drawn_from_its_own_place_on_the_page()
    {
        using var pdf = new JournalPdf(Pdf("mine.pdf", ["Journal Entry 5"]));
        // The black square covers x 0-50, y 350-400 from the top.
        var picture = pdf.Render(new PagePiece(1, 25, 325, 75, 375), 2)!;
        Assert.Equal((100, 100, 100 * 100 * 4), (picture.Width, picture.Height, picture.Rgba.Length));
        int Pixel(int x, int y) => picture.Rgba[(y * 100 + x) * 4];
        Assert.Equal((255, 0, 255), (Pixel(20, 20), Pixel(20, 80), Pixel(80, 80)));
        Assert.Equal(255, picture.Rgba[3]);
        Assert.Null(pdf.Render(new PagePiece(2, 0, 0, 10, 10), 1));
        pdf.Dispose();
        Assert.Null(pdf.Render(new PagePiece(1, 0, 0, 10, 10), 1)); // closed under a render still waiting
    }

    [Fact]
    public void A_PDF_that_cannot_be_used_says_why_and_the_page_points_to_the_printed_journal()
    {
        string bad = Path.Combine(_root, "bad.pdf");
        File.WriteAllText(bad, "not a PDF");
        foreach (var (path, why) in new[] { (bad, "AS A PDF"), (Path.Combine(_root, "gone.pdf"), "NOT THERE"), (_root, "NOT THERE") })
        {
            using var reader = Reader(path);
            Assert.False(reader.Ready);
            Assert.Contains(why, reader.Problem);
            Assert.True(reader.Problem!.Length <= 37); // whole in the list's row
            var screen = new JournalPageScreen(Font(), new Host(), reader, Named(5).Entries, 0);
            Assert.Contains("BY ITS NUMBER", screen.Message);
            Assert.Empty(screen.Place(960, 552));
            screen.Draw(new IndexedFrame(320, 200), new ActionInput(InputBindings.Defaults()));
        }
        using var none = Reader(null, folder: _root); // the bad one is there, no known journal
        Assert.Contains("NO JOURNAL PDF", none.Problem);
    }

    [ManualsFact]
    public void The_known_PDFs_are_recognised_and_their_entries_drawn_and_a_folder_s_journal_is_found()
    {
        string manuals = Manuals()!;
        var seen = new List<string>();
        foreach (var file in Directory.EnumerateFiles(manuals, "*.pdf", SearchOption.AllDirectories))
        {
            JournalBook? book;
            using (var pdf = new JournalPdf(file))
            {
                book = pdf.Book;
                if (book is null)
                    continue;
                seen.Add(book.Name);
                foreach (int n in new[] { 1, book.Items.Keys.Where(k => k.Kind == JournalKind.Entry).Max(k => k.Number) })
                {
                    var piece = pdf.Find(JournalKind.Entry, n)![0];
                    var picture = pdf.Render(piece, 1)!;
                    int dark = Enumerable.Range(0, picture.Width * picture.Height).Count(i => picture.Rgba[i * 4] < 100);
                    double part = dark / (double)(picture.Width * picture.Height);
                    Assert.True(part is > 0.002 and < 0.5, $"{book.Name} {n}: {part:0.000} dark");
                }
            }
            using var found = JournalReader.Discover(Path.GetDirectoryName(file), book.Game);
            Assert.Equal(book.Game, found?.Book?.Game);
            Assert.Null(JournalReader.Discover(Path.GetDirectoryName(file), "none"));
        }
        _output.WriteLine(string.Join(", ", seen.Order()));
        Assert.Equal(JournalBooks.All.Select(b => b.Name).Order(), seen.Order());
    }

    [ManualsFact]
    public void Another_game_s_journal_is_refused()
    {
        string file = Directory.EnumerateFiles(Path.Combine(Manuals()!, "cotab"), "*.pdf").First(f =>
        {
            using var pdf = new JournalPdf(f);
            return pdf.Book is not null;
        });
        using var reader = Reader(file);
        Assert.Contains("ANOTHER GAME", reader.Problem);
    }

    // ---- The offer --------------------------------------------------------------------------------------------------

    [Fact]
    public void An_entry_is_offered_where_it_was_named_until_it_is_read_or_the_party_leaves()
    {
        int x = 1;
        var log = new JournalLog { Where = () => At(x) };
        Assert.Empty(log.Offered);
        log.Printed("ENTRY 7", clear: true);
        log.Printed("ENTRY 9", clear: true);
        Assert.Equal([7, 9], log.Offered.Select(e => e.Number));
        x = 2;
        Assert.Empty(log.Offered);
        log.Printed("ENTRY 7", clear: true); // listed already, named again
        Assert.Equal([7], log.Offered.Select(e => e.Number));
        log.TakeOffer();
        Assert.Empty(log.Offered);
        log.Printed("ENTRY 7", clear: true);
        log.Reset(log.Entries.ToList());
        Assert.Empty(log.Offered);
        Assert.Equal(2, log.Entries.Count);
    }

    [Fact]
    public void The_offer_is_taken_with_the_journal_key_and_only_for_entries_the_PDF_has()
    {
        string pdf = Pdf("mine.pdf", ["Journal Entry 5"]);
        var under = new JournalScreen(Font(), new Host(), Named(5)); // any screen: the offer is told to lie over it
        foreach (var (reader, entries, opens) in new[] { (Reader(pdf), new[] { 5, 6 }, true), (Reader(pdf), [6], false), (Reader(pdf, on: false), [5], false), (Reader(null), [5], false) })
        {
            var log = Named(entries);
            var host = new Host();
            var offer = new JournalOffer(() => log, reader) { Over = _ => true };
            Assert.Equal(opens ? [5] : [], offer.Offered().Select(e => e.Number));
            var input = new ActionInput(InputBindings.Defaults());
            var f = new IndexedFrame(320, 200);
            offer.Draw(under, f, input, Font());
            Assert.False(offer.Take(under, input, host, Font())); // nothing pressed
            input.Update(default, default, default, TimeSpan.Zero, _ => null);
            input.Inject(GameAction.Journal);
            Assert.False(new JournalOffer(() => log, reader).Take(under, input, host, Font())); // not over another screen
            Assert.Equal(opens, offer.Take(under, input, host, Font()));
            Assert.Equal(opens ? 1 : 0, host.Pushed.Count);
            if (opens)
            {
                Assert.Equal(5, Assert.IsType<JournalPageScreen>(host.Pushed[0]).Entry.Number);
                Assert.False(offer.Take(under, input, host, Font())); // taken: the key is the list's again
            }
            reader.Dispose();
        }
    }

    [Fact]
    public void The_offer_is_taken_with_a_click_on_its_line_only()
    {
        using var reader = Reader(Pdf("mine.pdf", ["Journal Entry 5"]));
        var log = Named(5);
        var under = new JournalScreen(Font(), new Host(), log);
        foreach (var (x, y, taken) in new[] { (4, 4, false), (160, 12, false), (160, 4, true) })
        {
            var host = new Host();
            var offer = new JournalOffer(() => log, reader) { Over = _ => true };
            var input = new ActionInput(InputBindings.Defaults());
            Microsoft.Xna.Framework.Input.MouseState At(Microsoft.Xna.Framework.Input.ButtonState left) => new(x, y, 0, left, default, default, default, default);
            input.Update(default, default, At(default), TimeSpan.Zero, p => p);
            input.Update(default, default, At(Microsoft.Xna.Framework.Input.ButtonState.Pressed), TimeSpan.FromMilliseconds(50), p => p);
            Assert.Single(input.Clicks);
            offer.Draw(under, new IndexedFrame(320, 200), input, Font());
            Assert.Equal(taken, offer.Take(under, input, host, Font()));
        }
    }

    [Fact]
    public void A_reader_closed_or_given_another_PDF_while_pages_are_drawn_does_no_harm()
    {
        string a = Pdf("a.pdf", ["Journal Entry 5"]), b = Pdf("b.pdf", ["Journal Entry 6"]);
        for (int round = 0; round < 20; round++)
        {
            var settings = new ClientSettings { JournalPages = true, CurrentGame = "por" };
            settings.Entry("por").JournalPdf = a;
            var reader = new JournalReader(settings, "por", null);
            reader.Wait();
            var piece = reader.Find(JournalKind.Entry, 5)![0];
            for (int i = 1; i <= 10; i++) // a window being resized: a new scale each frame
                reader.Picture(piece, 1 + i / 10f, out _);
            if (round % 2 == 0)
            {
                settings.Entry("por").JournalPdf = b;
                reader.Wait();
                Assert.Null(reader.Find(JournalKind.Entry, 5));
                Assert.True(SpinWait.SpinUntil(() => reader.Picture(piece, 1, out _) is not null, 30_000));
            }
            reader.Dispose();
            Assert.Null(reader.Picture(piece, 3, out bool failed));
            Assert.False(failed);
        }
    }

    [Fact]
    public void A_picture_is_never_larger_than_a_texture_may_be()
    {
        using var pdf = new JournalPdf(Pdf("mine.pdf", ["Journal Entry 5"]));
        var picture = pdf.Render(new PagePiece(1, 0, 0, 300, 400), 50)!;
        Assert.Equal((JournalPdf.MaxSide * 3 / 4, JournalPdf.MaxSide), (picture.Width, picture.Height));
    }

    // ---- The list ---------------------------------------------------------------------------------------------------

    [Fact]
    public void The_list_shows_the_chosen_entry_with_a_PDF_and_is_as_before_without_one_or_with_the_option_off()
    {
        string pdf = Pdf("mine.pdf", ["Journal Entry 5"]);
        var log = Named(5, 6, 7);
        foreach (var (reader, opens) in new[] { (Reader(pdf), true), (Reader(pdf, on: false), false), (Reader(null), false), (null, false) })
        {
            var host = new Host();
            var screen = new JournalScreen(Font(), host, log, reader);
            var input = new ActionInput(InputBindings.Defaults());
            var f = new IndexedFrame(320, 200);
            screen.Draw(f, input);
            Press(screen, input, GameAction.MenuUp);
            Press(screen, input, GameAction.Confirm);
            Assert.Equal(opens ? 1 : 0, host.Pushed.Count);
            if (opens)
                Assert.Equal(6, Assert.IsType<JournalPageScreen>(host.Pushed[0]).Entry.Number);
            reader?.Dispose();
        }
    }

    // ---- The page ---------------------------------------------------------------------------------------------------

    private static IReadOnlyList<PagePlacement> Placed(JournalPageScreen screen, int w, int h)
    {
        IReadOnlyList<PagePlacement> placed = [];
        Assert.True(SpinWait.SpinUntil(() => (placed = screen.Place(w, h)).Count > 0 && screen.Message is null, 30_000));
        return placed;
    }

    [Fact]
    public void The_page_fits_the_width_scrolls_within_the_entry_and_steps_its_size()
    {
        using var reader = Reader(Pdf("mine.pdf", ["Journal Entry 5"], ["Journal Entry 6"]));
        var host = new Host();
        var screen = new JournalPageScreen(Font(), host, reader, Named(5, 6).Entries, 0);
        var input = new ActionInput(InputBindings.Defaults());
        var p = Placed(screen, 600, 400)[0];               // 300 points wide in 600 pixels; two pages of 400 points
        Assert.Equal((0, 0, 600, 800), (p.X, p.Y, p.W, p.H));
        Press(screen, input, GameAction.MenuUp);
        Assert.Equal(0, screen.Scrolled.Y);
        for (int i = 0; i < 100; i++)
            Press(screen, input, GameAction.StepDownRight);
        Assert.Equal(400 + 6 + 400 - 200, screen.Scrolled.Y); // the end at the view's foot
        Press(screen, input, GameAction.Confirm);          // LARGE
        p = Placed(screen, 600, 400)[0];
        Assert.Equal(1200, p.W);
        Press(screen, input, GameAction.MenuRight);
        Assert.True(screen.Scrolled.X > 0);
        Press(screen, input, GameAction.Confirm);          // WHOLE: both pages in the view
        var all = Placed(screen, 600, 400);
        Assert.True(all[^1].Y + all[^1].H <= 400 && all[0].Y >= 0);
        Press(screen, input, GameAction.NextMember);
        Assert.Equal((6, 0f), (screen.Entry.Number, screen.Scrolled.Y));
        Press(screen, input, GameAction.NextMember);
        Assert.Equal(6, screen.Entry.Number);
        Press(screen, input, GameAction.Cancel);
        Assert.Equal(1, host.Pops);
    }

    [Fact]
    public void The_mouse_pages_by_the_view_s_halves_and_presses_the_words_below()
    {
        using var reader = Reader(Pdf("mine.pdf", ["Journal Entry 5"], ["Journal Entry 6"]));
        var screen = new JournalPageScreen(Font(), new Host(), reader, Named(5, 6).Entries, 0);
        Placed(screen, 600, 400);
        Assert.Null(screen.MapClick(new ScreenClick(160, 170, false)));
        Assert.True(screen.Scrolled.Y > 0);
        Assert.Null(screen.MapClick(new ScreenClick(160, 20, false)));
        Assert.Equal(0, screen.Scrolled.Y);
        Assert.Equal(GameAction.Cancel, screen.MapClick(new ScreenClick(160, 20, true)));
        Assert.Equal(GameAction.NextMember, screen.MapClick(new ScreenClick(10 * 8, 24 * 8 + 2, false)));
        Assert.Equal(GameAction.Confirm, screen.MapClick(new ScreenClick(18 * 8, 24 * 8 + 2, false)));
        Assert.Equal(GameAction.Cancel, screen.MapClick(new ScreenClick(24 * 8, 24 * 8 + 2, false)));
    }

    // ---- The options ------------------------------------------------------------------------------------------------

    [Fact]
    public void The_PDF_is_named_with_the_picker_kept_for_the_game_and_taken_back_with_AUTO()
    {
        string pdf = Pdf("mine.pdf", ["Journal Entry 5"]);
        File.WriteAllText(Path.Combine(_root, "notes.txt"), "");
        var settings = new ClientSettings { CurrentGame = "por" };
        settings.Entry("por").Folder = _root;
        Assert.True(settings.JournalPages);
        Assert.Equal(["JOURNAL PAGES", "JOURNAL PDF"], SettingToggle.JournalGroup(settings, () => { }).Select(t => t.Label));
        Assert.Single(SettingToggle.JournalGroup(new ClientSettings(), () => { })); // the main menu: no game
        int saved = 0;
        var row = SettingToggle.JournalPdf(settings, () => saved++);
        Assert.True(TextWrap.Lines(row.Explanation, OptionsScreen.DescWidth).Count <= OptionsScreen.DescLines);
        Assert.Equal("JOURNAL PDF: AUTO", row.Row);
        FolderPickerScreen Picker(Host h) => (FolderPickerScreen)row.Opens!(Font(), h);
        var host = new Host();
        var input = new ActionInput(InputBindings.Defaults());
        var picker = Picker(host);
        picker.Draw(new IndexedFrame(320, 200), input);
        Press(picker, input, GameAction.MenuUp);           // from the first row round to the last: the PDF
        Press(picker, input, GameAction.Confirm);
        Assert.Equal((1, 1, pdf), (host.Pops, saved, settings.Games["por"].JournalPdf));
        Assert.Equal("JOURNAL PDF: MINE.PDF", row.Row);
    }

    [Fact]
    public void The_file_browser_lists_only_the_wanted_files()
    {
        Pdf("b.PDF", ["x"]);
        Pdf("A.pdf", ["x"]);
        File.WriteAllText(Path.Combine(_root, "notes.txt"), "");
        Assert.Equal(["A.pdf", "b.PDF"], new FolderBrowser(_root, ".pdf").Files);
        Assert.Empty(new FolderBrowser(_root).Files);
    }
}
