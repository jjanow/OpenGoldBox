using System.Buffers.Binary;
using GoldBox.Data.Dqk;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Data.Module.Dqk;

/// <summary>
/// The program part of DQK's import (docs/re/dqk-program-tables.md): <c>text/en.json</c> (spell names, item words, messages
/// and names), the decoded rules files under <c>dqk-1.1</c> (v1.0's and the German release's tables are the same bytes at other places: <see cref="DqkRelease"/>) and <c>rules/recalc.json</c> (the tables of
/// <see cref="Windows"/> with no file of their own: creation, level limits, starting kits, spell lists).
/// </summary>
public static class DqkProgramImport
{
    public const string Profile = "dqk-1.1";

    private static readonly SourceRef Exe = new() { Container = DqkFiles.Program };

    /// <summary>The segment's parts <c>rules/recalc.json</c> carries where no other file owns them (start, end).</summary>
    public static readonly IReadOnlyList<(int Start, int End)> Windows =
    [
        (0x028C, 0x1CB3), // increments, creation's tables, experience, slots, saves, spell lists, level limits, starting kits
        (0x6359, 0x6524), // THAC0, item class bits, hall bits, hit dice, thief tables
    ];

    internal static void Write(DqkFiles files, PorImportReport report, Func<string, string> output)
    {
        if (DqkProgram.Open(files) is not { } program)
            return; // the missing program is the importer's own warning
        if (program.Offsets is null)
        {
            report.Warnings.Add($"{DqkFiles.Program} is a release that is not known ({string.Join(", ", DqkRelease.All.Select(r => "v" + r.Version))} are): " +
                                "its rules tables and messages were not read, so the game cannot be played from this folder");
            return;
        }
        var texts = program.Texts();
        ModuleJson.Write(output(TextDocument.RelativePath), new TextDocument
        {
            Strings = new Dictionary<string, string>(texts.OrderBy(kv => kv.Key, StringComparer.Ordinal)),
            SpellNames = program.SpellNames(),
        });
        report.Texts = texts.Count;

        var set = Decode(program);
        foreach (var (path, doc) in set.Present())
        {
            ModuleJson.Write(output(path), (object)doc);
            foreach (var kv in PorRulesTables.Encode(doc))
                if (kv.Key >= program.Ds.Length || program.Ds[kv.Key] != kv.Value)
                {
                    report.Notes.Add($"{path}: does not rebuild the program's bytes");
                    break;
                }
        }
        ModuleJson.Write(output(RecalcCellsDocument.RelativePath), Cells(set, program.Ds));
        ModuleJson.Write(output(ViewTablesDocument.RelativePath), View(program.Ds));
        report.RulesTables += set.Present().Count();
    }

    /// <summary>The 3D view's piece places: ten columns and ten rows in words (read by 0x6113A). Her pieces are whole pictures, so there are
    /// no symbol tables, and her backdrops are named by the maps.</summary>
    private const int PieceColumns = 0x9134, PieceRows = 0x9148;

    private static ViewTablesDocument View(ReadOnlySpan<byte> ds)
    {
        int[] column = new int[10], row = new int[10];
        for (int k = 0; k < 10; k++)
        {
            column[k] = BinaryPrimitives.ReadInt16LittleEndian(ds[(PieceColumns + 2 * k)..]);
            row[k] = BinaryPrimitives.ReadInt16LittleEndian(ds[(PieceRows + 2 * k)..]);
        }
        return new ViewTablesDocument { Start = [], Width = [], Height = [], Column = column, Row = row, SkyColours = [] };
    }

    /// <summary>The decoded rules files; empty for a release that is not known.</summary>
    public static PorRulesSet Decode(DqkProgram program)
    {
        if (program.Offsets is not { } o)
            return new PorRulesSet();
        var ds = program.Ds.ToArray();
        // The shared decoders index from the row before a table's first one, as the older programs do.
        return new PorRulesSet
        {
            Spells = PorRulesTables.DecodeSpells(ds, o.Spells, Profile) with { Source = Exe },
            Experience = PorRulesTables.DecodeExperience(ds, o.Experience, Profile) with
            {
                Increments = new ExperienceIncrements
                {
                    DsOffset = o.Increments,
                    PerLevel = [.. Enumerable.Range(0, DqkProgram.ExperienceRows)
                        .Select(r => BinaryPrimitives.ReadInt32LittleEndian(ds.AsSpan(o.Increments + 4 * r)))],
                },
                Source = Exe,
            },
            LevelStats = PorRulesTables.DecodeLevelStats(ds, o.Thac0, null, null, o.Saves, o.ThiefBase - 9, o.ThiefRace - 1,
                o.ThiefDex - 5 * ThiefDexTable.FirstDexterity - 1, Profile, classLevels: o.ClassLevels,
                slotGains: [.. Enumerable.Range(0, DqkProgram.ExperienceRows)
                    .Where(r => program.SlotTableOf(r) is not null)
                    .Select(r => (r, o.Slots + 0x105 * program.SlotTableOf(r)!.Value - 10))]) with { Source = Exe },
            AiSteps = PorRulesTables.DecodeAiSteps(ds, o.AiSteps, Profile) with { Source = Exe },
            Creation = PorRulesTables.DecodeCreation(ds, o.ClassesByRace, Profile) with { Source = Exe },
            TurnUndead = PorRulesTables.DecodeTurnUndead(ds, o.TurnUndead - 11, Profile) with { Source = Exe },
            CombatMap = PorRulesTables.DecodeCombatMap(ds, Profile) with { Source = Exe },
        };
    }

    /// <summary><c>rules/recalc.json</c>: the bytes of <see cref="Windows"/> no file of <paramref name="set"/> owns.</summary>
    public static RecalcCellsDocument Cells(PorRulesSet set, ReadOnlySpan<byte> ds)
    {
        var owned = new HashSet<int>(set.Present().SelectMany(p => PorRulesTables.Encode(p.Doc).Keys));
        var runs = new List<RecalcCellRun>();
        foreach (var (start, end) in Windows)
            for (int i = start; i < end; i++)
            {
                int s = i;
                while (i < end && !owned.Contains(i))
                    i++;
                if (i > s)
                    runs.Add(new RecalcCellRun { DsOffset = s, Bytes = Convert.ToHexString(ds[s..i]) });
            }
        return new RecalcCellsDocument
            { Profile = Profile, ReachStart = Windows[0].Start, ReachEnd = Windows[^1].End, Runs = runs, Source = Exe };
    }
}
