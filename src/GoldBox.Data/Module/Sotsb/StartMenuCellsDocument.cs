using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Sotsb;

/// <summary>
/// <c>rules/startMenu.json</c> (SotSB, docs/module-format.md "Decoded tables"): the program's bytes the start menu's
/// routines read outside the record recalculations' window (<see cref="RecalcCellsDocument"/>, DS 44AD..5A2D, which
/// with the other rules files already holds their tables there: the race / class list, the alignments, the ability
/// limits, the class minimums, the ages, the name levels, the Constitution table, the experience, the learn list).
/// Create (<c>SotsbCharacterCreation</c>), Train (<c>SotsbTraining</c>), Modify (<c>SotsbModify</c>), H
/// (<c>SotsbClassChange</c>) and the Curse import read the program's data segment; an imported module rebuilds it
/// from these files (<c>SotsbStartMenuRules</c>). The runs are the <see cref="Tables"/>.
/// </summary>
public sealed record StartMenuCellsDocument
{
    public const string RelativePath = "rules/startMenu.json";

    /// <summary>The tables carried (DS offset, size, what): the hit dice (count DS:09B0, sides DS:09B7, by class);
    /// the class names (DS:0B8B + 27·class, string[26], 0..17), race names (DS:0D71 + 9·race, 0..7), alignment
    /// names (DS:0DB9 + 17·alignment, 0..8) and gender names (DS:0E52 + 7·gender, 0..1), which the lists and the
    /// training page show; Modify's keypad keys for the name field (DS:33ED + '1'..'9').</summary>
    public static readonly IReadOnlyList<(int DsOffset, int Size, string Table)> Tables =
    [
        (0x09B0, 14, "hitDice"),
        (0x0B8B, 27 * 18, "classNames"),
        (0x0D71, 9 * 8, "raceNames"),
        (0x0DB9, 17 * 9, "alignmentNames"),
        (0x0E52, 7 * 2, "genderNames"),
        (0x33ED + '1', 9, "keypad"),
    ];

    public string Profile { get; init; } = "sotsb-1.3";
    public required List<StartMenuCellRun> Runs { get; init; }
    public SourceRef? Source { get; init; }

    /// <summary>The <see cref="Tables"/> of <paramref name="ds"/> (the program's segment), or null when it is too short.</summary>
    public static StartMenuCellsDocument? From(ReadOnlySpan<byte> ds)
    {
        var runs = new List<StartMenuCellRun>();
        foreach (var (at, size, table) in Tables)
        {
            if (at + size > ds.Length)
                return null;
            runs.Add(new StartMenuCellRun { Table = table, DsOffset = at, Bytes = Convert.ToHexString(ds.Slice(at, size)) });
        }
        return new StartMenuCellsDocument { Runs = runs, Source = new SourceRef { Container = "START.EXE" } };
    }

    /// <summary>Writes the runs into <paramref name="ds"/>.</summary>
    /// <exception cref="RulesTablesException">A run is not hex, or is not one of the <see cref="Tables"/>.</exception>
    public void WriteTo(byte[] ds)
    {
        foreach (var r in Runs)
        {
            byte[] b;
            try
            {
                b = Convert.FromHexString(r.Bytes);
            }
            catch (FormatException)
            {
                throw new RulesTablesException($"{RelativePath}: the run at DS:{r.DsOffset:X4} is not hex");
            }
            if (!Tables.Any(t => t.DsOffset == r.DsOffset && t.Size == b.Length) || r.DsOffset + b.Length > ds.Length)
                throw new RulesTablesException($"{RelativePath}: the run at DS:{r.DsOffset:X4} ({b.Length} bytes) is not a start menu table");
            b.CopyTo(ds, r.DsOffset);
        }
    }
}

/// <summary>A run of <see cref="StartMenuCellsDocument"/>: the table's name, its DS offset and its bytes (hex).</summary>
public sealed record StartMenuCellRun
{
    public required string Table { get; init; }
    public required int DsOffset { get; init; }
    public required string Bytes { get; init; }
}
