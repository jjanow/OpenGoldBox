using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Dark Queen's level drain (101: one level, 102: two; 0x4F66D with its spell trim 0x4F41D).
public sealed partial class DqkEffects
{
    private const int Experience = 0x44, ExperienceHighest = 0x48, HighestLevels = 0x9E, Levels = 0xA5, LevelAtChange = 0x92,
        MageLevel = 0xAA, Slots = 0x167;

    private static uint Long(EclCharacter t, int at) => BitConverter.ToUInt32(t.Record[at..(at + 4)].ToArray());

    private static void SetLong(EclCharacter t, int at, uint v)
    {
        for (int i = 0; i < 4; i++)
            t.Record[at + i] = (byte)(v >> 8 * i);
    }

    internal void Drain(EclCharacter? t, byte count)
    {
        if (t is null)
            return;
        var r = t.Record;
        Calls.Message(t, T("83c9"), 10, 0);
        Calls.Delay();
        int cls = -1; // the program's is what the stack held before the first drain
        for (int drained = 1; drained <= count; drained++)
        {
            byte classes = 0, best = 0;
            for (int k = 0; k <= 6; k++)
            {
                byte level = r[Levels + k];
                if (level > 0 || r[HighestLevels + k] > 0)
                    classes++;
                // the dearer of two equal levels; the program asks for the first with its own best class
                if (level > best || level == best && best != 0 && Calls.LevelXp(t, level, (byte)cls) > Calls.LevelXp(t, best, (byte)k))
                    (best, cls) = (level, k);
            }
            if (cls < 0)
                continue; // no class level at all: the program writes past the levels (as in Pools, original-bugs.md)
            r[HighestLevels + cls] = Math.Max(r[HighestLevels + cls], r[Levels + cls]);
            if ((int)Long(t, ExperienceHighest) <= (int)Long(t, Experience))
                SetLong(t, ExperienceHighest, Long(t, Experience));
            if (t.HpMaxBeforeDrain <= t.HpMax)
                t.HpMaxBeforeDrain = t.HpMax;
            int low = best > 2 || Faithful && best == 0 ? Calls.LevelXp(t, (byte)(best - 1), (byte)cls) : 0, high = best != 1 ? Calls.LevelXp(t, best, (byte)cls) : 0;
            SetLong(t, Experience, (uint)((high - low) / 2 + low));
            if (r[Levels + cls] > 0)
                r[Levels + cls]--;
            if (r[Levels + cls] >= r[LevelAtChange])
                Calls.LevelLost(t, cells.ClassTable is { } bits && cls < bits.Length ? bits[cls] : (byte)0, classes, 0);
            Calls.ClassRecalc(t);
            TrimSpells(t);
        }
        bool any = false;
        for (int k = 0; k <= 6; k++)
            any |= r[Levels + k] > 0;
        if (!any || t.HpMax == 0)
            Calls.CombatLine(t, 8, T("83d6"));
        else if (t.Hp == 0)
            Calls.CombatLine(t, 4, T("83e9"));
    }

    /// <summary>0x4F41D: the spells beyond the slots are forgotten, the ready ones first (a mage keeps his moon's one or two), then
    /// those still to be learned.</summary>
    private void TrimSpells(EclCharacter t)
    {
        var r = t.Record;
        int spare = r[MageLevel] > 0 && more.MoonPhase(t) is var phase and (1 or 2) ? phase : 0;
        var used = new int[36];
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i <= 0x88; i++)
            {
                byte b = r[Memorised + i];
                if (b == 0 || (b & 0x80) != 0 != (pass == 1))
                    continue;
                int spell = b & 0x7F, cast = more.SpellClass((byte)spell), at = cast * 9 + more.SpellLevel((byte)spell) - 1;
                if (at is < 0 or >= 36)
                    continue; // not a spell one can memorise: the program reads other bytes
                if (used[at] < r[Slots + at])
                    used[at]++;
                else if (pass == 0 && r[Slots + at] != 0 && spare != 0 && cast == 2)
                    spare--;
                else
                    r[Memorised + i] = 0;
            }
    }
}
