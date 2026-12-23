using GoldBox.Client.Play;

namespace GoldBox.Client.Paper;

/// <summary>
/// The journal entry from the player's own PDF (option JOURNAL PAGES, docs/journal.md "The entry from the PDF"): finds
/// and opens the running game's PDF and renders pieces of its pages, all on background tasks; the screens ask each
/// frame and draw what is there. The PDF is the one named on the OPTIONS page (JOURNAL PDF), else a journal found with
/// the game's files (<see cref="Discover"/>).
/// </summary>
public sealed class JournalReader : IDisposable
{
    private readonly ClientSettings _settings;
    private readonly string _game;
    private readonly string? _folder;
    private readonly Lock _lock = new();
    private JournalPdf? _pdf;
    private string? _problem;
    private bool _opening, _disposed;
    private (bool Asked, string? Path) _opened;
    private readonly Dictionary<(PagePiece Piece, float Scale), PagePicture?> _pictures = [];
    /// <summary>When a frame last asked for each picture, rendered or not.</summary>
    private readonly Dictionary<(PagePiece Piece, float Scale), long> _asked = [];
    private bool _rendering, _noReader;

    /// <param name="game">The running game's id (<see cref="Data.Games.GameProfile.Id"/>).</param>
    /// <param name="folder">The game's folder, to look for a journal in; null: none.</param>
    public JournalReader(ClientSettings settings, string game, string? folder) => (_settings, _game, _folder) = (settings, game, folder);

    /// <summary>The option is on.</summary>
    public bool On => _settings.JournalPages;

    /// <summary>The player named a PDF for this game on the OPTIONS page.</summary>
    public bool Named => NamedPath is not null;

    private string? NamedPath => _settings.Games.TryGetValue(_game, out var e) && e.JournalPdf is { Length: > 0 } p ? p : null;

    /// <summary>No PDF can be read on this system (PDFium does not load): worth saying without a PDF named too.</summary>
    public bool NoReader
    {
        get
        {
            lock (_lock)
                return _noReader;
        }
    }

    /// <summary>The PDF is being looked for or opened.</summary>
    public bool Opening
    {
        get
        {
            Open();
            lock (_lock)
                return _opening;
        }
    }

    /// <summary>Why no entry can be shown (plain words, upper case), or null while opening and once a PDF is open.</summary>
    public string? Problem
    {
        get
        {
            Open();
            lock (_lock)
                return _opening || _pdf is not null ? null : _problem;
        }
    }

    /// <summary>A PDF is open (the option on), so an entry the game names is offered.</summary>
    public bool Ready
    {
        get
        {
            if (!On)
                return false;
            Open();
            lock (_lock)
                return !_opening && _pdf is not null;
        }
    }

    /// <summary>Starts opening the PDF when that was not done yet for the file named now.</summary>
    public void Open()
    {
        string? named = NamedPath;
        lock (_lock)
        {
            if (_disposed || _opening || (_opened.Asked && string.Equals(_opened.Path, named, StringComparison.Ordinal)))
                return;
            _opening = true;
            _opened = (true, named);
        }
        Task.Run(() =>
        {
            JournalPdf? pdf = null;
            string? problem = null;
            bool noReader = false;
            try
            {
                pdf = named is not null ? new JournalPdf(named) : Discover(_folder, _game);
                if (pdf is null)
                    problem = "NO JOURNAL PDF YET. NAME YOURS ON THE OPTIONS PAGE: JOURNAL PDF.";
                else if (pdf.Book is { } b && b.Game != _game)
                {
                    pdf.Dispose();
                    pdf = null;
                    problem = "THIS PDF IS ANOTHER GAME'S JOURNAL.";
                }
                pdf?.Prepare(); // here, so the screens' Find only looks up
            }
            catch (JournalPdfException e)
            {
                problem = e.Message;
                noReader = e.NoReader;
                Console.Error.WriteLine($"journal PDF {named}: {e.Message}");
            }
            catch (Exception e)
            {
                pdf?.Dispose();
                pdf = null;
                problem = "THE PDF CANNOT BE READ.";
                Console.Error.WriteLine($"journal PDF {named}: {e}");
            }
            JournalPdf? old;
            lock (_lock)
            {
                (old, _pdf) = (_pdf, _disposed ? null : pdf);
                (_problem, _noReader) = (problem, noReader);
                _pictures.Clear();
                _asked.Clear();
                _opening = false;
                if (_disposed)
                    old = pdf;
            }
            old?.Dispose(); // not under the lock: it waits for a page being rendered
        });
    }

    /// <summary>Waits until the PDF is open or refused (tests).</summary>
    internal void Wait() => SpinWait.SpinUntil(() => !Opening, 60_000);

    /// <summary>Where the item is printed, or null (not in this PDF, or no PDF open).</summary>
    public IReadOnlyList<PagePiece>? Find(JournalKind kind, int number)
    {
        JournalPdf? pdf;
        lock (_lock)
            pdf = _pdf;
        return pdf?.Find(kind, number);
    }

    /// <summary>The pictures' bytes kept; beyond it those not asked for longest go.</summary>
    private const long MaxBytes = 160L << 20;

    /// <summary>A picture no frame has asked for in this time (the window was resized, the entry left) is not rendered any more.</summary>
    private const int StaleMs = 500;

    /// <summary>
    /// The piece at <paramref name="scale"/> pixels to the point when it is rendered; else null, and it is being rendered
    /// (ask again each frame). <paramref name="failed"/>: it cannot be drawn.
    /// </summary>
    public PagePicture? Picture(PagePiece piece, float scale, out bool failed)
    {
        failed = false;
        lock (_lock)
        {
            if (_pictures.TryGetValue((piece, scale), out var done))
            {
                _asked[(piece, scale)] = Environment.TickCount64;
                failed = done is null;
                return done;
            }
            if (_pdf is null)
                return null;
            _asked[(piece, scale)] = Environment.TickCount64;
            if (_rendering)
                return null;
            _rendering = true;
        }
        Task.Run(RenderAsked);
        return null;
    }

    private void RenderAsked()
    {
        try
        {
            RenderLoop();
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"journal pages: {e}");
            lock (_lock)
                _rendering = false; // the next frame starts it again
        }
    }

    /// <summary>The one render task: what was asked for last first, until nothing asked for lately is left.</summary>
    private void RenderLoop()
    {
        while (true)
        {
            (PagePiece Piece, float Scale) next;
            JournalPdf pdf;
            lock (_lock)
            {
                long now = Environment.TickCount64;
                foreach (var old in _asked.Where(a => !_pictures.ContainsKey(a.Key) && now - a.Value > StaleMs).Select(a => a.Key).ToList())
                    _asked.Remove(old);
                var open = _asked.Where(a => !_pictures.ContainsKey(a.Key)).ToList();
                if (_pdf is null || open.Count == 0)
                {
                    _rendering = false;
                    return;
                }
                next = open.MaxBy(a => a.Value).Key;
                pdf = _pdf;
            }
            PagePicture? picture = null;
            try
            {
                picture = pdf.Render(next.Piece, next.Scale);
            }
            catch (Exception e)
            {
                Console.Error.WriteLine($"journal page {next.Piece.Page}: {e.Message}");
            }
            lock (_lock)
            {
                if (_pdf != pdf)
                    continue;
                _pictures[next] = picture;
                while (_pictures.Values.Sum(p => (long)(p?.Rgba.Length ?? 0)) > MaxBytes
                    && _pictures.Keys.Where(k => k != next).ToList() is { Count: > 0 } others)
                {
                    var oldest = others.MinBy(k => _asked.GetValueOrDefault(k));
                    _pictures.Remove(oldest);
                    _asked.Remove(oldest);
                }
            }
        }
    }

    /// <summary>The most PDFs looked into beside the game (each is opened to see its pages).</summary>
    private const int MaxCandidates = 40;

    /// <summary>The sizes looked into (the known ones are 12 to 24 MB; room for one saved anew by another program).</summary>
    private const long LeastBytes = 2L << 20, MostBytes = 64L << 20;

    /// <summary>
    /// A known journal of <paramref name="game"/> among the PDFs in the game's folder, the folders in it and the folder
    /// it is in; null: none. Only known ones: another PDF there may be anything.
    /// </summary>
    public static JournalPdf? Discover(string? folder, string game)
    {
        if (string.IsNullOrEmpty(folder))
            return null;
        foreach (var file in Candidates(folder).Take(MaxCandidates))
        {
            JournalPdf? pdf = null;
            try
            {
                pdf = new JournalPdf(file);
                if (pdf.Book?.Game == game)
                    return pdf;
            }
            catch (JournalPdfException e) when (!e.NoReader)
            {
            }
            pdf?.Dispose();
        }
        return null;
    }

    private static IEnumerable<string> Candidates(string folder)
    {
        static IEnumerable<string> List(Func<IEnumerable<string>> of)
        {
            try
            {
                return [.. of().OrderBy(f => f, StringComparer.OrdinalIgnoreCase)];
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException)
            {
                return [];
            }
        }
        static IEnumerable<string> Pdfs(string dir) =>
            List(() => new DirectoryInfo(dir).EnumerateFiles()
                .Where(f => f.Name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) && Length(f) is >= LeastBytes and <= MostBytes)
                .Select(f => f.FullName));
        // A link's own length is not its file's.
        static long Length(FileInfo f)
        {
            try
            {
                return f.LinkTarget is null ? f.Length : f.ResolveLinkTarget(true) is FileInfo { Exists: true } t ? t.Length : 0;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return 0; // a link in a circle, a file just gone: only that one is left out
            }
        }
        string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        var parent = Path.GetDirectoryName(full);
        return Pdfs(full).Concat(List(() => Directory.EnumerateDirectories(full)).SelectMany(Pdfs))
            .Concat(parent is null ? [] : Pdfs(parent));
    }

    public void Dispose()
    {
        JournalPdf? pdf;
        lock (_lock)
        {
            _disposed = true;
            (pdf, _pdf) = (_pdf, null);
        }
        pdf?.Dispose();
    }
}
