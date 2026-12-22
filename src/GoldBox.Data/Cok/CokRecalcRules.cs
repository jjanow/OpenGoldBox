using GoldBox.Core.Game;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Data.Cok;

/// <summary>
/// CoK's data segment from an imported module (as <see cref="Pod.PodRecalcRules"/>), so the record recalculation
/// (<see cref="CokRecalc"/>), Train and K (<see cref="CokTraining"/>), Create and Modify run without the game folder: the
/// rules files' cells (<see cref="CokFight.DataSegment"/>), <c>rules/recalc.json</c> (<see cref="RecalcCellsDocument"/>
/// under <c>cok-1.2</c>: the program's bytes in <see cref="Windows"/> that no other file owns),
/// <c>records/itemTypes.json</c>'s <c>classBits</c> (DS:38EA). <see cref="CokRecalc.Segment"/> adds the item table.
/// </summary>
public static class CokRecalcRules
{
    public const string Profile = CokProgramImport.Profile;

    /// <summary>The classes of the usability bits at DS:38EA.</summary>
    public const int ClassCount = 8;

    /// <summary>
    /// The segment's parts the routines read (start, end): the hit dice and the knight orders' minimums DS:0B6E..0B89; the
    /// class, race, alignment, deity and gender names DS:0F5A..12E2; Modify's keypad keys DS:2010..2018; spell 1's entry
    /// DS:31B3 to the learn rows' reach (DS:4208 + a row and a level byte), with THAC0, the thief tables, creation's
    /// limits, the experience rows and the saves inside; the item table's tail (types 0x80..0xFF read the bytes after the
    /// ITEMS file's 0x800 at DS:5886).
    /// </summary>
    public static readonly IReadOnlyList<(int Start, int End)> Windows =
    [
        (CokTraining.DiceCount, 0x0B8A), (0x0F5A, 0x12E3), (0x2010, 0x2019), (0x31B3, 0x4800),
        (CokRecalc.ItemTable + 0x800, CokRecalc.ItemTable + 0x1000),
    ];

    /// <summary><c>rules/recalc.json</c> for CoK: the bytes of <paramref name="ds"/> (the program's segment) in
    /// <see cref="Windows"/> that neither a file of <paramref name="set"/> nor the class bits DS:38EA own.</summary>
    public static RecalcCellsDocument Cells(PorRulesSet set, ReadOnlySpan<byte> ds)
    {
        var owned = new HashSet<int>(set.Present().SelectMany(p => PorRulesTables.Encode(p.Doc).Keys));
        owned.UnionWith(Enumerable.Range(CokRecalc.ClassItemBits, ClassCount));
        var runs = new List<RecalcCellRun>();
        foreach (var (start, end) in Windows)
        {
            int stop = Math.Min(end, ds.Length);
            for (int i = start; i < stop;)
            {
                if (owned.Contains(i))
                {
                    i++;
                    continue;
                }
                int s = i;
                while (i < stop && !owned.Contains(i))
                    i++;
                runs.Add(new RecalcCellRun { DsOffset = s, Bytes = Convert.ToHexString(ds[s..i]) });
            }
        }
        return new RecalcCellsDocument
        {
            Profile = Profile, ReachStart = Windows[0].Start, ReachEnd = Windows[^1].End, Runs = runs,
            Source = new SourceRef { Container = "START.EXE" },
        };
    }

    /// <summary>The segment of the CoK module <paramref name="m"/>, or null when <c>rules/recalc.json</c> (a module
    /// imported before s227), the level or spell tables or the class bits are missing, name another profile, lie at other
    /// offsets than v1.2's, or do not read.</summary>
    public static byte[]? SegmentOf(GameModule m)
    {
        try
        {
            if (m.Modules.File(RecalcCellsDocument.RelativePath) is not { } path || m.ItemClassBits() is not { Count: >= ClassCount } bits)
                return null;
            var cells = ModuleJson.Read<RecalcCellsDocument>(path);
            var rules = PorRulesTables.Read(m.Modules);
            if (cells.Profile != Profile || rules.LevelStats is not { } ls || ls.Profile != Profile
                || rules.Spells is not { } sp || sp.Profile != Profile || rules.Experience is not { } xp || xp.Profile != Profile
                || ls.Thac0.DsOffset != CokRecalc.Thac0 || ls.Saves.DsOffset != CokRecalc.Saves
                || xp.DsOffset != CokTraining.XpRows)
                return null;
            var ds = CokFight.DataSegment(rules);
            cells.WriteTo(ds);
            for (int k = 0; k < ClassCount; k++)
                ds[CokRecalc.ClassItemBits + k] = (byte)bits[k];
            return ds;
        }
        catch (Exception e) when (e is RulesTablesException or System.Text.Json.JsonException or IOException
            or FormatException)
        {
            return null;
        }
    }
}
