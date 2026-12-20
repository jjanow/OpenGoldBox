using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cok;

namespace GoldBox.Core.Tests;

/// <summary>CoK's turn-undead read (<see cref="CokTurnUndead"/>, <c>tpov_0088:1397</c>): the column as the routine
/// computes it and the byte it reads at DS:0444 + 13 × row + column.</summary>
public class CokTurnUndeadTests
{
    private static byte[] Cleric(byte level, byte old = 0, byte deity = 0, byte race = 0, byte d7 = 0)
    {
        var r = new byte[0x199];
        r[0xF9] = level;
        r[0x101] = old;
        r[0x5D] = deity;
        r[0x5A] = race;
        r[0xD7] = d7;
        return r;
    }

    [Theory]
    [InlineData(5, 0, 0, 0, 0, 5)]      // the level, unclamped
    [InlineData(15, 0, 0, 0, 0, 15)]    // no 9 / 10 bands
    [InlineData(5, 0, 2, 0, 0, 7)]      // deity 2: + 2
    [InlineData(3, 4, 0, 0, 0, 3)]      // old level ignored without the second class
    [InlineData(3, 4, 0, 6, 0, 7)]      // race 6 with 0xD7 below the first level: old level counts
    [InlineData(3, 4, 0, 6, 3, 3)]      // ... not once 0xD7 reaches it
    [InlineData(0x7F, 0, 2, 0, 0, -127)] // a signed byte: wraps
    public void Column_is_the_cleric_level_with_the_old_one_and_the_deity(int level, int old, int deity, int race,
        int d7, int want) =>
        Assert.Equal(want, CokTurnUndead.Column(Cleric((byte)level, (byte)old, (byte)deity, (byte)race, (byte)d7)));

    [Fact]
    public void Value_reads_13_byte_rows_and_nothing_outside()
    {
        var table = new byte[FightKit.CokTurnUndeadStride * 12 + 13];
        table[13 * 4 + 6] = 0xF6;
        var target = new byte[0x199];
        target[CokTurnUndead.RowOffset] = 4;
        Assert.Equal((sbyte)-10, CokTurnUndead.Value(table, Cleric(6), target));
        Assert.Null(CokTurnUndead.Value(table, 12, 13));
        Assert.Null(CokTurnUndead.Value(table, 1, -14));
    }

    /// <summary>The kit's table is the program's DS:0444 bytes, read through the same index.</summary>
    [CokFact]
    public void The_kit_table_reads_the_program_bytes()
    {
        var ds = CokProgram.Open(CokData.Open())!.Program.Ds;
        var kit = CokFight.Kit(CokData.Open())!;
        for (int row = 1; row <= 12; row++)
            for (int col = 0; col < 13; col++)
                Assert.Equal((sbyte)ds[0x444 + 13 * row + col], CokTurnUndead.Value(kit.CokTurnUndead!, row, col));
    }
}
