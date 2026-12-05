using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The camp's FIX as Pools of Darkness v1.10 has it (tpov_006b:26f2, docs/re/cotab-fix.md "PoD's FIX"), the POOLS
/// choice of the CAMP FIX option. Two rests: the first heals hit points from the okay clerics' Cure Light Wounds slots
/// and casts their curing spells, the second casts the curing spells still needed. On PoR only Cure Light Wounds
/// (level 1), Cure Blindness and Remove Curse (level 3) exist for the party: PoD's Cure Serious and Critical Wounds,
/// Neutralize Poison, Raise Dead, Heal, Resurrection, Restoration and Stone to Flesh need cleric levels 4–7 (or
/// magic-user level 6), which PoR has no slots for, so their counts are 0 and their branches never run. PoR record
/// offsets (PoD's in brackets): status 0x10C [0x1ED], Wisdom 0x12 [0x15], known spells 0x32 + id [0xB2 + id], cleric
/// slots 0xB2 / 0xB4 of levels 1 and 3 [0x17D / 0x17F]; the spell ids (3, 37, 43) and the effect ids (blind 0x21,
/// Bestow Curse 0x24) are the same in both games.
/// </summary>
public sealed partial class CampFix
{
    /// <summary>PoR's (and PoD's) ids of the curing spells FIX casts on PoR.</summary>
    public const byte CureBlindness = 37, RemoveCurse = 43;

    /// <summary>The effects they cure: blindness 0x21, Bestow Curse 0x24.</summary>
    public const byte Blind = 0x21, Cursed = 0x24;

    private static readonly CreatureRef Wisdom = CreatureField.Abilities + 2;

    /// <summary>The POOLS choice (set by the Client): <see cref="Run"/> runs <see cref="RunPools"/> instead of Curse's.</summary>
    public Func<bool> Pools { get; set; } = () => false;

    /// <summary>The effect engine for the cures' removals (null: the records are dropped without their handlers).</summary>
    public EffectHandlers? Effects { get; set; }

    /// <summary>The cures' messages. PoD prints the member's name and its own text with a pause; ours raises PoR's spell
    /// events for the same cures (<see cref="EffectEvent.SpellBlindnessCured"/>, the remove-curse routine's own).</summary>
    public Action<EclCharacter, EffectEvent>? Said { get; set; }

    private static bool Knows(EclCharacter c, byte spell) => c[CampSpells.Known + spell] != 0;
    private static byte Slots1(EclCharacter c) => c[CampSpells.SlotBase + 1];
    private static byte Slots3(EclCharacter c) => c[CampSpells.SlotBase + 3];

    /// <summary>The words the cure step spends: the capacity, then the pool [bp−2], Remove Curse [bp−0x13], Cure
    /// Blindness [bp−0x17].</summary>
    public sealed class PoolsCounts
    {
        public int Pool, RemoveCurse, CureBlindness;
    }

    /// <summary>
    /// tpov_006b:26f2. Nothing when the area forbids magic (PoD's zone byte [DS:87F8]+1, the "cannot cast spells in this
    /// area" test of tpov_006b:03be; PoR's $49E5, Curse's $4BE5: user, s119) or no HP are missing (:1b34). Else: the capacity and the spell counts
    /// (:189f), the rest time kept and set (:1b93), the quiet rest without spell preparation (DS:AE64 = 1); interrupted,
    /// it returns true. Else the dice (:1a4e), the cures (:20c8), the HP handed out (:1f85), the party list
    /// (<paramref name="healed"/>), the rest time put back; then the second round: the needs counted (:25bd), its spells
    /// and rest time (:1d63), the quiet rest again (interrupted: true), the cures again, the list, the rest time back.
    /// </summary>
    public bool RunPools(ICampRestUi ui, Action? healed = null)
    {
        if (Rest.Memory.Read(CampSpells.NoMagicCell(Rest.Memory)) != 0 || Missing() == 0)
            return false;
        var n = new PoolsCounts();
        Capacity(n);
        var kept = (ushort[])Rest.State.RestTime.Clone();
        int dice = PoolsRestMinutes(n.Pool, out ushort minutes);
        SetRestTime(minutes);
        if (Rest.Run(ui, quiet: true, prepare: false))
            return true;
        n.Pool = 0; // the program never clears the capacity word before the dice: fixed (original-bugs.md)
        for (int i = 0; i < dice; i++)
            n.Pool += FightRules.Dice(random, 1, 8);
        n.Pool &= 0xFFFF;
        Cures(n);
        HandOut(ref n.Pool);
        healed?.Invoke();
        kept.CopyTo(Rest.State.RestTime, 0);
        SetRestTime(SecondRound(n));
        if (Rest.Run(ui, quiet: true, prepare: false))
            return true;
        Cures(n);
        healed?.Invoke();
        kept.CopyTo(Rest.State.RestTime, 0);
        return false;
    }

    /// <summary>
    /// tpov_006b:189f: per okay member, 9 per level 1 slot into the capacity [bp−2] when it knows Cure Light Wounds (PoD
    /// also 17 per level 4 slot for Cure Serious, 27 per level 5 for Cure Critical, 50 per level 6 for Heal); its level 3
    /// slots into Remove Curse's count when it knows Remove Curse, and into Cure Blindness's when it knows that. The
    /// capacity word is also the pool the dice are added to (:1a4e) and the HP are handed out from (:1f85): the program
    /// never clears it in between, so the party got the capacity on top of the dice. Fixed (docs/re/original-bugs.md):
    /// <see cref="RunPools"/> starts the pool at 0 before the dice, so a slot heals 1d8, as Curse's.
    /// </summary>
    public void Capacity(PoolsCounts n)
    {
        foreach (var c in Party)
        {
            if (!CanCast(c))
                continue;
            if (Knows(c, CureLight))
                n.Pool += Slots1(c) * 9;
            if (Knows(c, RemoveCurse))
                n.RemoveCurse += Slots3(c);
            if (Knows(c, CureBlindness))
                n.CureBlindness += Slots3(c);
        }
        n.Pool &= 0xFFFF;
    }

    /// <summary>
    /// tpov_006b:1b93: per okay member with Wisdom above 3, its level 1 slots go to the Cure Light Wounds dice count and
    /// give 15 minutes each (PoD also druid level 2 × 30 and levels 4, 5, 6 × 60, 75, 90, with their dice); the longest
    /// member's minutes are the time, with no base hours (Curse had 4 or 6). When the party misses fewer HP than the
    /// capacity, the time is divided by (capacity div missing), a 16-bit word (never 0 there). Returns the dice count.
    /// The program keeps the per-level minutes of the member before for a member that does not qualify; as the longest
    /// is kept, that changes nothing.
    /// </summary>
    public int PoolsRestMinutes(int capacity, out ushort minutes)
    {
        int dice = 0;
        ushort longest = 0;
        foreach (var c in Party)
        {
            if (!CanCast(c) || c[Wisdom] <= 3)
                continue;
            dice += Slots1(c);
            ushort m = (ushort)(Slots1(c) * 15);
            if (longest < m)
                longest = m;
        }
        ushort missing = Missing();
        if (missing != 0 && missing < (ushort)capacity)
            longest = (ushort)(longest / ((ushort)capacity / missing));
        minutes = longest;
        return dice;
    }

    /// <summary>The end of :1b93 / :1d63: hours = m div 60, ten minutes = (m mod 60) div 10, minutes = m mod 10.</summary>
    private void SetRestTime(ushort m)
    {
        var t = Rest.State.RestTime;
        t[CampTime.Hours] = (ushort)(m / 60);
        t[CampTime.TenMinutes] = (ushort)(m % 60 / 10);
        t[CampTime.Minutes] = (ushort)(m % 10);
    }

    /// <summary>
    /// tpov_006b:20c8, per member in party order (the branches PoR reaches): with Remove Curse left and the member
    /// cursed (0x24), the remove-curse routine (tpov_00bb:3336 with the member; PoR's 0x29558: the curse effect goes),
    /// its message, one fewer; then with Cure Blindness left and the member blind (0x21), the blindness removed, its
    /// message, one fewer. Three faults of the program are fixed (docs/re/original-bugs.md, all seen in DOSBox-X s80):
    /// it removed the blindness of, and named, the current character (DS:9CEE) instead of the member; it never counted
    /// Cure Blindness down; and its Remove Curse tests effect 0x24 but its remove-curse routine takes away 0x2B (and
    /// cursed items), so the member keeps the curse after "is relieved of a curse". Ours removes PoR's curse 0x24.
    /// </summary>
    public void Cures(PoolsCounts n)
    {
        foreach (var c in Party)
        {
            if (n.RemoveCurse > 0 && c.HasEffect(Cursed))
            {
                TempleRules.RemoveCurse(c, Effects, Said);
                n.RemoveCurse--;
            }
            if (n.CureBlindness > 0 && EffectHandlers.FindEffect(c, Blind) is { } node)
            {
                if (Effects is not null)
                    Effects.RemoveEffect(c, Blind, node);
                else
                    c.Effects.Remove(node);
                Said?.Invoke(c, EffectEvent.SpellBlindnessCured);
                n.CureBlindness--;
            }
        }
    }

    /// <summary>
    /// tpov_006b:25bd and :1d63: the needs counted over every member (cursed, blind; PoD also drained, dead, stoned,
    /// poisoned and enfeebled), the okay members' level 3 slots added again to Remove Curse's and Cure Blindness's
    /// counts (no known-spell test this time), and the minutes 45 × min(blind, Cure Blindness) + 45 × min(cursed,
    /// Remove Curse) (PoD's other terms are 0 on PoR).
    /// </summary>
    public ushort SecondRound(PoolsCounts n)
    {
        int blind = 0, cursed = 0;
        foreach (var c in Party)
        {
            if (c.HasEffect(Blind))
                blind++;
            if (c.HasEffect(Cursed))
                cursed++;
        }
        foreach (var c in Party)
            if (CanCast(c))
            {
                n.RemoveCurse += Slots3(c);
                n.CureBlindness += Slots3(c);
            }
        return (ushort)(45 * Math.Min(blind, n.CureBlindness) + 45 * Math.Min(cursed, n.RemoveCurse));
    }
}
