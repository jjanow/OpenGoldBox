using GoldBox.Core.Ecl;

namespace GoldBox.Core.Explore;

/// <summary>
/// The game clock in VM cells $49C6–$49CC (save-format.md): minute segment (unused), minutes ones digit, minutes tens
/// digit, hour, day, month, years elapsed. The clock routine GAME.OVR 0x241A1 (count, unit) adds 1 to cell
/// <c>unit</c> <c>count</c> times, carrying after each add with the limits table DS:363A of START.EXE.
/// Callers (program read, s11): a step costs 1 minute (unit 1), or 10 minutes (unit 2) with Search on ($6DCA bit 0,
/// step routine 0x16E06); Look costs 10 minutes (0x1715D); a combat round 1 minute (0xA087); a rest tick 5 minutes
/// (0x24B80); CLOCK adds n minutes (0x3828).
/// Curse keeps the same seven words at $4BC6–$4BCC (<c>tpov_00b6:03fa</c>, the carry <c>:0317</c> with the same limits at
/// DS:3E2C; read s93): the profile's <see cref="GoldBox.Core.Ecl.Profiles.EclAreaLoopRules.ClockFirstCell"/>
/// (<see cref="First"/>) picks the cells.
/// </summary>
public static class GameClock
{
    public const ushort FirstCell = 0x49C6;

    /// <summary>The first clock word of <paramref name="memory"/>'s dialect (PoR $49C6, Curse $4BC6); null: not read.</summary>
    public static ushort? First(EclMemory memory) => memory.Profile.AreaLoop.ClockFirstCell;
    public const int Cells = 7;

    /// <summary>Units (cell index): 1 = minutes, 2 = ten minutes, 3 = hours, 4 = days, 5 = months, 6 = years.</summary>
    public const int Minutes = 1, TenMinutes = 2, Hours = 3, Days = 4, Months = 5, Years = 6;

    /// <summary>Carry limits per cell, DS:363A in START.EXE v1.3 (read 2026-11-17, s11): 10, 10, 6, 24, 30, 12, 256.</summary>
    public static readonly ushort[] Limits = [10, 10, 6, 24, 30, 12, 256];

    /// <summary>Record word the year carry increments for every member of the party list (character-format.md 0x30, age).</summary>
    public static readonly CreatureRef AgeOffset = CreatureField.Age;

    /// <summary>
    /// 0x241A1: add <paramref name="count"/> (a byte) to cell <paramref name="unit"/> one at a time, carrying after each
    /// add (0x240BE: one pass over cells 0..6; a cell at or over its limit loses the limit and the next cell gains 1; a
    /// year overflow does not wrap, it ages every creature of the party list DS:5D96 by one, record word 0x30).
    /// The routine then runs the effect timeout 0x23DCC(count, unit): not here (this is the clock alone), see
    /// <see cref="AreaLoop.AdvanceClock"/>, <see cref="GoldBox.Core.Game.CampTime.AdvanceOutsideCamp"/> and the camp.
    /// </summary>
    public static void Advance(EclMemory memory, int unit, int count)
    {
        if (First(memory) is not { } first)
            return; // a profile without a clock (PoR, Curse and SotSB all set one)
        var t = new ushort[Cells];
        for (int i = 0; i < Cells; i++)
            t[i] = memory.Read((ushort)(first + i));
        count &= 0xFF;
        var rules = memory.Profile.AreaLoop;
        for (int k = 1; k <= count; k++)
        {
            t[unit & 0xFF]++;
            if (rules.ClockKrynnMoons)
            {
                Game.CokMoons.Normalise(t, memory.Party, memory); // CoK tpov_00af:0549 → :0459 (the moons at midnight)
                continue;
            }
            // SotSB tpov_010c:0240: the year carry also sets DS:7D44 (the next fight's end runs the ageing test)
            if (Normalise(t, memory.Party, rules.ClockYearLimit, rules.ClockYearWraps) && rules.ClockYearWraps)
                memory.SotsbAgeChanged.Value = 1;
        }
        for (int i = 0; i < Cells; i++)
            memory.Write((ushort)(first + i), memory.ByteCells ? (byte)t[i] : t[i]);
    }

    /// <summary>
    /// 0x240BE: one carry pass over the seven cells of a clock-shaped array (the game clock, or the camp's rest time
    /// DS:6DC2): a cell at or over its limit loses the limit and the next cell gains 1; the year cell does not wrap, it
    /// ages every member of <paramref name="party"/> by one (record word 0x30).
    /// </summary>
    public static void Normalise(ushort[] t, EclParty? party) => Normalise(t, party, Limits[Cells - 1], false);

    /// <summary>
    /// <see cref="Normalise(ushort[], EclParty?)"/> with the dialect's year limit; <paramref name="yearWraps"/>: the year
    /// overflow also subtracts the limit (SotSB <c>tpov_010c:0240</c>: limit 100 at DS:4C0A, the members aged, word 0x6E).
    /// </summary>
    /// <returns>True when the year carried (the members aged).</returns>
    public static bool Normalise(ushort[] t, EclParty? party, ushort yearLimit, bool yearWraps)
    {
        bool aged = false;
        for (int i = 0; i < Cells; i++)
        {
            ushort limit = i == Cells - 1 ? yearLimit : Limits[i];
            if (t[i] < limit)
                continue;
            if (i != Cells - 1)
            {
                t[i + 1]++;
                t[i] -= limit;
            }
            else
            {
                if (party is not null)
                    foreach (var c in party.Members)
                        c.SetWord(AgeOffset, (ushort)(c.Word(AgeOffset) + 1));
                if (yearWraps)
                    t[i] -= limit;
                aged = true;
            }
        }
        return aged;
    }

    /// <summary>Hours and minutes as the position line shows them (START.EXE 0x34AB): "HH:MM", both padded to two digits.</summary>
    public static string Format(EclMemory memory)
    {
        int f = First(memory) ?? FirstCell;
        int h = memory.Read((ushort)(f + Hours)), tens = memory.Read((ushort)(f + TenMinutes)), ones = memory.Read((ushort)(f + Minutes));
        return $"{h:00}:{tens * 10 + ones:00}";
    }

    /// <summary>The hours and minutes <see cref="Format"/> shows.</summary>
    public static (int Hours, int Minutes) HoursMinutes(EclMemory memory)
    {
        int f = First(memory) ?? FirstCell;
        return (memory.Read((ushort)(f + Hours)), memory.Read((ushort)(f + TenMinutes)) * 10 + memory.Read((ushort)(f + Minutes)));
    }

    /// <summary>Total minutes since day 0 of year 0 (for tests and displays; 30-day months, 12-month years).</summary>
    public static long TotalMinutes(EclMemory memory)
    {
        int f = First(memory) ?? FirstCell;
        int Cell(int i) => memory.Read((ushort)(f + i));
        long m = Cell(Minutes) + 10L * Cell(TenMinutes);
        m += 60L * Cell(Hours);
        m += 60L * 24 * Cell(Days);
        m += 60L * 24 * 30 * Cell(Months);
        m += 60L * 24 * 30 * 12 * Cell(Years);
        return m;
    }
}

/// <summary>
/// The 3D view's four backdrop colours (redraw GAME.OVR 0x2DCF4, program read s11). The sky is the sky list entry
/// (DS:0C26) of $49FD, or of $49FE when the party's square has an event byte ≥ 0x80. The other three come from the
/// colour bytes behind $C05F (DS:6F69: both horizon bands) and $C059 (DS:6F68: the ground) through three small maps,
/// recomputed while DS:84E5 is set. The script init (0x76A3) and every write to $C059/$C05F set the flag, CALL $2C90
/// clears it after its redraw (0x3A8D). The bands are stored at 0x2DD63/6F/7B, then handed to the setter 0x2EA4C
/// (DS:6A60–6A63), whose only other caller is the main program (START 0x0006, at START 0x138: 11, 0, 7, 6 after the
/// party menu); the game loop's script init (0x7689, before its first redraw) sets the flag again, so those start
/// values are never drawn and the colours always follow the current bytes. Script init: 0x41 / 9 → 15, 7, 6 (the Slums).
/// </summary>
public static class BackdropRule
{
    /// <summary>Horizon 1 (row 43) from DS:6F69 (0x2DC4E): 8 → 0, 0x41 → 0, else 15.</summary>
    public static byte Horizon1(byte c05F) => c05F is 8 or 0x41 ? (byte)0 : (byte)15;

    /// <summary>Horizon 2 (rows 44–45) from DS:6F69 (0x2DC82): 8 → 8, else 7.</summary>
    public static byte Horizon2(byte c05F) => c05F == 8 ? (byte)8 : (byte)7;

    /// <summary>Ground (rows 46–87) from DS:6F68 (0x2DCB6): 0x0B → 8, 6 → 1, else (9, 0xDB, …) 6.</summary>
    public static byte Ground(byte c059) => c059 switch { 0x0B => 8, 6 => 1, _ => 6 };

    /// <summary>The bytes the script init sets (0x76A3): DS:6F68 = 0x41, DS:6F69 = 9.</summary>
    public const byte InitC059 = 0x41, InitC05F = 0x09;

    /// <summary>The backdrop for the VM state: sky list, cells $49FD/$49FE, the event byte of the party's square, $C059/$C05F.</summary>
    public static Backdrop For(EclMemory memory, IReadOnlyList<byte> skyColours, int eventByte)
    {
        // PoR $49FD / $49FE; Curse's redraw tpov_010d:00ba reads $4BFD / $4BFE (area words 0x1FA / 0x1FC).
        // Curse adds the word to DS:0A8A with no bound; the shipped scripts store 8–13 only, and the bytes after the
        // list are not carried, so 4 bits are kept (cotab-program-tables.md section 4b).
        // Curse's draw reads DS:7224, the colour its last redraw took (EclMemory.SkyLatched), not the cells.
        int index = memory.SkyLatched ?? memory.Read((ushort)(memory.SkyCell + (eventByte >= 0x80 ? 1 : 0)));
        byte c059 = (byte)(memory.SpecialWriteValues.TryGetValue(0xC059, out var a) ? a : InitC059);
        byte c05F = (byte)(memory.SpecialWriteValues.TryGetValue(0xC05F, out var b) ? b : InitC05F);
        return new Backdrop(skyColours[index & 15], Horizon1(c05F), Horizon2(c05F), Ground(c059));
    }
}
