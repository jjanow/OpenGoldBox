using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Pod;

/// <summary>
/// Pools of Darkness (DOS v1.10) → module, the records part of G4 / G5 (docs/re/survey-pod.md, docs/re/pod-records.md):
/// scripts (56 blocks in <c>ECL1</c>), maps (32 in <c>GEO1</c>) and areas under <c>ecl-pod-1.10</c>, the 122 monsters
/// (<c>MON1CHA</c>, 510-byte records, <see cref="PorRecordFields.PodCreature"/>) with their 17-byte item lists
/// (<c>MON1ITM</c>, <see cref="PorRecordFields.PodItem"/>) and effect lists (<c>MON1SPC</c>), the item templates
/// (<c>ITEM0</c> → <c>records/itemTemplates.json</c>), <c>ITEMS</c> → <c>records/itemTypes.json</c> and the manifest.
/// Every kind is bank 0 (no disks). PoD has no placed-treasure files (<c>ITEM1..n</c>). The module is content only:
/// <see cref="GameModule.Playable"/> refuses PoD's handler set. The VGA art comes from <see cref="PodArtImport"/>, the
/// program's tables / texts / sound from <see cref="PodProgramImport"/>, and the shipped save becomes
/// <c>saves/a.json</c> (<see cref="PodEngineSave"/>).
/// </summary>
public static class PodImporter
{
    private static EclProfile Vm => EclProfiles.Pod110;

    /// <summary><c>records/itemTemplates.json</c> (docs/module-format.md section 11): ITEM0's 17-byte templates as one record
    /// list; record k is template k + 1.</summary>
    public const string ItemTemplatesPath = "records/itemTemplates.json";

    /// <summary>
    /// Imports <paramref name="gameDir"/> into <paramref name="outDir"/>, which must not exist or be empty. Refuses a
    /// folder that is not PoD's (<see cref="WrongGameFolderException"/>).
    /// </summary>
    public static PorImportReport Import(string gameDir, string outDir)
    {
        var detected = GameDetector.Require(gameDir, GameProfiles.Pod);
        var game = new PodGameDirectory(gameDir);
        var im = DaxImport.Begin(game, outDir);
        var report = im.Report;

        im.Expect(["ECL1.DAX", "GEO1.DAX", "WALLDEF1.DAX", "MON1CHA.DAX"]);
        im.Scripts();
        im.Maps();
        foreach (var (id, block) in im.ScriptBlocks.OrderBy(kv => kv.Key))
        {
            ModuleJson.Write(im.Out(ResourceKey.Area(id).RelativePath(".json")), Area(id, block, im.MapDisk));
            report.Areas++;
        }
        im.Records(PorRecordFields.PodCreature, PorRecordFields.PodItem);
        ItemTemplates(im, game);
        ItemTypes(im, game);

        // The VGA art (docs/re/pod-art.md): pictures, sprites, tiles, fonts, wall sets as art/dos/<file>/<digit>/<id>.
        var art = PodArtImport.Import(gameDir, outDir);
        report.Pictures += art.Stills + art.Animations + art.Fonts;
        report.ArtData += art.Raw;
        report.Notes.AddRange(art.Notes);
        foreach (var f in art.Files)
            im.Read.Add(f);
        // The program (docs/re/pod-program-tables.md): GAME.EXE / GAME.OVR's rules tables and texts, and the sound
        // data (MUSIC.DAX, ZOUNDS.DAX; sound.md section 11).
        var program = PodProgramImport.Import(gameDir, outDir);
        report.Texts = program.Texts;
        report.RulesTables = program.RulesTables;
        report.Notes.AddRange(program.Notes);
        foreach (var f in program.Read)
            im.Read.Add(Path.GetFileName(game.Find(f) ?? f).ToUpperInvariant());
        // The shipped save's files (SAVGAMx.PTY, CHRDATxn.SAV/.THG/.EFX, VAULTx.DAT) are inputs only: the engine save
        // written after the manifest rebuilds them (docs/re/pod-save.md).
        foreach (var path in Directory.EnumerateFiles(gameDir).Order(StringComparer.Ordinal))
        {
            var file = Path.GetFileName(path).ToUpperInvariant();
            if (PodSaveGame.SlotOfFile(file) is null && !file.StartsWith("CHRDAT", StringComparison.Ordinal)
                && !(file.Length == "VAULTA.DAT".Length && file.StartsWith("VAULT", StringComparison.Ordinal)
                     && file.EndsWith(".DAT", StringComparison.Ordinal)))
                continue;
            im.Read.Add(file);
            report.Saves++;
        }

        im.Inputs();
        new ModuleManifest
        {
            FormatVersion = ModuleManifest.CurrentFormatVersion,
            Id = GameProfiles.Pod.Id,
            Title = GameProfiles.Pod.Title,
            Kind = "game",
            Game = GameProfiles.Pod.Id,
            Rules = GameProfiles.Pod.Rules,
            Vm = Vm.Name,
            Art = new ModuleArt { Variants = ["dos"] },
            Source = new ModuleSource
            {
                Importer = PorImporter.ImporterName,
                Game = GameProfiles.Pod.Id,
                Platform = "dos",
                Release = detected.Release,
                Inputs = report.Inputs,
            },
        }.Save(outDir);

        // Engine saves (docs/module-format.md section 15), one per SAVGAMx.PTY, after the manifest (the identity reads it).
        report.EngineSaves += PodEngineSave.WriteShipped(gameDir, outDir);
        Patches.ScriptPatches.Report(report, outDir, detected.Release);
        return report;
    }

    /// <summary><c>ITEM0.DAX</c> block 1 → <see cref="ItemTemplatesPath"/> (the loader <c>tpov_0079:0024</c> takes at most 254).</summary>
    private static void ItemTemplates(DaxImport im, PodGameDirectory game)
    {
        if (im.Dax("ITEM0.DAX") is null || game.ItemTemplates() is not { } block)
        {
            im.Report.Notes.Add("no ITEM0.DAX block 1: records/itemTemplates.json not written");
            return;
        }
        ModuleJson.Write(im.Out(ItemTemplatesPath),
            PorModuleCodec.RecordList(block, PorRecordFields.PodItem, new SourceRef { Container = "ITEM0.DAX", Block = 1 }));
        im.Report.Notes.Add($"item templates: {block.Length / PodGameDirectory.DaxItemRecordSize} records of 17 bytes → {ItemTemplatesPath}");
    }

    /// <summary>
    /// <c>ITEMS</c> → <c>records/itemTypes.json</c>. The program reads the whole file into DS:94D6 (<c>tpov_0079:0837</c>):
    /// 2,048 bytes, 128 × 16 with no header (PoR's file has 2 more bytes in front; PoD's type 0 is all zero). PoR's codec
    /// names the entries (the dice bytes line up; the bytes the recount <c>tpov_00ec:0ebf</c> reads are settled in
    /// docs/re/pod-records.md, s215: every byte's readers, +8 and +15 with none), plus the usability
    /// mask's labels from GAME.EXE (<see cref="PodItemClassBits"/>).
    /// </summary>
    private static void ItemTypes(DaxImport im, PodGameDirectory game)
    {
        if (game.Find("ITEMS") is not { } itemsPath)
        {
            im.Report.Notes.Add("no ITEMS file: records/itemTypes.json not written");
            return;
        }
        var bits = game.Find("GAME.EXE") is { } exe ? PodItemClassBits.Read(File.ReadAllBytes(exe)) : null;
        if (bits is null)
            im.Report.Notes.Add("GAME.EXE not read as PoD v1.10's: records/itemTypes.json has no classBits");
        else
            im.Read.Add(Path.GetFileName(game.Find("GAME.EXE")!).ToUpperInvariant());
        var doc = PorModuleCodec.ItemTypes(File.ReadAllBytes(itemsPath), headerSize: 0) with { ClassBits = bits };
        ModuleJson.Write(im.Out(ItemTypesDocument.RelativePath), doc);
        im.Report.ItemTypes = doc.Types.Count;
        im.Read.Add(Path.GetFileName(itemsPath).ToUpperInvariant());
        im.Report.Notes.Add("itemTypes.json: 128 types, no header; PoR's field names (PoD's readers of every byte: docs/re/pod-records.md; +8 and +15 have none)");
    }

    /// <summary>
    /// <c>areas/&lt;id&gt;.json</c> for ECL block <paramref name="id"/> (docs/module-format.md section 6): named by
    /// <see cref="PodAreaNames"/>, else by the script id ("Script n": the shell shows no place), maps from the LOADFILES operands (<see cref="PorImporter.LoadedMaps"/>, one disk),
    /// <c>3d</c> when the script loads a map. Off-map squares: none is marked here; the play rule is <c>PodExplore.Bounded</c> (AreaMap.Bounded).
    /// </summary>
    private static AreaDocument Area(int id, byte[] block, Dictionary<int, int> mapDisk)
    {
        var an = new EclAnalysis(block, Vm);
        // No disk cell (DiskCell null: one GEO file), so no disk switch to follow before a computed operand.
        var (maps, computed, unresolved) = PorImporter.LoadedMaps(an, 1, mapDisk, ushort.MaxValue);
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
            notes.Add("loads no map: keeps the map of the script that started it, or a view not derived (an importer summary)");
        notes.Add("off-map squares: PodExplore.Bounded at play");
        return new AreaDocument
        {
            Id = id,
            Name = PodAreaNames.Area(id) ?? $"Script {id}", // our own short names where the text names the place
            Views = views,
            Script = KeyRef.Of(ResourceKey.Script(id)),
            Maps = maps,
            NoWrapOffMap = false,
            Notes = string.Join("; ", notes),
        };
    }
}
