using GoldBox.Core.Shell.Rules1992;

namespace GoldBox.Core.Shell;

/// <summary>
/// The shell's status panel (backlog step 18b, merge step 12; docs/plan/one-engine-survey.md section 2.1;
/// docs/reference-experience.md "Main screen"): the 1992 status line (map coordinates, facing, time, the party's
/// activity: <see cref="StatusLine1992"/>, TotSF's and PoD's line) in one wording on every game, and the place name
/// under it when the module names the place. DQK draws coordinates, activity and time beside a compass (file
/// <c>0x312C8</c>, docs/re/rules-1992.md section 4). The importer supplies the area name. Each game's rule gives
/// the fields: PoR's, Curse's and SotSB's position line cells, PoD's globals (<c>tpov_00ec:301c</c>).
/// Where the panel sits and how it is drawn is the front end's.
/// </summary>
public static class ShellStatus
{
    /// <summary>The panel's width in characters (the cells right of the view: columns 17–38).</summary>
    public const int Width = 22;

    /// <summary>The status line for <paramref name="fields"/>: the 1992 text in the shell's upper case.</summary>
    public static string Line(StatusLine1992.Fields fields) => StatusLine1992.Text(fields).ToUpperInvariant();

    /// <summary>The place line: <paramref name="name"/> in upper case, cut to <see cref="Width"/>; null when the module
    /// names no place here (the line is left out).</summary>
    public static string? Place(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;
        var s = name.Trim().ToUpperInvariant();
        return s.Length > Width ? s[..Width] : s;
    }

    /// <summary>The facings' names, north first, clockwise.</summary>
    public static readonly IReadOnlyList<string> Facings = ["N", "NE", "E", "SE", "S", "SW", "W", "NW"];

    /// <summary>The facing's name (N, NE, E … NW) for a facing 0–7, else null (left out).</summary>
    public static string? FacingName(int facing) =>
        facing is >= 0 and < 8 ? Facings[facing] : null;
}
