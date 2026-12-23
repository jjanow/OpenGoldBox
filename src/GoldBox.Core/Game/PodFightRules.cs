using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Small PoD fight rules of unit <c>tpov_00a1</c> on PoD's 510-byte records (docs/re/pod-combat-ai.md section 8):
/// the enemy side's HP percentage (PoD <c>tpov_00a1:2939</c>), the fastest enemy's movement (PoD <c>tpov_00a1:29d4</c>)
/// and the ally-attack check (PoD <c>tpov_00a1:2a57</c>).
/// </summary>
public static class PodFightRules
{
    /// <summary>Record bytes: maximum HP +0xB2, status +0x1ED (9 = gone), in play +0x1EE, side +0x1EF, autocombat +0x1F0,
    /// HP +0x1FC.</summary>
    public const int HpMax = 0xB2, Status = 0x1ED, InPlay = 0x1EE, Side = 0x1EF, Autocombat = 0x1F0, Hp = 0x1FC;
    /// <summary>The status the HP percentage leaves out (PoD only; Curse and SotSB count every enemy).</summary>
    public const byte StatusGone = 9;

    /// <summary>
    /// PoD <c>tpov_00a1:2939</c> (Curse <c>tpov_008d:2e00</c>, PoR's 0x15074): over the creatures of side 1 whose status
    /// is not 9, cur = Σ HP of those in play, max = Σ maximum HP (16 bits); when max is above 0, DS:AED9 := the low
    /// byte of ((20 · cur, 16 bits) ÷ max) × 5; else it is left. Null when left.
    /// </summary>
    public static byte? EnemyHpPercent(IEnumerable<EclCharacter> list)
    {
        ushort cur = 0, max = 0;
        foreach (var c in list)
        {
            if (c.PoolsRecord[Side] != 1 || c.PoolsRecord[Status] == StatusGone)
                continue;
            if (c.PoolsRecord[InPlay] != 0)
                cur = (ushort)(cur + c.Hp);
            max = (ushort)(max + c.HpMax);
        }
        return max > 0 ? (byte)((ushort)(20 * cur) / max * 5) : null;
    }

    /// <summary>
    /// PoD <c>tpov_00a1:29d4</c>(creature) (Curse <c>tpov_008d:2e8f</c>): the highest movement / 2 (byte) of the
    /// creatures in play on the side opposite <paramref name="c"/>'s (<see cref="PodAim.OtherSide"/>), the movement
    /// asked of each (PoD <c>tpov_00ec:12e6</c>, <paramref name="movement"/>); 0 for none.
    /// </summary>
    public static byte FastestEnemyMove(IEnumerable<EclCharacter> list, EclCharacter c, Func<EclCharacter, byte> movement)
    {
        byte best = 0;
        foreach (var e in list)
            if (PodAim.OtherSide(c) == e.PoolsRecord[Side] && e.PoolsRecord[InPlay] != 0)
            {
                byte m = (byte)(movement(e) >> 1);
                if (best < m)
                    best = m;
            }
        return best;
    }

    /// <summary>
    /// PoD <c>tpov_00a1:2a57</c>(attacker, defender) (Curse <c>tpov_008d:2f1f</c>): yes when the defender is on the
    /// attacker's other side or under the AI (+0x1F0); else the question (<paramref name="ask"/>, PoD
    /// <c>tpov_0108:2254</c>, true = the answer is DS:5362's key): yes sets DS:AE8C and byte 0x35 of the global area
    /// (<paramref name="allyAttacked"/>).
    /// </summary>
    public static bool AllyAttackOk(EclCharacter attacker, EclCharacter defender, Func<bool> ask, Action allyAttacked)
    {
        if (PodAim.OtherSide(attacker) == defender.PoolsRecord[Side] || defender.PoolsRecord[Autocombat] != 0)
            return true;
        if (!ask())
            return false;
        allyAttacked();
        return true;
    }
}
