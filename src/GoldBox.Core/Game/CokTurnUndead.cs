using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// CoK v1.2's turn undead <c>tpov_0088:1397</c> (docs/re/cok-rules.md "Turn undead"): the table read on CoK's 13-byte
/// rows (<see cref="FightKit.CokTurnUndead"/>, DS:0444) and the cleric's column. The routine's loop (count 1d12 then
/// roll 1d20 through <c>tpov_00db:1216</c>, the target search <c>tpov_0088:14a2</c> with a row limit starting at 13)
/// differs from Curse's <see cref="TurnUndead.Run"/>: a failed roll does not stop the turning but lowers the row limit
/// by one, and a turned target gets <c>tpov_0116:12ef(0, 3)</c>; that loop is not ported yet [?], so a CoK fight's
/// turning still has no table (<see cref="FightKit.TurnUndead"/> null).
/// </summary>
public static class CokTurnUndead
{
    /// <summary>The target's row: record +0xDA (signed).</summary>
    public const int RowOffset = 0xDA;

    /// <summary>
    /// <c>tpov_0088:1397</c>: the column is the cleric level +0xF9 plus the old cleric level +0x101 times
    /// <c>tpov_00f7:0efb</c> (<see cref="CokRecalc.SecondClassActive"/>), a signed byte, + 2 for deity +0x5D = 2; no
    /// clamp (unlike Curse's 9 / 10 bands).
    /// </summary>
    public static sbyte Column(byte[] cleric)
    {
        sbyte level = (sbyte)(cleric[0xF9] + cleric[0x101] * (CokRecalc.SecondClassActive(cleric) ? 1 : 0));
        if (cleric[0x5D] == 2)
            level = (sbyte)(level + 2);
        return level;
    }

    /// <summary>The signed byte at DS:0444 + 13 × row + column (<paramref name="table"/> from DS:0444 on). Null when
    /// that lies outside the table's bytes: a degenerate level or row reads the program's memory past the table, not
    /// modelled (rule (b)).</summary>
    public static sbyte? Value(byte[] table, int row, int column)
    {
        int i = FightKit.CokTurnUndeadStride * row + column;
        return i >= 0 && i < table.Length ? (sbyte)table[i] : null;
    }

    /// <summary><see cref="Value"/> for <paramref name="cleric"/> against <paramref name="target"/>.</summary>
    public static sbyte? Value(byte[] table, byte[] cleric, byte[] target) =>
        Value(table, (sbyte)target[RowOffset], Column(cleric));
}
