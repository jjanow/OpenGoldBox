using System.Buffers.Binary;
using System.Text;

namespace GoldBox.Data.Module.Cotab;

/// <summary>
/// <c>SAVGAMx.DAT</c> of Curse of the Azure Bonds DOS v1.3 (docs/re/cotab-character-format.md "Save game", 13,149
/// bytes; writer <c>tpov_00a1:3f5e</c>, loader <c>tpov_00a1:37b5</c>): the disk byte, the three 16-bit VM areas in
/// the file's order ($4B00, $7C00, $7A00), the 7,680-byte script area, the party position, the two mode bytes, the three
/// wall-set slots, the party size and the eight member stems. Read only: the engine has no Curse game host yet.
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

    /// <summary>Byte 12806: DS:4FD4, the previous game mode (the loader then sets DS:4FD4 := the saved DS:4FD3).</summary>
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

    /// <summary>The save file name of a slot (<c>SAVGAM&lt;letter&gt;.DAT</c>).</summary>
    public static string FileName(char letter) => $"SAVGAM{char.ToUpperInvariant(letter)}.DAT";

    /// <summary>The file stem of member <paramref name="n"/> (1-based) of slot <paramref name="letter"/>: "CHRDAT" + letter + Str(n).</summary>
    public static string Stem(char letter, int n) => $"CHRDAT{char.ToUpperInvariant(letter)}{n}";
}
