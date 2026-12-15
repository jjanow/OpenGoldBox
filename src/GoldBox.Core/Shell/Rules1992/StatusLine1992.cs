using System.Globalization;
using GoldBox.Core.Explore;

namespace GoldBox.Core.Shell.Rules1992;

/// <summary>
/// The status line's fields (TotSF <c>tpov_0105:32dd</c>; docs/re/rules-1992.md section 4): PoD's position line
/// (<see cref="PodPositionLine"/>) with two additions: the facing is left out when global byte 0x42 is set, and
/// " in boat" (global byte 0x40) comes before " search". The drawing is the shell's; this is what the line says.
/// </summary>
public static class StatusLine1992
{
    /// <summary>The activity word after the time.</summary>
    public enum Activity { None, Camping, InBoat, Search }

    /// <summary>The fields the line shows; null fields are left out.</summary>
    public readonly record struct Fields(int? X, int? Y, string? Facing, int Hours, int Minutes, Activity Activity);

    /// <summary>
    /// TotSF's fields from the game block (global bytes: 7 hours, 5 + 10 × 6 minutes, 0x18 bit 0 search, 0x19 no
    /// coordinates, 0x40 in boat, 0x42 no facing) and the game mode (2 camp, 3 combat: no line, null).
    /// </summary>
    public static Fields? Totsf(ReadOnlySpan<byte> globals, int x, int y, int facing, byte mode)
    {
        if (mode == 3)
            return null;
        bool coords = globals[0x19] == 0;
        string? face = globals[0x42] == 0 && facing is >= 0 and < 8 ? PodPositionLine.Facings[facing] : null;
        var act = mode == 2 ? Activity.Camping
            : globals[0x40] != 0 ? Activity.InBoat
            : (globals[0x18] & 1) != 0 ? Activity.Search
            : Activity.None;
        return new Fields(coords ? x : null, coords ? y : null, face, globals[7], globals[5] + 10 * globals[6], act);
    }

    /// <summary>
    /// PoD's fields (<see cref="PodPositionLine"/>, <c>tpov_00ec:301c</c>): TotSF's without the boat and the no-facing
    /// bytes, which PoD's line does not read (global bytes 0x40 / 0x42 are other things there).
    /// </summary>
    public static Fields? Pod(ReadOnlySpan<byte> globals, int x, int y, int facing, byte mode)
    {
        if (mode == 3)
            return null;
        bool coords = globals[0x19] == 0;
        string? face = facing is >= 0 and < 8 ? PodPositionLine.Facings[facing] : null;
        var act = mode == 2 ? Activity.Camping : (globals[0x18] & 1) != 0 ? Activity.Search : Activity.None;
        return new Fields(coords ? x : null, coords ? y : null, face, globals[7], globals[5] + 10 * globals[6], act);
    }

    /// <summary>The program's text for the fields (two-digit hours and minutes with a leading 0, 40 characters at most).</summary>
    public static string Text(Fields f)
    {
        static string Two(int v)
        {
            var s = v.ToString(CultureInfo.InvariantCulture);
            if (s.Length > 2)
                s = s[..2];
            return s.Length < 2 ? "0" + s : s;
        }
        string s = f.X is { } x && f.Y is { } y
            ? x.ToString(CultureInfo.InvariantCulture) + "," + y.ToString(CultureInfo.InvariantCulture) + " "
            : "";
        if (f.Facing is { } face)
            s += face + " ";
        s += Two(f.Hours) + ":" + Two(f.Minutes);
        s += f.Activity switch
        {
            Activity.Camping => " camping",
            Activity.InBoat => " in boat",
            Activity.Search => " search",
            _ => "",
        };
        return s.Length > 40 ? s[..40] : s;
    }
}
