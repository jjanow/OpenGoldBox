using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Secret of the Silver Blades v1.3's monster AI (overlay unit <c>tpov_0090</c>, docs/re/sotsb-party.md §8), taken when
/// <see cref="Fight.Sotsb"/> is set (the kit's <see cref="Fight.Program"/> stays <see cref="FightProgram.Cotab"/>). The unit
/// is Curse's <c>tpov_005a</c> routine for routine; where SotSB's code differs from Curse's the branch is here, every
/// other routine is Curse's on the SotSB record (<see cref="CreatureLayout.Sotsb"/>):
/// the turn <c>:000f</c> (Curse <c>:004b</c>; no turn undead), the cast <c>:0544</c> (<see cref="CastSpellSotsb"/>), morale
/// <c>:12ac</c> (no effect removal; SotSB's movement), the weapon worth <c>:1439</c>, the readying <c>:1544</c> and the
/// step test <c>:06bb</c> (<see cref="CanStepSotsb"/>, lane B).
/// Read and matched under emulation: <c>tools/scripts/sotsb_ai_oracle.py</c> (SotsbAiProgramTests).
/// </summary>
public sealed partial class MonsterAi
{
    /// <summary><c>tpov_0090:0544</c> lists the memorised bytes 0x1E + 1 .. 0x1E + 0x4A (slot 0 not read, as Curse's;
    /// ours reads it, original-bugs.md, <see cref="SpellListAsProgram"/>).</summary>
    public const int SotsbSpellsLast = 0x4A;
    /// <summary>Feeblemind (<c>tpov_0151:28c8(c, 0x44)</c>): a creature carrying it casts nothing in an AI turn.</summary>
    public const byte SotsbFeeblemind = 0x44;

    /// <summary>
    /// <c>tpov_0090:0544</c>, SotSB's AI cast (Curse <c>tpov_005a:060b</c>). Nothing, and no dice, unless the combat
    /// record's may-cast byte (+0x16, <see cref="CombatRecord.SotsbMayCast"/>) and cast allowed (+1) are both set and the
    /// creature carries no Feeblemind (0x44). Then the memorised bytes 0x1F..0x68 (slots 1..0x4A) that are not 0 are
    /// listed; an empty list clears +0x16 (the creature is not looked at again this fight) and ends the routine, still
    /// with no dice. Otherwise Curse's passes: 1d7, priority 7, 6, … with up to three tries of 1d(count) each, for an NPC
    /// (0xFF &gt; 0x7F) or with quick magic on, and enemies left (DS:87CC[side]); the pick is cast (<c>tpov_00c9:2558</c>,
    /// ai = 1). The program lists every byte above 0, so a spell still to be memorised (id + 0x80) can be picked; fixed
    /// as in PoR and Curse (s50, original-bugs.md): the list holds 1..0x7F only.
    /// </summary>
    public bool CastSpellSotsb(Fight f, EclCharacter c)
    {
        var rec = f.Record(c);
        if (rec[CombatRecord.SotsbMayCast] == 0 || rec[CombatRecord.CastAllowed] == 0)
            return false;
        if (c.HasEffect(SotsbFeeblemind))
            return false;
        var spells = new List<byte>();
        for (int i = SpellListAsProgram ? 1 : 0; i <= SotsbSpellsLast; i++)
            if (c[SpellsFirst + i] is > 0 and < 0x80)
                spells.Add(c[SpellsFirst + i]);
        if (spells.Count == 0)
        {
            rec[CombatRecord.SotsbMayCast] = 0;
            return false;
        }
        int chosen = 0, priority = 7;
        byte n = D(f, 7);
        if ((c[CombatRules.Npc] > 0x7F || f.State.QuickMagic) && f.State.TeamCount[EnemySide(c)] > 0)
            for (int j = 1; j <= n && chosen == 0; j++, priority--)
                for (int k = 1; k < 4 && chosen == 0; k++)
                {
                    byte s = spells[D(f, (byte)spells.Count) - 1];
                    if (DecideCast(f, c, s, priority))
                        chosen = s;
                }
        return chosen > 0 && f.Spells.CastAuto(f, c, chosen);
    }

    /// <summary>
    /// <c>tpov_0090:1439</c>, SotSB's weapon worth (Curse <c>tpov_005a:1535</c>): Curse's sum (dice × sides, + 8 × plus,
    /// + 2 × small bonus, ammunition weapons + 2 × (rate − 1), one-handed + 3) with no type-0x55 branch, and 0 when the
    /// hands used (0x199) plus the weapon's are above <b>2</b> (Curse 3): the readying <c>:1544</c> has taken off only the
    /// weapon's hands, so a shield or second item in the off hand still counts. Also 0 for an item of kind 0x84 whose
    /// 0x3D low four bits are not the creature's alignment (0x120), for 0x3D = 0x53 and for a cursed item.
    /// </summary>
    public static byte WeaponPrioritySotsb(BaseItemTable items, EclCharacter c, byte[] item, byte handsUsed)
    {
        int t = item[0x2E];
        byte B(int k) => items[t, k];
        byte p = (byte)(B(9) * B(10));
        if ((sbyte)item[CombatRules.ItemPlus] > 0)
            p = (byte)(p + (sbyte)item[CombatRules.ItemPlus] * 8);
        if ((sbyte)B(11) > 0)
            p = (byte)(p + (sbyte)B(11) * 2);
        if ((B(BaseItemTable.Flags) & 8) != 0)
            p = (byte)(p + (B(BaseItemTable.RateOfFire) - 1) * 2);
        if (B(1) < 2)
            p = (byte)(p + 3);
        if (handsUsed + B(1) > 2)
            p = 0;
        if (item[0x3E] == 0x84 && (item[0x3D] & 0xF) != c[Alignment])
            p = 0;
        if (item[0x3D] == 0x53)
            p = 0;
        if (item[0x36] != 0)
            p = 0;
        return p;
    }

    /// <summary>The effect that draws its carrier's attacks to <see cref="FightState.SotsbLure"/> (DS:8E23). Nothing writes DS:8E23 (its two accesses compare it: s160), so the lure never acts.</summary>
    public const byte SotsbLureEffect = 0x5B;

    /// <summary><c>tpov_0151:2b70</c>'s end: for a carrier of 0x5B the first list entry that is the lure (DS:8E23)
    /// changes places with the list's first.</summary>
    public static void SotsbLureFirst(Fight f, EclCharacter c, List<EclCharacter?> list)
    {
        if (f.State.SotsbLure is not { } lure || !c.HasEffect(SotsbLureEffect))
            return;
        int i = list.FindIndex(x => ReferenceEquals(x, lure));
        if (i > 0)
            (list[0], list[i]) = (list[i], list[0]);
    }

    /// <summary><c>tpov_00c9:3bf1</c>'s test: the carrier has 0x5B and the list's first is the lure.</summary>
    private static bool SotsbLureListed(Fight f, EclCharacter c, List<EclCharacter?> list) =>
        f.State.SotsbLure is { } lure && list.Count > 0 && ReferenceEquals(list[0], lure) && c.HasEffect(SotsbLureEffect);

    /// <summary><c>tpov_00c9:2ae2</c> / <c>tpov_0151:25ea</c>: SotSB's movement (<see cref="FightRules.SotsbMovement"/>)
    /// with the party modifier [DS:67CA] + 0x6E4 ($7F72), which morale compares (<c>tpov_0090:12ac</c>).</summary>
    private static int SotsbMove(Fight f, EclCharacter c) =>
        FightRules.SotsbMovement(c, f.Memory.Read(FightRules.CotabPartyMoveCell), f.Items);

    // ---- The step test tpov_0090:06bb (lane B, s156) ----

    /// <summary>The effects that let a creature into a Stinking Cloud square (0x1D) at no extra cost in SotSB's step test
    /// (<c>tpov_0151:28c8</c> searches, in this order).</summary>
    public static readonly byte[] SotsbCrossStinking = [0x1E, 0x3F, 0x39, 0x63];

    /// <summary>The effect that lets a creature of highest level under 7 into a Cloudkill square (0x1B).</summary>
    public const byte SotsbCrossCloudkill = 0x63;

    /// <summary>
    /// <c>tpov_0090:06bb</c>(var edge, base direction, attempt, creature) after the scan (<paramref name="probe"/>,
    /// <see cref="CombatMap.ProbeSotsb"/>, in direction (DS:032C + 5 × combat +0x15 + attempt + base) mod 8): terrain 0 →
    /// edge, no; a cost byte of 0xFF → no; need = cost × 3 on a diagonal (odd direction), × 2 otherwise (a byte); another
    /// creature there or need not below the movement left (+6) → no. A Stinking Cloud square (0x1D) needs movement + 1
    /// unless the creature has one of <see cref="SotsbCrossStinking"/>, is forced to flee (+0x10) or makes a saving throw
    /// (<c>tpov_0145:1137(0, 0)</c>, rolled only when the rest let it come to that); a Cloudkill square (0x1B) needs
    /// movement + 1 when the highest level (+0xEE, signed) is under 7, no effect 0x63 and not forced to flee. Yes when
    /// need ≤ movement. Curse's test with other ids: Curse crosses 0x1E with 0x20, 0x1E, 0x6F, 0x7D, 0x81, 0x3F and
    /// 0x1C with 0x81, 0x6F, 0x85 and also stops for 0x7D.
    /// </summary>
    public static bool CanStepSotsb(Fight f, EclCharacter c, int dir, CombatMap.CotabProbe probe, Func<int, byte> cost, out bool edge)
    {
        edge = false;
        var rec = f.Record(c);
        if (probe.Terrain == 0)
        {
            edge = true;
            return false;
        }
        byte k = cost(probe.Terrain);
        if (k == 0xFF)
            return false;
        byte need = (byte)(k * ((dir & 1) != 0 ? 3 : 2));
        byte move = rec[CombatRecord.Movement];
        if (probe.Slot != 0 || need >= move)
            return false;
        if (probe.Has1E && !SotsbCrossStinking.Any(c.HasEffect) && rec[ForcedFlee] == 0 && !SavingThrowCotab(f, c, 0, 0))
            need = (byte)(move + 1);
        if (probe.Has1C && (sbyte)c[CreatureField.LevelHighest] < 7 && !c.HasEffect(SotsbCrossCloudkill) && rec[ForcedFlee] == 0)
            need = (byte)(move + 1);
        return need <= move;
    }
}
