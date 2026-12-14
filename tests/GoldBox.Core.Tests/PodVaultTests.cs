using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's vault (<c>tpov_0046:000e</c>; docs/re/pod-town.md section 4) against DOSBox-X (trace_vault_deposit: script 18,
/// Elminster's STORAGE; Binky deposits 75 platinum, then the Composite Long Bow +2): the <c>tmpVault.dat</c> the program wrote
/// on the way out equals the engine's file (<see cref="PodVaultRules"/>, <see cref="PodVault.Write"/>), the item's name
/// field aside (display residue).
/// </summary>
public class PodVaultTests
{
    [PodTraceTheory]
    [InlineData("trace_vault_deposit")]
    public void Pod_vault_deposit_tpov_0046_000e_equals_DOSBox(string dir)
    {
        var root = PodTraceReplayTests.Fixtures!;
        var dump = PodTraceDump.Read(Path.Combine(root, dir, "trace.txt"));
        var file = File.ReadAllBytes(Path.Combine(root, dir, "TMPVAULT.DAT"));
        var c = new EclCharacter(dump.Records[0].ToArray(), 0x1FE, CreatureLayout.Pod);
        c.Items.AddRange(dump.Items[0].Select(x => x.ToArray()));
        var vault = new uint[3];
        var items = new List<byte[]>();
        Assert.Equal(200, c.Word(PodShop.Platinum));
        Assert.Equal(75, PodVaultRules.DepositMoney(c, 0, 75, vault));
        Assert.Equal(125, c.Word(PodShop.Platinum));
        PodVaultRules.DepositItem(c, c.Items[1], items);
        var ours = PodVault.Write(vault, items);
        Assert.Equal(file.Length, ours.Length);
        for (int i = 0; i < file.Length; i++)
        {
            int inItem = (i - PodVault.MoneySize) % PodShop.ItemSize;
            if (i >= PodVault.MoneySize && inItem < 0x2A)
                continue; // the name field: rebuilt for display
            Assert.True(file[i] == ours[i], $"byte {i}: DOSBox {file[i]}, engine {ours[i]}");
        }
        Assert.Equal(4, c.Items.Count);
        Assert.Equal(4, c.Record[PodShop.ItemCount]);
    }
}

/// <summary>PoD's vault deposits read s176 (<see cref="PodVaultRules"/>): Deposit refuses a readied item (PoD
/// <c>tpov_00aa:0f54</c>) and appends at the end; Money lowers the carried weight (PoD <c>tpov_00b5:0966</c> in mode 10).</summary>
public class PodVaultRulesTests
{
    /// <summary>PoD <c>tpov_00aa:1067</c> entry 3 and <c>tpov_00aa:2a8a</c>.</summary>
    [Fact]
    public void Pod_vault_deposit_refuses_readied_items_and_lowers_the_weight()
    {
        var c = new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod);
        var readied = new byte[0x3F];
        readied[0x34] = 1;
        var loose = new byte[0x3F];
        c.Items.AddRange([readied, loose]);
        var vaultItems = new List<byte[]> { new byte[0x3F] };
        Assert.False(PodVaultRules.DepositItem(c, readied, vaultItems));
        Assert.True(PodVaultRules.DepositItem(c, loose, vaultItems));
        Assert.Same(loose, vaultItems[^1]);
        Assert.Equal([readied], c.Items);

        c.SetWord(PodShop.Platinum, 100);
        c.SetWord(PodShop.CarriedWeight, 300);
        var vault = new uint[3];
        Assert.Equal(100, PodVaultRules.DepositMoney(c, 0, 500, vault));
        Assert.Equal(200, c.Word(PodShop.CarriedWeight));
        Assert.Equal(100u, vault[0]);
    }
}

/// <summary>PoD 0x3C's stock tables (<see cref="GoldBox.Data.Pod.PodShopStock"/>, PoD <c>tpov_0040:251f</c>) from the player's GAME.EXE.</summary>
public class PodShopStockTests
{
    /// <summary>Set 3 (the bowyer of trace_shop_buy) holds eleven ids, as the DOSBox-X list showed eleven rows; every set is non-empty.</summary>
    [PodFact]
    public void Pod_shop_stock_sets_tpov_0040_251f_read_from_the_program()
    {
        var p = GoldBox.Data.Pod.PodProgram.Open(PodData.Dir!)!;
        Assert.Equal(11, GoldBox.Data.Pod.PodShopStock.Ids(p, 3).Length);
        for (int s = 1; s <= GoldBox.Data.Pod.PodShopStock.Sets; s++)
            Assert.NotEmpty(GoldBox.Data.Pod.PodShopStock.Ids(p, s));
        Assert.Equal(GoldBox.Data.Pod.PodShopStock.Ids(p, 1), GoldBox.Data.Pod.PodShopStock.Ids(p, 0));
    }

    /// <summary>s186 lane R2: the vault menu's words are DS:3196 (tpov_0046:0164), mixed case so each word is one menu
    /// entry; the Client had the capitals "VIEW TAKE ..." (every letter an entry: "VIEW P").</summary>
    [PodFact]
    public void Vault_menu_words_are_the_programs()
    {
        var program = GoldBox.Data.Pod.PodProgram.Open(PodData.Dir!)!;
        string words = PodTownScreens.Text(a => program.Program.Ds[a & 0xFFFF], GoldBox.Data.Pod.PodHostScreens.VaultWordsAt);
        Assert.Equal("View Take Pool Money Items Exit", words.Trim());
    }
}
