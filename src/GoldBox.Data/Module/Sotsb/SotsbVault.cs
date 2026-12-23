using System.Buffers.Binary;

namespace GoldBox.Data.Module.Sotsb;

/// <summary>
/// Secret of the Silver Blades' vault (<c>tpov_0066:0060</c>, docs/re/sotsb-town.md section 6): the file <c>vault.dat</c> in the
/// save folder, kept across games: the pool's seven dwords (0x1C bytes: copper … jewellery), then every stored item as
/// a 67-byte record (0x43), a bundle (+0x2E = 0x49) followed by its +0x39 pieces. The program reads it on entry (a
/// missing file: an empty vault, the pool cleared) and writes it back whole on the way out. Here the
/// vault belongs to the save (<see cref="Por.PorGame.SotsbVaultFile"/>, <see cref="SotsbSaveLayout.Vault"/>); the file is only
/// read for a save that has none inside, and written by an export.
/// </summary>
public static class SotsbVault
{
    /// <summary>The file's name in the save folder (CS:0000 of <c>tpov_0066</c>).</summary>
    public const string FileName = "vault.dat";

    /// <summary>The pool's bytes at the file's start.</summary>
    public const int PoolSize = 0x1C;

    /// <summary>The pool and the items of a <c>vault.dat</c> (items in the engine's form: a bundle with its pieces
    /// appended, links cleared, as <see cref="SotsbSaveGame.ReadItems"/>). A file shorter than the pool reads as empty.</summary>
    public static (uint[] Pool, List<byte[]> Items) Read(byte[]? file)
    {
        var pool = new uint[7];
        if (file is null || file.Length < PoolSize)
            return (pool, []);
        for (int k = 0; k < 7; k++)
            pool[k] = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(4 * k));
        return (pool, SotsbSaveGame.ReadItems(file[PoolSize..]));
    }

    /// <summary>The file the way out writes: the pool, then each item's records in list order.</summary>
    public static byte[] Write(uint[] pool, IEnumerable<byte[]> items)
    {
        var bytes = new List<byte>(PoolSize);
        var b = new byte[4];
        for (int k = 0; k < 7; k++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(b, k < pool.Length ? pool[k] : 0);
            bytes.AddRange(b);
        }
        foreach (var it in items)
            bytes.AddRange(it);
        return [.. bytes];
    }

    /// <summary>The file as the engine save's block; <see cref="FromDocument"/> gives the same bytes again (a file too short
    /// for its money reads as an empty vault).</summary>
    public static SotsbVaultDocument ToDocument(byte[] file)
    {
        var (pool, _) = Read(file);
        var (items, tail) = Por.PorEngineSave.Split(file.Length < PoolSize ? [] : file[PoolSize..], SotsbSaveGame.ItemFileRecordSize);
        return new SotsbVaultDocument
        {
            Money = [.. pool],
            Items = [.. (items ?? []).Select(r => new RecordDocument { Raw = [.. r] })],
            ItemsTrailing = tail,
        };
    }

    /// <summary>The <c>vault.dat</c> of an engine save's block.</summary>
    public static byte[] FromDocument(SotsbVaultDocument vault) =>
        [.. Write([.. vault.Money], vault.Items.Select(i => i.Raw)), .. vault.ItemsTrailing ?? []];
}
