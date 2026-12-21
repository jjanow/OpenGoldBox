using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The camp's FIX, ported from Curse of the Azure Bonds DOS v1.3 (tpov_009d:2338, docs/re/cotab-fix.md): Curse's FIX rule
/// and Pool of Radiance's (the shell's FIX, <see cref="Shell.ShellFix"/>, standard on every game, s193). FIX does not touch the memorised spells: it rolls the
/// cures the okay members have memorised, works out a rest time from their cleric spell slots, rests that long without
/// the rest-time menu (<see cref="CampRest.Run(ICampRestUi, bool)"/> quiet), and when the rest was not interrupted
/// rolls one cure per cleric slot and hands the pool out in party order. Record offsets are PoR's (Curse's in brackets):
/// status 0x10C [0x195], max HP 0x32 [0x78], HP 0x11B [0x1A4], memorised 0x17 × 21 [0x1E × 84], cleric level 1 slots
/// 0xB2 [0x12D]; Curse's cleric level 4 and 5 slots [0x130, 0x131] have no PoR byte and count 0.
/// </summary>
public sealed class CampFix(CampRest rest, Func<ushort, ushort> random, Func<EclCharacter, byte, bool> heal)
{
    /// <summary>Curse's cure spell ids (its memorised bytes): Cure Light Wounds 3 (PoR's id too), Cure Serious Wounds
    /// 0x3A, Cure Critical Wounds 0x47 (beyond PoR's spells, never memorised there).</summary>
    public const byte CureLight = 3, CureSerious = 0x3A, CureCritical = 0x47;

    /// <summary>The cleric slot byte of spell level 1 (PoR 0xB2, Curse 0x12D); levels 4 and 5 exist in Curse's record only.</summary>
    public static readonly CreatureRef ClericLevel1Slots = CreatureField.ClericSlots;

    public CampRest Rest { get; } = rest;

    /// <summary>
    /// The two stale values of the rest time (<see cref="RestMinutes"/>) as the program has them: the capacity starts
    /// at 14 (the stack word the rest-time copy left; CoK <c>tpov_009a:28f9</c> and Curse alike) and a member that is
    /// not okay re-uses the slot times of the member before. Off (the default): both fixed (docs/re/original-bugs.md).
    /// The oracle tests set it to compare with the program.
    /// </summary>
    public bool AsProgram { get; init; }

    /// <summary>The quiet rest FIX runs (default <see cref="CampRest.Run(ICampRestUi, bool)"/> with quiet); a test
    /// standing in for the program's trapped rest loop sets it.</summary>
    public Func<ICampRestUi, bool>? QuietRest { get; init; }

    private IReadOnlyList<EclCharacter> Party => Rest.Memory.Party?.Members ?? [];

    /// <summary>Okay to cure with (tpov_009d:1f02): status 0.</summary>
    public static bool CanCast(EclCharacter c) => c[EffectHandlers.Status] == 0;

    /// <summary>tpov_009d:208f: the HP the party is missing, Σ (max HP − HP) over every member, a 16-bit sum.</summary>
    public ushort Missing()
    {
        ushort n = 0;
        foreach (var c in Party)
            n = (ushort)(n + c[EffectHandlers.HpMax] - c[EffectHandlers.Hp]);
        return n;
    }

    /// <summary>The cleric slots of levels 1, 4 and 5 (Curse 0x12D, 0x130, 0x131); PoR has level 1 only.</summary>
    public static (byte L1, byte L4, byte L5) CureSlots(EclCharacter c) =>
        c.Layout?.Count(CreatureField.ClericSlots) >= 5
            ? (c[ClericLevel1Slots], c[CreatureField.ClericSlots + 3], c[CreatureField.ClericSlots + 4]) // Curse 0x12D, 0x130, 0x131
            : (c[ClericLevel1Slots], (byte)0, (byte)0);

    /// <summary>
    /// tpov_009d:2338: nothing when no HP are missing. Else the memorised cures are rolled (1f22), the rest time set
    /// (20ed, the old rest time kept), the quiet rest run; interrupted, it returns true at once (no healing, the rest
    /// time left as the loop left it). Else the slot cures are rolled (1fdd), the pool handed out (2280), and the rest
    /// time put back. <paramref name="healed"/> runs after the healing (the program redraws the party list).
    /// </summary>
    public bool Run(ICampRestUi ui, Action? healed = null)
    {
        if (Missing() == 0)
            return false;
        int pool = 0;
        RollMemorised(ref pool);
        if (Missing() == 0)
        {
            // tpov_009d:2364: never reached (1f22 heals nobody); the party list is redrawn
            healed?.Invoke();
            return false;
        }
        var kept = (ushort[])Rest.State.RestTime.Clone();
        SetRestTime();
        if (QuietRest is { } quiet ? quiet(ui) : Rest.Run(ui, quiet: true))
            return true;
        RollSlots(ref pool);
        HandOut(ref pool);
        healed?.Invoke();
        kept.CopyTo(Rest.State.RestTime, 0);
        return false;
    }

    /// <summary>
    /// tpov_009d:1f22: for every okay member, every memorised byte equal to a cure (a pending one, bit 7, is not):
    /// Cure Light 1d8, Cure Serious 2d8+1, Cure Critical 3d8+3 into the pool. The spells stay memorised.
    /// </summary>
    public void RollMemorised(ref int pool)
    {
        foreach (var c in Party)
        {
            if (!CanCast(c))
                continue;
            for (int i = 0; i < CampSpells.SlotCount(c); i++)
            {
                byte s = c[CampSpells.Memorised + i];
                if (s == CureLight)
                    pool += FightRules.Dice(random, 1, 8);
                else if (s == CureSerious)
                    pool += FightRules.Dice(random, 2, 8) + 1;
                else if (s == CureCritical)
                    pool += FightRules.Dice(random, 3, 8) + 3;
            }
        }
        pool &= 0xFFFF;
    }

    /// <summary>The cure counts 20ed sums for 1fdd: the okay members' level 1, 4 and 5 cleric slots.</summary>
    public (int L1, int L4, int L5) CureCounts()
    {
        int a = 0, b = 0, d = 0;
        foreach (var c in Party)
            if (CanCast(c))
            {
                var (l1, l4, l5) = CureSlots(c);
                a += l1;
                b += l4;
                d += l5;
            }
        return (a, b, d);
    }

    /// <summary>
    /// tpov_009d:20ed: the rest time, in minutes. Per okay member: 15 per level 1 slot, 60 per level 4 slot, 75 per
    /// level 5 slot, plus a base of 240 (any level 1 slot) or 360 (any level 4 or 5 slot); the longest member's is
    /// the time. A capacity counts 27 per member with level 1 slots, 34 with level 4 slots or 78 with level 5 slots;
    /// when the party misses less HP than that, the time is divided by (capacity div missing) as a byte.
    /// Two stale values of the program are fixed (docs/re/original-bugs.md): the capacity starts at 0 (the program
    /// never sets it; DOS starts at 14, the stack word the rest-time copy left), and a member that is not okay counts
    /// nothing (the program re-used the member before's slot times). A byte divisor of 0 (capacity div missing a
    /// multiple of 256, a divide error in the program) leaves the time as it is.
    /// </summary>
    public ushort RestMinutes()
    {
        ushort longest = 0, capacity = (ushort)(AsProgram ? 14 : 0);
        int t1 = 0, t4 = 0, t5 = 0;
        foreach (var c in Party)
        {
            if (!CanCast(c))
            {
                if (!AsProgram)
                    continue;
            }
            else
            {
                var (l1, l4, l5) = CureSlots(c);
                (t1, t4, t5) = (l1 * 15, l4 * 60, l5 * 75);
            }
            int @base = 0;
            if (t1 != 0)
            {
                @base = 240;
                capacity += 27;
            }
            if (t4 + t5 != 0)
            {
                @base = 360;
                capacity += (ushort)(t5 == 0 ? 34 : 78);
            }
            ushort m = (ushort)(@base + t1 + t4 + t5);
            if (longest < m)
                longest = m;
        }
        ushort missing = Missing();
        if (missing < capacity)
        {
            byte by = (byte)(capacity / missing);
            if (by != 0)
                longest = (ushort)(longest / by);
        }
        return longest;
    }

    /// <summary>tpov_009d:2247: hours = m div 60, ten minutes = (m mod 60) div 10, minutes = m mod 10 (days kept).</summary>
    public void SetRestTime()
    {
        ushort m = RestMinutes();
        var t = Rest.State.RestTime;
        t[CampTime.Hours] = (ushort)(m / 60);
        t[CampTime.TenMinutes] = (ushort)(m % 60 / 10);
        t[CampTime.Minutes] = (ushort)(m % 10);
    }

    /// <summary>tpov_009d:1fdd (CoK tpov_009a:27e9): the level 1 cures (1d8 each), then the level 4 (2d8+1), then the
    /// level 5 (3d8+3); each count is read as a byte (the low byte of 20ed's word sum).</summary>
    public void RollSlots(ref int pool)
    {
        var (w1, w4, w5) = CureCounts();
        int l1 = (byte)w1, l4 = (byte)w4, l5 = (byte)w5;
        for (int i = 0; i < l1; i++)
            pool += FightRules.Dice(random, 1, 8);
        for (int i = 0; i < l4; i++)
            pool += FightRules.Dice(random, 2, 8) + 1;
        for (int i = 0; i < l5; i++)
            pool += FightRules.Dice(random, 3, 8) + 3;
        pool &= 0xFFFF;
    }

    /// <summary>
    /// tpov_009d:2280: in party order every member below its maximum is healed min(missing, pool) (0x2C647 without
    /// bypass, which refuses the dead and the like); the pool goes down only when the heal took.
    /// </summary>
    public void HandOut(ref int pool)
    {
        foreach (var c in Party)
        {
            if (c[EffectHandlers.Hp] >= c[EffectHandlers.HpMax])
                continue;
            int n = c[EffectHandlers.HpMax] - c[EffectHandlers.Hp];
            if (pool < n)
                n = pool;
            if (n != 0 && heal(c, (byte)n) && n <= pool)
                pool -= n;
        }
    }
}
