using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>What the rest loop shows or asks (the Client's screens; tests script it).</summary>
public interface ICampRestUi
{
    /// <summary>The rest-time menu (0x244ED, <see cref="RestTimeMenu"/>): true when the player chose Rest.</summary>
    bool ChooseRestTime(RestTimeMenu menu);

    /// <summary>
    /// Polled once per rest tick (0x24B1D): a key waiting? Then the rest time is shown and the stop question asked; true
    /// = stop. Front ends without a key buffer answer here when input arrived since the last poll.
    /// </summary>
    bool StopAsked();

    /// <summary>The rest time redrawn (0x243BC with no highlight): every 5 ticks and before each message.</summary>
    void ShowRestTime();

    /// <summary>Every 288 ticks (0x2463D): the heal message (always), then a key; <paramref name="anyone"/>: the party list is redrawn.</summary>
    void PartyHealed(bool anyone);

    /// <summary>
    /// The heal message with or without the rest time drawn first: Curse's rest loop (tpov_00b6:08a1) draws the rest
    /// time only when it runs with its display flag, which its FIX (tpov_009d:2338) passes as 0
    /// (<see cref="CampRest.Run(ICampRestUi, bool)"/> with quiet). The plain rest always draws it.
    /// </summary>
    void PartyHealed(bool anyone, bool showRestTime) => PartyHealed(anyone);

    /// <summary>A pending spell memorised (0x246F1: its message and the spell name, then a key).</summary>
    void Memorised(EclCharacter c, int spell);

    /// <summary>A pending scroll spell scribed (0x247B3: its message and the spell name, then a key).</summary>
    void Scribed(EclCharacter c, int spell);

    /// <summary>The interruption (0x24BD6: the interruption message in white, then a key).</summary>
    void Interrupted();
}

/// <summary>
/// The rest-time menu (GAME.OVR 0x244ED): the highlighted word of the rest time (2 minutes, 3 hours, 4 days; starts
/// at 2) and the keys. Rest (or Enter) rests; Y / H / M pick days / hours / minutes; I adds one to the highlighted
/// word, 5 to the minutes word when minutes are highlighted; D takes one off (5 minutes) through the borrow 0x24246;
/// both then carry (0x2416F). The extended keys: Up = I, Down = D, Left = the next word up (days wrap to minutes),
/// Right = the next word down (minutes wrap to days). Escape or Exit leaves without resting.
/// </summary>
/// <remarks>
/// The shell's one rest-time menu (backlog step 18b, merge step 2), asked by <see cref="GoldBox.Core.Shell.ShellRest"/>.
/// The carry and the borrow are the game's clock rule: PoR's, Curse's and SotSB's <see cref="CampTime"/> (the
/// constructor with the party), Pools of Darkness's <see cref="PodClock"/> (<see cref="Pod"/>, <c>tpov_00b2:05f1</c>:
/// the same words and arithmetic on PoD's limits, <c>:02b5</c> / <c>:038a</c>). The keys are the shell's (PoD's own menu
/// ignored Left / Right; the shell moves the word on every game).
/// </remarks>
public sealed class RestTimeMenu(CampState state, Action<CampState> validate, Action<CampState, int, int> decrement)
{
    /// <summary>The menu on <see cref="CampTime"/>'s carry and borrow (PoR 0x2416F / 0x24246; Curse's and SotSB's alike).</summary>
    public RestTimeMenu(CampState state, EclParty? party)
        : this(state, s => CampTime.Validate(s, party), (s, count, unit) => CampTime.Decrement(s, count, unit, party))
    {
    }

    /// <summary>Pools of Darkness's rest-time menu (<c>tpov_00b2:05f1</c>) on <see cref="PodClock"/>'s carry (<c>:02b5</c>)
    /// and borrow (<c>:038a</c>); the menu drops their year-carried answers, as the program does.</summary>
    public static RestTimeMenu Pod(CampState state, IList<EclCharacter> party) =>
        new(state, s => PodClock.Validate(s, party), (s, count, unit) => PodClock.Decrement(s, count, unit, party));

    public CampState State { get; } = state;

    /// <summary>The highlighted rest-time word: <see cref="CampTime.TenMinutes"/> (minutes), Hours or Days.</summary>
    public int Selected { get; set; } = CampTime.TenMinutes;

    public enum Key { Rest, Days, Hours, Minutes, Inc, Dec, Exit, Up, Down, Left, Right }

    /// <summary>Applies a key; returns true (rest), false (leave) or null (the menu stays).</summary>
    public bool? Press(Key key)
    {
        key = key switch { Key.Up => Key.Inc, Key.Down => Key.Dec, _ => key };
        switch (key)
        {
            case Key.Left:
                if (++Selected > CampTime.Days) Selected = CampTime.TenMinutes;
                return null;
            case Key.Right:
                if (--Selected < CampTime.TenMinutes) Selected = CampTime.Days;
                return null;
            case Key.Rest:
                return true;
            case Key.Exit:
                return false;
            case Key.Days:
                Selected = CampTime.Days;
                return null;
            case Key.Hours:
                Selected = CampTime.Hours;
                return null;
            case Key.Minutes:
                Selected = CampTime.TenMinutes;
                return null;
            case Key.Inc:
                if (Selected == CampTime.TenMinutes)
                    State.RestTime[CampTime.Minutes] += 5;
                else
                    State.RestTime[Selected]++;
                validate(State);
                return null;
            case Key.Dec:
                if (Selected == CampTime.TenMinutes)
                    decrement(State, 5, CampTime.Minutes);
                else
                    decrement(State, 1, Selected);
                validate(State);
                return null;
        }
        return null;
    }

    /// <summary>Days, hours and minutes as 0x243BC shows them: two digits each, minutes = 10 × ten-minutes + minutes.</summary>
    public (int Days, int Hours, int Minutes) Shown =>
        (State.RestTime[CampTime.Days], State.RestTime[CampTime.Hours],
         10 * State.RestTime[CampTime.TenMinutes] + State.RestTime[CampTime.Minutes]);
}

/// <summary>
/// Resting in camp (GAME.OVR 0x24A66, reached from the camp's Rest and the Magic menu's Rest through 0x17FAB). Rolls
/// come from the game's generator through <see cref="FightRules.Dice"/>.
/// </summary>
public sealed class CampRest(EclMemory memory, CampState state, CampSpells spells, Func<ushort, ushort> random,
    Action<EclCharacter, byte[]> removeEffect, Func<EclCharacter, bool> heal)
{
    /// <summary>VM cells (zone $6B00 + 0x5A4 / 0x5A6): rest ticks between interruption rolls, and the roll's percent.</summary>
    public const ushort SafeTicksCell = 0x6DD2, InterruptPercentCell = 0x6DD3;

    /// <summary>Curse's cells of the same two words (<c>tpov_00b6:0cef</c>: [DS:4FB6]+0x5A4 / +0x5A6 = VM $7ED2 / $7ED3;
    /// its camp vectors write them, e.g. ECL2 block 2 $8108: 96 ticks, 10 %, and the script init clears both).</summary>
    public const ushort CotabSafeTicksCell = 0x7ED2, CotabInterruptPercentCell = 0x7ED3;

    /// <summary>The game's interruption cells: Curse's $7ED2 / $7ED3 under Curse's, SotSB's and CoK's handlers (CoK
    /// <c>tpov_00af:0e3e</c>: [DS:4B2C] + 0x5A4 / +0x5A6, the $7C00 area; s221 K1), else PoR's $6DD2 / $6DD3.</summary>
    public static (ushort SafeTicks, ushort Percent) InterruptCells(EclMemory memory) =>
        memory.Profile.Handlers is GoldBox.Core.Ecl.Profiles.EclHandlerSet.Cotab or GoldBox.Core.Ecl.Profiles.EclHandlerSet.Sotsb
            or GoldBox.Core.Ecl.Profiles.EclHandlerSet.Cok or GoldBox.Core.Ecl.Profiles.EclHandlerSet.Dkk
            ? (CotabSafeTicksCell, CotabInterruptPercentCell) : (SafeTicksCell, InterruptPercentCell);

    /// <summary>
    /// Whether REST and FIX are on the shell's camp line (and REST on its Magic line): the 1992 rule
    /// (<see cref="Shell.Rules1992.CampRules1992.RestOffered"/>) on this game's interruption cells, the rest left out
    /// where the first tick's roll always interrupts (percent 100 or more, a roll every tick). PoR's own camp menu
    /// (0x196A0, line DS:0508), Curse's (<c>tpov_009d:242b</c>, DS:042E) and SotSB's (<c>tpov_00e1:30df</c>, DS:03D7)
    /// pass a fixed line and never hide Rest; the shell's 1992 rule is standard on them (s193; docs/re/rules-1992.md
    /// section 5).
    /// </summary>
    public static bool RestOffered(EclMemory memory)
    {
        var (safe, percent) = InterruptCells(memory);
        return Shell.Rules1992.CampRules1992.RestOffered(memory.Read(percent), memory.Read(safe));
    }

    /// <summary>Rest ticks per whole-party heal (0x2463D: 0x120, a day of 5-minute ticks).</summary>
    public const int HealTicks = 288;

    public EclMemory Memory { get; } = memory;

    /// <summary>Curse's handlers, and SotSB's (its rest unit <c>tpov_010c</c> is Curse's <c>tpov_00b6</c> on its offsets,
    /// docs/re/sotsb-town.md section 2) and CoK's (<c>tpov_00af</c>, the same routines on its offsets; checked by
    /// CokCampRestProgramTests, s221 K1): the camp follows Curse's rest routines where they differ (<see cref="PrepTick"/>).</summary>
    private bool Cotab => Memory.Profile.Handlers is GoldBox.Core.Ecl.Profiles.EclHandlerSet.Cotab or GoldBox.Core.Ecl.Profiles.EclHandlerSet.Sotsb
        or GoldBox.Core.Ecl.Profiles.EclHandlerSet.Cok or GoldBox.Core.Ecl.Profiles.EclHandlerSet.Dkk;

    public CampState State { get; } = state;
    public CampSpells Spells { get; } = spells;

    private IReadOnlyList<EclCharacter> Party => Memory.Party?.Members ?? [];

    /// <summary>
    /// 0x17FAB (the camp's and the Magic menu's Rest): the rest time is set to the longest preparation time in the
    /// party (<see cref="CampSpells.PrepMinutes"/>, which also stores each member's base hours): hours = m div 60,
    /// ten minutes = (m − 60·hours) div 10, minutes = m mod 10 (days untouched: 0 after camp entry); then the rest
    /// (<see cref="Run"/>); afterwards the rest time is cleared. Returns whether the rest was interrupted.
    /// </summary>
    public bool RestForPreparation(ICampRestUi ui)
    {
        ushort max = 0;
        foreach (var c in Party)
        {
            ushort m = Spells.PrepMinutes(c);
            if (max < m)
                max = m;
        }
        var t = State.RestTime;
        t[CampTime.Hours] = (ushort)(max / 60);
        t[CampTime.TenMinutes] = (ushort)((max - 60 * t[CampTime.Hours]) / 10);
        t[CampTime.Minutes] = (ushort)(max % 10);
        bool interrupted = Run(ui);
        Array.Clear(t);
        return interrupted;
    }

    /// <summary>
    /// 0x24A66: preparation timers of the party positions := 0, every effect flag DS:471E := 1, the rest-time menu.
    /// Unless left, while rest time remains: a key offers to stop; else one tick: rest time − 5 minutes (0x24246);
    /// every 5th tick the rest time is shown; the clock + 5 minutes with the effect timeout (0x241A1); the heal
    /// count (0x2463D); the preparation timers (0x248D6, 0x2497E); then, when $6DD2 &gt; 0, DS:49FB + 1 and at
    /// $6DD2 or more it restarts at 0 and 1d100 ≤ $6DD3 interrupts the rest. Returns whether it was interrupted.
    /// </summary>
    public bool Run(ICampRestUi ui) => Run(ui, quiet: false);

    /// <summary>
    /// The rest loop; <paramref name="quiet"/> is Curse's rest loop (tpov_00b6:0cef) with its display flag 0, as its FIX
    /// calls it: the rest time set by the caller, no rest-time menu, no key poll or stop question, the rest time not
    /// shown every 5th tick nor before the heal message (docs/re/cotab-fix.md). The ticks are the same.
    /// </summary>
    public bool Run(ICampRestUi ui, bool quiet) => Run(ui, quiet, prepare: true);

    /// <summary>
    /// The rest loop as <see cref="Run(ICampRestUi, bool)"/>; with <paramref name="prepare"/> false no pending spell is
    /// finished (Pools of Darkness's FIX sets DS:AE64 around its rests, Death Knights' DS:C46F, and the rest's memorise and scribe steps
    /// tpov_00b2:07c4 / :08a2 then do nothing and return 0, so each timer is reloaded with 0; the hourly step runs).
    /// </summary>
    public bool Run(ICampRestUi ui, bool quiet, bool prepare)
    {
        for (int i = 0; i < Party.Count && i < State.PrepTimers.Length; i++)
            State.PrepTimers[i] = 0;
        Array.Fill(State.EffectFlags, (byte)1);
        byte tick = 0, shown = 0;
        bool interrupted = false;
        bool stop = !quiet && !ui.ChooseRestTime(new RestTimeMenu(State, Memory.Party));
        while (!stop && State.RestTimeLeft)
        {
            if (!quiet && ui.StopAsked())
                stop = true;
            if (stop)
                break;
            CampTime.Decrement(State, 5, CampTime.Minutes, Memory.Party);
            if (++shown >= 5)
            {
                if (!quiet)
                    ui.ShowRestTime();
                shown = 0;
            }
            CampTime.Advance(Memory, State, CampTime.Minutes, 5, removeEffect);
            HealTick(ui, quiet);
            PrepTick(ui, prepare);
            PrepBaseTick(ref tick, ui, prepare);
            var (safeCell, percentCell) = InterruptCells(Memory);
            ushort safe = Memory.Read(safeCell);
            if (safe > 0)
            {
                State.IntervalTicks++;
                if (State.IntervalTicks >= safe)
                {
                    State.IntervalTicks = 0;
                    if (FightRules.Dice(random, 1, 100) <= Memory.Read(percentCell))
                    {
                        ui.Interrupted();
                        stop = true;
                        interrupted = true;
                    }
                }
            }
        }
        return interrupted;
    }

    /// <summary>
    /// 0x2463D: DS:6DD8 + 1; at 288 each party member is healed 1 HP (0x2C647 without bypass), the message shows
    /// whoever was healed, and the count restarts.
    /// </summary>
    private void HealTick(ICampRestUi ui, bool quiet)
    {
        State.HealTicks++;
        if (State.HealTicks < HealTicks)
            return;
        bool anyone = false;
        foreach (var c in Party)
            if (heal(c))
                anyone = true;
        if (quiet)
            ui.PartyHealed(anyone, showRestTime: false);
        else
            ui.PartyHealed(anyone);
        State.HealTicks = 0;
    }

    /// <summary>
    /// 0x248D6: each member's timer DS:6DD0 − 1 (a byte: 0 wraps to 255). At 0 with record 0x2C = 0 a pending spell is
    /// finished, scribing first (0x247B3), else memorising (0x246F1), and the timer is reloaded with 3 × the level of
    /// the next pending one (0 when none). Curse (<c>tpov_00b6:0b4d</c>, read s150) lowers a timer only while it is
    /// above 0 (DS:758D + member, no wrap), so a member with nothing pending is tested every tick.
    /// </summary>
    private void PrepTick(ICampRestUi ui, bool prepare = true)
    {
        for (int i = 0; i < Party.Count && i < State.PrepTimers.Length; i++)
        {
            var c = Party[i];
            if (!Cotab || State.PrepTimers[i] != 0)
                State.PrepTimers[i]--;
            if (State.PrepTimers[i] != 0 || c[CampSpells.PrepHours] != 0)
                continue;
            bool done = false;
            int lvl = 0;
            if (prepare)
            {
                lvl = Spells.FinishScribe(c, ref done, ui.Scribed);
                if (lvl == 0)
                    lvl = Spells.FinishMemorise(c, ref done, ui.Memorised);
            }
            State.PrepTimers[i] = (byte)(lvl * 3);
        }
    }

    /// <summary>
    /// 0x2497E: every 12th tick (an hour), each member with record 0x2C above 0 (signed) loses one; reaching 0, its
    /// timer is set to 3 × the level of its first pending scroll spell, else of its first pending memorised spell.
    /// </summary>
    private void PrepBaseTick(ref byte tick, ICampRestUi ui, bool prepare = true)
    {
        if (++tick < 12)
            return;
        tick = 0;
        for (int i = 0; i < Party.Count && i < State.PrepTimers.Length; i++)
        {
            var c = Party[i];
            if ((sbyte)c[CampSpells.PrepHours] <= 0)
                continue;
            c[CampSpells.PrepHours]--;
            if (c[CampSpells.PrepHours] != 0)
                continue;
            bool done = true;
            int lvl = prepare ? Spells.FinishScribe(c, ref done, ui.Scribed) : 0;
            if (lvl == 0 && prepare)
                lvl = Spells.FinishMemorise(c, ref done, ui.Memorised);
            State.PrepTimers[i] = (byte)(lvl * 3);
        }
    }
}
