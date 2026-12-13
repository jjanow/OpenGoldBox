using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Module.Sotsb;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's recalculations from an imported module (<see cref="PodRecalcRules"/>, <c>rules/recalc.json</c>): the segment
/// rebuilt from the module's files reads, over every cell PoD <c>tpov_00e2:186e</c>, <c>tpov_00ec:0ebf</c> and
/// <c>tpov_0102:02f5</c> can reach, the bytes the game folder's program does (so the oracle's 2,100 cases on the folder's
/// segment, <see cref="PodRecalcTests"/>, hold for the module).
/// </summary>
public sealed class PodRecalcModuleTests
{
    private static readonly Lazy<(string Dir, PorImportReport Report)> Module =
        new(() => TestImportCache.Import("pod-module", PodData.Dir!, importer: (g, o) => PodImporter.Import(g, o)));

    private static IEnumerable<int> Reach() =>
        Enumerable.Range(PodRecalcRules.ReachStart, PodRecalcRules.ReachEnd - PodRecalcRules.ReachStart)
            .Concat(Enumerable.Range(PodRecalc.ItemTable, PodRecalcRules.ItemTailEnd - PodRecalc.ItemTable));

    /// <summary>PoD tpov_0102:02f5 / tpov_00ec:0ebf / tpov_00e2:186e: the module's segment equals the folder's over the reach.</summary>
    [PodFact]
    public void Pod_module_recalc_reads_the_folders_bytes_over_the_reach()
    {
        var folder = PodProgram.RecalcFor(PodData.Dir!);
        Assert.NotNull(folder);
        var module = PodProgram.RecalcFor(GameModule.OpenContent(Module.Value.Dir));
        Assert.NotNull(module);
        var bad = Reach().Where(i => module.D(i) != folder.D(i)).Take(8).ToList();
        Assert.True(bad.Count == 0, string.Join(",", bad.Select(i => $"DS:{i:X4} {module.D(i):X2}/{folder.D(i):X2}")));
    }

    /// <summary>PoD's training (tpov_0075:4638, the experience tpov_0102:12d1) from the module's segment gives the
    /// folder's thresholds and can-train answers (the race limits DS:7CDE are in the reach).</summary>
    [PodFact]
    public void Pod_module_training_reads_the_folders_tables()
    {
        var folder = PodProgram.TrainingFor(new GoldBox.Data.Games.PodGameDirectory(PodData.Dir!))!;
        var module = PodProgram.TrainingFor(GameModule.OpenContent(Module.Value.Dir))!;
        for (int cls = 0; cls < 7; cls++)
            for (byte lv = 0; lv <= 42; lv++)
                Assert.Equal(folder.ExperienceFor(cls, lv), module.ExperienceFor(cls, lv));
        var r = new byte[0x1FE];
        for (byte race = 0; race < 7; race++)
            for (byte lv = 1; lv < 30; lv += 3)
            {
                r[0xAD] = race;
                for (int k = 0; k < 7; k++)
                    r[0x151 + k] = lv;
                Assert.Equal(folder.CanTrain(r), module.CanTrain(r));
            }
    }

    /// <summary>The import writes <c>rules/recalc.json</c> under <c>pod-1.10</c>; without it the cells no file owns read
    /// 0 (the name levels DS:6DC9 among them, PoD tpov_00e2:177c), and the rebuild differs.</summary>
    [PodFact]
    public void Pod_import_writes_recalc_json_and_the_name_levels_need_it()
    {
        var dir = Module.Value.Dir;
        var cells = ModuleJson.Read<RecalcCellsDocument>(Path.Combine(dir, RecalcCellsDocument.RelativePath));
        Assert.Equal(PodRecalcRules.Profile, cells.Profile);
        Assert.Contains(cells.Runs, r => r.DsOffset <= PodRecalc.NameLevels
            && r.DsOffset + r.Bytes.Length / 2 >= PodRecalc.NameLevels + 7);
        var m = GameModule.OpenContent(dir);
        var bits = PodRecalcRules.ClassBits(m.ItemTypesDocument()!.ClassBits)!;
        var without = PodRecalcRules.Segment(PorRulesTables.Read(m.Modules), bits, PorModuleCodec.ItemsFile(m.ItemTypesDocument()!))!;
        var folder = PodProgram.RecalcFor(PodData.Dir!)!;
        Assert.Equal(0, without[PodRecalc.NameLevels]);
        Assert.NotEqual(0, folder.D(PodRecalc.NameLevels));
    }

    /// <summary>A module of another game, or one without the PoD item class bits, gives none.</summary>
    [Fact]
    public void Pod_recalc_rules_refuse_short_class_bits()
    {
        Assert.Null(PodRecalcRules.ClassBits(null));
        Assert.Null(PodRecalcRules.Segment(new PorRulesSet(), [1, 2, 4, 8, 16, 32, 64], []));
    }
}
