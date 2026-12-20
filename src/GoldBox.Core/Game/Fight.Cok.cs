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

    /// <summary>The creatures waiting in the death-throes list (DS:6B41, count DS:6B95).</summary>
    public IReadOnlyList<EclCharacter> CokDeathThroes => _cokDeathThroes;

    private void StartRoundsCok()
    {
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
    /// end of round <c>tpov_0058:0b6d</c>. Unlike Curse a creature has one slot a round: nothing picks it again.
    /// </summary>
    private void RoundCok(out bool done)
    {
        FightRules.CountTeams(List, State);
        foreach (var c in List)
            FightRules.BeginRound(c, Record(c), State, Items, Memory, Random, Effects, Cotab);
        EncounterHost.WriteCell(Memory, FightRules.SurpriseCell, 0); // tpov_0058:0172: [DS:4B2C] + 0x596 := 0
        var order = FightRules.TurnOrderSotsb(List, c => Record(c).InitiativeValue, Random);
        for (int slot = 0; slot < order.Count && slot < FightRules.SotsbOrderSlots; slot++)
        {
            Turn(order[slot]);
            RunCokDeathThroes();
        }
        EndOfRound(out done);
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
    /// (<c>tpov_0116:0e08</c>). The list is emptied (DS:6B95 = 0, 0x50 bytes from DS:6B45 cleared).
    /// </summary>
    public void RunCokDeathThroes()
    {
        if (_cokDeathThroes.Count == 0)
            return;
        var list = _cokDeathThroes.ToList();
        _cokDeathThroes.Clear();
        foreach (var c in list)
        {
            CokDeathThroesShown?.Invoke(c);
            if (Map is { } map && map.OnMap(c))
            {
                var around = map.Search(this, c, 1);
                for (int i = 1; i < around.Count; i++)
                {
                    var o = around[i];
                    if (o[FightRules.Status] == CokStatusDeathThroes)
                        continue;
                    byte damage = FightRules.Dice(Random, 1, 6);
                    if (Effects is EffectHandlers h)
                        h.NonWeaponDamage(o, damage, 0, false);
                    else
                        Diagnostics.Add($"(b) a host without the effect engine: {o.Name}'s {damage} death-throes damage skipped");
                }
            }
            c[FightRules.InPlay] = 0;
            c[FightRules.Status] = (byte)CreatureStatus.Dead;
            Map?.Remove(c);
        }
    }
}
