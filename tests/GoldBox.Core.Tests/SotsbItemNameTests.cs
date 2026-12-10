using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>SotSB's item name routine <c>tpov_0151:0438</c> (<see cref="ItemNames.ComposeSotsb"/>).</summary>
public class SotsbItemNameTests
{
    private static byte[] Item(byte type, byte w1, byte w2, byte w3, byte count, byte hidden = 0)
    {
        var it = new byte[0x43];
        it[0x2E] = type;
        it[0x2F] = w1;
        it[0x30] = w2;
        it[0x31] = w3;
        it[0x35] = hidden;
        it[0x39] = count;
        return it;
    }

    private static string? Word(int w) => w switch { 1 => "+1", 2 => "Arrow", 3 => "Long Sword", 0x5D => "Bolt", _ => null };

    [Fact]
    public void Arrows_take_the_plural_on_their_third_word()
    {
        // DOSBox-X s156, the opening's treasure: "30 ARROWS +1" (PoR's routine gives "30 Arrow +1s").
        Assert.Equal("30 Arrows +1 ", ItemNames.ComposeSotsb(Item(0x1E, 1, 0, 2, 30), Word));
        Assert.Equal("30 Arrow +1s ", ItemNames.Compose(Item(0x1E, 1, 0, 2, 30), Word));
        Assert.Equal("30 Arrows +1 ", ItemNames.Compose(Item(0x1E, 1, 0, 2, 30), Word, sotsb: true));
    }

    [Fact]
    public void Word_0x5D_keeps_the_plural_off_the_third_word()
    {
        Assert.Equal("2 Bolt +1s ", ItemNames.ComposeSotsb(Item(0x0C, 1, 0, 0x5D, 2), Word));
    }

    [Fact]
    public void Type_0x49_shows_its_count_as_the_second_word()
    {
        Assert.Equal("Long Sword 5 +1s ", ItemNames.ComposeSotsb(Item(0x49, 1, 7, 3, 5), Word));
    }

    [Fact]
    public void A_single_item_and_detect_magic()
    {
        var it = Item(0x10, 1, 0, 3, 0);
        it[0x32] = 1;
        Assert.Equal("* Long Sword +1 ", ItemNames.ComposeSotsb(it, Word, detect: true));
    }
}
