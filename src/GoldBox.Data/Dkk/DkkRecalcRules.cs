using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Module.Sotsb;
using GoldBox.Data.Por;

namespace GoldBox.Data.Dkk;

/// <summary>
/// DKoK's data segment for the routines that index it (Core's <c>KrynnTables.Dkk</c>: recalculation, Train, Knight Change
/// Order, Create, Modify, the learn lists) and for the shop stock lists, as <see cref="Cok.CokRecalcRules"/>: a game folder's
/// own segment, or a module's rules files with <c>rules/recalc.json</c> (<see cref="Windows"/>) and the class bits of
/// <c>records/itemTypes.json</c>.
/// </summary>
public static class DkkRecalcRules
{
    public const string Profile = DkkProgramImport.Profile;

    /// <summary>DS:728A, the item usability bit of class 0..7 (<c>tpov_00e5:0638</c>).</summary>
    public const int ClassItemBits = 0x728A, ClassCount = 8;

    /// <summary>The ITEMS file's rows in the segment (<c>tpov_00cf:0e46</c>), 16 bytes a type.</summary>
    public const int ItemTable = 0x9AA6;

    /// <summary>
    /// The segment's parts the routines read (start, end): the shop stock lists; the alignment codes, the new characters' kits, the knight orders' minimums and the
    /// hit dice DS:0584..0667 (the turning rows between them are turnUndead.json's); the class, race, alignment, deity, robe and
    /// gender names; Modify's keypad keys; spell 1's entry to the end of the race level limits DS:82D4 (THAC0, thief tables,
    /// creation's limits, experience rows, saves, clerics' known lists and mages' learn lists inside); the item table's
    /// types 0x80..0xFF, past the file's 0x800 bytes.
    /// </summary>
    public static readonly IReadOnlyList<(int Start, int End)> Windows =
    [
        (0x0008, DkkShopStock.End), (0x0584, 0x0668), (0x08AD, 0x0C36), (0x57C2, 0x57CB), (0x6A80, 0x830C),
        (ItemTable + 0x800, ItemTable + 0x1000),
    ];

    /// <summary><c>rules/recalc.json</c>: the bytes of <paramref name="ds"/> in <see cref="Windows"/> that neither a file of
    /// <paramref name="set"/> nor the class bits own.</summary>
    public static RecalcCellsDocument Cells(PorRulesSet set, ReadOnlySpan<byte> ds)
    {
        var owned = new HashSet<int>(set.Present().SelectMany(p => PorRulesTables.Encode(p.Doc).Keys));
        owned.UnionWith(Enumerable.Range(ClassItemBits, ClassCount));
        var runs = new List<RecalcCellRun>();
        foreach (var (start, end) in Windows)
        {
            int stop = Math.Min(end, ds.Length);
            for (int i = start; i < stop; i++)
            {
                int s = i;
                while (i < stop && !owned.Contains(i))
                    i++;
                if (i > s)
                    runs.Add(new RecalcCellRun { DsOffset = s, Bytes = Convert.ToHexString(ds[s..i]) });
            }
        }
        return new RecalcCellsDocument
        {
            Profile = Profile, ReachStart = Windows[0].Start, ReachEnd = Windows[^1].End, Runs = runs,
            Source = new SourceRef { Container = "START.EXE" },
        };
    }

    /// <summary>The segment of a DKoK folder (v1.10's program) or module, or null.</summary>
    public static byte[]? SegmentOf(IGameContent content) => content switch
    {
        DaxGameDirectory dir => DkkProgram.Open(dir) is { Offsets: not null } p ? p.Program.Ds.ToArray() : null,
        GameModule m => SegmentOf(m),
        _ => null,
    };

    /// <summary>The segment of the module <paramref name="m"/>, or null when a file it needs is missing, names another
    /// profile or does not read.</summary>
    public static byte[]? SegmentOf(GameModule m)
    {
        try
        {
            if (m.Modules.File(RecalcCellsDocument.RelativePath) is not { } path || m.ItemClassBits() is not { Count: >= ClassCount } bits)
                return null;
            var cells = ModuleJson.Read<RecalcCellsDocument>(path);
            var rules = PorRulesTables.Read(m.Modules);
            if (cells.Profile != Profile || rules.LevelStats?.Profile != Profile || rules.Spells?.Profile != Profile
                || rules.Experience?.Profile != Profile)
                return null;
            var ds = DkkFight.DataSegment(rules);
            cells.WriteTo(ds);
            for (int k = 0; k < ClassCount; k++)
                ds[ClassItemBits + k] = (byte)bits[k];
            return ds;
        }
        catch (Exception e) when (e is RulesTablesException or System.Text.Json.JsonException or IOException or FormatException)
        {
            return null;
        }
    }
}
