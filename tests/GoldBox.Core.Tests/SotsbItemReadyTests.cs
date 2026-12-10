using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>SotSB's Ready <c>tpov_0100:1c0f</c> (survey-sotsb.md §11c): PoR's routine on SotSB's record with the arrow and
/// bolt types 0x1E / 0x0C.</summary>
public class SotsbItemReadyTests
{
    private const byte Bow = 0x2F, Arrows = SotsbRecalc.ArrowType, Bolts = SotsbRecalc.BoltType;

    private static BaseItemTable Items()
    {
        var t = new byte[BaseItemTable.EntrySize * BaseItemTable.Count];
        void Type(byte type, byte slot, byte hands)
        {
            t[type * BaseItemTable.EntrySize + BaseItemTable.Slot] = slot;
            t[type * BaseItemTable.EntrySize + 1] = hands;
            t[type * BaseItemTable.EntrySize + 13] = 0xFF; // every class
        }
        Type(Bow, 0, 2);
        Type(Arrows, 11, 0); // slot byte 11: none of 0..9, only the type test takes slot 11
        Type(Bolts, 11, 0);
        Type(0x49, 11, 0);   // PoR's arrows: an ordinary type on SotSB
        return new BaseItemTable(t);
    }

    private static (EclCharacter C, byte[] A, byte[] B) Member(byte type)
    {
        var c = new EclCharacter(new byte[EclCharacter.SotsbRecordSize], EclCharacter.SotsbRecordSize) { Name = "X" };
        c[CreatureField.ItemUsability] = 0xFF;
        var a = new byte[0x43];
        var b = new byte[0x43];
        a[0x2E] = type;
        b[0x2E] = type;
        a[ItemCommands.Readied] = 1;
        c.Items.Add(a);
        c.Items.Add(b);
        return (c, a, b);
    }

    [Theory]
    [InlineData(Arrows)]
    [InlineData(Bolts)]
    public void A_second_quiver_of_sotsbs_ammunition_finds_its_slot_taken(byte type)
    {
        var (c, a, b) = Member(type);
        var r = ItemCommands.Ready(Items(), c, b, 3, null, SotsbRecalc.ArrowType, SotsbRecalc.BoltType);
        Assert.Equal(ReadyRefusal.SlotTaken, r.Refusal);
        Assert.Same(a, r.InTheWay);
        Assert.Equal(0, b[ItemCommands.Readied]);
    }

    [Fact]
    public void Pors_arrow_type_is_an_ordinary_item_on_sotsb()
    {
        var (c, _, b) = Member(0x49);
        var r = ItemCommands.Ready(Items(), c, b, 3, null, SotsbRecalc.ArrowType, SotsbRecalc.BoltType);
        Assert.Equal(ReadyRefusal.None, r.Refusal);
        Assert.Equal(1, b[ItemCommands.Readied]);
    }

    [Fact]
    public void The_hands_and_class_tests_read_sotsbs_record()
    {
        var items = Items();
        var c = new EclCharacter(new byte[EclCharacter.SotsbRecordSize], EclCharacter.SotsbRecordSize) { Name = "X" };
        var bow = new byte[0x43];
        bow[0x2E] = Bow;
        c.Items.Add(bow);
        c.Record[0x199] = 1; // hands in use (SotSB 0x199)
        c.Record[0x130] = 0xFF; // class mask (SotSB 0x130)
        Assert.Equal(ReadyRefusal.HandsFull, ItemCommands.Ready(items, c, bow, 3, null, Arrows, Bolts).Refusal);
        c.Record[0x199] = 0;
        c.Record[0x130] = 0;
        Assert.Equal(ReadyRefusal.WrongClass, ItemCommands.Ready(items, c, bow, 3, null, Arrows, Bolts).Refusal);
        c.Record[0x130] = 0xFF;
        c.Record[0x1A9] = 1; // computer-controlled: no hands message in a fight
        c.Record[0x199] = 1;
        Assert.False(ItemCommands.Ready(items, c, bow, FightItemScreens.InFight, null, Arrows, Bolts).Message);
    }
}
