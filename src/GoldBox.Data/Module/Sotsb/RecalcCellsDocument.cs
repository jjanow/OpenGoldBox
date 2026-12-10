using GoldBox.Core.Game;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Sotsb;

/// <summary>
/// <c>rules/recalc.json</c> (SotSB, docs/module-format.md "Decoded tables"): the program's bytes the record recalculations
/// (<see cref="SotsbRecalc"/>) can read that no other rules file owns. The routines index their tables with signed
/// levels, races and abilities, so a level, race or ability outside a table reads its neighbours in the data segment;
/// an imported module has no segment, and these runs carry those cells (DS <see cref="SotsbRecalc.ReachStart"/> to
/// <see cref="SotsbRecalc.ReachEnd"/>, minus the cells of <c>levelStats.json</c>, <c>spells.json</c>,
/// <c>experience.json</c>, the other rules files and the class bits DS:4C92). The tables themselves stay in their own
/// files.
/// </summary>
public sealed record RecalcCellsDocument
{
    public const string RelativePath = "rules/recalc.json";
    public string Profile { get; init; } = "sotsb-1.3";
    /// <summary>The window the runs lie in (DS offsets, end exclusive).</summary>
    public required int ReachStart { get; init; }
    public required int ReachEnd { get; init; }
    public required List<RecalcCellRun> Runs { get; init; }
    public SourceRef? Source { get; init; }

    /// <summary>The runs of <paramref name="ds"/> (the program's segment) in the window at the cells
    /// <paramref name="owned"/> does not hold.</summary>
    public static RecalcCellsDocument From(ReadOnlySpan<byte> ds, ISet<int> owned)
    {
        var runs = new List<RecalcCellRun>();
        int end = Math.Min(SotsbRecalc.ReachEnd, ds.Length);
        for (int i = SotsbRecalc.ReachStart; i < end;)
        {
            if (owned.Contains(i))
            {
                i++;
                continue;
            }
            int s = i;
            while (i < end && !owned.Contains(i))
                i++;
            runs.Add(new RecalcCellRun { DsOffset = s, Bytes = Convert.ToHexString(ds[s..i]) });
        }
        return new RecalcCellsDocument
        {
            ReachStart = SotsbRecalc.ReachStart, ReachEnd = SotsbRecalc.ReachEnd, Runs = runs,
            Source = new SourceRef { Container = "START.EXE" },
        };
    }

    /// <summary>Writes the runs into <paramref name="ds"/>.</summary>
    /// <exception cref="RulesTablesException">A run is not hex, or lies outside the window.</exception>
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
            if (r.DsOffset < ReachStart || r.DsOffset + b.Length > ReachEnd || ReachEnd > ds.Length)
                throw new RulesTablesException($"{RelativePath}: the run at DS:{r.DsOffset:X4} lies outside DS:{ReachStart:X4}..{ReachEnd:X4}");
            b.CopyTo(ds, r.DsOffset);
        }
    }
}

/// <summary>A run of <see cref="RecalcCellsDocument"/>: the bytes (hex) from <see cref="DsOffset"/>.</summary>
public sealed record RecalcCellRun
{
    public required int DsOffset { get; init; }
    public required string Bytes { get; init; }
}
