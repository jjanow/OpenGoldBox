using System.Buffers.Binary;
using GoldBox.Core.Ecl;

namespace GoldBox.Data.Dqk;

/// <summary>
/// The pointers of one member as the program left them in a saved game: they mean nothing outside the run that wrote them, but for whether
/// a list goes on, which the writer settles by the lists themselves.
/// </summary>
public sealed record DqkMemberPointers
{
    /// <summary>Bytes 0x00-0x43 of the record.</summary>
    public required byte[] Head { get; init; }

    /// <summary>The link of each effect, 4 bytes each.</summary>
    public required byte[] Effects { get; init; }
}

public sealed partial class DqkSave
{
    /// <summary>The record's pointers: the lists' heads, the readied items, the fight pointer.</summary>
    public const int PointerBytes = 0x44;

    public const int MaxMembers = 8;

    // What a link that must not be 0 holds when the file it came from had none; the loader only looks whether it is 0.
    private const uint SomeLink = 1;

    // The amount in the engine's item: byte 11 of the template (DqkRecord.TemplateFromFile).
    private const int Amount = PodRecord.ItemType + 11;

    /// <summary>
    /// The saved game as the writer 0x55437 makes it: the counts and "another follows" links come from the lists, the filler brings a file
    /// that is shorter up to <see cref="Size"/> (a big party's is longer, as the program's is).
    /// </summary>
    public byte[] Write()
    {
        if (GlobalBytes.Length != Globals || Position.Length != 5)
            throw new FormatException($"saved game: {GlobalBytes.Length} global and {Position.Length} position bytes");
        if (Members.Count > MaxMembers)
            throw new FormatException($"saved game: {Members.Count} members, at most {MaxMembers}");
        var d = new List<byte>(Size);
        d.AddRange(GlobalBytes);
        d.AddRange(Position);
        foreach (int w in (int[])[PreviousMode, Mode, WallSet, Word1035, Members.Count])
            AddWord(d, w);
        for (int k = 0; k < Members.Count; k++)
            Member(d, Members[k], Pointers is { } p && k < p.Count ? p[k] : null);
        AddFiller(d, Filler, Size - d.Count);
        return [.. d];
    }

    /// <summary><see cref="ReadMember"/>'s file (0x35507).</summary>
    public static byte[] MemberBytes(EclCharacter c)
    {
        var d = new List<byte>();
        Member(d, c, null);
        return [.. d];
    }

    private static void Member(List<byte> d, EclCharacter c, DqkMemberPointers? pointers)
    {
        if (c.Record.Length != DqkRecord.Size)
            throw new FormatException($"{c.Name}: a record of {c.Record.Length} bytes, not {DqkRecord.Size}");
        var record = c.Record.ToArray();
        record.AsSpan(0, PointerBytes).Clear();
        if (pointers is not null)
            pointers.Head.AsSpan(0, Math.Min(pointers.Head.Length, PointerBytes)).CopyTo(record);
        var items = new List<byte>();
        int top = AddItems(items, c.Items);
        Link(record.AsSpan(4), c.Effects.Count > 0);
        BinaryPrimitives.WriteInt32LittleEndian(record.AsSpan(8), top);
        d.AddRange(record);
        d.AddRange(items);
        for (int i = 0; i < c.Effects.Count; i++)
        {
            var effect = new byte[EclCharacter.EffectRecordSize];
            c.Effects[i].AsSpan(0, DqkRecord.FileEffectSize).CopyTo(effect);
            if (pointers is not null && pointers.Effects.Length >= 4 * i + 4)
                pointers.Effects.AsSpan(4 * i, 4).CopyTo(effect.AsSpan(DqkRecord.FileEffectSize));
            Link(effect.AsSpan(DqkRecord.FileEffectSize), i + 1 < c.Effects.Count);
            d.AddRange(effect);
        }
    }

    /// <summary>A link that is 0 exactly when nothing follows; the stored one where it says so already.</summary>
    private static void Link(Span<byte> link, bool follows)
    {
        if (BinaryPrimitives.ReadUInt32LittleEndian(link) != 0 != follows)
            BinaryPrimitives.WriteUInt32LittleEndian(link, follows ? SomeLink : 0);
    }

    /// <summary>
    /// The items in the files' form; a scroll bundle's amount is brought down to the items that are left behind it. Returns how many stand
    /// for themselves, the scrolls of a bundle not counted.
    /// </summary>
    internal static int AddItems(List<byte> d, IReadOnlyList<byte[]> items)
    {
        int top = 0;
        for (int i = 0; i < items.Count; i++, top++)
        {
            var file = ItemToFile(items[i]);
            if (file[0] == ScrollBundle)
                file[13] = (byte)Math.Min(items[i][Amount], items.Count - i - 1);
            d.AddRange(file);
            if (file[0] == ScrollBundle)
                for (int n = file[13]; n > 0; n--)
                    d.AddRange(ItemToFile(items[++i]));
        }
        return top;
    }

    /// <summary><paramref name="count"/> items that stand for themselves, each bundle's scrolls behind it.</summary>
    internal static List<byte[]> ReadItems(ReadOnlySpan<byte> d, ref int at, int count)
    {
        var items = new List<byte[]>();
        for (int i = 0; i < count; i++)
        {
            var item = Item(d, ref at);
            items.Add(item);
            // A bundle's scrolls hang off it in the program; here they are kept after it.
            if (item[PodRecord.ItemType] == ScrollBundle)
                for (int n = item[Amount]; n > 0; n--)
                    items.Add(Item(d, ref at));
        }
        return items;
    }

    private static byte[] ItemToFile(byte[] item) => DqkRecord.TemplateToFile(item.AsSpan(PodRecord.ItemType, DqkRecord.FileItemSize));

    internal static void AddWord(List<byte> d, int value)
    {
        d.Add((byte)value);
        d.Add((byte)(value >> 8));
    }

    /// <summary><paramref name="count"/> bytes of <paramref name="filler"/> from its start, zeros where it ends.</summary>
    internal static void AddFiller(List<byte> d, byte[]? filler, int count)
    {
        for (int i = 0; i < count; i++)
            d.Add(filler is not null && i < filler.Length ? filler[i] : (byte)0);
    }
}

/// <summary>
/// The Dark Queen's vault, one file per save slot (<c>VAULTx.DAT</c>; writer 0x55D9F, reader 0x55EF9): three dwords of money, FFFFh, the
/// count of items (a bundle's scrolls not counted), the items in the saved game's form, then filler up to 50 items.
/// </summary>
public sealed record DqkVault(uint Steel, uint Gems, uint Jewelry, IReadOnlyList<byte[]> Items, byte[]? Filler = null)
{
    public const int MoneySize = 12, Slots = 50;

    public static string FileName(char letter) => $"VAULT{char.ToUpperInvariant(letter)}.DAT";

    public static DqkVault Read(ReadOnlySpan<byte> d)
    {
        if (d.Length < MoneySize + 4)
            throw new InvalidDataException($"vault: {d.Length} bytes");
        int at = MoneySize + 4;
        var items = DqkSave.ReadItems(d, ref at, BinaryPrimitives.ReadUInt16LittleEndian(d[(MoneySize + 2)..]));
        return new DqkVault(BinaryPrimitives.ReadUInt32LittleEndian(d), BinaryPrimitives.ReadUInt32LittleEndian(d[4..]),
            BinaryPrimitives.ReadUInt32LittleEndian(d[8..]), items, at < d.Length ? d[at..].ToArray() : null);
    }

    public byte[] Write()
    {
        var d = new List<byte>();
        foreach (uint m in (uint[])[Steel, Gems, Jewelry])
        {
            DqkSave.AddWord(d, (int)(m & 0xFFFF));
            DqkSave.AddWord(d, (int)(m >> 16));
        }
        var items = new List<byte>();
        int top = DqkSave.AddItems(items, Items);
        DqkSave.AddWord(d, 0xFFFF);
        DqkSave.AddWord(d, top);
        d.AddRange(items);
        DqkSave.AddFiller(d, Filler, (Slots - Items.Count) * DqkRecord.FileItemSize);
        return [.. d];
    }
}
