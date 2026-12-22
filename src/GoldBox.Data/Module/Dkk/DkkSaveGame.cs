using System.Buffers.Binary;
using System.Text;
using GoldBox.Core.Ecl;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Data.Module.Dkk;

/// <summary>
/// <c>SAVGAMx.PTY</c> of Death Knights of Krynn DOS v1.10 (docs/re/dkk-save.md; 2,913 bytes; writer <c>tpov_005a:2808</c>, loader
/// <c>:1ef0</c>): Champions' save with byte-wide script cells and four wall-set slots. The disk byte, the 1,024 bytes of
/// $4B00, the 1,024 of $7C00, the 512 of $7A00, the five position bytes, the two mode bytes, the four wall-set slots, the member
/// count and the eight string[40] stems. No script bytes: the area loop loads script $4BF2. The members' files are
/// <see cref="MemberFiles"/>', the slot's vault is <see cref="DkkVault"/>'s. The file's extension is PoD's; its size tells them
/// apart.
/// </summary>
public sealed class DkkSaveGame
{
    public const int Size = 2913, NameSlotSize = 41, MaxMembers = 8, WallSlots = 4;
    public const int OffDisk = 0, Off4B00 = 1, Off7C00 = 0x401, Off7A00 = 0x801, OffPosition = 0xA01, OffPreviousMode = 0xA06,
        OffMode = 0xA07, OffWallSets = 0xA08, OffPartySize = 0xA18, OffNames = 0xA19;

    /// <summary>A member's files: the 216-byte record, the 220-byte caster part, 63-byte items, 9-byte effects.</summary>
    public const string RecordExtension = ".GAM", CasterExtension = ".WIZ", ItemExtension = ".JNK", EffectExtension = ".EFF";

    /// <summary>The record file of a character in the roster (its side files have the member files' extensions).</summary>
    public const string RosterExtension = ".PC";

    /// <summary>LoadChar's list pointers (<c>tpov_005a:10d7</c>), zeroed after the record is read: 0x7D items, 0x3A effects, 0xBD the
    /// fight's own block, 0xB9 the next member. The caster pointer 0xC2 is not among them (<see cref="DkkRecord"/>).</summary>
    public static readonly IReadOnlyList<int> ListPointers = [0x7D, 0x3A, 0xBD, 0xB9];

    /// <summary>The icon slot (+0x72), the NPC byte (+0x3E) and the party size cell $7F3E.</summary>
    public const int IconSlot = 0x72, NpcByte = 0x3E;
    public const ushort PartySizeCell = 0x7F3E;

    /// <summary>The file offset of a saved region by its profile name; the file's order is $4B00, $7C00, $7A00.</summary>
    public static int RegionOffset(string name) => name switch
    {
        "4B00" => Off4B00,
        "7C00" => Off7C00,
        "7A00" => Off7A00,
        _ => throw new FormatException($"region {name} is not in Death Knights' save"),
    };

    /// <summary>The byte count of a saved region in the file: one byte per cell.</summary>
    public static int RegionSize(string name) => name switch
    {
        "4B00" or "7C00" => 0x400,
        "7A00" => 0x200,
        _ => throw new FormatException($"region {name} is not in Death Knights' save"),
    };

    private readonly byte[] _data;

    public DkkSaveGame(byte[] data)
    {
        if (data.Length != Size)
            throw new FormatException($"Death Knights save game is {data.Length} bytes, expected {Size}");
        _data = data;
    }

    public static DkkSaveGame Open(string path) => new(File.ReadAllBytes(path));

    /// <summary>The file's bytes.</summary>
    public ReadOnlySpan<byte> Bytes => _data;

    /// <summary>Byte 0: DS:98A2, the disk (the writer copies it into $7F12 first; the loader takes $7F12).</summary>
    public byte Disk => _data[OffDisk];

    /// <summary>A byte cell of one of the three areas.</summary>
    public byte Cell(int address) => _data[address switch
    {
        >= 0x4B00 and <= 0x4EFF => Off4B00 + (address - 0x4B00),
        >= 0x7A00 and <= 0x7BFF => Off7A00 + (address - 0x7A00),
        >= 0x7C00 and <= 0x7FFF => Off7C00 + (address - 0x7C00),
        _ => throw new ArgumentOutOfRangeException(nameof(address), $"${address:X4} is not a saved cell"),
    }];

    /// <summary>The bytes of a saved region.</summary>
    public byte[] Region(string name) => _data[RegionOffset(name)..(RegionOffset(name) + RegionSize(name))];

    /// <summary>$4BF2, the script the area loop runs; 0 in the shipped save (a new game).</summary>
    public int ScriptId => Cell(0x4BF2);

    /// <summary>$4BC5, the map the loader reads (<c>tpov_00f7:111b</c>).</summary>
    public int MapId => Cell(0x4BC5);

    /// <summary>$7F12, the disk the loader makes current.</summary>
    public int DiskCell => Cell(0x7F12);

    /// <summary>$4BE6, the view flag: 0 = the loader shows BIGPIC 112.</summary>
    public int ViewFlag => Cell(0x4BE6);

    /// <summary>The five position bytes DS:C073-C077: x, y, facing, wall ahead, event byte.</summary>
    public ReadOnlySpan<byte> Position => _data.AsSpan(OffPosition, 5);

    /// <summary>DS:8C4F, the previous game mode.</summary>
    public byte PreviousMode => _data[OffPreviousMode];

    /// <summary>DS:8C4E, the game mode when saved.</summary>
    public byte Mode => _data[OffMode];

    /// <summary>The four wall-set slots DS:C078 + 4k (s16 WALLDEF id, s16 symbol slot), k = 0..3.</summary>
    public IReadOnlyList<(short Id, short Slot)> WallSets =>
        [.. Enumerable.Range(0, WallSlots).Select(k => (
            BinaryPrimitives.ReadInt16LittleEndian(_data.AsSpan(OffWallSets + 4 * k)),
            BinaryPrimitives.ReadInt16LittleEndian(_data.AsSpan(OffWallSets + 4 * k + 2))))];

    /// <summary>The member count.</summary>
    public byte PartySize => _data[OffPartySize];

    /// <summary>The eight string[40] stem slots as written, leftovers of the writer's stack included.</summary>
    public byte[] NameSlots => _data[OffNames..Size];

    /// <summary>The members' file stems (<c>CHRDATxn</c>), in party order.</summary>
    public IReadOnlyList<string> PartyFileStems =>
        [.. Enumerable.Range(0, Math.Min((int)PartySize, MaxMembers))
            .Select(i => OffNames + NameSlotSize * i)
            .Select(p => Encoding.ASCII.GetString(_data, p + 1, Math.Min((int)_data[p], 40)))];

    /// <summary>
    /// What the loader reads after the members: with $4BE6 = 0 BIGPIC 0x70 only; else, when slot 0's id is above 0, the map
    /// $4BC5 (<c>tpov_00f7:111b</c>) and slot 0's wall set (<c>tpov_00f7:0ec5</c>). Champions loads every slot; this loader
    /// only the first.
    /// </summary>
    public (bool ReadsMap, (short Id, short Slot)? WallSetLoad, bool BigPicture112) Load() =>
        ViewFlag == 0 ? (false, null, true)
        : WallSets[0].Id > 0 ? (true, WallSets[0], false) : (false, null, false);

    /// <summary>
    /// The loader's memory part (<c>tpov_005a:1ef0</c>): the three areas (one byte per cell), the position, the game speed from
    /// $4BFC, $7F3E := 0, the disk from $7F12; the previous game mode as saved and the game mode cleared
    /// last (CS:26DE; Champions first makes the saved mode the previous one, this loader does not). $4BFF (pictures x 2 + animation) is the caller's, as in Champions.
    /// </summary>
    public void ApplyTo(EclMemory memory)
    {
        for (int i = 0; i < 0x400; i++)
        {
            memory.Cells4900[i] = _data[Off4B00 + i];
            memory.Cells6B00[i] = _data[Off7C00 + i];
        }
        for (int i = 0; i < 0x200; i++)
            memory.Cells9700[i] = _data[Off7A00 + i];
        var p = Position;
        memory.Position.X = p[0];
        memory.Position.Y = p[1];
        memory.Position.Facing = p[2];
        memory.Position.WallAhead = p[3];
        memory.Position.EventByte = p[4];
        memory.GameSpeed = Cell(0x4BFC);
        SotsbSaveGame.Store(memory, PartySizeCell, 0);
        memory.Disk = (byte)DiskCell;
        memory.PreviousGameMode = PreviousMode;
        memory.GameMode = 0;
    }

    /// <summary>The joined record as LoadChar leaves it before the lists are attached: <see cref="ListPointers"/> zeroed.</summary>
    public static byte[] LoadRecord(byte[] character, byte[]? caster)
    {
        var r = DkkRecord.Join(character, caster);
        foreach (int o in ListPointers)
            r.AsSpan(o, 4).Clear();
        return r;
    }

    /// <summary>
    /// LoadChar <c>tpov_005a:10d7</c> for the game's own files: <see cref="LoadRecord"/>, the 63-byte items and 9-byte effects
    /// with their next pointers zeroed (<see cref="CokSaveGame.ReadItems"/>, <see cref="CokSaveGame.ReadEffects"/>), then the stat
    /// recalculation <c>tpov_00cf:0e46</c> (<see cref="EclVm.CokStatRecalc"/>), the strength step <c>tpov_00c5:16d8(0, record)</c>
    /// (<paramref name="strength"/>) and the class step <c>tpov_00e5:050b</c> (<see cref="EclVm.CokClassRecalc"/>). A step
    /// that is not attached sets <paramref name="recalcMissing"/>.
    /// </summary>
    public static EclCharacter LoadChar(EclVm vm, byte[] character, byte[]? caster, byte[]? items, byte[]? effects,
        Action<EclCharacter>? strength, ref bool recalcMissing)
    {
        var c = new EclCharacter(LoadRecord(character, caster), vm.Profile.RecordSize);
        if (items is not null)
            c.Items.AddRange(CokSaveGame.ReadItems(items));
        if (effects is not null)
            c.Effects.AddRange(CokSaveGame.ReadEffects(effects));
        foreach (var step in (Action<EclCharacter>?[])[vm.CokStatRecalc, strength, vm.CokClassRecalc])
            if (step is not null)
                step(c);
            else
                recalcMissing = true;
        return c;
    }

    /// <summary>
    /// The join <c>tpov_005a:1d90</c> (the loader's and Add's): the icon slot := 0xFF, the record appended and made current,
    /// the icon slot := the lowest of 0..7 no member holds, $7F3E + 1, and the class step again when the NPC byte is 0x80 or
    /// above.
    /// </summary>
    public static void Join(EclVm vm, EclParty party, EclCharacter c, ref bool recalcMissing)
    {
        c[IconSlot] = 0xFF;
        var used = party.Members.Select(m => (int)m[IconSlot]).ToHashSet();
        byte slot = 0;
        while (slot < 8 && used.Contains(slot))
            slot++;
        c[IconSlot] = slot;
        party.Members.Add(c);
        party.CurrentIndex = party.Members.Count - 1;
        SotsbSaveGame.Store(vm.Memory, PartySizeCell, (byte)(SotsbSaveGame.Stored(vm.Memory, PartySizeCell) + 1));
        if (c[NpcByte] < 0x80)
            return;
        if (vm.CokClassRecalc is { } cls)
            cls(c);
        else
            recalcMissing = true;
    }

    /// <summary>
    /// The save writer <c>tpov_005a:2808</c> after its slot menu, disk gate and room test: $4BFC := the game speed (DS:8C3D),
    /// $4BFF := pictures x 2 + animation (DS:8C52, DS:8C54), $7F12 := the disk (DS:98A2), the file, then per member
    /// <see cref="MemberFiles"/> and the roster erase <c>:09dc</c> (a host file operation, not here). The name slots' leftovers
    /// are 0 here. The vault is a step of its own (<see cref="Pod.PodVault.SaveStep"/>).
    /// </summary>
    public static DkkSaveFiles Build(EclMemory m, EclParty party, char letter, byte pictures, byte animation,
        IReadOnlyList<(short Id, short Slot)> wallSets)
    {
        if (wallSets.Count != WallSlots)
            throw new ArgumentException("four wall-set slots", nameof(wallSets));
        letter = char.ToUpperInvariant(letter);
        SotsbSaveGame.Store(m, 0x4BFC, m.GameSpeed);
        SotsbSaveGame.Store(m, 0x4BFF, (byte)(pictures * 2 + animation));
        SotsbSaveGame.Store(m, 0x7F12, m.Disk);
        var d = new byte[Size];
        d[OffDisk] = m.Disk;
        for (int i = 0; i < 0x400; i++)
        {
            d[Off4B00 + i] = (byte)m.Cells4900[i];
            d[Off7C00 + i] = (byte)m.Cells6B00[i];
        }
        for (int i = 0; i < 0x200; i++)
            d[Off7A00 + i] = (byte)m.Cells9700[i];
        var p = m.Position;
        d[OffPosition] = p.X;
        d[OffPosition + 1] = p.Y;
        d[OffPosition + 2] = p.Facing;
        d[OffPosition + 3] = p.WallAhead;
        d[OffPosition + 4] = p.EventByte;
        d[OffPreviousMode] = m.PreviousGameMode;
        d[OffMode] = m.GameMode;
        PutWallSets(d, wallSets);
        int n = Math.Min(party.Members.Count, MaxMembers);
        d[OffPartySize] = (byte)n;
        var files = new List<(string Name, byte[] Bytes)>();
        for (int k = 0; k < n; k++)
        {
            string stem = Stem(letter, k + 1);
            PutStem(d, k, stem);
            var c = party.Members[k];
            files.AddRange(MemberFiles(stem, c.Record, c.Items, c.Effects));
        }
        return new DkkSaveFiles(FileName(letter), d, files);
    }

    internal static void PutWallSets(byte[] d, IReadOnlyList<(short Id, short Slot)> wallSets)
    {
        for (int k = 0; k < WallSlots; k++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(d.AsSpan(OffWallSets + 4 * k), wallSets[k].Id);
            BinaryPrimitives.WriteInt16LittleEndian(d.AsSpan(OffWallSets + 4 * k + 2), wallSets[k].Slot);
        }
    }

    internal static void PutStem(byte[] d, int k, string stem)
    {
        int at = OffNames + NameSlotSize * k;
        d[at] = (byte)stem.Length;
        Encoding.ASCII.GetBytes(stem).CopyTo(d, at + 1);
    }

    /// <summary>
    /// The member writer <c>tpov_005a:0abc</c>: <c>stem.GAM</c> = the 216-byte record; <c>.WIZ</c>, <c>.JNK</c> and
    /// <c>.EFF</c> are erased first and written only when the member has a caster part (pointer 0xC2), items, effects.
    /// </summary>
    public static IReadOnlyList<(string Name, byte[] Bytes)> MemberFiles(string stem, byte[] record,
        IReadOnlyList<byte[]> items, IReadOnlyList<byte[]> effects)
    {
        var (character, caster) = DkkRecord.Split(record);
        var list = new List<(string, byte[])> { (stem + RecordExtension, character) };
        if (caster is not null)
            list.Add((stem + CasterExtension, caster));
        if (items.Count > 0)
            list.Add((stem + ItemExtension, [.. items.SelectMany(r => r)]));
        if (effects.Count > 0)
            list.Add((stem + EffectExtension, [.. effects.SelectMany(r => r)]));
        return list;
    }

    /// <summary>The save file of a slot (A..J).</summary>
    public static string FileName(char letter) => $"SAVGAM{char.ToUpperInvariant(letter)}.PTY";

    /// <summary>The file stem of member <paramref name="n"/> (1-based).</summary>
    public static string Stem(char letter, int n) => $"CHRDAT{char.ToUpperInvariant(letter)}{n}";

    /// <summary>The slot letter of a <c>SAVGAMx.PTY</c>, x = A..J, else null.</summary>
    public static char? SlotOfFile(string? name) => Pod.PodSaveGame.SlotOfFile(name) is >= 'A' and <= 'J' and var c ? c : null;
}

/// <summary>What the save writer wrote (<see cref="DkkSaveGame.Build"/>): the <c>.PTY</c> and the member files.</summary>
public sealed record DkkSaveFiles(string SaveName, byte[] Pty, IReadOnlyList<(string Name, byte[] Bytes)> Files)
{
    /// <summary>A reader of the written files by name (any case).</summary>
    public byte[]? Read(string name) =>
        string.Equals(name, SaveName, StringComparison.OrdinalIgnoreCase) ? Pty
        : Files.FirstOrDefault(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)).Bytes;
}
