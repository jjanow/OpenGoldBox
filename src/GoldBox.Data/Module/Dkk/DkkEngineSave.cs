using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Dkk;

/// <summary>
/// Death Knights of Krynn's original save files and the engine save (docs/module-format.md section 15; docs/re/dkk-save.md), both
/// ways: the three VM regions as the file has them (one byte per cell), the position, the script key ($4BF2, no script bytes), the
/// party (<c>.GAM</c> and <c>.WIZ</c> joined, <see cref="DkkRecord"/>, with <see cref="PorRecordFields.DkkCreature"/>'s
/// fields; 63-byte items from <c>.JNK</c>, 9-byte effects from <c>.EFF</c>), and the rest of <c>SAVGAMx.PTY</c> and the slot's
/// vault in <see cref="EngineSaveDocument.Dkk"/>. <see cref="ToOriginalFiles"/> writes the original files again byte for byte.
/// HP above 255 is <see cref="SavedCharacter.HitPoints"/>, as in every game (<see cref="SavedHitPoints.Attach"/>).
/// </summary>
public static class DkkEngineSave
{
    /// <summary>True when a save belongs to Death Knights' VM profile.</summary>
    public static bool IsDkk(EngineSaveDocument save) => save.Vm == EclProfiles.Dkk110Name;

    /// <summary>
    /// Converts an original save: <paramref name="pty"/> (2,913 bytes) and the party's and vault's files, read by
    /// <paramref name="readFile"/> (file name to bytes, null when absent; a member without a <c>.GAM</c> is skipped, as the
    /// loader does). <paramref name="letter"/> names the slot (else the first stem's letter).
    /// </summary>
    public static EngineSaveDocument FromOriginal(byte[] pty, Func<string, byte[]?>? readFile, SaveModuleRef module,
        char? letter = null, SourceRef? source = null)
    {
        var sg = new DkkSaveGame(pty);
        var profile = EclProfiles.Dkk110;
        List<SavedCharacter>? party = null;
        if (readFile is not null)
        {
            party = [];
            foreach (var stem in sg.PartyFileStems)
                if (readFile(stem + DkkSaveGame.RecordExtension) is { } gam)
                    party.Add(Member(stem, gam, readFile));
        }
        char? slot = letter is { } l ? char.ToUpperInvariant(l)
            : sg.PartyFileStems.FirstOrDefault() is { Length: 8 } s && s.StartsWith("CHRDAT", StringComparison.Ordinal)
                && s[6] is >= 'A' and <= 'J' ? s[6] : null;
        DkkVaultDocument? vault = null;
        if (slot is { } v && readFile?.Invoke(PodVault.FileName(v)) is { } vaultFile)
        {
            var (money, items, trailing) = PodVault.Read(vaultFile);
            vault = new DkkVaultDocument
            {
                Steel = money[0],
                Gems = money[1],
                Jewelry = money[2],
                Items = [.. items.Select(r => Record(PorRecordFields.Item, r))],
                ItemsTrailing = trailing,
            };
        }
        var p = sg.Position;
        return new EngineSaveDocument
        {
            FormatVersion = EngineSaveDocument.CurrentFormatVersion,
            Module = module,
            Vm = profile.Name,
            // 8 bits whatever width the profile keeps its cells in: the file has one byte per cell.
            Memory = [.. profile.Regions.Where(r => r.Saved)
                .Select(r => new SavedRegion { Name = r.Name, Start = r.Start, CellBits = 8, Cells = sg.Region(r.Name) })],
            Position = new SavedPosition { X = p[0], Y = p[1], Facing = p[2], WallAhead = p[3], EventByte = p[4] },
            Script = new SavedScript { Key = KeyRef.Of(ResourceKey.Script(sg.ScriptId)), Disk = sg.DiskCell, MatchesModule = null },
            Party = party,
            Clock = null,
            Dkk = new DkkSaveLayout
            {
                Slot = slot?.ToString(),
                Disk = sg.Disk,
                PreviousMode = sg.PreviousMode,
                Mode = sg.Mode,
                WallSets = [.. sg.WallSets.Select(w => new CotabWallSetSlot { Id = w.Id, Slot = w.Slot })],
                PartySize = sg.PartySize,
                NameSlots = sg.NameSlots,
                Vault = vault,
            },
            Source = source,
        };
    }

    private static SavedCharacter Member(string stem, byte[] gam, Func<string, byte[]?> readFile)
    {
        var record = DkkRecord.Join(gam, readFile(stem + DkkSaveGame.CasterExtension));
        var (items, itemsTail) = PorEngineSave.Split(readFile(stem + DkkSaveGame.ItemExtension), PodSaveGame.ItemSize);
        var (effects, effectsTail) = PorEngineSave.Split(readFile(stem + DkkSaveGame.EffectExtension), PodSaveGame.EffectSize);
        return new SavedCharacter
        {
            Stem = stem,
            Fields = PorRecordFields.DkkCreature.Decode(record),
            Raw = record,
            Items = items?.Select(r => Record(PorRecordFields.Item, r)).ToList(),
            Effects = effects?.Select(r => Record(PorRecordFields.Effect, r)).ToList(),
            ItemsTrailing = itemsTail,
            EffectsTrailing = effectsTail,
        };
    }

    private static RecordDocument Record(RecordFieldCodec codec, byte[] r) => new() { Fields = codec.Decode(r), Raw = [.. r] };

    /// <summary>Converts the save the files in <paramref name="folders"/> hold (party and vault files: first folder that has
    /// them, any case).</summary>
    public static EngineSaveDocument FromFolders(byte[] pty, string? fileName, SaveModuleRef module, params string[] folders)
    {
        var maps = folders.Where(Directory.Exists)
            .Select(d => Directory.EnumerateFiles(d)
                .GroupBy(f => Path.GetFileName(f).ToUpperInvariant())
                .ToDictionary(g => g.Key, g => g.First()))
            .ToList();
        byte[]? Read(string name) =>
            maps.Select(m => m.GetValueOrDefault(name.ToUpperInvariant())).FirstOrDefault(path => path is not null)
                is { } path ? File.ReadAllBytes(path) : null;
        var file = fileName is null ? null : Path.GetFileName(fileName).ToUpperInvariant();
        return FromOriginal(pty, Read, module, DkkSaveGame.SlotOfFile(file), file is null ? null : new SourceRef { Container = file });
    }

    /// <summary>
    /// The importer's step: one engine save <c>saves/&lt;x&gt;.json</c> per 2,913-byte <c>SAVGAMx.PTY</c> in
    /// <paramref name="gameDir"/> (the shipped party: <c>saves/a.json</c>). Call it after the manifest is saved in
    /// <paramref name="outDir"/>. Returns the number written. A save with a file of a wrong size is left out and named in
    /// <paramref name="warnings"/>: one damaged save does not stop the import.
    /// </summary>
    public static int WriteShipped(string gameDir, string outDir, List<string>? warnings = null)
    {
        var identity = PorEngineSave.Identity(ModuleResolver.Open(outDir));
        int n = 0;
        foreach (var path in Directory.EnumerateFiles(gameDir).Order(StringComparer.Ordinal))
        {
            if (DkkSaveGame.SlotOfFile(Path.GetFileName(path)) is not { } letter
                || File.ReadAllBytes(path) is not { Length: DkkSaveGame.Size } bytes)
                continue;
            EngineSaveDocument save;
            try
            {
                save = FromFolders(bytes, path, identity, gameDir);
            }
            catch (FormatException e)
            {
                warnings?.Add($"{Path.GetFileName(path)}: not converted, {e.Message}");
                continue;
            }
            var target = Path.Combine(outDir, "saves", PorEngineSave.FileName(letter));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            ModuleJson.Write(target, save);
            n++;
        }
        return n;
    }

    /// <summary>The save's files (<c>SAVGAMx.PTY</c>, <c>CHRDAT*</c>, <c>VAULTx.DAT</c>) are inputs only:
    /// <see cref="WriteShipped"/> writes the engine save from them after the manifest.</summary>
    internal static void MarkInputs(DaxImport im, string gameDir)
    {
        foreach (var path in Directory.EnumerateFiles(gameDir).Order(StringComparer.Ordinal))
        {
            var file = Path.GetFileName(path).ToUpperInvariant();
            bool vault = file.Length == "VAULTA.DAT".Length && file.StartsWith("VAULT", StringComparison.Ordinal)
                         && file.EndsWith(".DAT", StringComparison.Ordinal);
            if (DkkSaveGame.SlotOfFile(file) is null && !vault && !file.StartsWith("CHRDAT", StringComparison.Ordinal))
                continue;
            im.Read.Add(file);
            im.Report.Saves++;
        }
    }

    /// <summary>The <c>SAVGAMx.PTY</c> bytes of a save (the name slots as stored, unless <paramref name="letter"/> renames the set).</summary>
    public static byte[] ToPty(EngineSaveDocument save, char? letter = null)
    {
        var c = Layout(save);
        var d = new byte[DkkSaveGame.Size];
        d[DkkSaveGame.OffDisk] = (byte)c.Disk;
        foreach (var r in save.Memory)
        {
            if (r.Cells.Length != DkkSaveGame.RegionSize(r.Name))
                throw new FormatException($"engine save region {r.Name} is {r.Cells.Length} bytes, expected {DkkSaveGame.RegionSize(r.Name)}");
            r.Cells.CopyTo(d, DkkSaveGame.RegionOffset(r.Name));
        }
        var p = save.Position;
        d[DkkSaveGame.OffPosition] = (byte)p.X;
        d[DkkSaveGame.OffPosition + 1] = (byte)p.Y;
        d[DkkSaveGame.OffPosition + 2] = (byte)p.Facing;
        d[DkkSaveGame.OffPosition + 3] = (byte)p.WallAhead;
        d[DkkSaveGame.OffPosition + 4] = (byte)p.EventByte;
        d[DkkSaveGame.OffPreviousMode] = (byte)c.PreviousMode;
        d[DkkSaveGame.OffMode] = (byte)c.Mode;
        if (c.WallSets.Count != DkkSaveGame.WallSlots)
            throw new FormatException($"engine save has {c.WallSets.Count} wall-set slots, Death Knights' save holds {DkkSaveGame.WallSlots}");
        DkkSaveGame.PutWallSets(d, [.. c.WallSets.Select(w => ((short)w.Id, (short)w.Slot))]);
        d[DkkSaveGame.OffPartySize] = (byte)c.PartySize;
        if (!Renames(c, letter) && c.NameSlots is { } names)
        {
            if (names.Length != DkkSaveGame.Size - DkkSaveGame.OffNames)
                throw new FormatException($"engine save name slots are {names.Length} bytes, expected {DkkSaveGame.Size - DkkSaveGame.OffNames}");
            names.CopyTo(d, DkkSaveGame.OffNames);
        }
        else
        {
            char slot = letter ?? (c.Slot is { Length: 1 } s ? s[0] : 'A');
            for (int i = 0; i < Math.Min(c.PartySize, DkkSaveGame.MaxMembers); i++)
                DkkSaveGame.PutStem(d, i, DkkSaveGame.Stem(slot, i + 1));
        }
        return d;
    }

    /// <summary>
    /// The original files of a save, name to bytes: <c>SAVGAMx.PTY</c>, per member <c>.GAM</c> plus <c>.WIZ</c>,
    /// <c>.JNK</c> and <c>.EFF</c> when the member has them, and <c>VAULTx.DAT</c> when the save has a vault. Named after the
    /// stored stems, or after slot <paramref name="letter"/> when it differs from the save's own.
    /// </summary>
    public static IReadOnlyList<(string Name, byte[] Bytes)> ToOriginalFiles(EngineSaveDocument save, char? letter = null)
    {
        var c = Layout(save);
        bool rename = Renames(c, letter);
        char slot = char.ToUpperInvariant(letter ?? (c.Slot is { Length: 1 } s ? s[0] : throw new FormatException("engine save has no slot letter: give one")));
        var files = new List<(string, byte[])> { (DkkSaveGame.FileName(slot), ToPty(save, letter)) };
        var party = save.Party ?? [];
        for (int i = 0; i < party.Count && i < DkkSaveGame.MaxMembers; i++)
        {
            var m = party[i];
            var stem = !rename && m.Stem is { } st ? st : DkkSaveGame.Stem(slot, i + 1);
            files.AddRange(DkkSaveGame.MemberFiles(stem, m.Raw, [], []));
            if (m.Items is { } items)
                files.Add((stem + DkkSaveGame.ItemExtension, [.. items.SelectMany(r => r.Raw), .. m.ItemsTrailing ?? []]));
            if (m.Effects is { } effects)
                files.Add((stem + DkkSaveGame.EffectExtension, [.. effects.SelectMany(r => r.Raw), .. m.EffectsTrailing ?? []]));
        }
        if (c.Vault is { } v)
            files.Add((PodVault.FileName(slot), PodVault.Write([v.Steel, v.Gems, v.Jewelry], v.Items.Select(r => r.Raw), v.ItemsTrailing)));
        return files;
    }

    private static DkkSaveLayout Layout(EngineSaveDocument save) =>
        IsDkk(save) ? save.Dkk ?? throw new FormatException("engine save has no Death Knights layout block (dkk)")
                    : throw new FormatException($"engine save is for VM profile {save.Vm}, not {EclProfiles.Dkk110Name}");

    private static bool Renames(DkkSaveLayout c, char? letter) =>
        letter is { } l && !string.Equals(c.Slot, char.ToUpperInvariant(l).ToString(), StringComparison.Ordinal);
}
