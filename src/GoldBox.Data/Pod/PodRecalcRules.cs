using GoldBox.Core.Game;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Data.Pod;

/// <summary>
/// PoD's record recalculations (<see cref="PodRecalc"/>: PoD <c>tpov_00e2:186e</c>, <c>tpov_00ec:0ebf</c>,
/// <c>tpov_0102:02f5</c>, the heal <c>tpov_00e2:212c</c>) from an imported module, which has no data segment
/// (docs/re/pod-characters.md section 7, "From a module"), as SotSB's <see cref="Sotsb.SotsbRecalcRules"/>: the segment is
/// rebuilt from the files the import writes (<see cref="PodFight.DataSegment"/>: <c>rules/levelStats.json</c>,
/// <c>rules/spells.json</c>, <c>rules/experience.json</c>, the others under <c>pod-1.10</c>), <c>rules/recalc.json</c>
/// (<see cref="RecalcCellsDocument"/> with profile <c>pod-1.10</c>: the program's bytes in the routines' reach that no
/// other file owns, among them the name levels DS:6DC9), <c>records/itemTypes.json</c>'s <c>classBits</c> (DS:6DB2) and
/// the ITEMS table at DS:94D6 (the file's bytes, as PoD's start-up <c>tpov_0079:0837</c> loads them).
/// </summary>
public static class PodRecalcRules
{
    /// <summary>The window the routines read below the item table: spell 1's entry (DS:651A + 16) to past the race
    /// level limits the training's can-train test reads (<see cref="PodTraining.RaceLimits"/> DS:7CDE + race 127 × 7 +
    /// class 6; the last save row DS:79FA + class 6 × 0x69 + level 21 × 5 + save 4 ends at DS:7CDE). Inside it: THAC0,
    /// the class bits, the name levels, the thief tables (race signed: DS:6E73 − 128 × 8; Dexterity 0..255: DS:6E76 +
    /// 255 × 5), the slot tables (levels capped at 29), the training's hit dice, Constitution bonus and experience
    /// step (<see cref="PodTraining"/> reads nothing else but the class names).</summary>
    public const int ReachStart = PodRecalc.Spells + 16, ReachEnd = PodTraining.RaceLimits + 127 * 7 + 6 + 1;

    /// <summary>The item table's reach past the ITEMS file: an item type 0x80..0xFF reads the program's bytes after
    /// DS:94D6 + 0x800 (types are bytes: up to DS:94D6 + 0xFFF).</summary>
    public const int ItemTailStart = PodRecalc.ItemTable + PodRecalc.ItemTableSize, ItemTailEnd = PodRecalc.ItemTable + 0x1000;

    public const string Profile = PodProgramImport.Profile;

    /// <summary><c>rules/recalc.json</c> for PoD: the bytes of <paramref name="ds"/> (the program's segment) in
    /// <see cref="ReachStart"/>..<see cref="ReachEnd"/>, the area shapes DS:0A92 (<see cref="PodAim.AreaShape"/>, s232) and
    /// the item table's tail that neither a file of
    /// <paramref name="set"/> nor the class bits DS:6DB2 own.</summary>
    public static RecalcCellsDocument Cells(PorRulesSet set, ReadOnlySpan<byte> ds)
    {
        var owned = new HashSet<int>(set.Present().SelectMany(p => PorRulesTables.Encode(p.Doc).Keys));
        owned.UnionWith(Enumerable.Range(PodRecalc.ClassItemBits, PodItemClassBits.ClassCount));
        var runs = new List<RecalcCellRun>();
        foreach (var (start, end) in (ReadOnlySpan<(int, int)>)[(PodAim.AreaShapeDs, PodAim.AreaShapeDs + PodAim.AreaShapeLength), (ReachStart, ReachEnd), (ItemTailStart, ItemTailEnd)])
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
            Profile = Profile, ReachStart = PodAim.AreaShapeDs, ReachEnd = ItemTailEnd, Runs = runs,
            Source = new SourceRef { Container = "GAME.EXE" },
        };
    }

    /// <summary>The usability bits of class 0..6 from <paramref name="doc"/> (<c>classBits</c>), or null unless all seven
    /// are there.</summary>
    public static IReadOnlyList<int>? ClassBits(ItemClassBitsDocument? doc) =>
        doc is { Classes: { Count: PodItemClassBits.ClassCount } c }
        && c.Select(x => x.Class).Order().SequenceEqual(Enumerable.Range(0, PodItemClassBits.ClassCount))
            ? [.. c.OrderBy(x => x.Class).Select(x => x.Bit)] : null;

    /// <summary>
    /// The data segment rebuilt from <paramref name="rules"/>, <paramref name="cells"/>, <paramref name="classBits"/> and
    /// the ITEMS bytes <paramref name="items"/>, or null when <c>levelStats.json</c> or <c>spells.json</c> is missing,
    /// names another profile or does not place its tables at v1.10's offsets (the port reads them there), the cells
    /// name another profile, or the class bits are not seven. Without <paramref name="cells"/> (a module imported
    /// before s176) the cells no file owns read 0, the name levels among them.
    /// </summary>
    /// <exception cref="RulesTablesException">Two files give a byte different values, or a file does not encode.</exception>
    public static byte[]? Segment(PorRulesSet rules, IReadOnlyList<int> classBits, ReadOnlySpan<byte> items,
        RecalcCellsDocument? cells = null)
    {
        if (rules.LevelStats is not { } ls || rules.Spells is not { } sp || ls.Profile != Profile || sp.Profile != Profile
            || classBits.Count != PodItemClassBits.ClassCount)
            return null;
        if (ls.Thac0.DsOffset != PodRecalc.Thac0 || ls.Saves.DsOffset != PodRecalc.Saves
            || ls.ThiefBase.DsOffset != PodRecalc.ThiefBase || ls.ThiefRace.DsOffset != PodRecalc.ThiefRace
            || ls.ThiefDex.DsOffset != PodRecalc.ThiefDex || sp.DsOffset != PodRecalc.Spells)
            return null;
        var ds = PodFight.DataSegment(rules);
        if (cells is not null)
        {
            if (cells.Profile != Profile)
                return null;
            cells.WriteTo(ds);
        }
        for (int k = 0; k < classBits.Count; k++)
            ds[PodRecalc.ClassItemBits + k] = (byte)classBits[k];
        items[..Math.Min(items.Length, PodRecalc.ItemTableSize)].CopyTo(ds.AsSpan(PodRecalc.ItemTable));
        return ds;
    }

    /// <summary>The segment of the PoD module <paramref name="m"/> (<see cref="Segment"/>), or null as there (or a file
    /// that does not read).</summary>
    public static byte[]? SegmentOf(GameModule m)
    {
        try
        {
            if (m.ItemTypesDocument() is not { } itemDoc || ClassBits(itemDoc.ClassBits) is not { } bits)
                return null;
            var cells = m.Modules.File(RecalcCellsDocument.RelativePath) is { } p ? ModuleJson.Read<RecalcCellsDocument>(p) : null;
            return Segment(PorRulesTables.Read(m.Modules), bits, PorModuleCodec.ItemsFile(itemDoc), cells);
        }
        catch (Exception e) when (e is RulesTablesException or System.Text.Json.JsonException or IOException)
        {
            return null;
        }
    }
}
