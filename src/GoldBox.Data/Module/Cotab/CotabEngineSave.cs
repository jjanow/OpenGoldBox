using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Cotab;

/// <summary>
/// Curse of the Azure Bonds' original save files ↔ the engine save (docs/module-format.md section 15, section 16.1): the four VM
/// regions <c>ecl-cotab-1.3</c> saves, the position, the script key ($4BF2), the party (422-byte <c>.SAV</c>, items from
/// <c>.SWG</c>, effects from <c>.FX</c>) and the rest of <c>SAVGAMx.DAT</c> in <see cref="EngineSaveDocument.Cotab"/>.
/// <see cref="ToOriginalFiles"/> writes the original files again byte for byte. The clock view reads $4BC6–$4BCC in
/// PoR's order (Curse's clock <c>tpov_00b6:03fa</c>, read s93; <see cref="GoldBox.Core.Explore.GameClock"/>).
/// </summary>
public static class CotabEngineSave
{
    public const string ItemExtension = ".SWG", EffectExtension = ".FX";

    /// <summary>True when a save has Curse's layout: Curse's own, or Gateway to the Savage Frontier's (docs/re/gtsf-save.md).</summary>
    public static bool IsCotab(EngineSaveDocument save) => save.Vm is EclProfiles.Cotab13Name or EclProfiles.Gtsf12Name;

    /// <summary>
    /// Converts an original save: <paramref name="savgam"/> (13,149 bytes) and the party's files, read by
    /// <paramref name="readFile"/> (file name → bytes, null when absent; a missing <c>.SAV</c> is skipped as the loader
    /// does). <paramref name="scriptBlock"/> (disk, id → ECL block), when given, is used to note whether the stored
    /// script equals the module's copy; a new game ($4BF2 = 0) stores none and gets no note.
    /// </summary>
    public static EngineSaveDocument FromOriginal(byte[] savgam, Func<string, byte[]?>? readFile, SaveModuleRef module,
        Func<int, int, byte[]?>? scriptBlock = null, SourceRef? source = null, EclProfile? vm = null)
    {
        var sg = new CotabSaveGame(savgam);
        var profile = vm ?? EclProfiles.Cotab13;
        List<SavedCharacter>? party = null;
        if (readFile is not null)
        {
            party = [];
            foreach (var stem in sg.PartyFileStems)
            {
                if (readFile(stem + ".SAV") is not { } sav)
                    continue;
                var (items, itemsTail) = PorEngineSave.Split(readFile(stem + ItemExtension), PorRecordFields.Item.RecordSize);
                var (effects, effectsTail) = PorEngineSave.Split(readFile(stem + EffectExtension), PorRecordFields.Effect.RecordSize);
                party.Add(new SavedCharacter
                {
                    Stem = stem,
                    Fields = sav.Length == PorRecordFields.CotabCreature.RecordSize ? PorRecordFields.CotabCreature.Decode(sav) : null,
                    Raw = sav,
                    Items = items?.Select(r => Record(PorRecordFields.Item, r)).ToList(),
                    Effects = effects?.Select(r => Record(PorRecordFields.Effect, r)).ToList(),
                    ItemsTrailing = itemsTail,
                    EffectsTrailing = effectsTail,
                });
            }
        }
        bool? matches = sg.ScriptId != 0 && scriptBlock?.Invoke(sg.Disk, sg.ScriptId) is { } block
            ? sg.ScriptAreaMismatches(block) == 0 : null;
        string? slot = SlotOfFile(source?.Container)
            ?? (sg.PartyFileStems.FirstOrDefault() is { Length: 8 } s && s.StartsWith("CHRDAT", StringComparison.Ordinal)
                && s[6] is >= 'A' and <= 'J' ? s[6].ToString() : null);
        var p = sg.Position;
        const ushort clock = 0x4BC6; // GameClock.First for Curse's profile: minute segment, minutes, ten minutes, hour, day, month, year
        var clockRegion = profile.Regions.Single(r => r.CellBits == 16 && clock >= r.Start && clock + 6 <= r.End);
        var clockBytes = sg.Region(clockRegion.Name);
        int Cell(int a) => BitConverter.ToUInt16(clockBytes, (a - clockRegion.Start) * 2);
        return new EngineSaveDocument
        {
            FormatVersion = EngineSaveDocument.CurrentFormatVersion,
            Module = module,
            Vm = profile.Name,
            Memory = [.. profile.Regions.Where(r => r.Saved)
                .Select(r => new SavedRegion { Name = r.Name, Start = r.Start, CellBits = r.CellBits, Cells = sg.Region(r.Name) })],
            Position = new SavedPosition { X = p[0], Y = p[1], Facing = p[2], WallAhead = p[3], EventByte = p[4] },
            Script = new SavedScript { Key = KeyRef.Of(ResourceKey.Script(sg.ScriptId)), Disk = sg.Disk, MatchesModule = matches },
            Party = party,
            Clock = new SaveClock
            {
                Year = Cell(clock + 6), Month = Cell(clock + 5), Day = Cell(clock + 4),
                Hour = Cell(clock + 3), Minute = Cell(clock + 2) * 10 + Cell(clock + 1),
            },
            Cotab = new CotabSaveLayout
            {
                Slot = slot,
                Disk = sg.Disk,
                PreviousMode = sg.PreviousMode,
                Mode = sg.Mode,
                WallSets = [.. sg.WallSets.Select(w => new CotabWallSetSlot { Id = w.Id, Slot = w.Slot })],
                PartySize = sg.PartySize,
                NameSlots = sg.NameSlots,
                Vault = EclProfiles.IsGtsf(profile) && slot is { } sl && readFile?.Invoke(Gtsf.GtsfVault.FileName(sl[0])) is { } vault
                    ? Gtsf.GtsfVault.ToDocument(vault) : null,
            },
            Source = source,
        };
    }

    /// <summary>Converts the save the files in <paramref name="folders"/> hold (party files: first folder that has them, any case).</summary>
    public static EngineSaveDocument FromFolders(byte[] savgam, string? fileName, SaveModuleRef module,
        Func<int, int, byte[]?>? scriptBlock, params string[] folders) =>
        FromFolders(EclProfiles.Cotab13, savgam, fileName, module, scriptBlock, folders);

    /// <summary>The same for a save of <paramref name="vm"/> (Curse's or Gateway's: the files do not say which).</summary>
    public static EngineSaveDocument FromFolders(EclProfile vm, byte[] savgam, string? fileName, SaveModuleRef module,
        Func<int, int, byte[]?>? scriptBlock, params string[] folders)
    {
        var maps = folders.Where(Directory.Exists)
            .Select(d => Directory.EnumerateFiles(d)
                .GroupBy(f => Path.GetFileName(f).ToUpperInvariant())
                .ToDictionary(g => g.Key, g => g.First()))
            .ToList();
        byte[]? Read(string name) =>
            maps.Select(m => m.TryGetValue(name.ToUpperInvariant(), out var path) ? path : null).FirstOrDefault(path => path is not null)
                is { } path ? File.ReadAllBytes(path) : null;
        return FromOriginal(savgam, Read, module, scriptBlock,
            fileName is null ? null : new SourceRef { Container = Path.GetFileName(fileName).ToUpperInvariant() }, vm);
    }

    /// <summary>The <c>SAVGAMx.DAT</c> bytes of a save (the name slots as stored, unless <paramref name="letter"/> renames the set).</summary>
    public static byte[] ToSavgam(EngineSaveDocument save, char? letter = null)
    {
        var c = Layout(save);
        var d = new byte[CotabSaveGame.Size];
        d[CotabSaveGame.OffDisk] = (byte)c.Disk;
        foreach (var r in save.Memory)
        {
            if (r.Cells.Length != CotabSaveGame.RegionSize(r.Name))
                throw new FormatException($"engine save region {r.Name} is {r.Cells.Length} bytes, expected {CotabSaveGame.RegionSize(r.Name)}");
            r.Cells.CopyTo(d, CotabSaveGame.RegionOffset(r.Name));
        }
        var p = save.Position;
        d[CotabSaveGame.OffPosition] = (byte)p.X;
        d[CotabSaveGame.OffPosition + 1] = (byte)p.Y;
        d[CotabSaveGame.OffPosition + 2] = (byte)p.Facing;
        d[CotabSaveGame.OffPosition + 3] = (byte)p.WallAhead;
        d[CotabSaveGame.OffPosition + 4] = (byte)p.EventByte;
        d[CotabSaveGame.OffPreviousMode] = (byte)c.PreviousMode;
        d[CotabSaveGame.OffMode] = (byte)c.Mode;
        if (c.WallSets.Count != 3)
            throw new FormatException($"engine save has {c.WallSets.Count} wall-set slots, Curse's save holds 3");
        for (int k = 0; k < 3; k++)
        {
            int o = CotabSaveGame.OffWallSets + 4 * k;
            System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(d.AsSpan(o), (short)c.WallSets[k].Id);
            System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(d.AsSpan(o + 2), (short)c.WallSets[k].Slot);
        }
        d[CotabSaveGame.OffPartySize] = (byte)c.PartySize;
        bool rename = Renames(c, letter);
        if (!rename && c.NameSlots is { } names)
        {
            if (names.Length != CotabSaveGame.Size - CotabSaveGame.OffNames)
                throw new FormatException($"engine save name slots are {names.Length} bytes, expected {CotabSaveGame.Size - CotabSaveGame.OffNames}");
            names.CopyTo(d, CotabSaveGame.OffNames);
        }
        else
        {
            char slot = letter ?? (c.Slot is { Length: 1 } s ? s[0] : 'A');
            for (int i = 0; i < Math.Min(c.PartySize, 8); i++)
            {
                var stem = CotabSaveGame.Stem(slot, i + 1);
                int o = CotabSaveGame.OffNames + 41 * i;
                d[o] = (byte)stem.Length;
                System.Text.Encoding.ASCII.GetBytes(stem).CopyTo(d, o + 1);
            }
        }
        return d;
    }

    /// <summary>
    /// The original files of a save, name → bytes: <c>SAVGAMx.DAT</c> and per member <c>.SAV</c>, plus <c>.SWG</c> and
    /// <c>.FX</c> when the member has items or effects. Named after the stored stems, or after slot
    /// <paramref name="letter"/> when it differs from the save's own.
    /// </summary>
    public static IReadOnlyList<(string Name, byte[] Bytes)> ToOriginalFiles(EngineSaveDocument save, char? letter = null)
    {
        var c = Layout(save);
        bool rename = Renames(c, letter);
        char slot = letter ?? (c.Slot is { Length: 1 } s ? s[0] : throw new FormatException("engine save has no slot letter: give one"));
        var files = new List<(string, byte[])> { (CotabSaveGame.FileName(slot), ToSavgam(save, letter)) };
        var party = save.Party ?? [];
        for (int i = 0; i < party.Count && i < 8; i++)
        {
            var m = party[i];
            var stem = !rename && m.Stem is { } st ? st : CotabSaveGame.Stem(slot, i + 1);
            files.Add((stem + ".SAV", m.Raw));
            if (m.Items is { } items)
                files.Add((stem + ItemExtension, [.. items.SelectMany(r => r.Raw), .. m.ItemsTrailing ?? []]));
            if (m.Effects is { } effects)
                files.Add((stem + EffectExtension, [.. effects.SelectMany(r => r.Raw), .. m.EffectsTrailing ?? []]));
        }
        if (c.Vault is { } vault)
            files.Add((Gtsf.GtsfVault.FileName(slot), Gtsf.GtsfVault.FromDocument(vault)));
        return files;
    }

    private static CotabSaveLayout Layout(EngineSaveDocument save) =>
        IsCotab(save) ? save.Cotab ?? throw new FormatException("engine save has no Curse layout block (cotab)")
                      : throw new FormatException($"engine save is for VM profile {save.Vm}, not {EclProfiles.Cotab13Name} or {EclProfiles.Gtsf12Name}");

    private static bool Renames(CotabSaveLayout c, char? letter) =>
        letter is { } l && !string.Equals(c.Slot, char.ToUpperInvariant(l).ToString(), StringComparison.Ordinal);

    private static string? SlotOfFile(string? name) =>
        name is { Length: 11 } n && n.StartsWith("SAVGAM", StringComparison.OrdinalIgnoreCase) && n.EndsWith(".DAT", StringComparison.OrdinalIgnoreCase)
            && char.ToUpperInvariant(n[6]) is >= 'A' and <= 'J' and var ch ? ch.ToString() : null;

    private static RecordDocument Record(RecordFieldCodec codec, byte[] r) =>
        new() { Fields = r.Length == codec.RecordSize ? codec.Decode(r) : null, Raw = [.. r] };
}
