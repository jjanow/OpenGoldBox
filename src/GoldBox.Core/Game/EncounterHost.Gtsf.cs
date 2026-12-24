using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>Gateway to the Savage Frontier's LOADMON, COMBAT and CALL parts (docs/re/gtsf-scripts.md sections 2 and 3).</summary>
public sealed partial class EncounterHost
{
    /// <summary>$4CFC: 1 sends a COMBAT without monsters to the vault. $4CF4: the difficulty level 0–4, 2 in a new game.</summary>
    public const ushort GtsfVaultCell = 0x4CFC, GtsfDifficultyCell = 0x4CF4;

    /// <summary>Gateway's CALL id for the wall ahead (Curse's is $C018).</summary>
    public const ushort CallWallAheadGtsf = 0xC01A;

    /// <summary>What <see cref="RunGtsfVault"/> reports while the runner has no vault.</summary>
    public const string GtsfVaultMissing = "COMBAT: Gateway's vault (tpov_0044:0076) is not written yet";

    private bool IsGtsf => GoldBox.Core.Ecl.Profiles.EclProfiles.IsGtsf(Memory.Profile);

    /// <summary>The vault entry of COMBAT (<c>tpov_0040:1976</c> → <c>tpov_0044:0076</c>).</summary>
    private void RunGtsfVault()
    {
        if (!CombatRunner.GtsfVault(State))
            Diagnostics.Add(GtsfVaultMissing);
    }

    /// <summary>LOADMON (<c>tpov_0040:0469</c>): a hostile record's 0xF7 of 0x80 becomes 0xB1.</summary>
    private static void GtsfHostileRecord(EclCharacter c)
    {
        if (c[0x197] == 1 && c[0xF7] == 0x80)
            c[0xF7] = 0xB1;
    }

    /// <summary>COMBAT (<c>tpov_0040:1976</c>): the view distance limits $7EC1 only while that is below 0x80; a larger value is the script's
    /// own distance, stored without the bit.</summary>
    private void GtsfFightDistance(int view)
    {
        int distance = Get(Distance);
        Set(Distance, (ushort)(distance >= 0x80 ? distance & 0x7F : Math.Min(distance, view)));
    }

    /// <summary>CALL $C01A: the wall ahead read again (<c>tpov_0123:0000</c>), with no view-flag test.</summary>
    private void GtsfWallAhead()
    {
        if (Map is null)
        {
            Diagnostics.Add("CALL $C01A: no map; wall ahead left as it is");
            return;
        }
        var p = Memory.Position;
        p.WallAhead = (byte)EncounterRules.WallAt(Map, (sbyte)p.X, (sbyte)p.Y, p.Facing, CurrentBlock(), NoWrapOffMap);
    }
}
