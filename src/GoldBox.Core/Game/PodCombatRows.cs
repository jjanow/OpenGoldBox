using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// PoD's combat rows of unit <c>tpov_00ec</c> (docs/re/pod-combat-ai.md section 23) the fight's aim, attacks and
/// effects call: the readied items, the ranged weapon tests, the ammunition, the helpless test, the end of a creature's
/// actions, the damage, the team count. Confirmed by <c>tools/scripts/pod_combat_rows_oracle.py</c>
/// (PodCombatRowsProgramTests). The distance PoD <c>tpov_00ec:2c22</c> and the direction PoD <c>tpov_00ec:36c5</c> are
/// <see cref="CombatMap.DistancePod"/> and <see cref="CombatMap.DirectionTowardPod(EclCharacter, EclCharacter)"/>.
/// </summary>
public static class PodCombatRows
{
    /// <summary>Record +0x1FC: hit points; +0x1ED: status; +0x1EE: in play; +0x1EF: side.</summary>
    public const int Hp = 0x1FC, Status = 0x1ED, InPlay = 0x1EE, Side = 0x1EF;
    /// <summary>PoD's arrow type and its two bolt types (the readied pointers +0x1D7 / +0x1DB, PoD <c>tpov_00ec:0ebf</c>).</summary>
    public const byte ArrowType = 0x1E, BoltType = 0x0C, BoltType2 = 0x4A;
    /// <summary>DS:400E..4011: the effects that make a creature helpless (PoD <c>tpov_00ec:0e7a</c>): Curse's four.</summary>
    public static readonly byte[] HelplessEffects = [0x1F, 0x33, 0x34, 0x35];

    /// <summary>
    /// The 13 readied pointers +0x1AB + 4k as PoD's stat recalculation <c>tpov_00ec:0ebf</c> rebuilds them: all nil,
    /// then for each readied item (+0x34 not 0) in list order its base slot (base item table byte 0) below 9 → that slot
    /// (a later item wins); 9 → the first ring (+0x1CF) when nil, else the second (+0x1D3) when nil; and, whatever its
    /// slot, type 0x1E → the arrows (+0x1D7), types 0x0C and 0x4A → the bolts (+0x1DB). Slot indices as
    /// <see cref="FightRules.SlotWeapon"/> … <see cref="FightRules.SlotBolts"/>.
    /// </summary>
    public static byte[]?[] Readied(EclCharacter c, BaseItemTable items)
    {
        var slots = new byte[]?[13];
        foreach (var it in c.Items)
        {
            if (it[CombatRules.ItemEquipped] == 0)
                continue;
            byte s = items[it[0x2E], BaseItemTable.Slot];
            if (s < 9)
                slots[s] = it;
            else if (s == 9)
            {
                if (slots[9] is null)
                    slots[9] = it;
                else if (slots[10] is null)
                    slots[10] = it;
            }
            if (it[0x2E] == ArrowType)
                slots[FightRules.SlotArrows] = it;
            if (it[0x2E] is BoltType or BoltType2)
                slots[FightRules.SlotBolts] = it;
        }
        return slots;
    }

    /// <summary>PoD <c>tpov_00ec:3280</c>(creature): a readied weapon whose range (base item table byte 12) is 2 or more.</summary>
    public static bool HasRangedWeapon(EclCharacter c, BaseItemTable items) =>
        Readied(c, items)[FightRules.SlotWeapon] is { } w && items[w[0x2E], BaseItemTable.Range] >= 2;

    /// <summary>PoD <c>tpov_00ec:32c3</c>(creature): a ranged weapon (<see cref="HasRangedWeapon"/>) whose flags (byte 14)
    /// hold both 0x10 and 0x04; Dark Queen (0x248CE) also takes the type 0x43 whatever its flags.</summary>
    public static bool HasThrowableWeapon(EclCharacter c, BaseItemTable items) =>
        ReferenceEquals(c.Layout, CreatureLayout.Dqk) ? CokRecordRules.HasThrowableWeapon(Readied(c, items)[FightRules.SlotWeapon], items) :
        HasRangedWeapon(c, items) &&
        (items[Readied(c, items)[FightRules.SlotWeapon]![0x2E], BaseItemTable.Flags] & 0x14) == 0x14;

    /// <summary>
    /// PoD <c>tpov_00ec:330e</c>(creature, var item), the ammunition (SotSB's <c>tpov_0151:34fd</c>,
    /// <see cref="FightMenu.SotsbFindAmmo"/>): with a readied weapon, flags 0x10 → the weapon; then with 0x08, 0x01 → the
    /// arrows, 0x80 → the bolts (each replaces the pick, even with nil). True when an item was found or the flags are
    /// exactly 0x0A.
    /// </summary>
    public static bool FindAmmo(EclCharacter c, BaseItemTable items, out byte[]? ammo)
    {
        var eq = Readied(c, items);
        ammo = null;
        byte flags = 0;
        if (eq[FightRules.SlotWeapon] is { } w)
        {
            flags = items[w[0x2E], BaseItemTable.Flags];
            if ((flags & 0x10) != 0)
                ammo = w;
            if ((flags & 8) != 0)
            {
                if ((flags & 1) != 0)
                    ammo = eq[FightRules.SlotArrows];
                if ((flags & 0x80) != 0)
                    ammo = eq[FightRules.SlotBolts];
            }
        }
        return ammo is not null || flags == 0x0A;
    }

    /// <summary>PoD <c>tpov_00ec:0e7a</c>(creature): one of <see cref="HelplessEffects"/> in its effect list (each
    /// looked up by PoD <c>tpov_00ec:27c1</c>, the first entry with the id).</summary>
    public static bool IsHelpless(EclCharacter c) => HelplessEffects.Any(c.HasEffect);

    /// <summary>PoD <c>tpov_00ec:2cf6</c>(creature): its actions end: PoD's raw combat +3 (initiative), +0 (the spell),
    /// +6 (guarding) and +5 (movement) := 0; true.</summary>
    public static bool EndActions(CombatRecord rec)
    {
        foreach (int raw in (int[])[3, 0, 6, 5])
            rec[PodCombatRecord.ToModel(raw)] = 0;
        return true;
    }

    /// <summary>
    /// PoD <c>tpov_00ec:2851</c>(damage, creature), what a hit does (Curse <c>tpov_00ed:23d5</c>): past the hit points
    /// by under 10 — and not a creature at 0 left with status 1 — the status becomes 4 when exactly 0 is left, 5 when
    /// below (the amount past, in a fight, into raw combat +0x0D); past by 10 or more, or exactly 0 left from status 1:
    /// 6. A status of 0 or 1 after (the set at CS:2831) keeps the hit points left; any other takes the creature out of
    /// play: in play 0, hit points 0 and, in a fight (<paramref name="inFight"/>, DS:880C = 5), its side's count
    /// (<paramref name="teams"/>, DS:A7CE + side) one less and raw combat +3 := 0.
    /// </summary>
    public static void Damage(EclCharacter c, int damage, CombatRecord? rec, bool inFight, byte[] teams)
    {
        PodRecordView r = c.Record;
        int over = 0;
        int left = 0;
        damage = (ushort)damage;
        if (c.Hp < damage)
            over = damage - c.Hp;
        else
            left = c.Hp - damage;
        if (over < 10 && (left != 0 || r[Status] != 1))
        {
            if (over == 0)
            {
                if (left == 0)
                    r[Status] = 4;
            }
            else
            {
                r[Status] = 5;
                if (inFight && rec is not null)
                    rec[PodCombatRecord.ToModel(0x0D)] = (byte)over;
            }
        }
        else
            r[Status] = 6;
        if (r[Status] is 0 or 1)
        {
            c.Hp = left;
            return;
        }
        r[InPlay] = 0;
        c.Hp = 0;
        if (inFight)
        {
            int side = (sbyte)r[Side];
            if (side is >= 0 and < 2)
                teams[side]--;
            if (rec is not null)
                rec[PodCombatRecord.ToModel(3)] = 0;
        }
    }

    /// <summary>PoD <c>tpov_00ec:2a17</c>: the team counts DS:A7CE / A7CF := 0, then each creature in play of the list
    /// counted on its side (+0x1EF).</summary>
    public static void CountTeams(IEnumerable<EclCharacter> list, byte[] teams)
    {
        teams[0] = teams[1] = 0;
        foreach (var c in list)
            if (c.PoolsRecord[InPlay] != 0 && (sbyte)c.PoolsRecord[Side] is >= 0 and < 2 and var s)
                teams[s]++;
    }
}
