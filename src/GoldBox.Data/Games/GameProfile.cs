using GoldBox.Core.Ecl.Profiles;

namespace GoldBox.Data.Games;

/// <summary>
/// What differs between the Gold Box programs, per game (docs/multi-game.md "The plan" 1): the id a module's
/// <c>game</c> names, how a DOS folder is recognised, the VM and rules profiles, the creature record and save sizes, the
/// disks and the start-up rule. One instance per game in <see cref="GameProfiles"/>.
/// </summary>
public sealed record GameProfile
{
    /// <summary>The module's <c>game</c> and <c>source.game</c> (docs/module-format.md §4): <c>por</c>, <c>cotab</c>, …</summary>
    public required string Id { get; init; }

    public required string Title { get; init; }

    /// <summary>The ECL VM profile the game's scripts run under (<see cref="EclProfiles"/>).</summary>
    public required string Vm { get; init; }

    /// <summary>The rules profile the module names (docs/module-format.md §5.2); null while none is defined.</summary>
    public string? Rules { get; init; }

    /// <summary>The highest disk digit of the game's files (<c>ECL1..n</c>, <c>GEO1..n</c>, …).</summary>
    public required int Disks { get; init; }

    /// <summary>
    /// The configuration file the program names (START.EXE's text, e.g. <c>POOL.CFG</c>): the strongest detection
    /// sign, since every release's start-up reads it.
    /// </summary>
    public required string ConfigFile { get; init; }

    /// <summary>Files only this game's folder has (any one of them names the game; detection sign).</summary>
    public required IReadOnlyList<string> MarkerFiles { get; init; }

    /// <summary>The creature record (party member and monster) in bytes.</summary>
    public required int RecordSize { get; init; }

    /// <summary>The size of the save file (<c>SAVGAMx.DAT</c>; PoD's <c>SAVGAMx.PTY</c>).</summary>
    public required int SaveSize { get; init; }

    /// <summary>The script a new game starts with and its disk (null where the program's start-up picks it itself).</summary>
    public (int Script, int Disk)? NewGameStart { get; init; }

    /// <summary>The program file whose hash names the release (START.EXE; PoD has none and uses GAME.EXE).</summary>
    public string ReleaseFile { get; init; } = "START.EXE";

    /// <summary><see cref="ReleaseFile"/>'s SHA-256 per known release (recorded as the module's <c>source.release</c>; never a gate).</summary>
    public IReadOnlyDictionary<string, string> KnownReleases { get; init; } = new Dictionary<string, string>();

    /// <summary>True when <c>goldbox-import</c> can turn a folder of this game into a module.</summary>
    public required bool Importable { get; init; }

    /// <summary>Curse's program (Curse, Gateway): its kits, records and flows, the game's own differences aside.</summary>
    public bool CurseProgram => RecordSize == 0x1A6;

    /// <summary>The VM profile itself.</summary>
    public EclProfile VmProfile => EclProfiles.ForVm(Vm) ?? throw new InvalidOperationException($"no VM profile {Vm}");
}

/// <summary>The games the engine knows (docs/multi-game.md).</summary>
public static class GameProfiles
{
    /// <summary>Pool of Radiance (DOS v1.3; docs/re/*).</summary>
    public static GameProfile Por { get; } = new()
    {
        Id = "por",
        Title = "Pool of Radiance",
        Vm = EclProfiles.Por13.Name,
        Rules = "por-1.3",
        Disks = 8,
        ConfigFile = "POOL.CFG",
        // PoR-only art (docs/re/survey-cotab.md §8.11: Curse has none of them) and the configuration file.
        MarkerFiles = ["ICON.DAX", "BACPAC.DAX", "SQRPACI.DAX", "FINAL5.DAX", "POOL.CFG"],
        RecordSize = 0x11D,
        SaveSize = 13137,
        KnownReleases = new Dictionary<string, string>
        {
            ["d825df2b174675c9088ba1489488bdeebe66ad2a22943f17d3a198e60b6a07bd"] = "1.3",
        },
        Importable = true,
    };

    /// <summary>Curse of the Azure Bonds (DOS v1.3; docs/re/survey-cotab.md, cotab-ecl.md).</summary>
    public static GameProfile Cotab { get; } = new()
    {
        Id = "cotab",
        Title = "Curse of the Azure Bonds",
        Vm = EclProfiles.Cotab13Name,
        Rules = "cotab-1.3", // the tables located so far (PorRulesProfiles.Cotab13; re/cotab-program-tables.md)
        Disks = 6,
        ConfigFile = "CURSE.CFG",
        // TILES (the protection glyphs) is optional to the program, so the config file counts as well.
        MarkerFiles = ["TILES.DAX", "CURSE.CFG"],
        RecordSize = 0x1A6,
        SaveSize = 13149,
        NewGameStart = (1, 2), // area loop OVR 0x4061: $4BF2 = 0 → script 1 (disk 2); survey-cotab.md §1
        KnownReleases = new Dictionary<string, string>
        {
            ["42fcefd6785679568b00bc1fb5b1d81ac2773416be4a35e0363920ddf6b78acd"] = "1.3",
        },
        Importable = true,
    };

    /// <summary>
    /// Gateway to the Savage Frontier (DOS v1.2; docs/re/survey-gtsf.md): Curse's program, records and rules tables with 32-colour pictures, a vault
    /// and difficulty levels. The program is GAME.EXE (no START.EXE). v1.00 plays by v1.2's rules with its own words, scripts and monsters
    /// (<see cref="Gtsf.GtsfRelease"/>).
    /// </summary>
    public static GameProfile Gtsf { get; } = new()
    {
        Id = "gtsf",
        Title = "Gateway to the Savage Frontier",
        Vm = EclProfiles.Gtsf12Name,
        Rules = "gtsf-1.2",
        Disks = 6,                 // ECL2-6, GEO2-6; no digit 1 (survey-gtsf.md section 1)
        ConfigFile = "GAME.CFG",   // START1.EXE writes it
        MarkerFiles = ["START1.EXE", "TANSLTL.EXE"],
        RecordSize = 0x1A6,
        SaveSize = 13149,          // Curse's file (docs/re/gtsf-save.md)
        ReleaseFile = "GAME.EXE",
        NewGameStart = (1, 2),
        KnownReleases = new Dictionary<string, string>
        {
            ["97fdc658a0939a24c63fb0c5786625e3c26924a3550068c70859fcd790470c08"] = "1.2",
            ["3d8cc7c48c961975937162822a377ffe27236ec3745bd8d032ae768bba9e6393"] = "1.0",
        },
        Importable = true, // since s244 (step 7)
    };

    /// <summary>Secret of the Silver Blades (DOS v1.3; docs/re/survey-sotsb.md): importable (<see cref="Module.Sotsb.SotsbImporter"/>); its rules id is not set yet.</summary>
    public static GameProfile Sotsb { get; } = new()
    {
        Id = "sotsb",
        Title = "Secret of the Silver Blades",
        Vm = EclProfiles.Sotsb13.Name,
        Rules = "sotsb-1.3", // the tables located so far (PorRulesProfiles.Sotsb13; re/sotsb-program-tables.md)
        Disks = 3,
        ConfigFile = "BLADES.CFG",
        MarkerFiles = ["SOUND.DAX", "BLADES.CFG"],
        RecordSize = 0x1B7,
        SaveSize = 5469, // survey-sotsb.md §6 (no script bytes)
        NewGameStart = (17, 2), // area loop tpov_0050:3db9: $4BF2 = 0 → script 17 on disk 2 (sotsb-party.md §4)
        KnownReleases = new Dictionary<string, string>
        {
            ["b6c08c3b0a6e0a6ebac76406f2d9abba7d7a3c8d62d4b0ac121778b9c9136036"] = "1.3",
        },
        Importable = true,
    };

    /// <summary>
    /// Pools of Darkness (DOS v1.10; docs/re/survey-pod.md): detected; <c>goldbox-import pod</c> writes the whole module
    /// (<see cref="Module.Pod.PodImporter"/>: records, VGA art, rules, texts, sound data, the shipped save) and its
    /// scripts run in the headless VM (<c>ecl-pod-1.10</c>). Importable since s185 (step 3 G6 Playable): the Client hosts
    /// it (<c>PodModule</c>) and its library lists it.
    /// </summary>
    public static GameProfile Pod { get; } = new()
    {
        Id = "pod",
        Title = "Pools of Darkness",
        Vm = EclProfiles.Pod110Name,
        Disks = 1,                 // one file per kind, digit fixed (ECL1, GEO1, WALLDEF1; survey section 1)
        ConfigFile = "POOL4.CFG",  // STARTUP.EXE writes it; an unpacked folder has none until setup runs
        // What PoD ships and Treasures of the Savage Frontier (the same engine generation) does not: the VACE intro and
        // ending, the loose music files, the setup's config.
        MarkerFiles = ["INTRO.BMA", "FINAL.BMA", "VACE.EXE", "P1.SMS", "POOL4.CFG"],
        RecordSize = 0x1FE,
        SaveSize = 1364,           // SAVGAMx.PTY: the global area, position, modes, party file names (survey section 5)
        ReleaseFile = "GAME.EXE",  // no START.EXE: START.BAT runs STARTUP, SND.COM, CONTROL
        KnownReleases = new Dictionary<string, string>
        {
            ["35ad635e558852925b7028a921aacafc2df8e84be24a8a1136c6267471948d69"] = "1.10",
        },
        Importable = true,
    };

    /// <summary>
    /// Champions of Krynn (DOS v1.2; docs/re/survey-cok.md): detected; <c>goldbox-import cok</c> writes its module
    /// (<see cref="Module.Cok.CokImporter"/>), whose scripts run under <c>ecl-cok-1.2</c>. Importable since s227 (step 4 G6
    /// Playable): the Client hosts it. Its folder also holds TILES.DAX and SOUND.DAX (Curse's and SotSB's marker files): START.EXE naming
    /// KRYNN.CFG decides (<see cref="GameDetector"/>).
    /// </summary>
    public static GameProfile Cok { get; } = new()
    {
        Id = "cok",
        Title = "Champions of Krynn",
        Vm = EclProfiles.Cok12Name,
        Rules = "cok-1.2",         // the tables located so far (PorRulesProfiles.Cok12; re/cok-program-tables.md)
        Disks = 3,                 // ECL1–3, GEO1–3 … (survey-cok.md section 1)
        ConfigFile = "KRYNN.CFG",  // START.EXE's text; an unconfigured folder has none until setup runs
        MarkerFiles = ["KRYNN.CFG"],
        RecordSize = 0x199,        // CHRDATAn.SAV (docs/re/cok-records.md)
        SaveSize = 5469,           // SAVGAMA.DAT as shipped (survey-cok.md)
        KnownReleases = new Dictionary<string, string>
        {
            ["e087c20258cc87a06fb9db62a3898896b47c0b94796f748f72eb8986919ee384"] = "1.2",
            // v1.1: the same data files, an older program (survey-cok.md "Versions"); named only, the rules are v1.2's.
            ["b709319b9d4fc3c82153cc5864f606e8944bf670eb3415cc757bdd36fa0aaca9"] = "1.1",
        },
        Importable = true,
    };

    /// <summary>
    /// Death Knights of Krynn (DOS v1.10; docs/re/survey-dkk.md): Champions' rules and program on Pools of Darkness' storage
    /// (the character record split in two, byte-wide script cells, 256-tile wall sets). Importable since s232 (step 5): the Client hosts it.
    /// v1.0 has the same data files and an older program; it is named only.
    /// </summary>
    public static GameProfile Dkk { get; } = new()
    {
        Id = "dkk",
        Title = "Death Knights of Krynn",
        Vm = EclProfiles.Dkk110Name,
        Rules = "dkk-1.10",
        Disks = 3,                 // ECL1-3, GEO1-3 (survey-dkk.md section 1)
        ConfigFile = "DKK.CFG",      // START.EXE's text
        MarkerFiles = ["DKK.CFG"],
        RecordSize = 0x1B4,        // .GAM 216 + .WIZ 220, joined (CreatureLayout.Dkk)
        SaveSize = 2913,           // SAVGAMA.PTY (survey-dkk.md section 6)
        KnownReleases = new Dictionary<string, string>
        {
            ["5426c2098b92eb0712e8a238a07fa3923fbb494a2667f3a16eb3be25c1f3a458"] = "1.10",
        },
        Importable = true,
    };

    /// <summary>
    /// The Dark Queen of Krynn (DOS v1.1; docs/re/survey-dqk.md): no DAX files, one HLIB library per kind in <c>DISK1</c>-<c>DISK3</c>
    /// below the program (<see cref="Dqk.DqkFiles"/>). <c>goldbox-import dqk</c> writes the content part
    /// (<see cref="Module.Dqk.DqkImporter"/>). Playable since s239 (step 6).
    /// v1.0 and the German release play by the same rules with their own words (<see cref="Dqk.DqkRelease"/>).
    /// </summary>
    public static GameProfile Dqk { get; } = new()
    {
        Id = "dqk",
        Title = "The Dark Queen of Krynn",
        Rules = Module.Dqk.DqkProgramImport.Profile,
        Vm = EclProfiles.Dqk11Name,
        Disks = 1,                 // one library per kind
        ConfigFile = "DQK.CFG",    // DISK1; INSTALL writes it
        MarkerFiles = [Data.Dqk.DqkFiles.Program],
        RecordSize = 0x19E,
        SaveSize = Data.Dqk.DqkSave.Size,
        ReleaseFile = Data.Dqk.DqkFiles.Program,
        KnownReleases = new Dictionary<string, string>
        {
            ["3b41fb06a045568b0c35098a104499d489d8a5c0ef0dd48a039387ba2393ba58"] = "1.1",
            ["b39d85ea51475e8b94b19556871bc124b50f91fe71b0590772eb03fe886408d6"] = "1.0",
            ["0ed3f1f446d28fdaf52d0f4f99ace0b0c45711c0d535135c8897fffe9594fe63"] = "1.0-de",
        },
        Importable = true,
    };

    public static IReadOnlyList<GameProfile> All { get; } = [Por, Cotab, Sotsb, Pod, Cok, Dkk, Dqk, Gtsf];

    /// <summary>The profile with this id, or null; a module without <c>game</c> is PoR's (written before s84).</summary>
    public static GameProfile? ById(string? id) =>
        id is null ? Por : All.FirstOrDefault(g => string.Equals(g.Id, id, StringComparison.Ordinal));
}
