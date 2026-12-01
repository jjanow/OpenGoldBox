using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Module.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's module import, first part (docs/multi-game.md "Build order for Curse" 1–2): the folder class, the scripts,
/// maps and areas under <c>ecl-cotab-1.3</c>, the records and the DOS art, checked block for block against the files.
/// </summary>
public sealed class CotabImportTests
{
    private static readonly Lazy<(string Dir, PorImportReport Report)> Module =
        new(() => TestImportCache.Import("cotab-module", CotabData.Dir!, importer: (g, o) => CotabImporter.Import(g, o)));

    [CotabFact]
    public void The_folder_class_reads_six_disks_under_curses_profile()
    {
        var dir = new CotabGameDirectory(CotabData.Dir!);
        IGameContent content = dir;
        Assert.Same(GameProfiles.Cotab, content.Game);
        Assert.Same(EclProfiles.Cotab13, content.VmProfile);
        Assert.Equal([1, 2, 3, 4, 5, 6], dir.EclFiles().Select(f => f.Disk));
        Assert.Equal(2, dir.ScriptDisk(1)); // a new game's script 1 (survey-cotab.md §1)
        Assert.Equal(1, dir.ScriptDisk(80));
        Assert.Equal(5, dir.MapDisk(50));
        Assert.Null(dir.MapDisk(2)); // no map 2 (script 2 loads map 1)
        Assert.Equal(422, dir.Monster(2, 1)!.Record.Length);
        Assert.Null(dir.Monster(3, 1));
        Assert.Null(dir.Program());
        Assert.Null(content.Overland());
    }

    [CotabFact]
    public void Curse_imports_and_rebuilds_every_block()
    {
        var (dir, report) = Module.Value;
        Assert.Equal((25, 16, 25, 81), (report.Scripts, report.Maps, report.Areas, report.Monsters));
        Assert.Equal((44, 39, 19), (report.ItemLists, report.EffectLists, report.TreasureLists));
        Assert.Equal(579, report.Pictures); // survey-cotab.md §4: 579 of 580 picture blocks decode
        Assert.DoesNotContain(report.Notes, n => n.Contains("raw only"));
        var monster = ModuleJson.Read<MonsterDocument>(Path.Combine(dir, ResourceKey.Monster(2, 1).RelativePath(".json")));
        Assert.NotNull(monster.Fields); // the 422-byte field set (PorRecordFields.CotabCreature)
        var manifest = ModuleManifest.Load(dir);
        Assert.Equal(("cotab", "cotab", "ecl-cotab-1.3", "1.3"), (manifest.Id, manifest.Game, manifest.Vm, manifest.Source!.Release));
        var rt = PorRoundTrip.Check(new CotabGameDirectory(CotabData.Dir!), PorModule.OpenContent(dir));
        Assert.Empty(rt.Mismatches);
        Assert.Equal(81, rt.Checked["MONCHA (engine)"]);
    }

    [CotabFact]
    public void Areas_follow_the_survey()
    {
        var (dir, _) = Module.Value;
        AreaDocument A(int id) => ModuleJson.Read<AreaDocument>(Path.Combine(dir, ResourceKey.Area(id).RelativePath(".json")));
        // survey-cotab.md §2: script 2 loads map 1, 34 map 33, 49 map 50; 18, 33, 35 and 48 load none.
        Assert.Equal([1], A(2).Maps);
        Assert.Equal([33], A(34).Maps);
        Assert.Equal([50], A(49).Maps);
        foreach (var id in new[] { 18, 33, 35, 48 })
        {
            Assert.Empty(A(id).Views);
            Assert.Empty(A(id).Maps);
        }
        // §1: the disk-1 scripts show the overland picture (BIGPIC 121), no grid map.
        foreach (var id in new[] { 80, 81, 82 })
            Assert.Equal(["overland-picture"], A(id).Views);
        Assert.Equal(["3d"], A(1).Views);
        // §2: the no-wrap set is PoR's {0, 10} (tpov_0116:0573); no Curse block has either id, so every map wraps.
        foreach (var id in new[] { 1, 2, 34, 49, 80 })
        {
            Assert.False(A(id).NoWrapOffMap);
            Assert.DoesNotContain("noWrapOffMap", A(id).Notes ?? "");
        }
    }

    [CotabFact]
    public void Items_carry_curses_class_bits()
    {
        var (dir, report) = Module.Value;
        Assert.Equal(128, report.ItemTypes);
        Assert.DoesNotContain(report.Notes, n => n.Contains("ITEMS"));
        var doc = ModuleJson.Read<ItemTypesDocument>(Path.Combine(dir, ItemTypesDocument.RelativePath));
        var items = File.ReadAllBytes(new CotabGameDirectory(CotabData.Dir!).Find("ITEMS")!);
        Assert.Equal(items, PorModuleCodec.ItemsFile(doc));
        // survey-cotab.md §5: DS:3EA2 for cleric, druid, fighter, paladin, ranger, magic-user, thief, monk.
        var bits = doc.ClassBits!;
        Assert.Equal([0x02, 0x10, 0x08, 0x40, 0x40, 0x01, 0x04, 0x20], bits.Classes.Select(c => c.Bit));
        Assert.Equal(Enumerable.Range(0, 8), bits.Classes.Select(c => c.Class));
        Assert.All(bits.Classes, c => Assert.False(string.IsNullOrEmpty(c.Name)));
        Assert.Equal([0x80], bits.Unowned);
        Assert.Equal((0x3EA2, 0x0CB8), (bits.Source!.Bits, bits.Source.Names));
        Assert.Contains(ModuleManifest.Load(dir).Source!.Inputs, i => i.File == "ITEMS");
        var rt = PorRoundTrip.Check(new CotabGameDirectory(CotabData.Dir!), PorModule.OpenContent(dir));
        Assert.Equal(1, rt.Checked["ITEMS"]);
    }

    [CotabFact]
    public void The_module_opens_as_content_but_the_game_host_refuses_it()
    {
        var (dir, _) = Module.Value;
        var e = Assert.Throws<EclProfileNotRunnableException>(() => PorModule.Open(dir));
        Assert.Same(EclProfiles.Cotab13, e.Profile);
        var m = PorModule.OpenContent(dir);
        Assert.Same(GameProfiles.Cotab, m.Game);
        Assert.Same(EclProfiles.Cotab13, m.VmProfile);
        // The VM's (disk, id) request: the module answers as the folder does, and null off the script's disk.
        var folder = new CotabGameDirectory(CotabData.Dir!);
        Assert.Equal(folder.LoadBlock(2, 1), m.LoadBlock(2, 1));
        Assert.Null(m.LoadBlock(3, 1));
        Assert.Equal(folder.Monster(1, 1)!.Record, m.Monster(1, 1)!.Record); // monsters banked by disk (ids repeat)
        Assert.NotEqual(m.Monster(1, 1)!.Record, m.Monster(2, 1)!.Record);
        Assert.Null(m.Monster(3, 1));
    }

    [CotabFact]
    public void Every_curse_vector_runs_headless_from_the_module()
    {
        var (dir, _) = Module.Value;
        var m = PorModule.OpenContent(dir);
        foreach (var id in new[] { 1, 16, 50, 80 })
        {
            var block = m.LoadBlock(m.ScriptDisk(id)!.Value, id)!;
            var an = new EclAnalysis(block, m.VmProfile);
            Assert.Empty(an.HardErrors);
            Assert.Empty(an.Unhandled);
        }
    }

    [PorFact]
    public void The_curse_importer_refuses_pors_folder()
    {
        var e = Assert.Throws<WrongGameFolderException>(() => CotabImporter.Import(PorData.Dir!, Path.Combine(Path.GetTempPath(), "goldbox-tests", "never")));
        Assert.Contains("goldbox-import por", e.Message);
        Assert.Same(GameProfiles.Por, e.Detection.Game);
    }

    [SotsbFact]
    public void The_curse_importer_refuses_silver_blades()
    {
        var e = Assert.Throws<WrongGameFolderException>(() => CotabImporter.Import(SotsbData.Dir!, Path.Combine(Path.GetTempPath(), "goldbox-tests", "never")));
        Assert.Same(GameProfiles.Sotsb, e.Detection.Game);
    }
}
