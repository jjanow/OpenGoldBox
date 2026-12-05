using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's Memorize on its own record (docs/re/cotab-spells.md §5): 84 slots at +0x1E, five slot bytes per class at
/// +0x12C + 5·class + level (cleric 0, druid 1, magic-user 2), the slot screen's three classes and five levels
/// (<c>tpov_009d:05d4</c>), the marking (<c>:09db</c>: <c>:028e</c>'s low byte, the first empty byte, the sort) and
/// the rest's finishing over 84 slots (<c>tpov_00b6:0960</c>). PoR keeps its 21 slots.
/// </summary>
public class CotabMemorizeTests
{
    // made-up table: 1 cleric L1, 2 druid L1, 3 magic-user L1, 4 magic-user L4
    private static readonly SpellTable Table = new(new Dictionary<int, SpellInfo>
    {
        [1] = new(0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
        [2] = new(1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
        [3] = new(2, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
        [4] = new(2, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
    }, 100);

    private static EclCharacter Curse() => new(new byte[0x1A6], 0x1A6, CreatureLayout.Cotab);

    [Fact]
    public void Curse_slots_are_84_and_read_by_class_times_five()
    {
        var c = Curse();
        Assert.Equal(84, CampSpells.SlotCount(c));
        Assert.Equal(21, CampSpells.SlotCount(new EclCharacter()));
        c[0x137 + 3] = 2; // magic-user level 4
        c[0x132] = 1;     // druid level 1
        Assert.Equal(2, CampSpells.SlotsFor(c, 2, 4));
        Assert.Equal(1, CampSpells.SlotsFor(c, 1, 1));
        Assert.True(CampSpells.HasSlots(c));
        var only = Curse();
        only[0x137 + 4] = 1; // magic-user level 5 alone: the screen opens (PoR's test would miss it)
        Assert.True(CampSpells.HasSlots(only));
        Assert.False(CampSpells.HasSlots(Curse()));
    }

    [Fact]
    public void Marking_fills_past_slot_21_and_sorts_all_84()
    {
        var c = Curse();
        var s = new CampSpells(Table, _ => false);
        c[0x137 + 3] = 30;
        for (int i = 0; i < 25; i++)
            Assert.True(s.MarkMemorise(c, 4));
        Assert.Equal(5, s.SlotsLeft(c, 4, 2));
        for (int i = 0; i < 84 - 25; i++)
            Assert.Equal(0, c[0x1E + i]);
        for (int i = 84 - 25; i < 84; i++)
            Assert.Equal(0x84, c[0x1E + i]);
        Assert.False(s.MarkMemorise(c, 3)); // no magic-user level 1 slot
        Assert.Equal(25 * 4 * 15 + 6 * 60, s.PrepMinutes(c)); // the byte sum of levels (100) × 15 + 6 hours
        Assert.Equal(6, c[0x72]);
    }

    [Fact]
    public void Slots_left_is_a_word_and_marking_tests_its_low_byte()
    {
        var c = Curse();
        var s = new CampSpells(Table, _ => false);
        c[0x1E + 83] = 1; // a memorised cleric level 1 spell, no slot (after a level loss)
        Assert.Equal(-1, s.SlotsLeftWord(c, 1, 0));
        Assert.Equal(0xFF, s.SlotsLeft(c, 1, 0));
        Assert.True(s.MarkMemorise(c, 1)); // AL = 0xFF: not zero, so :09db marks it
    }

    [Fact]
    public void Rest_finishes_and_reset_clears_beyond_slot_21()
    {
        var c = Curse();
        var s = new CampSpells(Table, _ => false);
        c[0x1E + 50] = 0x83;
        c[0x1E + 70] = 0x84;
        bool done = false;
        var got = new List<int>();
        Assert.Equal(4, s.FinishMemorise(c, ref done, (_, sp) => got.Add(sp)));
        Assert.Equal([3], got);
        Assert.Equal(3, c[0x1E + 50]);
        c[0x72] = 6;
        CampSpells.ResetMemorise(c);
        Assert.Equal(0, c[0x1E + 70]);
        Assert.Equal(3, c[0x1E + 50]);
        Assert.Equal(0, c[0x72]);
    }

    [Fact]
    public void Por_keeps_21_slots_and_two_classes()
    {
        var c = new EclCharacter();
        Assert.False(CampSpells.CotabSlots(c));
        c[CreatureField.MageSlots] = 1;
        Assert.Equal(1, CampSpells.SlotsFor(c, 1, 1));
        Assert.True(CampSpells.HasSlots(c));
    }
}
