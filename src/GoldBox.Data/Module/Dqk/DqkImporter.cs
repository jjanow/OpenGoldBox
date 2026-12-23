using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Dqk;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Dqk;

/// <summary>
/// The Dark Queen of Krynn (DOS) → module, the content part (docs/re/survey-dqk.md, docs/re/dqk-ecl.md): scripts, maps of
/// their own size and areas under <c>ecl-dqk-1.1</c>, the monsters (414-byte records,
/// <see cref="PorRecordFields.DqkCreature"/>) with their item and effect lists, the item templates and types, and INV's
/// names; the program's tables, messages and names by <see cref="DqkProgramImport"/>; the art by <see cref="DqkArtImport"/>, the
/// sound by <see cref="DqkSound"/>, the shipped save by <see cref="DqkEngineSave"/>. Every kind is bank 0. No host plays it
/// yet; <see cref="GameModule.Playable"/> refuses the handler set.
/// </summary>
public static class DqkImporter
{
    private static EclProfile Vm => EclProfiles.Dqk11;

    public static PorImportReport Import(string gameDir, string outDir)
    {
        var detected = GameDetector.Require(gameDir, GameProfiles.Dqk);
        if (Directory.Exists(outDir) && Directory.EnumerateFileSystemEntries(outDir).Any())
            throw new IOException($"{outDir} is not empty; the importer writes only into a new or empty folder");
        Directory.CreateDirectory(outDir);
        var files = new DqkFiles(gameDir);
        var report = new PorImportReport();
        string Out(string rel) => Path.Combine(outDir, rel.Replace('/', Path.DirectorySeparatorChar));
        foreach (var name in (string[])["ECL.GLB", "GEO.GLB", "MONCHA.GLB", "ITEM.DAT", "ITEMS.DAT", DqkFiles.Program])
        {
            if (DqkFiles.Find(gameDir, name) is not { } path)
                report.Warnings.Add($"{name} is missing: the parts of the game it holds cannot be played");
            else
                report.Inputs.Add(new ModuleInput { File = name, Sha256 = PorImporter.Sha256(path) });
        }

        foreach (int id in files.MapIds)
        {
            ModuleJson.Write(Out(ResourceKey.Map(id).RelativePath(".json")), Map(files, id));
            report.Maps++;
        }
        var mapDisk = files.MapIds.ToDictionary(id => id, _ => 1);
        foreach (int id in files.ScriptIds)
        {
            var block = files.LoadBlock(1, id)!;
            var key = ResourceKey.Script(id);
            Directory.CreateDirectory(Path.GetDirectoryName(Out(key.RelativePath(".ecl")))!);
            File.WriteAllBytes(Out(key.RelativePath(".ecl")), block);
            ModuleJson.Write(Out(key.RelativePath(".json")), new ScriptSidecar // no prefix before the bytecode
            {
                Prefix = [],
                Meta = new ResourceMeta { Disk = 1 },
                Source = new SourceRef { Container = "ECL.GLB", Block = id },
            });
            report.Scripts++;
            ModuleJson.Write(Out(ResourceKey.Area(id).RelativePath(".json")), Area(id, block, mapDisk));
            report.Areas++;
        }
        Monsters(new DqkGameDirectory(gameDir), report, Out);
        Items(files, report, Out);
        SpecialItems(files, report, Out);
        DqkProgramImport.Write(files, report, Out);
        DqkSound.Write(files, report, Out);
        DqkArtImport.Write(files, report, Out);

        new ModuleManifest
        {
            FormatVersion = ModuleManifest.CurrentFormatVersion,
            Id = GameProfiles.Dqk.Id,
            Title = GameProfiles.Dqk.Title,
            Kind = "game",
            Game = GameProfiles.Dqk.Id,
            Rules = GameProfiles.Dqk.Rules,
            Vm = Vm.Name,
            Art = new ModuleArt { Variants = ["dos"] },
            Source = new ModuleSource
            {
                Importer = PorImporter.ImporterName,
                Game = GameProfiles.Dqk.Id,
                Platform = "dos",
                Release = detected.Release,
                Inputs = report.Inputs,
            },
        }.Save(outDir);
        DqkEngineSave.WriteShipped(files, outDir, report);
        Patches.ScriptPatches.Report(report, outDir, detected.Release);
        return report;
    }

    /// <summary>GEO.GLB's map: 8 header bytes (height, width, six <c>[?]</c>), then the planes.</summary>
    private static MapDocument Map(DqkFiles files, int id)
    {
        var m = files.Map(id)!;
        byte[] block = [(byte)m.Height, (byte)m.Width, .. m.Header, .. m.Planes];
        return PorModuleCodec.MapFromPlanes(block, 8, m.Width, m.Height, 1, new SourceRef { Container = "GEO.GLB", Block = id });
    }

    private static AreaDocument Area(int id, byte[] block, Dictionary<int, int> mapDisk)
    {
        var (maps, computed, unresolved) = PorImporter.LoadedMaps(new EclAnalysis(block, Vm), 1, mapDisk, ushort.MaxValue);
        var notes = new List<string>();
        if (unresolved.Count > 0)
            notes.Add("LOADFILES with a computed map operand not fixed by the code before it (" +
                      string.Join(", ", unresolved.Select(i => $"${i.Address:X4} [${i.Operands[0].Word:X4}]")) + "): maps may miss what it loads");
        else if (computed)
            notes.Add("maps includes the values of computed LOADFILES operands, found from the code before them");
        if (maps.Count == 0 && !computed)
            notes.Add("loads no map: keeps the map of the script that started it, or draws the overland picture");
        return new AreaDocument
        {
            Id = id,
            Name = DqkAreaNames.Area(id) ?? $"Script {id}", // our own short names (DqkAreaNames)
            Views = maps.Count > 0 || computed ? ["3d"] : [],
            Script = KeyRef.Of(ResourceKey.Script(id)),
            Maps = maps,
            NoWrapOffMap = false,
            Notes = notes.Count > 0 ? string.Join("; ", notes) : null,
        };
    }

    private static void Monsters(DqkGameDirectory game, PorImportReport report, Func<string, string> output)
    {
        foreach (int id in game.Files.MonsterIds)
        {
            if (game.Monster(1, id) is not { } m)
            {
                report.Warnings.Add($"MONCHA.GLB monster {id} does not fit its own counts: left out");
                continue;
            }
            var source = new SourceRef { Container = "MONCHA.GLB", Block = id };
            int counted = DqkRecord.Size + 2 + m.Effects.Count * DqkRecord.FileEffectSize + m.Items.Count * DqkRecord.FileItemSize;
            if (game.Files.MonsterBlock(id)!.AsSpan(counted).ContainsAnyExcept((byte)0))
                report.Notes.Add($"MONCHA.GLB monster {id} has bytes past its counted effects and items, which the program skips");
            KeyRef? List(ResourceKey key, IReadOnlyList<byte[]> records, RecordFieldCodec codec)
            {
                if (records.Count == 0)
                    return null;
                ModuleJson.Write(output(key.RelativePath(".json")), PorModuleCodec.RecordList([.. records.SelectMany(r => r)], codec, source));
                return KeyRef.Of(key);
            }
            var items = List(ResourceKey.ItemList(0, id), m.Items, PorRecordFields.PodItem);
            var effects = List(ResourceKey.EffectList(0, id), m.Effects, PorRecordFields.Effect);
            report.ItemLists += items is null ? 0 : 1;
            report.EffectLists += effects is null ? 0 : 1;
            ModuleJson.Write(output(ResourceKey.Monster(0, id).RelativePath(".json")), new MonsterDocument
            {
                Fields = PorRecordFields.DqkCreature.Decode(m.Record), Raw = m.Record, Items = items, Effects = effects, Source = source,
            });
            report.Monsters++;
        }
    }

    /// <summary>ITEM.DAT → <see cref="Pod.PodImporter.ItemTemplatesPath"/> in Pools' field order (an unused id keeps its
    /// 0xFF type); ITEMS.DAT → <c>records/itemTypes.json</c>.</summary>
    private static void Items(DqkFiles files, PorImportReport report, Func<string, string> output)
    {
        if (files.Read("ITEM.DAT") is { } templates)
        {
            const int size = DqkRecord.FileItemSize;
            var block = new byte[templates.Length / size * size];
            for (int at = 0; at < block.Length; at += size)
                DqkRecord.TemplateFromFile(templates.AsSpan(at, size)).CopyTo(block, at);
            ModuleJson.Write(output(Pod.PodImporter.ItemTemplatesPath),
                PorModuleCodec.RecordList(block, PorRecordFields.PodItem, new SourceRef { Container = "ITEM.DAT", Block = 0 }));
            report.Notes.Add($"item templates: {block.Length / size} records of 17 bytes → {Pod.PodImporter.ItemTemplatesPath}");
        }
        if (files.Read("ITEMS.DAT") is { } types)
        {
            var doc = PorModuleCodec.ItemTypes(types, headerSize: 0) with { Source = new SourceRef { Container = "ITEMS.DAT", Block = 0 } };
            ModuleJson.Write(output(ItemTypesDocument.RelativePath), doc);
            report.ItemTypes = doc.Types.Count;
        }
    }

    private static void SpecialItems(DqkFiles files, PorImportReport report, Func<string, string> output)
    {
        if (files.Read(DqkFiles.Program) is not { } exe || DqkSpecialItems.Read(exe) is not { } names)
        {
            report.Notes.Add($"{DqkFiles.Program}'s special item names not found: {SpecialItemsDocument.RelativePath} not written");
            return;
        }
        ModuleJson.Write(output(SpecialItemsDocument.RelativePath),
            new SpecialItemsDocument { FirstCell = DqkSpecialItems.FirstCell, Names = [.. names] });
        report.RulesTables++;
    }

    /// <summary>Checks the module against the folder: every script, map, monster and item block rebuilds byte for byte.</summary>
    public static RoundTripReport Check(DqkFiles files, GameModule module)
    {
        var r = new RoundTripReport();
        void Same(string what, string kind, byte[]? rebuilt, byte[]? original)
        {
            r.Count(kind);
            if (rebuilt is null || original is null || !rebuilt.AsSpan().SequenceEqual(original))
                r.Mismatches.Add($"{what}: differs from the original");
        }
        foreach (int id in files.ScriptIds)
            Same($"ECL.GLB {id}", "ECL", module.OriginalBlock(1, id), files.LoadBlock(1, id));
        foreach (int id in files.MapIds)
            Same($"GEO.GLB {id}", "GEO", module.OriginalMapDocument(id) is { } m ? PorModuleCodec.GeoBlock(m) : null, files.Library("GEO.GLB")!.Entry(id));
        foreach (int id in files.MonsterIds)
        {
            byte[]? built = null;
            if (module.Monster(1, id) is { } m)
            {
                built = [.. m.Record, (byte)m.Effects.Count, (byte)m.Items.Count, .. m.Effects.SelectMany(e => e[..DqkRecord.FileEffectSize]),
                    .. m.Items.SelectMany(i => DqkRecord.TemplateToFile(i))];
                if (module.MonsterDocument(1, id)!.Fields is { } f && !PorRecordFields.DqkCreature.Encode(f, m.Record).AsSpan().SequenceEqual(m.Record))
                    r.Mismatches.Add($"MONCHA.GLB {id}: fields do not encode back to the raw bytes");
            }
            // Up to what the block's counts say; the padding, and monster 27's uncounted item, are not carried.
            var block = files.MonsterBlock(id)!;
            Same($"MONCHA.GLB {id}", "MONCHA", built, built?.Length <= block.Length ? block[..built!.Length] : block);
        }
        if (files.Read("ITEM.DAT") is { } templates)
            Same("ITEM.DAT", "ITEM", module.Modules.File(Pod.PodImporter.ItemTemplatesPath) is { } t
                ? [.. PorModuleCodec.Records(ModuleJson.Read<RecordListDocument>(t)).SelectMany(x => DqkRecord.TemplateToFile(x))] : null, templates);
        if (files.Read("ITEMS.DAT") is { } types)
            Same("ITEMS.DAT", "ITEMS", module.ItemTypesDocument() is { } d ? PorModuleCodec.ItemsFile(d) : null, types);
        return r;
    }
}

/// <summary>
/// The names INV lists (docs/re/dqk-ecl.md section 8): forty far pointers (v1.1: DS:78C8) with their C strings right behind
/// them. Found by that shape, so v1.0 and the German release read too.
/// </summary>
public static class DqkSpecialItems
{
    public const int Count = 40;

    /// <summary>Special item 0's flag cell; item k's is this + k.</summary>
    public const int FirstCell = 0x006F;

    public static IReadOnlyList<string>? Read(ReadOnlySpan<byte> exe)
    {
        const int table = Count * 4;
        for (int at = 0; at + table < exe.Length; at++)
        {
            int first = exe[at] | exe[at + 1] << 8, segment = exe[at + 2] | exe[at + 3] << 8, text = at + table;
            var names = new List<string>();
            while (names.Count < Count)
            {
                int p = at + names.Count * 4;
                if ((exe[p] | exe[p + 1] << 8) != first + text - (at + table) || (exe[p + 2] | exe[p + 3] << 8) != segment)
                    break;
                int end = exe[text..].IndexOf((byte)0);
                if (end < 1)
                    break;
                names.Add(System.Text.Encoding.Latin1.GetString(exe.Slice(text, end)));
                text += end + 1;
            }
            if (names.Count == Count)
                return names;
        }
        return null;
    }
}
