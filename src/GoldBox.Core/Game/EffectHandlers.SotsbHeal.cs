using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

public sealed partial class EffectHandlers
{
    /// <summary>
    /// SotSB's heal <c>tpov_0145:21bf(flag, amount, c)</c> (docs/re/sotsb-town.md §1), Curse's <c>tpov_00e3:23d5</c>
    /// (<see cref="CotabRestoreHitPoints"/>) on SotSB's offsets: only for status 0, 1, 4 or 5 (the set constant 0x33 at
    /// <c>:219f</c>); with the flag only below full HP; HP + amount (a byte), at most max HP. Then, out of play: dying (5)
    /// becomes unconscious (4), and an unconscious creature outside a fight (DS:67E7 ≠ 5) gets status 0 and in play 1
    /// written there (Curse calls handler 0x4E for it). True when healed. <see cref="RestoreHitPoints"/> runs this one
    /// when <see cref="Sotsb"/>.
    /// </summary>
    public bool SotsbRestoreHitPoints(EclCharacter c, byte amount, bool flag)
    {
        if (!HealableStatus.Contains(c[Status]))
            return false;
        if (flag && c[Hp] >= c[HpMax])
            return false;
        c[Hp] = (byte)(c[Hp] + amount);
        if (c[Hp] > c[HpMax])
            c[Hp] = c[HpMax];
        if (c[InPlay] == 0)
        {
            if (c[Status] == 5)
                c[Status] = 4;
            if (c[Status] == 4 && !InCombat)
            {
                c[Status] = 0;
                c[InPlay] = 1;
            }
        }
        return true;
    }
}
