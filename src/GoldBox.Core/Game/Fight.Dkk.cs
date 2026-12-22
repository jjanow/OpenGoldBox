using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Death Knights of Krynn v1.10's fight where it is neither Champions' nor Pools of Darkness's: the top level
/// <c>tpov_004b:00ec</c> is PoD's <c>tpov_005f:010e</c> (the turns stop in mid-round once a side is empty, the ageing and
/// the clean-up at the end) on Champions' creatures; no death-throes list. docs/re/dkk-combat.md.
/// </summary>
public sealed partial class Fight
{
    /// <summary>The knights' leadership told the player: (knight, the one now under the player's command), the first pair
    /// only (<c>tpov_0089:4acf</c>: the box is drawn once). The combat screen shows it as the fight is attached.</summary>
    public (EclCharacter Knight, EclCharacter Led)? DkkLeadershipShown { get; set; }

    /// <summary>The attack's lines (<c>tpov_0089:0230</c>): of a creature with bit 8 of its type byte (+0x7B) only "goes down"
    /// is said, not that it is dying or killed.</summary>
    public static bool DkkSilentDeath(EclCharacter c) =>
        ReferenceEquals(c.Layout, CreatureLayout.Dkk) && (c[CreatureField.TypeByte] & 8) != 0;

    /// <summary>
    /// The loop body of <c>tpov_004b:00ec</c>: the team count (<c>tpov_00cf:28bb</c>), the round start of every creature in
    /// list order (<see cref="BeginRoundDkk"/>), the surprise cell [DS:8C31] + 0x2CB ($7ECB) cleared, the order
    /// <c>tpov_004b:0601</c> (<see cref="FightRules.TurnOrderSotsb"/>, compared, the same rule), the turns with PoD's stop
    /// (<see cref="TurnsPod"/>; the turn <c>tpov_004b:076c</c> is Champions'), the end of round <c>tpov_004b:0ed0</c>
    /// (<see cref="EndOfRoundPod"/>).
    /// </summary>
    private void RoundDkk(out bool done)
    {
        FightRules.CountTeams(List, State);
        foreach (var c in List)
            BeginRoundDkk(c);
        EncounterHost.WriteCell(Memory, FightRules.SurpriseCell, 0);
        bool stopped = TurnsPod(FightRules.TurnOrderSotsb(List, c => Record(c).InitiativeValue, Random));
        EndOfRoundPod(out done, stopped);
    }

    /// <summary>
    /// <c>tpov_0089:0000</c>, the round start of one creature: Champions' steps, cast allowed from the probe
    /// (<see cref="CombatMap.CastBlockedDkk"/>), and no sweep budget: the record has no sweep level and nothing gives combat
    /// +5 a value but the attacks, which clear it (so the sweep <c>tpov_0089:0eaf</c> never runs). The movement is
    /// <see cref="FightRules.DkkMovement"/>.
    /// </summary>
    internal void BeginRoundDkk(EclCharacter c)
    {
        var rec = Record(c);
        rec[CombatRecord.SpellCast] = 0;
        rec[CombatRecord.CastAllowed] = (byte)(Geometry is CombatMap map && map.CastBlockedDkk(c) ? 0 : 1);
        rec[CombatRecord.ItemUseAllowed] = 1;
        rec[CombatRecord.MadeAttack] = 0;
        rec[CombatRecord.AttackPhase] = 2;
        FightRules.RecalcAttacksLeft(c, rec, Items, State, Effects, cotab: true); // tpov_0089:0d69
        State.RateX2 = c[FightRules.BaseAttacksSecondary];
        State.CalculatingMovement = false;
        Effects.Trigger(FightRules.TriggerRate, c, State);
        c[CreatureField.Attacks + 1] = FightRules.AttacksFromRate(State.RateX2, State.RoundCounter);
        rec.InitiativeValue = FightRules.Initiative(c, Memory, Random);
        rec[CombatRecord.Movement] = DkkMovement(c);
    }

    /// <summary><see cref="FightRules.DkkMovement"/> with the area's byte ($7F72).</summary>
    internal byte DkkMovement(EclCharacter c) =>
        FightRules.DkkMovement(c, (byte)EncounterHost.ReadCell(Memory, FightRules.PartyMoveCell), Items);

    /// <summary>
    /// The end of <c>tpov_004b:00ec</c>: when an age changed (DS:C463, <see cref="EffectHandlers.SotsbCell7D44"/>) the ageing
    /// <c>tpov_004b:0264</c> (<see cref="DkkAging"/>), then the clean-up <c>tpov_004b:0000</c>: a creature with effect 0x0B
    /// that is still okay has fled (3) while two or more enemies stand, and every creature loses the dropped effects
    /// (<c>tpov_00c5:140c</c>).
    /// </summary>
    internal void EndDkk()
    {
        if (Effects is EffectHandlers { SotsbCell7D44: not 0 } age)
        {
            SotsbAging.AfterFight(List, age.SotsbCalls, SotsbAgingPage, c => DkkAging.Test(c, Record(c)));
            age.SotsbCell7D44 = 0;
        }
        foreach (var c in List)
        {
            if (c.HasEffect(PodFledEffect) && c[FightRules.Status] == (byte)CreatureStatus.Okay && State.TeamCount[1] > 1)
                c[FightRules.Status] = (byte)CreatureStatus.Fled;
            if (PodDropSeam is { } drop)
                drop(c);
            else if (Effects is EffectHandlers fx)
                fx.RemoveEffectsHp0(c); // tpov_00c5:140c
        }
    }

    /// <summary>The factor of a backstab (<c>tpov_0089:014f</c>): ((thief level - 1) shr 2) + 2, the current level only
    /// (Champions adds an old class's).</summary>
    private static byte DkkBackstabTimes(EclCharacter attacker) => (byte)(((byte)(attacker[FightRules.ThiefLevel] - 1) >> 2) + 2);
}

/// <summary>Death Knights v1.10's age limits after a fight (<c>tpov_004b:0264</c>): race byte 0x20, age word 0x26; above the
/// limit the creature dies of age, within its last ten years a warning. Race 7 (monsters) has none.</summary>
public static class DkkAging
{
    /// <summary>The highest age by race 0..6.</summary>
    public static readonly ushort[] Limits = [1600, 1600, 325, 525, 525, 199, 120];

    public static SotsbAging.Verdict Test(EclCharacter c, CombatRecord rec)
    {
        int race = c[CreatureField.Race];
        if ((sbyte)c[CreatureField.Status] >= 6 || rec[CombatRecord.NotParty] == 1 || race >= Limits.Length)
            return SotsbAging.Verdict.None;
        ushort age = c.Word(CreatureField.Age);
        return age > Limits[race] ? SotsbAging.Verdict.Dies
            : age > Limits[race] - 10 ? SotsbAging.Verdict.Warning : SotsbAging.Verdict.None;
    }
}

/// <summary>Death Knights v1.10's leadership (<c>tpov_0089:4acf</c>, the chance <c>:4a25</c>), run before the fight's start: PoD's
/// <see cref="PodLeadership"/> with a knight (level byte 0x4C) for the paladin and the knight's order (byte 0x22) for the
/// level.</summary>
public static class DkkLeadership
{
    /// <summary>The knight's level is the eighth (byte 0x4C); Charisma is the current byte 0x1B.</summary>
    public const int Knight = 7, Charisma = 0x1B;

    /// <summary>
    /// Every creature is under the computer (autocombat) but the party's own characters. Then each okay knight of the
    /// party, for each okay party NPC still under the computer with Intelligence above 3: 1d100 below the chance puts it
    /// under the player. Returns the first pair (the box the program shows), or null.
    /// </summary>
    public static (EclCharacter Knight, EclCharacter Led)? Apply(IReadOnlyList<EclCharacter> list, Func<ushort, ushort> random)
    {
        foreach (var c in list)
            c[CreatureField.AutoCombat] = (byte)(c[FightRules.Hostile] != 0 || c[CreatureField.Npc] > 0x7F ? 1 : 0);
        (EclCharacter, EclCharacter)? first = null;
        foreach (var k in list)
        {
            if (k[FightRules.Hostile] != 0 || k[CreatureField.Npc] > 0x7F || (sbyte)k[CreatureField.Levels + Knight] <= 0 ||
                k[FightRules.Status] != 0)
                continue;
            foreach (var n in list)
            {
                if (n[FightRules.Hostile] != 0 || n[CreatureField.Npc] <= 0x7F || n[CreatureField.AutoCombat] == 0 ||
                    n[FightRules.Status] != 0 || n[CombatRules.Int] <= 3 || FightRules.Dice(random, 1, 100) >= Chance(k))
                    continue;
                first ??= (k, n);
                n[CreatureField.AutoCombat] = 0;
            }
        }
        return first;
    }

    /// <summary><c>tpov_0089:4a25</c>: 20, 40 or 80 by order (another order leaves the program's byte unset: 0 here) and 5 for
    /// each point of Charisma above 13.</summary>
    public static int Chance(EclCharacter knight)
    {
        int order = knight[CreatureField.KnightOrder] switch { 1 => 20, 2 => 40, 3 => 80, _ => 0 };
        byte cha = knight.Record[Charisma];
        return order + (cha < 14 ? 0 : (byte)((cha - 13) * 5));
    }
}
