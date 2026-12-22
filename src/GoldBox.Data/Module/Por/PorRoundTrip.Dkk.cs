using GoldBox.Core.Ecl;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Pod;

namespace GoldBox.Data.Module.Por;

public static partial class PorRoundTrip
{
    /// <summary>
    /// Death Knights' own blocks: every MON1CHA and MON1WIZ block from the module's joined records (byte for byte, but for the
    /// caster pointer 0xC2-0xC5 of a monster without a MON1WIZ block, which the loader <c>tpov_005a:19a2</c> clears too),
    /// ITEM0's templates, and the shipped saves with their member and vault files.
    /// </summary>
    private static void CheckDkk(DkkGameDirectory game, GameModule module, RoundTripReport r)
    {
        void Compare(string what, byte[]? rebuilt, byte[] original, string kind)
        {
            r.Count(kind);
            if (rebuilt is null)
                r.Mismatches.Add($"{what}: missing in the module");
            else if (!rebuilt.AsSpan().SequenceEqual(original))
                r.Mismatches.Add($"{what}: {rebuilt.Length} bytes rebuilt, {original.Length} original, first difference at {FirstDiff(rebuilt, original)}");
        }

        var wiz = game.Dax("MON1WIZ.DAX");
        var seen = new HashSet<int>();
        foreach (var e in game.Dax("MON1CHA.DAX")?.Entries ?? [])
        {
            seen.Add(e.Id);
            var original = game.Dax("MON1CHA.DAX")!.Block(e.Id)!;
            if (wiz?.Contains(e.Id) != true)
                original.AsSpan(DkkRecord.CasterPointer, 4).Clear();
            var parts = module.Monster(1, e.Id) is { } m ? DkkRecord.Split(m.Record) : default;
            Compare($"MON1CHA block {e.Id} split", parts.Character, original, "MONCHA (split)");
            if (wiz?.Block(e.Id) is { } w)
                Compare($"MON1WIZ block {e.Id}", parts.Caster, w, "MONWIZ");
            else if (parts.Caster is not null)
                r.Mismatches.Add($"MON1WIZ block {e.Id}: a caster part the game does not have");
        }
        foreach (var e in wiz?.Entries ?? [])
            if (!seen.Contains(e.Id))
                r.Mismatches.Add($"MON1WIZ block {e.Id}: no MON1CHA block to join");

        if (game.ItemTemplates() is { } templates)
        {
            var doc = module.Modules.Main.File(PodImporter.ItemTemplatesPath) is { } tp ? ModuleJson.Read<RecordListDocument>(tp) : null;
            Compare("ITEM0 block 1", doc is null ? null : PorModuleCodec.Block(doc), templates, "ITEM0");
            foreach (var (rec, i) in doc?.Records.Select((x, i) => (x, i)) ?? [])
                if (rec.Fields is null || !PorRecordFields.PodItem.Encode(rec.Fields, rec.Raw).AsSpan().SequenceEqual(rec.Raw))
                    r.Mismatches.Add($"ITEM0 record {i}: fields do not encode back to the raw bytes");
        }

        foreach (var path in Directory.EnumerateFiles(game.Root).Order(StringComparer.Ordinal))
        {
            var file = Path.GetFileName(path).ToUpperInvariant();
            if (DkkSaveGame.SlotOfFile(file) is not { } slot || File.ReadAllBytes(path) is not { Length: DkkSaveGame.Size } pty)
                continue;
            var json = module.SaveFolder is { } sf ? Path.Combine(sf, PorEngineSave.FileName(slot)) : null;
            if (json is null || !File.Exists(json))
            {
                try
                {
                    DkkEngineSave.FromFolders(pty, file, new SaveModuleRef { Id = "", Version = "" }, game.Root);
                }
                catch (FormatException)
                {
                    continue; // a damaged save: the importer leaves it out with a warning
                }
                r.Count("ENGINE SAVE");
                r.Mismatches.Add($"engine save of {file}: missing in the module");
                continue;
            }
            var rebuilt = DkkEngineSave.ToOriginalFiles(PorEngineSave.Read(json)).ToDictionary(f => f.Name, f => f.Bytes);
            string[] extensions = [DkkSaveGame.RecordExtension, DkkSaveGame.CasterExtension, DkkSaveGame.ItemExtension, DkkSaveGame.EffectExtension];
            // The files the game folder has for this save, and the files written back: the same set, the same bytes.
            var names = new DkkSaveGame(pty).PartyFileStems.SelectMany(s => extensions.Select(x => s + x))
                .Append(file).Append(PodVault.FileName(slot)).Where(n => game.Find(n) is not null).Union(rebuilt.Keys);
            foreach (var name in names)
                Compare($"engine save {Path.GetFileName(json)}, {name}", rebuilt.GetValueOrDefault(name),
                    game.Find(name) is { } o ? File.ReadAllBytes(o) : [], "ENGINE SAVE");
        }
    }
}
