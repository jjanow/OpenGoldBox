using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Dax;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Sotsb;

/// <summary>
/// Secret of the Silver Blades (DOS v1.3) → module, the core of G5 (docs/multi-game.md; docs/re/survey-sotsb.md section 9):
/// scripts (22 blocks over ECL1–3), maps (GEO1–3, 17 maps) and areas under <c>ecl-sotsb-1.3</c>, the monsters (always
/// <c>MON1CHA / MON1ITM / MON1SPC</c>, keyed under bank 0 as the profile does not bank them) with the 439-byte creature
/// fields (<see cref="PorRecordFields.SotsbCreature"/>), the placed treasure (ITEM1–3), the DOS EGA art (PoR's
/// formats), <c>ITEMS</c> → <c>records/itemTypes.json</c> with SotSB's usability-bit labels (<see cref="SotsbItemClassBits"/>),
/// the program's texts and rules tables (<see cref="SotsbProgramImport"/>), the sound (<see cref="SotsbSound"/>) and the shipped save's files, as inputs and
/// as engine saves (<see cref="SotsbEngineSave"/>).
/// </summary>
public static class SotsbImporter
{
    private static EclProfile Vm => EclProfiles.Sotsb13;

    /// <summary>
    /// The scripts whose off-map squares read 0 instead of wrapping (survey-sotsb.md section 9 item 5: the accessors test the
    /// running script id; PoR's set is 0 and 10). Script 80 is a SotSB block (ECL3).
    /// </summary>
    public static readonly IReadOnlySet<int> NoWrapScripts = new HashSet<int> { 0, 80 };

    /// <summary>
    /// Imports <paramref name="gameDir"/> into <paramref name="outDir"/>, which must not exist or be empty. Refuses a
    /// folder that is not SotSB's (<see cref="WrongGameFolderException"/>). With <paramref name="amigaDir"/> (the unpacked
    /// Amiga v1.0 disks) its art is added as the Amiga overlay (docs/module-format.md section 10, docs/re/sotsb-amiga-art.md).
    /// </summary>
    public static PorImportReport Import(string gameDir, string outDir, string? amigaDir = null)
    {
        var detected = GameDetector.Require(gameDir, GameProfiles.Sotsb);
        var game = new SotsbGameDirectory(gameDir);
        var im = DaxImport.Begin(game, outDir);
        var report = im.Report;

        im.Expect(DaxImport.PerDisk(1, GameProfiles.Sotsb.Disks, "ECL#.DAX", "GEO#.DAX", "WALLDEF#.DAX"));
        im.Expect(["MON1CHA.DAX"]);
        im.Scripts();
        im.Maps();
        foreach (var (id, block) in im.ScriptBlocks.OrderBy(kv => kv.Key))
        {
            ModuleJson.Write(im.Out(ResourceKey.Area(id).RelativePath(".json")), Area(id, block, im.ScriptDisk[id], im.MapDisk));
            report.Areas++;
        }
        im.Records(PorRecordFields.SotsbCreature);
        im.Art();

        ItemTypes(im, game);
        SotsbProgramImport.Run(game, im); // the program's texts and rules tables (docs/re/sotsb-program-tables.md)
        // The program's sound driver and cue table (docs/re/sound.md section 9): audio/dos/pcsound.json.
        if (SotsbSound.Write(gameDir, outDir) is { } soundNote)
            report.Notes.Add(soundNote);
        else
            report.Sound = true;
        // The title music (docs/re/sound.md section 9.5): audio/dos/music.json from SOUND.DAX.
        if (SotsbSound.WriteMusic(gameDir, outDir) is { } musicNote)
            report.Notes.Add(musicNote);
        else
            im.Read.Add(Path.GetFileName(game.Find("SOUND.DAX")!).ToUpperInvariant());
        Cotab.CotabAmigaArtReport? amigaArt = null;
        if (amigaDir is not null)
        {
            if (!CotabAmigaArt.IsSotsb(amigaDir))
                throw new FormatException($"{amigaDir}: not Secret of the Silver Blades' Amiga disks (no SECRET.SLB / SECRET.FON)");
            // The Amiga sound (docs/re/sound.md section 10): Curse's samples and song player, the MX tracks.
            var (amigaSamples, amigaMusic) = SotsbAmigaSoundImport.Read(amigaDir);
            ModuleJson.Write(im.Out(SotsbAmigaSoundDocument.RelativePath), SotsbAmigaSoundDocument.From(amigaSamples, amigaMusic));
            report.Notes.Add($"Amiga sound: {SotsbAmigaSoundDocument.RelativePath} from {amigaDir}");
            // The Amiga art, laid out on the DOS art just written (the Curse import's code with SotSB's profile).
            amigaArt = Cotab.CotabAmigaArtImport.Import(amigaDir, outDir);
            report.Notes.Add($"Amiga art: {amigaArt.Pictures} pictures under art/amiga; {amigaArt.Skipped.Count} left to DOS");
            foreach (var s in amigaArt.Skipped)
                report.Notes.Add("  amiga art left to DOS: " + s);
            foreach (var s in amigaArt.Clipped)
                report.Notes.Add("  amiga sprite clipped to DOS's frame: " + s);
        }

        // The shipped save's files are inputs only, as Curse's: the engine save written after the manifest rebuilds them.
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
            Id = GameProfiles.Sotsb.Id,
            Title = GameProfiles.Sotsb.Title,
            Kind = "game",
            Game = GameProfiles.Sotsb.Id,
            Rules = GameProfiles.Sotsb.Rules,
            Vm = Vm.Name,
            Art = amigaArt is null ? new ModuleArt { Variants = ["dos"] }
                : new ModuleArt { Variants = ["dos", Cotab.CotabAmigaArtImport.Variant], Defaults = Cotab.CotabAmigaArtImport.BestDefaults(Cotab.CotabAmigaArtImport.Sotsb) },
            Source = new ModuleSource
            {
                Importer = PorImporter.ImporterName,
                Game = GameProfiles.Sotsb.Id,
                Platform = "dos",
                Release = detected.Release,
                Inputs = report.Inputs,
            },
        }.Save(outDir);

        // Engine saves (docs/module-format.md section 15), one per SAVGAMx.DAT, after the manifest (the identity reads it).
        report.EngineSaves += SotsbEngineSave.WriteShipped(gameDir, outDir);
        Patches.ScriptPatches.Report(report, outDir, detected.Release);
        return report;
    }

    /// <summary>
    /// <c>ITEMS</c> → <c>records/itemTypes.json</c> with PoR's codec (same size and layout, survey-sotsb.md section 1), plus the
    /// usability mask's labels from START.EXE (<see cref="SotsbItemClassBits"/>: seven classes, SotSB's bits).
    /// </summary>
    private static void ItemTypes(DaxImport im, SotsbGameDirectory game)
    {
        if (game.Find("ITEMS") is not { } itemsPath)
        {
            im.Report.Notes.Add("no ITEMS file: records/itemTypes.json not written");
            return;
        }
        var bits = game.Find("START.EXE") is { } exe ? SotsbItemClassBits.Read(File.ReadAllBytes(exe)) : null;
        if (bits is null)
            im.Report.Notes.Add("START.EXE not read as SotSB v1.30's: records/itemTypes.json has no classBits");
        else
            im.Read.Add(Path.GetFileName(game.Find("START.EXE")!).ToUpperInvariant());
        var doc = PorModuleCodec.ItemTypes(File.ReadAllBytes(itemsPath)) with { ClassBits = bits };
        ModuleJson.Write(im.Out(ItemTypesDocument.RelativePath), doc);
        im.Report.ItemTypes = doc.Types.Count;
        im.Read.Add(Path.GetFileName(itemsPath).ToUpperInvariant());
    }

    /// <summary>
    /// <c>areas/&lt;id&gt;.json</c> for SotSB's ECL block <paramref name="id"/> (docs/module-format.md section 6). Maps as PoR's
    /// (<see cref="PorImporter.LoadedMaps"/>) with the disk cell $7F12. Views: <c>3d</c> when the script loads a map; no
    /// other view is derived (rule (b): an importer summary only; play runs the scripts in the VM, the automap's
    /// stitched areas are a QoL item). <c>noWrapOffMap</c> from
    /// <see cref="NoWrapScripts"/>. Names from <see cref="SotsbAreaNames"/>.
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
            Name = SotsbAreaNames.Area(id),
            Views = views,
            Script = KeyRef.Of(ResourceKey.Script(id)),
            Maps = maps,
            NoWrapOffMap = NoWrapScripts.Contains(id),
            Notes = notes.Count > 0 ? string.Join("; ", notes) : null,
        };
    }
}
