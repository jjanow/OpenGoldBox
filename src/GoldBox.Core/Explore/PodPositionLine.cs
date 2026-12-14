using System.Globalization;

namespace GoldBox.Core.Explore;

/// <summary>
/// PoD's position line <c>tpov_00ec:301c</c> (read s185, lane E, from the program's bytes; DOSBox-X: save <c>sasha</c>):
/// nothing in game mode 3; else the hours (global byte 7) and minutes (byte 5 + 10 × byte 6), each Str'd and given a
/// leading "0" (CS:3003) below two digits; unless global byte 0x19, x (DS:A9F3) "," (CS:3005) y (DS:A9F4) " " (CS:3007);
/// the facing's name DS:3D96 + 3 × DS:A9F5 and " "; hours ":" (CS:3009) minutes; in game mode 2 " camping" (CS:300B),
/// else with bit 0 of global byte 0x18 " search" (CS:3014); kept to 40 characters. Row 15 is cleared from column 0x11
/// to 0x26 (<c>root:1637</c>) and the line drawn at (0x11, 15) in 10 on 0 (<c>root:4b44</c>).
/// Routines (each PoD): PoD <c>tpov_00ec:301c</c> the position line.
/// </summary>
public static class PodPositionLine
{
    public const int Column = 0x11, Row = 15, Right = 0x26;
    public const byte Colour = 10;

    /// <summary>DS:3D96's facing names (3-byte Pascal strings, v1.10).</summary>
    public static readonly string[] Facings = ["N", "NE", "E", "SE", "S", "SW", "W", "NW"];

    /// <summary>The line's text, or null in game mode 3 (nothing drawn).</summary>
    public static string? Text(ReadOnlySpan<byte> globals, int x, int y, int facing, byte mode)
    {
        if (mode == 3)
            return null;
        static string Two(int v)
        {
            var s = v.ToString(CultureInfo.InvariantCulture);
            if (s.Length > 2)
                s = s[..2]; // Str into a string[2]
            return s.Length < 2 ? "0" + s : s;
        }
        string hh = Two(globals[7]), mm = Two(globals[5] + globals[6] * 10);
        string s = "";
        if (globals[0x19] == 0)
            s = x.ToString(CultureInfo.InvariantCulture) + "," + y.ToString(CultureInfo.InvariantCulture) + " ";
        s += (facing is >= 0 and < 8 ? Facings[facing] : "") + " ";
        s += hh + ":" + mm;
        if (mode == 2)
            s += " camping";
        else if ((globals[0x18] & 1) != 0)
            s += " search";
        return s.Length > 40 ? s[..40] : s;
    }
}
