namespace GoldBox.Core.Explore;

/// <summary>
/// The game's 1-bit 8×8 text font (8X8D1 block 201 in PoR DOS: 177 glyphs × 8 bytes, bit 7 = left pixel). Glyph order
/// read off the data (docs/re/view3d.md "Font"): glyphs 32..63 are ASCII 0x20..0x3F, glyphs 1..31 are the letters
/// 0x41..0x5F (code − 0x40); lower case is drawn as upper case. This is the glyph routine's rule (START.EXE 0x726F:
/// glyph = UpCase(character) mod 64; docs/re/view3d.md "Font").
/// </summary>
public sealed partial class TextFont
{
    private readonly byte[] _glyphs;

    public int GlyphCount => _glyphs.Length / 8;

    /// <summary>
    /// True when the capitals (glyphs 1-26) draw in their top pixel row (PoD's 8X8D0 block 201: 'D' is .######.): drawn
    /// inverted, such a word has no paper edge above it (the Client's Chrome.InverseEntry adds one).
    /// </summary>
    public bool CapitalsFillTopRow
    {
        get
        {
            for (int g = 1; g <= 26 && g < GlyphCount; g++)
                if (_glyphs[g * 8] != 0)
                    return true;
            return false;
        }
    }

    public TextFont(byte[] glyphs)
    {
        if (glyphs.Length == 0 || glyphs.Length % 8 != 0)
            throw new ArgumentException("font data must be whole 8-byte glyphs", nameof(glyphs));
        _glyphs = glyphs;
    }

    /// <summary>
    /// A raw glyph number as a character (U+E000 + glyph): the glyph routine with its flag clear draws the byte as the
    /// glyph number itself (PROTECT's runes, GAME.OVR 0x3C53; docs/re/view3d.md "Font").
    /// </summary>
    public static char RawGlyph(byte glyph) => (char)(RawGlyphBase + glyph);

    private const int RawGlyphBase = 0xE000;

    /// <summary>The glyph number of a <see cref="RawGlyph"/> character, or null for any other character.</summary>
    public static byte? RawGlyphNumber(char c) =>
        c is >= (char)RawGlyphBase and <= (char)(RawGlyphBase + 0xFF) ? (byte)(c - RawGlyphBase) : null;

    /// <summary>
    /// A plus sign of the shell's own text (a damage bonus, a count). The German Dark Queen's GAME.FON has its "ü" at '+' and its plus at
    /// '$' (its item words are "$ 1" to "$ 5"), so a plain '+' would draw the umlaut there; in every other font this is '+'.
    /// </summary>
    public const char Plus = '\uFF0B';

    private const int PlusSignGlyph = '$' & 63;

    /// <summary>The German plus sign, the rows a 200-line screen shows (no other font has it at '$').</summary>
    private static readonly byte[] GermanPlus = [0x0C, 0x0C, 0x3F, 0x3F, 0x0C, 0x0C, 0x00, 0x00];

    /// <summary>The German Dark Queen's GAME.FON: Ä, Ö and Ü at '#', '*' and '+', the plus at '$'.</summary>
    private bool IsGerman => GlyphCount > PlusSignGlyph && _glyphs.AsSpan(PlusSignGlyph * 8, 8).SequenceEqual(GermanPlus);

    private char PlusChar => IsGerman ? '$' : '+';

    /// <summary>Glyph index of a character, or −1 when the font has none.</summary>
    /// <remarks>Every byte 0x00–0xFF maps as the glyph routine maps it: UpCase (a–z only), then mod 64 (s64, run under
    /// emulation: TextDrawProgramTests); so '`' (0x60, which DOS name input takes) is glyph 0, '{' glyph 0x3B, control
    /// bytes 1–31 the letter glyphs. Before s64 only 0x20–0x5F and a–z drew.</remarks>
    public int GlyphOf(char c)
    {
        if (c == Plus)
            c = PlusChar;
        if (c is >= 'a' and <= 'z')
            c = (char)(c - 32);
        int g = c switch
        {
            <= (char)0xFF => c & 63,
            >= (char)RawGlyphBase and <= (char)(RawGlyphBase + 0xFF) => c - RawGlyphBase,
            _ => -1,
        };
        return g < GlyphCount ? g : -1;
    }

    /// <summary>Draws text with the glyphs' set bits in <paramref name="colour"/>; with a background, unset bits too.</summary>
    /// <remarks>With a <see cref="IndexedFrame.Text"/> layer each character is noted there as well; <paramref name="right"/>: the
    /// text is aligned to its end; <paramref name="shadow"/>: a black
    /// shadow one pixel down and right (the layer draws its own); <paramref name="asWritten"/>: the layer keeps the text's own capitals (a file's name).</remarks>
    public void Draw(IndexedFrame f, int x, int y, string text, byte colour, byte? background = null, bool right = false, bool shadow = false, bool asWritten = false)
    {
        if (shadow && f.Text is null)
            DrawOwn(f, x + 1, y + 1, text, 0, null, false, false, false, null);
        DrawOwn(f, x, y, text, colour, background, right, shadow, asWritten, f.Text);
    }

    /// <summary>The character that <paramref name="written"/> shows in this font, or null for a picture glyph (a rune, a box
    /// piece): what the clear letters may write instead. '_' is the Client's own (the typing mark).</summary>
    private char? Shown(char written, int g)
    {
        if (RawGlyphNumber(written) is not null || ReadableFont.CharacterOfGlyph(g) is not { } c || c == ' ')
            return null;
        if (IsGerman)
            c = GermanCharacter(c);
        if (written == '_' || GlyphCount <= 64 && c is > ' ' and <= '_')
            return c;
        return !ReadableFont.Instance.Has(c) ? null : written is >= 'a' and <= 'z' ? written : c;
    }

    private void DrawOwn(IndexedFrame f, int x, int y, string text, byte colour, byte? background, bool right, bool shadow, bool asWritten, TextLayer? layer)
    {
        int call = layer?.NextCall() ?? 0, index = -1;
        Span<byte> ink = stackalloc byte[8];
        foreach (char written in text)
        {
            index++;
            char ch = written == Plus ? PlusChar : written;
            int g = GlyphOf(ch);
            if (layer is not null && x >= 0 && y >= 0 && x + 8 <= f.Width && y + 8 <= f.Height && Shown(written, g) is { } shown)
            {
                for (int r = 0; r < 8; r++)
                    ink[r] = OwnRow(ch, g, r);
                layer.Note(f, x, y, shown, ink, colour, background, call, index, right, IsGerman || asWritten, shadow);
            }
            else if (written != ' ')
                layer?.NoteSign();
            for (int r = 0; r < 8; r++)
            {
                byte bits = g >= 0 ? OwnRow(ch, g, r) : (byte)0;
                for (int c = 0; c < 8; c++)
                {
                    int xx = x + c, yy = y + r;
                    if (xx < 0 || yy < 0 || xx >= f.Width || yy >= f.Height)
                        continue;
                    if ((bits & (0x80 >> c)) != 0)
                        f[xx, yy] = colour;
                    else if (background is { } bg)
                        f[xx, yy] = bg;
                }
            }
            x += 8;
        }
    }
}
