using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's round start <c>tpov_00a1:0000</c> (docs/re/pod-combat.md section 5) and the movement
/// <c>tpov_00ec:12e6</c>: SotSB's (<see cref="FightRules.BeginRoundSotsb(EclCharacter, CombatRecord, FightState, BaseItemTable, EclMemory, Func{ushort, ushort}, IFightEffects, bool)"/>)
/// with PoD's differences. Confirmed under emulation (<c>tools/scripts/pod_roundstart_oracle.py</c>,
/// <c>PodRoundStartProgramTests</c>).
/// </summary>
public static class PodRoundStart
{
    /// <summary>PoD: the memorised spell bytes the round start scans (+0x1E + i, i = 0..0x8C).</summary>
    public const int SpellsFirst = 0x1E, SpellsCount = 0x8D;

    /// <summary>PoD: the global bytes the round reads: 0x1B the party's movement change (signed; SotSB's $7F72), 0x2D
    /// the surprise mask (SotSB's $7ECB).</summary>
    public const int PartyMoveByte = 0x1B, SurpriseByte = 0x2D;

    /// <summary>PoD <c>tpov_00a1:0000</c>'s spell test: a byte of +0x1E..+0xAA that is neither 0 nor 0x80 or above.</summary>
    public static bool HasMemorisedSpell(EclCharacter c)
    {
        for (int i = 0; i < SpellsCount; i++)
        {
            byte b = c.PoolsRecord[SpellsFirst + i];
            if (b != 0 && b < 0x80)
                return true;
        }
        return false;
    }

    /// <summary>
    /// PoD <c>tpov_00a1:0000</c>(creature), the start of a creature's round (combat record in our offsets,
    /// <see cref="PodCombatRecord"/>): spell 0; the square scan <c>tpov_0135:0d94</c>(creature, 8) gives the special
    /// square under it (<paramref name="special"/>: 0x1B / 0x1C / 0x1D, 0 none); cast allowed = 1 only when a spell is
    /// memorised (<see cref="HasMemorisedSpell"/>) and no special square is under it (SotSB: 1 unless a 0x1D square);
    /// item use allowed = 1 only when no special square is under it (SotSB: always 1); attacked 0, phase 2; attacks left
    /// <c>tpov_00a1:0e67</c> (= <see cref="FightRules.RecalcAttacksLeft"/> with Curse's ammunition cap, the program
    /// itself keeping min(new, old) once the creature has attacked); DS:A7D3 = +0x169, DS:A7E8 = 0, class 0x12
    /// (<c>tpov_00e2:04dd</c>), phase 2's attacks +0x1F5 = <c>tpov_00a1:0f85</c>(DS:A7D3); the initiative
    /// (<see cref="Initiative"/>, mask = global byte 0x2D); no sweep budget; the movement <c>tpov_00ec:12e6</c>
    /// (<see cref="Movement"/>) into raw +5.
    /// </summary>
    public static void BeginRound(EclCharacter c, CombatRecord rec, FightState fight, BaseItemTable items,
        Func<ushort, ushort> random, IFightEffects effects, int special, byte surpriseMask, byte partyMove)
    {
        rec[CombatRecord.SpellCast] = 0;
        rec[CombatRecord.CastAllowed] = (byte)(HasMemorisedSpell(c) && special == 0 ? 1 : 0);
        rec[CombatRecord.ItemUseAllowed] = (byte)(special == 0 ? 1 : 0);
        rec[CombatRecord.MadeAttack] = 0;
        rec[CombatRecord.AttackPhase] = 2;
        FightRules.RecalcAttacksLeft(c, rec, items, fight, effects, cotab: true); // PoD tpov_00a1:0e67
        fight.RateX2 = c[FightRules.BaseAttacksSecondary];
        fight.CalculatingMovement = false;
        effects.Trigger(FightRules.TriggerRate, c, fight);
        c[CreatureField.Attacks + 1] = FightRules.AttacksFromRate(fight.RateX2, fight.RoundCounter); // PoD tpov_00a1:0f85
        rec.InitiativeValue = Initiative(c, surpriseMask, random);
        rec[CombatRecord.Movement] = Movement(c, partyMove, items);
    }

    /// <summary>PoD <c>tpov_00a1:0000</c>'s initiative (Curse's and SotSB's step): in play, 1d6 + the dexterity
    /// adjustment (<c>tpov_00ec:1560</c> = <see cref="FightRules.DexAdjust"/>), at least 1; − 6 when (side + 1) AND the
    /// global byte 0x2D (<paramref name="mask"/>) has a bit set; outside 0..20 it becomes 0. Out of play: 0, no draw.</summary>
    public static sbyte Initiative(EclCharacter c, byte mask, Func<ushort, ushort> random)
    {
        if (c[FightRules.InPlay] == 0)
            return 0;
        sbyte init = (sbyte)(byte)(FightRules.Dice(random, 1, 6) + FightRules.DexAdjust(c[FightRules.Dex]));
        if (init < 1)
            init = 1;
        if ((byte)(((sbyte)c[FightRules.Hostile] + 1) & mask) != 0)
            init = (sbyte)(init - 6);
        if (init < 0 || init > 20)
            init = 0;
        return init;
    }

    /// <summary>
    /// PoD <c>tpov_00ec:12e6</c>(creature), the movement: SotSB's <c>tpov_0151:25ea</c> (<see cref="FightRules.SotsbMovement"/>:
    /// the base +0x137, readied body armour by weight <c>tpov_00ec:0226</c>, the weight cap <c>tpov_00ec:03e2</c>, effects
    /// 0x27 / 0x2A / 0x4A) into +0x1FD; then on the party side (side byte 0) the global byte 0x1B (signed) is added, and a
    /// sum below 1 gives 1 (SotSB: no floor); × 2 (byte) into DS:A7D4, the result.
    /// </summary>
    public static byte Movement(EclCharacter c, byte partyMove, BaseItemTable items)
    {
        FightRules.SotsbMovement(c, 0, items);
        byte m = c[FightRules.Movement];
        if (c[FightRules.Hostile] == 0)
            m = m + (sbyte)partyMove < 1 ? (byte)1 : (byte)(m + partyMove);
        return (byte)(m << 1);
    }
}
