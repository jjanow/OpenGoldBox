namespace GoldBox.Core.Ecl;

/// <summary>
/// A creature record addressed by Pools of Darkness' offsets, for the ported routines that cite them (<c>r[0x151 + k]</c>). On Pools'
/// own 510 bytes it is the array. On The Dark Queen of Krynn's 414 bytes each offset is translated to the place of the same
/// field: <see cref="CreatureLayout.Pod"/>'s fields against <see cref="CreatureLayout.Dqk"/>'s, so a Pools routine runs on both. A field Dark Queen lacks
/// throws, but for <see cref="Absent"/>; the known spells (Pools a byte each at 0xB2 + id) are Dark Queen's bits (<see cref="DqkRecord.Knows"/>).
/// </summary>
/// <remarks>
/// What the translation can't give, because the value means something else: the class at index 1 is a druid in Pools and a knight in
/// Dark Queen; the race numbers differ (<see cref="IsHuman"/>, <see cref="IsCreature"/>, <see cref="IsElf"/>; a rule that names another race needs its own test); the druid spells there are the ranger's. A <c>byte[]</c> converts by its length.
/// </remarks>
public sealed class PodRecordView
{
    /// <summary>The record itself, at its own game's offsets.</summary>
    public byte[] Bytes { get; }

    private readonly short[]? _map;
    private readonly EclCharacter? _owner;

    private const short NoField = -1, NoFieldReadsZero = -2, Bit = 0x1000;

    /// <param name="owner">Set: writes go through the character's indexer, which looks after hit points above 255.</param>
    public PodRecordView(byte[] record, EclCharacter? owner = null)
    {
        Bytes = record;
        _owner = owner;
        _map = record.Length == DqkRecord.Size ? DqkMap : null;
    }

    public static implicit operator PodRecordView(byte[] record) => new(record);

    /// <summary>True on Dark Queen's record.</summary>
    public bool IsDqk => _map is not null;

    /// <summary>The race that changes class instead of having several: Pools 5, the Krynn games 6.</summary>
    public bool IsHuman => this[0xAD] == (IsDqk ? 6 : 5);

    /// <summary>No race of the game's people: Pools 6, Dark Queen 7 (its overlay 10 tests "race == 7").</summary>
    public bool IsCreature => this[0xAD] == (IsDqk ? 7 : 6);

    /// <summary><see cref="IsCreature"/> where the program compares (a signed byte) instead of testing for the one number.</summary>
    public bool IsCreatureOrAbove => (sbyte)this[0xAD] >= (IsDqk ? 7 : 6);

    /// <summary>An elf, who can't be raised: Pools 0, Dark Queen 0 and 1 (overlays 8 and 10).</summary>
    public bool IsElf => this[0xAD] <= (IsDqk ? 1 : 0);

    /// <summary><see cref="IsElf"/> where the program compares a signed byte.</summary>
    public bool IsElfOrBelow => (sbyte)this[0xAD] <= (IsDqk ? 1 : 0);

    public byte this[int offset]
    {
        get
        {
            if (_map is null)
                return Bytes[offset];
            if (offset < NameSize)
                return NameByte(offset);
            int at = _map[offset];
            return at >= Bit ? (byte)(DqkRecord.Knows(Bytes, at - Bit) ? 1 : 0)
                : at >= 0 ? Bytes[at]
                : at == NoFieldReadsZero ? (byte)0 : throw Missing(offset);
        }
        set
        {
            if (_map is not null && offset < NameSize)
            {
                SetNameByte(offset, value);
                return;
            }
            int at = _map is null ? offset : _map[offset];
            if (at >= Bit && _map is not null)
                DqkRecord.SetKnown(Bytes, at - Bit, value != 0);
            else if (at >= 0)
            {
                if (_owner is not null)
                    _owner[at] = value;
                else
                    Bytes[at] = value;
            }
            else if (at != NoFieldReadsZero)
                throw Missing(offset);
        }
    }

    private const int NameSize = 16;

    private static readonly int NameAt = CreatureLayout.Dqk.Offset(CreatureField.Name);

    // Pools' name is a length byte and 15 characters, Dark Queen's 15 characters and a 0: byte 0 here is the length up to the 0
    private byte NameByte(int k)
    {
        var name = Bytes.AsSpan(NameAt, NameSize);
        int end = name.IndexOf((byte)0);
        return k == 0 ? (byte)(end < 0 ? NameSize - 1 : end) : name[k - 1];
    }

    private void SetNameByte(int k, byte value)
    {
        var name = Bytes.AsSpan(NameAt, NameSize);
        if (k != 0)
        {
            name[k - 1] = value;
            return;
        }
        int length = NameByte(0), wanted = Math.Min((int)value, NameSize - 1);
        if (wanted > length)
            name[length..wanted].Fill((byte)' ');
        name[wanted..].Clear();
    }

    /// <summary>The offset in this record of the byte Pools keeps at <paramref name="offset"/>.</summary>
    /// <exception cref="CreatureFieldException">The game has no such byte, or keeps it as a bit.</exception>
    public int OffsetOf(int offset) => _map is null ? offset : _map[offset] is >= 0 and < Bit and var at ? at : throw Missing(offset);

    public ushort Word(int offset) => (ushort)(this[offset] | this[offset + 1] << 8);

    public void SetWord(int offset, ushort value)
    {
        this[offset] = (byte)value;
        this[offset + 1] = (byte)(value >> 8);
    }

    public uint DWord(int offset) => (uint)(Word(offset) | Word(offset + 2) << 16);

    public void SetDWord(int offset, uint value)
    {
        SetWord(offset, (ushort)value);
        SetWord(offset + 2, (ushort)(value >> 16));
    }

    /// <summary>Zeroes <paramref name="count"/> bytes of Pools' record from <paramref name="offset"/>.</summary>
    public void Clear(int offset, int count)
    {
        for (int i = 0; i < count; i++)
            this[offset + i] = 0;
    }

    private static CreatureFieldException Missing(int offset) =>
        new($"the {CreatureLayout.Dqk.Name} creature record has no byte for Pools' offset 0x{offset:X}");

    /// <summary>
    /// Pools' bytes with no place in Dark Queen's record that a shared routine still passes over: they read 0 and a write is dropped. The last four of the
    /// 141 memorised places (Dark Queen has 137), the treasure share and the word after it, the six icon colours (a picture there).
    /// </summary>
    public static IReadOnlyList<(int Offset, int Count)> Absent { get; } = [(0x1E + 137, 4), (0x148, 3), (0x19E, 6)];

    /// <summary>Fields Pools' layout does not name, or names otherwise: offset, Dark Queen's field.</summary>
    private static readonly (int Offset, CreatureRef Field, int Count)[] Others =
    [
        (PodRecord.Money, CreatureField.Steel, 2), // Pools: platinum, gems, jewelry
        (PodRecord.Money + 2, CreatureField.Gems, 2),
        (PodRecord.Money + 4, CreatureField.Jewelry, 2),
        (PodRecord.Undead, CreatureField.UndeadTurnIndex, 1),
        (PodRecord.LevelsHighest, CreatureField.LevelsHighest, 7),
        (PodRecord.ExperienceHighest, CreatureField.ExperienceHighest, 4),
        (PodRecord.TypeFlags, CreatureField.CreatureTypeFlags, 1),
        (PodRecord.TypeByte, CreatureField.TypeByte, 1),
        (PodRecord.MagicResistance, CreatureField.MagicResistance, 1),
        (0x198, CreatureField.XpBase, 2),
    ];

    private static readonly short[] DqkMap = BuildDqkMap();

    private static short[] BuildDqkMap()
    {
        var (pod, dqk) = (CreatureLayout.Pod, CreatureLayout.Dqk);
        var map = new short[pod.RecordSize];
        Array.Fill(map, NoField);
        foreach (var f in CreatureField.All)
            if (pod.Slot(f) is { } from && dqk.Slot(f) is { } to && f != CreatureField.Name)
                for (int i = 0; i < Math.Min(from.Count, to.Count); i++)
                    map[from.Offset + i * from.Stride] = (short)(to.Offset + i * to.Stride);
        foreach (var (offset, field, count) in Others)
            for (int i = 0; i < count; i++)
                map[offset + i] = (short)dqk.Offset(field + i);
        // cleric, druid and mage: nine levels each, side by side in both records (0x17D..0x197; 0x61ED7 clears them as one block)
        for (int i = 0; i < 27; i++)
            map[pod.Offset(CreatureField.ClericSlots) + i] = (short)(dqk.Offset(CreatureField.ClericSlots) + i);
        for (int id = 1; id < pod.Count(CreatureField.SpellsKnown); id++)
            map[pod.Offset(CreatureField.SpellsKnown) + id] = (short)(Bit + id);
        map[PodRecord.CanTrain] = DqkRecord.CanTrain;
        foreach (var (offset, count) in Absent)
            for (int i = 0; i < count; i++)
                map[offset + i] = NoFieldReadsZero;
        return map;
    }
}
