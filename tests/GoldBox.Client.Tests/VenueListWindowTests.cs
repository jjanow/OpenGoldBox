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

    /// <summary>
    /// s72: the Amiga's Buy row (hunk 22 +0x531E) copies the name over the 30-cell template with no bound, so a name of
    /// 31 characters or more runs on into the value's digits on the stack after the template: 31 shows the whole value
    /// after the name, longer names show only its last digits (FS-UAE s72: the one-spell scroll with its value, the
    /// 32-letter sword with the last two digits of 3500). Up to 30 the row is DOS's. The Client shows DOS's row under
    /// every art (original-bugs.md).
    /// </summary>
    [Fact]
    public void The_amiga_buy_row_runs_a_long_name_into_the_value_and_the_client_keeps_dos_s_row()
    {
        string Name(int n) => new string([.. Enumerable.Range(0, n - 1).Select(i => (char)('A' + i % 26))]) + " ";
        foreach (var (n, v) in new[] { (6, 200), (28, 300), (29, 3500), (30, 300), (30, 7) })
            Assert.Equal(VenueScreens.PriceRow(Name(n), Item((ushort)v)), VenueScreens.AmigaPriceRow(Name(n), (ushort)v));
        Assert.Equal(Name(31) + "300", VenueScreens.AmigaPriceRow(Name(31), 300));    // the scroll: name and value
        Assert.Equal(Name(33) + "00", VenueScreens.AmigaPriceRow(Name(33), 3500));    // the sword: the last two digits
        Assert.Equal(Name(32) + "5535", VenueScreens.AmigaPriceRow(Name(32), 65535)); // the first digit covered
        Assert.Equal(Name(33), VenueScreens.AmigaPriceRow(Name(33), 10));            // every digit covered, the NUL kept
        Assert.Null(VenueScreens.AmigaPriceRow(Name(33), 7));                        // past the NUL: stack bytes [?]
        foreach (var (n, v) in new[] { (31, 300), (33, 3500) })
            Assert.Equal(Name(n)[..30], VenueScreens.PriceRow(Name(n), Item((ushort)v)));      // the Client: DOS's cut at 30
    }
}
