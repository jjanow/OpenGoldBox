using System.Buffers.Binary;
using System.Text;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;

namespace GoldBox.Data.Module.Cotab;

/// <summary>
/// <c>SAVGAMx.DAT</c> of Curse of the Azure Bonds DOS v1.3 (docs/re/cotab-character-format.md "Save game", 13,149
/// bytes; writer <c>tpov_00a1:3f5e</c>, loader <c>tpov_00a1:37b5</c>): the disk byte, the three 16-bit VM areas in
/// the file's order ($4B00, $7C00, $7A00), the 7,680-byte script area, the party position, the two mode bytes, the three
/// wall-set slots, the party size and the eight member stems. <see cref="ApplyTo(EclVm, Func{string, byte[]?})"/> puts it
/// into the VM as the loader does.
/// </summary>
public sealed class CotabSaveGame
{
    public const int Size = 13149;
    public const int OffDisk = 0, Off4B00 = 1, Off7C00 = 2049, Off7A00 = 4097, OffScript = 5121, ScriptSize = 0x1E00,
        OffPosition = 12801, OffPreviousMode = 12806, OffMode = 12807, OffWallSets = 12808, WallSetsSize = 12,
        OffPartySize = 12820, OffNames = 12821;

    /// <summary>The file offset of a saved region by its profile name (<c>ecl-cotab-1.3</c>: 4B00, 7A00, 7C00, script).
    /// The file's order is not the profile's: $7C00 comes before $7A00 (writer: DS:4FB2, 4FB6, 4FBA, 4FBE).</summary>
    public static int RegionOffset(string name) => name switch
    {
        "4B00" => Off4B00,
        "7C00" => Off7C00,
        "7A00" => Off7A00,
        "script" => OffScript,
        _ => throw new FormatException($"region {name} is not in Curse's save"),
    };

    /// <summary>The byte count of a saved region in the file.</summary>
    public static int RegionSize(string name) => name switch
    {
        "4B00" or "7C00" => 0x800,
        "7A00" => 0x400,
        "script" => ScriptSize,
        _ => throw new FormatException($"region {name} is not in Curse's save"),
    };

    private readonly byte[] _data;

    public CotabSaveGame(byte[] data)
    {
        if (data.Length != Size)
            throw new FormatException($"Curse save game is {data.Length} bytes, expected {Size}");
        _data = data;
    }

    public static CotabSaveGame Open(string path) => new(File.ReadAllBytes(path));

    /// <summary>Byte 0: DS:5C08, the disk digit (the writer copies it into $7F12 first; the loader takes the disk from $7F12).</summary>
    public byte Disk => _data[OffDisk];

    /// <summary>A word cell of one of the three word areas.</summary>
    public ushort Cell(int address)
    {
        int off = address switch
        {
            >= 0x4B00 and <= 0x4EFF => Off4B00 + 2 * (address - 0x4B00),
            >= 0x7A00 and <= 0x7BFF => Off7A00 + 2 * (address - 0x7A00),
            >= 0x7C00 and <= 0x7FFF => Off7C00 + 2 * (address - 0x7C00),
            _ => throw new ArgumentOutOfRangeException(nameof(address), $"${address:X4} is not a saved word cell"),
        };
        return BinaryPrimitives.ReadUInt16LittleEndian(_data.AsSpan(off));
    }

    /// <summary>The bytes of a saved region as the file holds them.</summary>
    public byte[] Region(string name) => _data[RegionOffset(name)..(RegionOffset(name) + RegionSize(name))];

    public ReadOnlySpan<byte> ScriptArea => _data.AsSpan(OffScript, ScriptSize);

    /// <summary>
    /// $4BF2, the script the area loop runs (low byte: NEWECL stores the id byte DS:8B78). 0 = a new game: the loop
    /// starts script 1 and loads it by id (cotab-ecl.md "Loading a save"); the shipped save is one.
    /// </summary>
    public int ScriptId => Cell(0x4BF2) & 0xFF;

    /// <summary>$4BC5, the map loaded (a script may keep its caller's map, so not the script id).</summary>
    public int MapId => Cell(0x4BC5) & 0xFF;

    /// <summary>$7F12, the disk the loader makes current (DS:5C08 := low byte).</summary>
    public int DiskCell => Cell(0x7F12) & 0xFF;

    /// <summary>The five position bytes DS:7229..722D: x, y, facing, wall ahead, event byte.</summary>
    public ReadOnlySpan<byte> Position => _data.AsSpan(OffPosition, 5);

    /// <summary>Byte 12806: DS:4FD4, the previous game mode (the loader then sets DS:4FD4 := the saved DS:4FD3, so this
    /// byte is read but has no effect).</summary>
    public byte PreviousMode => _data[OffPreviousMode];

    /// <summary>Byte 12807: DS:4FD3, the game mode when saved (the loader clears it after the reloads).</summary>
    public byte Mode => _data[OffMode];

    /// <summary>The three wall-set slots DS:722E + 4(k−1) (s16 WALLDEF id, s16 symbol slot), k = 1..3; id −1 = empty.</summary>
    public IReadOnlyList<(short Id, short Slot)> WallSets =>
        [.. Enumerable.Range(0, 3).Select(k => (
            BinaryPrimitives.ReadInt16LittleEndian(_data.AsSpan(OffWallSets + 4 * k)),
            BinaryPrimitives.ReadInt16LittleEndian(_data.AsSpan(OffWallSets + 4 * k + 2))))];

    /// <summary>Byte 12820: the member count the writer counted along the party list.</summary>
    public byte PartySize => _data[OffPartySize];

    /// <summary>The 328 bytes of the eight string[40] stem slots, as written (stack leftovers after each stem).</summary>
    public byte[] NameSlots => _data[OffNames..Size];

    /// <summary>The members' file stems (<c>CHRDATxn</c>), in party order.</summary>
    public IReadOnlyList<string> PartyFileStems =>
        [.. Enumerable.Range(0, Math.Min((int)PartySize, 8))
            .Select(i => OffNames + 41 * i)
            .Select(p => Encoding.ASCII.GetString(_data, p + 1, Math.Min((int)_data[p], 40)))];

    /// <summary>
    /// Bytes of the saved script area that differ from ECL block <paramref name="block"/> without its 2-byte prefix,
    /// the rest of the area zero (the loader tpov_004c:036c clears 0x1E00 bytes, then copies the block). 0 = the save
    /// holds exactly that block.
    /// </summary>
    public int ScriptAreaMismatches(ReadOnlySpan<byte> block)
    {
        var body = block.Length >= 2 ? block[2..] : [];
        var area = ScriptArea;
        int bad = 0;
        for (int i = 0; i < area.Length; i++)
            if (area[i] != (i < body.Length ? body[i] : 0))
                bad++;
        return bad;
    }

    /// <summary>
    /// Fills the VM memory as the loader <c>tpov_00a1:37b5</c> leaves it: the three word areas and the script area as
    /// saved, the position DS:7229–722D, DS:4FD4 = the saved DS:4FD3 and DS:4FD3 = 0 (the last two stores), and the
    /// disk DS:5C08 = $7F12's low byte (view case 0x312; the writer copied the disk byte there, so it equals
    /// <see cref="Disk"/> in every save the program writes), and the game speed DS:4FC2 = $4BFC's low byte
    /// (<see cref="EclMemory.GameSpeed"/>, PoR's DS:49E2). DS:4FD7 / 4FD8 are in <see cref="CotabLoadResult"/>; $7F3E (the member count) is set by <see cref="ApplyTo(EclVm, Func{string, byte[]?})"/>.
    /// </summary>
    public void ApplyTo(EclMemory memory)
    {
        for (int i = 0; i < 1024; i++)
            memory.Cells4900[i] = BinaryPrimitives.ReadUInt16LittleEndian(_data.AsSpan(Off4B00 + 2 * i));
        for (int i = 0; i < 1024; i++)
            memory.Cells6B00[i] = BinaryPrimitives.ReadUInt16LittleEndian(_data.AsSpan(Off7C00 + 2 * i));
        for (int i = 0; i < 512; i++)
            memory.Cells9700[i] = BinaryPrimitives.ReadUInt16LittleEndian(_data.AsSpan(Off7A00 + 2 * i));
        ScriptArea.CopyTo(memory.ScriptArea);
        var p = Position;
        memory.Position.X = p[0];
        memory.Position.Y = p[1];
        memory.Position.Facing = p[2];
        memory.Position.WallAhead = p[3];
        memory.Position.EventByte = p[4];
        memory.Disk = (byte)DiskCell;
        memory.GameSpeed = (byte)Cell(0x4BFC); // DS:4FC2, the game speed (Alter > Speed; the delays' factor)
        memory.PreviousGameMode = Mode;
        memory.GameMode = 0;
    }

    /// <summary>
    /// The loader into the VM: memory as <see cref="ApplyTo(EclMemory)"/>, the party, the current script = $4BF2 on
    /// the disk. The party comes from the member files the save names: <paramref name="readFile"/> (file name → bytes,
    /// null when absent) gives <c>&lt;stem&gt;.SAV</c> (422 bytes), <c>.SWG</c> (items) and <c>.FX</c> (effects); a
    /// member whose <c>.SAV</c> is missing is skipped, as the loader does (it tests the file first). Each member then
    /// goes through LoadChar (<c>tpov_00a1:22a0</c>: the list pointers zeroed, then the recalculations
    /// <see cref="EclVm.CotabLoadRecalc"/>, which also runs an NPC's second <c>tpov_00fe:03c6</c>) and
    /// <c>tpov_00a1:360a</c> (icon slot 0x143, $7F3E + 1). After all members: the roster files
    /// <c>tpov_00a1:0c90</c> erases (<see cref="CotabLoadResult.ErasedFiles"/>, a host file operation) and the combat
    /// icons (<c>_0a90(1)</c> for 0xF7 &lt; 0x80, else <c>tpov_012a_01d0</c>: display). Run <see cref="EclVm.RunLoadedGame"/> next (DS:4FDB = 1).
    /// </summary>
    public CotabLoadResult ApplyTo(EclVm vm, Func<string, byte[]?> readFile)
    {
        var m = vm.Memory;
        ApplyTo(m);
        var party = new EclParty();
        bool missingRecalc = false;
        foreach (var stem in PartyFileStems)
        {
            if (readFile(stem + ".SAV") is not { } sav)
                continue;
            var c = new EclCharacter(sav, EclProfiles.Cotab13.RecordSize);
            if (readFile(stem + ".SWG") is { } items)
                c.Items.AddRange(items.Chunk(EclCharacter.ItemRecordSize).Where(r => r.Length == EclCharacter.ItemRecordSize));
            if (readFile(stem + ".FX") is { } fx)
                c.Effects.AddRange(fx.Chunk(EclCharacter.EffectRecordSize).Where(r => r.Length == EclCharacter.EffectRecordSize));
            // LoadChar (tpov_00a1:22a0, Curse mode DS:759E = 0): the record's list pointers zeroed (0x14D items, 0xF2
            // effects, 0x18D combat record, 0x189 next), each item's next pointer +0x2A and each effect's +5 zeroed as
            // they are chained; then tpov_00ed:0c20 and tpov_00fe:03c6 (with tpov_00a1:360a's second 03c6 for an NPC,
            // all in CotabLoadRecalc)
            foreach (int o in (int[])[0x14D, 0x14F, 0xF2, 0xF4, 0x18D, 0x18F, 0x189, 0x18B])
                c.Record.AsSpan(o, 2).Clear();
            foreach (var it in c.Items)
                it.AsSpan(0x2A, 4).Clear();
            foreach (var e in c.Effects)
                e.AsSpan(5, 4).Clear();
            // tpov_00a1:360a: appended, current, icon slot 0x143 = lowest of 0..7 unused (the members before it hold
            // 0..n-1), $7F3E + 1 (cleared to 0 before the members)
            if (party.Members.Count < 8)
                c[CreatureField.IconOrder] = (byte)party.Members.Count;
            party.Members.Add(c);
            if (vm.CotabLoadRecalc is { } recalc)
                recalc(c);
            else
                missingRecalc = true;
        }
        if (missingRecalc)
            vm.Diagnostics.Add("load: LoadChar's recalculations (tpov_00ed:0c20, tpov_00fe:03c6) not wired (Curse's program needed); the records keep their file bytes");
        vm.Memory.Write(vm.Profile.Cells.PartySize, (ushort)party.Members.Count);
        party.CurrentIndex = 0;
        m.Party = party;
        vm.SetCurrentScript(ScriptId, m.Disk);
        // tpov_00a1:0c90 per member: <DS:5C0A><roster stem>.GUY / .SWG / .FX erased when present (a file operation of the
        // host); then per member tpov_00a1:0a90(1) (0xF7 < 0x80) or tpov_012a:01d0(0x143, 0x126, "CPIC"): combat icons, display
        var erased = party.Members.SelectMany(c => (string[])[".GUY", ".SWG", ".FX"], (c, ext) => RosterStem(c.Name) + ext).ToList();
        return Load(Cell(0x4BE6)) with
        {
            ErasedFiles = erased,
            Ds4FD7 = (byte)(Cell(0x4BFF) >> 1),
            Ds4FD8 = (byte)(Cell(0x4BFF) & 1),
            Ds4FC2 = (byte)Cell(0x4BFC),
        };
    }

    /// <summary>The roster file stem of a name (root:61ea: space and <c>. * , ? / \ : ; |</c> removed, eight characters
    /// kept, upper case; GoldBox.Characters <c>CotabCharacterFiles.Stem</c>).</summary>
    private static string RosterStem(string name)
    {
        var t = new string([.. name.Where(ch => !" .*,?/\\:;|".Contains(ch))]);
        return (t.Length > 8 ? t[..8] : t).ToUpperInvariant();
    }

    /// <summary>
    /// The main menu's Load as the program does it: <see cref="ApplyTo(EclVm, Func{string, byte[]?})"/>, then
    /// <see cref="EclVm.RunLoadedGame"/> (DS:4FDB = 1, the area loop's entry, vector 4). The caller loads the map and
    /// wall sets <see cref="CotabLoadResult"/> names before the vectors need them.
    /// </summary>
    public (CotabLoadResult Load, EclRunResult Run) LoadGame(EclVm vm, Func<string, byte[]?> readFile, int maxSteps = 100_000)
    {
        var load = ApplyTo(vm, readFile);
        return (load, vm.RunLoadedGame(maxSteps));
    }

    /// <summary>
    /// What the loader reads after the memory (OVR 0x1F438–0x1F468), from the saved view flag $4BE6: with $4BE6 = 0,
    /// BIGPIC 121 only (<c>tpov_0110_080c(0x79)</c>); else, when the saved DS:4FD3 ≠ 0, the map $4BC5 (<c>tpov_0116_130d</c>) when
    /// DS:722E (the first wall-set slot's id, restored from offset 12808) is above 0, and each wall-set slot whose id is
    /// above 0 (<c>tpov_0116_1025(slot, id)</c>). Otherwise the map and the wall sets in memory stay as they were.
    /// </summary>
    public CotabLoadResult Load(int viewFlag)
    {
        bool sets = viewFlag != 0 && Mode != 0;
        return new CotabLoadResult(
            ReadsMap: sets && WallSets[0].Id > 0,
            WallSetLoads: sets ? [.. WallSets.Where(w => w.Id > 0)] : [],
            BigPicture121: viewFlag == 0);
    }

    /// <summary>The save file name of a slot (<c>SAVGAM&lt;letter&gt;.DAT</c>).</summary>
    public static string FileName(char letter) => $"SAVGAM{char.ToUpperInvariant(letter)}.DAT";

    /// <summary>The file stem of member <paramref name="n"/> (1-based) of slot <paramref name="letter"/>: "CHRDAT" + letter + Str(n).</summary>
    public static string Stem(char letter, int n) => $"CHRDAT{char.ToUpperInvariant(letter)}{n}";
}

/// <summary>What Curse's loader reads from the game files after the memory (<see cref="CotabSaveGame.Load"/>).</summary>
/// <param name="ReadsMap">The map $4BC5 is read (<c>tpov_0116_130d</c>).</param>
/// <param name="WallSetLoads">The wall-set slots loaded (<c>tpov_0116_1025(slot, id)</c>), in slot order.</param>
/// <param name="BigPicture121">$4BE6 = 0: BIGPIC 121 is loaded instead (<c>tpov_0110_080c(0x79)</c>).</param>
public sealed record CotabLoadResult(bool ReadsMap, IReadOnlyList<(short Id, short Slot)> WallSetLoads, bool BigPicture121)
{
    /// <summary>The members' roster files the loader erases from the save folder DS:5C0A when present
    /// (<c>tpov_00a1:0c90</c>: stem + <c>.GUY</c>, <c>.SWG</c>, <c>.FX</c>, in party order); the host deletes them.</summary>
    public IReadOnlyList<string> ErasedFiles { get; init; } = [];

    /// <summary>DS:4FD7 = $4BFF shr 1, DS:4FD8 = $4BFF and 1, DS:4FC2 = $4BFC's low byte, as the loader restores them.
    /// DS:4FD7 = pictures on (camp Alter's pictures entry, key P, tpov_009d:1d38), DS:4FD8 = animation on
    /// (its animation entry, key A, offered only with pictures on): with 0 the picture loader <c>tpov_0110:0103</c> keeps
    /// only a picture's first frame. No other reader. DS:4FC2 is the game speed, also put in
    /// <see cref="EclMemory.GameSpeed"/> (its readers: the delay root:57f9 = speed × 100 ms, the text drawing root:50ae
    /// speed × 3 ms a character while DS:4FE2 is set, the hit flash tpov_00ed:218a, the Speed menus tpov_009d:1b7b and
    /// tpov_0057:11fa).</summary>
    public byte Ds4FD7 { get; init; }
    public byte Ds4FD8 { get; init; }
    public byte Ds4FC2 { get; init; }
}
