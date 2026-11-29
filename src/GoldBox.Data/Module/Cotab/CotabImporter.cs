using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Cotab;

/// <summary>
/// Curse of the Azure Bonds (DOS) → module, the first part (docs/multi-game.md "Build order for Curse" 1–2;
/// docs/re/survey-cotab.md §8): scripts, maps and areas under <c>ecl-cotab-1.3</c>, the monsters with their item and
/// effect lists, the placed treasure and the DOS art, through the passes PoR's importer uses (<see cref="DaxImport"/>).
/// The monsters carry the 422-byte creature fields (<see cref="PorRecordFields.CotabCreature"/>). Not yet (build
/// order 4 and later, each named in the report's notes): <c>ITEMS</c>
/// (Curse's class bits), the shipped save, and the program's tables, texts and sound.
/// </summary>
public static class CotabImporter
{
    private static EclProfile Vm => EclProfiles.Cotab13;

    /// <summary>
    /// Imports <paramref name="gameDir"/> into <paramref name="outDir"/>, which must not exist or be empty. Refuses a
    /// folder that is not Curse's (<see cref="WrongGameFolderException"/>).
    /// </summary>
    public static PorImportReport Import(string gameDir, string outDir)
    {
        var detected = GameDetector.Require(gameDir, GameProfiles.Cotab);
        var game = new CotabGameDirectory(gameDir);
        var im = DaxImport.Begin(game, outDir);
        var report = im.Report;

        im.Scripts();
        im.Maps();
        foreach (var (id, block) in im.ScriptBlocks.OrderBy(kv => kv.Key))
        {
            ModuleJson.Write(im.Out(ResourceKey.Area(id).RelativePath(".json")), Area(id, block, im.ScriptDisk[id], im.MapDisk));
            report.Areas++;
        }
        im.Records(PorRecordFields.CotabCreature);
        im.Art();

        report.Notes.Add("ITEMS not imported yet (Curse's class bits: survey-cotab.md §8.9): records/itemTypes.json not written");
        report.Notes.Add("the program's tables, texts and sound are not located yet (survey-cotab.md §8.10): no rules/, text/ or audio/");
        if (game.Find("SAVGAMA.DAT") is not null)
            report.Notes.Add("the shipped save (13,149-byte SAVGAMA.DAT) is not imported yet: no saves/");
        im.Inputs();
        new ModuleManifest
        {
            FormatVersion = ModuleManifest.CurrentFormatVersion,
            Id = GameProfiles.Cotab.Id,
            Title = GameProfiles.Cotab.Title,
            Kind = "game",
            Game = GameProfiles.Cotab.Id,
            Rules = GameProfiles.Cotab.Rules,
            Vm = Vm.Name,
            Art = new ModuleArt { Variants = ["dos"] },
            Source = new ModuleSource
            {
                Importer = PorImporter.ImporterName,
                Game = GameProfiles.Cotab.Id,
                Platform = "dos",
                Release = detected.Release,
                Inputs = report.Inputs,
            },
        }.Save(outDir);
        return report;
    }

    /// <summary>
    /// <c>areas/&lt;id&gt;.json</c> for Curse's ECL block <paramref name="id"/> (docs/module-format.md §6). Maps as PoR's
    /// (<see cref="PorImporter.LoadedMaps"/>) with Curse's disk cell $7F12 written as the plain disk number. Views: <c>3d</c>
    /// when the script loads a map; <c>overland-picture</c> for the scripts that switch the view off ($4BE6 = 0) and
    /// load the LOADFILES picture (BIGPIC 121; survey-cotab.md §1–2: 80, 81, 82); none for a script that keeps its
    /// caller's map (18, 33, 35, 48). No PoR rules (no-wrap set, wilderness view modes, our area names) are carried over.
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
                      "): maps may miss what it loads [?]");
        else if (computed)
            notes.Add("maps includes the values of computed LOADFILES operands, found from the code before them");
        if (views.Count == 0)
            notes.Add("loads no map: keeps the map of the script that started it");
        notes.Add("noWrapOffMap [?]: Curse's no-wrap script set is not read");
        return new AreaDocument
        {
            Id = id,
            Views = views,
            Script = KeyRef.Of(ResourceKey.Script(id)),
            Maps = maps,
            NoWrapOffMap = false,
            Notes = string.Join("; ", notes),
        };
    }
}
