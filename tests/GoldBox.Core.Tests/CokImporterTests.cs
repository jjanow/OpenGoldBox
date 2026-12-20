using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's module import, records part (step 4 G4; docs/re/cok-records.md): the folder class, detection (v1.2 by START.EXE;
/// the folder's TILES.DAX and SOUND.DAX do not make it a mix), the scripts, maps and areas under <c>ecl-cok-1.2</c>, the
/// 409-byte monsters and the item table, rebuilt block for block (<c>GOLDBOX_COK_DIR</c>; skipped without).
/// </summary>
public sealed class CokImporterTests
{
    private static readonly Lazy<(string Dir, PorImportReport Report)> Module =
        new(() => TestImportCache.Import("cok-module", CokData.Dir!, importer: (g, o) => CokImporter.Import(g, o)));

    [CokFact]
    public void The_cok_folder_is_cok_v12_and_not_importable_from_the_client()
    {
        var d = GameDetector.Detect(CokData.Dir!);
        Assert.Same(GameProfiles.Cok, d.Game);
        Assert.Equal("1.2", d.Release);
        Assert.False(d.Game!.Importable);
        Assert.Same(EclProfiles.Cok12, d.Game.VmProfile);
        Assert.Contains("1.1", GameProfiles.Cok.KnownReleases.Values);
        var e = Assert.Throws<WrongGameFolderException>(() => PorImporter.Import(CokData.Dir!, Path.Combine(Path.GetTempPath(), "goldbox-tests", "cok-refused-" + Guid.NewGuid().ToString("N"))));
        Assert.Contains("Champions of Krynn", e.Message);
    }

    [CokFact]
    public void The_folder_class_reads_three_disks_and_banks_the_monsters()
    {
        var dir = new CokGameDirectory(CokData.Dir!);
        IGameContent content = dir;
        Assert.Same(GameProfiles.Cok, content.Game);
        Assert.Equal([1, 2, 3], dir.EclFiles().Select(f => f.Disk));
        Assert.Null(dir.Program());
        Assert.False(dir.NoWrapOffMap(0));
        Assert.Contains("monster", EclProfiles.Cok12.BankedKinds); // MON ids repeat across disks (cok-ecl.md section 5)
        Assert.Equal(["map", "script"], EclProfiles.Cok12.DiskCheckedKinds.Order());
    }

    [CokFact]
    public void CoK_imports_and_rebuilds_every_block()
    {
        var (dir, report) = Module.Value;
        Assert.Equal((22, 15, 22, 88), (report.Scripts, report.Maps, report.Areas, report.Monsters));
        Assert.Equal((35, 44, 32), (report.ItemLists, report.EffectLists, report.TreasureLists));
        Assert.Equal(128, report.ItemTypes);
        Assert.True(report.Pictures > 0); // the art (CokArtTests)
        var types = ModuleJson.Read<ItemTypesDocument>(Path.Combine(dir, ItemTypesDocument.RelativePath));
        Assert.Equal([2, 0x20, 8, 0x40, 0x80, 1, 4, 0x10], types.ClassBits!.Classes.Select(c => c.Bit)); // DS:38EA
        Assert.DoesNotContain(report.Notes, n => n.Contains("raw only"));
        var manifest = ModuleManifest.Load(dir);
        Assert.Equal(("cok", "cok", "ecl-cok-1.2", "1.2"), (manifest.Id, manifest.Game, manifest.Vm, manifest.Source!.Release));
        var module = GameModule.OpenContent(dir);
        var rt = PorRoundTrip.Check(new CokGameDirectory(CokData.Dir!), module, art: false);
        Assert.Empty(rt.Mismatches);
        Assert.Equal(88, rt.Checked["MONCHA (engine)"]);
        Assert.Equal(22, rt.Checked["ECL (engine)"]);
        Assert.Equal(15, rt.Checked["GEO (engine)"]);
        Assert.Equal(1, rt.Checked["ITEMS"]);
    }
}
