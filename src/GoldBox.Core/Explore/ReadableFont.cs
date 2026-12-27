namespace GoldBox.Core.Explore;

public sealed partial class TextFont
{
    /// <summary>
    /// QoL (the Client's FONT option, off = null): text drawn with these glyphs in the same 8×8 cells, through the game's
    /// font and through the Amiga face alike. Only the characters the readable font has are replaced
    /// (<see cref="ReadableFont.Row"/>); raw glyphs (runes, PROTECT) and the game's graphic glyphs keep the game's.
    /// </summary>
    public ReadableFont? Readable { get; set; }

    /// <summary>
    /// SotSB Amiga's own text font (<c>SECRET.FON</c>: 96 glyphs × 8 rows for 0x20–0x7F, bit 7 the left pixel), drawn
    /// instead of the DOS glyphs under the Amiga art (docs/re/sotsb-amiga-art.md section 1, s173); null = the game
    /// font's. Only glyphs that stand for a character (0–63) are replaced, never raw glyphs (runes, the box and block
    /// glyphs drawn by number); the readable font, when on, still wins.
    /// </summary>
    public byte[]? AmigaOwnGlyphs { get; set; }

    /// <summary>What the German Dark Queen's font shows for <paramref name="c"/> (its texts write the umlauts with these codes).</summary>
    private static char GermanCharacter(char c) => c switch { '#' => 'Ä', '*' => 'Ö', '+' => 'Ü', '$' => '+', _ => c };

    /// <summary>A row of the game font's glyph <paramref name="g"/> for <paramref name="ch"/>, from the readable font where
    /// it stands for a character that font has, else from <see cref="AmigaOwnGlyphs"/> (never for a raw glyph).</summary>
    private byte OwnRow(char ch, int g, int r)
    {
        if (RawGlyphNumber(ch) is null && ReadableFont.CharacterOfGlyph(g) is { } c)
        {
            if (Readable?.Row(IsGerman ? GermanCharacter(c) : c, r) is { } row)
                return row;
            if (AmigaOwnGlyphs is { Length: >= 768 } own && c is >= ' ' and <= (char)0x7F)
                return own[(c - 0x20) * 8 + r];
        }
        return _glyphs[g * 8 + r];
    }
}

/// <summary>
/// The Client's readable 8×8 font (QoL FONT: READABLE; docs/qol-plan.md "Lane I"). Drawn for this project (no glyph
/// taken from the games or another font), under the repository's own licence. A sans-serif face with two-pixel
/// verticals in columns 1–6, column 7 always empty (so the Amiga's second pass one pixel right stays in its cell),
/// capitals and digits on rows 0–6, the comma's tail on row 7. It has the space, A–Z, 0–9 and
/// <c>! " # $ &amp; ' ( ) * + , - . / : ; &lt; = &gt; ?</c>, and Ä Ö Ü for the
/// German Dark Queen's texts; every other character (the game font's box and block glyphs on
/// '@', '[' … '_', '%', and the rest) keeps the game's glyph.
/// </summary>
public sealed class ReadableFont
{
    /// <summary>The one instance (the glyphs never change).</summary>
    public static readonly ReadableFont Instance = new();

    private readonly byte[]?[] _rows = new byte[]?[256];

    private ReadableFont()
    {
        foreach (var (c, art) in Glyphs)
        {
            var rows = art.Split(' ');
            if (rows.Length != 8 || rows.Any(r => r.Length != 8 || r[7] != '.'))
                throw new InvalidOperationException($"readable glyph '{c}' must be 8 rows of 8 with column 7 empty");
            _rows[c] = [.. rows.Select(r => (byte)r.Select((p, i) => p == '#' ? 0x80 >> i : 0).Sum())];
        }
    }

    /// <summary>Whether the font has <paramref name="c"/>.</summary>
    public bool Has(char c) => c < 256 && _rows[c] is not null;

    /// <summary>Row <paramref name="r"/> (bit 7 = left pixel) of <paramref name="c"/>, or null when the font has none.</summary>
    public byte? Row(char c, int r) => c < 256 && _rows[c] is { } rows ? rows[r] : null;

    /// <summary>
    /// The character the game font's glyph <paramref name="g"/> stands for (glyphs 1–31 are 0x41–0x5F, 32–63 are
    /// 0x20–0x3F; view3d.md "Font"), or null past 63 (raw glyphs only).
    /// </summary>
    public static char? CharacterOfGlyph(int g) => g switch
    {
        >= 1 and <= 31 => (char)(g + 0x40),
        0 => '@',
        >= 32 and <= 63 => (char)g,
        _ => null,
    };

    /// <summary>The glyphs, rows top to bottom separated by spaces ('#' = set).</summary>
    private static (char C, string Art)[] Glyphs =>
    [
        (' ', "........ ........ ........ ........ ........ ........ ........ ........"),
        ('!', "...##... ...##... ...##... ...##... ...##... ........ ...##... ........"),
        ('"', ".##..##. .##..##. ..#..#.. ........ ........ ........ ........ ........"),
        ('#', "..#..#.. ..#..#.. .######. ..#..#.. .######. ..#..#.. ..#..#.. ........"),
        ('$', "...##... ..#####. .##..... ..####.. .....##. .#####.. ...##... ........"),
        ('&', "..###... .##.##.. ..###... .###..#. .##.##.. .##..##. ..###.#. ........"),
        ('\'', "...##... ...##... ..##.... ........ ........ ........ ........ ........"),
        ('(', "....##.. ...##... ..##.... ..##.... ..##.... ...##... ....##.. ........"),
        (')', "..##.... ...##... ....##.. ....##.. ....##.. ...##... ..##.... ........"),
        ('*', "........ .##..##. ..####.. .######. ..####.. .##..##. ........ ........"),
        ('+', "........ ...##... ...##... .######. ...##... ...##... ........ ........"),
        (',', "........ ........ ........ ........ ........ ...##... ...##... ..##...."),
        ('-', "........ ........ ........ .######. ........ ........ ........ ........"),
        ('.', "........ ........ ........ ........ ........ ...##... ...##... ........"),
        ('/', ".....##. ....##.. ....##.. ...##... ..##.... ..##.... .##..... ........"),
        ('0', "..####.. .##..##. .##.###. .######. .###.##. .##..##. ..####.. ........"),
        ('1', "...##... ..###... ...##... ...##... ...##... ...##... ..####.. ........"),
        ('2', "..####.. .##..##. .....##. ....##.. ...##... ..##.... .######. ........"),
        ('3', "..####.. .##..##. .....##. ...###.. .....##. .##..##. ..####.. ........"),
        ('4', "....##.. ...###.. ..####.. .##.##.. .######. ....##.. ....##.. ........"),
        ('5', ".######. .##..... .#####.. .....##. .....##. .##..##. ..####.. ........"),
        ('6', "..####.. .##..... .##..... .#####.. .##..##. .##..##. ..####.. ........"),
        ('7', ".######. .....##. ....##.. ...##... ...##... ...##... ...##... ........"),
        ('8', "..####.. .##..##. .##..##. ..####.. .##..##. .##..##. ..####.. ........"),
        ('9', "..####.. .##..##. .##..##. ..#####. .....##. .....##. ..####.. ........"),
        (':', "........ ...##... ...##... ........ ...##... ...##... ........ ........"),
        (';', "........ ...##... ...##... ........ ...##... ...##... ..##.... ........"),
        ('<', "....##.. ...##... ..##.... .##..... ..##.... ...##... ....##.. ........"),
        ('=', "........ ........ .######. ........ .######. ........ ........ ........"),
        ('>', "..##.... ...##... ....##.. .....##. ....##.. ...##... ..##.... ........"),
        ('?', "..####.. .##..##. .....##. ....##.. ...##... ........ ...##... ........"),
        ('A', "..####.. .##..##. .##..##. .######. .##..##. .##..##. .##..##. ........"),
        ('B', ".#####.. .##..##. .##..##. .#####.. .##..##. .##..##. .#####.. ........"),
        ('C', "..####.. .##..##. .##..... .##..... .##..... .##..##. ..####.. ........"),
        ('D', ".####... .##.##.. .##..##. .##..##. .##..##. .##.##.. .####... ........"),
        ('E', ".######. .##..... .##..... .#####.. .##..... .##..... .######. ........"),
        ('F', ".######. .##..... .##..... .#####.. .##..... .##..... .##..... ........"),
        ('G', "..####.. .##..##. .##..... .##.###. .##..##. .##..##. ..#####. ........"),
        ('H', ".##..##. .##..##. .##..##. .######. .##..##. .##..##. .##..##. ........"),
        ('I', "..####.. ...##... ...##... ...##... ...##... ...##... ..####.. ........"),
        ('J', ".....##. .....##. .....##. .....##. .##..##. .##..##. ..####.. ........"),
        ('K', ".##..##. .##.##.. .####... .###.... .####... .##.##.. .##..##. ........"),
        ('L', ".##..... .##..... .##..... .##..... .##..... .##..... .######. ........"),
        ('M', "##...##. ###.###. #######. ##.#.##. ##...##. ##...##. ##...##. ........"),
        ('N', ".##..##. .###.##. .######. .##.###. .##..##. .##..##. .##..##. ........"),
        ('O', "..####.. .##..##. .##..##. .##..##. .##..##. .##..##. ..####.. ........"),
        ('P', ".#####.. .##..##. .##..##. .#####.. .##..... .##..... .##..... ........"),
        ('Q', "..####.. .##..##. .##..##. .##..##. .##..##. .##.##.. ..##.##. ........"),
        ('R', ".#####.. .##..##. .##..##. .#####.. .####... .##.##.. .##..##. ........"),
        ('S', "..####.. .##..##. .##..... ..####.. .....##. .##..##. ..####.. ........"),
        ('T', ".######. ...##... ...##... ...##... ...##... ...##... ...##... ........"),
        ('U', ".##..##. .##..##. .##..##. .##..##. .##..##. .##..##. ..####.. ........"),
        ('V', ".##..##. .##..##. .##..##. .##..##. .##..##. ..####.. ...##... ........"),
        ('W', "##...##. ##...##. ##...##. ##.#.##. #######. ###.###. ##...##. ........"),
        ('X', ".##..##. .##..##. ..####.. ...##... ..####.. .##..##. .##..##. ........"),
        ('Y', ".##..##. .##..##. .##..##. ..####.. ...##... ...##... ...##... ........"),
        ('Z', ".######. .....##. ....##.. ...##... ..##.... .##..... .######. ........"),
        ('Ä', ".##..##. ........ ..####.. .##..##. .######. .##..##. .##..##. ........"),
        ('Ö', ".##..##. ........ ..####.. .##..##. .##..##. .##..##. ..####.. ........"),
        ('Ü', ".##..##. ........ .##..##. .##..##. .##..##. .##..##. ..####.. ........"),
    ];
}
