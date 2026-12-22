using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Death Knights' module import, records part (step 5 G4; docs/re/dkk-records.md): detection, the folder class, and every script,
/// map, monster, item, effect and template block and the shipped save rebuilt from the module (<c>GOLDBOX_DKK_DIR</c>).
/// </summary>
public sealed class DkkImporterTests
{
    private static readonly Lazy<(string Dir, PorImportReport Report)> Module =
        new(() => TestImportCache.Import("dkk-module", DkkData.Dir!, importer: (g, o) => DkkImporter.Import(g, o)));

    [DkkFact]
    public void The_folder_is_death_knights_v110_and_others_refuse_it()
    {
        var d = GameDetector.Detect(DkkData.Dir!);
        Assert.Same(GameProfiles.Dkk, d.Game);
        Assert.Equal("1.10", d.Release);
        Assert.Same(EclProfiles.Dkk110, d.Game!.VmProfile);
        Assert.True(d.Game.Importable); // playable since s232
        Assert.True(PorModuleCache.IsDkk(DkkData.Dir!));
        Assert.False(PorModuleCache.IsCok(DkkData.Dir!));
        var e = Assert.Throws<WrongGameFolderException>(() => PorImporter.Import(DkkData.Dir!, TestTemp.Create("test-")));
        Assert.Contains("Death Knights of Krynn", e.Message);
    }

    [DkkFact]
    public void The_folder_class_joins_the_two_monster_files()
    {
        var dir = DkkData.Open();
        Assert.Equal([1, 2, 3], dir.EclFiles().Select(f => f.Disk));
        var lich = dir.Monster(1, 14)!;
        Assert.Equal(DkkRecord.Size, lich.Record.Length);
        Assert.True(DkkRecord.HasCaster(lich.Record));
        // Block 26 holds a pointer another run saved and has no MON1WIZ block: no caster part.
        Assert.True(DkkRecord.HasCaster(dir.Dax("MON1CHA.DAX")!.Block(26)));
        Assert.False(DkkRecord.HasCaster(dir.Monster(1, 26)!.Record));
        Assert.Equal(2, dir.Monster(1, 42)!.Items.Count); // 126 bytes: 63 each
        Assert.Null(dir.Monster(1, 200));
        Assert.Equal(96, dir.ItemTemplates()!.Length / 17);
        Assert.NotNull(dir.LoadMap(1, 32)); // its first word is not 0x0400: ignored (tpov_00f7:111b)
        Assert.True(dir.NoWrapOffMap(0));
        Assert.True(dir.NoWrapOffMap(0x50));
        Assert.False(dir.NoWrapOffMap(16));
        Assert.NotNull(dir.ItemTypes());
    }

    [DkkFact]
    public void Death_knights_imports_and_rebuilds_every_block()
    {
        var (dir, report) = Module.Value;
        Assert.Empty(report.Warnings);
        Assert.Equal((25, 19, 25, 64), (report.Scripts, report.Maps, report.Areas, report.Monsters));
        Assert.Equal((17, 52, 0, 128), (report.ItemLists, report.EffectLists, report.TreasureLists, report.ItemTypes));
        Assert.DoesNotContain(report.Notes, n => n.Contains("raw only"));
        var manifest = ModuleManifest.Load(dir);
        Assert.Equal(("dkk", "dkk", EclProfiles.Dkk110Name, "1.10"), (manifest.Id, manifest.Game, manifest.Vm, manifest.Source!.Release));
        Assert.Contains(manifest.Source.Inputs!, i => i.File == "MON1WIZ.DAX");
        var rt = PorRoundTrip.Check(DkkData.Open(), GameModule.OpenContent(dir), art: false);
        Assert.Empty(rt.Mismatches);
        Assert.Equal((64, 64, 14), (rt.Checked["MONCHA (engine)"], rt.Checked["MONCHA (split)"], rt.Checked["MONWIZ"]));
        Assert.Equal((25, 19, 17, 52), (rt.Checked["ECL (engine)"], rt.Checked["GEO (engine)"], rt.Checked["MONITM (engine)"], rt.Checked["MONSPC (engine)"]));
        Assert.Equal((1, 1, 25), (rt.Checked["ITEM0"], rt.Checked["ITEMS"], rt.Checked["ENGINE SAVE"]));
        var templates = ModuleJson.Read<RecordListDocument>(Path.Combine(dir, PodImporter.ItemTemplatesPath));
        Assert.Equal(96, templates.Records.Count);
    }

    [DkkFact]
    public void The_round_trip_sees_a_missing_caster_part()
    {
        var root = TestTemp.Create("test-");
        var game = Directory.CreateDirectory(Path.Combine(root, "game")).FullName;
        foreach (var f in Directory.EnumerateFiles(DkkData.Dir!).Where(f => !Path.GetFileName(f).Equals("MON1WIZ.DAX", StringComparison.OrdinalIgnoreCase)))
            File.CreateSymbolicLink(Path.Combine(game, Path.GetFileName(f)), f);
        var report = DkkImporter.Import(game, Path.Combine(root, "module"));
        Assert.StartsWith("MON1WIZ.DAX is missing", Assert.Single(report.Warnings));
        var rt = PorRoundTrip.Check(DkkData.Open(), GameModule.OpenContent(Path.Combine(root, "module")), art: false);
        Assert.Equal(14, rt.Mismatches.Count(m => m.StartsWith("MON1WIZ block", StringComparison.Ordinal)));
    }

    [DkkFact]
    public void The_module_cache_keeps_a_dkk_folder()
    {
        var root = TestTemp.Create("test-");
        Assert.Null(PorModuleCache.Find(DkkData.Dir!, root));
        var dir = PorModuleCache.Ensure(DkkData.Dir!, root);
        Assert.StartsWith("dkk-" + PorModuleCache.DkkSourceKey(DkkData.Dir!), Path.GetFileName(dir));
        Assert.Equal(dir, PorModuleCache.Ensure(DkkData.Dir!, root));
        Assert.Equal(dir, PorModuleCache.Find(DkkData.Dir!, root));
        Assert.Equal("dkk", ModuleManifest.Load(dir).Game);
    }
}
