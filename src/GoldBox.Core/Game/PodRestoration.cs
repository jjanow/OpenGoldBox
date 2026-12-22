using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's Restoration (spell 102), PoD <c>tpov_00bb:4eb8</c> on the target DS:AD3B, ported whole
/// (docs/re/pod-characters.md section 8). PoD keeps the levels before a drain at 0x15F + class, the maximum HP before it
/// at 0x17A and the experience before it at the long 0x176. One call gives back one level. Confirmed under emulation
/// (<c>tools/scripts/pod_recalc_oracle.py</c> mode <c>restore</c>, PodRecalcTests).
/// </summary>
public static class PodRestoration
{
    /// <summary>True when some class is below its level before the drain (0x151 + k &lt; 0x15F + k): Restoration has a
    /// level to give back.</summary>
    public static bool Drained(byte[] r) => Enumerable.Range(0, 7).Any(k => r[0x151 + k] < r[0x15F + k]);

    /// <summary>
    /// PoD <c>tpov_00bb:4eb8</c>: the drained classes counted (0x15F + k set) and the levels lost summed; of the classes
    /// below their old level the one whose next level needs the least experience (<c>tpov_0102:12d1</c>; a tie goes to
    /// the later class) rises. While the maximum HP 0xB2 is below the old 0x17A, the share (0x17A − 0xB2) / levels lost is
    /// added to 0x1FC, 0xB2 and (less the Constitution part <c>tpov_00ec:3d89</c> / drained classes, below the name level
    /// only) the rolled 0x17C. The level + 1, the class recalculation <see cref="PodRecalc.Class(byte[], List{byte[]})"/>
    /// (<c>tpov_0102:02f5</c>; the name levels DS:6DC9 are <paramref name="recalc"/>'s); the experience 0x172 := the class's threshold, or with one level lost the old experience
    /// 0x176 when that is higher. Last the can-train flag 0x1EC (<c>tpov_00ec:38fa</c>), also when nothing was drained.
    /// True when a level came back.
    /// </summary>
    public static bool Restore(byte[] r, List<byte[]> items, PodTraining tr, PodRecalc recalc) => Restore(r, items, tr, recalc, null);

    /// <summary>With <paramref name="c"/> (whose record <paramref name="r"/> is) the hit points are its whole values
    /// (docs/re/wide-hp.md); without, the program's bytes (the oracle).</summary>
    private static bool Restore(byte[] r, List<byte[]> items, PodTraining tr, PodRecalc recalc, EclCharacter? c)
    {
        byte drainedClasses = 0, lost = 0, pick = 0x11;
        int best = int.MaxValue;
        for (int k = 0; k < 7; k++)
            if (r[0x15F + k] != 0)
                drainedClasses++;
        for (int k = 0; k < 7; k++)
        {
            if (r[0x151 + k] >= r[0x15F + k])
                continue;
            lost += (byte)(r[0x15F + k] - r[0x151 + k]);
            int xp = tr.ExperienceFor(k, (byte)(r[0x151 + k] + 1));
            if (xp <= best)
            {
                best = xp;
                pick = (byte)k;
            }
        }
        if (pick != 0x11)
        {
            int max = c?.HpMax ?? r[0xB2], before = c?.HpMaxBeforeDrain ?? r[0x17A];
            if (max < before)
            {
                if (lost == 0)
                    return false; // more than 255 levels lost wrap the byte to 0: the program divides by zero (rule (b))
                int share = (before - max) / lost;
                byte con = 0;
                if (r[0x151 + pick] + 1 < recalc.D(PodRecalc.NameLevels + pick))
                    con = (byte)(PodModify.ConAdjust(r, pick) / drainedClasses); // PoD tpov_00ec:3d89
                if (c is not null)
                {
                    c.Hp += share;
                    c.HpRolled = Math.Max(0, c.HpRolled + share - (sbyte)con);
                    c.HpMax += share;
                }
                else
                {
                    r[0x1FC] += (byte)share;
                    r[0x17C] += (byte)(share - con);
                    r[0xB2] += (byte)share;
                }
            }
            r[0x151 + pick]++;
            recalc.Class(r, items);
            int old = BitConverter.ToInt32(r, 0x176);
            if (lost == 1 && BitConverter.ToInt32(r, 0x172) < old)
                BitConverter.TryWriteBytes(r.AsSpan(0x172), old);
            else
                BitConverter.TryWriteBytes(r.AsSpan(0x172), best);
        }
        r[0x1EC] = tr.CanTrain(r) ? (byte)1 : (byte)0;
        return pick != 0x11;
    }

    /// <summary>Restoration on <paramref name="c"/> with <paramref name="recalc"/>'s class recalculation.</summary>
    public static bool Restore(EclCharacter c, PodTraining tr, PodRecalc recalc) =>
        Restore(c.Record, c.Items, tr, recalc, c);
}
