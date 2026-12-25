using GoldBox.Data.Module;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

const string usage = """
    usage: goldbox-import por GAMEDIR OUTDIR [--amiga AMIGADIR] [--no-verify]
           goldbox-import cotab GAMEDIR OUTDIR [--amiga AMIGADIR] [--no-verify]
           goldbox-import sotsb GAMEDIR OUTDIR [--amiga AMIGADIR] [--no-verify]
           goldbox-import pod GAMEDIR OUTDIR [--amiga AMIGADIR] [--no-verify]
           goldbox-import cok GAMEDIR OUTDIR [--amiga AMIGADIR] [--no-verify]
           goldbox-import dkk GAMEDIR OUTDIR [--amiga AMIGADIR] [--no-verify]
           goldbox-import dqk GAMEDIR OUTDIR [--no-verify]
           goldbox-import gtsf GAMEDIR OUTDIR [--amiga AMIGADIR] [--no-verify]
           goldbox-import detect GAMEDIR   (names the Gold Box game a folder holds)
           goldbox-import schemas DIR   (writes the module JSON schemas, src/GoldBox.Data/Module/Schemas/)
           goldbox-import save-export SAVE.json OUTDIR [SLOT]   (engine save → SAVGAMx.DAT + CHRDATxn.*, slot A..J; any of the eight games)
           goldbox-import save-import SAVGAMx.DAT MODULEDIR OUT.json   (original save + its CHRDAT files → engine save; any of the eight games, by size and MODULEDIR)
      por    Pool of Radiance (DOS): GAMEDIR is the player's game folder (ECL1.DAX …); OUTDIR must not exist or be
             empty. Writes the module (docs/module-format.md), then checks that every imported block rebuilds
             byte for byte from the module (skipped with --no-verify). AMIGADIR holds the unpacked Amiga v1.0
             disks ('program' from disk A, the .dax files from disk B): their art is added as the Amiga overlay.
      cotab  Curse of the Azure Bonds (DOS), first part: scripts, maps, areas, monsters, item / effect / treasure
             lists, the DOS art and the shipped save (no item table or program tables yet; the report's notes name them).
             AMIGADIR holds the unpacked Amiga v1.0 disks ('Curse' and DISKA's SOUNDS.GLB / CURSE.SLB): their sound
             is added (audio/amiga/cotab-sound.json).
      sotsb  Secret of the Silver Blades (DOS), core part: scripts, maps, areas, monsters, item / effect / treasure
             lists, the DOS art and the item table (no engine save, program tables or sound yet; the notes say so).
             AMIGADIR holds the unpacked Amiga v1.0 disks (DISK1, DISK2): their art is added as the Amiga overlay.
      pod    Pools of Darkness (DOS v1.10), records part: scripts, maps, areas, monsters, item / effect lists, the
             item templates (ITEM0), the item table, the VGA art, the program's tables and texts and the sound
             data (raw blocks). Playable. AMIGADIR holds the unpacked Amiga
             v1.0 disks (DISK1, Disk2, Disk3): their art is added as the Amiga overlay (docs/re/pod-amiga-art.md).
      cok    Champions of Krynn (DOS v1.2, v1.1 read too): scripts, maps, areas, monsters, item /
             effect / treasure lists, the item table, the DOS art, the shipped save, the program's tables and
             the sound data. Playable.
             AMIGADIR holds the unpacked Amiga v1.0 disks (Disk One, Two, Three): their art is added as the
             Amiga overlay (docs/re/cok-amiga-art.md) and their sound (audio/amiga/cok-sound.json).
      dkk    Death Knights of Krynn (DOS v1.10): scripts, maps, areas, monsters, item / effect lists, the item
             templates (ITEM0), the item table, the DOS art, the shipped save with its vault, the program's tables and
             texts and the sound data. Playable. AMIGADIR holds the unpacked Amiga v1.0 disks: their art and sound
             are added (docs/re/dkk-amiga-art.md).
      dqk    The Dark Queen of Krynn (DOS v1.1, v1.0 and German read too): scripts, maps, areas, monsters with their items and
             effects, the item templates and types, INV's names, the art, the shipped save, the program's tables
             and texts and the sound data. Playable.
      gtsf   Gateway to the Savage Frontier (DOS v1.2): scripts, maps, areas, monsters, item / effect / treasure
             lists, the item table, the VGA art, the program's tables and texts and the sound data. Playable.
             AMIGADIR holds the unpacked Amiga v1.0 disks: their art and sound are added (docs/re/gtsf-art.md).
             Each importer refuses another game's folder and names it.
    """;

if (args is ["save-export", var saveJson, var exportDir, ..] && args.Length <= 4)
{
    // Engine save → the original SAVGAMx.DAT and CHRDATxn.* files (for the DOS game). Existing files are not overwritten.
    char? letter = args.Length == 4 && args[3].Length == 1 ? char.ToUpperInvariant(args[3][0]) : null;
    if (args.Length == 4 && letter is not (>= 'A' and <= 'J'))
    {
        Console.Error.WriteLine(usage);
        return 2;
    }
    try
    {
        var engineSave = PorEngineSave.Read(saveJson);
        var plan = EngineSaveExport.Plan(engineSave, exportDir, letter);
        if (plan.Existing.FirstOrDefault() is { } there)
            throw new IOException($"{there} exists; export into an empty folder");
        var written = EngineSaveExport.Write(plan, false);
        Console.WriteLine($"{written.Count} files written to {Path.GetFullPath(exportDir)}: {string.Join(", ", written)}");
        foreach (var cut in plan.Cuts)
            Console.WriteLine(cut); // HP above 255 written as 255 (wide HP; the DOS files hold one byte)
        return 0;
    }
    catch (Exception e) when (e is IOException or FormatException or System.Text.Json.JsonException or UnauthorizedAccessException)
    {
        Console.Error.WriteLine($"export failed: {e.Message}");
        return 1;
    }
}
if (args is ["save-import", var savgam, var moduleDir, var outJson])
{
    // Original SAVGAMx.DAT (+ the CHRDAT files next to it) → engine save for a module.
    try
    {
        var bytes = File.ReadAllBytes(savgam);
        if (bytes.Length == GoldBox.Data.Module.Pod.PodSaveGame.Size)
        {
            // A PoD SAVGAMx.PTY (+ CHRDAT and VAULT files beside it): the module is opened as content (PoD does not play yet).
            var podModule = GameModule.OpenContent(moduleDir);
            if (podModule.VmProfile != GoldBox.Core.Ecl.Profiles.EclProfiles.Pod110)
                throw new FormatException($"{savgam} is a PoD save; the module runs {podModule.VmProfile.Name}");
            var podSave = GoldBox.Data.Module.Pod.PodEngineSave.FromFolders(bytes, savgam, PorEngineSave.Identity(podModule.Modules),
                Path.GetDirectoryName(Path.GetFullPath(savgam))!);
            if (File.Exists(outJson))
                throw new IOException($"{outJson} exists");
            PorEngineSave.Write(outJson, podSave);
            Console.WriteLine($"engine save written to {Path.GetFullPath(outJson)} ({podSave.Party?.Count ?? 0} members; script {podSave.Script.Key.Id})");
            return 0;
        }
        if (bytes.Length == GoldBox.Data.Module.Dkk.DkkSaveGame.Size)
        {
            // Death Knights' SAVGAMx.PTY (+ CHRDAT and VAULT files beside it), opened as content like PoD's.
            var dkkModule = GameModule.OpenContent(moduleDir);
            if (dkkModule.VmProfile != GoldBox.Core.Ecl.Profiles.EclProfiles.Dkk110)
                throw new FormatException($"{savgam} is a Death Knights save; the module runs {dkkModule.VmProfile.Name}");
            var dkkSave = GoldBox.Data.Module.Dkk.DkkEngineSave.FromFolders(bytes, savgam, PorEngineSave.Identity(dkkModule.Modules),
                Path.GetDirectoryName(Path.GetFullPath(savgam))!);
            if (File.Exists(outJson))
                throw new IOException($"{outJson} exists");
            PorEngineSave.Write(outJson, dkkSave);
            Console.WriteLine($"engine save written to {Path.GetFullPath(outJson)} ({dkkSave.Party?.Count ?? 0} members; script {dkkSave.Script.Key.Id})");
            return 0;
        }
        if (bytes.Length == GoldBox.Data.Module.Sotsb.SotsbSaveGame.Size)
        {
            // Silver Blades' and Champions' SAVGAMx.DAT have one size and one layout: the module names the game.
            var krynnOrBlades = GameModule.OpenContent(moduleDir);
            var identity = PorEngineSave.Identity(krynnOrBlades.Modules);
            var beside = Path.GetDirectoryName(Path.GetFullPath(savgam))!;
            var blades = krynnOrBlades.VmProfile == GoldBox.Core.Ecl.Profiles.EclProfiles.Sotsb13
                ? GoldBox.Data.Module.Sotsb.SotsbEngineSave.FromFolders(bytes, savgam, identity, beside)
                : krynnOrBlades.VmProfile == GoldBox.Core.Ecl.Profiles.EclProfiles.Cok12
                ? GoldBox.Data.Module.Cok.CokEngineSave.FromFolders(bytes, savgam, identity, beside)
                : throw new FormatException($"{savgam} is a Silver Blades or Champions of Krynn save; the module runs {krynnOrBlades.VmProfile.Name}");
            // the records differ: a save beside the wrong game's module stops here
            int size = blades.Vm == GoldBox.Core.Ecl.Profiles.EclProfiles.Cok12Name
                ? GoldBox.Data.Module.Cok.CokSaveGame.RecordFileSize : GoldBox.Data.Module.Sotsb.SotsbSaveGame.RecordFileSize;
            if (blades.Party?.Any(m => m.Raw.Length != size) == true)
                throw new FormatException($"{savgam}'s members are not {size}-byte records: it is the other game's save");
            if (File.Exists(outJson))
                throw new IOException($"{outJson} exists");
            PorEngineSave.Write(outJson, blades);
            Console.WriteLine($"engine save written to {Path.GetFullPath(outJson)} ({blades.Party?.Count ?? 0} members; script {blades.Script.Key.Id})");
            return 0;
        }
        if (Path.GetExtension(savgam).Equals(".QSV", StringComparison.OrdinalIgnoreCase))
        {
            // The Dark Queen's SAVGAMx.QSV holds the party too (the vault is a file of its own, left out here)
            var dqkModule = GameModule.OpenContent(moduleDir);
            if (dqkModule.VmProfile != GoldBox.Core.Ecl.Profiles.EclProfiles.Dqk11)
                throw new FormatException($"{savgam} is a Dark Queen of Krynn save; the module runs {dqkModule.VmProfile.Name}");
            var dqkSave = GoldBox.Data.Module.Dqk.DqkEngineSave.FromOriginal(bytes, null, PorEngineSave.Identity(dqkModule.Modules));
            if (File.Exists(outJson))
                throw new IOException($"{outJson} exists");
            PorEngineSave.Write(outJson, dqkSave);
            Console.WriteLine($"engine save written to {Path.GetFullPath(outJson)} ({dqkSave.Party?.Count ?? 0} members; script {dqkSave.Script.Key.Id})");
            return 0;
        }
        bool cotabSave = bytes.Length == GoldBox.Data.Module.Cotab.CotabSaveGame.Size;
        // Opened as content: a Curse save goes into whichever module the caller names, checked by profile below.
        var target = cotabSave ? GameModule.OpenContent(moduleDir) : GameModule.Open(moduleDir);
        if (cotabSave && !GoldBox.Core.Ecl.Profiles.EclProfiles.IsCurse(target.VmProfile))
            throw new FormatException($"{savgam} is a Curse or Gateway save; the module runs {target.VmProfile.Name}");
        var folder = Path.GetDirectoryName(Path.GetFullPath(savgam))!;
        var save = cotabSave
            ? GoldBox.Data.Module.Cotab.CotabEngineSave.FromFolders(target.VmProfile, bytes, savgam, PorEngineSave.Identity(target.Modules), target.LoadBlock, folder)
            : PorEngineSave.FromFolders(bytes, savgam, PorEngineSave.Identity(target.Modules), target.LoadBlock, folder);
        if (File.Exists(outJson))
            throw new IOException($"{outJson} exists");
        PorEngineSave.Write(outJson, save);
        Console.WriteLine($"engine save written to {Path.GetFullPath(outJson)} ({save.Party?.Count ?? 0} members; " +
                          $"script {save.Script.Key.Id} {save.Script.MatchesModule switch { false => "differs from the module's", true => "matches the module's", null => "not compared" }})");
        return 0;
    }
    catch (Exception e) when (e is IOException or FormatException or System.Text.Json.JsonException or UnauthorizedAccessException)
    {
        Console.Error.WriteLine($"import failed: {e.Message}");
        return 1;
    }
}
if (args is ["detect", var detectDir])
{
    var d = GoldBox.Data.Games.GameDetector.Detect(detectDir);
    Console.WriteLine(d.Reason);
    return d.Game is null ? 1 : 0;
}
if (args.Length >= 3 && args[0] == "cotab")
{
    bool cotabVerify = true, cotabBad = false;
    string? cotabAmiga = null;
    for (int i = 3; i < args.Length && !cotabBad; i++)
    {
        if (args[i] == "--no-verify")
            cotabVerify = false;
        else if (args[i] == "--amiga" && i + 1 < args.Length)
            cotabAmiga = args[++i];
        else
            cotabBad = true;
    }
    if (cotabBad)
    {
        Console.Error.WriteLine(usage);
        return 2;
    }
    PorImportReport cotab;
    try
    {
        cotab = GoldBox.Data.Module.Cotab.CotabImporter.Import(args[1], args[2], cotabAmiga);
    }
    catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException or GoldBox.Data.Dax.DaxFormatException)
    {
        Console.Error.WriteLine($"import failed: {e.Message}");
        return 1;
    }
    PrintReport(cotab, args[2]);
    if (!cotabVerify)
        return 0;
    var cotabCheck = PorRoundTrip.Check(new GoldBox.Data.Games.CotabGameDirectory(args[1]), GameModule.OpenContent(args[2]));
    if (cotabAmiga is not null)
        cotabCheck.Add(GoldBox.Data.Module.Cotab.CotabAmigaArtImport.Check(cotabAmiga, GameModule.OpenContent(args[2])));
    return PrintRoundTrip(cotabCheck);
}

if (args.Length >= 3 && args[0] == "gtsf")
{
    bool gtsfVerify = true, gtsfBad = false;
    string? gtsfAmiga = null;
    for (int i = 3; i < args.Length && !gtsfBad; i++)
    {
        if (args[i] == "--no-verify")
            gtsfVerify = false;
        else if (args[i] == "--amiga" && i + 1 < args.Length)
            gtsfAmiga = args[++i];
        else
            gtsfBad = true;
    }
    if (gtsfBad)
    {
        Console.Error.WriteLine(usage);
        return 2;
    }
    PorImportReport gtsf;
    try
    {
        gtsf = GoldBox.Data.Module.Gtsf.GtsfImporter.Import(args[1], args[2], gtsfAmiga);
    }
    catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException or GoldBox.Data.Dax.DaxFormatException)
    {
        Console.Error.WriteLine($"import failed: {e.Message}");
        return 1;
    }
    PrintReport(gtsf, args[2]);
    if (!gtsfVerify)
        return 0;
    var gtsfCheck = PorRoundTrip.Check(new GoldBox.Data.Games.GtsfGameDirectory(args[1]), GameModule.OpenContent(args[2]));
    if (gtsfAmiga is not null)
        gtsfCheck.Add(GoldBox.Data.Module.Gtsf.GtsfAmigaArtImport.Check(gtsfAmiga, GameModule.OpenContent(args[2])));
    return PrintRoundTrip(gtsfCheck);
}
if (args.Length >= 3 && args[0] == "sotsb")
{
    bool sotsbVerify = true, sotsbBad = false;
    string? sotsbAmiga = null;
    for (int i = 3; i < args.Length && !sotsbBad; i++)
    {
        if (args[i] == "--no-verify")
            sotsbVerify = false;
        else if (args[i] == "--amiga" && i + 1 < args.Length)
            sotsbAmiga = args[++i];
        else
            sotsbBad = true;
    }
    if (sotsbBad)
    {
        Console.Error.WriteLine(usage);
        return 2;
    }
    PorImportReport sotsb;
    try
    {
        sotsb = GoldBox.Data.Module.Sotsb.SotsbImporter.Import(args[1], args[2], sotsbAmiga);
    }
    catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException or GoldBox.Data.Dax.DaxFormatException)
    {
        Console.Error.WriteLine($"import failed: {e.Message}");
        return 1;
    }
    PrintReport(sotsb, args[2]);
    if (!sotsbVerify)
        return 0;
    var sotsbCheck = PorRoundTrip.Check(new GoldBox.Data.Games.SotsbGameDirectory(args[1]), GameModule.OpenContent(args[2]));
    if (sotsbAmiga is not null)
        sotsbCheck.Add(GoldBox.Data.Module.Cotab.CotabAmigaArtImport.Check(sotsbAmiga, GameModule.OpenContent(args[2])));
    return PrintRoundTrip(sotsbCheck);
}
if (args.Length >= 3 && args[0] == "cok")
{
    bool cokVerify = true, cokBad = false;
    string? cokAmiga = null;
    for (int i = 3; i < args.Length && !cokBad; i++)
    {
        if (args[i] == "--no-verify")
            cokVerify = false;
        else if (args[i] == "--amiga" && i + 1 < args.Length)
            cokAmiga = args[++i];
        else
            cokBad = true;
    }
    if (cokBad)
    {
        Console.Error.WriteLine(usage);
        return 2;
    }
    PorImportReport cok;
    try
    {
        cok = GoldBox.Data.Module.Cok.CokImporter.Import(args[1], args[2], cokAmiga);
        if (cokAmiga is not null)
            Console.WriteLine($"  Amiga sound: {GoldBox.Data.Module.Cok.CokAmigaSoundImport.Import(cokAmiga, args[2])}");
    }
    catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException or GoldBox.Data.Dax.DaxFormatException)
    {
        Console.Error.WriteLine($"import failed: {e.Message}");
        return 1;
    }
    PrintReport(cok, args[2]);
    if (!cokVerify)
        return 0;
    var cokCheck = PorRoundTrip.Check(new GoldBox.Data.Games.CokGameDirectory(args[1]), GameModule.OpenContent(args[2]), art: false);
    if (cokAmiga is not null)
        cokCheck.Add(GoldBox.Data.Module.Cok.CokAmigaArtImport.Check(cokAmiga, GameModule.OpenContent(args[2])));
    return PrintRoundTrip(cokCheck);
}
if (args.Length >= 3 && args[0] == "dkk")
{
    bool dkkVerify = true;
    string? dkkAmiga = null;
    for (int i = 3; i < args.Length; i++)
    {
        if (args[i] == "--no-verify")
            dkkVerify = false;
        else if (args[i] == "--amiga" && i + 1 < args.Length)
            dkkAmiga = args[++i];
        else
        {
            Console.Error.WriteLine(usage);
            return 2;
        }
    }
    PorImportReport dkk;
    try
    {
        dkk = GoldBox.Data.Module.Dkk.DkkImporter.Import(args[1], args[2], dkkAmiga);
        if (dkkAmiga is not null)
            Console.WriteLine($"  Amiga sound: {GoldBox.Data.Module.Dkk.DkkAmigaSoundImport.Import(dkkAmiga, args[2])}");
    }
    catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException or GoldBox.Data.Dax.DaxFormatException)
    {
        Console.Error.WriteLine($"import failed: {e.Message}");
        return 1;
    }
    PrintReport(dkk, args[2]);
    if (!dkkVerify)
        return 0;
    var dkkCheck = PorRoundTrip.Check(new GoldBox.Data.Games.DkkGameDirectory(args[1]), GameModule.OpenContent(args[2]));
    if (dkkAmiga is not null)
        dkkCheck.Add(GoldBox.Data.Module.Dkk.DkkAmigaArtImport.Check(dkkAmiga, args[2]));
    return PrintRoundTrip(dkkCheck);
}
if (args.Length >= 3 && args[0] == "pod")
{
    bool podVerify = true;
    string? podAmiga = null;
    for (int i = 3; i < args.Length; i++)
    {
        if (args[i] == "--amiga" && i + 1 < args.Length)
        {
            podAmiga = args[++i];
            continue;
        }
        if (args[i] != "--no-verify")
        {
            Console.Error.WriteLine(usage);
            return 2;
        }
        podVerify = false;
    }
    PorImportReport pod;
    try
    {
        pod = GoldBox.Data.Module.Pod.PodImporter.Import(args[1], args[2]);
        if (podAmiga is not null)
        {
            var podArt = GoldBox.Data.Module.Pod.PodAmigaArtImport.Import(podAmiga, args[2]);
            Console.WriteLine($"  Amiga art: {podArt.Pictures} pictures; left to DOS: {(podArt.Skipped.Count == 0 ? "none" : string.Join("; ", podArt.Skipped))}");
            Console.WriteLine($"  Amiga sound: {GoldBox.Data.Module.Pod.PodAmigaSoundImport.Import(podAmiga, args[2])}");
        }
    }
    catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException or GoldBox.Data.Dax.DaxFormatException)
    {
        Console.Error.WriteLine($"import failed: {e.Message}");
        return 1;
    }
    PrintReport(pod, args[2]);
    if (!podVerify)
        return 0;
    // No art yet (PodArtImport, another part of the build): the round trip skips the art blocks.
    var podCheck = PorRoundTrip.Check(new GoldBox.Data.Games.PodGameDirectory(args[1]), GameModule.OpenContent(args[2]), art: false);
    if (podAmiga is not null)
        podCheck.Add(GoldBox.Data.Module.Pod.PodAmigaArtImport.Check(podAmiga, GameModule.OpenContent(args[2])));
    return PrintRoundTrip(podCheck);
}
if (args is ["dqk", _, _] or ["dqk", _, _, "--no-verify"])
{
    string dqkGame = args[1], dqkOut = args[2];
    try
    {
        PrintReport(GoldBox.Data.Module.Dqk.DqkImporter.Import(dqkGame, dqkOut), dqkOut);
        if (args.Length > 3)
            return 0;
        var (dqkFiles, dqkModule) = (new GoldBox.Data.Dqk.DqkFiles(dqkGame), GameModule.OpenContent(dqkOut));
        var dqkCheck = GoldBox.Data.Module.Dqk.DqkImporter.Check(dqkFiles, dqkModule);
        dqkCheck.Add(GoldBox.Data.Module.Dqk.DqkArtImport.Check(dqkFiles, dqkModule));
        return PrintRoundTrip(dqkCheck);
    }
    catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException or InvalidDataException)
    {
        Console.Error.WriteLine($"import failed: {e.Message}");
        return 1;
    }
}
if (args is ["schemas", var schemaDir])
{
    GoldBox.Data.Module.ModuleSchemas.WriteAll(schemaDir);
    Console.WriteLine($"schemas written to {Path.GetFullPath(schemaDir)}");
    return 0;
}
string? amigaDir = null;
bool verify = true, badArgs = args.Length < 3 || args[0] != "por";
for (int i = 3; i < args.Length && !badArgs; i++)
{
    if (args[i] == "--no-verify")
        verify = false;
    else if (args[i] == "--amiga" && i + 1 < args.Length)
        amigaDir = args[++i];
    else
        badArgs = true;
}
if (badArgs)
{
    Console.Error.WriteLine(usage);
    return 2;
}
string gameDir = args[1], outDir = args[2];

PorImportReport report;
try
{
    report = PorImporter.Import(gameDir, outDir, amigaDir);
}
catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException or GoldBox.Data.Dax.DaxFormatException)
{
    Console.Error.WriteLine($"import failed: {e.Message}");
    return 1;
}

PrintReport(report, outDir);

if (!verify)
    return 0;
var module = GameModule.Open(outDir);
var rt = PorRoundTrip.Check(new PorGameDirectory(gameDir), module);
if (amigaDir is not null)
    rt.Add(PorAmigaArt.Check(amigaDir, module));
return PrintRoundTrip(rt);

static void PrintReport(PorImportReport report, string outDir)
{
    Console.WriteLine($"module written to {Path.GetFullPath(outDir)}");
    Console.WriteLine($"  scripts {report.Scripts}, areas {report.Areas}, maps {report.Maps}, monsters {report.Monsters}, " +
                      $"item lists {report.ItemLists}, effect lists {report.EffectLists}, treasure lists {report.TreasureLists}, " +
                      $"item types {report.ItemTypes}");
    Console.WriteLine($"  art: {report.Pictures} pictures, {report.ArtData} data blocks; program texts {report.Texts}; rules tables {report.RulesTables}; saves {report.Saves} files read, {report.EngineSaves} engine saves" +
                      (report.Overland ? "; overland" : ""));
    if (report.Amiga is { } amiga)
        Console.WriteLine($"  Amiga overlay: {amiga.Pictures} pictures{(amiga.Sound ? ", music and effects" : "")}{(amiga.RuneFont ? ", rune font" : "")}; placeholders left out: {string.Join(", ", amiga.Skipped)}" +
                          (amiga.NotPictures.Count > 0 ? $"; not pictures: {string.Join(", ", amiga.NotPictures)}" : ""));
    Console.WriteLine($"  inputs: {report.Inputs.Count} files");
    if (report.ItemIdCollisions.Count > 0)
    {
        int n = report.ItemIdCollisions.Values.Sum(l => l.Count);
        Console.WriteLine($"  ITEM<d> and MON<d>ITM share {n} block ids ({report.CollisionsWithDifferentContent} with different bytes); " +
                          "placed treasure is kind treasureList:");
        foreach (var (disk, ids) in report.ItemIdCollisions)
            Console.WriteLine($"    disk {disk}: {string.Join(", ", ids)}");
    }
    foreach (var warning in report.Warnings)
        Console.WriteLine($"  WARNING: {warning}");
    foreach (var note in report.Notes)
        Console.WriteLine($"  note: {note}");
}

static int PrintRoundTrip(RoundTripReport rt)
{
    Console.WriteLine($"round trip: {rt.Total} blocks compared ({string.Join(", ", rt.Checked.Select(kv => $"{kv.Key} {kv.Value}"))})");
    foreach (var m in rt.Mismatches)
        Console.WriteLine($"  MISMATCH {m}");
    Console.WriteLine(rt.Mismatches.Count == 0 ? "round trip: all identical" : $"round trip: {rt.Mismatches.Count} mismatches");
    return rt.Mismatches.Count == 0 ? 0 : 1;
}
