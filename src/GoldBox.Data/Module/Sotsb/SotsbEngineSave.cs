using System.Buffers.Binary;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Sotsb;

/// <summary>
/// Secret of the Silver Blades' original save files ↔ the engine save (docs/module-format.md section 15, section 16.1;
/// docs/re/sotsb-save.md): the three VM regions <c>ecl-sotsb-1.3</c> saves, the position, the script key ($4BF2,
/// <b>no script bytes</b>: SotSB's loader leaves the script area alone and the area loop reloads the block by id),
/// the party (439-byte <c>.SAV</c>, items from <c>.STF</c> as 67-byte records, effects from <c>.SFX</c>) and the rest of
/// <c>SAVGAMx.DAT</c> in <see cref="EngineSaveDocument.Sotsb"/>. <see cref="ToOriginalFiles"/> writes the original files
/// again byte for byte. No clock view and no field decoding of the record (lane-independent: the raw bytes are kept).
/// </summary>
public static class SotsbEngineSave
{
    /// <summary>True when a save belongs to SotSB's VM profile.</summary>
    public static bool IsSotsb(EngineSaveDocument save) => save.Vm == EclProfiles.Sotsb13Name;

    /// <summary>
    /// Converts an original save: <paramref name="savgam"/> (5,469 bytes) and the party's files, read by
    /// <paramref name="readFile"/> (file name → bytes, null when absent; a missing <c>.SAV</c> is skipped as the loader
    /// does). The script is stored as a key only (<see cref="SavedScript.MatchesModule"/> stays null: there are no
    /// bytes to compare); its disk is the one the loader makes current ($7F12).
    /// </summary>
    public static EngineSaveDocument FromOriginal(byte[] savgam, Func<string, byte[]?>? readFile, SaveModuleRef module,
        SourceRef? source = null)
    {
        var sg = new SotsbSaveGame(savgam);
        var profile = EclProfiles.Sotsb13;
        List<SavedCharacter>? party = null;
        if (readFile is not null)
        {
            party = [];
            foreach (var stem in sg.PartyFileStems)
            {
                if (readFile(stem + SotsbSaveGame.RecordExtension) is not { } sav)
                    continue;
                var (items, itemsTail) = PorEngineSave.Split(readFile(stem + SotsbSaveGame.ItemExtension), SotsbSaveGame.ItemFileRecordSize);
                var (effects, effectsTail) = PorEngineSave.Split(readFile(stem + SotsbSaveGame.EffectExtension), PorRecordFields.Effect.RecordSize);
                party.Add(new SavedCharacter
                {
                    Stem = stem,
                    Fields = null, // the 439-byte record's field codec is not written yet (CreatureLayout.Sotsb is partial)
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
            Sotsb = new SotsbSaveLayout
            {
                Slot = slot,
                Disk = sg.Disk,
                PreviousMode = sg.PreviousMode,
                Mode = sg.Mode,
                WallSets = [.. sg.WallSets.Select(w => new CotabWallSetSlot { Id = w.Id, Slot = w.Slot })],
                PartySize = sg.PartySize,
                NameSlots = sg.NameSlots,
                Vault = readFile?.Invoke(SotsbVault.FileName) is { } vault ? SotsbVault.ToDocument(vault) : null,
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
    /// The importer's step (as CotabImporter's loop): one engine save <c>saves/&lt;x&gt;.json</c> per <c>SAVGAMx.DAT</c>
    /// (x = A..J) in <paramref name="gameDir"/>, the party files read from the same folder. Call it after the manifest
    /// is saved in <paramref name="outDir"/> (the identity reads it). Returns the number of saves written.
    /// </summary>
    public static int WriteShipped(string gameDir, string outDir)
    {
        var identity = PorEngineSave.Identity(ModuleResolver.Open(outDir));
        int n = 0;
        foreach (var path in Directory.EnumerateFiles(gameDir).Order(StringComparer.Ordinal))
        {
            var file = Path.GetFileName(path).ToUpperInvariant();
            if (!(file.StartsWith("SAVGAM", StringComparison.Ordinal) && file.EndsWith(".DAT", StringComparison.Ordinal)
                  && file.Length == "SAVGAMA.DAT".Length && file[6] is >= 'A' and <= 'J'))
                continue;
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length != SotsbSaveGame.Size)
                continue; // not a SotSB save (another size): left out, as the loader would refuse it
            var save = FromFolders(bytes, file, identity, gameDir);
            var target = Path.Combine(outDir, "saves", PorEngineSave.FileName(file[6]));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            ModuleJson.Write(target, save);
            n++;
        }
        return n;
    }

    /// <summary>The <c>SAVGAMx.DAT</c> bytes of a save (the name slots as stored, unless <paramref name="letter"/> renames the set).</summary>
    public static byte[] ToSavgam(EngineSaveDocument save, char? letter = null)
    {
        var c = Layout(save);
        var d = new byte[SotsbSaveGame.Size];
        d[SotsbSaveGame.OffDisk] = (byte)c.Disk;
        foreach (var r in save.Memory)
        {
            if (r.Cells.Length != SotsbSaveGame.RegionSize(r.Name))
                throw new FormatException($"engine save region {r.Name} is {r.Cells.Length} bytes, expected {SotsbSaveGame.RegionSize(r.Name)}");
            r.Cells.CopyTo(d, SotsbSaveGame.RegionOffset(r.Name));
        }
        var p = save.Position;
        d[SotsbSaveGame.OffPosition] = (byte)p.X;
        d[SotsbSaveGame.OffPosition + 1] = (byte)p.Y;
        d[SotsbSaveGame.OffPosition + 2] = (byte)p.Facing;
        d[SotsbSaveGame.OffPosition + 3] = (byte)p.WallAhead;
        d[SotsbSaveGame.OffPosition + 4] = (byte)p.EventByte;
        d[SotsbSaveGame.OffPreviousMode] = (byte)c.PreviousMode;
        d[SotsbSaveGame.OffMode] = (byte)c.Mode;
        if (c.WallSets.Count != 3)
            throw new FormatException($"engine save has {c.WallSets.Count} wall-set slots, SotSB's save holds 3");
        for (int k = 0; k < 3; k++)
        {
            int o = SotsbSaveGame.OffWallSets + 4 * k;
            BinaryPrimitives.WriteInt16LittleEndian(d.AsSpan(o), (short)c.WallSets[k].Id);
            BinaryPrimitives.WriteInt16LittleEndian(d.AsSpan(o + 2), (short)c.WallSets[k].Slot);
        }
        d[SotsbSaveGame.OffPartySize] = (byte)c.PartySize;
        if (!Renames(c, letter) && c.NameSlots is { } names)
        {
            if (names.Length != SotsbSaveGame.Size - SotsbSaveGame.OffNames)
                throw new FormatException($"engine save name slots are {names.Length} bytes, expected {SotsbSaveGame.Size - SotsbSaveGame.OffNames}");
            names.CopyTo(d, SotsbSaveGame.OffNames);
        }
        else
        {
            char slot = letter ?? (c.Slot is { Length: 1 } s ? s[0] : 'A');
            for (int i = 0; i < Math.Min(c.PartySize, 8); i++)
            {
                var stem = SotsbSaveGame.Stem(slot, i + 1);
                int o = SotsbSaveGame.OffNames + 41 * i;
                d[o] = (byte)stem.Length;
                System.Text.Encoding.ASCII.GetBytes(stem).CopyTo(d, o + 1);
            }
        }
        return d;
    }

    /// <summary>
    /// The original files of a save, name → bytes: <c>SAVGAMx.DAT</c> and per member <c>.SAV</c>, plus <c>.STF</c> and
    /// <c>.SFX</c> when the member has them, and <c>vault.dat</c> when the save holds a vault (one file for all the slots of a
    /// DOS folder). Named after the stored stems, or after slot <paramref name="letter"/> when it
    /// differs from the save's own.
    /// </summary>
    public static IReadOnlyList<(string Name, byte[] Bytes)> ToOriginalFiles(EngineSaveDocument save, char? letter = null)
    {
        var c = Layout(save);
        bool rename = Renames(c, letter);
        char slot = letter ?? (c.Slot is { Length: 1 } s ? s[0] : throw new FormatException("engine save has no slot letter: give one"));
        var files = new List<(string, byte[])> { (SotsbSaveGame.FileName(slot), ToSavgam(save, letter)) };
        var party = save.Party ?? [];
        for (int i = 0; i < party.Count && i < 8; i++)
        {
            var m = party[i];
            var stem = !rename && m.Stem is { } st ? st : SotsbSaveGame.Stem(slot, i + 1);
            files.Add((stem + SotsbSaveGame.RecordExtension, m.Raw));
            if (m.Items is { } items)
                files.Add((stem + SotsbSaveGame.ItemExtension, [.. items.SelectMany(r => r.Raw), .. m.ItemsTrailing ?? []]));
            if (m.Effects is { } effects)
                files.Add((stem + SotsbSaveGame.EffectExtension, [.. effects.SelectMany(r => r.Raw), .. m.EffectsTrailing ?? []]));
        }
        if (c.Vault is { } vault)
            files.Add((SotsbVault.FileName, SotsbVault.FromDocument(vault)));
        return files;
    }

    private static SotsbSaveLayout Layout(EngineSaveDocument save) =>
        IsSotsb(save) ? save.Sotsb ?? throw new FormatException("engine save has no SotSB layout block (sotsb)")
                      : throw new FormatException($"engine save is for VM profile {save.Vm}, not {EclProfiles.Sotsb13Name}");

    private static bool Renames(SotsbSaveLayout c, char? letter) =>
        letter is { } l && !string.Equals(c.Slot, char.ToUpperInvariant(l).ToString(), StringComparison.Ordinal);

    private static string? SlotOfFile(string? name) =>
        name is { Length: 11 } n && n.StartsWith("SAVGAM", StringComparison.OrdinalIgnoreCase) && n.EndsWith(".DAT", StringComparison.OrdinalIgnoreCase)
            && char.ToUpperInvariant(n[6]) is >= 'A' and <= 'J' and var ch ? ch.ToString() : null;
}
