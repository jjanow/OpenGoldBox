using System.Security.Cryptography;
using GoldBox.Core.Ecl;
using GoldBox.Data.Dax;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Data.Module.Por;

/// <summary>What an import wrote and found.</summary>
public sealed class PorImportReport
{
    public int Scripts { get; set; }
    public int Maps { get; set; }
    public int Areas { get; set; }
    public int Monsters { get; set; }
    public int ItemLists { get; set; }
    public int EffectLists { get; set; }
    public int TreasureLists { get; set; }
    public int ItemTypes { get; set; }
    public int Pictures { get; set; }
    public int ArtData { get; set; }
    public int Texts { get; set; }
    /// <summary>Decoded rules files written (rules/spells.json …, section 12).</summary>
    public int RulesTables { get; set; }
    /// <summary>Original save files read (<c>SAVGAM?.DAT</c>, <c>CHRDAT*</c>): manifest inputs, held as engine saves.</summary>
    public int Saves { get; set; }
    /// <summary>Engine saves written (<c>saves/&lt;slot&gt;.json</c>, one per <c>SAVGAMx.DAT</c>).</summary>
    public int EngineSaves { get; set; }
    /// <summary><c>rules/overland.json</c> was written.</summary>
    public bool Overland { get; set; }
    /// <summary><c>audio/dos/pcsound.json</c> was written (the program's sound driver, docs/re/sound.md).</summary>
    public bool Sound { get; set; }
    /// <summary>Files the folder should hold and does not (a missing <c>ECL2.DAX</c>): the import goes on without them.</summary>
    public List<string> Warnings { get; } = [];
    /// <summary>Per disk: ids that are both a <c>MON&lt;d&gt;ITM</c> block and an <c>ITEM&lt;d&gt;</c> block (section 16).</summary>
    public SortedDictionary<int, List<int>> ItemIdCollisions { get; } = [];
    /// <summary>Colliding ids whose two blocks hold different bytes.</summary>
    public int CollisionsWithDifferentContent { get; set; }
    public List<string> Notes { get; } = [];
    /// <summary>The script and map repairs of this game and whether each fits this copy (also told in <see cref="Notes"/>).</summary>
    public List<Patches.PatchResult> Patches { get; } = [];
    public List<ModuleInput> Inputs { get; } = [];
    /// <summary>The Amiga art overlay, when an Amiga folder was given.</summary>
    public PorAmigaReport? Amiga { get; set; }
}

/// <summary>
/// Pool of Radiance (DOS) → module (docs/module-format.md section 16): scripts, maps, areas, monsters with their item and
/// effect lists, placed treasure, the item types, the program's tables (<c>rules/program.json</c>) and texts
/// (<c>text/en.json</c>), the DOS art and the shipped saves. The engine and the Client then need no game folder.
/// </summary>
public static class PorImporter
{
    public const string ImporterName = "GoldBox.Importer 0.7.46"; // 0.7.46 (s84): game detection, manifest game

    /// <summary>VM $6E12 (DS:5376): the disk LOADFILES reads GEO&lt;d&gt; from.</summary>
    private const ushort DiskCell = 0x6E12;

    /// <summary>Program rule (GAME.OVR 0x2EC5D): while script 0 or 10 runs, off-map squares read 0 instead of wrapping.</summary>
    private static readonly int[] NoWrapScripts = [0, 10];

    /// <summary>
    /// DAX files that are not art (imported as scripts, maps and records above): name + disk digit. PoD adds ITEM0 (its
    /// item templates, records) and MUSIC / ZOUNDS (its sound, imported by <c>PodProgramImport</c>); no other game has them.
    /// </summary>
    private static readonly System.Text.RegularExpressions.Regex NotArt =
        new(@"^(ECL[1-8]|GEO[1-8]|ITEM[0-8]|MON[1-8](CHA|ITM|SPC)|MUSIC|ZOUNDS)$");

    /// <summary>True for a DAX name (no extension) imported as scripts, maps or records rather than art.</summary>
    public static bool IsNotArt(string name) => NotArt.IsMatch(name);


    /// <summary>
    /// Imports <paramref name="gameDir"/> into <paramref name="outDir"/>, which must not exist or be empty (nothing is
    /// overwritten or deleted). <paramref name="amigaDir"/>, when given, holds the unpacked Amiga v1.0 disks
    /// (<c>program</c> and the data files): their art becomes the <c>art/amiga</c> overlay (<see cref="PorAmigaArt"/>).
    /// </summary>
    public static PorImportReport Import(string gameDir, string outDir, string? amigaDir = null)
    {
        var game = new PorGameDirectory(gameDir);
        if (!game.EclFiles().Any())
            throw new FileNotFoundException($"{gameDir} has no ECL1..8.DAX: not a Pool of Radiance (DOS) folder");
        // Another Gold Box game's folder has the same files (a Curse folder passed as PoR before s84).
        var detected = GameDetector.Require(gameDir, GameProfiles.Por);
        var im = DaxImport.Begin(game, outDir);
        var report = im.Report;
        var read = im.Read;
        string Out(string rel) => im.Out(rel);

        im.Expect(DaxImport.PerDisk(1, GameProfiles.Por.Disks, "ECL#.DAX", "GEO#.DAX", "MON#CHA.DAX", "WALLDEF#.DAX"));

        // ---- scripts, maps and areas ----
        im.Scripts();
        im.Maps();
        var (scriptDisk, scriptBlocks, mapDisk) = (im.ScriptDisk, im.ScriptBlocks, im.MapDisk);
        var programData = PorProgramData.Open(game);
        foreach (var (id, block) in scriptBlocks.OrderBy(kv => kv.Key))
        {
            ModuleJson.Write(Out(ResourceKey.Area(id).RelativePath(".json")), Area(id, block, scriptDisk[id], mapDisk, programData));
            report.Areas++;
        }

        // ---- monsters, their item and effect lists, placed treasure ----
        im.Records(PorRecordFields.Creature);

        // ---- item types ----
        if (game.Find("ITEMS") is { } itemsPath)
        {
            var doc = PorModuleCodec.ItemTypes(File.ReadAllBytes(itemsPath));
            ModuleJson.Write(Out(ItemTypesDocument.RelativePath), doc);
            report.ItemTypes = doc.Types.Count;
            read.Add(Path.GetFileName(itemsPath).ToUpperInvariant());
        }
        else
            report.Notes.Add("no ITEMS file: records/itemTypes.json not written");

        // ---- program tables and texts ----
        if (programData is { } program)
        {
            read.Add("START.EXE");
            if (game.Find("GAME.OVR") is not null)
                read.Add("GAME.OVR");
            ModuleJson.Write(Out(ProgramRulesDocument.RelativePath), new ProgramRulesDocument
            {
                DataSegment = program.Ds,
                Offsets = program.Offsets,
                GnomeDefenseNames = program.GnomeDefenseNames?.ToList(),
                View = program.View is { } v ? ViewTablesDocument.From(v) : null,
                Source = new SourceRef { Container = "START.EXE" },
            });
            if (PorRulesTables.Write(outDir, program))
                report.RulesTables = PorRulesTables.Files.Count;
            else
                report.Notes.Add("a rules table was not found: no decoded rules/*.json (the engine reads rules/program.json)");
            ModuleJson.Write(Out(TextDocument.RelativePath), new TextDocument
            {
                Strings = new Dictionary<string, string>(program.Texts.OrderBy(kv => kv.Key, StringComparer.Ordinal)),
                SpellNames = program.SpellNames?.ToList(),
                PagePrompt = program.PagePrompt,
            });
            if (program.Overland is { } overland)
            {
                ModuleJson.Write(Out(OverlandDocument.RelativePath), PorModuleCodec.Overland(overland, program.OverlandOffsets, program.RecoveryOffsets));
                report.Overland = true;
                if (overland.Recovery is null)
                    report.Notes.Add("the land's recovery tables were not found in GAME.OVR's code: rules/overland.json has no \"recovery\" (the recovery after Yarash is skipped)");
            }
            else
                report.Notes.Add("the overland tables were not found in GAME.OVR's code: rules/overland.json not written");
            // The sound driver's data (docs/re/sound.md section 4); the cue table stays in program.json's data segment.
            var cueTable = PorSoundDriver.CueTable(program.Ds);
            if (game.Find("START.EXE") is { } exePath
                && PorSoundDriver.Read(PorProgram.LoadImage(File.ReadAllBytes(exePath)).Image) is { } driver && cueTable is not null)
            {
                ModuleJson.Write(Out(PcSoundDocument.RelativePath), PcSoundDocument.From(driver, cueTable));
                report.Sound = true;
            }
            else
                report.Notes.Add("the sound driver or its cue table was not found in START.EXE: audio/dos/pcsound.json not written");
            report.Texts = program.Texts.Count;
            if (program.Texts.Count == 0)
                report.Notes.Add("GAME.OVR is not the v1.3 overlay: no program texts (the Client uses its own wording)");
        }
        else
            report.Notes.Add("no START.EXE: rules/program.json and text/en.json not written (no fights, no program texts)");

        // ---- art (DOS) ----
        im.Art();

        // ---- art (Amiga overlay) ----
        if (amigaDir is not null)
            report.Amiga = PorAmigaArt.Import(amigaDir, outDir);

        // ---- shipped saves: inputs only; the module holds them as engine saves (written after the manifest, since they
        // name the module's content hash), which rebuild the original files byte for byte ----
        foreach (var path in Directory.EnumerateFiles(gameDir).Order(StringComparer.Ordinal))
        {
            var file = Path.GetFileName(path).ToUpperInvariant();
            if (!(file.StartsWith("SAVGAM", StringComparison.Ordinal) && file.EndsWith(".DAT", StringComparison.Ordinal))
                && !file.StartsWith("CHRDAT", StringComparison.Ordinal))
                continue;
            read.Add(file);
            report.Saves++;
        }

        // ---- manifest ----
        im.Inputs();
        if (report.Amiga is { } amiga)
            report.Inputs.AddRange(amiga.Inputs);
        var manifest = new ModuleManifest
        {
            FormatVersion = ModuleManifest.CurrentFormatVersion,
            Id = "por",
            Title = "Pool of Radiance",
            Kind = "game",
            Game = GameProfiles.Por.Id,
            // The engine's profiles are for v1.3; another release imports with the same profiles (release null).
            Rules = "por-1.3",
            Vm = "ecl-por-1.3",
            Art = report.Amiga is null
                ? new ModuleArt { Variants = ["dos"] }
                : new ModuleArt { Variants = ["dos", PorAmigaArt.Variant], Defaults = PorAmigaArt.BestDefaults() },
            Source = new ModuleSource
            {
                Importer = ImporterName,
                Game = "por",
                Platform = "dos",
                Release = detected.Release,
                Inputs = report.Inputs,
            },
        };
        manifest.Save(outDir);

        // ---- engine saves (section 15): one per shipped SAVGAMx.DAT, converted with its party files ----
        var identity = PorEngineSave.Identity(ModuleResolver.Open(outDir));
        foreach (var path in Directory.EnumerateFiles(gameDir).Order(StringComparer.Ordinal))
        {
            var file = Path.GetFileName(path).ToUpperInvariant();
            if (!(file.StartsWith("SAVGAM", StringComparison.Ordinal) && file.EndsWith(".DAT", StringComparison.Ordinal)
                  && file.Length == "SAVGAMA.DAT".Length && file[6] is >= 'A' and <= 'J'))
                continue;
            var save = PorEngineSave.FromFolders(File.ReadAllBytes(path), file, identity,
                (disk, id) => scriptDisk.GetValueOrDefault(id) == disk ? scriptBlocks.GetValueOrDefault(id) : null, gameDir);
            PorEngineSave.Write(Out("saves/" + PorEngineSave.FileName(file[6])), save);
            report.EngineSaves++;
            if (save.Script.MatchesModule == false)
                report.Notes.Add($"{file}: its script {save.Script.Key.Id} differs from scripts/0/{save.Script.Key.Id}.ecl (the saved copy wins on load)");
        }
        report.Notes.Add(report.Amiga is null
            ? "no Amiga folder given: DOS art only; manifest start is informational (the engine's PoR start does not read it)"
            : "manifest start is informational (the engine's PoR start does not read it)");
        Patches.ScriptPatches.Report(report, outDir, detected.Release);
        return report;
    }

    internal static string Sha256(string path)
    {
        using var s = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(s));
    }

    /// <summary>
    /// The maps a script's LOADFILES load (docs/module-format.md section 6 <c>maps</c>): the immediate map operands that name a
    /// GEO block on the script's disk, plus the values of computed operands the code before them fixes
    /// (<see cref="EclValueSets"/>), on the script's disk or one an immediate write to <paramref name="diskCell"/> sets on
    /// the way. <c>unresolved</c> lists the computed operands not fixed so.
    /// </summary>
    internal static (List<int> Maps, bool Computed, List<EclInstruction> Unresolved) LoadedMaps(
        EclAnalysis an, int disk, Dictionary<int, int> mapDisk, ushort diskCell)
    {
        var maps = an.Instructions.Values
            .Where(i => i.Op == EclOpcodes.LoadFiles && i.Operands.Count > 0 && !i.Operands[0].IsMemory)
            .Select(i => (int)(i.Operands[0].Word ?? i.Operands[0].Lo))
            .Where(m => m is not (255 or 127) && mapDisk.TryGetValue(m, out var d) && d == disk)
            .Distinct().Order().ToList();
        // Computed map operands: the values the cell can hold there, when the code before the LOADFILES fixes them
        // (EclValueSets); the disk may be switched on the way (PoR $6E12, e.g. block 24 before leaving for 14 or 26).
        var computedAt = an.Instructions.Values
            .Where(i => i.Op == EclOpcodes.LoadFiles && i.Operands.Count > 0 && i.Operands[0].IsMemory && i.Operands[0].Word is not null)
            .OrderBy(i => i.Offset).ToList();
        bool computed = computedAt.Count > 0;
        var unresolved = new List<EclInstruction>();
        foreach (var i in computedAt)
        {
            if (EclValueSets.Before(an, i.Offset, i.Operands[0].Word!.Value) is not { } values)
            {
                unresolved.Add(i);
                continue;
            }
            var disks = new HashSet<int>(EclValueSets.ImmediateWritesBefore(an, i.Offset, diskCell)) { disk };
            maps.AddRange(values.Where(m => m is not (255 or 127) && mapDisk.TryGetValue(m, out var d) && disks.Contains(d)));
        }
        maps = [.. maps.Distinct().Order()];
        return (maps, computed, unresolved);
    }

    /// <summary>
    /// <c>areas/&lt;id&gt;.json</c> for ECL block <paramref name="id"/>: the maps are the immediate LOADFILES map operands on
    /// code reachable from the vectors (<see cref="EclAnalysis"/>) that name a GEO block on the script's own disk
    /// (LOADFILES reads GEO&lt;disk&gt;; computed operands the code before them does not fix are not followed, so an area may
    /// load more: the list is for tools and checks, the script decides at run time).
    /// </summary>
    private static AreaDocument Area(int id, byte[] block, int disk, Dictionary<int, int> mapDisk, PorProgramData? program)
    {
        var (maps, computed, unresolved) = LoadedMaps(new EclAnalysis(block), disk, mapDisk, DiskCell);
        var views = new List<string>();
        if (maps.Count > 0 || computed)
            views.Add("3d");
        // Program rule (GAME.OVR 0x3F28–0x3F99): blocks 25–27 switch to the wilderness view (modes 2–4) when $49E6 = 0.
        AreaOverland? overland = null;
        if (PorOverland.ViewMode(id) is not null)
        {
            views.Add("overland-tiles");
            if (program is { OverlandOffsets: { } at } && PorOverland.Column(program.Ds, at, id) is { } column)
                overland = new AreaOverland { Column = column, Name = PorAreaNames.Wilderness.GetValueOrDefault(id) };
        }
        var notes = new List<string>();
        if (unresolved.Count > 0)
            notes.Add("LOADFILES with a computed map operand not fixed by the code before it (" +
                      string.Join(", ", unresolved.Select(i => $"${i.Address:X4} [${i.Operands[0].Word:X4}]")) +
                      "): maps may miss what it loads (the script decides at run time)");
        else if (computed)
            notes.Add("maps includes the values of computed LOADFILES operands, found from the code before them");
        var name = PorAreaNames.Area(id, maps);
        return new AreaDocument
        {
            Id = id,
            Name = name,
            MapNames = PorAreaNames.MapsOf(name, maps),
            Views = views,
            Script = KeyRef.Of(ResourceKey.Script(id)),
            Maps = maps,
            NoWrapOffMap = NoWrapScripts.Contains(id),
            Overland = overland,
            Notes = notes.Count > 0 ? string.Join("; ", notes) : null,
        };
    }
}
