namespace GoldBox.Core.Game;

/// <summary>Champions of Krynn v1.2's turn menu where it is not Curse's (s219 lane B2; docs/re/cok-combat.md section 7).</summary>
public sealed partial class FightMenu
{
    /// <summary>CoK <c>tpov_0058:08d5</c>: the memorised-spell scan runs over bytes 0x1E..0x57 (slots 0..0x39; Curse
    /// 0..0x53).</summary>
    public const int CokSpellSlotsLast = 0x39;

    /// <summary>
    /// CoK <c>tpov_0058:08d5</c>'s Turn test past the cleric levels (the same as Curse's): combat record +0x11 below
    /// DS:8859 (<see cref="Fight.CokUndeadLoaded"/>; Curse: +0x11 = 0), as in the AI's gate <c>tpov_005b:024b</c>.
    /// </summary>
    public static bool CokTurnOffered(Fight fight, CombatRecord rec) => rec[CombatRecord.TriedTurning] < fight.CokUndeadLoaded;
}
