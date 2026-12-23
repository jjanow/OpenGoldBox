using GoldBox.Core.Qol;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Dqk;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Games;

namespace GoldBox.Core.Tests;

/// <summary>
/// The importers' own area names of Pools of Darkness, Champions and Death Knights: every script is named or listed as left
/// unnamed with the reason (docs/re/pod-program-tables.md section 7, cok-ecl.md section 8, dkk-ecl.md "Area names").
/// </summary>
public sealed class AreaNamesTests
{
    /// <summary>The module's areas carry the table's names, and the two tables cover the game's scripts.</summary>
    internal static void Check(string module, IEnumerable<int> scripts, IReadOnlyDictionary<int, string> named, IReadOnlyDictionary<int, string> unnamed)
    {
        var ids = scripts.Order().ToList();
        Assert.Equal(ids, named.Keys.Concat(unnamed.Keys).Order());
        foreach (int id in ids)
        {
            string? name = ModuleJson.Read<AreaDocument>(Path.Combine(module, ResourceKey.Area(id).RelativePath(".json"))).Name;
            Assert.Equal(named.GetValueOrDefault(id), AreaDocument.PlaceName(name));
        }
    }

    [Fact]
    public void The_names_fit_the_save_list_and_every_unnamed_script_has_a_reason()
    {
        foreach (var (named, unnamed) in new[]
                 {
                     (PodAreaNames.Scripts, PodAreaNames.Unnamed), (CokAreaNames.Scripts, CokAreaNames.Unnamed),
                     (DkkAreaNames.Scripts, DkkAreaNames.Unnamed), (DqkAreaNames.Scripts, DqkAreaNames.Unnamed),
                 })
        {
            Assert.All(named.Values, n => Assert.InRange(n.Length, 1, 19));
            Assert.All(named.Values, n => Assert.Equal(n.ToUpperInvariant(), n));
            Assert.All(unnamed.Values, r => Assert.False(string.IsNullOrWhiteSpace(r)));
            Assert.Empty(named.Keys.Intersect(unnamed.Keys));
        }
    }

    [Fact]
    public void A_stitched_area_takes_the_modules_name_with_its_level()
    {
        static string? Place(int script) => script == 49 ? "Mines" : null;
        Assert.Equal("MINES LEVEL 4", AutomapTracker.AreaName(49004, null, Place));
        Assert.Equal("MINES", AutomapTracker.AreaName(49, null, Place));
        Assert.Equal("AREA 50 LEVEL 4", AutomapTracker.AreaName(50004, null, Place));
    }

    [CokFact]
    public void Champions_areas_are_named()
    {
        var (dir, _) = TestImportCache.Import("cok-module", CokData.Dir!, importer: (g, o) => CokImporter.Import(g, o));
        Check(dir, new CokGameDirectory(CokData.Dir!).EclFiles().SelectMany(f => f.File.Entries.Select(e => (int)e.Id)), CokAreaNames.Scripts, CokAreaNames.Unnamed);
        var module = GameModule.OpenContent(dir);
        Assert.Equal("THROTL CATACOMBS", module.MapPlace(34));
        Assert.Equal("NERAKA", module.MapPlace(64)); // the demo loads it too, without a name
        Assert.Null(module.MapPlace(32)); // Throtl and its temple share the map
        Assert.Null(module.MapPlace(200));
    }

    [DkkFact]
    public void Death_knights_areas_are_named()
    {
        var (dir, _) = TestImportCache.Import("dkk-module", DkkData.Dir!, importer: (g, o) => DkkImporter.Import(g, o));
        Check(dir, DkkData.Open().EclFiles().SelectMany(f => f.File.Entries.Select(e => (int)e.Id)), DkkAreaNames.Scripts, DkkAreaNames.Unnamed);
        var module = GameModule.OpenContent(dir);
        Assert.Equal("KALAMAN", module.MapPlace(32));
        Assert.Equal("DARGAARD KEEP MAP 97", module.MapPlace(97));
        Assert.Null(module.MapPlace(80)); // Cerberus and Dulcimer share the map
        Assert.Null(module.MapPlace(83)); // four places
    }

    [DqkFact]
    public void Dark_queens_areas_are_named()
    {
        var (dir, _) = TestImportCache.Import("dqk-module", DqkData.Dir!, importer: (g, o) => DqkImporter.Import(g, o));
        Check(dir, DqkData.Open().Library("ECL.GLB")!.Ids, DqkAreaNames.Scripts, DqkAreaNames.Unnamed);
        var module = GameModule.OpenContent(dir);
        Assert.Equal("HIZDEN", module.MapPlace(18));
        Assert.Null(module.MapPlace(4));
    }
}
