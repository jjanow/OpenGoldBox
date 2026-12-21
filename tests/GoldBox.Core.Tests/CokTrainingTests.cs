using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary><see cref="CokTraining"/> on a hand-made data segment: the fixed original bug (docs/re/original-bugs.md,
/// "CoK negative Constitution HP on a multi-class level") and the knighthood checks.</summary>
public class CokTrainingTests
{
    private static byte[] Ds()
    {
        var ds = new byte[0x10000];
        ds[CokTraining.ClassBits + 2] = 8;
        ds[CokTraining.ClassBits + 5] = 1;
        ds[CokTraining.DiceCap + 2] = 10;
        ds[CokTraining.DiceCap + 5] = 10;
        ds[CokTraining.DiceSides + 2] = 10;
        ds[CokTraining.DiceSides + 5] = 4;
        ds[CokTraining.ConTable + 3] = 0xFE; // −2
        return ds;
    }

    private static EclCharacter FighterMage()
    {
        var r = new byte[0x199];
        r[0xF9 + 2] = 3;
        r[0xF9 + 5] = 3;
        r[0x19] = 3;
        r[0x62] = 20;
        r[0x197] = 20;
        r[0x11B] = 15;
        return new EclCharacter(r, 0x199, CreatureLayout.Cok);
    }

    [Theory]
    [InlineData(false, 25, 22)] // 7 rolled − 2 Con
    [InlineData(true, 153, 22)] // 7 + 252 / 2
    public void Negative_con_bonus_divides_signed(bool faithful, int hpMax, int rolled)
    {
        var ds = Ds();
        var t = new CokTraining(ds, new CokRecalc(ds)) { Faithful = faithful };
        var c = FighterMage();
        t.LevelUp(c, 9, creating: true, (sides, _) => sides);
        Assert.Equal(4, c.Record[0xF9 + 2]);
        Assert.Equal(hpMax, c.HpMax);
        Assert.Equal(hpMax, c.Hp);
        Assert.Equal(rolled, c.HpRolled);
    }

    [Fact]
    public void Hp_past_255_stays_on_the_int_properties()
    {
        var ds = Ds();
        ds[CokTraining.ConTable + 3] = 0;
        var t = new CokTraining(ds, new CokRecalc(ds));
        var c = FighterMage();
        c.HpMax = 250;
        c.Hp = 248;
        t.LevelUp(c, 9, creating: true, (sides, _) => sides);
        Assert.Equal(257, c.HpMax);
        Assert.Equal(255, c.Hp);
    }

    [Fact]
    public void Knighthood_reads_level_xp_and_minimums()
    {
        var ds = Ds();
        ds[0x3DFD] = 0xE0; // 12000
        ds[0x3DFE] = 0x2E;
        for (int k = 0; k < 6; k++)
            ds[CokTraining.CrownMinimums + k] = 10;
        var t = new CokTraining(ds, new CokRecalc(ds));
        var r = new byte[0x199];
        Assert.Equal(CokTraining.Knighthood.None, t.Knight(r));
        r[0x100] = 3;
        r[0x5C] = 1;
        Assert.Equal(CokTraining.Knighthood.TooLow, t.Knight(r));
        r[0x116] = 0xE0;
        r[0x117] = 0x2E;
        Assert.Equal(CokTraining.Knighthood.Abilities, t.Knight(r));
        for (int k = 0; k < 6; k++)
            r[0x10 + 2 * k] = 10;
        Assert.Equal(CokTraining.Knighthood.Qualifies, t.Knight(r));
        r[0x5C] = 3;
        Assert.Equal(CokTraining.Knighthood.None, t.Knight(r));
        r[0x5C] = 0;
        Assert.Equal(CokTraining.Knighthood.Silent, t.Knight(r));
    }
}
