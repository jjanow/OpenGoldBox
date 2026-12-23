using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's fight loop (<c>tpov_005f</c>, docs/re/pod-combat.md section 3) where it is not SotSB's
/// <see cref="Fight.Sotsb"/>. Taken when <see cref="Pod"/> is set (a PoD kit sets <see cref="Sotsb"/> too).
/// </summary>
public sealed partial class Fight
{
    /// <summary>Pools of Darkness's fight (<see cref="FightKit.Pod"/>): SotSB's routines with PoD's variants.</summary>
    public bool Pod { get => _pod || Dqk; init => _pod = value; }

    private readonly bool _pod;

    /// <summary>The Dark Queen of Krynn's fight: Pools' with her differences (<see cref="FightKit.Dqk"/>).</summary>
    public bool Dqk { get; init; }

    /// <summary>DS:C592: LOADMON's count of records with byte 0x13A set (<see cref="EclVm.PodC592"/>, the
    /// program's one INC at <c>tpov_0040</c> OVR 0x6C2; CLRMON <c>tpov_00ec:3e0e</c> zeroes it; nothing in the fight
    /// writes it). The turn menu's Turn (<c>tpov_005f:0de4</c> / <c>:09c4</c>) and the AI's heal step
    /// (<c>tpov_0062:024f</c>) compare the combat byte +0x10 with it. Set by the host from the VM.</summary>
    public byte PodC592 { get; set; }

    /// <summary>The turn menu's View (PoD <c>tpov_00aa:0c9d</c>(var done) with the game mode 5) as the host runs it on the
    /// creature, answering done; null: the menu's <see cref="IFightItemScreens.View(Fight, EclCharacter, FightMenu)"/>.</summary>
    public Func<EclCharacter, bool>? PodView { get; set; }

    /// <summary>The turn menu's Use (PoD <c>tpov_005f:09c4</c>: DS:AAE5 := 2, then the Items page <c>tpov_00aa:1067</c>(var
    /// done) with the game mode 5) as the host runs it on the creature, answering done (s186); null: the menu's
    /// <see cref="IFightItemScreens.Use(Fight, EclCharacter, FightMenu)"/>.</summary>
    public Func<EclCharacter, bool>? PodUse { get; set; }

    /// <summary>The game's in-fight Ready where it is not PoR's 0x2250A (<see cref="ItemCommands.Ready"/>): PoD
    /// <c>tpov_00aa:1845</c> (<see cref="PodReady.ReadyInFight"/>), set by a PoD kit. The WEAPON SETS swaps
    /// (<see cref="WeaponSets"/>) ready through it; null: PoR's.</summary>
    public Func<EclCharacter, byte[], ReadyResult>? ReadyItem { get; set; }

    /// <summary>The turn menu that runs <see cref="PodView"/> / <see cref="PodUse"/> now (the aim of an item's cast,
    /// <see cref="PodItemCast"/>); null outside them.</summary>
    public FightMenu? PodMenu { get; internal set; }

    /// <summary>
    /// PoD <c>tpov_00bb:121c</c>(spell, ai, 0, var done) in a fight from the Items page's Use (<c>tpov_00aa:1e0a</c>,
    /// <see cref="PodUse"/>; read s186): the third argument 0, so no announce (<c>:6cf9</c> runs only with it set and
    /// DS:AE61 clear); in a fight no combat-only question; the pick DS:AB3E entry 0 (the fight's aim for a player, the
    /// AI's for a computer-controlled user, <paramref name="ai"/>): picked, the cast's sound and picture, then with DS:AE61
    /// clear the memorised copy marked spent (<c>tpov_00ec:186d</c>) and the
    /// spell's routine; not picked, a player is asked DS:14D1 (No: aimed again), then DS:14FA and with DS:AE61 clear the
    /// copy marked spent. DS:AE61 = <paramref name="item"/> (<c>tpov_00aa:1e0a</c> sets it to 1 before every cast, a
    /// scroll's too: no memorised copy is spent; read s186). Here: the
    /// fight's cast <see cref="FightSpells.CastNow"/> with its announce off, on the turn menu's aim
    /// (<see cref="FightMenu.PickForItem"/>: its abort question and re-aim) or, for a user the computer runs, its pick <c>tpov_00a1:1f46</c>
    /// (<see cref="EffectHandlers.PodFightPick"/>; Curse's before s232).
    /// Answers whether the spell ran (before s186 an item's cast in a fight was refused).
    /// </summary>
    public bool PodItemCast(EclCharacter user, int spell, bool ai, bool item)
    {
        if (Spells is not FightSpells fs)
            return false;
        bool saved = fs.UsingItem;
        var announce = fs.Announce;
        fs.UsingItem = item;
        fs.Announce = null; // tpov_00bb:121c's third argument 0
        try
        {
            return fs.CastNow(this, user, spell,
                ai || PodMenu is null ? () => fs.Effects.PodFightPick(this, fs, spell) : () => PodMenu.PickForItem(spell));
        }
        finally
        {
            fs.UsingItem = saved;
            fs.Announce = announce;
        }
    }

    /// <summary>PoD: the trigger 0x18 every creature gets once, after the fight start (<c>tpov_005f:010e</c>).</summary>
    public const int PodTriggerFightBegun = 0x18;

    /// <summary>PoD: the global byte the round clears before the turns (<c>tpov_005f:010e</c>: global byte 0x2D, VM
    /// $002E; SotSB's surprise cell $7ECB).</summary>
    public const int PodSurpriseByte = 0x2D;

    /// <summary>PoD's latch (<c>tpov_005f:010e</c>'s local [bp−1]): the turn loop has once stopped in mid-round on a side
    /// left empty or the round limit; after that the turns of every later round run to their end.</summary>
    private bool _podStoppedOnce;

    /// <summary>PoD's turn order DS:AEED + 4k as it stands (slot k = index k − 1), for the turn menu's Delay
    /// (<see cref="FightMenu.PodDelayOrder"/>); empty outside the turns.</summary>
    internal IList<EclCharacter> PodOrder => _sotsbOrder;

    /// <summary>DS:B011, the slot whose turn runs (1-based). The turn menu's Delay and quick keys lower it by one: the
    /// loop (<see cref="TurnsPod"/>) then runs that slot again.</summary>
    internal int PodSlot
    {
        get => _sotsbSlot + 1 - (_sotsbDelayed ? 1 : 0);
        set
        {
            if (value < PodSlot)
                _sotsbDelayed = true;
        }
    }

    /// <summary>
    /// PoD <c>tpov_005f:010e</c> after the fight start (<c>tpov_0065:1c1e</c>): for each creature in list order the
    /// effects of trigger 0x18 (<c>tpov_00e2:04dd</c>). The call of <c>tpov_00a1:4943</c> before the start is
    /// <see cref="PodLeadership.Apply"/>, run by <see cref="FightKit.Create"/>.
    /// </summary>
    private void StartRoundsPod()
    {
        if (Dqk)
            State.SotsbLure = null; // DS:B45B, the kender who taunts
        foreach (var c in List.ToList())
            Effects.Trigger(PodTriggerFightBegun, c, State);
    }

    /// <summary>
    /// PoD's round (the loop body of <c>tpov_005f:010e</c>): the team count (<c>tpov_00ec:2a17</c>), the round start for
    /// every creature in list order (PoD <c>tpov_00a1:0000</c>, <see cref="PodRoundStart.BeginRound"/>, the special square
    /// from PoD's scan <c>tpov_0135:0d94</c>(creature, 8)), the global byte 0x2D cleared,
    /// the turn order (<c>tpov_005f:0707</c> = SotSB's <c>tpov_0089:0741</c>, <see cref="FightRules.TurnOrderSotsb"/>,
    /// compared instruction by instruction), the turns (<see cref="TurnsPod"/>), the end of round
    /// (<see cref="EndOfRoundPod"/>).
    /// </summary>
    private void RoundPod(out bool done)
    {
        FightRules.CountTeams(List, State);
        var map = Geometry as CombatMap;
        var g = Memory.PodGlobals;
        byte surprise = g.Length > PodRoundStart.SurpriseByte ? g[PodRoundStart.SurpriseByte] : (byte)0;
        byte partyMove = g.Length > PodRoundStart.PartyMoveByte ? g[PodRoundStart.PartyMoveByte] : (byte)0;
        foreach (var c in List)
            if (PodRoundStartSeam is { } seam)
                seam(c);
            else
                PodRoundStart.BeginRound(c, Record(c), State, Items, Random, Effects, // PoD tpov_00a1:0000
                    map?.ProbePod(c, CombatTables.Center).Special ?? 0, surprise, partyMove);
        if (Dqk && PodRoundStartSeam is null)
            foreach (var c in List)
                Record(c)[CombatRecord.Movement] = PodMovement(c); // 0x0A63F, no draws
        if (Memory.PodGlobals.Length > PodSurpriseByte)
            Memory.PodGlobals[PodSurpriseByte] = 0;
        bool stopped = TurnsPod(FightRules.TurnOrderSotsb(List, c => Record(c).InitiativeValue, Random));
        EndOfRoundPod(out done, stopped);
    }

    /// <summary>
    /// The turns of PoD <c>tpov_005f:010e</c>: SotSB's loop (<see cref="TurnsSotsb"/>: DS:B011 = 1, the turn
    /// <c>tpov_005f:086f</c> = SotSB's <c>tpov_0089:089e</c> on slot DS:B011 while it holds a creature, none past 0x48),
    /// with PoD's stop: after every turn the teams are counted (<c>tpov_00ec:2a17</c>), and when a side is empty or the
    /// round limit DS:AE8E is not above the counter DS:AE8D, the loop stops there, once in the fight (the latch
    /// <see cref="_podStoppedOnce"/>; the end of round runs next and its continue question may go on).
    /// </summary>
    internal bool TurnsPod(List<EclCharacter> order)
    {
        bool stopped = false;
        _sotsbOrder = order;
        int again = 0;
        for (_sotsbSlot = 0; _sotsbSlot < _sotsbOrder.Count && _sotsbSlot < FightRules.SotsbOrderSlots; _sotsbSlot++)
        {
            var c = _sotsbOrder[_sotsbSlot];
            _sotsbDelayed = false;
            if (PodTurnSeam is { } turn)
                turn(c);
            else
                TurnSotsb(c);
            if (Dqk)
                DqkBursts();
            bool repeat = _sotsbDelayed || Record(c).InitiativeValue == SotsbQuickInitiative;
            if (repeat && ++again > MaxSotsbRepeats)
            {
                Diagnostics.Add($"slot {_sotsbSlot + 1} ran {again} times in one round; the round goes on");
                repeat = false;
            }
            if (repeat)
                _sotsbSlot--;
            FightRules.CountTeams(List, State);
            if ((State.TeamCount[0] == 0 || State.TeamCount[1] == 0 || State.IdleRoundsOver) && !_podStoppedOnce)
            {
                _podStoppedOnce = true;
                stopped = true;
                break;
            }
        }
        _sotsbOrder = [];
        return stopped;
    }

    /// <summary>
    /// PoD <c>tpov_005f:0fdc</c>, the end of round: SotSB's <see cref="EndOfRoundSotsb"/> step for step (the clock
    /// <c>tpov_00b2:02e7(1, 1)</c>, the counter DS:AE8D + 1, per creature trigger 0x13, the terrain check and the dying
    /// count (PoD +0x0D, our +0x0E), the dying party member's line, the team count, the view, the end test and the continue
    /// question) with PoD's differences: the loop's done flag comes in (<paramref name="doneIn"/>: the turns stopped in
    /// mid-round) and stays set unless the continue question is answered yes; after the clock the first cloud list's handler 40 is called with 0
    /// (<c>tpov_00e2:237b(0)</c>: <see cref="EffectHandlers.PodEndClouds"/>, or <see cref="PodRoundCloudTick"/> when set); the enemy
    /// hit points by <see cref="UpdateHostileHpPercentPod"/> (status 9 left out); the terrain check is PoD's
    /// <c>tpov_00e2:0caf</c>(1, 0, creature) (here <see cref="IFightEffects.Terrain"/>): the 1 skips the Stinking Cloud
    /// square's part (it runs on entering a square only, the step's call passes 0), the 0 gives no saving throw against
    /// a Blade Barrier square (the cast's call passes 1). Confirmed under emulation (pod_endround_oracle.py, 700 cases,
    /// PodEndOfRoundProgramTests): PoD tpov_005f:0fdc.
    /// </summary>
    public void EndOfRoundPod(out bool done, bool doneIn = false)
    {
        MinutePassed?.Invoke();
        if (PodRoundCloudTick is { } tick)
            tick();
        else if (Effects is EffectHandlers fx)
            fx.PodEndClouds(0); // PoD tpov_00e2:237b(0)
        State.RoundCounter++;
        if (Pod)
            UpdateHostileHpPercentPod(List, State);
        else
            FightRules.UpdateHostileHpPercent(List, State); // DKoK tpov_0089:2a6f: every status counts
        foreach (var c in List)
            FightRules.EndOfRoundCreature(c, State, Effects);
        if (PartyMemberDying is { } dying && FightMenu.Bandage(this, false) is not null)
            dying();
        FightRules.CountTeams(List, State);
        RoundViewRedrawn?.Invoke();
        done = doneIn || State.TeamCount[0] == 0 || State.TeamCount[1] == 0 || State.IdleRoundsOver;
        if (State.TeamCount[0] != 0 && State.TeamCount[1] == 0 && !NoContinueQuestion && Controller.ContinueBattle())
            done = false;
    }

    /// <summary>[Test seam] Replaces PoD's round start <c>tpov_00a1:0000</c> (the fight-loop oracle traps it).</summary>
    internal Action<EclCharacter>? PodRoundStartSeam { get; set; }

    /// <summary>[Test seam] Replaces the turn <c>tpov_005f:086f</c> in PoD's turn loop (the fight-loop oracle traps it).</summary>
    internal Action<EclCharacter>? PodTurnSeam { get; set; }

    /// <summary>PoD: the end of round's cloud call <c>tpov_00e2:237b(0)</c> (its place after the clock and its argument 0
    /// confirmed by PoD's end-of-round oracle): replaces <see cref="EffectHandlers.PodEndClouds"/>(0), which runs when
    /// null.</summary>
    public Action? PodRoundCloudTick { get; set; }

    /// <summary>
    /// PoD <c>tpov_00a1:2939</c>, the enemy side's hit points as a percentage in steps of 5 (DS:AED9): PoR's 0x15074
    /// (<see cref="FightRules.UpdateHostileHpPercent"/>) over the hostile creatures (byte 1) whose status is not 9: cur =
    /// Σ HP of those in play, max = Σ maximum HP; when max &gt; 0, low byte of ((20 · cur, 16 bits) ÷ max) × 5.
    /// </summary>
    public static void UpdateHostileHpPercentPod(IEnumerable<Ecl.EclCharacter> list, FightState fight)
    {
        ushort cur = 0, max = 0;
        foreach (var c in list)
        {
            if (c[FightRules.Hostile] != 1 || c[FightRules.Status] == 9)
                continue;
            if (c[FightRules.InPlay] != 0)
                cur = (ushort)(cur + c[FightRules.Hp]);
            max = (ushort)(max + c[FightRules.HpMax]);
        }
        if (max > 0)
            fight.HostileHpPercent = (byte)((ushort)(20 * cur) / max * 5);
    }
}
