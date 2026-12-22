using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Death Knights of Krynn v1.10's level drain: handlers 67 (one level) and 68 (two), tpov_0068:14c7 with the hit points
// (CokTraining.LoseHp, tpov_0092:3193 mode 0) and the memorised spells tpov_0068:1288 (docs/re/dkk-effects.md, the drain section).
// Oracle: tools/scripts/dkk_effects_oracle.py (DkkEffectsTests).
public sealed partial class EffectHandlers
{
    private const int DkkClasses8 = 8, DkkOldExperience = 0x66, DkkOldHpMax = 0x6A;

    /// <summary>The training tables of the drain (dice, class bits, XP rows, Constitution); <see cref="FightKit.CokTraining"/>
    /// on a DKoK kit. Without them the levels cannot be drained.</summary>
    public CokTraining? DkkTraining { get; set; }

    /// <summary>The class recalculation <c>tpov_00e5:050b</c> after each lost level (<see cref="CokRecalc.Class"/>).</summary>
    public Action<EclCharacter>? DkkClassRecalc { get; set; }

    /// <summary>
    /// <c>tpov_0068:14c7</c>(levels, c): "gets drained"; per level, the class with the highest level loses one (a tie: the
    /// later class if its level needs more XP), the old level, XP and maximum HP keep the higher value (Restoration reads
    /// them), the XP become the middle of the lost level's span and the HP go (<see cref="CokTraining.LoseHp"/>). A creature left with
    /// a level and maximum HP goes down only at 0 HP (status 4); one without dies (status 8), which is what happens to every
    /// monster (no class levels): there the program drains a class number never set (docs/re/original-bugs.md), skipped here.
    /// </summary>
    internal void DkkDrain(EclCharacter c, int levels)
    {
        KrynnRecord r = c.Record;
        D4Line(c, DkkEffectTexts.Drained, true);
        for (int n = 0; n < levels; n++)
        {
            int classes = 0, best = -1;
            sbyte level = 0;
            for (int i = 0; i < DkkClasses8; i++)
            {
                sbyte l = (sbyte)c[CreatureField.Levels + i];
                if (l > 0 || (sbyte)c[CreatureField.LevelsOld + i] > 0)
                    classes++;
                if (l > level)
                    (best, level) = (i, l);
                else if (l == level && level != 0 && DkkNeed(r, best, level) < DkkNeed(r, i, l))
                    best = i;
            }
            if (best < 0)
                break;
            if (DkkTraining is not { } t)
            {
                Diag("(b) a host without that part (play wires it): DKoK's level drain needs the training tables; no level lost");
                return;
            }
            if ((sbyte)c[CreatureField.LevelsOld + best] <= level)
                c[CreatureField.LevelsOld + best] = (byte)level;
            if (BitConverter.ToInt32(c.Record, DkkOldExperience) <= r.Xp)
                BitConverter.TryWriteBytes(c.Record.AsSpan(DkkOldExperience), (int)r.Xp);
            byte max = (byte)Math.Min(c.HpMax, 255); // the old maximum is one byte of the save format
            if (c.Record[DkkOldHpMax] <= max)
                c.Record[DkkOldHpMax] = max;
            if (level == 1)
                r.Xp = 0;
            else if (CokTraining.ExperienceRow(r, best) is { } row)
            {
                int lo = level == 2 ? 0 : t.Need(row, level - 1);
                r.Xp = lo + (t.Need(row, level) - lo) / 2;
            }
            c[CreatureField.Levels + best]--;
            t.LoseHp(c, classes, t.Bit(best), (sides, count) => Dice(count, sides));
            if (DkkClassRecalc is { } recalc)
                recalc(c);
            else
                Diag("(b) a host without that part (play wires it): DKoK's level drain runs no class recalculation");
            DkkForgetSpells(c);
        }
        bool left = false;
        for (int i = 0; i < DkkClasses8; i++)
            left |= (sbyte)c[CreatureField.Levels + i] > 0;
        (byte Status, string Key)? end = !left || c.HpMax == 0 ? (8, DkkEffectTexts.DrainDies)
            : c.Hp == 0 ? (4, DkkEffectTexts.DrainCollapses) : null;
        if (end is not { } e)
            return;
        CokD4Trace?.Invoke("status", c, [(int)e.Status, e.Key]);
        CotabDies(c, e.Status, e.Key);
    }

    private int DkkNeed(KrynnRecord r, int cls, int level) =>
        DkkTraining is { } t && CokTraining.ExperienceRow(r, cls) is { } row ? t.Need(row, level) : 0;

    /// <summary>
    /// <c>tpov_0068:1288</c>: the memorised spells the slots no longer hold are lost, the ones not cast yet (below 0x80) kept
    /// first. A mage's moon (its phase byte 1 or 2) spares as many mage spells over the slots, on levels that have any.
    /// </summary>
    internal void DkkForgetSpells(EclCharacter c)
    {
        if (!EclMemory.DkkHasCasterPart(c))
            return;
        if (SpellTable is not { } table)
        {
            Diag("(b) a host without that part (play wires it): DKoK's memorised spells need the spell table; none lost");
            return;
        }
        int spare = 0;
        if ((sbyte)c[CreatureField.Levels + 5] > 0 && (_attached?.Memory ?? Session) is { } memory)
            spare = CokExploreRolls.MoonPhase(memory, c[CreatureField.Robe]) is var moon and (1 or 2) ? moon : 0;
        var used = new byte[4 * 8];
        int n = c.Layout!.Count(CreatureField.SpellsMemorised);
        foreach (bool cast in (ReadOnlySpan<bool>)[false, true])
            for (int i = 0; i < n; i++)
            {
                byte b = c[CreatureField.SpellsMemorised + i];
                if (b == 0 || b >= 0x80 != cast)
                    continue;
                int list = table[b & 0x7F].CastClass, at = list * 8 + table[b & 0x7F].Level - 1;
                byte slots = at is >= 0 and < 32 ? c[DkkSlotField(list) + at % 8] : (byte)0;
                if (at is >= 0 and < 32 && used[at] < slots)
                    used[at]++;
                else if (!cast && slots != 0 && spare > 0 && list == 3)
                    spare--;
                else
                    c[CreatureField.SpellsMemorised + i] = 0;
            }
    }

    private static CreatureField DkkSlotField(int list) => list switch
    {
        0 => CreatureField.ClericSlots,
        1 => CreatureField.DruidSlots,
        2 => CreatureField.SpecialSlots,
        _ => CreatureField.MageSlots,
    };
}
