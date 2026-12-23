using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dqk;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Data.Dqk;

/// <summary>
/// The data segment Pools' rules code reads for The Dark Queen of Krynn: her own tables at her own places
/// (<see cref="PodTables.Dqk"/>; docs/re/dqk-program-tables.md), the spell table turned from 22 bytes an id into Pools' 16 at
/// Pools' place (<see cref="PodRecalc.Spells"/>, where her segment holds nothing we read) and ITEMS.DAT at
/// <see cref="PodRecalc.ItemTable"/>. A game folder and an imported module go through the same decoded files, so both give the same
/// bytes; a cell no file carries reads 0.
/// </summary>
public static class DqkRules
{
    private const int DsSize = 0x10000;

    /// <summary>The segment for <paramref name="content"/>, or null for another game, another version's program, or a
    /// module without the files.</summary>
    public static byte[]? SegmentOf(IGameContent content) =>
        Files(content) is var (rules, cells) && content.ItemTypes() is { } items ? Segment(rules, cells, items.Raw) : null;

    /// <summary>The decoded rules files and <c>rules/recalc.json</c> of <paramref name="content"/>, or null as there.</summary>
    public static (PorRulesSet Rules, RecalcCellsDocument Cells)? Files(IGameContent content)
    {
        if (content.Game != GameProfiles.Dqk)
            return null;
        try
        {
            switch (content)
            {
                case GameModule m:
                    return m.Modules.File(RecalcCellsDocument.RelativePath) is { } p
                        ? (PorRulesTables.Read(m.Modules), ModuleJson.Read<RecalcCellsDocument>(p)) : null;
                case DqkGameDirectory dir when DqkProgram.Open(dir.Files) is { Offsets: not null } program:
                    var set = DqkProgramImport.Decode(program);
                    return (set, DqkProgramImport.Cells(set, program.Ds));
                default:
                    return null;
            }
        }
        catch (Exception e) when (e is RulesTablesException or System.Text.Json.JsonException or IOException)
        {
            return null;
        }
    }

    /// <summary>The segment as the files give it, or null when a file is missing or names another profile.</summary>
    /// <exception cref="RulesTablesException">Two files give a byte different values, or a file does not encode.</exception>
    public static byte[]? Segment(PorRulesSet rules, RecalcCellsDocument cells, ReadOnlySpan<byte> items)
    {
        if (rules.Spells is not { } spells || rules.LevelStats is null || cells.Profile != DqkProgramImport.Profile
            || rules.Present().Any(d => d.Doc.Profile != DqkProgramImport.Profile))
            return null;
        var ds = new byte[DsSize];
        cells.WriteTo(ds);
        var owned = new HashSet<int>();
        foreach (var (path, doc) in rules.Present())
            foreach (var (at, b) in PorRulesTables.Encode(doc))
            {
                if (at >= ds.Length || (!owned.Add(at) && ds[at] != b))
                    throw new RulesTablesException($"{path}: DS:{at:X4} is outside the segment or has two values");
                ds[at] = b;
            }
        SpellBytes(spells).AsSpan(16).CopyTo(ds.AsSpan(PodRecalc.Spells + 16)); // entry 0's place is the thief table's end
        items[..Math.Min(items.Length, PodRecalc.ItemTableSize)].CopyTo(ds.AsSpan(PodRecalc.ItemTable));
        return ds;
    }

    /// <summary>The spell table in Pools' 16-byte form, entry 0 empty.</summary>
    public static byte[] SpellBytes(SpellsDocument doc)
    {
        var t = new byte[16 * (DqkProgram.SpellTableCount + 1)];
        foreach (var s in doc.Spells)
        {
            int[] e =
            [
                s.CastClass, s.Level, s.RangeFixed, s.RangePerLevel, s.DurationFixed, s.DurationPerLevel, s.Area, s.Target, s.Save,
                s.SaveType, s.Effect, s.WhenCast, s.CastTime, s.AiPriority, s.Offensive, s.AiRadius,
            ];
            for (int i = 0; i < 16; i++)
                t[16 * s.Id + i] = (byte)e[i];
        }
        return t;
    }
}
