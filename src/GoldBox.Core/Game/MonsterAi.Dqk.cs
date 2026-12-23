using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

public sealed partial class MonsterAi
{
    /// <summary>
    /// 0x2E248's test of the clouds, the one part of the computer's step (<see cref="CanStepPod"/>) that differs from Pools'.
    /// Who must flee crosses anything. Else: stench (0x1D) with effect 0x1E, 0xA0, 0x8F, 0x3F or 0x39 or a kind that needs no
    /// air (record 0xC8, bits 3 and 4); the killing cloud (0x1C) with 0x39 or 0x8F or bit 4; the blades (0x1B) never; acid from
    /// level 7.
    /// </summary>
    private static bool DqkCrosses(EclCharacter c, CombatMap.PodProbe probe, bool flee)
    {
        if (flee)
            return true;
        bool through = probe.Special switch
        {
            0x1D => c.HasEffect(0x1E) || c.HasEffect(0xA0) || c.HasEffect(0x8F) || c.HasEffect(0x3F) || c.HasEffect(0x39) ||
                    (c.Pools[PodCrossBits] & 0x18) != 0,
            0x1C => c.HasEffect(0x39) || c.HasEffect(0x8F) || (c.Pools[PodCrossBits] & 0x10) != 0,
            0x1B => false,
            _ => true,
        };
        return through && !(probe.Acid && c[CreatureField.LevelHighest] < 7);
    }
}
