using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Core.Tests;

/// <summary>SotSB's vault file (<c>tpov_0066:0060</c>, docs/re/sotsb-town.md §6): the pool's seven dwords, then 0x43
/// records, a bundle followed by its pieces.</summary>
public class SotsbVaultTests
{
    [Fact]
    public void The_vault_file_round_trips_pool_items_and_bundles()
    {
        uint[] pool = [1, 2, 3, 400, 5, 6, 70000];
        var sword = new byte[0x43];
        sword[0x2E] = 0x10;
        var bundle = new byte[0x43 * 3];
        bundle[0x2E] = 0x49;
        bundle[0x39] = 2;
        bundle[0x43 + 0x2E] = 0x27;
        var file = SotsbVault.Write(pool, [sword, bundle]);
        Assert.Equal(0x1C + 0x43 * 4, file.Length);
        var (p, items) = SotsbVault.Read(file);
        Assert.Equal(pool, p);
        Assert.Equal(2, items.Count);
        Assert.Equal(0x43 * 3, items[1].Length);
        Assert.Equal(new uint[7], SotsbVault.Read(null).Pool);
    }
}
