using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;

namespace GoldBox.Core.Game;

/// <summary>A moon's phase as the program keeps it (docs/re/cok-moons.md section 2): 0 low sanction (new moon),
/// 1 waxing, 2 high sanction (full), 3 waning.</summary>
public enum KrynnMoonPhase { LowSanction = 0, Waxing = 1, HighSanction = 2, Waning = 3 }

/// <summary>A moon redrawn by <see cref="CokMoons.Step"/>: the icon id (0x114 + base + phase) and its column.</summary>
public readonly record struct KrynnMoonIcon(int Icon, int X);

/// <summary>
/// Champions of Krynn v1.2's three moons of magic (docs/re/cok-moons.md, docs/re/cok-camp.md). Each moon is indexed by
/// the robe that draws on it (record 0x5E: 1 White / Solinari, 2 Red / Lunitari, 3 Black / Nuitari; 0 a rogue mage).
/// The phases are script globals $4CF8 + robe (area 0x3F0 + 2·robe), the day counters $4CFB + robe (area 0x3F6 + 2·robe);
/// they are saved with the area, never in a record.
/// </summary>
public static class CokMoons
{
    /// <summary>The cell before Solinari's phase: the phase of robe r is $4CF8 + r (the readers' area 0x3F0 + 2·r,
    /// <c>tpov_009a:0ccd</c>, <c>tpov_00db:1185</c>, <c>tpov_00e6:2b90</c>).</summary>
    public const ushort PhaseCellBase = 0x4CF8;

    /// <summary>The cell before Solinari's day counter ($4CFC, area 0x3F8).</summary>
    public const ushort CounterCellBase = 0x4CFB;

    /// <summary>The robes / moons, in the order the midnight advance steps them.</summary>
    public const int Solinari = 1, Lunitari = 2, Nuitari = 3;

    /// <summary>The first moon icon id (<c>tpov_00af:001e</c> adds 0x114 to base + phase).</summary>
    public const int IconFirst = 0x114;

    /// <summary>A new game's phase for all three (<c>tpov_0061:0413</c>, <c>:0980</c>): high sanction.</summary>
    public const ushort StartPhase = 2;

    /// <summary>The day-counter limit of each moon, by robe 1..3 (<c>tpov_00af:0143</c>'s pushes 8, 1, 6: 9, 2 and 7 days
    /// a phase).</summary>
    public static readonly byte[] CounterLimits = [8, 1, 6];

    /// <summary>The icon base and column of each moon, by robe 1..3 (<c>tpov_00af:001e</c>: 0x0A / 8, 6 / 0x13,
    /// 0x0E / 0x1E).</summary>
    public static readonly (byte Base, byte X)[] Icons = [(0x0A, 8), (0x06, 0x13), (0x0E, 0x1E)];

    /// <summary>The moon names, by robe 1..3.</summary>
    public static readonly string[] Names = ["Solinari", "Lunitari", "Nuitari"];

    /// <summary>The robe colours, by robe 1..3.</summary>
    public static readonly string[] Robes = ["White", "Red", "Black"];

    /// <summary>The magic-user level byte the moon readers test first (a character with none gets no moon).</summary>
    public const int MageLevelOffset = 0xFE;

    /// <summary>The robe byte (0: no order, a rogue mage: no moon).</summary>
    public const int RobeOffset = 0x5E;

    /// <summary>The phase word of robe <paramref name="robe"/> (any byte, as the readers index it).</summary>
    public static ushort Phase(EclMemory memory, int robe) => memory.Read((ushort)(PhaseCellBase + robe));

    /// <summary>The day counter of moon 1..3.</summary>
    public static ushort Counter(EclMemory memory, int moon) => memory.Read((ushort)(CounterCellBase + moon));

    /// <summary>A new game's moons (<c>tpov_0061:0413</c>): all three at high sanction, the counters 0.</summary>
    public static void Start(EclMemory memory)
    {
        for (int m = Solinari; m <= Nuitari; m++)
        {
            memory.Write((ushort)(PhaseCellBase + m), StartPhase);
            memory.Write((ushort)(CounterCellBase + m), 0);
        }
    }

    /// <summary>
    /// <c>tpov_00af:001e</c>(var, limit) for moon 1..3: a counter below the limit (unsigned) goes up by one; otherwise
    /// the phase goes up by one (3 or more wraps to 0), the moon is redrawn and the counter cleared.
    /// </summary>
    /// <returns>The redrawn icon, or null when only the counter moved.</returns>
    public static KrynnMoonIcon? Step(EclMemory memory, int moon)
    {
        ushort counterCell = (ushort)(CounterCellBase + moon), phaseCell = (ushort)(PhaseCellBase + moon);
        ushort counter = memory.Read(counterCell);
        if (counter < CounterLimits[moon - 1])
        {
            memory.Write(counterCell, (ushort)(counter + 1));
            return null;
        }
        ushort phase = memory.Read(phaseCell);
        phase = phase < 3 ? (ushort)(phase + 1) : (ushort)0;
        memory.Write(phaseCell, phase);
        var (b, x) = Icons[moon - 1];
        memory.Write(counterCell, 0);
        return new KrynnMoonIcon(IconFirst + (byte)(phase + b), x); // the byte sum, then + 0x114
    }

    /// <summary><c>tpov_00af:0143</c>: the midnight advance, Solinari, Lunitari, Nuitari each stepped once.</summary>
    /// <returns>The moons redrawn, in that order.</returns>
    public static List<KrynnMoonIcon> Midnight(EclMemory memory)
    {
        var redrawn = new List<KrynnMoonIcon>();
        for (int m = Solinari; m <= Nuitari; m++)
            if (Step(memory, m) is { } icon)
                redrawn.Add(icon);
        return redrawn;
    }

    /// <summary>
    /// <c>tpov_00af:0459</c>: CoK's carry pass over a seven-word clock (Curse's <c>tpov_00b6:0317</c> with the moons): the
    /// limits 10, 10, 6, 24, 30, 12, 256 (DS:3874); a cell at or over its limit loses it and the next gains one, the
    /// hours' carry (cell 3) running the midnight advance <see cref="Midnight"/>; the year cell does not wrap, it ages
    /// every member of <paramref name="party"/> (record word 0x60) by one.
    /// </summary>
    /// <returns>The moons redrawn.</returns>
    public static List<KrynnMoonIcon> Normalise(ushort[] t, EclParty? party, EclMemory memory)
    {
        var redrawn = new List<KrynnMoonIcon>();
        for (int i = 0; i < GameClock.Cells; i++)
        {
            ushort limit = GameClock.Limits[i];
            if (t[i] < limit)
                continue;
            if (i == GameClock.Cells - 1)
            {
                if (party is not null)
                    foreach (var c in party.Members)
                        c.SetWord(GameClock.AgeOffset, (ushort)(c.Word(GameClock.AgeOffset) + 1));
                continue;
            }
            t[i + 1]++;
            t[i] -= limit;
            if (i == GameClock.Hours)
                redrawn.AddRange(Midnight(memory));
        }
        return redrawn;
    }

    /// <summary>The moon a character draws on: its robe when it has a magic-user level (signed byte above 0) and an order,
    /// else null (<c>tpov_009a:0cbb</c>, <c>tpov_00db:116d</c>, <c>tpov_00e6:2b75</c> all skip such a character).</summary>
    public static int? MoonOf(EclCharacter c) =>
        (sbyte)c[MageLevelOffset] > 0 && c[RobeOffset] != 0 ? c[RobeOffset] : null;

    /// <summary>Memorize's additional spells by phase (<c>tpov_009a:0cbb</c>: waxing 1, high sanction 2, else 0).</summary>
    public static int SpellBonus(ushort phase) => phase switch { 1 => 1, 2 => 2, _ => 0 };

    /// <summary>The saving throw's change by phase (<c>tpov_00db:116d</c>: low sanction −1, high sanction +1). Read,
    /// not wired: the save routine belongs to the fight's save lane.</summary>
    public static int SaveModifier(ushort phase) => phase switch { 0 => -1, 2 => 1, _ => 0 };

    /// <summary>The magic-user level the caster-level routine starts from (<c>tpov_00e6:2b75</c>: −1 at low sanction,
    /// +1 at high sanction above level 5). The ranger comparison after it and the Journal's Intelligence 15 test are
    /// not ported <c>[?]</c> (cok-moons.md section 4).</summary>
    public static int MageLevel(int level, ushort phase) => phase switch
    {
        0 => level - 1,
        2 when level > 5 => level + 1,
        _ => level,
    };

    /// <summary>The phase's name as the Journal gives it.</summary>
    public static string PhaseName(ushort phase) => phase switch
    {
        0 => "low sanction",
        1 => "waxing",
        2 => "high sanction",
        3 => "waning",
        _ => "phase " + phase, // [?] a script-written value above 3: the readers treat it as no bonus
    };
}
