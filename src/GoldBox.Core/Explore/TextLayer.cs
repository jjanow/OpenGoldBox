namespace GoldBox.Core.Explore;

/// <summary>
/// One 8×8 text cell drawn by <see cref="TextFont.Draw"/>: the character it stands for, its colour and the frame's pixels
/// under it (<see cref="TextLayer"/>).
/// </summary>
public sealed class TextCell
{
    /// <summary>Frame pixel of the cell's top left corner.</summary>
    public int X { get; internal set; }
    public int Y { get; internal set; }
    /// <summary>The character (the writer's lower case kept).</summary>
    public char Char { get; internal set; }
    /// <summary>Its palette index.</summary>
    public byte Colour { get; internal set; }
    /// <summary>The draw that made it, and the character's place in that draw's text.</summary>
    public int Call { get; internal set; }
    public int Index { get; internal set; }
    /// <summary>The draw's text ends at its last cell (a right-aligned number): keep that edge.</summary>
    public bool Right { get; internal set; }
    /// <summary>Drawn on a ground colour of its own (a lit bar).</summary>
    public bool Ground { get; internal set; }
    /// <summary>It has a dark shadow (text over a picture).</summary>
    public bool Shadow { get; internal set; }
    /// <summary>Leave the capitals as they are (a German text: its nouns can't be told).</summary>
    public bool KeepCase { get; internal set; }
    /// <summary>The running text it belongs to, or null.</summary>
    public TextProse? Prose { get; internal set; }

    internal readonly byte[] Under = new byte[64];
    internal readonly byte[] Ink = new byte[8];

    internal TextCell Copy()
    {
        var c = new TextCell
        {
            X = X, Y = Y, Char = Char, Colour = Colour, Call = Call, Index = Index, Right = Right, Ground = Ground, Shadow = Shadow,
            KeepCase = KeepCase, Prose = Prose,
        };
        Under.CopyTo(c.Under, 0);
        Ink.CopyTo(c.Ink, 0);
        return c;
    }

    internal void Remap(Func<byte, byte> map)
    {
        Colour = map(Colour);
        for (int i = 0; i < Under.Length; i++)
            Under[i] = map(Under[i]);
    }

    /// <summary>Whether the frame still shows exactly what the draw left here.</summary>
    internal bool Intact(IndexedFrame f)
    {
        for (int r = 0; r < 8; r++)
        {
            int at = (Y + r) * f.Width + X;
            byte bits = Ink[r];
            for (int c = 0; c < 8; c++)
                if (f.Pixels[at + c] != ((bits & (0x80 >> c)) != 0 ? Colour : Under[r * 8 + c]))
                    return false;
        }
        return true;
    }
}

/// <summary>Rows of a frame kept to be put back later, pixels and text (<see cref="IndexedFrame.Keep"/>).</summary>
public sealed class FrameRows
{
    internal FrameRows(int width, int y, byte[] pixels, TextCell[] cells) => (Width, Y, Pixels, Cells) = (width, y, pixels, cells);

    internal int Width { get; }
    internal int Y { get; }
    internal byte[] Pixels { get; }
    internal TextCell[] Cells { get; private set; }

    internal void Remap(Func<byte, byte> map)
    {
        for (int i = 0; i < Pixels.Length; i++)
            Pixels[i] = map(Pixels[i]);
        foreach (var c in Cells)
            c.Remap(map);
    }

    /// <summary>The rows go black, without text.</summary>
    public void Blank()
    {
        Array.Clear(Pixels);
        Cells = [];
    }
}

/// <summary>Running text in a box of cells (a text window's): the clear letters wrap it anew to the box's width.</summary>
/// <param name="Left">The box's first column.</param>
/// <param name="Right">Its last column.</param>
/// <param name="MidSentence">It goes on with a sentence begun on the page before.</param>
/// <param name="Wrapped">Whether a row goes on with the line above it (the window's own break, not the writer's).</param>
/// <param name="Rest">What is still to be typed: it settles the line breaks and the capitals before it shows.</param>
public sealed record TextProse(int Left, int Right, bool MidSentence, Func<int, bool> Wrapped, string Rest = "")
{
    /// <summary>The cells drawn for it, those that stay pixels too.</summary>
    public int Count { get; internal set; }

    public bool Equals(TextProse? other) => ReferenceEquals(this, other);
    public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);
}

/// <summary>
/// The text on an <see cref="IndexedFrame"/>, kept beside its pixels so that a window can show it in real type at its own
/// resolution (backlog step 25, docs/clear-letters.md). <see cref="TextFont.Draw"/> draws its pixel glyphs as always and notes
/// each cell here. When the frame is shown, only a cell whose 64 pixels are still exactly the glyph's counts
/// (<see cref="Resolve"/>): a box drawn over a text hides it, a page of pixels put back brings its text back, and nobody
/// has to say so. What no longer matches stays a pixel glyph.
/// </summary>
public sealed class TextLayer
{
    private readonly Dictionary<int, TextCell> _cells = [];
    private int _call;
    private byte[] _clean = [];

    /// <summary>The running text the next draws belong to, or null (each draw a text of its own).</summary>
    public TextProse? Prose { get; set; }

    /// <summary>The text that still shows takes the frame's new colours (<see cref="IndexedFrame.Remap"/>, before the pixels do).</summary>
    internal void Remap(IndexedFrame f, Func<byte, byte> map)
    {
        foreach (var c in _cells.Values)
            if (c.Intact(f))
                c.Remap(map);
    }

    /// <summary>Copies of the cells that show whole within these pixel rows (<see cref="IndexedFrame.Keep"/>).</summary>
    internal TextCell[] Keep(IndexedFrame f, int y, int height)
        => [.. _cells.Values.Where(c => c.Y >= y && c.Y + 8 <= y + height && c.Intact(f)).Select(c => c.Copy())];

    /// <summary>Kept cells stand again where they were.</summary>
    internal void PutBack(IndexedFrame f, TextCell[] cells)
    {
        foreach (var c in cells)
            _cells[c.Y * f.Width + c.X] = c.Copy();
    }

    /// <summary>A sign drawn among running text that stays pixels (a rune): the text keeps its cells around it.</summary>
    public void NoteSign()
    {
        if (Prose is not null)
            Prose.Count++;
    }

    internal int NextCall() => ++_call;

    /// <summary>Notes the cell a glyph is about to be drawn in (before its pixels are written).</summary>
    internal void Note(IndexedFrame f, int x, int y, char ch, ReadOnlySpan<byte> ink, byte colour, byte? ground, int call, int index, bool right, bool keepCase, bool shadow)
    {
        int key = y * f.Width + x;
        bool known = _cells.TryGetValue(key, out var cell);
        cell ??= _cells[key] = new TextCell { X = x, Y = y };
        // A glyph drawn over itself (a word, then its hotkey in white) lies on what the first one covered.
        bool again = known && cell.Char == ch && ink.SequenceEqual(cell.Ink) && cell.Intact(f);
        if (ground is { } g)
            Array.Fill(cell.Under, g);
        else if (!again)
            for (int r = 0; r < 8; r++)
                Array.Copy(f.Pixels, (y + r) * f.Width + x, cell.Under, r * 8, 8);
        ink.CopyTo(cell.Ink);
        (cell.Char, cell.Colour, cell.Call, cell.Index, cell.Right, cell.KeepCase) = (ch, colour, call, index, right, keepCase);
        cell.Ground = ground is not null || again && cell.Ground;
        cell.Shadow = shadow;
        cell.Prose = Prose;
        if (Prose is not null)
            Prose.Count++;
    }

    /// <summary>
    /// The cells that still show on <paramref name="f"/>, by row and column, and the frame's pixels without them (what lies
    /// under the text). The pixels are good until the next call.
    /// </summary>
    public IReadOnlyList<TextCell> Resolve(IndexedFrame f, out byte[] pixels)
    {
        if (_clean.Length != f.Pixels.Length)
            _clean = new byte[f.Pixels.Length];
        f.Pixels.CopyTo(_clean, 0);
        var shown = new List<TextCell>();
        foreach (var c in _cells.Values)
        {
            if (!c.Intact(f))
                continue;
            shown.Add(c);
            for (int r = 0; r < 8; r++)
                for (int k = 0; k < 8; k++)
                    if ((c.Ink[r] & (0x80 >> k)) != 0)
                        _clean[(c.Y + r) * f.Width + c.X + k] = c.Under[r * 8 + k];
        }
        shown.Sort((a, b) => a.Y != b.Y ? a.Y - b.Y : a.X - b.X);
        pixels = _clean;
        return shown;
    }
}
