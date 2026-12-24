using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Who decides a creature's actions: the player's combat menu (GAME.OVR 0x9B21, <see cref="MenuController"/>) or the
/// monster AI (0xABCF, <see cref="MonsterAi"/>); a controller acts through <see cref="Fight"/>'s action methods (<see cref="Fight.Attack"/>,
/// <see cref="Fight.EndActions"/>, <see cref="Fight.Guard"/>, <see cref="Fight.Delay"/>).
/// </summary>
public interface IFightController
{
    /// <summary>The creature's turn after the turn-start bookkeeping; <paramref name="auto"/> = record 0x10F ≠ 0 (AI).</summary>
    void Act(Fight fight, EclCharacter creature, bool auto);
    /// <summary>The yes/no "continue battle" question at the end of a won round (0xA087); true = go on fighting.</summary>
    bool ContinueBattle() => false;
}

/// <summary>A controller that ends every creature's actions at once (the menu's Done, Quit: no dice).</summary>
public sealed class EndActionsController : IFightController
{
    public void Act(Fight fight, EclCharacter creature, bool auto) => fight.EndActions(creature);
}

/// <summary>
/// The fight loop (GAME.OVR 0x9881, docs/re/combat-format.md "The fight"), headless: rounds of start of round
/// (0x127FB) for every creature, picks by initiative (0x9938), turns (0x99FD) and the end of round (0xA087), until a
/// side is empty. The combat map, moves, spells, effects and the AI / menu come in through <see cref="IFightGeometry"/>
/// (<see cref="CombatMap"/>), <see cref="Moves"/>, <see cref="Spells"/>, <see cref="Effects"/> and
/// <see cref="IFightController"/>; <see cref="FightKit.Create"/> wires the program's parts. Random draws follow the
/// program's order (the fight_quick capture replays draw for draw, <c>FightQuickReplayTests</c>).
/// </summary>
public sealed partial class Fight
{
    public Fight(EclMemory memory, EncounterState encounter, BaseItemTable items, Func<ushort, ushort> random,
        IFightController controller, IFightGeometry geometry, IFightEffects? effects = null)
    {
        Memory = memory;
        Encounter = encounter;
        Items = items;
        Random = random;
        Controller = controller;
        Geometry = geometry;
        Effects = effects ?? NoFightEffects.Instance;
        State.KeepCastSpells = () => Memory.KeepCastSpells ?? (Gtsf ? true : null); // Gateway tpov_00fe:19d3 keeps it with bit 7
    }

    public EclMemory Memory { get; }
    public EncounterState Encounter { get; }
    public BaseItemTable Items { get; }
    public Func<ushort, ushort> Random { get; }
    public IFightController Controller { get; }
    public IFightGeometry Geometry { get; }
    public IFightEffects Effects { get; }
    /// <summary>Whose fight routines this follows where the programs differ (PoR by default).</summary>
    public FightProgram Program { get; init; } = FightProgram.Por;
    private bool Cotab => Program == FightProgram.Cotab;
    /// <summary>
    /// SotSB's fight (docs/re/sotsb-party.md section 4b "Wiring"): Curse's routines (<see cref="Program"/> stays
    /// <see cref="FightProgram.Cotab"/>) with SotSB's own parts where they were read: the round start
    /// <see cref="FightRules.BeginRoundSotsb(EclCharacter, CombatRecord, FightState, BaseItemTable, EclMemory, Func{ushort, ushort}, IFightEffects, CombatMap)"/>
    /// and the turn order <see cref="FightRules.TurnOrderSotsb"/> of the loop <c>tpov_0089:011d</c>; the turn, the AI, the
    /// menu, the attack and the effect handlers are SotSB's own where they differ (sotsb-party.md section 4b).
    /// </summary>
    public bool Sotsb { get; init; }

    /// <summary>Gateway to the Savage Frontier: Curse's routines (its flag is set too) with Gateway's differences.</summary>
    public bool Gtsf { get; init; }

    /// <summary>The VM cell of the party's movement modifier: PoR's $6E72 (<see cref="FightRules.PartyMoveCell"/>), Curse's
    /// $7F72 (<see cref="FightRules.CotabPartyMoveCell"/>).</summary>
    public ushort PartyMoveCell => Cotab ? FightRules.CotabPartyMoveCell : FightRules.PartyMoveCell;

    /// <summary>Curse: rounds a fight may go on with no attack made (DS:75A8 = round + 15 at the start, <c>tpov_005d:1c3b</c>,
    /// and at every attack, <c>tpov_008d:19db</c>).</summary>
    public const int CotabIdleRounds = 15;
    /// <summary>Curse's effect triggers: 0x15 at a turn whose combat record byte 0 is 0 (<c>tpov_0057:0281</c>), 0x16 at
    /// the fight start after trigger 8 (<c>tpov_005d:1c3b</c>).</summary>
    public const int CotabTriggerNoSpellYet = 0x15, CotabTriggerFightStart = 0x16;
    /// <summary>Moves on the combat map (<see cref="IFightMoves"/>); none by default.</summary>
    public IFightMoves Moves { get; set; } = NoFightMoves.Instance;

    /// <summary>The map code's moves under any front-end wrappers (<see cref="IFightMovesWrapper"/>), or null. s185: PoD's
    /// AI tested <c>Moves is FightMoves</c>, which the Client's wrapper failed, so on the Client no AI creature ever
    /// stepped or attacked (every fight ran to the round limit, 0 experience).</summary>
    public FightMoves? OwnMoves
    {
        get
        {
            var m = Moves;
            for (int i = 0; i < 8 && m is IFightMovesWrapper w; i++)
                m = w.Inner;
            return m as FightMoves;
        }
    }
    /// <summary>Spells in the fight (<see cref="IFightSpells"/>); none by default.</summary>
    public IFightSpells Spells { get; set; } = NoFightSpells.Instance;
    /// <summary>The combat map when <see cref="Geometry"/> is one, else null.</summary>
    public IFightMap? Map => Geometry as IFightMap;
    public FightState State { get; } = new();

    /// <summary>
    /// The stat recalculation START 0x1758 (<see cref="StatRecalc.Recalculate"/>, set by <see cref="FightKit"/>). Null:
    /// only the hands byte 0x100 is rebuilt (<see cref="MonsterAi.RecalcHands"/>) and the other derived bytes stand,
    /// for tests with hand-made records.
    /// </summary>
    public Action<EclCharacter>? Recalculate { get; set; }

    /// <summary>START 0x1758 on a creature (<see cref="Recalculate"/>).</summary>
    public void RecalculateStats(EclCharacter c)
    {
        if (Recalculate is { } r)
            r(c);
        else
            MonsterAi.RecalcHands(this, c);
    }

    /// <summary>
    /// One game minute passes per round (clock routine 0x241A1, count 1, unit 1, with the effect timeout 0x23DCC):
    /// <see cref="FightKit.WireClock"/> sets it. Null: no clock (tests with hand-made fights).
    /// </summary>
    public Action? MinutePassed { get; set; }
    /// <summary>DS:49F4: when set, the "continue battle" question is not asked.</summary>
    public bool NoContinueQuestion { get; set; }

    /// <summary>
    /// Display hook (no game state): called when a creature becomes current in <see cref="Turn"/>, after its stats are
    /// recalculated and before trigger 0x0F (0x99FD: 0x319D2 and START 0x1583), so also when that trigger leaves it no
    /// action. A front end shows the creature and its panel here. Draws nothing and changes nothing.
    /// </summary>
    public Action<EclCharacter>? TurnStarted { get; set; }
    /// <summary>Debug: called just before <see cref="TurnStarted"/> (the Client's GOLDBOX_RNG_LOG).</summary>
    public Action<EclCharacter>? TurnTrace { get; set; }

    /// <summary>
    /// Display hook (no game state): after the turn of a creature that got past the first initiative test (whether
    /// trigger 0x0F left it an action or not), 0x99FD redraws the cell at its square (0x9AD9–0x9AF1: 0x30A0F with its
    /// x and y). That routine draws into the view buffer (DS:4A20, START 0x4F14 / 0x53B1) and only marks the rows
    /// changed; it does not copy them to the screen (START 0x6192), so a cursor box there stays on screen until the next
    /// copy: the next ScrollView 0x310D0 (the next turn's start, or <see cref="RoundViewRedrawn"/>) (s70).
    /// </summary>
    public Action<EclCharacter>? TurnEnded { get; set; }

    /// <summary>
    /// Display hook (no game state): called at the end of <see cref="MakeAttack"/> with the attacker, the defender, the
    /// outcome and the defender's hit points before the attack. Draws nothing and changes nothing.
    /// </summary>
    public Action<EclCharacter, EclCharacter, FightRules.AttackOutcome, int>? AttackMade { get; set; }

    /// <summary>
    /// Display hooks (no game state) of <see cref="MakeAttack"/>, in the program's order (read s39):
    /// <see cref="AttackStarting"/> at its entry, before any facing changes (the screen's part of what came before: an
    /// AI creature's ScrollView 0xBA22);
    /// <see cref="DefenderTurned"/> when the defender turned to face the attacker (+9 set, 0x14085–0x140E1: drawn by
    /// 0x31232 with frame 0 when any of its cells is in view, 0x30E54(defender, 0); 0x31232 first scrolls the view to it,
    /// ScrollView(its square, 3), when it is not wholly in view);
    /// <see cref="AttackPanel"/> where the attacker shows in the panel (START 0x1583 at 0x140FE), its facing not yet
    /// changed;
    /// <see cref="AttackPosed"/> once the attacker's facing is set: its attack pose (0x31232 with frame 1 at 0x14113,
    /// with the same scroll when it is not wholly in view) and Delay(100) (0x1412E), before the attacks are rolled.
    /// </summary>
    public Action<EclCharacter, EclCharacter>? AttackStarting { get; set; }
    /// <inheritdoc cref="AttackStarting"/>
    /// <remarks>The second argument is the defender's facing before the turn: 0x31232 redraws the ground under a frame-0
    /// icon only when the icon's side changes (old facing ÷ 4 ≠ new ÷ 4), s71.</remarks>
    public Action<EclCharacter, byte>? DefenderTurned { get; set; }
    /// <inheritdoc cref="AttackStarting"/>
    public Action<EclCharacter>? AttackPanel { get; set; }

    /// <summary>
    /// Display hook (no game state): Aim's Target (0x30A0F at 0x15F87 in 0x15D53, again in 0x15B84 with step 0) has drawn the candidate's
    /// cell again after the attack (or after taking it, attack mode 0) with 0x30A0F, into the view buffer only: a box
    /// there stays on screen until the next copy (s71).
    /// </summary>
    public Action<EclCharacter>? AimCellRedrawn { get; set; }

    /// <summary>
    /// Display hook (no game state): the end of Aim (0x15D53) in attack mode, whatever way it ends (Target that ends the
    /// turn, Exit, Manual's Target): row 23, the range line, is cleared (START 0x4047(0, 23, 39, 23) at 0x15FD4; s72).
    /// A spell's aim (attack mode 0) leaves row 23 to the cast, whose end clears it.
    /// </summary>
    public Action<EclCharacter>? AimEnded { get; set; }
    /// <inheritdoc cref="AttackStarting"/>
    public Action<EclCharacter>? AttackPosed { get; set; }

    /// <summary>
    /// Display hook (no game state): the AI's attack step (0xBA22) with the attacker and its target, before the sweep
    /// test and MakeAttack: ScrollView(its square, 2, toward the target). Only the AI's own attack scrolls so; the free
    /// attacks of a move (0x130AD) and the handlers' extra attacks call MakeAttack without it (DOSBox-X s69: a Quick
    /// member's free attack on a thri-kreen stepping away, the view left where it was).
    /// </summary>
    public Action<EclCharacter, EclCharacter>? AiAttackAimed { get; set; }

    /// <summary>
    /// Display hook (no game state): the AI's step routine 0xB3B2 has begun: it writes the move prompt (0xB396) and the
    /// movement left ÷ 2 on row 24 first, before its key check and whether or not a step follows (DOSBox-X s69: a
    /// panicked thri-kreen that took no step showed the prompt through its attack).
    /// </summary>
    public Action<EclCharacter>? AiMoveStarting { get; set; }

    /// <summary>
    /// Display hook (no game state): the end of round, after each creature's end-of-round part, when 0xA806(0) finds a
    /// party member dying (<see cref="FightMenu.Bandage"/> without bandaging): START 0x1693 with the teammate-dying
    /// words (GAME.OVR 0xA05F; row 24, the pause, row 24 cleared) at 0xA11A–0xA134.
    /// </summary>
    public Action? PartyMemberDying { get; set; }

    /// <summary>
    /// Display hook (no game state): the end of round's view redraw, after the teammate-dying words and the team count
    /// and before the continue-battle question (0xA087: 0x310D0(8, 0xFF, view x + 3, view y + 3) with the arena's
    /// cursor flag clear): the whole view is drawn again from the arena and copied to the screen (START 0x6192), so a
    /// cursor box the last turn's end drew over in the view buffer only (0x30A0F, <see cref="TurnEnded"/>) goes here.
    /// </summary>
    public Action? RoundViewRedrawn { get; set; }

    public List<EclCharacter> List => Memory.Party?.Members ?? [];
    public CombatRecord Record(EclCharacter c) => State.Record(c);

    /// <summary>Rounds fought by <see cref="Run"/>.</summary>
    public int Rounds { get; private set; }

    /// <summary>
    /// The end of the fight start (0xE402) when the build deferred it (<see cref="FightPlacement.Start"/>): every
    /// creature's trigger-8 effects and the enemy HP percentage. <see cref="Run"/> runs it first, once.
    /// </summary>
    public Action? PendingStart { get; set; }

    /// <summary>Runs the fight to its end. Returns the number of rounds.</summary>
    public int Run(int maxRounds = 1000)
    {
        if (PendingStart is { } start)
        {
            PendingStart = null;
            start();
        }
        foreach (var c in List)
        {
            var rec = Record(c);
            if (Encounter.NotParty.Contains(c))
                rec[CombatRecord.NotParty] = 1;
        }
        FightRules.CountTeams(List, State);
        bool done = Gtsf ? GtsfSidesDone : State.TeamCount[0] == 0 || State.TeamCount[1] == 0;
        if (Pod)
            StartRoundsPod(); // PoD tpov_005f:010e: trigger 0x18 for every creature, after the teams are judged (Fight.Pod.cs)
        else if (Cok)
            StartRoundsCok(); // CoK tpov_0058:0172, DKoK tpov_004b:00ec: the same trigger 0x18 before the first round (Fight.Cok.cs)
        while (!done && Rounds < maxRounds)
        {
            Round(out done);
            Rounds++;
        }
        if (Sotsb && !Pod)
            EndSotsb(); // Fight.SotsbEnd.cs: tpov_0089:011d after its last round
        if (Pod)
            EndPod(); // Fight.PodEnd.cs: PoD tpov_005f:03e1 (ageing) and tpov_005f:0000 (clean-up)
        if (Dkk)
            EndDkk(); // Fight.Dkk.cs: tpov_004b:0264 (ageing) and tpov_004b:0000 (clean-up)
        if (Gtsf)
            GtsfEnd(); // Fight.Gtsf.cs: tpov_005e:0000
        return Rounds;
    }

    /// <summary>One round: start of round, turns in initiative order, end of round.</summary>
    public void Round(out bool done)
    {
        if (Pod)
        {
            RoundPod(out done); // Fight.Pod.cs: PoD tpov_005f:010e's round
            return;
        }
        if (Dkk)
        {
            RoundDkk(out done); // Fight.Dkk.cs: tpov_004b:00ec's round
            return;
        }
        if (Cok)
        {
            RoundCok(out done); // Fight.Cok.cs: tpov_0058:0172's round
            return;
        }
        if (Sotsb)
        {
            RoundSotsb(out done);
            return;
        }
        FightRules.CountTeams(List, State);
        foreach (var c in List)
        {
            FightRules.BeginRound(c, Record(c), State, Items, Memory, Random, Effects, Cotab);
            if (Gtsf)
                GtsfBeginRound(c);
        }
        EncounterHost.WriteCell(Memory, FightRules.SurpriseCell, 0); // Curse tpov_0057:0100: [DS:4FB6] + 0x596 := 0
        while (NextCreature() is { } c && !GtsfOver) // Gateway tpov_005e:00cd: the pick is made, then DS:A247 tested
            Turn(c);
        EndOfRound(out done);
    }

    /// <summary>
    /// SotSB's round (the loop body of <c>tpov_0089:011d</c>): <c>tpov_0151:2b1c</c> (the team count, Curse's
    /// <c>tpov_00ed:2588</c>, run whole under the end-of-round oracle), the round start <c>tpov_00c9:0000</c> for every creature in list order (DS:7D3C,
    /// link +0x19D) with the square scan on the combat map, the surprise cell [DS:67CA] + 0x596 ($7ECB) cleared, the turn
    /// order <c>tpov_0089:0741</c> (<see cref="FightRules.TurnOrderSotsb"/>), then <c>tpov_0089:089e</c> per slot of
    /// that order (<see cref="TurnsSotsb"/>, <see cref="TurnSotsb"/>), then the end of round <c>tpov_0089:0f61</c>
    /// (<see cref="EndOfRoundSotsb"/>). Without a combat map the scan answers "not blocked".
    /// </summary>
    private void RoundSotsb(out bool done)
    {
        FightRules.CountTeams(List, State);
        var map = Geometry as CombatMap;
        foreach (var c in List)
            if (map is not null)
                FightRules.BeginRoundSotsb(c, Record(c), State, Items, Memory, Random, Effects, map);
            else
                FightRules.BeginRoundSotsb(c, Record(c), State, Items, Memory, Random, Effects, castBlocked: false);
        EncounterHost.WriteCell(Memory, FightRules.SurpriseCell, 0); // tpov_0089:011d: [DS:67CA] + 0x596 := 0
        TurnsSotsb(FightRules.TurnOrderSotsb(List, c => Record(c).InitiativeValue, Random));
        EndOfRoundSotsb(out done);
    }

    /// <summary>0x9938: <see cref="CombatRules.NextCreature"/> over the list (1d100 per creature per pick).</summary>
    public EclCharacter? NextCreature()
    {
        var list = List;
        var i = CombatRules.NextCreature(list.Select(c => Record(c).InitiativeValue).ToList(),
            () => FightRules.Dice(Random, 1, 100));
        return i is { } k ? list[k] : null;
    }

    /// <summary>
    /// 0x99FD: +0x0F, +0x12, +0x07 cleared; trigger 7; with initiative &gt; 0: 20 → 19, the creature becomes current,
    /// its stats are recalculated (START 0x1758 at 0x9A8A, <see cref="RecalculateStats"/>), trigger 0x0F, and with
    /// initiative still &gt; 0 the AI or the menu acts.
    /// </summary>
    public void Turn(EclCharacter c)
    {
        var rec = Record(c);
        rec[CombatRecord.FlankCount] = 0;
        rec[CombatRecord.FlankSpread] = 0;
        rec[CombatRecord.Guarding] = 0;
        Effects.Trigger(FightRules.TriggerTurnStart, c, State);
        if (rec.InitiativeValue <= 0)
            return;
        if (rec.InitiativeValue == 20)
            rec.InitiativeValue = 19;
        State.Current = c;
        RecalculateStats(c);
        // 0x9A7F–0x9A95: the view on the creature with its cursor box (0x319D2(c, 2, 1), before the recalculation, which
        // draws nothing) and its panel (START 0x1583) come before trigger 0x0F (s60: Core had shown them after it, and
        // only when the initiative was still above 0).
        TurnTrace?.Invoke(c);
        if (Cotab)
            State.CotabPanelPending = false; // tpov_0057:0339 DS:75FF = 1, the panel :0344 draws and clears it
        TurnStarted?.Invoke(c);
        Effects.Trigger(FightRules.TriggerActionStart, c, State);
        if (Cotab && rec[CombatRecord.SpellCast] == 0)
            Effects.Trigger(CotabTriggerNoSpellYet, c, State); // tpov_0057:0281
        if (rec.InitiativeValue > 0)
        {
            _delayed = false;
            Controller.Act(this, c, c[CombatRules.AutoCombat] != 0);
            // The program's menu loops until an action ends the turn (or Delay / Alt-Q set initiative 1 / 20). A
            // controller that returns without either would be picked again at once; end its actions instead.
            if (rec.InitiativeValue > 0 && !_delayed && rec.InitiativeValue != 20)
            {
                Diagnostics.Add($"controller left {c.Name} with initiative {rec.InitiativeValue}; actions ended");
                FightRules.EndActions(rec);
            }
        }
        TurnEnded?.Invoke(c); // 0x9AD9–0x9AF1: the cell redrawn whether or not the creature acted
    }

    /// <summary>
    /// 0xA087: one minute, DS:6DE3 + 1, the enemy HP percentage (0x15074), per creature the end-of-round effects and the
    /// dying count, the teams counted again; done when a side is empty, unless the party side won and the player
    /// chooses to go on (asked unless DS:49F4).
    /// </summary>
    public void EndOfRound(out bool done)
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
        done = Gtsf ? GtsfSidesDone || GtsfOver : State.TeamCount[0] == 0 || State.TeamCount[1] == 0;
        // Curse tpov_0057:09b3: the fight also ends once 15 rounds went by with no attack (DS:75A8 <= DS:75A7, bytes).
        if (Cotab && State.IdleRoundsOver)
            done = true;
        if (State.TeamCount[0] > 0 && State.TeamCount[1] == 0 && !NoContinueQuestion
            && !(Gtsf && (GtsfSpecial || GtsfOwnStanding == 0)) && Controller.ContinueBattle())
            done = false;
    }

    // ---- Actions a controller can take --------------------------------------------------------------------------

    /// <summary>START 0x31D7.</summary>
    public void EndActions(EclCharacter c) => FightRules.EndActions(Record(c));

    /// <summary>
    /// Guard (START 0x3226; the Done menu's Guard and the AI's finish 0xBB0F): actions end and +7 = 1, then its
    /// message (the word at START CS:0x321D through the nested 0x2233; DOSBox-X s30: on row 24 at once, cleared after
    /// the game-speed pause), shown through <see cref="Guarded"/>. SotSB's (<c>tpov_0151:2e3b</c>, the Done menu
    /// <c>tpov_0089:1614</c> and the AI's finish <c>tpov_0090:1125</c>; run under emulation s161, <c>--aistep</c>): the
    /// actions end, and only a creature not forced to flee (combat +0x10 = 0) gets +7 = 1 and the message. CoK's
    /// (<c>tpov_00e6:29b3</c>, <c>cok_menu_oracle.py</c>) has the same test. Curse's
    /// (<c>tpov_00ed:2833</c>, run with +0x10 = 1 in <c>cotab_menu_oracle.py</c>) and PoR's have no such test.
    /// </summary>
    public void Guard(EclCharacter c)
    {
        FightRules.EndActions(Record(c));
        if ((Sotsb || Cok) && Record(c)[MonsterAi.ForcedFlee] != 0)
            return;
        Record(c)[CombatRecord.Guarding] = 1;
        Guarded?.Invoke(c);
    }

    /// <summary>
    /// Display hook (no game state): the status panel START 0x1583 drawn for a creature outside the turn start, e.g.
    /// the mover's again after each attack of opportunity (0x13429; DOSBox-X s30: a fleeing spectre's panel back after
    /// Bakshi's free attack).
    /// </summary>
    public Action<EclCharacter>? PanelShown { get; set; }

    /// <summary>Display hook (no game state): START 0x3226's message after a creature guards.</summary>
    public Action<EclCharacter>? Guarded { get; set; }

    /// <summary>
    /// Display hook (no game state): the first half of the step's drawing inside 0x12F0D, before the slot moves
    /// (0x12FB4–0x13011): an AI mover's ScrollView(old square, 2) when the new square is off the view, then the old cell
    /// redrawn (0x30C65, a cursor box there goes). Arguments: the mover (still on its old square) and the new square.
    /// </summary>
    public Action<EclCharacter, (int X, int Y)>? StepDrawing { get; set; }

    /// <summary>
    /// Display hook (no game state): the second half, after the slot write and the grid rebuild (0x1303F–0x1304E):
    /// ScrollView(new square, 1, or 3 for a computer-controlled mover); before the step sound and the guards' attacks.
    /// Arguments: the mover and its old square.
    /// </summary>
    public Action<EclCharacter, (int X, int Y)>? StepDrawn { get; set; }

    /// <summary>
    /// Display hook (no game state): 0x12E22's ScrollView(mover's square, 2, 8) before each guard's attack after a step
    /// (0x12E9E–0x12EBC). Argument: the mover.
    /// </summary>
    public Action<EclCharacter>? GuardAttacking { get; set; }

    /// <summary>Set while SotSB's AI step <c>tpov_0090:08ce</c> runs the step (<see cref="FightMoves.StepCotab"/>): its
    /// out-of-play / helpless end comes before the terrain check.</summary>
    public bool SotsbAiStepping { get; set; }

    /// <summary>Done menu, Delay: initiative 1 (acts again after everyone else this round).</summary>
    public void Delay(EclCharacter c)
    {
        if (Sotsb || Cok)
            DelaySotsb(c); // tpov_0089:1614 (CoK tpov_0058:121c 'D'): to the end of the turn order
        Record(c).InitiativeValue = 1;
        _delayed = true;
    }

    /// <summary>
    /// The creature's turn ends with its actions not over: initiative = <paramref name="initiative"/> and it is picked
    /// again later this round (a spell begun with a casting time, 0x14D33–0x14D64, or Delay).
    /// </summary>
    public void Postpone(EclCharacter c, sbyte initiative)
    {
        Record(c).InitiativeValue = initiative;
        _delayed = true;
        if (Sotsb || Cok)
            PostponeSotsb(c); // tpov_00c9:2558 (CoK tpov_0088:2a22): back into the turn order by its new initiative
    }

    private bool _delayed;

    /// <summary>Problems met (controllers that did not end a turn, …).</summary>
    public List<string> Diagnostics { get; } = [];

    /// <summary>
    /// 0x13FF1: the defender notes an attack: +0x0F + 1; angle = (direction from the defender to the attacker − its
    /// facing + 8) mod 8, folded to 0–4; +0x12 = (+0x12 + angle) mod 8.
    /// </summary>
    public void NoteAttackDirection(EclCharacter attacker, EclCharacter defender)
    {
        if (Sotsb && NoteSeam is null)
        {
            NoteAttackDirectionSotsb(attacker, defender); // tpov_00c9:1638
            return;
        }
        if (Cotab)
        {
            if (NoteSeam is { } note)
                note(attacker, defender);
            else
                NoteAttackDirectionCotab(attacker, defender); // tpov_008d:194d
            return;
        }
        var d = Record(defender);
        d[CombatRecord.FlankCount]++;
        int angle = (Geometry.DirectionToward(defender, attacker) - d[CombatRecord.Facing] + 8) % 8;
        if ((byte)angle > 4)
            angle = 8 - angle;
        d[CombatRecord.FlankSpread] = (byte)((d[CombatRecord.FlankSpread] + angle) % 8);
    }

    /// <summary>[Test seam] Curse only: replaces the note <c>tpov_008d:194d</c> as the move oracle's trap does.</summary>
    internal Action<EclCharacter, EclCharacter>? NoteSeam { get; set; }

    /// <summary>[Test seam] Curse only: replaces the attack <c>tpov_008d:19db</c> as the move oracle's trap does
    /// (attacker, defender, from behind).</summary>
    internal Func<EclCharacter, EclCharacter, bool, FightRules.AttackOutcome>? MakeAttackSeam { get; set; }

    /// <summary>Tests: the ammunition the attack behind <see cref="MakeAttackSeam"/> was given.</summary>
    internal Action<byte[]?>? AttackAmmoSeam;

    /// <summary>
    /// A melee attack as the menu's move-into and the AI make it: <see cref="NoteAttackDirection"/>, then MakeAttack
    /// (0x1407F): a defender attacked fewer than 3 times this turn (and not from behind) turns to face the attacker; the
    /// attacker faces the defender (0x31232: +9 := the direction, then the redraw; combat-format.md, read s173) and records it (+0x0A); with attacks left in
    /// either phase the attack routine runs (<see cref="FightRules.RollAttacks"/>), and with
    /// <paramref name="ammo"/> the thrown-weapon rule (<see cref="FightRules.DropSpentWeapon"/>). Actions done →
    /// <see cref="EndActions"/>.
    /// </summary>
    public FightRules.AttackOutcome Attack(EclCharacter attacker, EclCharacter defender, bool fromBehind = false, byte[]? ammo = null)
    {
        if (Sotsb && SotsbNoteAndAttackSeam is { } seam) // Fight.SotsbAttack.cs (test seam)
            return seam(attacker, defender, fromBehind, ammo);
        NoteAttackDirection(attacker, defender);
        return MakeAttack(attacker, defender, fromBehind, ammo);
    }

    /// <summary>
    /// 0x14EAB: resident 0x15011, the cue as it leaves (0x15016), the flight from the attacker's square to the
    /// defender's (squares 0x31321 / 0x31349; 0x1501F–0x15057), its sprite by the item's type (+0x2E) and the direction
    /// 0x14E38, the cue as it arrives (0x1505C), 0x15069. The flight is a display hook; the cues always sound.
    /// </summary>
    private void MissileFlight(EclCharacter attacker, EclCharacter defender, byte[] item)
    {
        if (Program == FightProgram.Cotab)
        {
            MissileFlightCotab(attacker, defender, item);
            return;
        }
        State.Sound.BeginResident();
        State.Sound.Cue(Sound.SoundCue.MissileOut);
        if (State.Flight is { } fly && Geometry is CombatMap fm && fm.OnMap(attacker) && fm.OnMap(defender))
        {
            var (ax, ay) = fm.Position(attacker);
            var (dx, dy) = fm.Position(defender);
            byte type = item.Length > 0x2E ? item[0x2E] : (byte)0;
            fly(FlightAnimation.Missile(ax, ay, dx, dy, type, Geometry.DirectionToward(attacker, defender)));
        }
        State.Sound.Cue(Sound.SoundCue.MissileIn);
        State.Sound.EndResident();
    }

    /// <summary>
    /// Curse's missile <c>tpov_008d:2bf1</c> (read s151): both cues come before the flight and none after it (no
    /// resident bracket: Curse's timer stays installed). DS:25C6 (tune 11) at the entry, then by the item's type
    /// (+0x2E): the arrow types 9, 0x15, 0x1C, 0x1F, 0x49, 0x64 DS:25C6 again; 2, 7, 0x14 DS:25C0 (tune 8); 0x55, 0x56,
    /// 0x2F, 0x62, 0x65 DS:25BA (tune 5); any other DS:25C0. The second cue restarts the voices, so it is the one heard
    /// through the flight (docs/re/sound.md section 6.3).
    /// </summary>
    private void MissileFlightCotab(EclCharacter attacker, EclCharacter defender, byte[] item)
    {
        byte type = item.Length > 0x2E ? item[0x2E] : (byte)0;
        if (Pod) // PoD tpov_00a1:27fa: one sound before the flight, DS:3E02 for an arrow, DS:3DFC for anything else
        {
            if (PodAimRules.Arrows.Contains(type))
                State.Sound.PodEffect(Sound.PodSoundWords.Arrow);
            else if (PodAimRules.Set14.Contains(type)) // DOS :28b8 DS:3DFC; PoD Amiga h0:a05c word 7 (sound.md section 12)
                State.Sound.PodEffect(Sound.PodSoundWords.Thrown, 7);
            else
                State.Sound.PodEffect(Sound.PodSoundWords.Thrown);
        }
        else
        {
            State.Sound.Cue(Sound.SoundCue.MissileIn, null); // tpov_008d:2bf1 entry; CoK Amiga is silent here (sound.md section 14.5)
            State.Sound.Cue(Sotsb ? SotsbMissileCue(type) : Cok ? CokMissileCue(type, Dkk) : CotabMissileCue(type));
        }
        if (State.Flight is { } fly && Geometry is CombatMap fm && fm.OnMap(attacker) && fm.OnMap(defender))
        {
            var (ax, ay) = fm.Position(attacker);
            var (dx, dy) = fm.Position(defender);
            // PoD: its own pictures by its own item types (tpov_00a1:27fa; before s211 Curse's by Curse's types)
            fly(Pod ? FlightAnimation.MissilePod(ax, ay, dx, dy, type, PodDirection(attacker, defender))
                : Sotsb ? FlightAnimation.MissileSotsb(ax, ay, dx, dy, type, SotsbDirection(attacker, defender))
                : Cok ? FlightAnimation.MissileCok(ax, ay, dx, dy, type, CotabDirection(attacker, defender), Dkk)
                : FlightAnimation.MissileCotab(ax, ay, dx, dy, type, CotabDirection(attacker, defender)));
        }
    }

    /// <summary>The second cue of Curse's missile <c>tpov_008d:2bf1</c> by the item's type (+0x2E).</summary>
    public static Sound.SoundCue CotabMissileCue(byte itemType) => itemType switch
    {
        9 or 0x15 or 0x1C or 0x1F or 0x49 or 0x64 => Sound.SoundCue.MissileIn, // DS:25C6
        2 or 7 or 0x14 => Sound.SoundCue.Miss, // DS:25C0
        0x55 or 0x56 or 0x2F or 0x62 or 0x65 => Sound.SoundCue.MissileOut, // DS:25BA
        _ => Sound.SoundCue.Miss, // DS:25C0
    };

    /// <summary>The second cue of CoK's missile <c>tpov_0088:2beb</c> (read s227; it too sounds before the flight) by the
    /// item's type (+0x2E, CoK's own numbers): DS:1E60 for 5, 7, 0x0C, 0x1E; DS:1E54 for 0x36, 0x37, 0x1C, 0x1D, 0x43;
    /// DS:1E5A for 2, 3, 6 and any other. DKoK's <c>tpov_0089:28a0</c> (<paramref name="dkk"/>) counts 0x42 with the arrows.</summary>
    public static Sound.SoundCue CokMissileCue(byte itemType, bool dkk = false) => itemType switch
    {
        0x42 when dkk => Sound.SoundCue.MissileIn, // DKoK DS:4318
        5 or 7 or 0x0C or 0x1E => Sound.SoundCue.MissileIn, // DS:1E60
        0x36 or 0x37 or 0x1C or 0x1D or 0x43 => Sound.SoundCue.MissileOut, // DS:1E54
        _ => Sound.SoundCue.Miss, // DS:1E5A
    };

    /// <summary>The second cue of SotSB's missile <c>tpov_00c9:2872</c> (docs/re/sound.md section 9, read s154; the cue comes
    /// before the flight's call, as Curse's, read s155) by the item's type (+0x2E, SotSB's own numbers): DS:19DE (tune 11)
    /// for 0x42, 5, 7, 0x0C, 0x1E; DS:19D8 (tune 8) for 2, 3, 6; DS:19D2 (tune 5) for 0x1C, 0x1D; any other DS:19D8.</summary>
    public static Sound.SoundCue SotsbMissileCue(byte itemType) => itemType switch
    {
        0x42 or 5 or 7 or 0x0C or 0x1E => Sound.SoundCue.MissileIn, // DS:19DE
        2 or 3 or 6 => Sound.SoundCue.Miss, // DS:19D8
        0x1C or 0x1D => Sound.SoundCue.MissileOut, // DS:19D2
        _ => Sound.SoundCue.Miss, // DS:19D8
    };

    /// <summary>
    /// MakeAttack (0x1407F) alone, without <see cref="NoteAttackDirection"/>: the free attacks of a move (0x130AD) call
    /// it this way. A defender that drops leaves the combat map (0x3154B via 0x12AF4; <see cref="CombatMap.Downed"/>).
    /// </summary>
    public FightRules.AttackOutcome MakeAttack(EclCharacter attacker, EclCharacter defender, bool fromBehind = false, byte[]? ammo = null)
    {
        if (Sotsb)
            return MakeAttackSeam?.Invoke(attacker, defender, fromBehind)
                   ?? MakeAttackSotsb(attacker, defender, fromBehind, ammo); // tpov_00c9:16c7
        if (Cotab)
        {
            AttackAmmoSeam?.Invoke(ammo);
            return MakeAttackSeam?.Invoke(attacker, defender, fromBehind)
                   ?? MakeAttackCotab(attacker, defender, fromBehind, ammo); // tpov_008d:19db
        }
        var dRec = Record(defender);
        var aRec = Record(attacker);
        AttackStarting?.Invoke(attacker, defender);
        if (dRec[CombatRecord.FlankCount] < 3 && !fromBehind)
        {
            byte before = dRec[CombatRecord.Facing];
            dRec[CombatRecord.Facing] = (byte)Geometry.DirectionToward(defender, attacker); // 0x14085–0x140E1
            DefenderTurned?.Invoke(defender, before);
        }
        AttackPanel?.Invoke(attacker); // 0x140FE
        aRec[CombatRecord.Facing] = (byte)Geometry.DirectionToward(attacker, defender); // 0x14113 (0x31232)
        AttackPosed?.Invoke(attacker);
        aRec.Other = defender; // 0x14118
        var outcome = new FightRules.AttackOutcome(false, defender[FightRules.InPlay] == 0, true, 0, 0);
        int hpBefore = defender.Hp;
        // The missile's flight (0x14152 → 0x14EAB, before the attacks-left test).
        if (ammo is not null)
            MissileFlight(attacker, defender, ammo);
        // 0x14155–0x1417E: a second 0x14EAB, whatever the ammunition (melee too), when the attacker's weapon (+0xCC)
        // has type 0x2F, with the weapon as the missile. With no weapon the program reads type byte 0000:002E, the low
        // byte of INT 0Bh's segment: 0x00 for the BIOS vector (DOSBox-X, a stock machine; MS-DOS STACKS leaves it) →
        // no flight, taken here. An IRQ 3 driver's segment ending in 0x2F would give a flight: a machine artifact,
        // rule (b) (combat-menu.md).
        if (FightRules.Equipment(attacker, Items)[FightRules.SlotWeapon] is { Length: > 0x2E } weapon && weapon[0x2E] == 0x2F)
            MissileFlight(attacker, defender, weapon);
        if (attacker[CreatureField.Attacks] > 0 || attacker[CreatureField.Attacks + 1] > 0)
        {
            var saved = State.Current;
            State.Current = attacker;
            outcome = FightRules.RollAttacks(attacker, defender, fromBehind, State, Items, Memory, Random, Effects, Geometry);
            if (defender[FightRules.InPlay] == 0 && Geometry is CombatMap map && map.OnMap(defender))
                map.Downed(defender, State, sound: !State.FrontEndPlaysDowned);
            if (ammo is not null)
                FightRules.DropSpentWeapon(attacker, ammo, State, Encounter, Items);
            RecalculateStats(attacker); // START 0x1758 at 0x14299: also undoes the large-creature dice of 0x13C01
            State.Current = saved;
        }
        if (outcome.ActionsDone)
            FightRules.EndActions(aRec);
        AttackMade?.Invoke(attacker, defender, outcome, hpBefore);
        return outcome;
    }
}

/// <summary>
/// A test <see cref="IFightGeometry"/> on fixed squares, not the program's: Chebyshev distance and the sign of the
/// offset as one of 8 directions (0 N, clockwise; 8 for the same square). The program's rules (0x14E38, START 0x30FB)
/// are <see cref="CombatMap"/>'s; this one is for tests that do not need them.
/// </summary>
public sealed class GridGeometry : IFightGeometry
{
    private readonly Dictionary<EclCharacter, (int X, int Y)> _at = new(ReferenceEqualityComparer.Instance);
    public void Place(EclCharacter c, int x, int y) => _at[c] = (x, y);
    public (int X, int Y) At(EclCharacter c) => _at.TryGetValue(c, out var p) ? p : (0, 0);

    public int Distance(EclCharacter a, EclCharacter b)
    {
        var (ax, ay) = At(a);
        var (bx, by) = At(b);
        return Math.Max(Math.Abs(ax - bx), Math.Abs(ay - by));
    }

    public int DirectionToward(EclCharacter from, EclCharacter to)
    {
        var (fx, fy) = At(from);
        var (tx, ty) = At(to);
        int dx = Math.Sign(tx - fx), dy = Math.Sign(ty - fy);
        return (dx, dy) switch
        {
            (0, -1) => 0, (1, -1) => 1, (1, 0) => 2, (1, 1) => 3, (0, 1) => 4, (-1, 1) => 5, (-1, 0) => 6, (-1, -1) => 7,
            _ => 8,
        };
    }
}
