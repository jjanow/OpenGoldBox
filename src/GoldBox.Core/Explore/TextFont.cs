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

    /// <summary>Glyph index of a character, or −1 when the font has none.</summary>
    /// <remarks>Every byte 0x00–0xFF maps as the glyph routine maps it: UpCase (a–z only), then mod 64 (s64, run under
    /// emulation: TextDrawProgramTests); so '`' (0x60, which DOS name input takes) is glyph 0, '{' glyph 0x3B, control
    /// bytes 1–31 the letter glyphs. Before s64 only 0x20–0x5F and a–z drew.</remarks>
    public int GlyphOf(char c)
    {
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
    public void Draw(IndexedFrame f, int x, int y, string text, byte colour, byte? background = null)
    {
        DrawOwn(f, x, y, text, colour, background);
    }

    private static void Put(IndexedFrame f, int x, int y, byte v)
    {
        if (x >= 0 && y >= 0 && x < f.Width && y < f.Height)
            f[x, y] = v;
    }

    private void DrawOwn(IndexedFrame f, int x, int y, string text, byte colour, byte? background)
    {
        foreach (char ch in text)
        {
            int g = GlyphOf(ch);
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
