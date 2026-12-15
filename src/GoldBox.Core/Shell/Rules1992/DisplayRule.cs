namespace GoldBox.Core.Shell.Rules1992;

/// <summary>
/// Magic > DISPLAY (TotSF <c>tpov_0074:0ff3</c>; docs/re/rules-1992.md section 5): one list for the whole party, each
/// member's name, then the names of its effects that are in TotSF's set CS:0FBF, or "&lt;No Spell Effects&gt;", then a
/// blank line. It shows the spells and conditions on the party (not the memorised spells).
/// </summary>
public static class DisplayRule
{
    /// <summary>The line for a member without a shown effect.</summary>
    public const string NoEffects = "<No Spell Effects>";

    /// <summary>TotSF's set CS:0FBF: the effect ids DISPLAY names (the others are hidden).</summary>
    public static readonly IReadOnlySet<byte> Shown = new HashSet<byte>
    {
        1, 2, 4, 5, 6, 8, 9, 10, 12, 13, 14, 15, 16, 17, 19, 20, 21, 23, 24, 25, 28, 29, 32, 33, 34, 35, 36, 37, 38, 39,
        41, 42, 45, 46, 49, 50, 54, 55, 56, 57, 61, 62, 63, 68, 69, 71, 74, 75, 78, 89, 92, 93, 98, 115, 119, 121, 122,
        123, 126, 159, 160,
    };

    /// <summary>One line of the list.</summary>
    /// <param name="Text">The text (a member's name, an effect's name, <see cref="NoEffects"/> or empty).</param>
    /// <param name="Heading">True for a member's name (the program draws it as a heading).</param>
    public readonly record struct Line(string Text, bool Heading);

    /// <summary>
    /// The list for the party in order: each member's name, its shown effects in list order (named by
    /// <paramref name="effectName"/>, the profile's names; TotSF's DS:9E14 + 38 × (id − 1)), or <see cref="NoEffects"/>,
    /// then a blank line. <paramref name="shown"/> defaults to TotSF's set.
    /// </summary>
    public static List<Line> Lines(IEnumerable<(string Name, IEnumerable<byte> Effects)> party, Func<byte, string> effectName,
        IReadOnlySet<byte>? shown = null)
    {
        shown ??= Shown;
        var lines = new List<Line>();
        foreach (var (name, effects) in party)
        {
            lines.Add(new(name, true));
            int n = 0;
            foreach (byte id in effects)
                if (shown.Contains(id))
                {
                    lines.Add(new(effectName(id), false));
                    n++;
                }
            if (n == 0)
                lines.Add(new(NoEffects, false));
            lines.Add(new("", false));
        }
        return lines;
    }
}
