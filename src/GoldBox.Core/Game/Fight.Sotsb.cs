using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Secret of the Silver Blades v1.3's turn loop (the round body of <c>tpov_0089:011d</c>), its turn <c>tpov_0089:089e</c>
/// and its end of round <c>tpov_0089:0f61</c> (docs/re/sotsb-party.md §4b "The turn and the end of round"). Taken when
/// <see cref="Sotsb"/> is set, whatever <see cref="Program"/> holds.
/// </summary>
public sealed partial class Fight
{
    /// <summary>The turn order DS:8E2A − 4 + 4k (k = 1..0x48) of the round being played, as the loop reads it.</summary>
    private List<EclCharacter> _sotsbOrder = [];

    /// <summary>The slot being played (DS:8F4A − 1).</summary>
    private int _sotsbSlot;

    /// <summary>The round's turn order as it stands (Delay moves a creature to its end).</summary>
    public IReadOnlyList<EclCharacter> SotsbOrder => _sotsbOrder;

    /// <summary>[Test seam] The turn order and the slot being played (0-based, DS:8F4A − 1) as <see cref="TurnsSotsb"/>
    /// holds them during a turn, for a routine run on its own (the casting time's oracle cases).</summary>
    internal void SetSotsbTurn(List<EclCharacter> order, int slot)
    {
        _sotsbOrder = order;
        _sotsbSlot = slot;
        _sotsbDelayed = false;
    }

    /// <summary>[Test seam] Whether the turn just played runs its slot again (DS:8F4A − 1).</summary>
    internal bool SotsbSlotAgain => _sotsbDelayed;

    /// <summary>
    /// The turns of <c>tpov_0089:011d</c>: DS:8F4A = 1, then <c>tpov_0089:089e</c> on slot DS:8F4A while it holds a
    /// creature (DS:8F4A + 1 after each turn, none past 0x48). The order is the program's slot array, read again after
    /// every turn: the menu's quick keys (Alt-Q / Alt-A, <c>tpov_0089:0a05</c>) store initiative 0x14 and DS:8F4A − 1,
    /// so the same slot runs again (its turn lowers 0x14 to 0x13); Delay (<c>tpov_0089:1614</c>, <see cref="Delay"/>)
    /// moves the creature to the end of the order and DS:8F4A − 1, so the next creature takes its slot.
    /// </summary>
    internal void TurnsSotsb(List<EclCharacter> order, Action? afterTurn = null)
    {
        _sotsbOrder = order;
        int again = 0;
        for (_sotsbSlot = 0; _sotsbSlot < _sotsbOrder.Count && _sotsbSlot < FightRules.SotsbOrderSlots; _sotsbSlot++)
        {
            var c = _sotsbOrder[_sotsbSlot];
            _sotsbDelayed = false;
            TurnSotsb(c);
            afterTurn?.Invoke(); // CoK tpov_0058:0172: the death throes tpov_00db:2375 after every turn
            bool repeat = _sotsbDelayed || Record(c).InitiativeValue == SotsbQuickInitiative; // keys 0x10 / 0x1E
            if (repeat && ++again > MaxSotsbRepeats)
            {
                Diagnostics.Add($"slot {_sotsbSlot + 1} ran {again} times in one round; the round goes on");
                repeat = false;
            }
            if (repeat)
                _sotsbSlot--;
        }
        _sotsbOrder = [];
    }

    /// <summary>Initiative 0x14: the menu's quick keys store it with DS:8F4A − 1 (the turn runs again); the turn's top
    /// lowers it to 0x13. Nothing else leaves 0x14 after a turn (the turn lowers the round start's 20).</summary>
    public const sbyte SotsbQuickInitiative = 0x14;

    private bool _sotsbDelayed;

    /// <summary>A guard for controllers (not the program's): a round's slots may run again at most this many times in
    /// all (Delay, the quick keys); the player's own keys never come near it.</summary>
    private const int MaxSotsbRepeats = 4 * FightRules.SotsbOrderSlots;

    /// <summary>
    /// Delay in SotSB's Done menu (<c>tpov_0089:1614</c>, key 0x44): initiative 1; the slots after the current one move
    /// up by one (up to slot 0x48) and the creature goes in the slot after them; DS:8F4A − 1, so the creature that was
    /// next plays now and this one plays again after the rest.
    /// </summary>
    private void DelaySotsb(EclCharacter c)
    {
        Record(c).InitiativeValue = 1;
        int k = _sotsbOrder.IndexOf(c);
        if (k < 0 || k != _sotsbSlot)
            return; // outside the turn loop (a test calling Delay alone): initiative only
        _sotsbOrder.RemoveAt(k);
        _sotsbOrder.Add(c);
        _sotsbDelayed = true;
    }

    /// <summary>
    /// SotSB's casting time (<c>tpov_00c9:2558</c>, the menu's and the AI's cast, read s160): a spell begun with a casting
    /// time (table byte DS:44A9 + 16 × id div 3 above 0) leaves the creature at its new initiative (set by the caller)
    /// and puts it back into the turn order from its own slot k = DS:8F4A: while slot k + 1 holds a creature whose
    /// initiative (combat +3, signed) is above the caster's, or equal and 1d2 (<c>tpov_0145:11c6(2, 1)</c>) comes up 1,
    /// that creature moves up into slot k and k + 1; the caster goes into slot k; DS:8F4A − 1, so slot DS:8F4A runs
    /// again (the creature that moved up, or the caster itself when none did, which then completes its spell). The dice
    /// is rolled only on equal initiatives. Curse re-picks the creature instead (<see cref="Postpone"/>). Run whole under
    /// emulation s161 (<c>sotsb_round_oracle.py --postpone</c>, <c>SotsbPostponeProgramTests</c>). The walk stops at
    /// slot 0x48: with a full order of 0x48 the program reads DS:8F4A–8F4D as slot 0x49 (an original bug, s162,
    /// original-bugs.md "SotSB casting time past a full turn order").
    /// </summary>
    private void PostponeSotsb(EclCharacter c)
    {
        int k = _sotsbOrder.IndexOf(c);
        if (k < 0 || k != _sotsbSlot)
            return; // outside the turn loop (a test calling the cast alone): initiative only
        sbyte own = Record(c).InitiativeValue;
        _sotsbOrder.RemoveAt(k);
        while (k < _sotsbOrder.Count)
        {
            sbyte next = Record(_sotsbOrder[k]).InitiativeValue;
            if (next < own || (next == own && FightRules.Dice(Random, 1, 2) != 1))
                break;
            k++;
        }
        _sotsbOrder.Insert(k, c);
        _sotsbDelayed = true;
    }

    /// <summary>
    /// <c>tpov_0089:089e</c>, one creature's turn: combat +0x0F, +0x12 and +7 cleared; trigger 7 (<c>tpov_0145:0466</c>);
    /// with initiative (combat +3, signed) above 0: 0x14 → 0x13, the creature current (DS:7D38), the map flag DS:8E29
    /// (1 unless hostile and no cell in view, <c>tpov_018b:06dd</c>) and the view on it (<c>tpov_018b:1307(1, 2, c)</c>):
    /// display, <see cref="TurnTrace"/>; the stat recalculation <c>tpov_0151:2141</c> (<see cref="RecalculateStats"/>);
    /// DS:8E28 = 1 and the panel <c>tpov_0151:0c8f</c> (<see cref="TurnStarted"/>); trigger 0x0F; trigger 0x15 when
    /// the combat record's byte 0 (the spell being cast) is 0; with initiative still above 0 the menu
    /// <c>tpov_0089:0a05</c> (+0x1A9 = 0) or the AI <c>tpov_0090:000f</c>; the creature's cell redrawn
    /// (<c>tpov_018b:029d</c>, <see cref="TurnEnded"/>). The same steps as Curse's turn (<c>tpov_0057:0281</c>), without
    /// Curse's re-picking: the loop (<see cref="TurnsSotsb"/>) gives each slot one call.
    /// </summary>
    public void TurnSotsb(EclCharacter c)
    {
        var rec = Record(c);
        rec[CombatRecord.FlankCount] = 0;
        rec[CombatRecord.FlankSpread] = 0;
        rec[CombatRecord.Guarding] = 0;
        Effects.Trigger(FightRules.TriggerTurnStart, c, State);
        if (rec.InitiativeValue <= 0)
            return;
        if (rec.InitiativeValue == SotsbQuickInitiative)
            rec.InitiativeValue = SotsbQuickInitiative - 1;
        State.Current = c;
        TurnTrace?.Invoke(c); // DS:8E29 and tpov_018b:1307(1, 2, c), before the recalculation
        RecalculateStats(c);
        if (Cok)
            State.CotabPanelPending = false; // tpov_0058:040b sets DS:71AC = 1, the panel tpov_00e6:0af6 draws and clears it
        TurnStarted?.Invoke(c); // DS:8E28 = 1, tpov_0151:0c8f
        Effects.Trigger(FightRules.TriggerActionStart, c, State);
        if (rec[CombatRecord.SpellCast] == 0)
            Effects.Trigger(CotabTriggerNoSpellYet, c, State);
        if (rec.InitiativeValue > 0)
        {
            _delayed = false;
            Controller.Act(this, c, c[CombatRules.AutoCombat] != 0);
            // The menu (tpov_0089:0a05) loops until an action ends the turn; a controller that returns without one (and
            // without Delay or the quick keys) has its actions ended, as for Curse's turn.
            if (rec.InitiativeValue > 0 && !_delayed && !_sotsbDelayed && rec.InitiativeValue != SotsbQuickInitiative)
            {
                Diagnostics.Add($"controller left {c.Name} with initiative {rec.InitiativeValue}; actions ended");
                FightRules.EndActions(rec);
            }
        }
        TurnEnded?.Invoke(c); // tpov_018b:029d(its x, its y)
    }

    /// <summary>
    /// <c>tpov_0089:0f61</c>, the end of round: one minute (<c>tpov_010c:033b(1, 1)</c>, <see cref="MinutePassed"/>);
    /// the round counter DS:8DC7 + 1; the enemy HP percentage DS:8E13 (<c>tpov_00c9:2a58</c>, PoR's 0x15074 on SotSB's
    /// fields); per creature in list order trigger 0x13, the terrain check <c>tpov_0145:0c52(0, c)</c> and a dying
    /// creature's count (status 5: combat +0x0E + 1, above 9 → status 6) (<see cref="FightRules.EndOfRoundCreature"/>);
    /// a dying party member (<c>tpov_0151:35cb(0)</c>: not +0x13, side 0, status 5) prints a line
    /// (<see cref="PartyMemberDying"/>); the teams counted (<c>tpov_0151:2b1c</c>); the view redrawn
    /// (<c>tpov_018b:0959</c>, <see cref="RoundViewRedrawn"/>). Done when a side is empty or the round limit DS:8DC8
    /// (15 at the fight start <c>tpov_0097:15d5</c>, round + 15 at each attack <c>tpov_00c9:16df</c>) is not above the
    /// counter (bytes); then the continue question (<c>tpov_016b:1885</c>, Y goes on) when the party side is left, the
    /// enemy side empty and DS:67E9 (the demo flag) is 0. Curse's end of round <c>tpov_0057:09b3</c> step for step.
    /// </summary>
    public void EndOfRoundSotsb(out bool done)
    {
        MinutePassed?.Invoke();
        State.RoundCounter++;
        FightRules.UpdateHostileHpPercent(List, State);
        foreach (var c in List)
            FightRules.EndOfRoundCreature(c, State, Effects);
        if (PartyMemberDying is { } dying && FightMenu.Bandage(this, false) is not null)
            dying();
        FightRules.CountTeams(List, State);
        RoundViewRedrawn?.Invoke();
        done = State.TeamCount[0] == 0 || State.TeamCount[1] == 0 || State.RoundLimit <= State.RoundCounter;
        if (State.TeamCount[0] != 0 && State.TeamCount[1] == 0 && !NoContinueQuestion && Controller.ContinueBattle())
            done = false;
    }

    /// <summary>SotSB's drop list DS:0A9A (14 ids) of <c>tpov_0145:13e9</c>, a creature leaving play (Curse's
    /// <c>tpov_00e3:15ab</c> with its own ids).</summary>
    public static readonly byte[] SotsbDroppedEffects =
        [0x03, 0x0B, 0x15, 0x17, 0x1B, 0x1E, 0x1F, 0x33, 0x34, 0x35, 0x5B, 0x6A, 0x6B, 0x6F];

    /// <summary><c>tpov_0145:13e9</c>: the first effect of each id of <see cref="SotsbDroppedEffects"/> removed
    /// (<c>tpov_0145:00a6</c>), then with effect 0x4D and record +0xFF = 0xB3 the creature joins the party side
    /// (+0x1A8 = 0), as Curse's.</summary>
    public static void SotsbDropEffects(EclCharacter c, IFightEffects effects)
    {
        foreach (var id in SotsbDroppedEffects)
            FightRules.RemoveFirstEffect(c, id, effects);
        if (c.HasEffect(CotabDropSideEffect) && c[CreatureField.Npc] == CotabDropSideNpc)
            c[FightRules.Hostile] = 0;
    }
}
