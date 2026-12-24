using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Dqk;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Dqk;

/// <summary>What The Dark Queen of Krynn's <c>SAVGAMx.QSV</c> holds besides the globals, the position and the party (docs/re/dqk-ecl.md section 6),
/// and the slot's vault.</summary>
public sealed record DqkSaveLayout
{
    /// <summary>The save slot letter A..J.</summary>
    public string? Slot { get; init; }
    /// <summary>DS:AE67, the previous mode.</summary>
    public int PreviousMode { get; init; }
    /// <summary>DS:AE57, the mode.</summary>
    public int Mode { get; init; }
    /// <summary>DS:CA03, the wall set.</summary>
    public int WallSet { get; init; }
    /// <summary>DS:CA05, a word only saving, loading and the start touch: kept as it came.</summary>
    public int Word1035 { get; init; }
    /// <summary>The members' run-time pointers as stored, for the round trip only; null = none.</summary>
    public List<DqkMemberPointers>? Pointers { get; init; }
    /// <summary>The bytes behind the last member (no reader looks at them); null = zeros.</summary>
    public byte[]? Filler { get; init; }
    /// <summary>The slot's vault; null when it has no file.</summary>
    public DqkVaultDocument? Vault { get; init; }
}

/// <summary>A Dark Queen vault file (<c>VAULTx.DAT</c>): the money and the items, a scroll bundle's scrolls behind it.</summary>
public sealed record DqkVaultDocument
{
    public uint Steel { get; init; }
    public uint Gems { get; init; }
    public uint Jewelry { get; init; }
    public required List<RecordDocument> Items { get; init; }
    /// <summary>The bytes behind the last item (no reader looks at them); null = zeros.</summary>
    public byte[]? Filler { get; init; }
}

/// <summary>
/// The Dark Queen of Krynn's saved game (<see cref="DqkSave"/>) and vault (<see cref="DqkVault"/>) and the engine save, both ways. The members are the
/// engine's (<see cref="DqkRecord"/>: 414-byte record without its pointers, 63-byte items, 9-byte effects); the file is written from them, and
/// a converted save gives the original file again byte for byte. HP above 255 is <see cref="SavedCharacter.HitPoints"/>.
/// </summary>
public static class DqkEngineSave
{
    public static bool IsDqk(EngineSaveDocument save) => save.Vm == EclProfiles.Dqk11Name;

    public static string FileName(char letter) => $"SAVGAM{char.ToUpperInvariant(letter)}.QSV";

    /// <summary>Global byte 0x15 ($0016), the script the area loop starts, as in Pools of Darkness.</summary>
    private const int ScriptCell = 0x15;

    public static EngineSaveDocument FromOriginal(byte[] file, byte[]? vaultFile, SaveModuleRef module, char? letter = null, SourceRef? source = null)
    {
        var s = DqkSave.Read(file);
        var globals = EclProfiles.Dqk11.Regions.Single(r => r.Saved);
        var vault = vaultFile is null ? null : DqkVault.Read(vaultFile);
        var p = s.Position;
        return new EngineSaveDocument
        {
            FormatVersion = EngineSaveDocument.CurrentFormatVersion,
            Module = module,
            Vm = EclProfiles.Dqk11Name,
            Memory = [new SavedRegion { Name = globals.Name, Start = globals.Start, CellBits = 8, Cells = s.GlobalBytes }],
            Position = new SavedPosition { X = p[0], Y = p[1], Facing = p[2], WallAhead = p[3], EventByte = p[4] },
            Script = new SavedScript { Key = KeyRef.Of(ResourceKey.Script(s.GlobalBytes[ScriptCell])), Disk = 0, MatchesModule = null },
            Party =
            [
                .. s.Members.Select(c => new SavedCharacter
                {
                    Fields = PorRecordFields.DqkCreature.Decode(c.Record),
                    Raw = c.Record,
                    Items = Records(PorRecordFields.Item, c.Items),
                    Effects = Records(PorRecordFields.Effect, c.Effects),
                }),
            ],
            Clock = null,
            Dqk = new DqkSaveLayout
            {
                Slot = letter is { } l ? char.ToUpperInvariant(l).ToString() : null,
                PreviousMode = s.PreviousMode,
                Mode = s.Mode,
                WallSet = s.WallSet,
                Word1035 = s.Word1035,
                Pointers = s.Pointers is { } pointers ? [.. pointers] : null,
                Filler = s.Filler,
                Vault = vault is null ? null : new DqkVaultDocument
                {
                    Steel = vault.Steel,
                    Gems = vault.Gems,
                    Jewelry = vault.Jewelry,
                    Items = Records(PorRecordFields.Item, vault.Items),
                    Filler = vault.Filler,
                },
            },
            Source = source,
        };
    }

    private static List<RecordDocument> Records(RecordFieldCodec codec, IEnumerable<byte[]> records) =>
        [.. records.Select(r => new RecordDocument { Fields = codec.Decode(r), Raw = r })];

    /// <summary>The saved game of an engine save.</summary>
    public static DqkSave ToSave(EngineSaveDocument save)
    {
        var c = Layout(save);
        var p = save.Position;
        return new DqkSave
        {
            GlobalBytes = save.Memory.Single().Cells,
            Position = [(byte)p.X, (byte)p.Y, (byte)p.Facing, (byte)p.WallAhead, (byte)p.EventByte],
            PreviousMode = (ushort)c.PreviousMode,
            Mode = (ushort)c.Mode,
            WallSet = (ushort)c.WallSet,
            Word1035 = (ushort)c.Word1035,
            Members = [.. (save.Party ?? []).Select(Member)],
            Pointers = c.Pointers,
            Filler = c.Filler,
        };
    }

    private static EclCharacter Member(SavedCharacter m)
    {
        var c = new EclCharacter([.. m.Raw], DqkRecord.Size, CreatureLayout.Dqk);
        c.Items.AddRange((m.Items ?? []).Select(i => i.Raw));
        c.Effects.AddRange((m.Effects ?? []).Select(e => e.Raw));
        return c;
    }

    /// <summary>The save's original files, name to bytes: <c>SAVGAMx.QSV</c> and <c>VAULTx.DAT</c> when it has a vault.</summary>
    public static IReadOnlyList<(string Name, byte[] Bytes)> ToOriginalFiles(EngineSaveDocument save, char? letter = null)
    {
        var c = Layout(save);
        char slot = char.ToUpperInvariant(letter ?? (c.Slot is { Length: 1 } s ? s[0] : throw new FormatException("engine save has no slot letter: give one")));
        var files = new List<(string, byte[])> { (FileName(slot), ToSave(save).Write()) };
        if (c.Vault is { } v)
            files.Add((DqkVault.FileName(slot), new DqkVault(v.Steel, v.Gems, v.Jewelry, [.. v.Items.Select(i => i.Raw)], v.Filler).Write()));
        return files;
    }

    private static DqkSaveLayout Layout(EngineSaveDocument save) =>
        IsDqk(save) ? save.Dqk ?? throw new FormatException("engine save has no Dark Queen layout block (dqk)")
                    : throw new FormatException($"engine save is for VM profile {save.Vm}, not {EclProfiles.Dqk11Name}");

    /// <summary>The importer's step, after the manifest is saved: <c>saves/&lt;x&gt;.json</c> for each saved game A to J of the game folder (the
    /// shipped party: A). A damaged one is left out and named in the warnings.</summary>
    internal static void WriteShipped(DqkFiles files, string outDir, PorImportReport report)
    {
        SaveModuleRef? identity = null;
        for (char letter = 'A'; letter <= 'J'; letter++)
        {
            if (files.Read(FileName(letter)) is not { } file)
                continue;
            try
            {
                identity ??= PorEngineSave.Identity(ModuleResolver.Open(outDir));
                var save = FromOriginal(file, files.Read(DqkVault.FileName(letter)), identity, letter, new SourceRef { Container = FileName(letter) });
                var target = Path.Combine(outDir, "saves", PorEngineSave.FileName(letter));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                ModuleJson.Write(target, save);
                report.Saves++;
                report.EngineSaves++;
            }
            catch (InvalidDataException e)
            {
                report.Warnings.Add($"{FileName(letter)}: not converted, {e.Message}");
            }
        }
    }
}
