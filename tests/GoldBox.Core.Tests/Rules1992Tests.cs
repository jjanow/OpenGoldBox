using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell.Rules1992;

namespace GoldBox.Core.Tests;

/// <summary>
/// The 1992 rules read from TotSF, MC and DQK (backlog step 18e, docs/re/rules-1992.md): Repair, Ammo, the level's
/// to-hit term, Display, the camp's Load and Rest, the status line.
/// </summary>
public class Rules1992Tests
{
    private const int Status = 0x1ED, Hp = 0x1FC, HpMax = 0xB2, Race = 0xAD;

    private static EclCharacter Member(byte status, byte hp, byte max)
    {
        var rec = new byte[0x200];
        rec[Status] = status;
        rec[Hp] = hp;
        rec[HpMax] = max;
        rec[Race] = 1;
        for (int k = 0; k < 7; k++)
            rec[0x151 + k] = rec[0x15F + k] = 10;
        return new EclCharacter(rec, rec.Length, CreatureLayout.Pod);
    }

    [Theory]
    [InlineData(0, true, true)]
    [InlineData(4, true, true)]
    [InlineData(6, true, false)]
    [InlineData(8, false, false)]
    public void Repair_restores_HP_by_status_as_each_game(byte status, bool pod, bool totsf)
    {
        Assert.Equal(pod, RepairRule.Pod.RestoresHp(status));
        Assert.Equal(totsf, RepairRule.Totsf.RestoresHp(status));
        Assert.Equal(0, RepairRule.Price);
    }

    [Fact]
    public void TotSF_Repair_leaves_a_dead_member_s_HP_and_heals_the_others()
    {
        // The Resurrection seam does nothing, so the dead member stays dead.
        var dead = Member(6, 3, 20);
        var hurt = Member(0, 5, 20);
        var sleeping = Member(4, 0, 12);
        new PodTemple().Repair([dead, hurt, sleeping], RepairRule.Totsf);
        Assert.Equal(3, dead[Hp]);
        Assert.Equal(20, hurt[Hp]);
        Assert.Equal(12, sleeping[Hp]);
        Assert.Equal(0, sleeping[Status]);

        var deadPod = Member(6, 3, 20);
        new PodTemple().Repair([deadPod]);
        Assert.Equal(20, deadPod[Hp]);
    }

    [Theory]
    [InlineData(DifficultyLevel.Novice, 2)]
    [InlineData(DifficultyLevel.Squire, 1)]
    [InlineData(DifficultyLevel.Veteran, 0)]
    [InlineData(DifficultyLevel.Adept, -1)]
    [InlineData(DifficultyLevel.Champion, -2)]
    public void The_level_adds_its_term_to_the_party_side_only(DifficultyLevel level, int term)
    {
        Assert.Equal(term, DifficultyToHit.PartyTerm(level));
        Assert.Equal(3 + term, DifficultyToHit.Modifier(true, 3, 7, level));
        Assert.Equal(7, DifficultyToHit.Modifier(false, 3, 7, level));
        Assert.Equal(3, DifficultyToHit.Modifier(true, 3, 7, null));
    }

    [Fact]
    public void The_to_hit_sum_is_a_signed_byte()
    {
        Assert.Equal(-128, DifficultyToHit.Modifier(true, 126, 0, DifficultyLevel.Novice));
        Assert.Equal(-3, DifficultyToHit.Modifier(true, 0xFF, 0, DifficultyLevel.Champion));
        Assert.Equal(-1, DifficultyToHit.Modifier(false, 0, 0xFF, DifficultyLevel.Novice));
    }

    [Theory]
    [InlineData(7, 0, AmmoRule.Choice.Clip, 10, 1)]
    [InlineData(7, 0, AmmoRule.Choice.Fill, 250, 25)]
    [InlineData(9, 245, AmmoRule.Choice.Clip, 5, 1)]
    [InlineData(9, 241, AmmoRule.Choice.Fill, 9, 1)]
    [InlineData(3, 0, AmmoRule.Choice.Clip, 1, 1)]
    [InlineData(3, 4, AmmoRule.Choice.Fill, 6, 6)]
    public void Ammo_amount_and_units(byte typeClass, int rounds, AmmoRule.Choice choice, int amount, int units)
    {
        Assert.Equal(amount, AmmoRule.Amount(typeClass, rounds, choice));
        Assert.Equal(units, AmmoRule.Units(typeClass, amount));
    }

    [Fact]
    public void Ammo_lists_only_missile_types_with_the_flag()
    {
        Assert.True(AmmoRule.Listed(0, 7, 0x20));
        Assert.False(AmmoRule.Listed(0, 7, 0x00));
        Assert.False(AmmoRule.Listed(0, 8, 0x20));
        Assert.False(AmmoRule.Listed(0, 0, 0x20));
        Assert.False(AmmoRule.Listed(1, 7, 0x20));
    }

    [Fact]
    public void Ammo_purchase_pays_from_the_member_then_the_pool()
    {
        int rounds = 0;
        long money = 30, pool = 100;
        // Type 18 (class 7): a Fill is 250 rounds, 25 units × 100.
        Assert.Equal(AmmoRule.Outcome.NotEnoughMoney,
            AmmoRule.Buy(7, ref rounds, AmmoRule.Choice.Fill, AmmoRule.MatrixCubedPrice(18)!.Value, ref money, ref pool));
        Assert.Equal((0, 30L, 100L), (rounds, money, pool));

        // A Clip: 1 unit × 100: the pool pays the 70 missing, the member's 30 go too.
        Assert.Equal(AmmoRule.Outcome.Bought,
            AmmoRule.Buy(7, ref rounds, AmmoRule.Choice.Clip, 100, ref money, ref pool));
        Assert.Equal((10, 0L, 30L), (rounds, money, pool));

        rounds = 250;
        Assert.Equal(AmmoRule.Outcome.AlreadyFull,
            AmmoRule.Buy(7, ref rounds, AmmoRule.Choice.Clip, 100, ref money, ref pool));
    }

    [Fact]
    public void Display_names_only_the_shown_effects()
    {
        var lines = DisplayRule.Lines(
            [("ALIAS", new byte[] { 1, 3, 160 }), ("DRAGONBAIT", new byte[] { 3 })],
            id => $"E{id}");
        Assert.Equal(
            ["ALIAS", "E1", "E160", "", "DRAGONBAIT", DisplayRule.NoEffects, ""],
            lines.Select(l => l.Text));
        Assert.True(lines[0].Heading);
        Assert.False(lines[1].Heading);
    }

    [Fact]
    public void Camp_Load_asks_only_with_an_unsaved_party_and_Rest_hides_when_never_safe()
    {
        Assert.True(CampRules1992.AskBeforeLoad(true, false));
        Assert.False(CampRules1992.AskBeforeLoad(true, true));
        Assert.False(CampRules1992.AskBeforeLoad(false, false));
        Assert.False(CampRules1992.RestOffered(100, 1));
        Assert.True(CampRules1992.RestOffered(99, 1));
        Assert.True(CampRules1992.RestOffered(100, 0));
    }

    [Fact]
    public void TotSF_status_line()
    {
        var g = new byte[0x50];
        g[7] = 9;
        g[5] = 5;
        g[6] = 3;
        Assert.Equal("4,12 NE 09:35", StatusLine1992.Text(StatusLine1992.Totsf(g, 4, 12, 1, 0)!.Value));
        g[0x18] = 1;
        Assert.Equal("4,12 NE 09:35 search", StatusLine1992.Text(StatusLine1992.Totsf(g, 4, 12, 1, 0)!.Value));
        g[0x40] = 1;
        Assert.Equal("4,12 NE 09:35 in boat", StatusLine1992.Text(StatusLine1992.Totsf(g, 4, 12, 1, 0)!.Value));
        Assert.Equal("4,12 NE 09:35 camping", StatusLine1992.Text(StatusLine1992.Totsf(g, 4, 12, 1, 2)!.Value));
        g[0x42] = 1;
        g[0x19] = 1;
        Assert.Equal("09:35 in boat", StatusLine1992.Text(StatusLine1992.Totsf(g, 4, 12, 1, 0)!.Value));
        Assert.Null(StatusLine1992.Totsf(g, 4, 12, 1, 3));
    }
}
