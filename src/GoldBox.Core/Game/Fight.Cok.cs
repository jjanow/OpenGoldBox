using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>Champions of Krynn v1.2's fight where it is not Curse's (<see cref="FightKit.Cok"/>).</summary>
/// <remarks>
/// The fight's top level <c>tpov_0058:0172</c> (docs/re/cok-combat.md "The fight's loop") against Curse's
/// <c>tpov_0057:0100</c>: before the first round every creature runs trigger 0x18 (<see cref="StartRoundsCok"/>), and a
/// round takes its turns from an order built once (<c>tpov_0058:02a0</c>, SotSB's <c>tpov_0089:0741</c>) where Curse
/// picks the next creature each time; after every turn the death-throes list runs (<c>tpov_00db:2375</c>,
/// <see cref="RunCokDeathThroes"/>). The turn itself (<c>tpov_0058:040b</c>) and the end of round
/// (<c>tpov_0058:0b6d</c>) are Curse's (<c>tpov_0057:0281</c>, <c>tpov_0057:09b3</c>; compared, the same code on
/// CoK's record offsets).
/// </remarks>
public sealed partial class Fight
{
    /// <summary>Champions of Krynn's fight (<see cref="FightKit.Cok"/>): Curse's routines with CoK's variants.</summary>
    public bool Cok { get; init; }

    /// <summary>Death Knights of Krynn v1.10 (backlog step 5): set together with <see cref="Cok"/>, whose routines run where the
    /// two programs agree; a test for a Death Knights difference comes before the Champions one.</summary>
    public bool Dkk { get; init; }

    /// <summary>CoK's trigger before the first round (<c>tpov_0058:0172</c>: <c>tpov_00db:057c</c>(c, 0x18) for every
    /// creature in list order, whether or not a side is already empty).</summary>
    public const int CokTriggerFightBegun = 0x18;

    /// <summary>CoK's status of a creature whose death throes are pending (<c>tpov_0065:1f97</c> stores 10;
    /// <c>tpov_00db:2375</c> spares such creatures and makes them dead, 6).</summary>
    public const byte CokStatusDeathThroes = 10;

    /// <summary>The death-throes list's size (DS:6B41, 4 bytes an entry from 1; <c>tpov_0065:1f97</c> keeps at most
    /// 0x14, a further one overwrites nothing and the count stays 0x14).</summary>
    public const int CokDeathThroesSlots = 0x14;

    private readonly List<EclCharacter> _cokDeathThroes = [];

    /// <summary>Display hook (no game state): <c>tpov_00db:2375</c>'s text for a creature whose death throes go off
    /// (<c>tpov_00e6:1883</c>(1, 10, CS:236B, c): its name and the explosion text, row 10, the pause).</summary>
    public Action<EclCharacter>? CokDeathThroesShown { get; set; }

    /// <summary>Display hook (no game state): the dying creature has left the map after its death throes
    /// (<c>tpov_0116:0e08</c>: the downed picture on its last square, the body sound and the pause).</summary>
    public Action<EclCharacter>? CokDeathThroesEnded { get; set; }

    /// <summary>The creatures waiting in the death-throes list (DS:6B41, count DS:6B95).</summary>
    public IReadOnlyList<EclCharacter> CokDeathThroes => _cokDeathThroes;

    /// <summary>
    /// DS:71A7, the kender who yelled this fight (<see cref="CokYell"/>): cleared when the fight starts
    /// (<c>tpov_005e:1c58</c>), compared by the target search <c>tpov_0088:3f9f</c>
    /// (<see cref="MonsterAi.AcquireTarget"/>: taken on the first try, without the roll) and the enemy count <c>tpov_00e6:26e2</c>. While it is
    /// set the menu offers no Yell (<c>tpov_0058:08d5</c>). Kept on the map too (<see cref="CombatMap.CokYeller"/>):
    /// the enemy count <c>tpov_00e6:26e2</c> puts it first for a creature with effect 0x5B.
    /// </summary>
    public EclCharacter? CokYeller
    {
        get => _cokYeller;
        set
        {
            _cokYeller = value;
            if (Geometry is CombatMap map)
                map.CokYeller = value;
        }
    }
    private EclCharacter? _cokYeller;

    /// <summary>The effect a yell gives (<c>tpov_00db:0023</c>: id 0x5B, permanent, parameter 0xFF; its handler, CoK's
    /// <c>tpov_0065:2cad</c>, is the effect table's).</summary>
    public const byte CokYellEffect = 0x5B;

    /// <summary>The kender race (+0x5A = 5): the race the menu offers Yell to.</summary>
    public const byte CokKenderRace = 5;

    /// <summary>
    /// The yell (<c>tpov_00db:0023</c>, the menu's 'Y' in <c>tpov_0058:0573</c>; the caller then ends the actions):
    /// DS:71A7 = the yeller; every creature in list order that is okay (status 0), has Intelligence (+0x13) above 3, is
    /// on the other side (+0x18A differs), is not helpless (<c>tpov_00e6:0cdb</c>) and fails its saving throw
    /// (<c>tpov_00db:113a</c>(bonus 0, type 4)) gets effect 0x5B through the effect add <c>tpov_00db:20f7</c> (permanent,
    /// parameter 0xFF, no save test) with the text "wants to kill " + the yeller's name (the shell composes it from
    /// <see cref="CokYelled"/>). Returns the creatures that got it.
    /// </summary>
    public List<EclCharacter> CokYell(EclCharacter yeller)
    {
        CokYeller = yeller;
        var got = new List<EclCharacter>();
        if (Effects is not EffectHandlers h)
        {
            Diagnostics.Add("(b) a host without the effect engine: nobody taunted");
            return got;
        }
        // CoK's save tpov_00db:113a(creature, type 4, bonus 0) through the engine's save
        foreach (var c in CokYellTargets(List.ToList(), yeller, c => h.SavingThrow(c, 4, 0)))
        {
            h.AddEffectWithMessage(c, CokYellEffect, 0, 0xFF, false, 0, false, EffectEvent.EffectGained);
            CokYelled?.Invoke(c, yeller);
            got.Add(c);
        }
        return got;
    }

    /// <summary>
    /// <c>tpov_00db:0023</c>'s walk: in list order, each creature that is okay (status 0), has Intelligence above 3, is on
    /// another side than <paramref name="yeller"/> and is not helpless (<c>tpov_00e6:0cdb</c>, the ids DS:200C..200F =
    /// <see cref="FightRules.HelplessEffects"/>) rolls its save (<paramref name="saves"/>, called in that order, only for
    /// those); one that fails is yielded, before the next creature's save (the caller adds the effect there).
    /// Oracle: tools/scripts/cok_yell_oracle.py (CokYellTests).
    /// </summary>
    public static IEnumerable<EclCharacter> CokYellTargets(IEnumerable<EclCharacter> list, EclCharacter yeller,
        Func<EclCharacter, bool> saves)
    {
        foreach (var c in list)
        {
            if (c[FightRules.Status] != 0 || c[CombatRules.Int] <= 3 || c[FightRules.Hostile] == yeller[FightRules.Hostile]
                || FightRules.IsHelpless(c))
                continue;
            if (saves(c))
                continue;
            yield return c;
        }
    }

    /// <summary>Display hook (no game state): a creature got the yell's effect; the program's text is the creature's
    /// name, "wants to kill " and the yeller's name (<c>tpov_00db:0023</c>, CS:0014).</summary>
    public Action<EclCharacter, EclCharacter>? CokYelled { get; set; }

    private void StartRoundsCok()
    {
        CokYeller = null; // tpov_005e:1c58: DS:71A7 = nil
        foreach (var c in List.ToList())
            Effects.Trigger(CokTriggerFightBegun, c, State);
    }

    /// <summary>
    /// CoK's round (the loop body of <c>tpov_0058:0172</c>): the team count (<c>tpov_00e6:268a</c>, Curse's
    /// <c>tpov_00ed:2588</c>), the round start for every creature in list order (<c>tpov_0088:0000</c>, Curse's
    /// <c>tpov_008d:0000</c>), the surprise cell [DS:4B2C] + 0x596 cleared, the order <c>tpov_0058:02a0</c> (DS:71AD, 0x48
    /// slots from 1, a new creature searched for among slots 1..0x40: placed before the first of lower initiative or, on
    /// an equal one, 1d2 = 1; <see cref="FightRules.TurnOrderSotsb"/>, the same rule), then per slot until an empty one
    /// (DS:72CE from 1, below 0x49) the turn <c>tpov_0058:040b</c> and the death throes <c>tpov_00db:2375</c>, then the
    /// end of round <c>tpov_0058:0b6d</c>. Unlike Curse nothing picks a creature again: the slots run through SotSB's loop
    /// (<see cref="TurnsSotsb"/>), so the menu's Delay (<c>tpov_0058:121c</c> 'D': initiative 1, the creature to the end of
    /// the order, DS:72CE − 1) and the quick keys (<c>tpov_0058:0573</c> Alt 0x10 / 0x1E: initiative 0x14, DS:72CE − 1)
    /// run the slot again. The turn <c>tpov_0058:040b</c> is SotSB's <c>tpov_0089:089e</c> (0x14 lowered to 0x13 first;
    /// compared s220), <see cref="TurnSotsb"/>.
    /// </summary>
    private void RoundCok(out bool done)
    {
        FightRules.CountTeams(List, State);
        foreach (var c in List)
            BeginRoundCok(c);
        EncounterHost.WriteCell(Memory, FightRules.SurpriseCell, 0); // tpov_0058:0172: [DS:4B2C] + 0x596 := 0
        var order = FightRules.TurnOrderSotsb(List, c => Record(c).InitiativeValue, Random);
        TurnsSotsb(order, RunCokDeathThroes);
        EndOfRound(out done);
    }

    /// <summary>
    /// <c>tpov_0088:0000</c>, the round start of one creature: Curse's steps (the dex adjustment <c>tpov_00e6:12f8</c>, the
    /// movement <c>tpov_0088:014d</c>), and cast allowed (+1) from the probe, which the program makes before the rest
    /// (nothing after it reads or writes the byte). CokSpellPickProgramTests (cok_h_oracle.py).
    /// </summary>
    internal void BeginRoundCok(EclCharacter c)
    {
        FightRules.BeginRound(c, Record(c), State, Items, Memory, Random, Effects, Cotab);
        if (Geometry is CombatMap map && map.CastBlockedCok(c))
            Record(c)[CombatRecord.CastAllowed] = 0;
    }

    /// <summary>
    /// <c>tpov_0065:1f97</c>'s list step (an effect handler of the CoK table, reached through the table only): a creature
    /// whose in-play byte (+0x189) is 0 gets status 10 (<see cref="CokStatusDeathThroes"/>) and a slot in the
    /// death-throes list (count DS:6B95, at most <see cref="CokDeathThroesSlots"/>); the handler then removes effect 0x44
    /// from it (<c>tpov_00db:01e9</c>(0, 0, 0x44, c); the effect engine's part, not done here). For the effect lane's
    /// handler; returns false when the creature is still in play (nothing done).
    /// </summary>
    public bool QueueCokDeathThroes(EclCharacter c)
    {
        if (c[FightRules.InPlay] != 0)
            return false;
        c[FightRules.Status] = CokStatusDeathThroes;
        if (_cokDeathThroes.Count < CokDeathThroesSlots)
            _cokDeathThroes.Add(c);
        return true;
    }

    /// <summary>
    /// <c>tpov_00db:2375</c>, after every turn: for each creature of the death-throes list in order, its text
    /// (<see cref="CokDeathThroesShown"/>), the list <c>tpov_0111:08d8</c>(x, y, range 1, cone 0xFF, its icon size)
    /// around its square (Curse's <c>tpov_011c:08d8</c>, <see cref="IFightMap.Search"/>); every listed creature but the
    /// first (the dying one, distance 0) whose status is not 10 takes 1d6 (<c>tpov_00db:1261</c>(1, 6)) through
    /// <c>tpov_00db:1db7</c>(c, damage, 0, 0) (Curse's <c>tpov_00e3:1fba</c>, <see cref="EffectHandlers.NonWeaponDamage"/>,
    /// no save); then the dying creature's in-play byte = 0, status 6 (dead) and it leaves the map
    /// (<c>tpov_0116:0e08</c>). The list is emptied at the end (DS:6B95 = 0, 0x50 bytes from DS:6B45 cleared): the loop
    /// compares with the live count each time, so a neighbour the blast kills whose own death throes are queued (handler
    /// 68) goes in the same run. The element flags DS:6B31 are 0 for the damage.
    /// </summary>
    public void RunCokDeathThroes()
    {
        var h = Effects as EffectHandlers;
        State.DamageFlags = 0; // tpov_00db:2380, with an empty list too
        if (_cokDeathThroes.Count == 0)
        {
            if (h is not null)
                h.CokInDeathThroes = false; // a run inside another (handler 60) ends the outer one's flag as well
            return;
        }
        if (h is not null)
            h.CokInDeathThroes = true; // DS:6B96 := 1 (tpov_00db:237d), read by handler 67
        try
        {
            for (int i = 0; i < _cokDeathThroes.Count; i++)
                CokDeathThroesOf(_cokDeathThroes[i]);
        }
        finally
        {
            _cokDeathThroes.Clear();
            if (h is not null)
                h.CokInDeathThroes = false; // DS:6B96 := 0 (tpov_00db:2509)
        }
    }

    private void CokDeathThroesOf(EclCharacter c)
    {
        CokDeathThroesShown?.Invoke(c);
        if (Map is { } map && map.OnMap(c))
        {
            var around = map.Search(this, c, 1).ToList();
            for (int i = 1; i < around.Count; i++)
            {
                var o = around[i];
                if (o[FightRules.Status] == CokStatusDeathThroes)
                    continue;
                if (Effects is EffectHandlers h)
                    h.NonWeaponDamage(o, h.DamageDiceRoll(1, 6), 0, false);
                else
                    Diagnostics.Add($"(b) a host without the effect engine: {o.Name}'s {FightRules.Dice(Random, 1, 6)} death-throes damage skipped");
            }
        }
        c[FightRules.InPlay] = 0;
        c[FightRules.Status] = (byte)CreatureStatus.Dead;
        if (Map is CombatMap m)
            m.Remove(c, shown: CokDeathThroesEnded is not null);
        else
            Map?.Remove(c);
        CokDeathThroesEnded?.Invoke(c);
    }
}
