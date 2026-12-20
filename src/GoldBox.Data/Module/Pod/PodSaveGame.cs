using System.Buffers.Binary;
using System.Text;
using GoldBox.Core.Ecl;

namespace GoldBox.Data.Module.Pod;

/// <summary>
/// <c>SAVGAMx.PTY</c> of Pools of Darkness DOS v1.10 (docs/re/pod-save.md, docs/re/pod-ecl.md section 4; 1,364 bytes;
/// writer <c>tpov_006e:2989</c>, body <c>:2c6b</c>–<c>:2dfe</c>; loader <c>tpov_006e:203e</c>, reader <c>:239d</c>
/// onwards): the 1,024-byte global area ($0001–$0400), the five position bytes, the two mode bytes, the loaded wall-set
/// block and the wall-set loader's second argument, the member count and the eight string[40] member stems. No script
/// bytes: the area loop reloads the script whose id is global byte 0x15 ($0016). The members' files (<c>.SAV</c> the
/// 510-byte record, <c>.THG</c> 63-byte items, <c>.EFX</c> 9-byte effects, the side files absent when empty) are
/// <see cref="MemberFiles"/>'s; the slot's vault <c>VAULTx.DAT</c> is <see cref="PodVault"/>'s. This class is the byte
/// codec and the writer's and loader's decisions; it does not touch the VM (the host's load comes later).
/// </summary>
public sealed class PodSaveGame
{
    public const int Size = 1364, GlobalsSize = 1024, NameSlotSize = 41, MaxMembers = 8;
    public const int OffGlobals = 0, OffPosition = 1024, OffPreviousMode = 1029, OffMode = 1030, OffWallSetBlock = 1031,
        OffWallSetArgument = 1033, OffMemberCount = 1035, OffNames = 1036;

    /// <summary>The member files' record sizes: the record (0x1FE, <c>tpov_006e:0ad8</c> at <c>:0eb2</c>), an item
    /// (0x3F, <c>:0f72</c>) and an effect (9, <c>:1048</c>).</summary>
    public const int RecordSize = 0x1FE, ItemSize = 0x3F, EffectSize = 9;

    /// <summary>The member files' extensions (<c>tpov_006e</c> CS:0A95 <c>.sav</c>, CS:0ACE <c>.thg</c>, CS:0AD3
    /// <c>.efx</c>; the program writes lower case, DOS does not care; the shipped files are upper case).</summary>
    public const string RecordExtension = ".SAV", ItemExtension = ".THG", EffectExtension = ".EFX";

    /// <summary>The record's list heads (far pointers, stale in the file): items at 0x1A7 (next at item +0x2A),
    /// effects at 0x143 (next at effect +5) (<c>tpov_006e:0ad8</c>, <c>:0b42</c> / <c>:0b8b</c>).</summary>
    public const int ItemListHead = 0x1A7, EffectListHead = 0x143;

    /// <summary>The slot letter of the automatic save (PROGRAM 1; directory DS:8750, no menu).</summary>
    public const char AutoSlot = 'Z';

    private readonly byte[] _data;

    public PodSaveGame(byte[] data)
    {
        if (data.Length != Size)
            throw new FormatException($"PoD save game is {data.Length} bytes, expected {Size}");
        _data = data;
    }

    public static PodSaveGame Open(string path) => new(File.ReadAllBytes(path));

    /// <summary>The file's bytes (a copy).</summary>
    public byte[] Bytes => [.. _data];

    /// <summary>Bytes 0–1023: the global area DS:87F8, cells $0001–$0400 (cell $n = byte n − 1).</summary>
    public byte[] Globals => _data[OffGlobals..(OffGlobals + GlobalsSize)];

    /// <summary>A global cell $0001–$0400 (one byte).</summary>
    public byte Global(int address) => address is >= 1 and <= GlobalsSize
        ? _data[OffGlobals + address - 1]
        : throw new ArgumentOutOfRangeException(nameof(address), $"${address:X4} is not a global cell");

    /// <summary>Global byte 0x15 ($0016): the script the area loop loads after a load (pod-ecl.md section 2.5); 0 = a
    /// new game (script 16).</summary>
    public int ScriptId => _data[OffGlobals + 0x15];

    /// <summary>Global byte 0x1F ($0020): the party size (the writer's trim keeps this many members).</summary>
    public int PartySizeGlobal => _data[OffGlobals + 0x1F];

    /// <summary>Global byte 0x21 ($0022): the view flag (3D when not 0; the loader reloads the map and wall set then).</summary>
    public int ViewFlag => _data[OffGlobals + 0x21];

    /// <summary>Bytes 1024–1028: DS:A9F3–A9F7: x, y, facing, the wall ahead (DS:A9F6) and DS:A9F7.</summary>
    public ReadOnlySpan<byte> Position => _data.AsSpan(OffPosition, 5);

    /// <summary>Byte 1029: DS:880D, the previous game mode.</summary>
    public byte PreviousMode => _data[OffPreviousMode];

    /// <summary>Byte 1030: DS:880C, the game mode.</summary>
    public byte Mode => _data[OffMode];

    /// <summary>Bytes 1031–1032: DS:A9F8, the loaded wall-set block (the loader reloads it when above 0 in 3D).</summary>
    public short WallSetBlock => BinaryPrimitives.ReadInt16LittleEndian(_data.AsSpan(OffWallSetBlock));

    /// <summary>Bytes 1033–1034: DS:A9FA, the wall-set loader's second argument (<c>tpov_012a:0fdc</c> stores it at
    /// <c>:111c</c>; LOADFILES passes 0). The wall slot: always 0 (pod-ecl.md).</summary>
    public short WallSetArgument => BinaryPrimitives.ReadInt16LittleEndian(_data.AsSpan(OffWallSetArgument));

    /// <summary>Byte 1035: the members written (counted along the party list, at most 8).</summary>
    public byte MemberCount => _data[OffMemberCount];

    /// <summary>Bytes 1036–1363: the eight string[40] stem slots as written (stack leftovers after each stem).</summary>
    public byte[] NameSlots => _data[OffNames..Size];

    /// <summary>The members' file stems (<c>CHRDATxn</c>), in party order (the loader reads <see cref="MemberCount"/> names).</summary>
    public IReadOnlyList<string> PartyFileStems =>
        [.. Enumerable.Range(0, Math.Min((int)MemberCount, MaxMembers))
            .Select(i => OffNames + NameSlotSize * i)
            .Select(p => Encoding.ASCII.GetString(_data, p + 1, Math.Min((int)_data[p], 40)))];

    /// <summary>
    /// The members' files as the loader reads them (<c>tpov_006e:10ba</c> per name: the 0x1FE-byte <c>.SAV</c>, then,
    /// when present, 63-byte items from <c>.THG</c> (<c>:15f9</c>, <c>:167b</c>) and 9-byte effects from <c>.EFX</c>
    /// (<c>:18e4</c>, <c>:1956</c>) while whole records come; the program relinks the lists in memory, the stale pointers
    /// in the file stay as they are here). A missing <c>.SAV</c> is skipped here; the program's handling of one is not
    /// read (file handling: machine, s193). <paramref name="readFile"/>: file name → bytes, null when absent.
    /// </summary>
    public IReadOnlyList<PodMemberFiles> ReadMembers(Func<string, byte[]?> readFile)
    {
        var list = new List<PodMemberFiles>();
        foreach (var stem in PartyFileStems)
            if (readFile(stem + RecordExtension) is { } sav)
                list.Add(new PodMemberFiles(stem, sav, readFile(stem + ItemExtension), readFile(stem + EffectExtension)));
        return list;
    }

    /// <summary>
    /// What the loader does after the bytes (<c>tpov_006e:239d</c> onwards) for save kind <paramref name="kind"/>
    /// (DS:AE83: 1 = a <c>.PTY</c> from the slot menu, 2 = the slot-Z <c>.PTY</c>; 0, a Silver Blades
    /// <c>savgam?.dat</c>, is not this file): DS:8811 := 1 only for kind 1 (<c>:2352</c>; so the first init after a
    /// slot-Z load clears $0097–$00C8); DS:D925 := the letter; global byte 0x1F := 0, then the members join one by one;
    /// in 3D (global byte 0x21 ≠ 0) with DS:A9F8 &gt; 0 the map global byte 0x12 (<c>tpov_012a:1150</c>) and the wall
    /// set (<c>tpov_012a:0fdc(A9F8, A9FA)</c>) are reloaded, outdoors <c>tpov_0111:0b1c</c>. Kind 2 erases the save
    /// file after reading it (<c>0x5c3:0174</c>), and the member loader erases each member's <c>.sav</c> / <c>.thg</c>
    /// / <c>.efx</c> after reading them (<c>:156c</c>, <c>:18a7</c>, <c>:1a30</c>).
    /// </summary>
    public PodLoadResult Load(char letter, int kind = 1)
    {
        if (kind is not (1 or 2))
            throw new ArgumentOutOfRangeException(nameof(kind), "a .PTY is save kind 1 (slot menu) or 2 (slot Z)");
        bool view3D = ViewFlag != 0;
        return new PodLoadResult(
            ScriptId: ScriptId,
            KeepsInitCells: kind == 1,
            ReloadsWallSet: view3D && WallSetBlock > 0,
            ReloadsOverland: !view3D,
            ErasesSaveFile: kind == 2,
            VaultSlot: char.ToUpperInvariant(letter));
    }

    /// <summary>
    /// The save writer <c>tpov_006e:2989</c> after its slot menu and room test (<c>:2c6b</c>–<c>:2dfe</c>): the global
    /// area, the position, DS:880D, DS:880C, DS:A9F8, DS:A9FA, the member count (up to 8) and one string[40] per member,
    /// "CHRDAT" + letter + Str(k) (the stack buffer's leftovers are written as 0 here); then per member
    /// <c>tpov_006e:0ad8(stem, record)</c> (<see cref="MemberFiles"/>) and <c>tpov_006e:09f2(record)</c>, which erases the
    /// member's roster files (the name's stem + <c>.pc</c> / <c>.thg</c> / <c>.efx</c>; a host file operation, not here). <paramref name="trim"/> is the writer's first
    /// argument: members past <paramref name="globals"/>' byte 0x1F (the party size) are dropped first
    /// (<c>tpov_0075:3770</c>). The vault is <see cref="PodVault.SaveStep"/>.
    /// </summary>
    public static PodSaveFiles Build(byte[] globals, ReadOnlySpan<byte> position, byte previousMode, byte mode,
        short wallSetBlock, short wallSetArgument, IReadOnlyList<EclCharacter> party, char letter, bool trim = false)
    {
        if (globals.Length != GlobalsSize)
            throw new ArgumentException($"the global area is {GlobalsSize} bytes", nameof(globals));
        if (position.Length != 5)
            throw new ArgumentException("five position bytes", nameof(position));
        letter = char.ToUpperInvariant(letter);
        var members = trim ? party.Take(globals[0x1F]).ToList() : [.. party];
        var d = new byte[Size];
        globals.CopyTo(d, OffGlobals);
        position.CopyTo(d.AsSpan(OffPosition));
        d[OffPreviousMode] = previousMode;
        d[OffMode] = mode;
        BinaryPrimitives.WriteInt16LittleEndian(d.AsSpan(OffWallSetBlock), wallSetBlock);
        BinaryPrimitives.WriteInt16LittleEndian(d.AsSpan(OffWallSetArgument), wallSetArgument);
        int n = Math.Min(members.Count, MaxMembers);
        d[OffMemberCount] = (byte)n;
        var files = new List<(string Name, byte[] Bytes)>();
        var erased = new List<string>();
        for (int k = 0; k < n; k++)
        {
            string stem = Stem(letter, k + 1);
            int at = OffNames + NameSlotSize * k;
            d[at] = (byte)stem.Length;
            Encoding.ASCII.GetBytes(stem).CopyTo(d, at + 1);
            var c = members[k];
            files.AddRange(MemberFiles(stem, c.Record, c.Items, c.Effects));
            if (c.Items.Count == 0)
                erased.Add(stem + ItemExtension);
            if (c.Effects.Count == 0)
                erased.Add(stem + EffectExtension);
        }
        return new PodSaveFiles(FileName(letter), d, files, erased);
    }

    /// <summary>
    /// <c>tpov_006e:0ad8(stem, record)</c>: <c>stem.SAV</c> = the 0x1FE-byte record (<c>:0eb2</c>); <c>stem.THG</c> is
    /// erased (<c>:0ef0</c>) and written only when the item list 0x1A7 is not nil, each item's 0x3F bytes in list order
    /// (<c>:0f47</c>–<c>:0f93</c>; no containers); <c>stem.EFX</c> the same with the effect list 0x143 and 9-byte records
    /// (<c>:0fc6</c>–<c>:1069</c>). Absent side file = empty list.
    /// </summary>
    public static IReadOnlyList<(string Name, byte[] Bytes)> MemberFiles(string stem, byte[] record,
        IReadOnlyList<byte[]> items, IReadOnlyList<byte[]> effects)
    {
        if (record.Length != RecordSize)
            throw new ArgumentException($"a PoD record is {RecordSize} bytes", nameof(record));
        var list = new List<(string, byte[])> { (stem + RecordExtension, [.. record]) };
        if (items.Count > 0)
            list.Add((stem + ItemExtension, [.. items.SelectMany(r => r)]));
        if (effects.Count > 0)
            list.Add((stem + EffectExtension, [.. effects.SelectMany(r => r)]));
        return list;
    }

    /// <summary>The save file name of a slot (<c>savgam</c> + letter + <c>.pty</c>, upper case here; A..J from the menu, Z automatic).</summary>
    public static string FileName(char letter) => $"SAVGAM{char.ToUpperInvariant(letter)}.PTY";

    /// <summary>The file stem of member <paramref name="n"/> (1-based) of slot <paramref name="letter"/>: "CHRDAT" + letter + Str(n).</summary>
    public static string Stem(char letter, int n) => $"CHRDAT{char.ToUpperInvariant(letter)}{n}";

    /// <summary>The slot letter of a save file name (<c>SAVGAMx.PTY</c>, x = A..J or Z), else null.</summary>
    public static char? SlotOfFile(string? name) =>
        name is { Length: 11 } n && n.StartsWith("SAVGAM", StringComparison.OrdinalIgnoreCase)
            && n.EndsWith(".PTY", StringComparison.OrdinalIgnoreCase)
            && char.ToUpperInvariant(n[6]) is var ch && ch is (>= 'A' and <= 'J') or AutoSlot ? ch : null;
}

/// <summary>One member's files as read (<see cref="PodSaveGame.ReadMembers"/>): the record and the raw side files (null when absent).</summary>
public sealed record PodMemberFiles(string Stem, byte[] Record, byte[]? Items, byte[]? Effects);

/// <summary>What PoD's save writer wrote (<see cref="PodSaveGame.Build"/>): the <c>.PTY</c>, the member files, and
/// the side files it erased (empty lists). The vault is a separate step (<see cref="PodVault.SaveStep"/>).</summary>
public sealed record PodSaveFiles(string SaveName, byte[] Pty, IReadOnlyList<(string Name, byte[] Bytes)> Files,
    IReadOnlyList<string> ErasedFiles)
{
    /// <summary>A reader of the written files by name (any case).</summary>
    public byte[]? Read(string name) =>
        string.Equals(name, SaveName, StringComparison.OrdinalIgnoreCase) ? Pty
        : Files.FirstOrDefault(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)).Bytes;
}

/// <summary>What PoD's loader does besides reading the bytes (<see cref="PodSaveGame.Load"/>).</summary>
/// <param name="ScriptId">The script the area loop loads ($0016).</param>
/// <param name="KeepsInitCells">DS:8811 := 1: the next script init keeps $0097–$00C8 (kind 1 only).</param>
/// <param name="ReloadsWallSet">3D and DS:A9F8 &gt; 0: map global byte 0x12 and the wall set (A9F8, A9FA) are reloaded.</param>
/// <param name="ReloadsOverland">Outdoors (global byte 0x21 = 0): <c>tpov_0111:0b1c</c>.</param>
/// <param name="ErasesSaveFile">Slot Z (kind 2): the <c>.PTY</c> is erased after reading.</param>
/// <param name="VaultSlot">DS:D925 := the letter: the slot whose vault is current.</param>
public sealed record PodLoadResult(int ScriptId, bool KeepsInitCells, bool ReloadsWallSet, bool ReloadsOverland,
    bool ErasesSaveFile, char VaultSlot);
