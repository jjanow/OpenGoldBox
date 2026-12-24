using GoldBox.Data.Games;
using GoldBox.Data.Gtsf;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Data.Module.Gtsf;

/// <summary>
/// Gateway's <c>rules/startMenu.json</c>: the program's tables Create, Modify, Train, the class change and the record recalculations read
/// (<see cref="GtsfProgram.CharacterTables"/> and the class level limits DS:1498), so a module needs no game folder for them.
/// </summary>
public static class GtsfStartMenu
{
    private const int SegmentSize = 0x5400;

    private static IEnumerable<(int At, int Length)> Tables =>
        [.. GtsfProgram.CharacterTables.Select(t => (t.Gateway, t.Length)), (GtsfProgram.TrainingLimits, 8)];

    /// <summary>The document of the program's segment <paramref name="ds"/>.</summary>
    public static StartMenuCellsDocument From(ReadOnlySpan<byte> ds)
    {
        var runs = new List<StartMenuCellRun>();
        foreach (var (at, length) in Tables)
            runs.Add(new StartMenuCellRun { Table = $"ds{at:X4}", DsOffset = at, Bytes = Convert.ToHexString(ds.Slice(at, length)) });
        return new StartMenuCellsDocument { Profile = PorRulesProfiles.Gtsf12.Name, Runs = runs, Source = new SourceRef { Container = "GAME.EXE" } };
    }

    /// <summary>
    /// The segment those routines read: a Gateway folder's own, or a module's tables with its rules files' bytes over them (an edited rule
    /// counts). Null for another game, a folder without v1.2's program, or a module without the file.
    /// </summary>
    public static byte[]? Segment(IGameContent content)
    {
        if (content.Game != GameProfiles.Gtsf)
            return null;
        if (content is GtsfGameDirectory folder)
            return GtsfProgram.Open(folder)?.Program.Ds.ToArray();
        if (content is not GameModule m || content.RulesTables() is not { } rules
            || m.Modules.File(StartMenuCellsDocument.RelativePath) is not { } path)
            return null;
        try
        {
            var start = ModuleJson.Read<StartMenuCellsDocument>(path);
            if (start.Profile != PorRulesProfiles.Gtsf12.Name || !Tables.All(t => start.Runs.Any(r => r.DsOffset == t.At && r.Bytes.Length == 2 * t.Length)))
                return null;
            var ds = new byte[SegmentSize];
            foreach (var r in start.Runs)
                Convert.FromHexString(r.Bytes).CopyTo(ds, r.DsOffset);
            foreach (var (_, doc) in rules.Present())
                foreach (var (at, b) in PorRulesTables.Encode(doc))
                    if (at < ds.Length)
                        ds[at] = b;
            return ds;
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or FormatException or IOException or ArgumentException or RulesTablesException)
        {
            return null;
        }
    }
}
