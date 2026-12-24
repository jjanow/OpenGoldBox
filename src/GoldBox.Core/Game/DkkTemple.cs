using GoldBox.Core.Ecl;
using F = GoldBox.Core.Ecl.CreatureField;

namespace GoldBox.Core.Game;

/// <summary>What the temple of Death Knights calls outside its own unit.</summary>
public interface IDkkTempleCalls
{
    /// <summary><c>tpov_0038:0000</c>(line): the member's line and "cast cure anyway?" (No lit). True: Yes.</summary>
    bool Ask(EclCharacter c, DkkTemple.Text line);
    /// <summary>A line with no question (ours: the cure of diseases, <see cref="DkkTemple.Cure.Disease"/>).</summary>
    void Say(EclCharacter c, DkkTemple.Text line);
    /// <summary><c>tpov_00c5:01c6</c>; <paramref name="locked"/>: inside DS:BE75 = 1.</summary>
    void RemoveEffect(EclCharacter c, byte id, bool locked);
    /// <summary>The ability recalculation <c>tpov_00c5:16d8</c>.</summary>
    void Recalculate(EclCharacter c, int which);
    /// <summary>The heal <c>tpov_00c5:206f</c>(0, amount, c).</summary>
    void RestoreHitPoints(EclCharacter c, int amount);
    /// <summary>Spell 43's routine <c>tpov_00a3:311b</c>.</summary>
    void RemoveCurse(EclCharacter c);
    /// <summary>The dice <c>tpov_00c5:11e8</c>(sides, count).</summary>
    byte Dice(int sides, int count);
    /// <summary>The training tables and the class recalculation <c>tpov_00e5:050b</c>, or null without the program's tables.</summary>
    CokTraining? Training { get; }
    void RecalculateClass(EclCharacter c);
}

/// <summary>
/// The temple of Death Knights of Krynn (<c>tpov_0038</c>): Pools of Darkness' eleven cures (<see cref="PodTemple"/>), free of
/// charge, with these differences. The cure of diseases is an empty routine: the game has no disease. Heal takes away
/// blindness only (ours: a feeblemind too). Raise Dead refuses the two elven races and has no line for a member who is gone. Restoration looks at the
/// levels against the levels before a drain. Oracle: tools/scripts/dkk_town_oracle.py.
/// </summary>
public sealed class DkkTemple(IDkkTempleCalls calls)
{
    /// <summary>The rows in the list's order.</summary>
    public enum Cure
    {
        Blindness, Disease, CureLight, CureSerious, CureCritical, Heal, Poison, RaiseDead, RemoveCurse, StoneToFlesh,
        Restoration,
    }

    public const int Rows = 11;

    /// <summary>The spell whose name each row shows (DS:030C).</summary>
    public static readonly byte[] RowSpells = [0x25, 0x27, 0x03, 0x3A, 0x47, 0x35, 0x43, 0x4B, 0x2B, 0x42, 0x11];

    /// <summary>The member's lines (DS:19FE to DS:1A91).</summary>
    public enum Text { NotBlind, NotDiseased, NotPoisoned, CannotBeRaised, NotDead, NotCursed, NotStone, NoLostLevels }

    public const byte Blind = 0x21, Accursed = 0x24, Poisoned = 0x37, SlowPoison2 = 0x16, SlowPoison1 = 0x0F;

    public void Run(Cure cure, EclCharacter c)
    {
        switch (cure)
        {
            case Cure.Blindness: // :0053
                if (c.HasEffect(Blind) || calls.Ask(c, Text.NotBlind))
                    calls.RemoveEffect(c, Blind, false);
                break;
            case Cure.Disease: // :00ab is empty: nothing happens in the program; ours says why
                calls.Say(c, Text.NotDiseased);
                break;
            case Cure.CureLight: // :00b0(1)
                calls.RestoreHitPoints(c, calls.Dice(8, 1));
                break;
            case Cure.CureSerious:
                calls.RestoreHitPoints(c, calls.Dice(8, 2) + 1);
                break;
            case Cure.CureCritical:
                calls.RestoreHitPoints(c, calls.Dice(8, 3) + 3);
                break;
            case Cure.Heal: // :00b0(4), the amount in an int for more than 255 hit points
                calls.RestoreHitPoints(c, Math.Max(0, c.HpMax - c.Hp - calls.Dice(4, 1)));
                calls.RemoveEffect(c, Blind, false);
                EndFeeblemind(c);
                calls.Recalculate(c, 1);
                calls.Recalculate(c, 2);
                break;
            case Cure.Poison: // :02a0
                if (c.HasEffect(Poisoned))
                    CurePoison(c);
                else
                    calls.Ask(c, Text.NotPoisoned); // Yes changes nothing
                break;
            case Cure.RaiseDead: // :01fc
                if (Elf(c))
                    calls.Ask(c, Text.CannotBeRaised);
                else if (c[F.Status] is not (6 or 1))
                    calls.Ask(c, Text.NotDead);
                else
                    DkkTempleSpells.RaiseDead(c, calls);
                break;
            case Cure.RemoveCurse: // :0368
                if (Cursed(c) || calls.Ask(c, Text.NotCursed))
                    calls.RemoveCurse(c);
                break;
            case Cure.StoneToFlesh: // :0404
                if (c[F.Status] == 7)
                    StoneToFlesh(c);
                else
                    calls.Ask(c, Text.NotStone);
                break;
            case Cure.Restoration: // :045f; with no level lost the spell only sets the can-train byte again
                if (Drained(c) || calls.Ask(c, Text.NoLostLevels))
                    DkkTempleSpells.Restoration(c, calls);
                break;
        }
    }

    private static bool Elf(EclCharacter c) => (sbyte)c[F.Race] < 2;

    private static bool Cursed(EclCharacter c) => c.Items.Any(i => i[0x36] != 0) || c.HasEffect(Accursed);

    /// <summary>Any class below its level from before a drain (rec 0x45 + k below 0x4D + k, signed).</summary>
    public static bool Drained(EclCharacter c) =>
        Enumerable.Range(0, 8).Any(k => (sbyte)c[F.Levels + k] < (sbyte)c[F.LevelsOld + k]);

    /// <summary>Ours: the program's Heal leaves 0x3D, which takes nothing there; here it is Curse's Feeblemind (original-bugs.md).</summary>
    private void EndFeeblemind(EclCharacter c)
    {
        if (c.HasEffect(EffectHandlers.DkkFeeblemindEffect))
            calls.RemoveEffect(c, EffectHandlers.DkkFeeblemindEffect, false);
    }

    private void CurePoison(EclCharacter c)
    {
        if (c.Hp == 0)
            c.Hp = 1;
        calls.RemoveEffect(c, Poisoned, true);
        calls.RemoveEffect(c, SlowPoison2, true);
        calls.RemoveEffect(c, SlowPoison1, true);
        c[F.InPlay] = 1;
        c[F.Status] = 0;
    }

    private static void StoneToFlesh(EclCharacter c)
    {
        c[F.Status] = 0;
        c[F.InPlay] = 1;
        c.Hp = 1;
    }

    /// <summary>
    /// The shell's REPAIR on this game's cures (ours; the program has none): blindness, feeblemind, poison, the dead, stone and lost levels
    /// for every member, then the hit points by <paramref name="rule"/>.
    /// </summary>
    public void Repair(IEnumerable<EclCharacter> party, Shell.Rules1992.RepairRule rule)
    {
        foreach (var c in party)
        {
            if (c.HasEffect(Blind))
                calls.RemoveEffect(c, Blind, false);
            EndFeeblemind(c);
            if (c.HasEffect(Poisoned))
                CurePoison(c);
            if (c[F.Status] == 6)
                DkkTempleSpells.Resurrection(c, calls);
            if (c[F.Status] == 7)
                StoneToFlesh(c);
            for (int n = 0; n < PodTemple.RestorationLimit && Drained(c); n++)
                if (!DkkTempleSpells.Restoration(c, calls))
                    break;
            if (rule.RestoresHp(c[F.Status]))
                c.Hp = c.HpMax;
            if (c[F.Status] == 4)
            {
                c[F.Status] = 0;
                c[F.InPlay] = 1;
            }
        }
    }
}

/// <summary>The three spell routines the temple runs on a member (<c>tpov_00a3</c>), without their messages.</summary>
public static class DkkTempleSpells
{
    /// <summary>Spell 75, Raise Dead <c>tpov_00a3:4196</c>: status 6 or 1, a constitution of its own above 0, not a Silvanesti
    /// or Qualinesti elf: the poison goes, 1 hit point, one point of constitution lost. True: "is raised".</summary>
    public static bool RaiseDead(EclCharacter c, IDkkTempleCalls calls)
    {
        if (c[F.Status] is not (6 or 1) || c[F.AbilitiesPermanent + 4] == 0 || c[F.Race] is 0 or 1)
            return false;
        calls.RemoveEffect(c, DkkTemple.Poisoned, true);
        c[F.Status] = 0;
        c[F.InPlay] = 1;
        c[F.AbilitiesPermanent + 4]--;
        calls.Recalculate(c, 4);
        c.Hp = 1;
        return true;
    }

    /// <summary>Spell 7, Resurrection <c>tpov_00a3:1f70</c>: status 6 and the same tests; full hit points, nothing lost.</summary>
    public static bool Resurrection(EclCharacter c, IDkkTempleCalls calls)
    {
        if (c[F.Status] != 6 || c[F.AbilitiesPermanent + 4] == 0 || (sbyte)c[F.Race] < 2)
            return false;
        calls.RemoveEffect(c, DkkTemple.Poisoned, false);
        c[F.Status] = 0;
        c[F.InPlay] = 1;
        c.Hp = c.HpMax;
        return true;
    }

    /// <summary>Record bytes only this routine and the drain use: the experience before a drain, and
    /// whether the member can train (<c>tpov_00cf:38c7</c>).</summary>
    private const int ExperienceOld = 0x66, CanTrain = 0xC6;

    /// <summary>
    /// Spell 17, Restoration <c>tpov_00a3:2326</c>: one level back, to the drained class whose next level needs the least
    /// experience (the last one of equals), with its share of the hit points lost; the experience becomes that level's, or the
    /// experience before the drain when this was the last lost level and that is more. False: nothing given back.
    /// </summary>
    public static bool Restoration(EclCharacter c, IDkkTempleCalls calls)
    {
        if (calls.Training is not { } tr)
            return false;
        KrynnRecord r = c.Record;
        int lost = 0, pick = -1, best = tr.Need(5, 14); // DS:7A6C, the limit the search starts from
        int classes = Enumerable.Range(0, 8).Count(k => (sbyte)r[F.LevelsOld + k] > 0);
        for (int k = 0; k < 8; k++)
        {
            int now = (sbyte)r[F.Levels + k], old = (sbyte)r[F.LevelsOld + k];
            if (now >= old)
                continue;
            lost += old - now;
            if (CokTraining.ExperienceRow(r, k) is { } row && tr.Need(row, now + 1) is var need && need <= best)
            {
                best = need;
                pick = k;
            }
        }
        if (pick >= 0)
        {
            if (c.HpMax < c.HpMaxBeforeDrain)
            {
                int share = (c.HpMaxBeforeDrain - c.HpMax) / lost;
                int con = r[F.Levels + pick] + 1 < tr.DiceCapOf(pick) ? ConAdjust(r[F.Abilities + 4], pick) / classes : 0;
                c.Hp += share;
                c.HpRolled = Math.Max(0, c.HpRolled + share - con);
                c.HpMax += share;
            }
            r[F.Levels + pick]++;
            calls.RecalculateClass(c);
            int before = BitConverter.ToInt32(r.Bytes, ExperienceOld);
            r.Xp = lost == 1 && r.Xp < before ? before : best;
        }
        SetCanTrain(c, tr);
        return pick >= 0;
    }

    /// <summary>The Constitution's hit points a level (<c>tpov_00cf:3c02</c>): paladins as fighters. Above 19 the program answers
    /// an unset byte; ours stays at 19's.</summary>
    private static int ConAdjust(byte con, int cls) => con switch
    {
        3 => -2,
        >= 4 and <= 6 => -1,
        15 => 1,
        16 => 2,
        > 16 => cls is 2 or 3 or 4 or 7 ? Math.Min((int)con, 19) - 14 : 2,
        _ => 0,
    };

    /// <summary>
    /// <c>tpov_00cf:38c7</c> into rec 0xC6: whether the last class the member has below level 18 can go up: its next level's
    /// experience is reached, that level exists and the race allows it. The program's loop stops at the first class that can.
    /// </summary>
    public static void SetCanTrain(EclCharacter c, CokTraining tr) => c.Record[CanTrain] = tr.CanTrain(c.Record) ? (byte)1 : (byte)0;
}
