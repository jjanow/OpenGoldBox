using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// A raw creature record read and written by field, for the Krynn ports that work on the byte array itself (Champions'
/// 409 bytes, Death Knights' 436): the layout comes from the record's length. Writes go to the bytes as the program's do
/// (no wide-HP step; <see cref="EclCharacter"/>'s HP properties have that).
/// </summary>
public readonly struct KrynnRecord
{
    public byte[] Bytes { get; }
    public CreatureLayout Layout { get; }

    public KrynnRecord(byte[] record)
    {
        Bytes = record;
        Layout = CreatureLayout.ForSize(record.Length)
            ?? throw new CreatureFieldException($"no creature layout for a {record.Length}-byte record");
    }

    public static implicit operator KrynnRecord(byte[] record) => new(record);

    public byte this[CreatureRef field]
    {
        get => Bytes[Layout.Offset(field)];
        set => Bytes[Layout.Offset(field)] = value;
    }

    public bool Has(CreatureField field) => Layout.Has(field);

    public int Count(CreatureField field) => Layout.Count(field);

    /// <summary>A byte only one of the programs keeps (the level at the class change, the drained levels): 0 where the
    /// record has none.</summary>
    public byte OrZero(CreatureField field) => Has(field) ? this[field] : (byte)0;

    /// <summary>True when the element lies inside the record (an unbounded index: <see cref="CreatureField.PastEnd"/>).</summary>
    public bool Contains(CreatureRef element) =>
        Layout.Slot(element.Field) is { } s && (uint)(s.Offset + element.Index * s.Stride) < (uint)Bytes.Length;

    public ushort Word(CreatureRef field)
    {
        int at = Layout.Offset(field);
        return (ushort)(Bytes[at] | Bytes[at + 1] << 8);
    }

    public void SetWord(CreatureRef field, ushort value)
    {
        int at = Layout.Offset(field);
        Bytes[at] = (byte)value;
        Bytes[at + 1] = (byte)(value >> 8);
    }

    /// <summary>The four spell slot lists zeroed (cleric, druid, special, mage: one run of bytes in both records).</summary>
    public void ClearSlots()
    {
        foreach (var list in (CreatureField[])[CreatureField.ClericSlots, CreatureField.DruidSlots, CreatureField.SpecialSlots, CreatureField.MageSlots])
            Array.Clear(Bytes, Layout.Offset(list), Layout.Count(list));
    }

    /// <summary>The experience dword, signed as the programs compare it.</summary>
    public int Xp
    {
        get => System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(Bytes.AsSpan(Layout.Offset(CreatureField.Experience), 4));
        set => System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(Bytes.AsSpan(Layout.Offset(CreatureField.Experience), 4), value);
    }

    /// <summary>The layout of a creature the Krynn ports work on, by its record's length.</summary>
    public static CreatureLayout LayoutOf(EclCharacter c) => c.Layout ?? new KrynnRecord(c.Record).Layout;

    /// <summary>True for the two Krynn records (Champions, Death Knights).</summary>
    public static bool IsKrynn(EclCharacter c) => c.Layout is { } l && (l == CreatureLayout.Cok || l == CreatureLayout.Dkk);
}
