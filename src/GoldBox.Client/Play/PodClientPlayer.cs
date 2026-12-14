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

    public void Print(string text, bool clearFirst) => Print(text, clearFirst, null);

    /// <summary>The text window's print <c>root:4c88</c> in a colour of the caller's (<see cref="IPodPlayer.PrintIn"/>).</summary>
    public void PrintIn(string text, bool clearFirst, byte colour) => Print(text, clearFirst, colour);

    private void Print(string text, bool clearFirst, byte? colour)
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
                    GoldBox.Core.Explore.PodText.Bottom, colour ?? GoldBox.Core.Explore.PodText.PrintColour(TextColour()), 0, clearFirst, text);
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

    /// <summary>A print at a place of the text window (<see cref="IPodPlayer.PrintAt"/>): the cursor set to
    /// (<paramref name="column"/>, <paramref name="row"/>), then the window's print in <paramref name="colour"/>.</summary>
    public void PrintAt(int column, int row, string text, byte colour)
    {
        lock (_gate)
        {
            if (_text is { } t)
            {
                t.Column = (byte)column;
                t.Row = (byte)row;
            }
            if (_current.Length > 0)
            {
                _lines.Add(_current);
                _current = "";
            }
        }
        Print(text, false, colour);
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

    private PodListWindowSpec? _listWindow;

    /// <summary>The next vertical list's window and word (<see cref="IPodPlayer.SetListWindow"/>).</summary>
    public void SetListWindow(PodListWindowSpec spec)
    {
        lock (_gate)
            _listWindow = spec;
    }

    /// <summary>The window set for the list now shown (once), or null (the text window and "Select").</summary>
    public PodListWindowSpec? TakeListWindow()
    {
        lock (_gate)
        {
            var w = _listWindow;
            _listWindow = null;
            return w;
        }
    }

    private int _picture = -1;

    /// <summary>The picture in the view window (<see cref="IPodPlayer.ViewPicture"/>).</summary>
    public void ViewPicture(int? block, bool script = false)
    {
        Interlocked.Exchange(ref _picture, block ?? -1);
        Volatile.Write(ref _scriptPicture, script && block is not null);
    }

    private bool _scriptPicture;

    /// <summary>The picture now up was put there by ECL PICTURE (it goes when the program's flag DS:C584 does).</summary>
    public bool ScriptPicture => Volatile.Read(ref _scriptPicture);

    /// <summary>The PIC block shown in the view window now, or null (the 3D view).</summary>
    public int? Picture => Volatile.Read(ref _picture) is var v and >= 0 ? v : null;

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

    public (int Answer, bool Extended) MemberKeyMenu(string? prompt, IReadOnlyList<string> words) =>
        words.Count == 0 ? (0x1B, true)
            : runner.Ask(new PodKeyMenuRequest(prompt, words, true)) is ValueTuple<int, bool> a ? a : (0x1B, true);

    /// <summary>The game's party (for the member pick), set once the game exists.</summary>
    public Func<GoldBox.Core.Ecl.EclParty?>? Party { get; set; }

    private int _pickLit = -1;

    /// <summary>The member the pick (<see cref="PickMember"/>) has lit now, or null: the party list lights it.</summary>
    public int? PickLit => Volatile.Read(ref _pickLit) is var v and >= 0 ? v : null;

    /// <summary>
    /// The member pick PoD <c>tpov_00ec:3497</c>(prompt, …) (not read [?]: SotSB's <c>tpov_0151:36a2</c>, of which the
    /// ledger has it a variant, stands in): the prompt and Select / Exit on the bottom row, the pick lit in the party
    /// list from the current member; Up / Down (and the Client's member keys, Home / End and the pad's triggers) move it,
    /// wrapping; Select (Return, the pad's A) answers it, Exit or Escape nobody; a click on a name picks that member.
    /// </summary>
    public int? PickMember(string prompt)
    {
        if (Party?.Invoke() is not { } party || party.Members.Count == 0)
            return null;
        int n = party.Members.Count;
        int pick = Math.Clamp(party.CurrentIndex, 0, n - 1);
        var words = (texts?.GetValueOrDefault("Pick.SelectExit") ?? "Select Exit").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length != 2)
            words = ["Select", "Exit"];
        try
        {
            while (true)
            {
                Volatile.Write(ref _pickLit, pick);
                var (a, ext) = MemberKeyMenu(prompt.TrimEnd() + " ", words);
                if (!ext)
                    return a == 0 ? pick : null;
                if (a >= GoldBox.Core.Explore.PodMemberKeys.Click)
                    return a - GoldBox.Core.Explore.PodMemberKeys.Click < n ? a - GoldBox.Core.Explore.PodMemberKeys.Click : null;
                if (a == 0x48)
                    pick = (pick + n - 1) % n;
                else if (a == 0x50)
                    pick = (pick + 1) % n;
                else if (a == 0x1B)
                    return null;
            }
        }
        finally
        {
            Volatile.Write(ref _pickLit, -1);
        }
    }

    public (byte Ascii, byte Scan) ReadKey() =>
        runner.Ask(new PodRawKeyRequest()) is ValueTuple<byte, byte> k ? k : ((byte)0x1B, (byte)0);

    public ushort Menu(string? prompt, IReadOnlyList<string> items, bool vertical)
    {
        if (items.Count == 0)
            return 0;
        // Escape: PoD's menu routine answers it as the extended 0x1B, which the callers of a word line ending in Exit take
        // as Exit (the camp, Alter, Speed, the View page with DS:AAE6 set; the others not read [?]); the word line has no
        // way to hand an extended key back, so Escape (and the pad's B) answers the Exit word (s185 lane H: before, Escape
        // and B did nothing on these menus)
        int? cancel = !vertical && items[^1].Trim().Equals("Exit", StringComparison.OrdinalIgnoreCase) ? items.Count - 1 : null;
        var answer = runner.Ask(new ChoiceRequest(prompt, items, vertical, cancel));
        return answer is int i && i >= 0 && i < items.Count ? (ushort)i : (ushort)0;
    }

    public int InputNumber() =>
        runner.Ask(new TextRequest("", Numeric: true, MaxLength: 5)) is string s && int.TryParse(s, out int n) ? n : 0;

    public string InputString() => runner.Ask(new TextRequest("", Numeric: false, MaxLength: 40)) as string ?? "";

    public void WaitKey() => runner.Ask(new KeyRequest(texts?.GetValueOrDefault("Msg.PressAnyKey")?.Trim()));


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
