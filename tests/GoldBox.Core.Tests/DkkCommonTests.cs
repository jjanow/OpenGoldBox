using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>Death Knights' common routines (<c>tpov_00cf</c>) that differ from Champions' (docs/re/dkk-party.md section 6).</summary>
public sealed class DkkCommonTests
{
    private static EclCharacter Caster()
    {
        var r = new byte[DkkRecord.Size];
        DkkRecord.SetCaster(r, true);
        return new EclCharacter(r, DkkRecord.Size) { Name = "X" };
    }

    private static EclCharacter Member(string name, byte random = 0, bool npc = false, byte ranger = 0)
    {
        var c = Caster();
        c.Name = name;
        c[CreatureField.RandomByte] = random;
        c.Record[0x3E] = npc ? (byte)0x80 : (byte)0;
        c[CreatureField.Levels + 4] = ranger;
        return c;
    }

    /// <summary>Add's refusals (<c>tpov_0061:343c</c>), read from the program.</summary>
    [Fact]
    public void Add_refuses_a_member_a_seventh_pc_a_ninth_member_and_a_fourth_ranger()
    {
        List<EclCharacter> party = [.. Enumerable.Range(0, 5).Select(i => Member("M" + i, (byte)i, ranger: (byte)(i < 3 ? 1 : 0)))];
        (bool, AddRefusal?) Test(EclCharacter c, int size = 5) => CokStartMenu.DkkAddTest(party, c, size) is var (joins, why, _) ? (joins, why) : default;
        Assert.Equal((false, null), Test(Member("M4", 4)));
        Assert.Equal((true, null), Test(Member("M4", 5)));                       // the name alone is not enough
        Assert.Equal((false, AddRefusal.TooMany), Test(Member("R", ranger: 1)));
        Assert.Equal((true, null), Test(Member("N", npc: true), 7));
        Assert.Equal((false, null), Test(Member("N", npc: true), 8));
        party.Add(Member("M5", 5));
        Assert.Equal((false, null), Test(Member("P"), 6));
        Assert.Equal((true, null), Test(Member("N", npc: true), 6));
    }

    [Theory]
    [InlineData(0x1F, true)]
    [InlineData(0x34, true)]
    [InlineData(0x35, true)]
    [InlineData(0x33, false)]
    public void Three_effects_make_a_creature_helpless(int effect, bool helpless)
    {
        var c = Caster();
        c.Effects.Add([(byte)effect, 0, 0, 0, 0, 0, 0, 0, 0]);
        Assert.Equal(helpless, FightRules.IsHelpless(c));
    }

    [Fact]
    public void A_cast_spell_keeps_its_slot_for_the_next_rest()
    {
        var c = Caster();
        c[CreatureField.SpellsMemorised + 3] = 0x0F;
        c[CreatureField.SpellsMemorised + 73] = 0x0F;
        FightSpells.RemoveSpell(c, 0x0F, null);
        Assert.Equal((0x8F, 0x0F), ((int)c[CreatureField.SpellsMemorised + 3], (int)c[CreatureField.SpellsMemorised + 73]));
        FightSpells.RemoveSpell(c, 0x0F, null);
        Assert.Equal(0x8F, c[CreatureField.SpellsMemorised + 73]);
    }
}
