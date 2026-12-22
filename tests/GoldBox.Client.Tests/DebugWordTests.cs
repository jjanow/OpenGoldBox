using GoldBox.Client.Screens;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Client.Tests;

/// <summary>The fight's Alt-X on each game as the Client opens it (an imported module): the word it takes is the program's
/// own, found by <see cref="ExploreScreen.SecondAltXWord"/> (s233: Curse's and SotSB's were never looked up).</summary>
public sealed class DebugWordTests
{
    [CotabFact]
    public void Curse() => Takes("cotab-module", CotabData.Dir!, (g, o) => CotabImporter.Import(g, o), "Wooden"); // DS:24EE

    [SotsbFact]
    public void Sotsb() => Takes("sotsb-module", SotsbData.Dir!, (g, o) => SotsbImporter.Import(g, o), "Gem"); // DS:190F

    [PodFact]
    public void Pod() => Takes("pod-module", PodData.Dir!, (g, o) => PodImporter.Import(g, o), "Helm"); // tpov_00a1 CS:3D65

    [CokFact]
    public void Cok() => Takes("cok-module", CokData.Dir!, (g, o) => CokImporter.Import(g, o), "Helm"); // DS:16ED

    [DkkFact]
    public void Dkk() => Takes("dkk-module", DkkData.Dir!, (g, o) => DkkImporter.Import(g, o), "Helm"); // DS:3B47

    private static void Takes(string name, string dir, Func<string, string, PorImportReport> import, string word)
    {
        var content = GameModule.OpenContent(TestImportCache.Import(name, dir, importer: import).Dir);
        string? second = ExploreScreen.SecondAltXWord(content);
        Assert.Equal(word, second);
        Assert.True(ExploreScreen.AltXAllowed(content.Program(), "X " + word, second));
        Assert.False(ExploreScreen.AltXAllowed(content.Program(), word, second));
        Assert.False(ExploreScreen.AltXAllowed(content.Program(), "X " + word.ToUpperInvariant(), second));
        Assert.False(ExploreScreen.AltXAllowed(content.Program(), null, second));
    }
}
