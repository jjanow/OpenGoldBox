namespace GoldBox.Data.Dqk;

/// <summary>
/// GAME.FON: 96 glyphs of 8 x 12 for the characters 0x20 to 0x7F. On a 200-line screen the program draws eight of the twelve rows
/// (0x15C06, the VGA branch), which is the font the shell's text needs.
/// </summary>
public static class DqkFont
{
    public const int Glyphs = 96, GlyphRows = 12, Size = Glyphs * GlyphRows;

    /// <summary>The rows a 200-line screen shows.</summary>
    private static readonly int[] Rows200 = [0, 1, 3, 4, 6, 8, 9, 10];

    /// <summary>The 64 glyphs of the shell's text font (<see cref="Core.Explore.TextFont"/>: '@' to '_', then space to '?'), 8 rows each; null
    /// when <paramref name="file"/> is no such font.</summary>
    public static byte[]? Shell(byte[] file)
    {
        if (file.Length != Size)
            return null;
        var font = new byte[64 * 8];
        for (int g = 0; g < 64; g++)
            for (int r = 0; r < 8; r++)
                font[g * 8 + r] = file[((g + 0x20) % 64) * GlyphRows + Rows200[r]];
        return font;
    }
}
