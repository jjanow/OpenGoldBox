namespace GoldBox.Core.Game;

/// <summary>
/// Secret of the Silver Blades' fight start (<c>tpov_0097:1564</c>, its records <c>:09bf</c> and placement <c>:10dc</c>;
/// docs/re/sotsb-party.md §4c) where it is not Curse's <c>tpov_005d:1c3b</c> / <c>:10e0</c> / <c>:17fe</c>: the
/// 0x17-byte combat record with +0x16 = 1, the party's placement rows from every party-side creature, bodies in a duel
/// too and of two types (<see cref="CombatMap.SotsbBodyType"/>), combat +0x11 cleared and only trigger 8 for each creature. <see cref="Start"/> takes these
/// when <see cref="Fight.Sotsb"/>.
/// </summary>
public static partial class FightPlacement
{
    /// <summary>SotSB: the combat record byte the fight start clears before each creature's trigger 8 (+0x11,
    /// <c>tpov_0097:1564</c>); not play: SotSB has no turn undead (Curse's use of +0x11), and the fight start oracle matches the byte.</summary>
    public const int SotsbStartCleared = 0x11;

    /// <summary>
    /// SotSB's placement rows per team (<c>tpov_0097:10dc</c>, DS:5BDE / 5BDF): the party's from the count of the list's
    /// creatures whose hostile byte is 0, in play or not (Curse counts those in play, as PoR); the monsters' from the
    /// in-play count of the hostile side (DS:87CD, <c>tpov_0151:2b1c</c>). Each (count + 1) ÷ 2, the party's on a
    /// signed byte as the program divides it.
    /// </summary>
    public static (int Party, int Monsters) SotsbTeamRows(Fight fight)
    {
        byte party = 0;
        foreach (var c in fight.List)
            if (c[FightRules.Hostile] == 0)
                party++;
        return ((byte)(((sbyte)party + 1) / 2), (byte)(fight.State.TeamCount[1] + 1) / 2);
    }
}
