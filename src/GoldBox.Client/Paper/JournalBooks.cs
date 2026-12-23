using System.Text.Json;
using GoldBox.Client.Play;

namespace GoldBox.Client.Paper;

/// <summary>A piece of a PDF page: the page (from 1) and a rectangle in points from the page's top left.</summary>
public readonly record struct PagePiece(int Page, int X0, int Y0, int X1, int Y1)
{
    public int Width => X1 - X0;
    public int Height => Y1 - Y0;
}

/// <summary>
/// A journal PDF whose entries' places are known: the game's id, the pages' sizes in points (what it is recognised by),
/// and each item's pieces in reading order (an entry runs over columns and pages).
/// </summary>
public sealed record JournalBook(string Name, string Game, IReadOnlyList<(float W, float H)> Pages,
    IReadOnlyDictionary<(JournalKind Kind, int Number), IReadOnlyList<PagePiece>> Items)
{
    /// <summary>
    /// The PDF with these page sizes is this one. A scan's pages all differ by a little, so their number and sizes name
    /// it; unlike a hash of the file that still holds after a program saved it anew (its properties, a bookmark).
    /// </summary>
    public bool Matches(IReadOnlyList<(float W, float H)> pages) => pages.Count == Pages.Count
        && pages.Zip(Pages).All(p => Math.Abs(p.First.W - p.Second.W) < 0.6f && Math.Abs(p.First.H - p.Second.H) < 0.6f);
}

/// <summary>
/// The known journal PDFs (JournalPages.json, built by tools/scripts/journal_pages.py): numbers only, no journal text.
/// </summary>
public static class JournalBooks
{
    private static readonly Lazy<IReadOnlyList<JournalBook>> Table = new(Read);

    public static IReadOnlyList<JournalBook> All => Table.Value;

    public static JournalBook? Match(IReadOnlyList<(float W, float H)> pages) => All.FirstOrDefault(b => b.Matches(pages));

    private static List<JournalBook> Read()
    {
        using var s = typeof(JournalBooks).Assembly.GetManifestResourceStream("JournalPages.json")
            ?? throw new InvalidOperationException("JournalPages.json is not in the build");
        using var doc = JsonDocument.Parse(s);
        var books = new List<JournalBook>();
        foreach (var b in doc.RootElement.EnumerateObject())
        {
            var items = new Dictionary<(JournalKind, int), IReadOnlyList<PagePiece>>();
            foreach (var kind in b.Value.GetProperty("items").EnumerateObject())
                foreach (var n in kind.Value.EnumerateObject())
                    items[(Kind(kind.Name), int.Parse(n.Name, System.Globalization.CultureInfo.InvariantCulture))] =
                        [.. n.Value.EnumerateArray().Select(p => new PagePiece(p[0].GetInt32(), p[1].GetInt32(), p[2].GetInt32(), p[3].GetInt32(), p[4].GetInt32()))];
            books.Add(new JournalBook(b.Name, b.Value.GetProperty("game").GetString()!,
                [.. b.Value.GetProperty("pages").EnumerateArray().Select(p => (p[0].GetSingle(), p[1].GetSingle()))], items));
        }
        return books;
    }

    private static JournalKind Kind(string word) => word switch
    {
        "tale" => JournalKind.TavernTale,
        "proclamation" => JournalKind.Proclamation,
        _ => JournalKind.Entry,
    };
}
