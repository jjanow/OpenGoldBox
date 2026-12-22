using System.Buffers.Binary;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Cok;

/// <summary>
/// Champions of Krynn's original save files ↔ the engine save (docs/module-format.md section 15; docs/re/cok-save.md):
/// the three VM regions <c>ecl-cok-1.2</c> saves, the position, the script key ($4BF2, <b>no script bytes</b>), the
/// party (409-byte <c>.SAV</c> with <see cref="PorRecordFields.CokCreature"/>'s fields, 63-byte items from <c>.STF</c>
/// kept raw (the layout is Curse's, cok-items.md), 9-byte effects from <c>.SFX</c>) and the rest of <c>SAVGAMx.DAT</c> in
/// <see cref="EngineSaveDocument.Cok"/> (SotSB's layout block). <see cref="ToOriginalFiles"/> writes the original files
/// again byte for byte. SotSB's <c>SotsbEngineSave</c> with CoK's profile and record sizes.
/// </summary>
public static class CokEngineSave
{
    /// <summary>True when a save belongs to CoK's VM profile.</summary>
    public static bool IsCok(EngineSaveDocument save) => save.Vm == EclProfiles.Cok12Name;

    /// <summary>
    /// Converts an original save: <paramref name="savgam"/> (5,469 bytes) and the party's files, read by
    /// <paramref name="readFile"/> (file name → bytes, null when absent; a missing <c>.SAV</c> is skipped, as the loader
    /// tests the file first). The script is a key only; its disk is $7F12's low byte (the loader's DS:5782).
    /// </summary>
    public static EngineSaveDocument FromOriginal(byte[] savgam, Func<string, byte[]?>? readFile, SaveModuleRef module,
        SourceRef? source = null)
    {
        var sg = new CokSaveGame(savgam);
        var profile = EclProfiles.Cok12;
        List<SavedCharacter>? party = null;
        if (readFile is not null)
        {
            party = [];
            foreach (var stem in sg.PartyFileStems)
            {
                if (readFile(stem + CokSaveGame.RecordExtension) is not { } sav)
                    continue;
                var (items, itemsTail) = PorEngineSave.Split(readFile(stem + CokSaveGame.ItemExtension), CokSaveGame.ItemFileRecordSize);
                var (effects, effectsTail) = PorEngineSave.Split(readFile(stem + CokSaveGame.EffectExtension), CokSaveGame.EffectFileRecordSize);
                party.Add(new SavedCharacter
                {
                    Stem = stem,
                    Fields = sav.Length == CokSaveGame.RecordFileSize ? PorRecordFields.CokCreature.Decode(sav) : null,
                    Raw = sav,
                    Items = items?.Select(r => new RecordDocument { Raw = [.. r] }).ToList(),
                    Effects = effects?.Select(r => new RecordDocument { Fields = PorRecordFields.Effect.Decode(r), Raw = [.. r] }).ToList(),
                    ItemsTrailing = itemsTail,
                    EffectsTrailing = effectsTail,
                });
            }
        }
        string? slot = SlotOfFile(source?.Container)
            ?? (sg.PartyFileStems.FirstOrDefault() is { Length: 8 } s && s.StartsWith("CHRDAT", StringComparison.Ordinal)
                && s[6] is >= 'A' and <= 'J' ? s[6].ToString() : null);
        var p = sg.Position;
        return new EngineSaveDocument
        {
            FormatVersion = EngineSaveDocument.CurrentFormatVersion,
            Module = module,
            Vm = profile.Name,
            Memory = [.. profile.Regions.Where(r => r.Saved)
                .Select(r => new SavedRegion { Name = r.Name, Start = r.Start, CellBits = r.CellBits, Cells = sg.Region(r.Name) })],
            Position = new SavedPosition { X = p[0], Y = p[1], Facing = p[2], WallAhead = p[3], EventByte = p[4] },
            Script = new SavedScript { Key = KeyRef.Of(ResourceKey.Script(sg.ScriptId)), Disk = sg.DiskCell, MatchesModule = null },
            Party = party,
            Clock = null,
            Cok = new SotsbSaveLayout
            {
                Slot = slot,
                Disk = sg.Disk,
                PreviousMode = sg.PreviousMode,
                Mode = sg.Mode,
                WallSets = [.. sg.WallSets.Select(w => new CotabWallSetSlot { Id = w.Id, Slot = w.Slot })],
                PartySize = sg.PartySize,
                NameSlots = sg.NameSlots,
            },
            Source = source,
        };
    }

    /// <summary>Converts the save the files in <paramref name="folders"/> hold (party files: first folder that has them, any case).</summary>
    public static EngineSaveDocument FromFolders(byte[] savgam, string? fileName, SaveModuleRef module, params string[] folders)
    {
        var maps = folders.Where(Directory.Exists)
            .Select(d => Directory.EnumerateFiles(d)
                .GroupBy(f => Path.GetFileName(f).ToUpperInvariant())
                .ToDictionary(g => g.Key, g => g.First()))
            .ToList();
        byte[]? Read(string name) =>
            maps.Select(m => m.TryGetValue(name.ToUpperInvariant(), out var path) ? path : null).FirstOrDefault(path => path is not null)
                is { } path ? File.ReadAllBytes(path) : null;
        return FromOriginal(savgam, Read, module,
            fileName is null ? null : new SourceRef { Container = Path.GetFileName(fileName).ToUpperInvariant() });
    }

    /// <summary>
    /// The importer's step: one engine save <c>saves/&lt;x&gt;.json</c> per 5,469-byte <c>SAVGAMx.DAT</c> (x = A..J) in
    /// <paramref name="gameDir"/>, the party files read from the same folder (the shipped party: <c>saves/a.json</c>).
    /// Call it after the manifest is saved in <paramref name="outDir"/> (the identity reads it). Returns the number written.
    /// </summary>
    public static int WriteShipped(string gameDir, string outDir)
    {
        var identity = PorEngineSave.Identity(ModuleResolver.Open(outDir));
        int n = 0;
        foreach (var path in Directory.EnumerateFiles(gameDir).Order(StringComparer.Ordinal))
        {
            var file = Path.GetFileName(path).ToUpperInvariant();
            if (SlotOfFile(file) is not { } slot)
                continue;
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length != CokSaveGame.Size)
                continue; // another size: not a CoK v1.2 save
            var save = FromFolders(bytes, file, identity, gameDir);
            var target = Path.Combine(outDir, "saves", PorEngineSave.FileName(slot[0]));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            ModuleJson.Write(target, save);
            n++;
        }
        return n;
    }

    /// <summary>The importer's inputs step (as SotSB's): the shipped save's files (<c>SAVGAMx.DAT</c>, <c>CHRDAT*</c>) are
    /// read inputs only; <see cref="WriteShipped"/> writes the engine save from them after the manifest.</summary>
    internal static void MarkInputs(DaxImport im, string gameDir)
    {
        foreach (var path in Directory.EnumerateFiles(gameDir).Order(StringComparer.Ordinal))
        {
            var file = Path.GetFileName(path).ToUpperInvariant();
            if (!(file.StartsWith("SAVGAM", StringComparison.Ordinal) && file.EndsWith(".DAT", StringComparison.Ordinal))
                && !file.StartsWith("CHRDAT", StringComparison.Ordinal))
                continue;
            im.Read.Add(file);
            im.Report.Saves++;
        }
    }

    /// <summary>The <c>SAVGAMx.DAT</c> bytes of a save (the name slots as stored, unless <paramref name="letter"/> renames the set).</summary>
    public static byte[] ToSavgam(EngineSaveDocument save, char? letter = null)
    {
        var c = Layout(save);
        var d = new byte[CokSaveGame.Size];
        d[CokSaveGame.OffDisk] = (byte)c.Disk;
        foreach (var r in save.Memory)
        {
            if (r.Cells.Length != CokSaveGame.RegionSize(r.Name))
                throw new FormatException($"engine save region {r.Name} is {r.Cells.Length} bytes, expected {CokSaveGame.RegionSize(r.Name)}");
            r.Cells.CopyTo(d, CokSaveGame.RegionOffset(r.Name));
        }
        var p = save.Position;
        d[CokSaveGame.OffPosition] = (byte)p.X;
        d[CokSaveGame.OffPosition + 1] = (byte)p.Y;
        d[CokSaveGame.OffPosition + 2] = (byte)p.Facing;
        d[CokSaveGame.OffPosition + 3] = (byte)p.WallAhead;
        d[CokSaveGame.OffPosition + 4] = (byte)p.EventByte;
        d[CokSaveGame.OffPreviousMode] = (byte)c.PreviousMode;
        d[CokSaveGame.OffMode] = (byte)c.Mode;
        if (c.WallSets.Count != 3)
            throw new FormatException($"engine save has {c.WallSets.Count} wall-set slots, CoK's save holds 3");
        for (int k = 0; k < 3; k++)
        {
            int o = CokSaveGame.OffWallSets + 4 * k;
            BinaryPrimitives.WriteInt16LittleEndian(d.AsSpan(o), (short)c.WallSets[k].Id);
            BinaryPrimitives.WriteInt16LittleEndian(d.AsSpan(o + 2), (short)c.WallSets[k].Slot);
        }
        d[CokSaveGame.OffPartySize] = (byte)c.PartySize;
        if (!Renames(c, letter) && c.NameSlots is { } names)
        {
            if (names.Length != CokSaveGame.Size - CokSaveGame.OffNames)
                throw new FormatException($"engine save name slots are {names.Length} bytes, expected {CokSaveGame.Size - CokSaveGame.OffNames}");
            names.CopyTo(d, CokSaveGame.OffNames);
        }
        else
        {
            char slot = letter ?? (c.Slot is { Length: 1 } s ? s[0] : 'A');
            for (int i = 0; i < Math.Min(c.PartySize, 8); i++)
            {
                var stem = CokSaveGame.Stem(slot, i + 1);
                int o = CokSaveGame.OffNames + CokSaveGame.NameSlotSize * i;
                d[o] = (byte)stem.Length;
                System.Text.Encoding.ASCII.GetBytes(stem).CopyTo(d, o + 1);
            }
        }
        return d;
    }

    /// <summary>
    /// The original files of a save, name → bytes: <c>SAVGAMx.DAT</c> and per member <c>.SAV</c>, plus <c>.STF</c> and
    /// <c>.SFX</c> when the member has them (the writer <c>tpov_009e:0bed</c> leaves out an empty list's file). Named
    /// after the stored stems, or after slot <paramref name="letter"/> when it differs from the save's own.
    /// </summary>
    public static IReadOnlyList<(string Name, byte[] Bytes)> ToOriginalFiles(EngineSaveDocument save, char? letter = null)
    {
        var c = Layout(save);
        bool rename = Renames(c, letter);
        char slot = letter ?? (c.Slot is { Length: 1 } s ? s[0] : throw new FormatException("engine save has no slot letter: give one"));
        var files = new List<(string, byte[])> { (CokSaveGame.FileName(slot), ToSavgam(save, letter)) };
        var party = save.Party ?? [];
        for (int i = 0; i < party.Count && i < 8; i++)
        {
            var m = party[i];
            var stem = !rename && m.Stem is { } st ? st : CokSaveGame.Stem(slot, i + 1);
            files.Add((stem + CokSaveGame.RecordExtension, m.Raw));
            if (m.Items is { } items)
                files.Add((stem + CokSaveGame.ItemExtension, [.. items.SelectMany(r => r.Raw), .. m.ItemsTrailing ?? []]));
            if (m.Effects is { } effects)
                files.Add((stem + CokSaveGame.EffectExtension, [.. effects.SelectMany(r => r.Raw), .. m.EffectsTrailing ?? []]));
        }
        return files;
    }

    private static SotsbSaveLayout Layout(EngineSaveDocument save) =>
        IsCok(save) ? save.Cok ?? throw new FormatException("engine save has no CoK layout block (cok)")
                    : throw new FormatException($"engine save is for VM profile {save.Vm}, not {EclProfiles.Cok12Name}");

    private static bool Renames(SotsbSaveLayout c, char? letter) =>
        letter is { } l && !string.Equals(c.Slot, char.ToUpperInvariant(l).ToString(), StringComparison.Ordinal);

    private static string? SlotOfFile(string? name) =>
        name is { Length: 11 } n && n.StartsWith("SAVGAM", StringComparison.OrdinalIgnoreCase) && n.EndsWith(".DAT", StringComparison.OrdinalIgnoreCase)
            && char.ToUpperInvariant(n[6]) is >= 'A' and <= 'J' and var ch ? ch.ToString() : null;
}
