using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// PoD's level drain, effect ids 0x65 / 0x66 (tpov_007c:2827 / :284f → :24f9 with its nested :22cd; docs/re/pod-effects.md
// section 2), matched under emulation like PodEffects.Handlers1.cs.
public sealed partial class PodEffects
{
    /// <summary>PoD DS:71AE + 0x12D·class + 4·level: the experience table (longs) the drain reads for level 2.</summary>
    public byte[]? XpTable { get; set; }

    /// <summary>PoD DS:6DB9 + class: the class bit (PodTraining.ClassBits) the drain hands tpov_00aa:36ba as its mask.</summary>
    public byte[]? ClassTable { get; set; }

    /// <summary>PoD DS:AE8A: spare memorised spells of class 2 the drain's spell trim keeps; only ever zeroed (camp <c>tpov_006b:05c9</c>) and lowered while above 0, so it stays 0 (docs/re/pod-camp.md, slot table).</summary>
    public byte CellAE8A { get; set; }

    private bool RunDrain(string routine, EclCharacter c)
    {
        switch (routine)
        {
            case "2827": // PoD tpov_007c:2827 (0x65), removed or not, in a fight: the target loses 1 level (tpov_007c:24f9)
                if (InFight)
                    Drain24F9(Combat(c).Target, 1);
                return true;
            case "284f": // PoD tpov_007c:284f (0x66): 2 levels
                if (InFight)
                    Drain24F9(Combat(c).Target, 2);
                return true;
        }
        return false;
    }

    private static int Long(EclCharacter t, int off) =>
        t.Pools[off] | t.Pools[off + 1] << 8 | t.Pools[off + 2] << 16 | t.Pools[off + 3] << 24;

    private static void SetLong(EclCharacter t, int off, int v)
    {
        t.Pools[off] = (byte)v;
        t.Pools[off + 1] = (byte)(v >> 8);
        t.Pools[off + 2] = (byte)(v >> 16);
        t.Pools[off + 3] = (byte)(v >> 24);
    }

    /// <summary>
    /// PoD tpov_007c:24f9(creature, count), the level drain (a nil creature: nothing). The message and the delay; then
    /// <paramref name="count"/> times: of the seven class levels (+0x151 + k) the highest is drained (a tie goes to the
    /// later class when tpov_0102:12d1 (XP for a level) says so, called as the program does with the level and class
    /// mixed: (level, current k) against (best, best class)); f counts the classes with a level or an old level
    /// (+0x15F + k). The old level keeps its maximum, the maximum XP (+0x176) keeps the XP (+0x172), the maximum HP
    /// (+0x17A) keeps +0xB2. The XP becomes halfway between the table values for the level below and the level (level 1:
    /// 0; level 2: 0 and DS:71AE's); the level goes down by 1; when it is still at least +0x139, tpov_00aa:36ba(class
    /// byte DS:6DB9, f, 0); the class recalculation tpov_0102:02f5; the memorised spells trimmed to the slots
    /// (tpov_007c:22cd). At the end no level left (or no HP maximum) gives one combat line, no HP another.
    /// </summary>
    private void Drain24F9(EclCharacter? t, byte count)
    {
        if (t is null)
            return;
        Calls.Message(t, T("tpov_007c:24bf"), 10, 0);
        Calls.Delay();
        int bkKept = -1; // the program's class (bp−4) is not reset between drains
        for (int e = 1; e <= count; e++)
        {
            byte f = 0, best = 0;
            int bk = bkKept;
            for (byte k = 0; k <= 6; k++)
            {
                byte lv = t.Pools[0x151 + k];
                if (lv > 0 || t.Pools[0x15F + k] > 0)
                    f++;
                if (lv > best)
                {
                    best = lv;
                    bk = k;
                }
                else if (lv == best && best != 0)
                {
                    int first = Calls.LevelXp(t, best, k);
                    int second = Calls.LevelXp(t, lv, (byte)bk);
                    if (second > first)
                    {
                        best = lv;
                        bk = k;
                    }
                }
            }
            // Original bug, fixed: with no class level at all on the first drain the program goes on with an
            // uninitialised class byte (stack residue) and writes outside the level bytes; the port drains nothing
            if (bk < 0)
                continue;
            bkKept = bk;
            if (t.Pools[0x15F + bk] <= t.Pools[0x151 + bk])
                t.Pools[0x15F + bk] = t.Pools[0x151 + bk];
            if (Long(t, 0x176) <= Long(t, 0x172))
                SetLong(t, 0x176, Long(t, 0x172));
            if (t.HpMaxBeforeDrain <= t.HpMax)
                t.HpMaxBeforeDrain = t.HpMax; // +0x17A
            int lo, hi;
            if (best == 1)
                lo = hi = 0;
            else if (best == 2)
            {
                lo = 0;
                int at = bk * 0x12D + best * 4;
                hi = XpTable is { } x && at + 3 < x.Length
                    ? x[at] | x[at + 1] << 8 | x[at + 2] << 16 | x[at + 3] << 24
                    : 0;
            }
            else
            {
                lo = Calls.LevelXp(t, (byte)(best - 1), (byte)bk);
                hi = Calls.LevelXp(t, best, (byte)bk);
            }
            SetLong(t, 0x172, (hi - lo) / 2 + lo);
            if (t.Pools[0x151 + bk] > 0)
                t.Pools[0x151 + bk]--;
            if (t.Pools[0x151 + bk] >= t.Pools[0x139])
                Calls.LevelLost(t, ClassTable is { } ct && bk < ct.Length ? ct[bk] : (byte)0, f, 0);
            Calls.ClassRecalc(t);
            TrimSpells22CD(t);
        }
        bool any = false;
        for (int k = 0; k <= 6; k++)
            if (t.Pools[0x151 + k] > 0)
                any = true;
        if (!any || t.Pools[0xB2] == 0)
            Calls.CombatLine(t, 8, T("tpov_007c:24cc"));
        else if (t.Pools[0x1FC] == 0)
            Calls.CombatLine(t, 4, T("tpov_007c:24e0"));
    }

    /// <summary>PoD tpov_007c:22cd, the drain's spell trim (nested in :24f9): over the spell bytes 0x1E..0xAA, first the
    /// ones in 1..0x7F, then the ones above 0x7F, each spell (AND 0x7F) counted per class and level (DS:651A / :651B +
    /// 16·spell); past the slots (+0x17C + 9·class + level) the byte is cleared, except in the first pass a class-2
    /// spell with slots while DS:AE8A is set, which uses one of DS:AE8A instead.</summary>
    private void TrimSpells22CD(EclCharacter t)
    {
        var count = new byte[0x1B];
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i <= 0x8C; i++)
            {
                byte b = t.Pools[0x1E + i];
                if (pass == 0 ? b is 0 or >= 0x80 : b <= 0x7F)
                    continue;
                int spell = b & 0x7F;
                int cls = (sbyte)SpellAt(spell, 2), lvl = SpellAt(spell, 3);
                int slot = 0x17C + cls * 9 + lvl;
                if (count[cls * 9 + lvl] < t.Pools[slot])
                {
                    count[cls * 9 + lvl]++;
                    continue;
                }
                if (pass == 0 && t.Pools[slot] != 0 && CellAE8A != 0 && cls == 2)
                    CellAE8A--;
                else
                    t.Pools[0x1E + i] = 0;
            }
        }
    }

    private byte SpellAt(int spell, int k) =>
        SpellTable is { } s && spell * 16 + k < s.Length ? s[spell * 16 + k] : (byte)0;
}
