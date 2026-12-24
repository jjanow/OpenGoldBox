namespace GoldBox.Core.Game;

/// <summary>A picture of the ending: <c>BIGPIC1</c> block <paramref name="Id"/> with its top-left at the text cell given;
/// <paramref name="SeeThrough"/>: its colour 13 shows what is under it.</summary>
public readonly record struct GtsfEndPicture(byte Id, int Column, int Row, bool SeeThrough);

/// <summary>One page: the pictures on the screen, the four text lines' offsets in <c>tpov_00bd</c>.</summary>
public sealed record GtsfEndPage(IReadOnlyList<GtsfEndPicture> Pictures, IReadOnlyList<ushort> Lines);

/// <summary>
/// Gateway's ending <c>tpov_00bd:03ab</c> (PROGRAM 8): six pages, a key after each, a picture over rows 1–18 and four lines of
/// text (colour 10) under the bar on row 19. The third to sixth pages' pictures go over the second's and stay. Then the script
/// goes on: no party reset, save question or halt (Curse's has all three).
/// </summary>
public static class GtsfEnding
{
    /// <summary>The bar's row and the first text row (<c>tpov_0140:0833</c>).</summary>
    public const int BarRow = 19, TextRow = 20;

    /// <summary>The disk whose <c>BIGPIC</c> file holds the pictures.</summary>
    public const int Disk = 1;

    public const byte TextColour = 10;

    /// <summary>The catalogue key of a line (<c>text/en.json</c>).</summary>
    public static string Key(ushort offset) => $"Gtsf.00bd.{offset:x4}";

    public static readonly IReadOnlyList<GtsfEndPage> Pages = Build();

    private static List<GtsfEndPage> Build()
    {
        GtsfEndPicture ruins = new(127, 1, 1, false), worm = new(128, 1, 1, true), giants = new(129, 1, 9, true),
            ranger = new(130, 26, 1, true), feast = new(131, 20, 9, true);
        return
        [
            new([new(126, 1, 1, false)], [0x0034, 0x0058, 0x007D, 0x00A2]),
            new([ruins], [0x00C2, 0x00E8, 0x010E, 0x0134]),
            new([ruins, worm], [0x0154, 0x017B, 0x01A2, 0x01C9]),
            new([ruins, worm, giants], [0x01EF, 0x0211, 0x0237, 0x025E]),
            new([ruins, worm, giants, ranger], [0x0284, 0x02A9, 0x02D0, 0x02F6]),
            new([ruins, worm, giants, ranger, feast], [0x031A, 0x0340, 0x0364, 0x0388]),
        ];
    }
}
