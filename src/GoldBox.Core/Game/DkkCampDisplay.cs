using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Death Knights' camp Display <c>tpov_0057:15aa</c>: Champions' loop (<c>tpov_009a:17ae</c>) with its own ids. Which effects
/// show, in list order: those named by the first spell 1..63 that gives them, then those with a text of their own.
/// Oracle: tools/scripts/dkk_items_oracle.py.
/// </summary>
public static class DkkCampDisplay
{
    /// <summary>Effects named by their spell (spell table byte 10, spells 1..63).</summary>
    public static readonly byte[] Named =
        [0x01, 0x05, 0x08, 0x0A, 0x0B, 0x0C, 0x0E, 0x10, 0x11, 0x13, 0x14, 0x15, 0x16, 0x17, 0x18, 0x19, 0x1C, 0x1D, 0x20, 0x21, 0x22,
         0x24, 0x25, 0x26, 0x27, 0x29, 0x2A, 0x2D, 0x2E, 0x31, 0x33, 0x34, 0x35, 0x3B, 0x3F];

    /// <summary>The highest spell the name search looks at.</summary>
    public const int LastSpell = 0x3F;

    /// <summary>Effects with a text of their own that Champions and Curse do not label: 2, 9, 0x3C (iron skin), 0x4A (fire
    /// touch); the label keys <c>EffectLabel.19</c> to <c>22</c>.</summary>
    public static readonly byte[] ExtraLabelled = [0x02, 0x09, 0x3C, 0x4A];

    /// <summary>Every effect with a text of its own.</summary>
    public static readonly byte[] Labelled =
        [0x02, 0x04, 0x09, 0x1B, 0x1F, 0x23, 0x2C, 0x32, 0x36, 0x37, 0x3C, 0x3D, 0x44, 0x45, 0x47, 0x48, 0x49, 0x4A, 0x4D, 0x59];

    /// <summary>The rows of a member; <paramref name="effectOf"/> is the effect a spell gives.</summary>
    public static IReadOnlyList<CampEffectLine> Lines(EclCharacter c, Func<int, int> effectOf)
    {
        var lines = new List<CampEffectLine>();
        foreach (var e in c.Effects)
        {
            byte id = e[0];
            if (Named.Contains(id))
            {
                int spell = Enumerable.Range(1, LastSpell).FirstOrDefault(s => effectOf(s) == id);
                lines.Add(new CampEffectLine(spell, id, spell == 0));
            }
            else if (Labelled.Contains(id))
                lines.Add(new CampEffectLine(0, id, false));
        }
        return lines;
    }
}
