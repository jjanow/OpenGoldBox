using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;

namespace GoldBox.Core.Game;

/// <summary>The calls out of SotSB's camp Fix (<c>tpov_00e1:2f86</c>): the Client draws and runs them, the oracle test
/// logs them as <c>sotsb_fix_oracle.py</c> traps them.</summary>
public interface ISotsbFixCalls
{
    /// <summary><c>tpov_0151:28c8</c>: the member carries an effect of this id.</summary>
    bool HasEffect(EclCharacter c, byte id);
    /// <summary><c>tpov_0145:00a6</c>(nil, id, creature); <paramref name="locked"/> is DS:87DC around the call.</summary>
    void RemoveEffect(EclCharacter c, byte id, bool locked);
    /// <summary><c>tpov_0145:16c0</c>(kind, creature): the ability recalculation.</summary>
    void Abilities(EclCharacter c, int kind);
    /// <summary><c>tpov_0113:376b</c> with DS:8C67 = the member: Remove Curse's spell routine.</summary>
    void RemoveCurse(EclCharacter c);
    /// <summary><c>tpov_0151:173f</c>(1, 10, text, creature): the member's name and the text, a pause.</summary>
    void Message(EclCharacter c, SotsbCampFix.Said text);
    /// <summary><c>tpov_0145:21bf</c>(0, amount, creature): the heal; true when it took.</summary>
    bool Heal(EclCharacter c, byte amount);
    /// <summary><c>tpov_010c:0d25</c>(0): the camp's rest loop, quiet, for the rest time just set; true when it was
    /// interrupted.</summary>
    bool Rest();
    /// <summary><c>tpov_0151:07c4</c>(current) and <c>tpov_0151:316a</c>: the party list and the position line.</summary>
    void Redraw();
}

/// <summary>
/// Secret of the Silver Blades v1.30's camp Fix (<c>tpov_00e1:2f86</c>, docs/re/sotsb-town.md section 2 "Fix"), ported whole.
/// Not Curse's FIX: two rests. The first heals HP as Curse's does (the memorised cures rolled, a rest as long as the
/// cleric slots say, the slot cures rolled, the pool handed out) and also spends the memorised Heal, Neutralize Poison,
/// Raise Dead, Remove Curse, Stone to Flesh, Cure Blindness and Cure Disease on the members who need them; the second
/// counts who still needs each cure, limits each count to the okay members' slots of its level, rests as long as those
/// casts take and cures again. No memorised spell is used up. Confirmed under emulation:
/// <c>tools/scripts/sotsb_fix_oracle.py</c>, <c>SotsbCampFixProgramTests</c>.
/// </summary>
public sealed class SotsbCampFix(Func<int, int> random, ISotsbFixCalls calls, IReadOnlyList<EclCharacter> party,
    ushort[] restTime)
{
    /// <summary>
    /// [Test seam] The program's way where the engine fixes original bugs (docs/re/original-bugs.md): the cure capacity
    /// starts at <see cref="CapacityLeftover"/> (fixed: 0) and a member who cannot cast re-uses the slot times of the one
    /// before (fixed: counts nothing), as Curse's FIX; the memorised Heal's disease removals run without the lock (fixed:
    /// locked, as the temple's); Raise Dead keeps the permanent Constitution (fixed: −1 with the current one) and takes max HP by the temple's rule
    /// (fixed as the temple's, <see cref="SotsbTemple.RaiseDeadMaxHp"/>); Cure
    /// Disease's count never goes down (fixed: one per member cured); Cure Blindness tests the member but cures and names
    /// the current character DS:7D38 and its count never goes down (fixed: the member, one per member). The oracle test
    /// sets it.
    /// </summary>
    public bool AsProgram { get; init; }

    /// <summary>The class table DS:4CA9 for the fixed Raise Dead's max HP (<see cref="SotsbTemple.ClassLevels"/>).</summary>
    public byte[]? ClassLevels { get; init; }

    /// <summary>The stack word the capacity starts from in the program: the count of the Move just before (14).</summary>
    public const int CapacityLeftover = 14;

    /// <summary>The current character DS:7D38 (only the program's blindness branch reads it; <see cref="AsProgram"/>).</summary>
    public EclCharacter? Current { get; init; }

    /// <summary>The texts (CS strings of <c>tpov_00e1</c> at :2876–:28f0).</summary>
    public enum Said { Healed, Flesh, Detoxified, Raised, CurseRelieved, DiseaseCured, Sight }

    /// <summary>The four disease effects DS:1B3E–1B41.</summary>
    public static readonly byte[] Diseases = SotsbTemple.Diseases;

    /// <summary>Fix's frame: the pool, the cure-slot counts, and per cure a count (spells, later min(need, slots)) and
    /// a need.</summary>
    public sealed class Frame
    {
        public int Pool, SlotsL1, SlotsL4, SlotsL5, SlotsL6;
        public int Raise, Curse, Blind, Disease, Heal, Poison, Stone;
        public int RaiseNeed, CurseNeed, BlindNeed, DiseaseNeed, HealNeed, PoisonNeed, StoneNeed;
    }

    private static readonly CreatureRef Hp = CreatureField.Hp, HpMax = CreatureField.HpMax, Status = CreatureField.Status,
        InPlay = CreatureField.InPlay, Race = CreatureField.Race, Con = CreatureField.Abilities + 4,
        ConPermanent = CreatureField.AbilitiesPermanent + 4, HpRolled = CreatureField.HpRolled,
        Levels = CreatureField.Levels, LevelAtChange = CreatureField.LevelAtChange, Wis = CreatureField.Abilities + 2;

    /// <summary>The memorised bytes 0x1E..0x68 (75) <c>:215c</c> scans.</summary>
    private const int Memorised = 0x1E, MemorisedCount = 0x4B;

    /// <summary>Spell-slot byte k of a class's row (cleric 0x132, druid 0x139, magic-user 0x147; levels 6 and 7 past the
    /// layout's five).</summary>
    private static byte Slot(EclCharacter c, CreatureField row, int k) => c[c.OffsetOf(row) + k];

    private int Dice(int sides, int count)
    {
        int n = 0;
        for (int i = 0; i < count; i++)
            n += random(sides) + 1;
        return n & 0xFF; // tpov_0145:11c6 returns a byte
    }

    /// <summary><c>:2139</c>: can cast, status 0.</summary>
    public static bool Okay(EclCharacter c) => c[Status] == 0;

    /// <summary><c>:2377</c>: Σ (max HP − HP) over every member, a 16-bit sum (no status test).</summary>
    public ushort Missing()
    {
        ushort n = 0;
        foreach (var c in party)
            n = (ushort)(n + c[HpMax] - c[Hp]);
        return n;
    }

    /// <summary>
    /// <c>:2f86</c>: nothing when no HP are missing. Else the memorised spells are scanned (<c>:215c</c>), the rest time
    /// kept and set from the slots (<c>:23d1</c>) and the rest run; interrupted: true at once. Else the slot cures are
    /// rolled (<c>:2291</c>), the memorised cures spent (<c>:28fe</c>), the HP pool handed out (<c>:27c2</c>), the party
    /// list redrawn and the rest time put back; then who still needs a cure is counted (<c>:2e41</c>), the counts limited
    /// to the slots and the rest time set from them (<c>:25ec</c>), a second rest (interrupted: true) and the cures
    /// again (<c>:28fe</c>, no HP), the redraw, the rest time put back.
    /// </summary>
    public bool Run()
    {
        if (Missing() == 0)
            return false;
        var f = new Frame();
        ScanMemorised(f);
        var kept = (ushort[])restTime.Clone();
        SetRestTime();
        if (calls.Rest())
            return true;
        RollSlots(f);
        Cure(f);
        HandOut(f);
        calls.Redraw();
        kept.CopyTo(restTime, 0);
        CountNeeds(f);
        LimitToSlots(f);
        if (calls.Rest())
            return true;
        Cure(f);
        calls.Redraw();
        kept.CopyTo(restTime, 0);
        return false;
    }

    /// <summary>
    /// <c>:215c</c>: for every okay member, each of its 75 memorised bytes (a pending one, bit 7, is not equal): Cure
    /// Light Wounds (3, the druid's 0x62) 1d8 into the pool, Cure Serious (0x3A) 2d8 + 1, Cure Critical (0x47) 3d8 + 3,
    /// Heal (0x24) 4d8 + 5 and one Heal; Neutralize Poison 0x43, Raise Dead 0x4B, Remove Curse 0x2B / 0x59, Stone to
    /// Flesh 0x71, Cure Blindness 0x25 and Cure Disease 0x27 one each.
    /// </summary>
    public void ScanMemorised(Frame f)
    {
        int sum = 0;
        foreach (var c in party)
        {
            if (!Okay(c))
                continue;
            for (int k = 0; k < MemorisedCount; k++)
            {
                switch (c[Memorised + k])
                {
                    case 3 or 0x62: sum += Dice(8, 1); break;
                    case 0x3A: sum += Dice(8, 2) + 1; break;
                    case 0x47: sum += Dice(8, 3) + 3; break;
                    case 0x24: sum += Dice(8, 4) + 5; f.Heal++; break;
                    case 0x43: f.Poison++; break;
                    case 0x4B: f.Raise++; break;
                    case 0x2B or 0x59: f.Curse++; break;
                    case 0x71: f.Stone++; break;
                    case 0x25: f.Blind++; break;
                    case 0x27: f.Disease++; break;
                }
            }
        }
        f.Pool = (f.Pool + sum) & 0xFFFF;
    }

    /// <summary>
    /// <c>:23d1</c>: the cure slots and the rest time. Every okay member with Wisdom above 3 adds its cleric level 1
    /// (0x132) and druid level 2 (0x13A) slots to the level 1 count, cleric level 4 (0x135), 5 (0x136) and 6 (0x137) to
    /// theirs; its time is 15 min per cleric level 1 slot, 30 per druid level 2, 60 per level 4, 75 per level 5, 90 per
    /// level 6, plus a base of 240 (level 1 or druid), 360 (level 4 or 5) or 480 (level 6), the highest. The capacity adds
    /// 27 for cleric level 1, 27 for druid, 34 for level 4 only or 78 with level 5, 90 for level 6. The longest time
    /// counts; when the party misses fewer HP than the capacity it is divided by (capacity div missing) as a byte.
    /// </summary>
    public void SetRestTime(Frame? f = null)
    {
        f ??= new Frame();
        int t1 = 0, t2 = 0, t4 = 0, t5 = 0, t6 = 0;
        ushort capacity = AsProgram ? (ushort)CapacityLeftover : (ushort)0, longest = 0;
        f.SlotsL1 = f.SlotsL4 = f.SlotsL5 = f.SlotsL6 = 0;
        foreach (var c in party)
        {
            int baseTime = 0;
            if (Okay(c) && c[Wis] > 3)
            {
                f.SlotsL1 += Slot(c, CreatureField.ClericSlots, 0) + Slot(c, CreatureField.DruidSlots, 1);
                t1 = Slot(c, CreatureField.ClericSlots, 0) * 15;
                t2 = Slot(c, CreatureField.DruidSlots, 1) * 30;
                f.SlotsL4 += Slot(c, CreatureField.ClericSlots, 3);
                t4 = Slot(c, CreatureField.ClericSlots, 3) * 60;
                f.SlotsL5 += Slot(c, CreatureField.ClericSlots, 4);
                t5 = Slot(c, CreatureField.ClericSlots, 4) * 75;
                f.SlotsL6 += Slot(c, CreatureField.ClericSlots, 5);
                t6 = Slot(c, CreatureField.ClericSlots, 5) * 90;
            }
            else if (!AsProgram)
                t1 = t2 = t4 = t5 = t6 = 0; // original bug fixed: the program keeps the member before's times
            if (t1 != 0) { baseTime = 240; capacity += 27; }
            if (t2 != 0) { baseTime = 240; capacity += 27; }
            if (t4 + t5 != 0) { baseTime = 360; capacity += (ushort)(t5 == 0 ? 34 : 78); }
            if (t6 != 0) { baseTime = 480; capacity += 90; }
            ushort total = (ushort)(baseTime + t1 + t2 + t4 + t5 + t6);
            if (total > longest)
                longest = total;
        }
        ushort missing = Missing();
        if (missing < capacity)
        {
            int divisor = capacity / missing & 0xFF;
            if (divisor != 0) // original bug fixed: 0 stops the program with a divide error; the time stays
                longest = (ushort)(longest / divisor);
        }
        _slots = f;
        SetMinutes(longest);
    }

    private Frame? _slots;

    private void SetMinutes(ushort m)
    {
        restTime[GameClock.Hours] = (ushort)(m / 60);
        restTime[GameClock.TenMinutes] = (ushort)(m % 60 / 10);
        restTime[GameClock.Minutes] = (ushort)(m % 10);
    }

    /// <summary><c>:2291</c>: per level 1 slot 1d8, level 4 2d8 + 1, level 5 3d8 + 3, level 6 4d8 + 3 (the counts as
    /// bytes, 0 none) into the pool.</summary>
    public void RollSlots(Frame f)
    {
        if (_slots is { } s && !ReferenceEquals(s, f))
            (f.SlotsL1, f.SlotsL4, f.SlotsL5, f.SlotsL6) = (s.SlotsL1, s.SlotsL4, s.SlotsL5, s.SlotsL6);
        int sum = 0;
        for (int i = 0; i < (f.SlotsL1 & 0xFF); i++)
            sum += Dice(8, 1);
        for (int i = 0; i < (f.SlotsL4 & 0xFF); i++)
            sum += Dice(8, 2) + 1;
        for (int i = 0; i < (f.SlotsL5 & 0xFF); i++)
            sum += Dice(8, 3) + 3;
        for (int i = 0; i < (f.SlotsL6 & 0xFF); i++)
            sum += Dice(8, 4) + 3;
        f.Pool = (f.Pool + sum) & 0xFFFF;
    }

    /// <summary>
    /// <c>:28fe</c>: in party order, each count spent on the members who need it, one per member cured, with the
    /// member's message:
    /// <list type="bullet">
    /// <item>Heal: feebleminded (0x44): 0x44, blindness 0x21 and the four diseases removed, "is healed".</item>
    /// <item>Stone to Flesh: status 7 becomes 0, in play 1, HP 1, "is changed back to flesh".</item>
    /// <item>Neutralize Poison: with 0x37, HP 0 becomes 1, 0x37, 0x16, 0x0F removed under the lock, in play 1, status 0,
    /// "is detoxified".</item>
    /// <item>Raise Dead: dead (6), not race 1 or 2: the temple's Raise Dead (<see cref="SotsbTemple.RaiseDead"/>) over
    /// seven class levels and with no stat recalculation, "has been raised from the dead".</item>
    /// <item>Remove Curse: with 0x24 (no item test), Remove Curse's routine, "is relieved of a curse".</item>
    /// <item>Cure Disease (only when Heal did not treat the member): each disease removed under the lock with the ability
    /// recalculation 0, "is cured of disease".</item>
    /// <item>Cure Blindness (only when neither Heal nor Cure Disease treated the member): with 0x21, "regains sight".</item>
    /// </list>
    /// </summary>
    public void Cure(Frame f)
    {
        foreach (var c in party)
        {
            bool treated = false;
            if (f.Heal != 0 && calls.HasEffect(c, 0x44))
            {
                calls.RemoveEffect(c, 0x44, false);
                if (calls.HasEffect(c, 0x21))
                    calls.RemoveEffect(c, 0x21, false);
                foreach (var d in Diseases)
                    if (calls.HasEffect(c, d))
                        calls.RemoveEffect(c, d, !AsProgram); // original bug fixed: the program leaves the lock off
                treated = true;
                calls.Message(c, Said.Healed);
                f.Heal--;
            }
            if (f.Stone != 0 && c[Status] == 7)
            {
                c[Status] = 0;
                c[InPlay] = 1;
                c[Hp] = 1;
                calls.Message(c, Said.Flesh);
                f.Stone--;
            }
            if (f.Poison != 0 && calls.HasEffect(c, 0x37))
            {
                if (c[Hp] == 0)
                    c[Hp] = 1;
                calls.RemoveEffect(c, 0x37, true);
                calls.RemoveEffect(c, 0x16, true);
                calls.RemoveEffect(c, 0x0F, true);
                c[InPlay] = 1;
                c[Status] = 0;
                calls.Message(c, Said.Detoxified);
                f.Poison--;
            }
            if (f.Raise != 0 && c[Status] == 6 && c[Race] != 2 && c[Race] != 1)
            {
                RaiseDead(c);
                calls.Message(c, Said.Raised);
                f.Raise--;
            }
            if (f.Curse != 0 && calls.HasEffect(c, 0x24))
            {
                calls.RemoveCurse(c);
                calls.Message(c, Said.CurseRelieved);
                f.Curse--;
            }
            if (!treated && f.Disease != 0)
            {
                bool any = false;
                foreach (var d in Diseases)
                    if (calls.HasEffect(c, d))
                    {
                        calls.RemoveEffect(c, d, true);
                        any = treated = true;
                        calls.Abilities(c, 0);
                    }
                if (any)
                {
                    calls.Message(c, Said.DiseaseCured);
                    if (!AsProgram)
                        f.Disease--; // original bug fixed: the program never counts one down
                }
            }
            if (!treated && f.Blind != 0 && calls.HasEffect(c, 0x21))
            {
                // original bug fixed: the program cures and names the current character DS:7D38, not the member, and
                // never counts one down
                var who = AsProgram ? Current ?? c : c;
                calls.RemoveEffect(who, 0x21, false);
                calls.Message(who, Said.Sight);
                if (!AsProgram)
                    f.Blind--;
            }
        }
    }

    /// <summary>The raise in <c>:28fe</c>: effect 0x37 removed under the lock, HP 1, status 0, in play 1, Constitution
    /// − 1 when above 0; above 13 the max HP above the rolled HP divided by the class-level sum over 0x111–0x117 (seven
    /// levels; the temple's reads eight) is taken off max HP on the temple's condition. Fixed as the temple's
    /// (<see cref="SotsbTemple.RaiseDeadMaxHp"/>) unless <see cref="AsProgram"/>.</summary>
    private void RaiseDead(EclCharacter c)
    {
        calls.RemoveEffect(c, 0x37, true);
        c[Hp] = 1;
        c[Status] = 0;
        c[InPlay] = 1;
        byte oldCon = c[Con];
        if (c[Con] != 0)
            c[Con]--;
        if (!AsProgram && c[ConPermanent] != 0)
            c[ConPermanent]--; // original bug fixed (as the temple's): the program keeps the permanent score
        if (!AsProgram)
        {
            SotsbTemple.RaiseDeadMaxHp(c, oldCon, ClassLevels); // original bug fixed, as the temple's
            return;
        }
        byte bonus = c[HpRolled] < c[HpMax] ? (byte)(c[HpMax] - c[HpRolled]) : (byte)0;
        if (c[Con] <= 13)
            return;
        byte sum = 0;
        int levels = c.OffsetOf(Levels);
        for (int i = 0; i <= 6; i++)
        {
            sbyte lvl = (sbyte)c[levels + i];
            if (lvl <= 0)
                continue;
            if (i is 2 or 3 or 4)
                sum = (byte)(sum + (sbyte)(c[Con] - 14) * lvl);
            else if (c[Con] < 16)
                sum = (byte)(sum + lvl);
            else
                sum = (byte)(sum + lvl * 2);
        }
        if (sum != 0)
            bonus = (byte)(bonus / sum);
        sbyte fighter = (sbyte)c[levels + 2];
        if (c[Con] < 17 || fighter > 0 || (sbyte)c[LevelAtChange] < fighter)
            c[HpMax] = (byte)(c[HpMax] - bonus);
    }

    /// <summary><c>:27c2</c>: in party order every member below its maximum is healed min(missing, pool)
    /// (<c>tpov_0145:21bf</c> with flag 0); the pool goes down only when the heal took.</summary>
    public void HandOut(Frame f)
    {
        foreach (var c in party)
        {
            if (c[Hp] >= c[HpMax])
                continue;
            int n = c[HpMax] - c[Hp];
            if (f.Pool < n)
                n = f.Pool;
            if (n != 0 && calls.Heal(c, (byte)n) && n <= f.Pool)
                f.Pool -= n;
        }
    }

    /// <summary><c>:2e41</c>: the needs cleared (the counts keep what the first cures left), then per member the needs: raise (dead, not race 1 or 2), stone (7),
    /// curse (0x24), poison (0x37), Heal (0x44); without 0x44 blindness (0x21) and disease (0x22 only).</summary>
    public void CountNeeds(Frame f)
    {
        f.RaiseNeed = f.CurseNeed = f.BlindNeed = f.DiseaseNeed = f.HealNeed = f.PoisonNeed = f.StoneNeed = 0;
        foreach (var c in party)
        {
            if (c[Status] == 6 && c[Race] != 2 && c[Race] != 1)
                f.RaiseNeed++;
            if (c[Status] == 7)
                f.StoneNeed++;
            if (calls.HasEffect(c, 0x24))
                f.CurseNeed++;
            if (calls.HasEffect(c, 0x37))
                f.PoisonNeed++;
            if (calls.HasEffect(c, 0x44))
                f.HealNeed++;
            else
            {
                if (calls.HasEffect(c, 0x21))
                    f.BlindNeed++;
                if (calls.HasEffect(c, 0x22))
                    f.DiseaseNeed++;
            }
        }
    }

    /// <summary>
    /// <c>:25ec</c>: the okay members' slots added to the counts (Heal cleric level 6 0x137, Stone to Flesh magic-user
    /// level 6 0x14C, Raise Dead cleric level 5 0x136, Neutralize Poison level 4 0x135, Remove Curse magic-user level 4
    /// 0x14A and cleric level 3 0x134, Cure Blindness and Cure Disease cleric level 3), and the rest time from min(need,
    /// count) of each (the counts are left as they are): 90 min per Heal and Stone to Flesh, 75 per Raise Dead, 60 per Neutralize Poison, 45 per Cure
    /// Disease, Cure Blindness and Remove Curse (a 16-bit sum).
    /// </summary>
    public void LimitToSlots(Frame f)
    {
        foreach (var c in party)
        {
            if (!Okay(c))
                continue;
            f.Heal += Slot(c, CreatureField.ClericSlots, 5);
            f.Stone += Slot(c, CreatureField.MageSlots, 5);
            f.Raise += Slot(c, CreatureField.ClericSlots, 4);
            f.Poison += Slot(c, CreatureField.ClericSlots, 3);
            f.Curse += Slot(c, CreatureField.MageSlots, 3) + Slot(c, CreatureField.ClericSlots, 2);
            f.Blind += Slot(c, CreatureField.ClericSlots, 2);
            f.Disease += Slot(c, CreatureField.ClericSlots, 2);
        }
        // :0000 is min(a, b); the counts themselves are not limited, so the second cures spend leftover + slots
        int heal = Math.Min(f.HealNeed, f.Heal), stone = Math.Min(f.StoneNeed, f.Stone), raise = Math.Min(f.RaiseNeed, f.Raise),
            poison = Math.Min(f.PoisonNeed, f.Poison), disease = Math.Min(f.DiseaseNeed, f.Disease),
            blind = Math.Min(f.BlindNeed, f.Blind), curse = Math.Min(f.CurseNeed, f.Curse);
        ushort m = (ushort)(curse * 45 + blind * 45 + disease * 45 + poison * 60 + raise * 75 + stone * 90 + heal * 90);
        SetMinutes(m);
    }
}
