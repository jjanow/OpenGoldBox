using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Cok;

/// <summary>
/// Champions of Krynn (DOS v1.2; v1.1 detected as a variant) → module, the records part of step 4 G4
/// (docs/re/survey-cok.md, docs/re/cok-records.md): scripts (ECL1–3), maps (GEO1–3) and areas under <c>ecl-cok-1.2</c>,
/// the monsters (MON1–3CHA / ITM / SPC, banked by disk: their ids repeat across disks, docs/re/cok-ecl.md section 5)
/// with the 409-byte creature fields (<see cref="PorRecordFields.CokCreature"/>), the placed treasure (ITEM1–3) and
/// <c>ITEMS</c> → <c>records/itemTypes.json</c>, the program's tables and texts (<see cref="CokProgramImport"/>,
/// <c>cok-1.2</c>), the DOS EGA art (<see cref="CokArtImport"/>), the shipped save → <c>saves/a.json</c>
/// (<see cref="CokEngineSave"/>) and the title music (<see cref="CokSound"/>); with the Amiga v1.0 disks also the Amiga art
/// (<see cref="CokAmigaArtImport"/>).
/// </summary>
public static class CokImporter
{
    private static EclProfile Vm => EclProfiles.Cok12;

    /// <summary>
    /// The scripts whose off-map squares read 0 instead of wrapping: CoK's map readers <c>tpov_010b:0573</c> / <c>:06a2</c> /
    /// <c>:07a5</c> give 0 off the map while the ECL block DS:8846 (area word 0x1E4, set by <c>tpov_003e:3c28</c>) is 0 or
    /// 0x50, else wrap (SotSB's pair; read s221 lane F1; checked by the arena, CokArenaProgramTests).
    /// </summary>
    public static readonly IReadOnlySet<int> NoWrapScripts = new HashSet<int> { 0, 0x50 };

    /// <summary>
    /// Imports <paramref name="gameDir"/> into <paramref name="outDir"/>, which must not exist or be empty. Refuses a
    /// folder that is not CoK's (<see cref="WrongGameFolderException"/>).
    /// </summary>
    /// <param name="amigaDir">The Amiga v1.0 disks (unpacked), for <c>art/amiga</c> (docs/re/cok-amiga-art.md); null: none.</param>
    public static PorImportReport Import(string gameDir, string outDir, string? amigaDir = null)
    {
        var detected = GameDetector.Require(gameDir, GameProfiles.Cok);
        var game = new CokGameDirectory(gameDir);
        var im = DaxImport.Begin(game, outDir);
        var report = im.Report;

        // Every disk's scripts, maps and monsters are on every copy of the game; without one the game runs up to the
        // first area that needs it, so say so at once.
        for (int d = 1; d <= GameProfiles.Cok.Disks; d++)
            foreach (var name in (string[])[$"ECL{d}.DAX", $"GEO{d}.DAX", $"MON{d}CHA.DAX", $"WALLDEF{d}.DAX"])
                if (game.Find(name) is null)
                    report.Warnings.Add($"{name} is missing: the parts of the game it holds cannot be played");
        im.Scripts();
        im.Maps();
        foreach (var (id, block) in im.ScriptBlocks.OrderBy(kv => kv.Key))
        {
            ModuleJson.Write(im.Out(ResourceKey.Area(id).RelativePath(".json")), Area(id, block, im.ScriptDisk[id], im.MapDisk));
            report.Areas++;
        }
        im.Records(PorRecordFields.CokCreature);
        ItemTypes(im, game);
        CokProgramImport.Run(game, im);
        CokArtImport.Run(im);
        CokAmigaArtReport? amigaArt = null;
        if (amigaDir is not null)
        {
            // Laid out on the DOS art just written.
            amigaArt = CokAmigaArtImport.Import(amigaDir, outDir);
            report.Notes.Add($"Amiga art: {amigaArt.Pictures} pictures under art/amiga; {amigaArt.DosOnly.Count} blocks left to DOS, {amigaArt.AmigaOnly.Count} Amiga blocks unused");
            foreach (var s in amigaArt.DosOnly)
                report.Notes.Add("  left to DOS: " + s);
            foreach (var s in amigaArt.AmigaOnly)
                report.Notes.Add("  Amiga block unused: " + s);
        }
        // The title music (docs/re/sound.md section 13): MIDI.DAX's drivers and SOUND.DAX's song, audio/dos/cokSound.json.
        report.Sound = CokSound.Import(im);
        // The sound effects (section 13.5): the program's speaker / Tandy driver and cue words, audio/dos/pcsound.json.
        report.Sound |= CokSound.ImportEffects(im, gameDir, outDir);
        report.Notes.Add("records, program tables and texts, art, the shipped save, the title music and the sound effects (step 4 G4, G5, G8)");
        CokEngineSave.MarkInputs(im, gameDir);

        im.Inputs();
        if (amigaArt is not null)
            report.Inputs.AddRange(amigaArt.Inputs);
        new ModuleManifest
        {
            FormatVersion = ModuleManifest.CurrentFormatVersion,
            Id = GameProfiles.Cok.Id,
            Title = GameProfiles.Cok.Title,
            Kind = "game",
            Game = GameProfiles.Cok.Id,
            Rules = GameProfiles.Cok.Rules,
            Vm = Vm.Name,
            Art = amigaArt is null ? new ModuleArt { Variants = ["dos"] }
                : new ModuleArt { Variants = ["dos", CokAmigaArtImport.Variant], Defaults = CokAmigaArtImport.BestDefaults() },
            Source = new ModuleSource
            {
                Importer = PorImporter.ImporterName,
                Game = GameProfiles.Cok.Id,
                Platform = "dos",
                Release = detected.Release,
                Inputs = report.Inputs,
            },
        }.Save(outDir);
        report.EngineSaves += CokEngineSave.WriteShipped(gameDir, outDir); // the shipped party: saves/a.json (docs/re/cok-save.md)
        return report;
    }

    /// <summary>
    /// <c>ITEMS</c> → <c>records/itemTypes.json</c> with PoR's codec (2,050 bytes: a 2-byte header and 128 records of 16,
    /// PoR's layout), with the usability mask's labels from START.EXE (<see cref="CokItemClassBits"/>: eight classes,
    /// the knight last).
    /// </summary>
    private static void ItemTypes(DaxImport im, CokGameDirectory game)
    {
        if (game.Find("ITEMS") is not { } itemsPath)
        {
            im.Report.Notes.Add("no ITEMS file: records/itemTypes.json not written");
            return;
        }
        var bits = game.Find("START.EXE") is { } exe ? CokItemClassBits.Read(File.ReadAllBytes(exe)) : null;
        if (bits is null)
            im.Report.Notes.Add("START.EXE not read as CoK v1.2's: records/itemTypes.json has no classBits");
        else
            im.Read.Add(Path.GetFileName(game.Find("START.EXE")!).ToUpperInvariant());
        var doc = PorModuleCodec.ItemTypes(File.ReadAllBytes(itemsPath)) with { ClassBits = bits };
        ModuleJson.Write(im.Out(ItemTypesDocument.RelativePath), doc);
        im.Report.ItemTypes = doc.Types.Count;
        im.Read.Add(Path.GetFileName(itemsPath).ToUpperInvariant());
    }

    /// <summary>
    /// <c>areas/&lt;id&gt;.json</c> for CoK's ECL block <paramref name="id"/> (docs/module-format.md section 6), as SotSB's:
    /// maps from the LOADFILES operands (<see cref="PorImporter.LoadedMaps"/>) with the disk cell $7F12, view <c>3d</c>
    /// when the script loads a map, named "Script N" (no place names read yet).
    /// </summary>
    private static AreaDocument Area(int id, byte[] block, int disk, Dictionary<int, int> mapDisk)
    {
        var an = new EclAnalysis(block, Vm);
        var (maps, computed, unresolved) = PorImporter.LoadedMaps(an, disk, mapDisk, Vm.DiskCell!.Value);
        var views = new List<string>();
        if (maps.Count > 0 || computed)
            views.Add("3d");
        var notes = new List<string>();
        if (unresolved.Count > 0)
            notes.Add("LOADFILES with a computed map operand not fixed by the code before it (" +
                      string.Join(", ", unresolved.Select(i => $"${i.Address:X4} [${i.Operands[0].Word:X4}]")) +
                      "): maps may miss what it loads (an importer summary; play runs the script)");
        else if (computed)
            notes.Add("maps includes the values of computed LOADFILES operands, found from the code before them");
        if (views.Count == 0)
            notes.Add("loads no map: keeps the map of the script that started it, or a view not derived (an importer summary; play runs the script)");
        return new AreaDocument
        {
            Id = id,
            Name = $"Script {id}",
            Views = views,
            Script = KeyRef.Of(ResourceKey.Script(id)),
            Maps = maps,
            NoWrapOffMap = NoWrapScripts.Contains(id),
            Notes = notes.Count > 0 ? string.Join("; ", notes) : null,
        };
    }
}
