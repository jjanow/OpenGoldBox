using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>
/// The shop's stock rows (0x6D04's row text, shop-format.md "Buy"): the name over the value. The Buy and loot-take
/// windows (the list routine 0x2D669's window and shared top, P + D s46) went with the Client's own pages in backlog step
/// 18b merge steps 7 and 8: the shell's list page draws them (presentation).
/// </summary>
public class VenueListWindowTests
{
    private static byte[] Item(ushort value)
    {
        var r = new byte[EclCharacter.ItemRecordSize];
        r[0x3A] = (byte)value;
        r[0x3B] = (byte)(value >> 8);
        return r;
    }

    [Fact]
    public void A_stock_row_is_the_name_over_the_value_right_aligned_in_30()
    {
        Assert.Equal("POTION".PadRight(27) + "200", VenueScreens.PriceRow("POTION", Item(200)));
        var scroll = "CLERICAL SCROLL WITH 2 SPELLS ";                // 30 characters: the value hidden
        Assert.Equal(scroll, VenueScreens.PriceRow(scroll, Item(300)));
        Assert.Equal("ABCDEFGHIJKLMNOPQRSTUVWXYZABC0", VenueScreens.PriceRow("ABCDEFGHIJKLMNOPQRSTUVWXYZABC", Item(300)));
    }
}
