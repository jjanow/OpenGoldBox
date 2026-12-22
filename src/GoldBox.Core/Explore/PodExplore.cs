using GoldBox.Core.Ecl;

namespace GoldBox.Core.Explore;

/// <summary>What the step <c>tpov_0068:0664</c> did (PoD): the drawing and the sound after it are the host's.</summary>
public enum PodStepKind
{
    /// <summary>Global byte 0x02 ($0003) was 0xFF in mode 4: cleared, no step.</summary>
    Cancelled,
    /// <summary>Mode 4, the face ahead not 1 (<c>tpov_012a:048a</c>): nothing moved.</summary>
    Blocked,
    /// <summary>Mode 4: the 3D move <c>tpov_0068:00a4</c> ran.</summary>
    Moved3D,
    /// <summary>Mode 3: the overland move <c>tpov_0068:0153</c> ran.</summary>
    MovedOverland,
    /// <summary>Mode 3 with $0003 = 0xFF: no move, the byte left as it is.</summary>
    OverlandHeld,
    /// <summary>Any other mode: $0003 := 0.</summary>
    OtherMode,
}

/// <summary>What the view redraw <c>tpov_010e:0000</c> (PoD) draws.</summary>
public enum PodRedraw
{
    /// <summary>Nothing (the party is gone, or a 3D-path redraw outside game mode 4).</summary>
    None,
    /// <summary>The 3D view <c>tpov_012a:0737</c> (and the frame copy when DS:D91E is set).</summary>
    View3D,
    /// <summary>The outdoor picture <c>tpov_0111:0b1c</c>(DS:7D08[$003A]) and <c>tpov_0111:0baf</c>.</summary>
    Outdoors,
}

/// <summary>
/// Pools of Darkness v1.10's exploring routines, ported whole (docs/re/pod-explore.md): the command read's reset, the
/// forward key, the step and its two moves, the map readers and the game clock. Everything works on the VM's memory
/// (<see cref="EclMemory.PodGlobals"/>, <see cref="EclMemory.Position"/>, <see cref="EclMemory.GameMode"/>) and the
/// loaded map (<see cref="AreaMap"/>, the program's far pointer DS:A9EA: four 256-byte planes, as PoR's GEO).
/// Drawing, delays and sounds are the host's (rule (b)); where the program calls them is said in each routine.
/// Dark Queen has the same routines (DQK.EXE v1.1: forward key 0x43A6A, 3D move 0x43B26, overland move 0x43C07, command loop
/// 0x43DC5, step 0x441B3); they differ only in the map's own size and one-bit barriers (<see cref="AreaMap"/>).
/// </summary>
public static class PodExplore
{
    // The PoD routines ported here (one per line, for the routine ledger's status pass):
    // PoD tpov_0068:0000 the forward key (ForwardKey)
    // PoD tpov_0068:00a4 the 3D move (Move3D)
    // PoD tpov_0068:0153 the overland move (OverlandMove)
    // PoD tpov_0068:0214 the command loop's reset, turns and overland keys (CommandRead, Turn, OverlandFacing; the menu is the Client's)
    // PoD tpov_0068:0664 the step (Step)
    // PoD tpov_012a:0459 on the grid (InMap)
    // PoD tpov_012a:048a the barrier (Passage)
    // PoD tpov_012a:05b9 the wall (Wall)
    // PoD tpov_012a:06bc the event byte (EventByte)
    // PoD tpov_00b2:02e7 the clock (AdvanceClock)
    // PoD tpov_00b2:01e9 the clock's carry pass (AdvanceClock)
    // PoD tpov_00b2:0000 the effect countdown (CountDownEffects)
    // PoD tpov_010e:0000 the view redraw's choice (Redraw)

    /// <summary>DS:3EAC / DS:3EB5 (PoD v1.10): the x and y steps of facings 0–8 (0 = north, 2 = east, …; 8 = none).</summary>
    public static readonly sbyte[] Dx = [0, 1, 1, 1, 0, -1, -1, -1, 0], Dy = [-1, -1, 0, 1, 1, 1, 0, -1, 0];

    /// <summary>
    /// DS:6D0A (PoD v1.10): the clock counters' limits, counters $0005–$000B (global bytes 4–10). Unit 1 is the minute
    /// (the effect countdown counts in it), 2 ten minutes, 3 the hour, 4 the day, 5 the month, 6 the year; unit 0 a tenth
    /// of a minute by its limit (no play effect) (no caller in the exploring code advances it).
    /// </summary>
    public static readonly ushort[] ClockLimits = [10, 10, 6, 24, 30, 12, 100];

    /// <summary>Global byte 0x02: the step cancel ($0003; 0xFF = no step).</summary>
    public const int CancelByte = 0x02;
    /// <summary>Global bytes 0x16 / 0x17 ($0017 / $0018): x, y before the step (the overland move writes them too).</summary>
    public const int FromXByte = 0x16, FromYByte = 0x17;
    /// <summary>Global byte 0x18 ($0019): bit 0 search on, bit 1 a Look pending (the command loop's word 6).</summary>
    public const int SearchByte = 0x18;
    /// <summary>Global byte 0x20 ($0021): the forward key met the map's edge.</summary>
    public const int EdgeByte = 0x20;
    /// <summary>Global byte 0x23 ($0024): the overland command line is read (mode 3 reads keys only while it is not 0).</summary>
    public const int OverlandCommandsByte = 0x23;
    /// <summary>Global bytes 0x24 / 0x25 ($0025 / $0026): the overland x (0–37) and y (0–14).</summary>
    public const int OverlandXByte = 0x24, OverlandYByte = 0x25;
    /// <summary>Global byte 0x04: the first clock counter ($0005).</summary>
    public const int ClockFirstByte = 0x04;

    /// <summary>
    /// The off-map rule of the map readers (<c>tpov_012a:0459</c> and its callers <c>:048a</c>, <c>:05b9</c>,
    /// <c>:06bc</c>, PoD): a square off the 16 × 16 grid reads 0 while the running script (DS:C580) is 0 or 0x50,
    /// else the coordinate wraps (x &gt; 15 → 0, x &lt; 0 → 15), which is <see cref="AreaMap"/>'s
    /// <see cref="AreaMap.Bounded"/> rule.
    /// </summary>
    public static bool Bounded(int script) => script is 0 or 0x50;

    /// <summary>
    /// The view redraw <c>tpov_010e:0000</c> (PoD): nothing while DS:8814 (party gone); with global byte 0x21 ($0022) = 1
    /// and byte 0x23 ($0024) = 0, or no full redraw asked (DS:AE7E = 0), the 3D view in game mode 4 only; otherwise
    /// the outdoor picture. DS:AE7E := 0 after (the caller's). Drawing is the host's (rule (b)).
    /// </summary>
    public static PodRedraw Redraw(EclMemory m, bool partyGone, bool full)
    {
        if (partyGone)
            return PodRedraw.None;
        var g = m.PodGlobals;
        if ((g[0x21] == 1 && g[OverlandCommandsByte] == 0) || !full)
            return m.GameMode == 4 ? PodRedraw.View3D : PodRedraw.None;
        return PodRedraw.Outdoors;
    }

    /// <summary><c>tpov_012a:0459</c> (PoD): the square is on the 16 × 16 grid.</summary>
    public static bool InMap(int x, int y) => x is >= 0 and < 16 && y is >= 0 and < 16;

    private static AreaMap Rule(AreaMap map, int script)
    {
        map.Bounded = Bounded(script);
        return map;
    }

    /// <summary><c>tpov_012a:05b9</c>(facing, y, x) (PoD): the wall type 0–15 of a face (planes 0 and 1); 0 for a facing that
    /// is not cardinal (the program leaves its local unset there: stack residue, s193).</summary>
    public static byte Wall(AreaMap map, int script, int x, int y, int facing) =>
        Facing.IsCardinal(facing) ? (byte)Rule(map, script).Wall(x, y, facing) : (byte)0;

    /// <summary><c>tpov_012a:048a</c>(facing, y, x) (PoD): the face's barrier, 1 where it has no wall, else the two bits
    /// of plane 3 (0 impassable, 1 open, 2 / 3 doors).</summary>
    public static byte Passage(AreaMap map, int script, int x, int y, int facing) =>
        Facing.IsCardinal(facing) ? (byte)Rule(map, script).Passage(x, y, facing) : (byte)1;

    /// <summary><c>tpov_012a:06bc</c>(y, x) (PoD): the square's event byte (plane 2).</summary>
    public static byte EventByte(AreaMap map, int script, int x, int y) => (byte)Rule(map, script).Event(x, y);

    /// <summary>
    /// The top of the command loop <c>tpov_0068:0214</c> (PoD): global byte 0x02 ($0003) := 0 before anything else, so a
    /// cancel set by an earlier vector never outlives the next command read.
    /// </summary>
    public static void CommandRead(EclMemory m)
    {
        m.PodGlobals[CancelByte] = 0;
        m.PodLineDrawn(); // the command routine draws the line before its key read
    }

    /// <summary>
    /// A turn in the 3D command loop (<c>tpov_0068:0214</c>, move keys; PoD): facing := (facing + <paramref name="delta"/>)
    /// mod 8 (Down 4, Left 6, Right 2), the wall ahead DS:A9F6 read again (<c>tpov_012a:05b9</c>); the view redraw
    /// (<c>tpov_012a:0737</c>, <c>tpov_00ec:301c</c>) is the host's. No vector runs.
    /// </summary>
    public static void Turn(EclMemory m, AreaMap? map, int script, int delta)
    {
        var p = m.Position;
        p.Facing = (byte)((p.Facing + delta) % 8);
        if (map is not null)
            p.WallAhead = Wall(map, script, (sbyte)p.X, (sbyte)p.Y, p.Facing);
    }

    /// <summary>
    /// The overland command loop's move keys (<c>tpov_0068:0214</c>, mode 3 with global byte 0x23 ≠ 0; PoD): the BIOS scan
    /// code sets the facing (Up 0, PgUp 1, Right 2, PgDn 3, Down 4, End 5, Left 6, Home 7) and the loop returns; any
    /// other extended key returns too with the facing as it was. Returns the facing, or null for a key that sets none.
    /// </summary>
    public static byte? OverlandFacing(byte scan) => scan switch
    {
        0x48 => 0,
        0x49 => 1,
        0x4D => 2,
        0x51 => 3,
        0x50 => 4,
        0x4F => 5,
        0x4B => 6,
        0x47 => 7,
        _ => null,
    };

    /// <summary>
    /// The forward key <c>tpov_0068:0000</c> (PoD, from the command loop's Up in move mode): global byte 0x20 := 0; when
    /// the face ahead (<c>tpov_012a:048a</c>) is not 0 and the square ahead is off the grid, that coordinate is clamped to
    /// 0 or 15 and byte 0x20 := 1. The step itself comes later (<see cref="Step"/>). Returns byte 0x20.
    /// </summary>
    public static bool ForwardKey(EclMemory m, AreaMap map, int script)
    {
        var g = m.PodGlobals;
        var p = m.Position;
        g[EdgeByte] = 0;
        if (Passage(map, script, (sbyte)p.X, (sbyte)p.Y, p.Facing) == 0)
            return false;
        int x = (sbyte)p.X + Dx[p.Facing], y = (sbyte)p.Y + Dy[p.Facing];
        if (x >= map.Width) { p.X = (byte)(map.Width - 1); g[EdgeByte] = 1; }
        if (x < 0) { p.X = 0; g[EdgeByte] = 1; }
        if (y >= map.Height) { p.Y = (byte)(map.Height - 1); g[EdgeByte] = 1; }
        if (y < 0) { p.Y = 0; g[EdgeByte] = 1; }
        return g[EdgeByte] != 0;
    }

    /// <summary>
    /// The step <c>tpov_0068:0664</c> (PoD; the area loop's step 8, after $0017 / $0018 := x, y): in game mode 4, global
    /// byte 0x02 = 0xFF → := 0 and no step; else DS:AE7E := 1 (redraw) and, when the face ahead
    /// (<c>tpov_012a:048a</c>) is exactly 1, the 3D move <see cref="Move3D"/>. In mode 3, unless byte 0x02 = 0xFF (then
    /// left as it is), the overland move <see cref="OverlandMove"/>. Any other mode: byte 0x02 := 0. The program then
    /// redraws (<c>tpov_00ec:301c</c>) and frees the pictures (<c>tpov_0111:096e</c>): the host's.
    /// <paramref name="move3D"/> replaces the map move where no map is loaded (a trace replay); null runs
    /// <see cref="Move3D"/> on <paramref name="map"/>.
    /// </summary>
    public static PodStepKind Step(EclMemory m, AreaMap? map, int script, IReadOnlyList<EclCharacter>? party = null,
        Action<EclMemory>? move3D = null, Action<EclCharacter, byte[]>? expired = null)
    {
        var g = m.PodGlobals;
        if (m.GameMode == 4)
        {
            if (g[CancelByte] == 0xFF)
            {
                g[CancelByte] = 0;
                return PodStepKind.Cancelled;
            }
            if (move3D is not null)
            {
                move3D(m);
                return PodStepKind.Moved3D;
            }
            var p = m.Position;
            if (map is null || Passage(map, script, (sbyte)p.X, (sbyte)p.Y, p.Facing) != 1)
                return PodStepKind.Blocked;
            Move3D(m, map, script, party, expired);
            return PodStepKind.Moved3D;
        }
        if (m.GameMode == 3)
        {
            if (g[CancelByte] == 0xFF)
                return PodStepKind.OverlandHeld;
            OverlandMove(m, party, expired);
            return PodStepKind.MovedOverland;
        }
        g[CancelByte] = 0;
        return PodStepKind.OtherMode;
    }

    /// <summary>
    /// The 3D move <c>tpov_0068:00a4</c> (PoD): the step sound (DS:3DFE) and a 50 ms delay (host), x += DS:3EAC[facing],
    /// y += DS:3EB5[facing], each wrapped (below 0 → 15, above 15 → 0); the wall ahead DS:A9F6 and the event byte DS:A9F7
    /// read again (<c>tpov_012a:05b9</c>, <c>:06bc</c>); then the clock: one minute (unit 1), or ten (unit 2) while
    /// global byte 0x18 bit 0 (search) is set (<c>tpov_00b2:02e7</c>).
    /// </summary>
    public static void Move3D(EclMemory m, AreaMap map, int script, IReadOnlyList<EclCharacter>? party = null,
        Action<EclCharacter, byte[]>? expired = null)
    {
        var p = m.Position;
        sbyte x = (sbyte)(p.X + Dx[p.Facing]), y = (sbyte)(p.Y + Dy[p.Facing]);
        if (x < 0) x = (sbyte)(map.Width - 1);
        if (x >= map.Width) x = 0;
        if (y < 0) y = (sbyte)(map.Height - 1);
        if (y >= map.Height) y = 0;
        p.X = (byte)x;
        p.Y = (byte)y;
        p.WallAhead = Wall(map, script, x, y, p.Facing);
        p.EventByte = EventByte(map, script, x, y);
        if ((m.PodGlobals[SearchByte] & 1) == 0)
            AdvanceClock(m, 1, 1, party, expired);
        else
            AdvanceClock(m, 2, 1, party, expired);
    }

    /// <summary>
    /// The overland move <c>tpov_0068:0153</c> (PoD): (the marker erased, host) global bytes 0x16 / 0x17 := 0x24 / 0x25,
    /// then x := byte 0x24 + DS:3EAC[facing] clamped to 0–37, y := byte 0x25 + DS:3EB5[facing] clamped to 0–14 (signed
    /// bytes), stored back; (the marker drawn, host); then the clock: twelve hours (<c>tpov_00b2:02e7(3, 12)</c>).
    /// </summary>
    public static void OverlandMove(EclMemory m, IReadOnlyList<EclCharacter>? party = null,
        Action<EclCharacter, byte[]>? expired = null)
    {
        var g = m.PodGlobals;
        g[FromXByte] = g[OverlandXByte];
        g[FromYByte] = g[OverlandYByte];
        int f = m.Position.Facing;
        sbyte x = (sbyte)(g[OverlandXByte] + Dx[f]), y = (sbyte)(g[OverlandYByte] + Dy[f]);
        if (x < 0) x = 0;
        if (x > 37) x = 37;
        if (y < 0) y = 0;
        if (y > 14) y = 14;
        g[OverlandXByte] = (byte)x;
        g[OverlandYByte] = (byte)y;
        AdvanceClock(m, 3, 12, party, expired);
    }

    /// <summary>
    /// The clock <c>tpov_00b2:02e7</c>(unit, count) (PoD): the seven counters $0005–$000B copied to words; <paramref
    /// name="count"/> times: counter[unit] + 1, then the carry pass <c>tpov_00b2:01e9</c> (each counter 0–6 in order: at
    /// or above its limit DS:6D0A[k], k &lt; 6 → counter[k + 1] + 1 and counter[k] − limit; k = 6 → every party member's
    /// word at record +0xB0 (the age) + 1, counter 6 − DS:6D16 (100), DS:9CFE := 1); the counters stored back as bytes;
    /// then the effect countdown <see cref="CountDownEffects"/>. <paramref name="party"/> null: the VM's party.
    /// Returns DS:9CFE (a year passed).
    /// </summary>
    public static bool AdvanceClock(EclMemory m, int unit, int count, IReadOnlyList<EclCharacter>? party = null,
        Action<EclCharacter, byte[]>? expired = null)
    {
        // A game host's camp state: the same routine as the camp's port (PodClock.Advance), so DS:82E6 is one store.
        if (m.PodCamp is { } camp && party is null)
            return Game.PodClock.Advance(m, camp, unit, count, expired ?? ((who, e) => who.Effects.Remove(e)));
        party ??= m.Party?.Members ?? [];
        var g = m.PodGlobals;
        var c = new ushort[7];
        for (int k = 0; k < 7; k++)
            c[k] = g[ClockFirstByte + k];
        bool year = false;
        for (int n = 1; n <= count; n++)
        {
            c[unit]++;
            for (int k = 0; k < 7; k++)
            {
                if (c[k] < ClockLimits[k])
                    continue;
                if (k == 6)
                {
                    foreach (var who in party)
                    {
                        who.SetWord(CreatureField.Age, (ushort)(who.Word(CreatureField.Age) + 1));
                    }
                    c[6] -= ClockLimits[6];
                    year = true;
                    m.SotsbAgeChanged.Value = 1; // PoD tpov_00b2:02a1: DS:9CFE := 1, the next fight end's ageing tpov_005f:03e1
                }
                else
                {
                    c[k + 1]++;
                    c[k] -= ClockLimits[k];
                }
            }
        }
        for (int k = 0; k < 7; k++)
            g[ClockFirstByte + k] = (byte)c[k];
        CountDownEffects(m, unit, count, party, expired);
        if (year)
            m.PodYearCarried = true;
        return year;
    }

    /// <summary>
    /// The effect countdown <c>tpov_00b2:0000</c>(unit, count) (PoD). The per-member flags DS:82E6 + k
    /// (<see cref="EclMemory.PodEffectFlags"/>, 0x48 bytes): outside game mode 2 all are set first (FillChar 1);
    /// in mode 2 they stand, and the routine returns at once unless one of the first global byte 0x1F + 1 is set (the
    /// program's scan stops past the party size and tests the flag it stopped on). The time in minutes is count × the
    /// limits of the units below <paramref name="unit"/> down to unit 1 (unit 2: × 10, unit 3: × 60, …; a 16-bit
    /// product that wraps above 65,535, as the program's: a month or more counts the remainder only); it is
    /// taken in passes of at most 10 minutes; each pass walks the list's members (1-based k) whose flag is set,
    /// clears the flag and walks the member's effects (9 bytes: id, the word duration at +1): duration 0 never runs
    /// out; above the pass the duration goes down by it and the flag is set again; else the effect ends
    /// (<c>tpov_00e2:0104</c>, the spells' removal: <paramref name="expired"/>; null removes it from the list only: a port fallback, PodGame always passes PodGame.ExpireEffect).
    /// </summary>
    public static void CountDownEffects(EclMemory m, int unit, int count, IReadOnlyList<EclCharacter> party,
        Action<EclCharacter, byte[]>? expired = null)
    {
        var flags = m.PodEffectFlags ??= new bool[0x48];
        if (m.GameMode == 2)
        {
            int size = m.PodGlobals[0x1F], k = 0;
            do
            {
                k++;
                if (size < k)
                    break;
            }
            while (!Flag(flags, k));
            if (!Flag(flags, k))
                return;
        }
        else
            Array.Fill(flags, true);
        uint minutes = (uint)count;
        for (int u = unit; u > 1; u--)
            minutes = (ushort)(ClockLimits[u - 1] * minutes); // a 16-bit product: it wraps (oracle, unit 5 × 2 = 86,400 → 20,864)
        while (minutes != 0)
        {
            uint pass = minutes < 11 ? minutes : 10;
            for (int k = 0; k < party.Count && k < flags.Length; k++)
            {
                if (!flags[k])
                    continue;
                flags[k] = false;
                var who = party[k];
                foreach (var e in who.Effects.ToList())
                {
                    ushort d = (ushort)(e[1] | e[2] << 8);
                    if (d == 0)
                        continue;
                    if (pass < d)
                    {
                        d -= (ushort)pass;
                        e[1] = (byte)d;
                        e[2] = (byte)(d >> 8);
                        flags[k] = true;
                    }
                    else if (expired is not null)
                        expired(who, e);
                    else
                        who.Effects.Remove(e);
                }
            }
            minutes = minutes < 11 ? 0 : minutes - 10;
        }
    }

    private static bool Flag(bool[] flags, int k) => k - 1 < flags.Length && flags[k - 1];
}
