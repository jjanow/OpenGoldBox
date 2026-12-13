using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;

namespace GoldBox.Core.Game;

// Pools of Darkness v1.10's camp time keeping and rest (docs/re/pod-camp.md): the rest unit tpov_00b2 (GAME.OVR
// 0x2780D–0x2857A). The program variables live in CampState (the rest time DS:AE65, the heal count DS:AE7B, the
// interruption count DS:8812, the effect flags DS:82E6, the preparation timers DS:AE73) and in PodCampRest; the clock
// is the seven global bytes 4..10 (VM $0005–$000B, EclMemory.PodGlobals).

/// <summary>PoD's clock and rest-time arithmetic (<c>tpov_00b2:01e9</c>, <c>:02b5</c>, <c>:02e7</c>, <c>:038a</c>).</summary>
public static class PodClock
{
    /// <summary>The carry limits DS:6D0A (PoD): 10, 10, 6, 24, 30, 12, 100 (SotSB's).</summary>
    public static readonly ushort[] Limits = [10, 10, 6, 24, 30, 12, 100];

    /// <summary>The clock's first global byte (index 0; byte 4 = VM $0005), seven bytes.</summary>
    public const int FirstGlobal = 4;

    /// <summary>The party-size global byte 0x1F (VM $0020).</summary>
    public const int PartySizeGlobal = 0x1F;

    /// <summary>The camp's interruption globals: byte 0x2A (VM $002B) rest ticks between rolls, 0x2B ($002C) the roll's percent.</summary>
    public const int SafeTicksGlobal = 0x2A, InterruptPercentGlobal = 0x2B;

    /// <summary>
    /// PoD <c>tpov_00b2:01e9</c>(var t): one carry pass over a clock-shaped array of seven words: a word at or over its
    /// limit (<see cref="Limits"/>) loses it and the next word gains 1; the year word (index 6) ages every party member
    /// by one (record word 0xB0, <see cref="CreatureField.Age"/>), loses the limit and sets DS:9CFE. Returns true then.
    /// </summary>
    public static bool Carry(ushort[] t, IEnumerable<EclCharacter> party)
    {
        bool aged = false;
        for (int i = 0; i < 7; i++)
        {
            if (t[i] < Limits[i])
                continue;
            if (i == 6)
            {
                foreach (var c in party)
                    c.SetWord(GameClock.AgeOffset, (ushort)(c.Word(GameClock.AgeOffset) + 1));
                t[6] -= Limits[6];
                aged = true;
            }
            else
            {
                t[i + 1]++;
                t[i] -= Limits[i];
            }
        }
        return aged;
    }

    /// <summary>
    /// PoD <c>tpov_00b2:02e7</c>(unit, count), pushed (count, unit): the clock's seven bytes read as words,
    /// <paramref name="count"/> (a byte) added one at a time to word <paramref name="unit"/> with a carry
    /// (<see cref="Carry"/>) after each, the words written back as bytes; then the effect timeout
    /// (<see cref="PodCamp.TimeOutEffects"/>) by the same count and unit. Returns true when the year carried
    /// (DS:9CFE := 1).
    /// </summary>
    public static bool Advance(EclMemory memory, CampState state, int unit, int count, Action<EclCharacter, byte[]> removeEffect)
    {
        var g = memory.PodGlobals;
        var party = memory.Party?.Members ?? [];
        var t = new ushort[7];
        for (int i = 0; i < 7; i++)
            t[i] = g[FirstGlobal + i];
        bool aged = false;
        count &= 0xFF;
        for (int k = 1; k <= count; k++)
        {
            t[unit & 0xFF]++;
            aged |= Carry(t, party);
        }
        for (int i = 0; i < 7; i++)
            g[FirstGlobal + i] = (byte)t[i];
        PodCamp.TimeOutEffects(party, state.EffectFlags, memory.GameMode == 2, g[PartySizeGlobal], count, unit, removeEffect);
        if (aged)
            memory.PodYearCarried = true; // DS:9CFE
        return aged;
    }

    /// <summary>
    /// PoD <c>tpov_00b2:02b5</c>: the rest time carried (<see cref="Carry"/>), then any months fold into days (30 each,
    /// DS:6D12), months := 0, days capped at 99. Returns true when the year carried.
    /// </summary>
    public static bool Validate(CampState s, IEnumerable<EclCharacter> party)
    {
        var t = s.RestTime;
        bool aged = Carry(t, party);
        if (t[CampTime.Months] != 0)
        {
            t[CampTime.Days] = (ushort)(t[CampTime.Days] + Limits[CampTime.Days] * t[CampTime.Months]);
            t[CampTime.Months] = 0;
            if (t[CampTime.Days] > 99)
                t[CampTime.Days] = 99;
        }
        return aged;
    }

    /// <summary>
    /// PoD <c>tpov_00b2:038a</c>(unit, count), pushed (count, unit): Curse's borrow (<see cref="CampTime.Decrement"/>) on
    /// PoD's limits. Nothing when days, hours, ten minutes and minutes are all 0. While count exceeds the unit's word,
    /// the next non-zero word above it (up to days) lends one, carried down word by word; when none can (the search
    /// reaches months) the rest time is cleared (14 bytes) and count := 0. Then the word loses count and
    /// <see cref="Validate"/> runs.
    /// </summary>
    public static bool Decrement(CampState s, int count, int unit, IEnumerable<EclCharacter> party)
    {
        var t = s.RestTime;
        if (!s.RestTimeLeft)
            return false;
        count &= 0xFF;
        while (t[unit] < count)
        {
            int j = unit;
            do
                j++;
            while (t[j] == 0 && j < CampTime.Months);
            if (j == CampTime.Months)
            {
                Array.Clear(t);
                count = 0;
            }
            else
            {
                for (int k = j; k >= unit + 1; k--)
                {
                    t[k]--;
                    t[k - 1] = (ushort)(t[k - 1] + Limits[k - 1]);
                }
            }
        }
        t[unit] = (ushort)(t[unit] - count);
        return Validate(s, party);
    }
}

/// <summary>PoD's effect timeout (<c>tpov_00b2:0000</c>).</summary>
public static class PodCamp
{
    /// <summary>
    /// PoD <c>tpov_00b2:0000</c>(unit, count), pushed (count, unit): ages the party's timed effects (record word +1,
    /// minutes). In camp (DS:880C = 2, <paramref name="camping"/>) it returns unless the scan from position 1 finds a
    /// set flag DS:82E6 (<paramref name="flags"/>, position 1 at index 0): the scan stops after position
    /// <paramref name="partySize"/> (global byte 0x1F) and then tests the flag one past it, a quirk kept (the rest loop
    /// sets all 72 flags, so the walk then runs and finds nothing to age). Outside camp all 72 flags are set first. The
    /// duration (count × the limits below the unit, 16-bit) goes in steps of at most 10; per step each flagged member
    /// (flag cleared) walks its whole effect list (<see cref="EclCharacter.Effects"/>, the far list at +0x143, link +5):
    /// 0 minutes: skipped; more than the step: loses it and sets the flag; else removed (<c>tpov_00e2:0104</c> through
    /// <paramref name="removeEffect"/>) and the walk goes on at the record that followed it (SotSB's order, with no
    /// stop at the record that was last when the step began).
    /// </summary>
    public static void TimeOutEffects(IList<EclCharacter> party, byte[] flags, bool camping, int partySize, int count, int unit,
        Action<EclCharacter, byte[]> removeEffect)
    {
        bool Flag(int pos) => pos >= 1 && pos <= flags.Length && flags[pos - 1] != 0; // beyond 72: other DS bytes [?], read 0
        if (camping)
        {
            int p = 0;
            do
            {
                p++;
                if (p > partySize)
                    break;
            } while (!Flag(p));
            if (!Flag(p))
                return;
        }
        else
            Array.Fill(flags, (byte)1);
        ushort total = (ushort)(count & 0xFF);
        for (int u = unit & 0xFF; u > 1; u--)
            total = unchecked((ushort)(PodClock.Limits[u - 1] * total));
        while (total != 0)
        {
            ushort step = total < 11 ? total : (ushort)10;
            for (int pos = 1; pos <= party.Count; pos++)
            {
                if (!Flag(pos))
                    continue;
                flags[pos - 1] = 0;
                if (AgeOne(party[pos - 1], step, removeEffect))
                    flags[pos - 1] = 1;
            }
            total = total < 11 ? (ushort)0 : (ushort)(total - 10);
        }
    }

    /// <summary>One member's walk of one step; true when a record kept minutes (the flag set again).</summary>
    private static bool AgeOne(EclCharacter c, ushort step, Action<EclCharacter, byte[]> removeEffect)
    {
        var list = c.Effects;
        bool flag = false;
        int i = 0;
        while (i < list.Count)
        {
            var e = list[i];
            ushort m = (ushort)(e[1] | e[2] << 8);
            if (m == 0)
                i++;
            else if (step < m)
            {
                m -= step;
                e[1] = (byte)m;
                e[2] = (byte)(m >> 8);
                flag = true;
                i++;
            }
            else
            {
                var next = i + 1 < list.Count ? list[i + 1] : null;
                removeEffect(c, e);
                if (next is null)
                    break;
                i = list.FindIndex(x => ReferenceEquals(x, next));
                if (i < 0)
                    break; // the saved link names a record the removal took off too: freed memory in the program [?]
            }
        }
        return flag;
    }
}

/// <summary>
/// Resting in Pools of Darkness's camp (<c>tpov_00b2:0b81</c> and its ticks :0705, :09d8, :0a8f, :07c4, :08a2):
/// Curse's rest loop (<see cref="CampRest"/>) on PoD's variables. Rolls and the routines of other units come through
/// the seams.
/// </summary>
public sealed class PodCampRest(EclMemory memory, CampState state, Func<int, int> spellLevel)
{
    public EclMemory Memory { get; } = memory;
    public CampState State { get; } = state;

    /// <summary>The spell level, DS:651B + 16 · id (the spell table's level byte).</summary>
    public Func<int, int> SpellLevel { get; } = spellLevel;

    /// <summary>PoD <c>tpov_00e2:212c</c>(0, 1, member): the rest's heal of one member; true when healed.</summary>
    public Func<EclCharacter, bool> Heal { get; init; } = _ => false;

    /// <summary>PoD <c>tpov_00e2:1374</c>(count, sides), pushed (1, 100) by the interruption roll.</summary>
    public Func<int, int, int> Dice { get; init; } = (_, _) => 100;

    /// <summary>PoD <c>tpov_00e2:0104</c>: an effect record removed (with its handler); it must leave <see cref="EclCharacter.Effects"/>.</summary>
    public Action<EclCharacter, byte[]> RemoveEffect { get; init; } = (c, e) => c.Effects.Remove(e);

    /// <summary>PoD <c>tpov_00bb:6c36</c>(item): a readable item (scroll).</summary>
    public Func<byte[], bool> Readable { get; init; } = _ => false;

    /// <summary>PoD <c>tpov_00bb:6c6b</c>(spell, item, member): the scribed spell taken off the scroll (may drop the item).</summary>
    public Action<EclCharacter, byte[], int> SpendScroll { get; init; } = (_, _, _) => { };

    /// <summary>
    /// PoD <c>tpov_00b2:05f1</c>, the rest-time menu the display rest opens (<see cref="PodRestTimeMenu"/>: PoD's keys,
    /// Left / Right do nothing). The front end drives it (e.g. <see cref="PodRestTimeMenu.Run"/>); true = rest. Unset,
    /// the rest falls back to <see cref="ICampRestUi.ChooseRestTime"/> with PoR's menu (not PoD's keys).
    /// </summary>
    public Func<PodRestTimeMenu, bool>? ChooseRestTime { get; init; }

    /// <summary>DS:AE64: set by PoD's FIX around its rests; the finishing steps then do nothing (no spell prepared).</summary>
    public bool Fix { get; set; }

    /// <summary>Keep the program's slip in the scribe step (<see cref="FinishScribe"/>): after a spend drops a used-up
    /// scroll the walk ends (the freed item's link is nil), so a later scroll's level is not found for the timer.</summary>
    public bool AsProgram { get; init; }

    /// <summary>DS:AE7D: 1 while resting (the loop sets and clears it).</summary>
    public bool Resting { get; private set; }

    /// <summary>DS:9CFE: set when a clock or rest-time carry passed a year.</summary>
    public bool YearCarried { get => Memory.PodYearCarried; set => Memory.PodYearCarried = value; } // one home: EclMemory

    /// <summary>Record byte 0x1EE: the member takes part (in play); memorising needs it.</summary>
    public static readonly CreatureRef InPlay = CreatureField.InPlay;

    private const int ScrollBytes = 0x3C, KnownBase = 0xB2;

    private IList<EclCharacter> Party => Memory.Party?.Members ?? [];

    /// <summary>
    /// PoD <c>tpov_00b2:0b81</c>(display): each member's preparation timer DS:AE73 := 0, the 72 effect flags := 1,
    /// with <paramref name="display"/> the rest time shown and the rest-time menu (<c>:05f1</c>, its "no" ends it);
    /// DS:AE7D := 1. While rest time remains: with display a waiting key shows the rest time and asks to stop (yes
    /// stops); else one tick: rest time − 5 minutes (<see cref="PodClock.Decrement"/>), every 5th tick the rest time
    /// shown (display only), clock + 5 minutes with the effect timeout (<see cref="PodClock.Advance"/>), the heal tick
    /// (<c>:0705</c>), the preparation tick (<c>:09d8</c>), the hourly tick (<c>:0a8f</c>); then, when the safe-tick
    /// global 0x2A (VM $002B) is above 0, DS:8812 + 1, and at the safe ticks or more it restarts at 0 and
    /// 1d100 ≤ global 0x2B ($002C) interrupts (message window cleared, rest time shown, the interruption message).
    /// DS:AE7D := 0. Returns whether the rest was interrupted.
    /// </summary>
    public bool Run(ICampRestUi ui, bool display)
    {
        var party = Party;
        for (int i = 0; i < party.Count && i < State.PrepTimers.Length; i++)
            State.PrepTimers[i] = 0;
        Array.Fill(State.EffectFlags, (byte)1);
        byte hourTick = 0, shown = 0;
        bool interrupted = false;
        Resting = true;
        bool stop = display && !(ChooseRestTime is { } choose
            ? choose(new PodRestTimeMenu(State, party))
            : ui.ChooseRestTime(new RestTimeMenu(State, Memory.Party)));
        while (!stop && State.RestTimeLeft)
        {
            if (display && ui.StopAsked())
                stop = true;
            if (stop)
                continue;
            YearCarried |= PodClock.Decrement(State, 5, CampTime.Minutes, party);
            shown++;
            if (display && shown >= 5)
            {
                ui.ShowRestTime();
                shown = 0;
            }
            YearCarried |= PodClock.Advance(Memory, State, CampTime.Minutes, 5, RemoveEffect);
            HealTick(ui, display);
            PrepTick(ui);
            HourTick(ref hourTick, ui);
            var g = Memory.PodGlobals;
            byte safe = g[PodClock.SafeTicksGlobal];
            if (safe == 0)
                continue;
            State.IntervalTicks++;
            if (safe > State.IntervalTicks)
                continue;
            State.IntervalTicks = 0;
            if ((byte)Dice(1, 100) <= g[PodClock.InterruptPercentGlobal])
            {
                ui.Interrupted();
                stop = true;
                interrupted = true;
            }
        }
        Resting = false;
        return interrupted;
    }

    /// <summary>
    /// PoD <c>tpov_00b2:0705</c>(display): DS:AE7B + 1; at 0x120 (a day of 5-minute ticks) each member is healed
    /// (<see cref="Heal"/>), the heal message shown (the rest time first with display; the party redrawn when anyone was
    /// healed) and the count restarts at 0.
    /// </summary>
    private void HealTick(ICampRestUi ui, bool display)
    {
        State.HealTicks++;
        if (State.HealTicks < CampRest.HealTicks)
            return;
        bool anyone = false;
        foreach (var c in Party)
            if (Heal(c))
                anyone = true;
        ui.PartyHealed(anyone, showRestTime: display);
        State.HealTicks = 0;
    }

    /// <summary>
    /// PoD <c>tpov_00b2:09d8</c>: each member's timer DS:AE72 + position lowered while above 0 (Curse's); at 0 with
    /// record 0xAB (preparation hours) = 0 a pending scroll spell is scribed (<see cref="FinishScribe"/>), else a pending
    /// memorised one finished (<see cref="FinishMemorise"/>), and the timer := 3 × the level returned.
    /// </summary>
    private void PrepTick(ICampRestUi ui)
    {
        var party = Party;
        for (int i = 0; i < party.Count && i < State.PrepTimers.Length; i++)
        {
            var c = party[i];
            if (State.PrepTimers[i] != 0)
                State.PrepTimers[i]--;
            if (State.PrepTimers[i] != 0 || c[CampSpells.PrepHours] != 0)
                continue;
            bool done = false;
            int lvl = FinishScribe(c, ref done, ui);
            if (lvl == 0)
                lvl = FinishMemorise(c, ref done, ui);
            State.PrepTimers[i] = (byte)(lvl * 3);
        }
    }

    /// <summary>
    /// PoD <c>tpov_00b2:0a8f</c>(var tick): tick + 1; above 11 (an hour) it restarts at 0 and each member whose record
    /// 0xAB is above 0 (signed) loses one; reaching 0, its timer := 3 × the level of its first pending scroll spell,
    /// else of its first pending memorised spell (done set: nothing is finished).
    /// </summary>
    private void HourTick(ref byte tick, ICampRestUi ui)
    {
        if (++tick <= 11)
            return;
        tick = 0;
        var party = Party;
        for (int i = 0; i < party.Count && i < State.PrepTimers.Length; i++)
        {
            var c = party[i];
            if ((sbyte)c[CampSpells.PrepHours] <= 0)
                continue;
            c[CampSpells.PrepHours]--;
            if (c[CampSpells.PrepHours] != 0)
                continue;
            bool done = true;
            int lvl = FinishScribe(c, ref done, ui);
            if (lvl == 0)
                lvl = FinishMemorise(c, ref done, ui);
            State.PrepTimers[i] = (byte)(lvl * 3);
        }
    }

    /// <summary>
    /// PoD <c>tpov_00b2:07c4</c>(var done, member): 0 with <see cref="Fix"/> or when record 0x1EE (in play) is 0. Else
    /// the memorised bytes 0x1E..0xAA in order while the level found is 0: a pending one (above 0x7F) with done clear
    /// is finished (bit 7 removed, the rest time shown and its message, done := 1); with done set its spell's level is
    /// taken (a level of 0 lets the scan go on). Returns that level.
    /// </summary>
    public int FinishMemorise(EclCharacter c, ref bool done, ICampRestUi ui)
    {
        if (Fix || c[InPlay] == 0)
            return 0;
        int lvl = 0;
        for (int i = 0; i <= 0x8C && lvl == 0; i++)
        {
            byte s = c[CampSpells.Memorised + i];
            if (s <= 0x7F)
                continue;
            if (done)
                lvl = SpellLevel(s & 0x7F);
            else
            {
                c[CampSpells.Memorised + i] = (byte)(s - 0x80);
                ui.Memorised(c, s - 0x80);
                done = true;
            }
        }
        return lvl;
    }

    /// <summary>
    /// PoD <c>tpov_00b2:08a2</c>(var done, member): the scribing counterpart over the item list while the level found is
    /// 0: each readable item's (<see cref="Readable"/>) scroll bytes 0x3C..0x3E above 0x80: done clear, the spell is
    /// learnt (record 0xB2 + id := 1), taken off the scroll (<see cref="SpendScroll"/>), the rest time shown and its
    /// message, done := 1; done set, its level is taken. With <see cref="Fix"/> the program returns an unset local (an
    /// original slip: only the timer it reloads differs, and a FIX rest prepares nothing): 0 here.
    /// </summary>
    public int FinishScribe(EclCharacter c, ref bool done, ICampRestUi ui)
    {
        if (Fix)
            return 0;
        int lvl = 0;
        var items = c.Items.ToList();
        bool dropped = false;
        for (int n = 0; n < items.Count && lvl == 0 && !dropped; n++)
        {
            var it = items[n];
            if (!Readable(it))
                continue;
            for (int k = 0; k < 3 && lvl == 0; k++)
            {
                byte b = it[ScrollBytes + k];
                if (b <= 0x80)
                    continue;
                if (done)
                {
                    lvl = SpellLevel(b & 0x7F);
                    continue;
                }
                int sp = b & 0x7F;
                c.Record[KnownBase + sp] = 1;
                SpendScroll(c, it, sp);
                // PoD tpov_00ec @18ef nils the link (+0x2A) of an item the spend drops before freeing it: the program's
                // walk ends after this item (its bytes, still in memory, are read to the end; s176). An original bug
                // (docs/re/original-bugs.md "Pools of Darkness (camp)"): the engine walks on, AsProgram stops.
                dropped = AsProgram && !c.Items.Contains(it);
                ui.Scribed(c, sp);
                done = true;
            }
        }
        return lvl;
    }
}
