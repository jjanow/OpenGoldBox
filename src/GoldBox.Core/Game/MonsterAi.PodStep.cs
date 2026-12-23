using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>PoD's step test (docs/re/pod-combat.md section 4).</summary>
public sealed partial class MonsterAi
{
    /// <summary>PoD: the record byte the step test reads for the special squares (+0x1A5: bits 0x18 let a creature into
    /// a 0x1D square, bit 0x10 into a 0x1C square): a creature-kind flag byte from the record file (SotSB +0x15E), written
    /// by the program only in PoD's SotSB import tpov_006e:1264 (2); pod-combat.md section 4.</summary>
    public const int PodCrossBits = 0x1A5;

    /// <summary>
    /// PoD <c>tpov_0062:05e2</c>(var edge, base direction, attempt, creature) after PoD's scan (<paramref name="probe"/>,
    /// <see cref="CombatMap.ProbePod"/>, in direction (DS:08E8 + 5 × combat +0x14 (our +0x15) + attempt + base) mod 8):
    /// terrain 0 → edge, no; a cost of 0xFF → no; need = cost × 3 on a diagonal, × 2 otherwise (a byte); another
    /// creature there or need not below the movement left (PoD +5, our +6) → no. The scan's special square: 0x1D needs
    /// movement + 1 unless the creature has effect 0x1E or 0x3F, is forced to flee (PoD +0x0F, our +0x10) or has a bit
    /// of 0x18 in +0x1A5; 0x1C needs movement + 1 unless effect 0x39, bit 0x10 of +0x1A5 or forced to flee; 0x1B needs
    /// movement + 1 unless forced to flee. Yes when need ≤ movement. No saving throw (SotSB rolls one for its 0x1D) and
    /// no level test (SotSB's 0x1B lets level 7 and up through).
    /// </summary>
    public static bool CanStepPod(Fight f, EclCharacter c, int dir, CombatMap.PodProbe probe, Func<int, byte> cost, out bool edge)
    {
        edge = false;
        var rec = f.Record(c);
        if (probe.Terrain == 0)
        {
            edge = true;
            return false;
        }
        byte k = cost(probe.Terrain);
        if (k == 0xFF)
            return false;
        byte need = (byte)(k * ((dir & 1) != 0 ? 3 : 2));
        byte move = rec[CombatRecord.Movement];
        if (probe.Slot != 0 || need >= move)
            return false;
        bool flee = rec[ForcedFlee] != 0;
        if (f.Dqk)
            return DqkCrosses(c, probe, flee) && need <= move; // MonsterAi.Dqk.cs
        switch (probe.Special)
        {
            case 0x1D:
                if (!c.HasEffect(0x1E) && !c.HasEffect(0x3F) && !flee && (c.Pools[PodCrossBits] & 0x18) == 0)
                    need = (byte)(move + 1);
                break;
            case 0x1C:
                if (!c.HasEffect(0x39) && (c.Pools[PodCrossBits] & 0x10) == 0 && !flee)
                    need = (byte)(move + 1);
                break;
            case 0x1B:
                if (!flee)
                    need = (byte)(move + 1);
                break;
        }
        return need <= move;
    }
}
