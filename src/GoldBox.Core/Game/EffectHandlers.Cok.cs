using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>Champions of Krynn v1.2's effect handlers where they are not Curse's (<see cref="FightKit.Cok"/>;
/// <see cref="Cotab"/> is set too).</summary>
public sealed partial class EffectHandlers
{
    /// <summary>CoK's effect engine (set with <see cref="Cotab"/>).</summary>
    public bool Cok { get => _cok; init => _cok = value; }

    private readonly bool _cok, _dkk;

    /// <summary>Death Knights of Krynn v1.10 (backlog step 5): set together with <see cref="Cok"/>, whose routines run where the
    /// two programs agree; a test for a Death Knights difference comes before the Champions one.</summary>
    public bool Dkk { get => _dkk; init => _dkk = value; }

    /// <summary>
    /// CoK's heal <c>tpov_00db:21ea(flag, amount, c)</c> (Cure Light Wounds 3, id 58, the temple and camp): only for
    /// status (+0x188) 0, 1, 4 or 5 (the set constant 0x33 at <c>tpov_00db:21ca</c>); with the flag only below full HP
    /// (+0x197 &lt; +0x62); HP + amount, at most max HP. Then, out of play (+0x189 = 0): dying (5) becomes unconscious
    /// (4), and an unconscious creature outside a fight (DS:4B49 ≠ 5) is set to status 0 and in play 1 in place
    /// (Curse's :23d5 runs handler 0x4E there). True when healed. The program adds in a byte, so a heal that passes 255
    /// wraps and leaves the creature with fewer HP; the port adds in an int on <see cref="EclCharacter.Hp"/> (original
    /// bug, docs/re/original-bugs.md "CoK heal byte wrap"). The amount is an int: the temple's fixed Heal can pass 255
    /// on a member with more hit points (backlog step 20).
    /// </summary>
    public bool CokRestoreHitPoints(EclCharacter c, int amount, bool flag)
    {
        if (!HealableStatus.Contains(c[Status]))
            return false;
        if (flag && c.Hp >= c.HpMax)
            return false;
        c.Hp = Math.Min(c.Hp + amount, c.HpMax);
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
