using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>CoK's item table and Ready on the fight's own path (the kit every CoK fight is made with).</summary>
public class CokFightItemTests
{
    private static byte[] Item(byte type, byte readied = 0, byte kind = 0)
    {
        var item = new byte[0x3F];
        (item[0x2E], item[0x34], item[0x39], item[0x3E]) = (type, readied, 1, kind);
        return item;
    }

    /// <summary><c>tpov_00ba:5728</c>: scrolls are types 0x27 and 0x28, whose base slot is 10, not 11–13.</summary>
    [CokFact]
    public void Scrolls_go_by_type()
    {
        var items = new CokFightFixture().Create().Items;
        Assert.DoesNotContain(Enumerable.Range(0, 128), t => items[(byte)t, BaseItemTable.Slot] is >= 11 and <= 13);
        Assert.Equal([0x27, 0x28], Enumerable.Range(0, 128).Where(t => FightSpells.IsScroll(items, Item((byte)t))));
        Assert.False(items.Sotsb);
    }

    /// <summary>An item taken off in a fight runs CoK's own handler <c>tpov_00a8:1d96</c>: kind 9 ends effect 0x17.
    /// Ready <c>tpov_00a8:1ea7</c> calls it only for a kind byte above 0x7F.</summary>
    [CokTheory]
    [InlineData(0x89, false)]
    [InlineData(0x09, true)]
    public void Ready_in_a_fight_runs_CoKs_item_handler(byte kind, bool effectStays)
    {
        var x = new CokFightFixture();
        var fight = x.Create();
        var c = x.Party[0];
        c.Items.Clear();
        var item = Item(0x27, readied: 1, kind: kind);
        c.Items.Add(item);
        c.Effects.Add([0x17, 0, 0, 0, 0, 0, 0, 0, 0]);

        var r = fight.ReadyItem!(c, item);

        Assert.Equal(ReadyRefusal.None, r.Refusal);
        Assert.Equal(0, item[0x34]);
        Assert.Equal(effectStays, c.HasEffect(0x17));
    }
}
