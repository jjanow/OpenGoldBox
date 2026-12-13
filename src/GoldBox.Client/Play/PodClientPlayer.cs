using GoldBox.Data.Pod;

namespace GoldBox.Client.Play;

/// <summary>
/// The player's side of the PoD game host (<see cref="IPodPlayer"/>, docs/re/pod-explore.md section 5): runs on the game
/// logic thread and parks on <see cref="ScriptRunner"/> requests (menus, keys, text, pauses) that
/// <see cref="Screens.PodExploreScreen"/> shows and answers. The text window's lines are kept here for the screen.
/// </summary>
public sealed class PodClientPlayer(ScriptRunner runner, IReadOnlyDictionary<string, string>? texts) : IPodPlayer
{
    /// <summary>The text window's width in columns and height in rows (PoR's window rows 17–22, columns 1–38; PoD's own
    /// window not read yet [?]).</summary>
    public const int Columns = 38, Rows = 6;

    private readonly object _gate = new();
    private readonly List<string> _lines = [];
    private string _current = "";

    /// <summary>The text window's lines now (the last <see cref="Rows"/>), for drawing on the UI thread.</summary>
    public IReadOnlyList<string> Lines
    {
        get
        {
            lock (_gate)
            {
                var all = _current.Length > 0 ? [.. _lines, _current] : _lines.ToList();
                return all.Skip(Math.Max(0, all.Count - Rows)).ToList();
            }
        }
    }

    /// <summary>The refusals shown, in order ("FIGHT", "SHOP", …): the smoke test's record.</summary>
    public List<string> Refusals { get; } = [];

    /// <summary>
    /// Lane B2's text window (PoD <c>root:4c88</c>, <see cref="Core.Explore.PodText"/>) on a 320 × 200 frame with the font
    /// <c>8X8D0</c> block 201, when the game folder is known (<see cref="UseText"/>): PRINT / PRINTCLR draw there in the
    /// colour of global byte 0x38 (<see cref="TextColour"/>), the screen shows its rows 17–22. Null: the line list below.
    /// </summary>
    public GoldBox.Core.Explore.IndexedFrame? TextFrame { get; private set; }

    private GoldBox.Core.Explore.PodText? _text;

    /// <summary>PRINT's colour source: global byte 0x38 (<see cref="Core.Explore.PodText.PrintColour"/>).</summary>
    public Func<byte> TextColour { get; set; } = () => 0;

    /// <summary>Draws the text window with PoD's own font (lane B2's <see cref="Core.Explore.PodText"/>).</summary>
    public void UseText(byte[] font)
    {
        TextFrame = new GoldBox.Core.Explore.IndexedFrame(320, 200);
        _text = new GoldBox.Core.Explore.PodText(new GoldBox.Core.Explore.PodTextScreen(TextFrame, font));
    }

    public void Print(string text, bool clearFirst)
    {
        lock (_gate)
        {
            if (_text is { } t)
            {
                if (clearFirst)
                {
                    t.Column = GoldBox.Core.Explore.PodText.Left;
                    t.Row = GoldBox.Core.Explore.PodText.Top;
                }
                t.Print(GoldBox.Core.Explore.PodText.Left, GoldBox.Core.Explore.PodText.Top, GoldBox.Core.Explore.PodText.Right,
                    GoldBox.Core.Explore.PodText.Bottom, GoldBox.Core.Explore.PodText.PrintColour(TextColour()), 0, clearFirst, text);
            }
            if (clearFirst)
            {
                _lines.Clear();
                _current = "";
            }
            foreach (var word in text.Split(' '))
            {
                if (word.Length == 0)
                    continue;
                if (_current.Length > 0 && _current.Length + 1 + word.Length > Columns)
                {
                    _lines.Add(_current);
                    _current = "";
                }
                _current = _current.Length == 0 ? word : _current + " " + word;
            }
        }
    }

    public void PrintReturn()
    {
        lock (_gate)
        {
            _lines.Add(_current);
            _current = "";
        }
    }

    public void ClearText()
    {
        lock (_gate)
        {
            if (TextFrame is { } f)
            {
                f.FillRect(8 * GoldBox.Core.Explore.PodText.Left, 8 * GoldBox.Core.Explore.PodText.Top, 8 * 38, 8 * 6, 0);
                _text!.Column = GoldBox.Core.Explore.PodText.Left;
                _text.Row = GoldBox.Core.Explore.PodText.Top;
            }
            _lines.Clear();
            _current = "";
        }
    }

    public void Pause(int milliseconds) => runner.Ask(new DelayRequest(TimeSpan.FromMilliseconds(milliseconds)));

    private IReadOnlyList<GoldBox.Core.Game.PodCharacterPage.Draw> _page = [];

    /// <summary>The full-screen page shown now (PoD's character page; empty: none), for drawing on the UI thread.</summary>
    public IReadOnlyList<GoldBox.Core.Game.PodCharacterPage.Draw> PageDraws
    {
        get
        {
            lock (_gate)
                return _page;
        }
    }

    public void Page(IReadOnlyList<GoldBox.Core.Game.PodCharacterPage.Draw> draws)
    {
        lock (_gate)
            _page = draws.ToList();
    }

    private int _lit = -1;

    /// <summary>DS:AAE5 as the program set it for the next menu or list (<see cref="IPodPlayer.SetMenuLit"/>).</summary>
    public void SetMenuLit(byte lit) => Interlocked.Exchange(ref _lit, lit);

    private int _lastLit = -1;

    /// <summary>The lit entry when the last menu answered (set by the screen before it answers).</summary>
    public void MenuAnswered(byte lit) => Interlocked.Exchange(ref _lastLit, lit);

    public byte? LastMenuLit() => Volatile.Read(ref _lastLit) is var v and >= 0 ? (byte)v : null;

    /// <summary>The lit entry set for the menu now shown (once), or null.</summary>
    public byte? TakeMenuLit() => Interlocked.Exchange(ref _lit, -1) is var v and >= 0 ? (byte)v : null;

    public (int Answer, bool Extended) KeyMenu(string? prompt, IReadOnlyList<string> words) =>
        words.Count == 0 ? (0x1B, true)
            : runner.Ask(new PodKeyMenuRequest(prompt, words)) is ValueTuple<int, bool> a ? a : (0x1B, true);

    public (byte Ascii, byte Scan) ReadKey() =>
        runner.Ask(new PodRawKeyRequest()) is ValueTuple<byte, byte> k ? k : ((byte)0x1B, (byte)0);

    public ushort Menu(string? prompt, IReadOnlyList<string> items, bool vertical)
    {
        if (items.Count == 0)
            return 0;
        var answer = runner.Ask(new ChoiceRequest(prompt, items, vertical));
        return answer is int i && i >= 0 && i < items.Count ? (ushort)i : (ushort)0;
    }

    public int InputNumber() =>
        runner.Ask(new TextRequest("", Numeric: true, MaxLength: 5)) is string s && int.TryParse(s, out int n) ? n : 0;

    public string InputString() => runner.Ask(new TextRequest("", Numeric: false, MaxLength: 40)) as string ?? "";

    public void WaitKey() => runner.Ask(new KeyRequest(texts?.GetValueOrDefault("Msg.PressAnyKey")?.Trim()));

    public int? PickMember(string prompt) => null; // the member pick of WHO: not read for PoD yet [?]; the current member stays

    /// <summary>A VACE animation shown by the explore screen until it ends (<see cref="Screens.PodVaceRequest"/>).</summary>
    public void Animation(string id) => runner.Ask(new Screens.PodVaceRequest(id));

    /// <summary>The introduction's pages shown by the explore screen (<see cref="Screens.PodIntroRequest"/>).</summary>
    public void Introduction(GoldBox.Core.Game.PodIntro intro) => runner.Ask(new Screens.PodIntroRequest(intro));

    public void Refused(string what)
    {
        Refusals.Add(what);
        Console.Error.WriteLine(ClientGame.NotRead(ClientGameKind.Pod, what.ToLowerInvariant()));
        runner.Ask(new KeyRequest(ClientGame.RefusalLine(what)));
    }
}
