using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cok;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Module.Sotsb;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>An imported CoK module's own data segment (<see cref="CokRecalcRules"/>, <c>rules/recalc.json</c>): the
/// program's bytes wherever the recalculation, Train, K, Create and Modify read (<c>GOLDBOX_COK_DIR</c>).</summary>
public sealed class CokRecalcModuleTests
{
    private static readonly Lazy<(string Dir, PorImportReport Report)> Module =
        new(() => TestImportCache.Import("cok-module", CokData.Dir!, importer: (g, o) => CokImporter.Import(g, o)));

    [CokFact]
    public void The_module_segment_is_the_programs_in_every_window()
    {
        var segment = CokRecalcRules.SegmentOf(GameModule.OpenContent(Module.Value.Dir));
        Assert.NotNull(segment);
        var ds = CokProgram.Open(CokData.Open())!.Program.Ds.ToArray();
        // past the end of the program's initialised segment the cells read 0
        var differ = CokRecalcRules.Windows.SelectMany(w => Enumerable.Range(w.Start, w.End - w.Start))
            .Where(i => segment[i] != (i < ds.Length ? ds[i] : 0)).Select(i => $"DS:{i:X4}").ToList();
        Assert.True(differ.Count == 0, "differ at " + string.Join(", ", differ.Take(12)));
    }

    [CokFact]
    public void The_module_kit_recalculates_and_trains_without_the_folder()
    {
        var kit = CokFight.Kit(GameModule.OpenContent(Module.Value.Dir))!;
        var folder = CokFight.Kit(CokData.Open())!;
        Assert.NotNull(kit.CokRecalc);
        Assert.NotNull(kit.CokTraining);
        for (int row = 0; row < 10; row++)
            for (int level = 0; level < 13; level++)
                Assert.Equal(folder.CokTraining!.Need(row, level), kit.CokTraining.Need(row, level));
        for (int cls = 0; cls < 8; cls++)
            Assert.Equal(folder.CokTraining!.ClassName(cls), kit.CokTraining.ClassName(cls));
        Assert.Equal(folder.CotabClassLevels, kit.CotabClassLevels);
    }

    [CokFact]
    public void The_cells_leave_the_other_files_bytes_alone()
    {
        var m = GameModule.OpenContent(Module.Value.Dir);
        var cells = ModuleJson.Read<RecalcCellsDocument>(m.Modules.File(RecalcCellsDocument.RelativePath)!);
        Assert.Equal(CokRecalcRules.Profile, cells.Profile);
        var owned = PorRulesTables.Read(m.Modules).Present().SelectMany(p => PorRulesTables.Encode(p.Doc).Keys).ToHashSet();
        Assert.DoesNotContain(cells.Runs, r => Enumerable.Range(r.DsOffset, r.Bytes.Length / 2).Any(owned.Contains));
    }
}
