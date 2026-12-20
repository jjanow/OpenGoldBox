using System.Buffers.Binary;
using System.Text;

namespace GoldBox.Data.Module.Cok;

/// <summary>
/// <c>SAVGAMx.DAT</c> of Champions of Krynn DOS v1.2 (docs/re/cok-save.md; 5,469 bytes; writer <c>tpov_009e:22de</c>,
/// loader <c>tpov_009e:1b34</c> in cok12): SotSB's layout (docs/re/sotsb-save.md), CoK's data-segment addresses. The disk
/// byte DS:5782, the three 16-bit VM areas in the file's order ($4B00 from DS:4B28, $7C00 from DS:4B2C, $7A00 from
/// DS:4B30), the position DS:6D85 (5 bytes), DS:4B4A and DS:4B49 (previous and current game mode), the three wall-set
/// slots DS:6D8A + 4(k−1), the member count and the eight string[40] member stems. No script bytes (the area loop
/// reloads $4BF2 by id: [?] CoK's area loop is not read). Member files <c>CHRDATxn</c> + <c>.sav</c> (409-byte record),
/// <c>.stf</c> (63-byte items) and <c>.sfx</c> (9-byte effects). A codec only: CoK's VM is headless (G6), so nothing here
/// puts the save into a VM.
/// </summary>
public sealed class CokSaveGame
{
    public const int Size = 5469, RecordFileSize = 0x199, ItemFileRecordSize = 0x3F, EffectFileRecordSize = 9;
    public const int OffDisk = 0, Off4B00 = 1, Off7C00 = 2049, Off7A00 = 4097,
        OffPosition = 5121, OffPreviousMode = 5126, OffMode = 5127, OffWallSets = 5128, WallSetsSize = 12,
        OffPartySize = 5140, OffNames = 5141, NameSlotSize = 41;

    /// <summary>The member files' extensions, as the program spells them in lower case (pools <c>tpov_009e:1b2a</c>
    /// ".sav", <c>:11db</c> ".stf", <c>:11e0</c> ".sfx"; the roster's ".who" at <c>:0a72</c>). DOS names are upper case.</summary>
    public const string RecordExtension = ".SAV", ItemExtension = ".STF", EffectExtension = ".SFX", RosterExtension = ".WHO";

    /// <summary>LoadChar's list pointers (<c>tpov_009e:11e5</c>), zeroed after the record is read: 0x143 items,
    /// 0xE3 effects, 0x183 (an unnamed list pointer [?]), 0x17F next member; four bytes each (far pointers).</summary>
    public static readonly IReadOnlyList<int> ListPointers = [0x143, 0xE3, 0x183, 0x17F];

    /// <summary>The file offset of a saved region by its profile name (<c>ecl-cok-1.2</c>: 4B00, 7A00, 7C00); the
    /// file's order is $4B00, $7C00, $7A00 (writer: DS:4B28, 4B2C, 4B30).</summary>
    public static int RegionOffset(string name) => name switch
    {
        "4B00" => Off4B00,
        "7C00" => Off7C00,
        "7A00" => Off7A00,
        _ => throw new FormatException($"region {name} is not in CoK's save"),
    };

    /// <summary>The byte count of a saved region in the file.</summary>
    public static int RegionSize(string name) => name switch
    {
        "4B00" or "7C00" => 0x800,
        "7A00" => 0x400,
        _ => throw new FormatException($"region {name} is not in CoK's save"),
    };

    private readonly byte[] _data;

    public CokSaveGame(byte[] data)
    {
        if (data.Length != Size)
            throw new FormatException($"CoK save game is {data.Length} bytes, expected {Size}");
        _data = data;
    }

    public static CokSaveGame Open(string path) => new(File.ReadAllBytes(path));

    /// <summary>The file's bytes.</summary>
    public ReadOnlySpan<byte> Bytes => _data;

    /// <summary>Byte 0: DS:5782, the disk digit (the writer first copies it into $7F12; the loader then sets DS:5782 from
    /// $7F12's low byte).</summary>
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

    /// <summary>$4BF2, the script the area loop runs (low byte, as SotSB's). 0 in the shipped save (a new game). [?] CoK's
    /// area loop and its new-game script are not read.</summary>
    public int ScriptId => Cell(0x4BF2) & 0xFF;

    /// <summary>$4BC5, the map the loader reads (<c>tpov_010b_130d</c> with globals offset 0x18A).</summary>
    public int MapId => Cell(0x4BC5) & 0xFF;

    /// <summary>$7F12, the disk the loader makes current (DS:5782 := its low byte, globals offset 0x624 of DS:4B2C).</summary>
    public int DiskCell => Cell(0x7F12) & 0xFF;

    /// <summary>$4BE6, the view flag: 0 = the loader shows BIGPIC 121 (<c>tpov_0105_07ed(0x79)</c>), else the map and
    /// wall sets.</summary>
    public int ViewFlag => Cell(0x4BE6);

    /// <summary>The five position bytes DS:6D85..6D89: x, y, facing, wall ahead, event byte.</summary>
    public ReadOnlySpan<byte> Position => _data.AsSpan(OffPosition, 5);

    /// <summary>Byte 5126: DS:4B4A, the previous game mode (the loader then sets DS:4B4A := the saved DS:4B49).</summary>
    public byte PreviousMode => _data[OffPreviousMode];

    /// <summary>Byte 5127: DS:4B49, the game mode when saved (the loader clears it last).</summary>
    public byte Mode => _data[OffMode];

    /// <summary>The three wall-set slots DS:6D8A + 4(k−1) (s16 WALLDEF id, s16 symbol slot), k = 1..3; id −1 = empty.</summary>
    public IReadOnlyList<(short Id, short Slot)> WallSets =>
        [.. Enumerable.Range(0, 3).Select(k => (
            BinaryPrimitives.ReadInt16LittleEndian(_data.AsSpan(OffWallSets + 4 * k)),
            BinaryPrimitives.ReadInt16LittleEndian(_data.AsSpan(OffWallSets + 4 * k + 2))))];

    /// <summary>Byte 5140: the member count the writer counted along the party list (DS:609A, next at record +0x17F).</summary>
    public byte PartySize => _data[OffPartySize];

    /// <summary>The 328 bytes of the eight string[40] stem slots, as written (stack leftovers after each stem: the
    /// shipped save holds menu text there).</summary>
    public byte[] NameSlots => _data[OffNames..Size];

    /// <summary>The members' file stems (<c>CHRDATxn</c>), in party order.</summary>
    public IReadOnlyList<string> PartyFileStems =>
        [.. Enumerable.Range(0, Math.Min((int)PartySize, 8))
            .Select(i => OffNames + NameSlotSize * i)
            .Select(p => Encoding.ASCII.GetString(_data, p + 1, Math.Min((int)_data[p], 40)))];

    /// <summary>
    /// What the loader reads after the memory (<c>tpov_009e:1b34</c>, the end): with $4BE6 = 0 BIGPIC 121 only; else the
    /// map $4BC5 when the first wall-set slot's id is above 0, and each wall-set slot whose id is above 0
    /// (<c>tpov_010b_1025(slot, id)</c>). SotSB's rule.
    /// </summary>
    public (bool ReadsMap, IReadOnlyList<(short Id, short Slot)> WallSetLoads, bool BigPicture121) Load() =>
        (ViewFlag != 0 && WallSets[0].Id > 0,
         ViewFlag != 0 ? [.. WallSets.Where(w => w.Id > 0)] : [],
         ViewFlag == 0);

    /// <summary>
    /// The 409-byte record as LoadChar <c>tpov_009e:11e5</c> leaves it before the lists are attached: the file's bytes
    /// with <see cref="ListPointers"/> zeroed. Unlike SotSB's LoadChar there is no 0x6D (paladin) step; the two
    /// recalculations after it (<c>tpov_00e6:0d20</c>, <c>tpov_00f7:0433</c>) are not ported [?].
    /// </summary>
    public static byte[] LoadRecord(byte[] record)
    {
        if (record.Length != RecordFileSize)
            throw new FormatException($"CoK character record is {record.Length} bytes, expected {RecordFileSize}");
        var r = (byte[])record.Clone();
        foreach (int o in ListPointers)
            r.AsSpan(o, 4).Clear();
        return r;
    }

    /// <summary>The <c>.stf</c> list as LoadChar reads it: 63-byte records while a whole one is read (no container rule,
    /// unlike SotSB's), each one's +0x2A next pointer zeroed.</summary>
    public static List<byte[]> ReadItems(byte[] file)
    {
        var list = new List<byte[]>();
        for (int at = 0; at + ItemFileRecordSize <= file.Length; at += ItemFileRecordSize)
        {
            var item = file[at..(at + ItemFileRecordSize)];
            item.AsSpan(0x2A, 4).Clear();
            list.Add(item);
        }
        return list;
    }

    /// <summary>The <c>.sfx</c> list as LoadChar reads it: 9-byte records, each one's +5 next pointer zeroed.</summary>
    public static List<byte[]> ReadEffects(byte[] file)
    {
        var list = new List<byte[]>();
        for (int at = 0; at + EffectFileRecordSize <= file.Length; at += EffectFileRecordSize)
        {
            var e = file[at..(at + EffectFileRecordSize)];
            e.AsSpan(5, 4).Clear();
            list.Add(e);
        }
        return list;
    }

    /// <summary>The save file name of a slot (<c>SAVGAM&lt;letter&gt;.DAT</c>; the loader tries A..J, the writer offers
    /// "A B C D E F G H I J").</summary>
    public static string FileName(char letter) => $"SAVGAM{char.ToUpperInvariant(letter)}.DAT";

    /// <summary>The file stem of member <paramref name="n"/> (1-based) of slot <paramref name="letter"/>: "CHRDAT" + letter + Str(n).</summary>
    public static string Stem(char letter, int n) => $"CHRDAT{char.ToUpperInvariant(letter)}{n}";
}
