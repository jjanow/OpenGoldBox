using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Por;

namespace GoldBox.Core.Tests;

/// <summary>Game detection (docs/multi-game.md "Build order" 1): each folder named by its files, the importers refusing another game's.</summary>
public sealed class GameDetectorTests : IDisposable
{
    private readonly string _root = GoldBox.Core.Tests.Support.TestTemp.Track(Path.Combine(Path.GetTempPath(), "goldbox-tests", "detect-" + Guid.NewGuid().ToString("N")));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private string Folder(string name, params string[] files)
    {
        var d = Path.Combine(_root, name);
        Directory.CreateDirectory(d);
        foreach (var f in files)
            File.WriteAllBytes(Path.Combine(d, f), f == "START.EXE" ? "x curse.cfg y"u8.ToArray() : [0]);
        return d;
    }

    [Fact]
    public void Synthetic_folders_are_named_by_their_files()
    {
        Assert.Null(GameDetector.Detect(Folder("none", "START.EXE.BAK")).Game);
        Assert.Null(GameDetector.Detect(Folder("bare", "ECL1.DAX")).Game); // scripts, but no game's sign
        Assert.Equal(GameProfiles.Por, GameDetector.Detect(Folder("por", "ECL1.DAX", "icon.dax")).Game);
        Assert.Equal(GameProfiles.Cotab, GameDetector.Detect(Folder("cotab", "ECL1.DAX", "TILES.DAX")).Game);
        Assert.Equal(GameProfiles.Cotab, GameDetector.Detect(Folder("cotabexe", "ECL1.DAX", "START.EXE")).Game);
        Assert.Equal(GameProfiles.Sotsb, GameDetector.Detect(Folder("sotsb", "ECL1.DAX", "SOUND.DAX")).Game);
        Assert.Equal(GameProfiles.Pod, GameDetector.Detect(Folder("pod", "ECL1.DAX", "INTRO.BMA", "VACE.EXE")).Game);
        var mixed = GameDetector.Detect(Folder("mixed", "ECL1.DAX", "ICON.DAX", "TILES.DAX"));
        Assert.Null(mixed.Game);
        Assert.Contains("mixes", mixed.Reason);
        Assert.Null(GameDetector.Detect(Path.Combine(_root, "missing")).Game);
    }

    [Fact]
    public void A_folder_whose_program_names_krynn_cfg_is_cok_despite_curse_and_blades_markers()
    {
        // CoK's folder holds TILES.DAX (Curse's sign) and SOUND.DAX (SotSB's): START.EXE naming KRYNN.CFG decides.
        var d = Folder("cok", "ECL1.DAX", "TILES.DAX", "SOUND.DAX");
        File.WriteAllBytes(Path.Combine(d, "START.EXE"), "x krynn.cfg y"u8.ToArray());
        var r = GameDetector.Detect(d);
        Assert.Same(GameProfiles.Cok, r.Game);
        Assert.Null(r.Release); // not a known START.EXE
        Assert.True(r.Game!.Importable); // playable since s227
        Assert.Same(GameProfiles.Cok, GameProfiles.ById("cok"));
    }

    [Fact]
    public void A_folder_whose_program_names_dkk_cfg_is_death_knights()
    {
        var d = Folder("dkk", "ECL1.DAX", "TILES.DAX", "SOUND.DAX");
        File.WriteAllBytes(Path.Combine(d, "START.EXE"), "x dkk.cfg y"u8.ToArray());
        var r = GameDetector.Detect(d);
        Assert.Same(GameProfiles.Dkk, r.Game);
        Assert.Null(r.Release); // not a known START.EXE
        Assert.Same(GameProfiles.Dkk, GameProfiles.ById("dkk"));
    }

    [DkkFact]
    public void The_death_knights_folder_is_named()
    {
        var r = GameDetector.Detect(DkkData.Dir!);
        Assert.Same(GameProfiles.Dkk, r.Game);
        Assert.NotNull(r.Release);
    }

    [Fact]
    public void A_module_without_game_is_pors()
    {
        Assert.Equal(GameProfiles.Por, GameProfiles.ById(null));
        Assert.Equal(GameProfiles.Cotab, GameProfiles.ById("cotab"));
        Assert.Null(GameProfiles.ById("frua"));
    }

    [PodFact]
    public void The_pod_folder_is_pod_v110_by_its_game_exe()
    {
        var d = GameDetector.Detect(PodData.Dir!);
        Assert.Equal(GameProfiles.Pod, d.Game);
        Assert.Equal("1.10", d.Release);
        Assert.True(d.Game!.Importable); // playable since s185
        Assert.Same(EclProfiles.Pod110, d.Game.VmProfile);
    }

    [PorFact]
    public void The_por_folder_is_por_v13()
    {
        var d = GameDetector.Detect(PorData.Dir!);
        Assert.Equal(GameProfiles.Por, d.Game);
        Assert.Equal("1.3", d.Release);
    }

    [CotabFact]
    public void The_curse_folder_is_curse_v13_and_por_import_refuses_it()
    {
        var d = GameDetector.Detect(CotabData.Dir!);
        Assert.Equal(GameProfiles.Cotab, d.Game);
        Assert.Equal("1.3", d.Release);
        var e = Assert.Throws<WrongGameFolderException>(() => PorImporter.Import(CotabData.Dir!, Path.Combine(_root, "out")));
        Assert.Contains("goldbox-import cotab", e.Message);
        Assert.False(Directory.Exists(Path.Combine(_root, "out"))); // refused before anything is written
    }

    [SotsbFact]
    public void The_silver_blades_folder_is_named_and_refused()
    {
        var d = GameDetector.Detect(SotsbData.Dir!);
        Assert.Equal(GameProfiles.Sotsb, d.Game);
        var e = Assert.Throws<WrongGameFolderException>(() => PorImporter.Import(SotsbData.Dir!, Path.Combine(_root, "out")));
        Assert.Contains("goldbox-import sotsb", e.Message);
    }
}
