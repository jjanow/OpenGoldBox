namespace GoldBox.Core.Explore;

/// <summary>
/// Curse's 3D backdrop, <c>tpov_0116:0184</c> (cotab-program-tables.md §4b). The redraw <c>tpov_010d:00ba</c> sets the
/// sky DS:7224 from the sky list (DS:0A8A) of $4BFD, or $4BFE on an event byte ≥ 0x80. With the video byte DS:5000 = 0
/// (CGA) the four bands are PoR's (43 / 1 / 2 / 42 rows). With DS:5000 ≠ 0 (EGA, Tandy) the redraw sets the ground
/// DS:7227 = 8 and leaves the horizons alone; the draw fills the sky over 44 rows, horizon 2 (DS:7226, never written
/// on this branch; hidden under SKY 252's rows 4–5) over rows 44–45 and the ground over 42 rows, then draws the SKY pictures loaded at start-up
/// (<c>tpov_0060:0054</c>): <see cref="Pictures"/>.
/// </summary>
public static class CotabBackdrop
{
    /// <summary>A SKY picture drawn at a text cell (row, column) of the screen (the view box starts at row 2, column 2).</summary>
    public readonly record struct Placement(SkyPicture Picture, int Row, int Column);

    /// <summary>
    /// The three SKY pointers, loaded by <c>tpov_0060:0054</c> through <c>root:2371(ptr, 0xd, 1, block)</c> with the
    /// block as a literal: DS:723A = SKY 250 (88×16, drawn facing north), DS:723E = SKY 251 (the 24×24 sun),
    /// DS:7242 = SKY 252 (88×48, always, at row 7). All three are drawn masked, colour 13 transparent.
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

    /// <summary>A colour band of the draw: <paramref name="Rows"/> screen rows from screen row <paramref name="Y"/>.</summary>
    public readonly record struct Fill(byte Colour, int Rows, int Y);

    /// <summary>The view box's first screen row; the bands' y are screen rows (the fill <c>root:3fc7</c>, x 11 bytes in).</summary>
    public const int ViewTop = 16;

    /// <summary>
    /// The fills of <c>tpov_0116:0184</c> in draw order from the band bytes DS:7224–7227 (<paramref name="b"/>: Sky,
    /// Horizon1, Horizon2, Ground). CGA (DS:5000 = 0): 43 / 1 / 2 / 42 rows at y 16 / 59 / 60 / 62, no pictures.
    /// EGA and Tandy: the sky 44 rows at 16, DS:7226 2 rows at 60, DS:7227 42 rows at 62 (DS:7225 not drawn).
    /// </summary>
    public static IReadOnlyList<Fill> Fills(int video, Backdrop b) => video == 0
        ? [new(b.Sky, 43, 16), new(b.Horizon1, 1, 59), new(b.Horizon2, 2, 60), new(b.Ground, 42, 62)]
        : [new(b.Sky, 44, 16), new(b.Horizon2, 2, 60), new(b.Ground, 42, 62)];

    /// <summary>The pictures <c>tpov_0116:0184</c> draws: none on CGA (DS:5000 = 0), else <see cref="Pictures"/>.</summary>
    public static IReadOnlyList<Placement> Pictures(int video, byte skyColour, int eventByte, int facing, int hour) =>
        video == 0 ? [] : Pictures(skyColour, eventByte, facing, hour);

    /// <summary>
    /// The sky store of the redraw <c>tpov_010d:00ba</c> (DS:7224 := the sky list at $4BFD, or $4BFE on an event byte
    /// ≥ 0x80, with the 3D view up): called where the program redraws the view (the area loop's redraw, the script
    /// switch's, CALL $2E10's). The colour stays until the next redraw whatever a script stores in the cells
    /// (DOSBox-X s122: script 67's vector 0 stores $4BFE = 13 after the switch's redraw and the sky stays white for
    /// its first page). Curse only; the index is kept (<see cref="Ecl.EclMemory.SkyLatched"/>), the list is constant.
    /// </summary>
    public static void LatchSky(Ecl.EclMemory m)
    {
        if (CotabPictures.Applies(m) && AreaLoop.Draws3D(m))
            m.SkyLatched = (byte)m.Read((ushort)(m.SkyCell + (m.Position.EventByte >= 0x80 ? 1 : 0)));
    }

    /// <summary>The backdrop bytes the redraw keeps: DS:7224–7228 (sky, horizon 1, horizon 2, ground, DS:7228) and DS:722D.</summary>
    public record struct RedrawState(byte Sky, byte Horizon1, byte Horizon2, byte Ground, byte B7228, byte EventHere, byte B759A);

    /// <summary>
    /// The redraw <c>tpov_010d:00ba</c>'s backdrop part. DS:72A4 = 0x50 clears DS:759A first. With DS:4FE0 = 0 and the
    /// 3D word (area 0x1CC) set: DS:722D = the event byte of the party's square, the sky = the sky list
    /// (DS:0A8A) at area word 0x1FA (event &lt; 0x80) or 0x1FC; CGA with DS:8B81 set: the three maps of DS:7603 /
    /// 7603 / 7602 (<see cref="BackdropRule.Horizon1"/>, <see cref="BackdropRule.Horizon2"/>,
    /// <see cref="BackdropRule.Ground"/>, <c>tpov_010d:0014</c> / <c>:0048</c> / <c>:007c</c>) stored through
    /// <c>tpov_0116:0165</c>; EGA / Tandy: the ground 8; area word 0x1F6 set clears DS:7228; then the walls
    /// (<c>tpov_0116:0820</c>). With the 3D word 0 nothing changes (<c>tpov_0110:087a</c> runs when DS:759A is set).
    /// DS:759A is cleared whenever DS:4FE0 = 0. Returns the state, whether the walls are drawn and whether
    /// <c>tpov_0110:087a</c> runs.
    /// </summary>
    public static (RedrawState State, bool Walls, bool Clear) Redraw(RedrawState s, IReadOnlyList<byte> skyList, int video, bool flag8B81,
        byte c7602, byte c7603, byte ds72A4, byte ds4FE0, int word1CC, int word1F6, int word1FA, int word1FC, byte eventByte)
    {
        if (ds72A4 == 0x50)
            s.B759A = 0;
        if (ds4FE0 != 0)
            return (s, false, false);
        bool walls = false, clear = false;
        if (word1CC == 0)
            clear = s.B759A != 0;
        else
        {
            s.EventHere = eventByte;
            s.Sky = skyList[eventByte < 0x80 ? word1FA : word1FC];
            if (video == 0)
            {
                if (flag8B81)
                {
                    s.Horizon1 = BackdropRule.Horizon1(c7603);
                    s.Horizon2 = BackdropRule.Horizon2(c7603);
                    s.Ground = BackdropRule.Ground(c7602);
                }
            }
            else
                s.Ground = 8;
            if (word1F6 != 0)
                s.B7228 = 0;
            walls = true;
        }
        s.B759A = 0;
        return (s, walls, clear);
    }
}
