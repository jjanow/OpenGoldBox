using GoldBox.Client.Play;
using GoldBox.Client.Tests.Support;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>
/// Trade's and Drop's amount question names the coin with the amount label Take's question uses under the Amiga pages
/// (the strings 0x2581C copies; FS-UAE s68: the electrum question starts with the font's lower-case e), DOS's DS:0FFA
/// name otherwise. Skipped without GOLDBOX_POR_DIR.
/// </summary>
[Collection(AmigaViewStatic.Name)]
public class AmigaCoinNameTests
{
    [Fact]
    public void Trade_and_Drop_name_the_coin_with_takes_label_under_the_Amiga_pages()
    {
        if (TestRig.PorDir() is not { } dir)
            return;
        var r = ClientResources.Load(new PorGameDirectory(dir));
        bool was = AmigaView.On;
        try
        {
            AmigaView.On = true;
            Assert.Equal("electrum", CombatSheet.AmountCoinName(r, 2));
            Assert.Equal("silver", CombatSheet.AmountCoinName(r, 1));
            Assert.Equal("Platinum", CombatSheet.AmountCoinName(r, 4));
            Assert.Equal("Electrum", CombatSheet.CoinName(r, 2));          // the sheet's (DS:0FFA) name, capitalised
            AmigaView.On = false;
            Assert.Equal(CombatSheet.CoinName(r, 2), CombatSheet.AmountCoinName(r, 2));
        }
        finally
        {
            AmigaView.On = was;
        }
    }
}
