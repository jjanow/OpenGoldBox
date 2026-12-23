using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using GoldBox.Client.Play;

namespace GoldBox.Client.Paper;

/// <summary>A PDF the reader cannot use; the message is for the screen (plain words, upper case, 37 characters at most: one row of the list).</summary>
public sealed class JournalPdfException(string message, Exception? inner = null) : Exception(message, inner)
{
    /// <summary>PDFium itself does not load, so no PDF can be read.</summary>
    public bool NoReader { get; init; }
}

/// <summary>A rendered piece: RGBA bytes, 4 to a pixel.</summary>
public sealed record PagePicture(int Width, int Height, byte[] Rgba);

/// <summary>
/// The player's journal PDF, held open: where an item is printed (the table of a known PDF, <see cref="JournalBooks"/>;
/// for any other the PDF's text layer, <see cref="Search"/>) and pictures of page pieces. Safe from any thread; the calls
/// take turns (<see cref="Pdfium.Lock"/>), so the game calls it off its main loop only.
/// </summary>
public sealed partial class JournalPdf : IDisposable
{
    /// <summary>The largest file read (the known ones are 12 to 24 MB).</summary>
    public const long MaxBytes = 400L << 20;

    private GCHandle _bytes;
    private nint _doc;
    private readonly Lazy<Dictionary<(JournalKind, int), IReadOnlyList<PagePiece>>> _searched;

    /// <summary>The longest side of a picture in pixels: every graphics card takes a texture of this size.</summary>
    internal const int MaxSide = 4096;

    public string Path { get; }

    /// <summary>The known PDF this is, or null.</summary>
    public JournalBook? Book { get; }

    /// <summary>The pages' sizes in points.</summary>
    public IReadOnlyList<(float W, float H)> Pages { get; }

    /// <summary>Opens <paramref name="path"/>; throws <see cref="JournalPdfException"/> when it cannot be used.</summary>
    public JournalPdf(string path)
    {
        Path = path;
        byte[] data;
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists)
                throw new JournalPdfException("THE PDF IS NOT THERE ANY MORE.");
            if (info.Length > MaxBytes)
                throw new JournalPdfException("THE PDF IS TOO LARGE.");
            data = File.ReadAllBytes(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException or NotSupportedException)
        {
            throw new JournalPdfException("THE PDF CANNOT BE READ.", e);
        }
        lock (Pdfium.Lock)
        {
            try
            {
                Pdfium.Start();
            }
            catch (Exception e) when (e is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
            {
                throw new JournalPdfException("THE PDF READER DOES NOT RUN HERE.", e) { NoReader = true };
            }
            _bytes = GCHandle.Alloc(data, GCHandleType.Pinned); // PDFium reads from it while the document is open
            _doc = Pdfium.FPDF_LoadMemDocument64(_bytes.AddrOfPinnedObject(), (nuint)data.Length, 0);
            if (_doc == 0)
            {
                int error = (int)Pdfium.FPDF_GetLastError().Value;
                _bytes.Free();
                throw new JournalPdfException(error is Pdfium.ErrorPassword or Pdfium.ErrorSecurity
                    ? "THE PDF IS LOCKED WITH A PASSWORD." : "THE FILE CANNOT BE READ AS A PDF.");
            }
            var pages = new (float, float)[Pdfium.FPDF_GetPageCount(_doc)];
            for (int i = 0; i < pages.Length; i++)
                pages[i] = Pdfium.FPDF_GetPageSizeByIndexF(_doc, i, out var s) != 0 ? (s.Width, s.Height) : (0, 0);
            Pages = pages;
        }
        Book = JournalBooks.Match(Pages);
        _searched = new(Search);
    }

    /// <summary>Searches an unknown PDF now, off the main loop: it reads every page. After it <see cref="Find"/> only looks up.</summary>
    public void Prepare()
    {
        if (Book is null)
            _ = _searched.Value;
    }

    /// <summary>Where the item is printed, in reading order, or null when it is not found.</summary>
    public IReadOnlyList<PagePiece>? Find(JournalKind kind, int number)
    {
        var items = Book?.Items ?? _searched.Value;
        return items.TryGetValue((kind, number), out var pieces) && pieces.Count > 0 ? pieces : null;
    }

    [GeneratedRegex(@"^\W*(?:.{0,3}JOURNAL\s+)?ENTRY\s+(\d{1,3})\W*$|^\W*(TAVERN\s+)TALE\s+(\d{1,3})\W*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Heading();

    /// <summary>
    /// An unknown PDF: the lines of its text layer that are an item's heading and nothing else. The columns are not
    /// known, so an item is its whole page and the next one (it may run on).
    /// </summary>
    private Dictionary<(JournalKind, int), IReadOnlyList<PagePiece>> Search()
    {
        var found = new Dictionary<(JournalKind, int), IReadOnlyList<PagePiece>>();
        for (int page = 1; page <= Pages.Count; page++)
            foreach (var line in Text(page).Split('\n', '\r'))
                if (Heading().Match(line) is { Success: true } m)
                {
                    bool tale = m.Groups[2].Success;
                    int number = int.Parse(m.Groups[tale ? 3 : 1].Value, CultureInfo.InvariantCulture);
                    found.TryAdd((tale ? JournalKind.TavernTale : JournalKind.Entry, number),
                        page < Pages.Count ? [Whole(page), Whole(page + 1)] : [Whole(page)]);
                }
        return found;
    }

    private PagePiece Whole(int page) => new(page, 0, 0, (int)Pages[page - 1].W, (int)Pages[page - 1].H);

    /// <summary>A page's text layer.</summary>
    private string Text(int page)
    {
        lock (Pdfium.Lock)
        {
            if (_doc == 0)
                return "";
            nint p = Pdfium.FPDF_LoadPage(_doc, page - 1);
            if (p == 0)
                return "";
            nint t = Pdfium.FPDFText_LoadPage(p);
            var sb = new StringBuilder();
            if (t != 0)
            {
                int n = Pdfium.FPDFText_CountChars(t);
                for (int i = 0; i < n; i++)
                    if (Pdfium.FPDFText_GetUnicode(t, i) is > 0 and < 0xFFFE and var c)
                        sb.Append((char)c);
                Pdfium.FPDFText_ClosePage(t);
            }
            Pdfium.FPDF_ClosePage(p);
            return sb.ToString();
        }
    }

    /// <summary>The piece as a picture at <paramref name="scale"/> pixels to the point; null once closed, or when the
    /// page cannot be drawn. A piece larger than <see cref="MaxSide"/> gets a smaller scale (it is stretched when shown).</summary>
    public PagePicture? Render(PagePiece piece, float scale)
    {
        scale = Math.Min(scale, (float)MaxSide / Math.Max(1, Math.Max(piece.Width, piece.Height)));
        int w = Math.Clamp((int)(piece.Width * scale), 1, MaxSide), h = Math.Clamp((int)(piece.Height * scale), 1, MaxSide);
        byte[] rgba;
        lock (Pdfium.Lock)
        {
            if (_doc == 0 || piece.Page < 1 || piece.Page > Pages.Count)
                return null;
            nint page = Pdfium.FPDF_LoadPage(_doc, piece.Page - 1);
            if (page == 0)
                return null;
            rgba = new byte[w * h * 4];
            Array.Fill(rgba, (byte)255);
            var pin = GCHandle.Alloc(rgba, GCHandleType.Pinned);
            try
            {
                nint bitmap = Pdfium.FPDFBitmap_CreateEx(w, h, Pdfium.BitmapBgrx, pin.AddrOfPinnedObject(), w * 4);
                if (bitmap == 0)
                    return null;
                var (pw, ph) = Pages[piece.Page - 1];
                // The whole page at this scale, placed so the piece's corner is the bitmap's; PDFium clips the rest.
                Pdfium.FPDF_RenderPageBitmap(bitmap, page, (int)(-piece.X0 * scale), (int)(-piece.Y0 * scale),
                    (int)(pw * scale), (int)(ph * scale), 0, Pdfium.ReverseByteOrder);
                Pdfium.FPDFBitmap_Destroy(bitmap);
            }
            finally
            {
                pin.Free();
                Pdfium.FPDF_ClosePage(page);
            }
        }
        for (int i = 3; i < rgba.Length; i += 4)
            rgba[i] = 255; // the unused byte
        return new PagePicture(w, h, rgba);
    }

    public void Dispose()
    {
        lock (Pdfium.Lock)
        {
            if (_doc == 0)
                return;
            Pdfium.FPDF_CloseDocument(_doc);
            _doc = 0;
            _bytes.Free();
        }
    }
}
