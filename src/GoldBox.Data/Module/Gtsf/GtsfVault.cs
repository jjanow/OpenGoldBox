using System.Buffers.Binary;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Gtsf;

/// <summary>
/// Gateway to the Savage Frontier's vault (<c>tpov_0044:0076</c>, docs/re/gtsf-save.md section 2): seven money dwords (copper to
/// jewelry, DS:822C), then the stored items, 63 bytes each, in list order. The program works on <c>vault.dat</c>; its save writer copies that to
/// <c>vault.x</c> of the slot and its loader copies it back, erasing <c>vault.dat</c> when the slot has none
/// (<c>tpov_00b0:347a</c>). Here the vault belongs to the save.
/// </summary>
public static class GtsfVault
{
    /// <summary>The money's bytes at the file's start (0x1C).</summary>
    public const int MoneySize = 0x1C;

    /// <summary>The vault file of save slot <paramref name="letter"/>.</summary>
    public static string FileName(char letter) => $"VAULT.{char.ToUpperInvariant(letter)}";

    /// <summary>The money and the items of a vault file, the items' next pointers cleared; null or a file shorter than the money: empty.</summary>
    public static (uint[] Money, List<byte[]> Items) Read(byte[]? file)
    {
        var money = new uint[7];
        if (file is null || file.Length < MoneySize)
            return (money, []);
        for (int k = 0; k < 7; k++)
            money[k] = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(4 * k));
        // The reader stops at the first record that is not whole.
        var items = file[MoneySize..].Chunk(PorRecordFields.Item.RecordSize).Where(r => r.Length == PorRecordFields.Item.RecordSize).ToList();
        foreach (var it in items)
            it.AsSpan(0x2A, 4).Clear();
        return (money, items);
    }

    public static byte[] Write(uint[] money, IEnumerable<byte[]> items)
    {
        var head = new byte[MoneySize];
        for (int k = 0; k < 7; k++)
            BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(4 * k), k < money.Length ? money[k] : 0);
        return [.. head, .. items.SelectMany(i => i)];
    }

    /// <summary>The file as the engine save's block; <see cref="FromDocument"/> gives the same bytes again.</summary>
    public static SotsbVaultDocument ToDocument(byte[] file)
    {
        var (items, tail) = PorEngineSave.Split(file.Length < MoneySize ? [] : file[MoneySize..], PorRecordFields.Item.RecordSize);
        return new SotsbVaultDocument
        {
            Money = [.. Read(file).Money],
            Items = [.. (items ?? []).Select(r => new RecordDocument { Fields = PorRecordFields.Item.Decode(r), Raw = [.. r] })],
            ItemsTrailing = tail,
        };
    }

    public static byte[] FromDocument(SotsbVaultDocument vault) =>
        [.. Write([.. vault.Money], vault.Items.Select(i => i.Raw)), .. vault.ItemsTrailing ?? []];
}
