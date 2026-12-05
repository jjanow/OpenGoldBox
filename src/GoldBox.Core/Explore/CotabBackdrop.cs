namespace GoldBox.Core.Explore;

/// <summary>
/// Curse's 3D backdrop, <c>tpov_0116:0184</c> (cotab-program-tables.md §4a). The redraw <c>tpov_010d:00ba</c> sets the
/// sky DS:7224 from the sky list (DS:0A8A) of $4BFD, or $4BFE on an event byte ≥ 0x80. With the video byte DS:5000 = 0
/// (CGA) the four bands are PoR's (43 / 1 / 2 / 42 rows). With DS:5000 ≠ 0 (EGA, Tandy) the redraw sets the ground
/// DS:7227 = 8 and leaves the horizons alone; the draw fills the sky over 44 rows, horizon 2 (DS:7226, its value then
/// `[?]`) over rows 44–45 and the ground over 42 rows, then draws the SKY pictures loaded at start-up
/// (<c>tpov_0060:0054</c>): <see cref="Pictures"/>.
/// </summary>
public static class CotabBackdrop
{
    /// <summary>A SKY picture drawn at a text cell (row, column) of the screen (the view box starts at row 2, column 2).</summary>
    public readonly record struct Placement(SkyPicture Picture, int Row, int Column);

    /// <summary>
    /// The three SKY pointers: DS:723A (drawn facing north), DS:723E (the sun, 24×24), DS:7242 (always, at row 7).
    /// Which SKY block each holds is `[?]` (the loader writes them through pointers): by size, 7242 at row 7 fills
    /// the view's lower 48 rows as block 252 (88×48) does, 723E is the 24×24 block 251; 723A then block 250 (88×16).
    /// </summary>
    public enum SkyPicture { North = 0x723A, Sun = 0x723E, Ground = 0x7242 }

    /// <summary>The pictures of the EGA branch in draw order (facing 0/2/4/6, hour = clock hours, $4BC9).</summary>
    public static IReadOnlyList<Placement> Pictures(byte skyColour, int eventByte, int facing, int hour)
    {
        var list = new List<Placement>();
        if (eventByte < 0x80 && skyColour == 0x0B)
        {
            if (hour is >= 1 and <= 5)
            {
                if (facing == 2)
                    list.Add(new(SkyPicture.Sun, 7 - hour, 9));
                else if (facing == 4 && hour > 2)
                    list.Add(new(SkyPicture.Sun, 7 - hour, hour - 1));
            }
            else if (hour is > 12 and < 19)
            {
                if (facing == 6)
                    list.Add(new(SkyPicture.Sun, hour - 11, 2));
                else if (facing == 4 && hour < 16)
                    list.Add(new(SkyPicture.Sun, hour - 11, hour - 6));
            }
            if (facing == 0)
                list.Add(new(SkyPicture.North, 2, 2));
        }
        list.Add(new(SkyPicture.Ground, 7, 2));
        return list;
    }

    /// <summary>The colour bands of the EGA branch: sky 44 rows, horizon 2 two rows, ground (8) 42 rows; horizon 1 none.</summary>
    public static Backdrop Bands(byte sky, byte horizon2) => new(sky, sky, horizon2, 8);
}
