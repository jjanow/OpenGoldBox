using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Cotab;

/// <summary>
/// Curse of the Azure Bonds (DOS) → module, the first part (docs/multi-game.md "Build order for Curse" 1–2;
/// docs/re/survey-cotab.md section 8): scripts, maps and areas under <c>ecl-cotab-1.3</c>, the monsters with their item and
/// effect lists, the placed treasure and the DOS art, through the passes PoR's importer uses (<see cref="DaxImport"/>).
/// The monsters carry the 422-byte creature fields (<see cref="PorRecordFields.CotabCreature"/>). Not yet (build
/// order 4 and later, each named in the report's notes): the program tables not located yet. <c>ITEMS</c> goes to
/// <c>records/itemTypes.json</c> with Curse's usability-bit labels read from START.EXE; the shipped save goes to
/// <c>saves/a.json</c> (<see cref="CotabEngineSave"/>); the program's sound driver is written as PoR's is
/// (<see cref="CotabSound"/>); the program's texts and the tables located so far: <see cref="CotabProgramImport"/>.
/// </summary>
public static class CotabImporter
{
    private static EclProfile Vm => EclProfiles.Cotab13;

    /// <summary>
    /// Imports <paramref name="gameDir"/> into <paramref name="outDir"/>, which must not exist or be empty. Refuses a
    /// folder that is not Curse's (<see cref="WrongGameFolderException"/>).
    /// </summary>
    /// <param name="amigaDir">The Amiga v1.0 disks (unpacked), for <c>audio/amiga/cotab-sound.json</c> (docs/re/sound.md section 8); null: none.</param>
    public static PorImportReport Import(string gameDir, string outDir, string? amigaDir = null)
    {
        var detected = GameDetector.Require(gameDir, GameProfiles.Cotab);
        var game = new CotabGameDirectory(gameDir);
        var im = DaxImport.Begin(game, outDir);
        var report = im.Report;

        im.Expect(DaxImport.PerDisk(1, GameProfiles.Cotab.Disks, "ECL#.DAX", "MON#CHA.DAX"));
        im.Expect(DaxImport.PerDisk(2, GameProfiles.Cotab.Disks, "GEO#.DAX", "WALLDEF#.DAX")); // disk 1 has no maps
        im.Scripts();
        im.Maps();
        foreach (var (id, block) in im.ScriptBlocks.OrderBy(kv => kv.Key))
        {
            ModuleJson.Write(im.Out(ResourceKey.Area(id).RelativePath(".json")), Area(id, block, im.ScriptDisk[id], im.MapDisk));
            report.Areas++;
        }
        im.Records(PorRecordFields.CotabCreature);
        im.Art();

        ItemTypes(im, game);
        CotabProgramImport.Run(game, im);
        Sound(game, im, report);
        CotabAmigaArtReport? amigaArt = null;
        if (amigaDir is not null)
        {
            ModuleJson.Write(im.Out(CotabAmigaSoundDocument.RelativePath),
                CotabAmigaSoundDocument.From(CotabAmigaSoundImport.Read(amigaDir)));
            report.Notes.Add($"Amiga sound: {CotabAmigaSoundDocument.RelativePath} from {amigaDir}");
            // The Amiga art (docs/module-format.md section 10 "Curse Amiga art"), laid out on the DOS art just written.
            amigaArt = CotabAmigaArtImport.Import(amigaDir, outDir);
            report.Notes.Add($"Amiga art: {amigaArt.Pictures} pictures under art/amiga; {amigaArt.Skipped.Count} left to DOS");
            foreach (var s in amigaArt.Skipped)
                report.Notes.Add("  amiga art left to DOS: " + s);
            foreach (var s in amigaArt.Clipped)
                report.Notes.Add("  amiga sprite clipped to DOS's frame: " + s);
        }
        // The shipped save's files are inputs only, as PoR's: the engine save written after the manifest rebuilds them.
        foreach (var path in Directory.EnumerateFiles(gameDir).Order(StringComparer.Ordinal))
        {
            var file = Path.GetFileName(path).ToUpperInvariant();
            if (!(file.StartsWith("SAVGAM", StringComparison.Ordinal) && file.EndsWith(".DAT", StringComparison.Ordinal))
                && !file.StartsWith("CHRDAT", StringComparison.Ordinal))
                continue;
            im.Read.Add(file);
            report.Saves++;
        }
        im.Inputs();
        if (amigaArt is not null)
            report.Inputs.AddRange(amigaArt.Inputs);
        new ModuleManifest
        {
            FormatVersion = ModuleManifest.CurrentFormatVersion,
            Id = GameProfiles.Cotab.Id,
            Title = GameProfiles.Cotab.Title,
            Kind = "game",
            Game = GameProfiles.Cotab.Id,
            Rules = GameProfiles.Cotab.Rules,
            Vm = Vm.Name,
            Art = amigaArt is null ? new ModuleArt { Variants = ["dos"] }
                : new ModuleArt { Variants = ["dos", CotabAmigaArtImport.Variant], Defaults = CotabAmigaArtImport.BestDefaults() },
            Source = new ModuleSource
            {
                Importer = PorImporter.ImporterName,
                Game = GameProfiles.Cotab.Id,
                Platform = "dos",
                Release = detected.Release,
                Inputs = report.Inputs,
            },
        }.Save(outDir);

        // Engine saves (docs/module-format.md section 15): one per SAVGAMx.DAT in the folder, after the manifest (the identity reads it).
        var identity = PorEngineSave.Identity(ModuleResolver.Open(outDir));
        foreach (var path in Directory.EnumerateFiles(gameDir).Order(StringComparer.Ordinal))
        {
            var file = Path.GetFileName(path).ToUpperInvariant();
            if (!(file.StartsWith("SAVGAM", StringComparison.Ordinal) && file.EndsWith(".DAT", StringComparison.Ordinal)
                  && file.Length == "SAVGAMA.DAT".Length && file[6] is >= 'A' and <= 'J'))
                continue;
            var save = CotabEngineSave.FromFolders(File.ReadAllBytes(path), file, identity,
                (disk, id) => im.ScriptDisk.GetValueOrDefault(id) == disk ? im.ScriptBlocks.GetValueOrDefault(id) : null, gameDir);
            ModuleJson.Write(im.Out("saves/" + PorEngineSave.FileName(file[6])), save);
            report.EngineSaves++;
            if (save.Script.MatchesModule == false)
                report.Notes.Add($"{file}: its script {save.Script.Key.Id} differs from scripts/0/{save.Script.Key.Id}.ecl (the saved copy wins on load)");
        }
        Patches.ScriptPatches.Report(report, outDir, detected.Release);
        return report;
    }

    /// <summary>The program's sound driver and cue words (docs/re/sound.md section 6): <c>audio/dos/pcsound.json</c>.</summary>
    private static void Sound(CotabGameDirectory game, DaxImport im, PorImportReport report)
    {
        if (game.Find("START.EXE") is { } exe && CotabSound.FromProgram(File.ReadAllBytes(exe)) is var (sound, cueTable))
        {
            ModuleJson.Write(im.Out(PcSoundDocument.RelativePath), CotabSound.Document(sound, cueTable));
            report.Sound = true;
        }
        else
            report.Notes.Add("the sound driver or its cue table was not found in START.EXE: audio/dos/pcsound.json not written");
    }

    /// <summary>
    /// Program rule (<c>tpov_0116:0573</c>, <c>:06a2</c>, <c>:07a5</c>; OVR 0x3E535, 0x3E664, 0x3E767): off-map squares read
    /// 0 instead of wrapping only while the running script (DS:8B78) is 0 or 10, PoR's ids. No Curse block has either.
    /// </summary>
    private static readonly int[] NoWrapScripts = [0, 10];

    /// <summary>
    /// <c>ITEMS</c> → <c>records/itemTypes.json</c> with PoR's codec (same size and layout), plus the usability mask's
    /// labels from START.EXE (<see cref="CotabItemClassBits"/>: Curse's bits, not PoR's).
    /// </summary>
    private static void ItemTypes(DaxImport im, CotabGameDirectory game)
    {
        if (game.Find("ITEMS") is not { } itemsPath)
        {
            im.Report.Notes.Add("no ITEMS file: records/itemTypes.json not written");
            return;
        }
        var bits = game.Find("START.EXE") is { } exe ? CotabItemClassBits.Read(File.ReadAllBytes(exe)) : null;
        if (bits is null)
            im.Report.Notes.Add("START.EXE not read as Curse v1.3's: records/itemTypes.json has no classBits");
        else
            im.Read.Add(Path.GetFileName(game.Find("START.EXE")!).ToUpperInvariant());
        var doc = PorModuleCodec.ItemTypes(File.ReadAllBytes(itemsPath)) with { ClassBits = bits };
        ModuleJson.Write(im.Out(ItemTypesDocument.RelativePath), doc);
        im.Report.ItemTypes = doc.Types.Count;
        im.Read.Add(Path.GetFileName(itemsPath).ToUpperInvariant());
    }

    /// <summary>
    /// <c>areas/&lt;id&gt;.json</c> for Curse's ECL block <paramref name="id"/> (docs/module-format.md section 6). Maps as PoR's
    /// (<see cref="PorImporter.LoadedMaps"/>) with Curse's disk cell $7F12 written as the plain disk number. Views: <c>3d</c>
    /// when the script loads a map; <c>overland-picture</c> for the scripts that switch the view off ($4BE6 = 0) and
    /// load the LOADFILES picture (BIGPIC 121; survey-cotab.md section 1–2: 80, 81, 82); none for a script that keeps its
    /// caller's map (18, 33, 35, 48). <c>noWrapOffMap</c> from the program's set (<see cref="NoWrapScripts"/>, PoR's, so
    /// false for every Curse block). Names: <see cref="CotabAreaNames"/>. No PoR wilderness view modes are carried over.
    /// </summary>
    private static AreaDocument Area(int id, byte[] block, int disk, Dictionary<int, int> mapDisk)
    {
        var an = new EclAnalysis(block, Vm);
        var (maps, computed, unresolved) = PorImporter.LoadedMaps(an, disk, mapDisk, Vm.DiskCell!.Value);
        var views = new List<string>();
        if (maps.Count > 0 || computed)
            views.Add("3d");
        bool picture = an.Instructions.Values.Any(i => i.Op == EclOpcodes.LoadFiles && i.Operands.Count > 2
                                                        && !i.Operands[2].IsMemory && (i.Operands[2].Word ?? i.Operands[2].Lo) != 255);
        if (picture && EclValueSets.ImmediateWrites(an, Vm.Cells.ViewFlag).Contains(0))
            views.Add("overland-picture");
        var notes = new List<string>();
        if (unresolved.Count > 0)
            notes.Add("LOADFILES with a computed map operand not fixed by the code before it (" +
                      string.Join(", ", unresolved.Select(i => $"${i.Address:X4} [${i.Operands[0].Word:X4}]")) +
                      "): maps may miss what it loads (the script decides at run time)");
        else if (computed)
            notes.Add("maps includes the values of computed LOADFILES operands, found from the code before them");
        if (views.Count == 0)
            notes.Add("loads no map: keeps the map of the script that started it");
        return new AreaDocument
        {
            Id = id,
            Views = views,
            Script = KeyRef.Of(ResourceKey.Script(id)),
            Maps = maps,
            NoWrapOffMap = NoWrapScripts.Contains(id),
            Name = CotabAreaNames.Area(id),
            Notes = notes.Count > 0 ? string.Join("; ", notes) : null,
        };
    }
}
