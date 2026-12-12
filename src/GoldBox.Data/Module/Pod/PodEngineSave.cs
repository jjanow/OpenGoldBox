using System.Buffers.Binary;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Pod;

/// <summary>
/// Pools of Darkness' original save files ↔ the engine save (docs/module-format.md section 15; docs/re/pod-save.md):
/// the global area (<c>ecl-pod-1.10</c>'s one saved region, 8-bit cells $0001–$0400), the position, the script key
/// (global byte 0x15, <b>no script bytes</b>: the area loop reloads the block by id), the party (510-byte
/// <c>.SAV</c> through <see cref="PorRecordFields.PodCreature"/>, 63-byte items from <c>.THG</c>, 9-byte effects from
/// <c>.EFX</c>, raw bytes kept) and the rest of <c>SAVGAMx.PTY</c> plus the slot's vault in
/// <see cref="EngineSaveDocument.Pod"/>. <see cref="ToOriginalFiles"/> writes the original files again byte for byte.
/// </summary>
public static class PodEngineSave
{
    /// <summary>True when a save belongs to PoD's VM profile.</summary>
    public static bool IsPod(EngineSaveDocument save) => save.Vm == EclProfiles.Pod110Name;

    /// <summary>
    /// Converts an original save: <paramref name="pty"/> (1,364 bytes) and the party's and vault's files, read by
    /// <paramref name="readFile"/> (file name → bytes, null when absent; a missing <c>.SAV</c> is skipped as the
    /// loader does). <paramref name="letter"/> names the slot (from the file name; else the first stem's letter).
    /// </summary>
    public static EngineSaveDocument FromOriginal(byte[] pty, Func<string, byte[]?>? readFile, SaveModuleRef module,
        char? letter = null, SourceRef? source = null)
    {
        var sg = new PodSaveGame(pty);
        var profile = EclProfiles.Pod110;
        List<SavedCharacter>? party = null;
        if (readFile is not null)
            party = [.. sg.ReadMembers(readFile).Select(Member)];
        char? slot = letter is { } l ? char.ToUpperInvariant(l)
            : sg.PartyFileStems.FirstOrDefault() is { Length: 8 } s && s.StartsWith("CHRDAT", StringComparison.Ordinal) ? s[6] : null;
        PodVaultDocument? vault = null;
        if (slot is { } v && readFile?.Invoke(PodVault.FileName(v)) is { } vaultFile)
        {
            var (money, items, trailing) = PodVault.Read(vaultFile);
            vault = new PodVaultDocument
            {
                Platinum = money[0],
                Gems = money[1],
                Jewelry = money[2],
                Items = [.. items.Select(r => Record(PorRecordFields.Item, r))],
                ItemsTrailing = trailing,
            };
        }
        var p = sg.Position;
        var globals = profile.Regions.Single(r => r.Saved);
        return new EngineSaveDocument
        {
            FormatVersion = EngineSaveDocument.CurrentFormatVersion,
            Module = module,
            Vm = profile.Name,
            Memory = [new SavedRegion { Name = globals.Name, Start = globals.Start, CellBits = globals.CellBits, Cells = sg.Globals }],
            Position = new SavedPosition { X = p[0], Y = p[1], Facing = p[2], WallAhead = p[3], EventByte = p[4] },
            Script = new SavedScript { Key = KeyRef.Of(ResourceKey.Script(sg.ScriptId)), Disk = 0, MatchesModule = null },
            Party = party,
            Clock = null,
            Pod = new PodSaveLayout
            {
                Slot = slot?.ToString(),
                PreviousMode = sg.PreviousMode,
                Mode = sg.Mode,
                WallSetBlock = sg.WallSetBlock,
                WallSetArgument = sg.WallSetArgument,
                PartySize = sg.MemberCount,
                NameSlots = sg.NameSlots,
                Vault = vault,
            },
            Source = source,
        };
    }

    private static SavedCharacter Member(PodMemberFiles m)
    {
        var (items, itemsTail) = PorEngineSave.Split(m.Items, PodSaveGame.ItemSize);
        var (effects, effectsTail) = PorEngineSave.Split(m.Effects, PodSaveGame.EffectSize);
        return new SavedCharacter
        {
            Stem = m.Stem,
            Fields = m.Record.Length == PodSaveGame.RecordSize ? PorRecordFields.PodCreature.Decode(m.Record) : null,
            Raw = [.. m.Record],
            Items = items?.Select(r => Record(PorRecordFields.Item, r)).ToList(),
            Effects = effects?.Select(r => Record(PorRecordFields.Effect, r)).ToList(),
            ItemsTrailing = itemsTail,
            EffectsTrailing = effectsTail,
        };
    }

    private static RecordDocument Record(RecordFieldCodec codec, byte[] r) =>
        new() { Fields = r.Length == codec.RecordSize ? codec.Decode(r) : null, Raw = [.. r] };

    /// <summary>Converts the save the files in <paramref name="folders"/> hold (party and vault files: first folder that has them, any case).</summary>
    public static EngineSaveDocument FromFolders(byte[] pty, string? fileName, SaveModuleRef module, params string[] folders)
    {
        var maps = folders.Where(Directory.Exists)
            .Select(d => Directory.EnumerateFiles(d)
                .GroupBy(f => Path.GetFileName(f).ToUpperInvariant())
                .ToDictionary(g => g.Key, g => g.First()))
            .ToList();
        byte[]? Read(string name) =>
            maps.Select(m => m.TryGetValue(name.ToUpperInvariant(), out var path) ? path : null).FirstOrDefault(path => path is not null)
                is { } path ? File.ReadAllBytes(path) : null;
        return FromOriginal(pty, Read, module, PodSaveGame.SlotOfFile(fileName is null ? null : Path.GetFileName(fileName)),
            fileName is null ? null : new SourceRef { Container = Path.GetFileName(fileName).ToUpperInvariant() });
    }

    /// <summary>
    /// The importer's step: one engine save <c>saves/&lt;x&gt;.json</c> per 1,364-byte <c>SAVGAMx.PTY</c> (x = A..J or
    /// Z) in <paramref name="gameDir"/>, the party and vault files read from the same folder. Call it after the
    /// manifest is saved in <paramref name="outDir"/> (the identity reads it). Returns the number of saves written.
    /// </summary>
    public static int WriteShipped(string gameDir, string outDir)
    {
        var identity = PorEngineSave.Identity(ModuleResolver.Open(outDir));
        int n = 0;
        foreach (var path in Directory.EnumerateFiles(gameDir).Order(StringComparer.Ordinal))
        {
            var file = Path.GetFileName(path).ToUpperInvariant();
            if (PodSaveGame.SlotOfFile(file) is not { } letter)
                continue;
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length != PodSaveGame.Size)
                continue; // not a PoD save: left out, as the loader would misread it
            var save = FromFolders(bytes, file, identity, gameDir);
            var target = Path.Combine(outDir, "saves", PorEngineSave.FileName(letter));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            ModuleJson.Write(target, save);
            n++;
        }
        return n;
    }

    /// <summary>The <c>SAVGAMx.PTY</c> bytes of a save (the name slots as stored, unless <paramref name="letter"/> renames the set).</summary>
    public static byte[] ToPty(EngineSaveDocument save, char? letter = null)
    {
        var c = Layout(save);
        var region = save.Memory.SingleOrDefault(r => r.Name == "globals")
            ?? throw new FormatException("engine save has no globals region");
        if (region.Cells.Length != PodSaveGame.GlobalsSize)
            throw new FormatException($"engine save globals are {region.Cells.Length} bytes, expected {PodSaveGame.GlobalsSize}");
        var d = new byte[PodSaveGame.Size];
        region.Cells.CopyTo(d, PodSaveGame.OffGlobals);
        var p = save.Position;
        d[PodSaveGame.OffPosition] = (byte)p.X;
        d[PodSaveGame.OffPosition + 1] = (byte)p.Y;
        d[PodSaveGame.OffPosition + 2] = (byte)p.Facing;
        d[PodSaveGame.OffPosition + 3] = (byte)p.WallAhead;
        d[PodSaveGame.OffPosition + 4] = (byte)p.EventByte;
        d[PodSaveGame.OffPreviousMode] = (byte)c.PreviousMode;
        d[PodSaveGame.OffMode] = (byte)c.Mode;
        BinaryPrimitives.WriteInt16LittleEndian(d.AsSpan(PodSaveGame.OffWallSetBlock), (short)c.WallSetBlock);
        BinaryPrimitives.WriteInt16LittleEndian(d.AsSpan(PodSaveGame.OffWallSetArgument), (short)c.WallSetArgument);
        d[PodSaveGame.OffMemberCount] = (byte)c.PartySize;
        if (!Renames(c, letter) && c.NameSlots is { } names)
        {
            if (names.Length != PodSaveGame.Size - PodSaveGame.OffNames)
                throw new FormatException($"engine save name slots are {names.Length} bytes, expected {PodSaveGame.Size - PodSaveGame.OffNames}");
            names.CopyTo(d, PodSaveGame.OffNames);
        }
        else
        {
            char slot = letter ?? (c.Slot is { Length: 1 } s ? s[0] : 'A');
            for (int i = 0; i < Math.Min(c.PartySize, PodSaveGame.MaxMembers); i++)
            {
                var stem = PodSaveGame.Stem(slot, i + 1);
                int o = PodSaveGame.OffNames + PodSaveGame.NameSlotSize * i;
                d[o] = (byte)stem.Length;
                System.Text.Encoding.ASCII.GetBytes(stem).CopyTo(d, o + 1);
            }
        }
        return d;
    }

    /// <summary>
    /// The original files of a save, name → bytes: <c>SAVGAMx.PTY</c>, per member <c>.SAV</c> plus <c>.THG</c> and
    /// <c>.EFX</c> when the member has them, and <c>VAULTx.DAT</c> when the save has a vault. Named after the stored
    /// stems, or after slot <paramref name="letter"/> when it differs from the save's own.
    /// </summary>
    public static IReadOnlyList<(string Name, byte[] Bytes)> ToOriginalFiles(EngineSaveDocument save, char? letter = null)
    {
        var c = Layout(save);
        bool rename = Renames(c, letter);
        char slot = char.ToUpperInvariant(letter ?? (c.Slot is { Length: 1 } s ? s[0] : throw new FormatException("engine save has no slot letter: give one")));
        var files = new List<(string, byte[])> { (PodSaveGame.FileName(slot), ToPty(save, letter)) };
        var party = save.Party ?? [];
        for (int i = 0; i < party.Count && i < PodSaveGame.MaxMembers; i++)
        {
            var m = party[i];
            var stem = !rename && m.Stem is { } st ? st : PodSaveGame.Stem(slot, i + 1);
            files.Add((stem + PodSaveGame.RecordExtension, m.Raw));
            if (m.Items is { } items)
                files.Add((stem + PodSaveGame.ItemExtension, [.. items.SelectMany(r => r.Raw), .. m.ItemsTrailing ?? []]));
            if (m.Effects is { } effects)
                files.Add((stem + PodSaveGame.EffectExtension, [.. effects.SelectMany(r => r.Raw), .. m.EffectsTrailing ?? []]));
        }
        if (c.Vault is { } v)
            files.Add((PodVault.FileName(slot), PodVault.Write([v.Platinum, v.Gems, v.Jewelry], v.Items.Select(r => r.Raw), v.ItemsTrailing)));
        return files;
    }

    private static PodSaveLayout Layout(EngineSaveDocument save) =>
        IsPod(save) ? save.Pod ?? throw new FormatException("engine save has no PoD layout block (pod)")
                    : throw new FormatException($"engine save is for VM profile {save.Vm}, not {EclProfiles.Pod110Name}");

    private static bool Renames(PodSaveLayout c, char? letter) =>
        letter is { } l && !string.Equals(c.Slot, char.ToUpperInvariant(l).ToString(), StringComparison.Ordinal);
}
