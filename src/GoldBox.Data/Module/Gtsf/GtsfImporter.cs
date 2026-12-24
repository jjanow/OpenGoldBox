using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Gtsf;

/// <summary>
/// Gateway to the Savage Frontier (DOS v1.2) into a module (docs/re/survey-gtsf.md): scripts, maps and areas under
/// <c>ecl-gtsf-1.2</c> and the monsters with their lists, through Curse's passes (<see cref="Cotab.CotabImporter"/>).
/// </summary>
public static class GtsfImporter
{
    private static EclProfile Vm => EclProfiles.Gtsf12;

    /// <summary>Imports <paramref name="gameDir"/> into <paramref name="outDir"/>, which must not exist or be empty. Refuses a folder that
    /// is not Gateway's (<see cref="WrongGameFolderException"/>).</summary>
    public static PorImportReport Import(string gameDir, string outDir, string? amigaDir = null)
    {
        var detected = GameDetector.Require(gameDir, GameProfiles.Gtsf);
        var game = new GtsfGameDirectory(gameDir);
        var im = DaxImport.Begin(game, outDir);
        var report = im.Report;

        im.Expect(DaxImport.PerDisk(2, GameProfiles.Gtsf.Disks, "ECL#.DAX", "MON#CHA.DAX", "GEO#.DAX"));
        im.Expect(DaxImport.PerDisk(2, 5, "WALLDEF#.DAX"));
        im.Scripts();
        im.Maps();
        foreach (var (id, block) in im.ScriptBlocks.OrderBy(kv => kv.Key))
        {
            ModuleJson.Write(im.Out(ResourceKey.Area(id).RelativePath(".json")), Area(id, block, im.ScriptDisk[id], im.MapDisk));
            report.Areas++;
        }
        im.Records(PorRecordFields.CotabCreature);
        Program(game, im, detected);
        Art(game, im);
        Sound(game, im);
        Amiga(amigaDir, outDir, im);
        im.Inputs();
        new ModuleManifest
        {
            FormatVersion = ModuleManifest.CurrentFormatVersion,
            Id = GameProfiles.Gtsf.Id,
            Title = GameProfiles.Gtsf.Title,
            Kind = "game",
            Game = GameProfiles.Gtsf.Id,
            Rules = GameProfiles.Gtsf.Rules,
            Vm = Vm.Name,
            Art = new ModuleArt { Variants = ["dos"] },
            Source = new ModuleSource
            {
                Importer = PorImporter.ImporterName,
                Game = GameProfiles.Gtsf.Id,
                Platform = "dos",
                Release = detected.Release,
                Inputs = report.Inputs,
            },
        }.Save(outDir);
        Characters(game, im, outDir);
        Patches.ScriptPatches.Report(report, outDir, detected.Release);
        return report;
    }

    /// <summary>The item table ITEMS.1, the program's rules tables, texts and view tables.</summary>
    private static void Program(GtsfGameDirectory game, DaxImport im, GameDetection detected) =>
        im.Report.Notes.Add("the program's tables, texts and ITEMS.1 are not imported yet");

    /// <summary>The DOS art (five-plane and EGA blocks).</summary>
    private static void Art(GtsfGameDirectory game, DaxImport im) => im.Report.Notes.Add("the art is not imported yet");

    /// <summary>The sound driver's data, ZOUNDS and MUSIC.</summary>
    private static void Sound(GtsfGameDirectory game, DaxImport im) => im.Report.Notes.Add("the sound is not imported yet");

    /// <summary>The Amiga art and sound from <paramref name="amigaDir"/> (null: none).</summary>
    private static void Amiga(string? amigaDir, string outDir, DaxImport im)
    {
        if (amigaDir is not null)
            im.Report.Notes.Add("the Amiga files are not imported yet");
    }

    /// <summary>The shipped characters (.GUY, .SWG, .FX), after the manifest.</summary>
    private static void Characters(GtsfGameDirectory game, DaxImport im, string outDir) =>
        im.Report.Notes.Add("the shipped characters are not imported yet");

    /// <summary><c>areas/&lt;id&gt;.json</c>, as Curse's (<c>CotabImporter</c>).</summary>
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
                      string.Join(", ", unresolved.Select(i => $"${i.Address:X4} [${i.Operands[0].Word:X4}]")) + ")");
        else if (computed)
            notes.Add("maps includes the values of computed LOADFILES operands, found from the code before them");
        if (views.Count == 0)
            notes.Add("loads no map: keeps the map of the script that started it");
        return new AreaDocument
        {
            Id = id, Views = views, Script = KeyRef.Of(ResourceKey.Script(id)), Maps = maps, NoWrapOffMap = false,
            Notes = notes.Count > 0 ? string.Join("; ", notes) : null,
        };
    }
}
