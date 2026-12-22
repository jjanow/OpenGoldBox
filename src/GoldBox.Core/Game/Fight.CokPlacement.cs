using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>Champions of Krynn v1.2's fight set-up where it is not Curse's (s219 lane B2; docs/re/cok-combat.md).</summary>
public sealed partial class Fight
{
    private int? _cokUndeadLoaded;

    /// <summary>
    /// DS:8859, the count of loaded monsters whose undead index (+0xDA, <see cref="CreatureField.UndeadTurnIndex"/>) is
    /// set: ECL LOADMON (<c>tpov_003e:0465</c>) adds one per such monster, CLRMON (<c>tpov_003e:12fe</c>) clears it. The
    /// AI's turn-undead gate <c>tpov_005b:024b</c> lets a cleric try while its tries (+0x11) are below it.
    /// The encounter host passes it; unset (a bare fight), the hostile creatures in the list with +0xDA set are counted
    /// (LOADMON loads the fight's monsters, so the counts agree unless the module loads monsters it does not fight).
    /// </summary>
    public int CokUndeadLoaded
    {
        get => _cokUndeadLoaded ?? List.Count(c => c[FightRules.Hostile] != 0 && c[CreatureField.UndeadTurnIndex] != 0);
        set => _cokUndeadLoaded = value;
    }
}

public static partial class FightPlacement
{
    /// <summary>The wilderness class the fight start's outdoor arena uses: Curse's area kind (VM $4CA1), CoK's constant
    /// 15 (<c>tpov_005e:0fc8</c> stores DS:45EC = 15 before the river, trees and features read DS:0432[DS:45EC];
    /// <see cref="ArenaBuilder.CokWildKind"/>).</summary>
    public static int CotabWildKind(bool cok, FightStartArea area) => cok ? ArenaBuilder.CokWildKind : area.WildKind;

    /// <summary>CoK status 9: past the end of the status names (DS:1330 holds 0..8). As in PoD
    /// (<see cref="FightPlacement"/>'s PoD placement, status 0x1ED = 9 for summons waiting to come in) the placement
    /// takes it out of play. No program code sets it: the monster data does (MON3CHA block 58, the ghasts
    /// Sir Lebaum gates in by effect 0x4C, EffectHandlers.CokD6.cs).</summary>
    public const byte CokStatusWaiting = 9;

    /// <summary>
    /// <c>tpov_005e:17f7</c> (CoK's Curse <c>tpov_005d:17fe</c>, the rest record offsets and table bases): once a creature
    /// has a square, status 9 puts it out of play (+0x189 = 0) with icon size 0 before the grid is rebuilt.
    /// </summary>
    public static void AfterPlacedCok(EclCharacter c, CombatMap map, int slot)
    {
        if (c[FightRules.Status] != CokStatusWaiting)
            return;
        c[FightRules.InPlay] = 0;
        map.SetSlotSize(slot, 0);
    }
}
