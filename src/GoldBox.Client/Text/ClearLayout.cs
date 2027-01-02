using GoldBox.Core.Explore;

namespace GoldBox.Client.Text;

/// <summary>One letter to draw, in frame pixels (fractions allowed): its pen position, baseline and how much it is narrowed.</summary>
public readonly record struct ClearGlyph(char Char, float X, float Baseline, float Narrow, byte Colour, bool Shadow);

/// <summary>
/// Places the text noted on a frame (<see cref="TextLayer"/>) as proportional type (docs/clear-letters.md). Each text starts at its own screen
/// cell, so menu words, columns and the cells the mouse is read by stay where they are; inside a text the letters take
/// their own widths. The printed text of a text window is wrapped anew to the window's width. Pure: no graphics.
/// </summary>
/// <param name="aspect">A frame pixel's height over its width on screen (1, or 1.2 with STRETCH 4:3): keeps the letters' shape.</param>
public sealed class ClearLayout(ClearFont font, float aspect = 1, IReadOnlyCollection<string>? people = null, int frameWidth = GoldBoxGame.FrameWidth)
{
    /// <summary>The em's height in frame pixels and the baseline below a row's top: capitals 6 high, tails inside the row.</summary>
    public const float Em = 8.8f, Baseline = 6.6f;

    private const int Cell = 8;

    /// <summary>A little wider than drawn, as the rows leave much more room across than up.</summary>
    private const float Wide = 1.06f;

    /// <summary>A line this long that ends without a stop goes on in the line under it.</summary>
    private const int FullLine = 30;

    /// <summary>The em's width in frame pixels.</summary>
    public float EmX => Em * aspect * Wide;

    /// <summary>The width of a text in frame pixels.</summary>
    public float Width(ReadOnlySpan<char> text)
    {
        float w = 0;
        foreach (char c in text)
            w += Advance(c);
        return w;
    }

    private float Advance(char c) => font.Advance(char.IsAsciiDigit(c) ? '0' : c) * EmX;

    /// <summary><paramref name="text"/> cut into lines no wider than <paramref name="width"/> frame pixels, at spaces: the start and length of each.</summary>
    public List<(int Start, int Length)> Wrap(string text, float width)
    {
        var lines = new List<(int, int)>();
        int start = 0;
        while (start < text.Length)
        {
            int end = start, fit = -1;
            float w = 0;
            for (; end < text.Length; end++)
            {
                if (text[end] == ' ')
                    fit = end;
                else if (w + Advance(text[end]) > width && end > start)
                    break;
                w += Advance(text[end]);
            }
            if (end == text.Length)
                fit = end;
            else if (fit <= start)
                fit = end; // one word wider than the line: cut
            lines.Add((start, fit - start));
            start = fit;
            while (start < text.Length && text[start] == ' ')
                start++;
        }
        return lines;
    }

    /// <summary>The letters for <paramref name="cells"/> (<see cref="TextLayer.Resolve"/>: by row, then column).</summary>
    public List<ClearGlyph> Place(IReadOnlyList<TextCell> cells)
    {
        var glyphs = new List<ClearGlyph>(cells.Count);
        var rest = new List<TextCell>(cells.Count);
        foreach (var g in cells.Where(c => c.Prose is not null).GroupBy(c => c.Prose!))
            if (!Prose(g.Key, [.. g], glyphs))
                rest.AddRange(g);
        rest.AddRange(cells.Where(c => c.Prose is null));
        rest.Sort((a, b) => a.Y != b.Y ? a.Y - b.Y : a.X - b.X);
        Runs(rest, glyphs);
        return glyphs;
    }

    private sealed record Run(List<TextCell> Cells, string Text)
    {
        public int X => Cells[0].X;
        public int Y => Cells[0].Y;
        public int End => Cells[^1].X + Cell;
    }

    private void Runs(List<TextCell> cells, List<ClearGlyph> glyphs)
    {
        var runs = new List<Run>();
        for (int i = 0; i < cells.Count;)
        {
            int e = i + 1;
            while (e < cells.Count && Joins(cells[e - 1], cells[e]))
                e++;
            var part = cells.GetRange(i, e - i);
            var sb = new System.Text.StringBuilder();
            foreach (var c in part)
            {
                if (sb.Length * Cell < c.X - part[0].X)
                    sb.Append(' ');
                sb.Append(c.Char);
            }
            runs.Add(new Run(part, sb.ToString()));
            i = e;
        }
        var open = new Dictionary<(int X, int Y), bool>(); // full lines that end inside a sentence, by the cell under their start
        for (int i = 0; i < runs.Count; i++)
        {
            var r = runs[i];
            bool goesOn = open.ContainsKey((r.X, r.Y)) && !IsLabel(r.Text);
            string text = r.Cells[0].KeepCase ? r.Text : TextCase.Apply(r.Text, goesOn, people);
            if (r.Text.Length >= FullLine && TextCase.EndsInsideSentence(r.Text))
                open[(r.X, r.Y + Cell)] = true;
            if (Receives(r.Text))
                open[(r.X, r.Y + 2 * Cell)] = true;
            bool numeric = !r.Text.AsSpan().ContainsAnyExcept("0123456789+-%/.,:");
            bool right = r.Cells[^1].Right || numeric && r.Cells[0].Index > 0;
            // Too wide for its cells (MMM): into the room before the next text, then narrower.
            float room = Math.Max(r.End, (i + 1 < runs.Count && runs[i + 1].Y == r.Y ? runs[i + 1].X : frameWidth + Cell / 2) - Cell / 2) - r.X;
            if (right || r.Cells.Exists(c => c.Ground))
                room = r.End - r.X;
            float width = Width(text), narrow = width > room ? room / width : 1;
            float x = right ? r.End - width * narrow : r.X;
            Line(text, r.Cells, x, r.Y, narrow, glyphs);
        }
    }

    /// <summary>EACH CHARACTER RECEIVES 108: the page after a fight goes on two rows below (EXPERIENCE POINTS).</summary>
    private static bool Receives(string text) => text.LastIndexOf(' ') is > 0 and var at && at < text.Length - 1
        && !text.AsSpan(at + 1).ContainsAnyExceptInRange('0', '9') && text.AsSpan(0, at).TrimEnd().EndsWith(" RECEIVES");

    /// <summary>CONTROLS: F1 starts anew, whatever line stands above it.</summary>
    private static bool IsLabel(string text) => text.IndexOf(':') is > 0 and var at && at < text.Length - 1 && !text.AsSpan(0, at).Contains(' ');

    /// <summary>Whether the next cell goes on with the text of the one before it.</summary>
    private static bool Joins(TextCell a, TextCell b)
    {
        if (a.Y != b.Y)
            return false;
        int step = b.X - a.X;
        bool same = a.Call == b.Call;
        // One draw: letters, and words one space apart (not in a lit bar's cells, which are told from their neighbours by it).
        if (same)
            return step == Cell || step == 2 * Cell;
        // A lit entry of several words, drawn cell by cell on its bar (PRESS <ENTER> TO CONTINUE).
        if (a.Ground && b.Ground && step <= 2 * Cell && b.Call - a.Call == step / Cell)
            return true;
        // Two words a window printed letter by letter (BROAD SWORD), placed as they stand.
        if (a.Prose is not null && a.Prose == b.Prose && step == 2 * Cell && b.Call - a.Call == 2)
            return true;
        // Another draw right behind it (a hotkey letter, then the word): but a mark before a word (> MOVE) stays apart.
        return step == Cell && a.Ground == b.Ground && a.Prose == b.Prose && (char.IsLetterOrDigit(a.Char) || !char.IsLetterOrDigit(b.Char) || a.Char is '\'' or '-');
    }

    /// <summary>A line's letters over the cells they were noted in (a space has none).</summary>
    private void Line(string text, List<TextCell> cells, float x, float y, float narrow, List<ClearGlyph> glyphs)
    {
        int k = 0;
        foreach (char c in text)
        {
            float w = Advance(c) * narrow;
            if (c != ' ')
            {
                if (k == cells.Count)
                    return; // still to be typed
                var cell = cells[k++];
                float inset = char.IsAsciiDigit(c) ? (w - font.Advance(c) * EmX * narrow) / 2 : 0; // digits of one width
                glyphs.Add(new ClearGlyph(c, x + inset, y + Baseline, narrow, cell.Colour, cell.Shadow));
            }
            x += w;
        }
    }

    /// <summary>
    /// A window's printed text, its paragraphs wrapped to the window's width. False (nothing placed) when part of it is covered or stays
    /// pixels, when it needs more rows than it has, or when it is set in columns: then its rows are placed as they stand.
    /// </summary>
    private bool Prose(TextProse prose, List<TextCell> cells, List<ClearGlyph> glyphs)
    {
        if (cells.Count != prose.Count)
            return false;
        var text = new System.Text.StringBuilder();
        var starts = new List<(int At, int Y)>(); // where a paragraph starts, and its row
        var rows = cells.GroupBy(c => c.Y).ToList();
        for (int r = 0; r < rows.Count; r++)
        {
            var row = rows[r].ToList();
            for (int i = 1; i < row.Count; i++)
                if (row[i].X - row[i - 1].X > 3 * Cell)
                    return false;
            bool follows = r > 0 && row[0].X == prose.Left * Cell && prose.Wrapped(row[0].Y / Cell);
            if (!follows)
                starts.Add((text.Length, row[0].Y));
            else if (rows[r - 1].Last().Char != '-')
                text.Append(' ');
            for (int i = 0; i < row.Count; i++)
            {
                if (i > 0 && row[i].X > row[i - 1].X + Cell)
                    text.Append(' ');
                text.Append(row[i].Char);
            }
        }
        var parts = starts.Select((s, i) => (s.At, s.Y, End: i + 1 < starts.Count ? starts[i + 1].At : text.Length)).ToList();
        int next = 0, before = glyphs.Count, lastRow = rows[^1].Key;
        bool inside = prose.MidSentence;
        for (int p = 0; p < parts.Count; p++)
        {
            var (at, y, end) = parts[p];
            int below = p + 1 < parts.Count ? parts[p + 1].Y : lastRow + Cell;
            string plain = text.ToString(at, end - at);
            int shown = plain.Count(c => c != ' ');
            if (end == text.Length)
                plain += prose.Rest;
            string part = cells[next].KeepCase ? plain : TextCase.Apply(plain, inside, people);
            inside = false;
            int x = cells[next].X, line = 0;
            float width = (prose.Right + 1) * Cell - x;
            foreach (var (start, length) in Wrap(part, width))
            {
                string s = part.Substring(start, length);
                int letters = Math.Min(s.Count(c => c != ' '), shown);
                if (letters == 0)
                    break;
                shown -= letters;
                if (y + line * Cell >= below)
                {
                    glyphs.RemoveRange(before, glyphs.Count - before); // wider than its cells: the rows as they stand, narrowed
                    return false;
                }
                Line(s, cells.GetRange(next, letters), x, y + line++ * Cell, 1, glyphs);
                next += letters;
            }
        }
        return true;
    }
}
