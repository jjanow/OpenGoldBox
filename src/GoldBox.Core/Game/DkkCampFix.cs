using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Death Knights of Krynn v1.10's own FIX (<c>tpov_0057:2fd4</c> and its routines <c>:22a9</c>-<c>:2ebc</c>; docs/re/dkk-camp.md
/// section 3): Pools of Darkness's two rounds (<see cref="PodCampFix"/>) on Champions' cures. The first round heals from the
/// memorised cures and the okay members' cleric slots and casts the memorised curing spells; the second casts the curing spells
/// still needed from the slots. The program's faults are fixed (docs/re/original-bugs.md, "Death Knights of Krynn (camp FIX)");
/// <see cref="AsProgram"/> keeps them (the oracle's comparison, <c>dkk_camp_oracle.py</c>).
/// </summary>
public sealed class DkkCampFix(CampRest rest, Func<ushort, ushort> random)
{
    public CampRest Rest { get; } = rest;

    /// <summary>Keep the program's faults: the capacity's leftover stack word, the slot times of the member before, the
    /// blindness cure on the current character and never spent, Raise Dead's Constitution and maximum HP.</summary>
    public bool AsProgram { get; init; }

    /// <summary>Spell ids the memorised scan <c>:22db</c> knows (a pending one, bit 7, is not counted).</summary>
    public const byte CureLight = 3, CureSerious = 0x3A, CureCritical = 0x47, Heal = 0x35, NeutralizePoison = 0x43, RaiseDead = 0x4B,
        RemoveCurse = 0x2B, MageRemoveCurse = 0x59, StoneToFlesh = 0x42, CureBlindness = 0x25;

    /// <summary>Effects: blind, accursed, poisoned with the two slow poisons, and the one Heal's cure looks for (0x3D).</summary>
    public const byte Blind = 0x21, Accursed = 0x24, Poisoned = 0x37, SlowPoison1 = 0x16, SlowPoison2 = 0x0F, HealEffect = 0x3D;

    /// <summary>The program's capacity word starts at what the rest-time copy left on the stack (its byte count, as in Champions).</summary>
    private const int CapacityLeftover = 14;

    public enum Said { Healed, Flesh, Detoxified, Raised, CurseRelieved, SightRegained }

    /// <summary>An effect removed by id; true for the ones under the lock DS:BE75.</summary>
    public Action<EclCharacter, byte, bool> RemoveEffect { get; init; } = (c, id, _) => c.Effects.RemoveAll(e => e[0] == id);

    /// <summary>The Remove Curse spell's routine <c>tpov_00a3:311b</c> on the member.</summary>
    public Action<EclCharacter> CurseRoutine { get; init; } = _ => { };

    /// <summary>A member's message.</summary>
    public Action<EclCharacter, Said> Message { get; init; } = (_, _) => { };

    /// <summary>The heal <c>tpov_00c5:206f</c>: true when it took.</summary>
    public Func<EclCharacter, int, bool> HealHp { get; init; } = (_, _) => false;

    /// <summary>The party list redrawn.</summary>
    public Action Redraw { get; init; } = () => { };

    /// <summary>The class table of <see cref="CokAbilities.ConstitutionHitPoints"/> for the fixed Raise Dead; null: the maximum stays.</summary>
    public byte[]? ClassLevels { get; init; }

    /// <summary>[Test seam] Stands in for the quiet rest <c>tpov_009a:0d51</c>.</summary>
    public Func<bool>? QuietRest { get; init; }

    private IReadOnlyList<EclCharacter> Party => Rest.Memory.Party?.Members ?? [];

    private EclCharacter? Current => Rest.Memory.Party?.Current;

    /// <summary>The frame words of <c>:2fd4</c>.</summary>
    private sealed class Counts
    {
        public ushort Pool, L1, L4, L5, L6;
        public ushort Heal, Poison, Raise, Curse, Flesh, Sight;
        public ushort NeedHeal, NeedPoison, NeedRaise, NeedCurse, NeedFlesh, NeedSight;
    }

    /// <summary><c>:22a9</c>: a member whose spells count: status 0 and a caster part.</summary>
    public static bool Okay(EclCharacter c) => c[CreatureField.Status] == 0 && DkkRecord.HasCaster(c.Record);

    private static byte Cleric(EclCharacter c, int level) => c[CreatureField.ClericSlots + (level - 1)];
    private static byte Druid(EclCharacter c, int level) => c[CreatureField.DruidSlots + (level - 1)];
    private static byte Mage(EclCharacter c, int level) => c[CreatureField.MageSlots + (level - 1)];

    /// <summary><c>:24d9</c>: the hit points the whole party misses (a 16-bit sum, no status test).</summary>
    public int Missing()
    {
        int n = 0;
        foreach (var c in Party)
            n += AsProgram ? c[CreatureField.HpMax] - c[CreatureField.Hp] : c.HpMax - c.Hp;
        return (ushort)n;
    }

    /// <summary>Whether FIX may run here: <c>:2fd4</c> tests the no-magic cell $4BE5 first.</summary>
    public bool Allowed => Rest.Memory.Read(CampSpells.NoMagicCell(Rest.Memory)) == 0;

    /// <summary>
    /// <c>:2fd4</c>. Nothing where magic is forbidden or nobody is hurt. Else round one: the memorised spells, the rest time of
    /// the slot cures and the quiet rest; the dice, the curing spells, the HP handed out. Round two: what is still needed, the
    /// slots' curing spells with their time, the quiet rest, the curing spells. An interrupted rest ends it at once, the rest
    /// time left as the loop left it. Returns whether a rest was interrupted.
    /// </summary>
    public bool Run(ICampRestUi ui)
    {
        if (!Allowed || Missing() == 0)
            return false;
        var n = new Counts();
        Memorised(n);
        var kept = (ushort[])Rest.State.RestTime.Clone();
        SetRestTime(FirstMinutes(n));
        if (Sleep(ui))
            return true;
        RollDice(n);
        Cures(n);
        HandOut(n);
        Redraw();
        kept.CopyTo(Rest.State.RestTime, 0);
        Needs(n);
        SetRestTime(SecondMinutes(n));
        if (Sleep(ui))
            return true;
        Cures(n);
        Redraw();
        kept.CopyTo(Rest.State.RestTime, 0);
        return false;
    }

    /// <summary>The rest without display and with DS:C46F = 1 (no pending spell is finished).</summary>
    private bool Sleep(ICampRestUi ui) => QuietRest is { } q ? q() : Rest.Run(ui, quiet: true, prepare: false);

    private int Dice(int count, int sides) => FightRules.Dice(random, (byte)count, (byte)sides);

    /// <summary><c>:22db</c>: the okay members' memorised cures into the pool, the curing spells counted.</summary>
    private void Memorised(Counts n)
    {
        foreach (var c in Party)
        {
            if (!Okay(c))
                continue;
            for (int i = 0; i < CampSpells.SlotCount(c); i++)
                switch (c[CampSpells.Memorised + i])
                {
                    case CureLight or CureSerious: // the program rolls Cure Serious's dice for both
                        n.Pool += (ushort)(Dice(2, 8) + 1);
                        break;
                    case CureCritical:
                        n.Pool += (ushort)(Dice(3, 8) + 3);
                        break;
                    case Heal:
                        n.Pool += (ushort)(Dice(4, 8) + 5);
                        n.Heal++;
                        break;
                    case NeutralizePoison: n.Poison++; break;
                    case RaiseDead: n.Raise++; break;
                    case RemoveCurse or MageRemoveCurse: n.Curse++; break;
                    case StoneToFlesh: n.Flesh++; break;
                    case CureBlindness: n.Sight++; break;
                }
        }
    }

    /// <summary>
    /// <c>:2537</c>: the dice counts and the longest member's minutes. An okay member with Wisdom above 3: 15 a level 1 cleric
    /// slot, 30 a level 2 druid slot, 60, 75 and 90 a level 4, 5 and 6 cleric slot, on a base of 240 (levels 1 and 2), 360 (4 and
    /// 5) or 480 (6). When the party misses less than the capacity (27, 27, 34 or 78, 90 a member), the time is divided by
    /// capacity div missing.
    /// </summary>
    private ushort FirstMinutes(Counts n)
    {
        ushort longest = 0, capacity = (ushort)(AsProgram ? CapacityLeftover : 0);
        ushort t1 = 0, t2 = 0, t4 = 0, t5 = 0, t6 = 0;
        foreach (var c in Party)
        {
            if (Okay(c) && c[CreatureField.Abilities + 2] > 3)
            {
                byte l1 = Cleric(c, 1), l2 = Druid(c, 2), l4 = Cleric(c, 4), l5 = Cleric(c, 5), l6 = Cleric(c, 6);
                n.L1 += (ushort)(l1 + l2);
                n.L4 += l4;
                n.L5 += l5;
                n.L6 += l6;
                (t1, t2, t4, t5, t6) = ((ushort)(15 * l1), (ushort)(30 * l2), (ushort)(60 * l4), (ushort)(75 * l5), (ushort)(90 * l6));
            }
            else if (!AsProgram)
                continue; // fixed: a member who casts nothing takes no time (the program kept the times of the one before)
            ushort start = 0;
            if (t1 > 0)
            {
                start = 240;
                capacity += 27;
            }
            if (t2 > 0)
            {
                start = 240;
                capacity += 27;
            }
            if (t4 + t5 > 0)
            {
                start = 360;
                capacity += (ushort)(t5 > 0 ? 78 : 34);
            }
            if (t6 > 0)
            {
                start = 480;
                capacity += 90;
            }
            longest = Math.Max(longest, (ushort)(start + t1 + t2 + t4 + t5 + t6));
        }
        int missing = Missing();
        // The program keeps the quotient as a byte (0 at a multiple of 256: a divide error)
        if (missing > 0 && missing < capacity && (AsProgram ? (byte)(capacity / missing) : capacity / missing) is var by and not 0)
            longest = (ushort)(longest / by);
        return longest;
    }

    private void SetRestTime(ushort minutes)
    {
        var t = Rest.State.RestTime;
        t[CampTime.Hours] = (ushort)(minutes / 60);
        t[CampTime.TenMinutes] = (ushort)(minutes % 60 / 10);
        t[CampTime.Minutes] = (ushort)(minutes % 10);
    }

    /// <summary><c>:23f3</c>: 1d8 a level 1 (or druid 2) slot, 2d8 + 1, 3d8 + 3 and 4d8 + 3 a level 4, 5 and 6 slot; the counts
    /// are read as bytes.</summary>
    private void RollDice(Counts n)
    {
        void Roll(ushort count, int dice, int plus)
        {
            for (int i = (byte)count; i > 0; i--)
                n.Pool += (ushort)(Dice(dice, 8) + plus);
        }
        Roll(n.L1, 1, 0);
        Roll(n.L4, 2, 1);
        Roll(n.L5, 3, 3);
        Roll(n.L6, 4, 3);
    }

    /// <summary><c>:2947</c>: in party order each member below the maximum takes what is missing, as far as the pool goes.</summary>
    private void HandOut(Counts n)
    {
        foreach (var c in Party)
        {
            int k = Math.Min(c.HpMax - c.Hp, n.Pool);
            if (k > 0 && HealHp(c, k))
                n.Pool -= (ushort)k;
        }
    }

    /// <summary><c>:2ebc</c>: what the members need, whatever their status; 0x3D counts for Heal, else 0x21 for Cure Blindness.</summary>
    private void Needs(Counts n)
    {
        foreach (var c in Party)
        {
            if (Raisable(c))
                n.NeedRaise++;
            if (c[CreatureField.Status] == 7)
                n.NeedFlesh++;
            if (c.HasEffect(Accursed))
                n.NeedCurse++;
            if (c.HasEffect(Poisoned))
                n.NeedPoison++;
            if (c.HasEffect(HealEffect))
                n.NeedHeal++;
            else if (c.HasEffect(Blind))
                n.NeedSight++;
        }
    }

    private static bool Raisable(EclCharacter c) => c[CreatureField.Status] == 6 && (sbyte)c[CreatureField.Race] > 1;

    /// <summary><c>:2779</c>: the okay members' slots add to the curing spells left; the minutes of those needed: Heal and Stone to
    /// Flesh 90, Raise Dead 75, Neutralize Poison 60, Cure Blindness and Remove Curse 45.</summary>
    private ushort SecondMinutes(Counts n)
    {
        foreach (var c in Party)
        {
            if (!Okay(c))
                continue;
            n.Heal += Cleric(c, 6);
            n.Flesh += Mage(c, 6);
            n.Raise += Cleric(c, 5);
            n.Poison += Cleric(c, 4);
            n.Curse += (ushort)(Mage(c, 4) + Cleric(c, 3));
            n.Sight += Cleric(c, 3);
        }
        return (ushort)(90 * Math.Min(n.NeedHeal, n.Heal) + 90 * Math.Min(n.NeedFlesh, n.Flesh) + 75 * Math.Min(n.NeedRaise, n.Raise)
            + 60 * Math.Min(n.NeedPoison, n.Poison) + 45 * Math.Min(n.NeedSight, n.Sight) + 45 * Math.Min(n.NeedCurse, n.Curse));
    }

    /// <summary><c>:2a73</c>: per member in order, each curing spell that is left and needed.</summary>
    private void Cures(Counts n)
    {
        foreach (var c in Party)
        {
            bool healed = false;
            if (n.Heal > 0 && c.HasEffect(HealEffect))
            {
                RemoveEffect(c, HealEffect, false);
                if (c.HasEffect(Blind))
                    RemoveEffect(c, Blind, false);
                healed = true;
                Message(c, Said.Healed);
                n.Heal--;
            }
            if (n.Flesh > 0 && c[CreatureField.Status] == 7)
            {
                c[CreatureField.Status] = 0;
                c[CreatureField.InPlay] = 1;
                c.Hp = 1;
                Message(c, Said.Flesh);
                n.Flesh--;
            }
            if (n.Poison > 0 && c.HasEffect(Poisoned))
            {
                if (c.Hp == 0)
                    c.Hp = 1;
                foreach (byte id in (byte[])[Poisoned, SlowPoison1, SlowPoison2])
                    RemoveEffect(c, id, true);
                c[CreatureField.InPlay] = 1;
                c[CreatureField.Status] = 0;
                Message(c, Said.Detoxified);
                n.Poison--;
            }
            if (n.Raise > 0 && Raisable(c) && c[CreatureField.Race] != 2) // race 2 counts as a need but is never raised
            {
                Raise(c);
                Message(c, Said.Raised);
                n.Raise--;
            }
            if (n.Curse > 0 && c.HasEffect(Accursed))
            {
                CurseRoutine(c);
                Message(c, Said.CurseRelieved);
                n.Curse--;
            }
            if (!healed && n.Sight > 0 && c.HasEffect(Blind))
            {
                // Original bug, fixed: the program removes it from the current character DS:A2C2 and never counts it.
                if (!AsProgram)
                {
                    RemoveEffect(c, Blind, false);
                    n.Sight--;
                }
                else if (Current is { } current)
                    RemoveEffect(current, Blind, false);
                Message(c, Said.SightRegained);
            }
        }
    }

    /// <summary>
    /// Raise Dead: the poison gone under the lock, HP 1, status 0, in play, a point of Constitution lost. Original bugs, fixed as
    /// Champions' temple's (<see cref="CokTemple"/>): the program keeps the permanent Constitution, so the next recalculation
    /// gives the point back, and it takes the maximum HP by a rule that leaves out classes 5 and up of the warriors.
    /// </summary>
    private void Raise(EclCharacter c)
    {
        CreatureRef conNow = CreatureField.Abilities + 4, conKept = CreatureField.AbilitiesPermanent + 4;
        RemoveEffect(c, Poisoned, true);
        c.Hp = 1;
        c[CreatureField.Status] = 0;
        c[CreatureField.InPlay] = 1;
        byte old = c[conNow];
        if (old != 0)
            c[conNow]--;
        byte con = c[conNow];
        if (!AsProgram)
        {
            if (c[conKept] != 0)
                c[conKept]--;
            if (CokAbilities.ConstitutionHitPoints(c, old, ClassLevels) is { } before
                && CokAbilities.ConstitutionHitPoints(c, con, ClassLevels) is { } after && before > after)
                c.HpMax = Math.Max(1, c.HpMax - (before - after));
            return;
        }
        byte max = c[CreatureField.HpMax], rolled = c[CreatureField.HpRolled];
        byte d = rolled < max ? (byte)(max - rolled) : (byte)0;
        if (con <= 13)
            return;
        byte s = 0;
        for (int k = 0; k < 7; k++)
            if ((sbyte)c[CreatureField.Levels + k] is var level and > 0)
                s += (byte)(k is 2 or 3 or 4 ? (con - 14) * level : con < 16 ? level : level * 2);
        if (s != 0)
            d /= s;
        if (con < 17 || (sbyte)c[CreatureField.Levels + 2] > 0 || (sbyte)c[CreatureField.Levels + 7] > 0
            || (sbyte)c[CreatureField.Levels + 3] > 0)
            c[CreatureField.HpMax] = (byte)(max - d);
    }
}
