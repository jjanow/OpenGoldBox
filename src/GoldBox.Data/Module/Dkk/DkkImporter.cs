using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Dkk;

/// <summary>
/// Death Knights of Krynn (DOS v1.10) to a module, the records part of step 5 G4 (docs/re/survey-dkk.md, docs/re/dkk-records.md):
/// scripts (ECL1-3), maps (GEO1-3) and areas under <c>ecl-dkk-1.10</c>, the monsters (<c>MON1CHA</c> joined with
/// <c>MON1WIZ</c>, <see cref="DkkRecord"/>) with their 63-byte item lists and effect lists, the item templates of
/// <c>ITEM0</c> (PoD's file and record), <c>ITEMS</c> to <c>records/itemTypes.json</c> and the shipped save to
/// <c>saves/a.json</c> (<see cref="DkkEngineSave"/>). With the Amiga disks also the Amiga art.
/// </summary>
public static class DkkImporter
{
    private static EclProfile Vm => EclProfiles.Dkk110;

    /// <summary>The scripts whose off-map squares read 0 instead of wrapping: the map readers <c>tpov_00f7:03e4</c>,
    /// <c>:0513</c> and <c>:0616</c> test the ECL block DS:DB6C against 0 and 0x50 (Champions' pair).</summary>
    public static readonly IReadOnlySet<int> NoWrapScripts = new HashSet<int> { 0, 0x50 };

    /// <summary>
    /// Imports <paramref name="gameDir"/> into <paramref name="outDir"/>, which must not exist or be empty. Refuses a
    /// folder that is not Death Knights' (<see cref="WrongGameFolderException"/>).
    /// </summary>
    /// <param name="amigaDir">The Amiga disks (unpacked), for <c>art/amiga</c> (docs/re/dkk-amiga-art.md); null: none.</param>
    public static PorImportReport Import(string gameDir, string outDir, string? amigaDir = null)
    {
        var detected = GameDetector.Require(gameDir, GameProfiles.Dkk);
        var game = new DkkGameDirectory(gameDir);
        var im = DaxImport.Begin(game, outDir);
        var report = im.Report;

        // Every copy of the game has these; without one the game runs up to the first area that needs it.
        for (int d = 1; d <= GameProfiles.Dkk.Disks; d++)
            foreach (var name in (string[])[$"ECL{d}.DAX", $"GEO{d}.DAX", $"WALLDEF{d}.DAX"])
                Require(name);
        foreach (var name in (string[])["MON1CHA.DAX", "MON1WIZ.DAX", "MON1ITM.DAX", "MON1SPC.DAX", "ITEM0.DAX", "ITEMS"])
            Require(name);
        void Require(string name)
        {
            if (game.Find(name) is null)
                report.Warnings.Add($"{name} is missing: the parts of the game it holds cannot be played");
        }

        im.Scripts();
        im.Maps();
        foreach (var (id, block) in im.ScriptBlocks.OrderBy(kv => kv.Key))
        {
            ModuleJson.Write(im.Out(ResourceKey.Area(id).RelativePath(".json")), Area(id, block, im.ScriptDisk[id], im.MapDisk));
            report.Areas++;
        }
        im.Dax("MON1WIZ.DAX"); // read through DkkGameDirectory.MonsterRecord: an input
        im.Records(PorRecordFields.DkkCreature);
        ItemTemplates(im, game);
        ItemTypes(im, game);
        DkkProgramImport.Write(game, im);
        DkkArtImport.Write(im);
        DkkSound.Write(im);
        Cok.CokAmigaArtReport? amigaArt = null;
        if (amigaDir is not null)
        {
            // Laid out on the DOS art just written.
            amigaArt = DkkAmigaArtImport.Import(amigaDir, outDir);
            report.Notes.Add($"Amiga art: {amigaArt.Pictures} pictures under art/amiga; {amigaArt.DosOnly.Count} blocks left to DOS, {amigaArt.AmigaOnly.Count} Amiga blocks unused");
            foreach (var s in amigaArt.DosOnly)
                report.Notes.Add("  left to DOS: " + s);
            foreach (var s in amigaArt.AmigaOnly)
                report.Notes.Add("  Amiga block unused: " + s);
        }
        report.Notes.Add("records, program tables and texts, art and the shipped save (step 5 G4, G5)");
        DkkEngineSave.MarkInputs(im, gameDir);

        im.Inputs();
        if (amigaArt is not null)
            report.Inputs.AddRange(amigaArt.Inputs);
        new ModuleManifest
        {
            FormatVersion = ModuleManifest.CurrentFormatVersion,
            Id = GameProfiles.Dkk.Id,
            Title = GameProfiles.Dkk.Title,
            Kind = "game",
            Game = GameProfiles.Dkk.Id,
            Rules = GameProfiles.Dkk.Rules,
            Vm = Vm.Name,
            Art = amigaArt is null ? new ModuleArt { Variants = ["dos"] }
                : new ModuleArt { Variants = ["dos", Cok.CokAmigaArtImport.Variant], Defaults = DkkAmigaArtImport.BestDefaults() },
            Source = new ModuleSource
            {
                Importer = PorImporter.ImporterName,
                Game = GameProfiles.Dkk.Id,
                Platform = "dos",
                Release = detected.Release,
                Inputs = report.Inputs,
            },
        }.Save(outDir);
        report.EngineSaves += DkkEngineSave.WriteShipped(gameDir, outDir, report.Warnings);
        return report;
    }

    /// <summary><c>ITEM0.DAX</c> block 1, 96 templates of 17 bytes in PoD's record, to PoD's module path.</summary>
    private static void ItemTemplates(DaxImport im, DkkGameDirectory game)
    {
        if (im.Dax("ITEM0.DAX") is null || game.ItemTemplates() is not { } block)
            return;
        var doc = PorModuleCodec.RecordList(block, PorRecordFields.PodItem, new SourceRef { Container = "ITEM0.DAX", Block = 1 });
        ModuleJson.Write(im.Out(PodImporter.ItemTemplatesPath), doc);
        im.Report.Notes.Add($"item templates: {doc.Records.Count} records of 17 bytes in {PodImporter.ItemTemplatesPath}");
    }

    /// <summary><c>ITEMS</c> (Champions' file: a 2-byte header and 128 records of 16) to <c>records/itemTypes.json</c>. The
    /// labels of the usability mask are the program's table: lane D2's.</summary>
    private static void ItemTypes(DaxImport im, DkkGameDirectory game)
    {
        if (game.Find("ITEMS") is not { } path)
            return;
        var doc = PorModuleCodec.ItemTypes(File.ReadAllBytes(path));
        ModuleJson.Write(im.Out(ItemTypesDocument.RelativePath), doc);
        im.Report.ItemTypes = doc.Types.Count;
        im.Read.Add(Path.GetFileName(path).ToUpperInvariant());
    }

    /// <summary><c>areas/&lt;id&gt;.json</c>, Champions' way: maps from the LOADFILES operands with the disk cell.</summary>
    private static AreaDocument Area(int id, byte[] block, int disk, Dictionary<int, int> mapDisk)
    {
        var (maps, computed, unresolved) = PorImporter.LoadedMaps(new EclAnalysis(block, Vm), disk, mapDisk, Vm.DiskCell!.Value);
        bool view = maps.Count > 0 || computed;
        var notes = new List<string>();
        if (unresolved.Count > 0)
            notes.Add("LOADFILES with a computed map operand not fixed by the code before it (" +
                      string.Join(", ", unresolved.Select(i => $"${i.Address:X4}")) + "): maps may miss what it loads");
        else if (computed)
            notes.Add("maps includes the values of computed LOADFILES operands, found from the code before them");
        if (!view)
            notes.Add("loads no map: keeps the map of the script that started it, or a view not derived");
        return new AreaDocument
        {
            Id = id,
            Name = $"Script {id}",
            Views = view ? ["3d"] : [],
            Script = KeyRef.Of(ResourceKey.Script(id)),
            Maps = maps,
            NoWrapOffMap = NoWrapScripts.Contains(id),
            Notes = notes.Count > 0 ? string.Join("; ", notes) : null,
        };
    }
}
