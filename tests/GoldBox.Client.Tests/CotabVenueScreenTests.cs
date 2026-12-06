using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>
/// Curse's Buy and heal list in the Client (<c>TradeContext.Cotab</c>, docs/re/cotab-shops.md): the price class read
/// from $7F6D, the list from row 0, the price shown charged, ten heal rows with Heal on row 5 and no Leave row.
/// </summary>
public class CotabVenueScreenTests
{
    private const int Rec = 0x1A6;

    private static (TradeContext T, EclCharacter C, List<PlayerRequest> Seen) Context(List<byte[]> treasure,
        Queue<object?> answers, ushort priceClass)
    {
        var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Cotab) { Name = "ANNA" };
        c.Record[0x196] = 1;
        c.Record[0x78] = 40;
        c.Record[0x1A4] = 10;
        Money.SetCharacterGold(c, 6000);
        var memory = new EclMemory(profile: EclProfiles.Cotab13) { Party = new EclParty() };
        memory.Party.Members.Add(c);
        memory.Party.CurrentIndex = 0;
        EncounterHost.WriteCell(memory, CotabVenues.PriceClassCell - 0x1100, priceClass);
        var seen = new List<PlayerRequest>();
        var t = new TradeContext
        {
            Dialog = new Dialog(r =>
            {
                seen.Add(r);
                return r is ListRequest or ChoiceRequest ? answers.Dequeue() : null;
            }, new TextWindow()),
            Text = new GameText(),
            Party = memory.Party,
            Pool = new uint[7],
            Treasure = treasure,
            Random = _ => 0,
            Memory = memory,
            Cotab = true,
            CotabRecalculate = _ => { },
            Effects = new EffectHandlers(_ => 0) { Cotab = true },
        };
        return (t, c, seen);
    }

    private static byte[] Item(ushort value)
    {
        var r = new byte[EclCharacter.ItemRecordSize];
        r[0x3A] = (byte)value;
        r[0x3B] = (byte)(value >> 8);
        return r;
    }

    [Fact]
    public void Buy_in_a_plain_shop_starts_on_the_first_row_and_charges_the_price_shown()
    {
        var (t, c, seen) = Context([Item(200), Item(50)], new Queue<object?>([new ListAnswer(0, 0), new ListAnswer(1, 0)]), 16);
        Assert.Equal(16, t.CotabPriceClass);
        VenueScreens.Buy(t);
        Assert.Equal(0, seen.OfType<ListRequest>().First().Selected);
        Assert.Single(c.Items);
        Assert.Equal(5800, Money.CharacterGold(c)); // 200, not the program's 15
    }

    /// <summary>
    /// Curse's item page (the loot's take <c>tpov_0045:0d2b</c>, the shop's Buy <c>tpov_0048:004e</c>): the list routine
    /// gets the window (1, 1)–(38, 22), so 22 rows from row 1 and no title (DOSBox-X s125 after ECL3 block 18's fight:
    /// 23 items, page 2 = the last 22, 0 pixels apart from the Client on both pages). PoR's is 19 rows under a title.
    /// </summary>
    [Fact]
    public void The_take_and_buy_lists_fill_rows_1_to_22_with_no_title()
    {
        var items = Enumerable.Range(0, 23).Select(_ => Item(10)).ToList();
        var (t, c, seen) = Context(items, new Queue<object?>([new ListAnswer(0, 21), new ListAnswer(1, 0)]), 16);
        VenueScreens.TakeItems(t);
        Assert.Equal(22, t.Treasure.Count);
        Assert.Single(c.Items);
        var first = seen.OfType<ListRequest>().First();
        Assert.Equal((1, 22, 1), (first.FirstRow, first.Paging!.Rows, first.Paging.WordsAt));
        Assert.Equal("", first.Spell!.Title);
        Assert.True(first.Spell.CentredTitle);                         // the full-screen window, nothing on row 1 but the list
        Assert.Equal(["TAKE", "EXIT"], first.Actions);

        var page = new ListPage { Shared = new MenuHighlight { ListTop = 0 } };
        page.Sync(first);
        Assert.Equal(["TAKE", "NEXT", "EXIT"], page.ShownActions);     // 23 items: one more than a page

        (t, _, seen) = Context(items, new Queue<object?>([new ListAnswer(1, 0)]), 16);
        VenueScreens.Buy(t);
        var buy = seen.OfType<ListRequest>().First();
        Assert.Equal((1, 22, ""), (buy.FirstRow, buy.Paging!.Rows, buy.Spell!.Title));
    }

    [Fact]
    public void Buy_shifts_the_price_by_the_class()
    {
        var (t, c, _) = Context([Item(200)], new Queue<object?>([new ListAnswer(0, 0), new ListAnswer(1, 0)]), 8);
        VenueScreens.Buy(t);
        Assert.Equal(5900, Money.CharacterGold(c));
    }

    [Fact]
    public void The_heal_list_has_ten_cures_with_heal_on_row_5_and_key_0_leaves()
    {
        // row 5 (Heal), then the pay question's YES (0), then Exit
        var (t, c, seen) = Context([], new Queue<object?>([new ListAnswer(0, 5), 0, new ListAnswer(-1, 0)]), 16);
        VenueScreens.HealList(t);
        var page = seen.OfType<ListRequest>().First();
        Assert.Equal(10, page.Rows.Count);
        Assert.Equal(1000, Money.CharacterGold(c)); // Heal: 5000
        Assert.Equal(39, c.Record[0x1A4]);          // max 40 − the die 1
    }
}
