using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Who stands near whom, as the menu, the sweep and turn undead ask it (docs/re/combat-menu.md): the area search
/// (GAME.OVR 0x3045B, behind <see cref="IFightMap.Search"/>) and its enemy filter START 0x2FD3.
/// </summary>
public static class FightSearch
{
    /// <summary>
    /// The creatures the area search finds from <paramref name="from"/> within <paramref name="range"/> squares, in its
    /// order: <see cref="IFightMap.Search"/> when the fight has a combat map, else <see cref="DefaultSearch"/>.
    /// </summary>
    public static IReadOnlyList<EclCharacter> Nearby(Fight fight, EclCharacter from, int range) =>
        fight.Map is { } map ? map.Search(fight, from, range) : DefaultSearch(fight, from, range, _ => true);

    /// <summary>
    /// A stand-in for the area search 0x3045B, used only by a geometry without the combat map (unit-test grids): the
    /// program's search, read and ported, is <c>CombatMap</c>'s (0x3045B with the sort 0x2FB80). Here
    /// <paramref name="from"/> first, then the other creatures in play on the map within <paramref name="range"/>,
    /// nearest first, ties in list order.
    /// </summary>
    public static IReadOnlyList<EclCharacter> DefaultSearch(Fight fight, EclCharacter from, int range,
        Func<EclCharacter, bool> onMap)
    {
        var found = new List<EclCharacter>();
        if (onMap(from))
            found.Add(from);
        found.AddRange(fight.List
            .Select((c, i) => (C: c, I: i))
            .Where(t => !ReferenceEquals(t.C, from) && t.C[FightRules.InPlay] != 0 && onMap(t.C))
            .Select(t => (t.C, t.I, D: fight.Geometry.Distance(from, t.C)))
            .Where(t => t.D <= range)
            .OrderBy(t => t.D).ThenBy(t => t.I)
            .Select(t => t.C));
        return found;
    }

    /// <summary>START 0x2F57: the side a creature fights against (hostile byte 0x10E 0 → 1, anything else → 0).</summary>
    public static byte EnemySide(EclCharacter c) => (byte)(c[FightRules.Hostile] == 0 ? 1 : 0);

    /// <summary>START 0x2FD3: the area search's creatures whose hostile byte is <see cref="EnemySide"/> of
    /// <paramref name="c"/>, in the search's order (the program copies them to DS:6DE4). CoK's <c>tpov_00e6:26e2</c>
    /// puts the kender who yelled first.</summary>
    public static List<EclCharacter> EnemiesNear(Fight fight, EclCharacter c, int range) => Near(fight, c, range, EnemySide(c));

    /// <summary>Death Knights' <c>tpov_00cf:2913</c> with its first argument set: the creatures of <paramref name="c"/>'s own
    /// side (itself included), the yeller first as in <see cref="EnemiesNear"/>.</summary>
    public static List<EclCharacter> OwnSideNear(Fight fight, EclCharacter c, int range) => Near(fight, c, range, c[FightRules.Hostile]);

    private static List<EclCharacter> Near(Fight fight, EclCharacter c, int range, byte side)
    {
        var list = Nearby(fight, c, range).Where(x => x[FightRules.Hostile] == side).ToList();
        // CoK tpov_00e6:26e2's tail: for a creature with effect 0x5B the kender who yelled (DS:71A7) trades places with
        // the first entry (CombatMap.CokYellerFirst does the same for CountTargets' slots).
        if (fight.Cok && fight.CokYeller is { } yeller && c.HasEffect(Fight.CokYellEffect)
            && list.FindIndex(x => ReferenceEquals(x, yeller)) is > 0 and var k)
            (list[k], list[0]) = (list[0], list[k]);
        return list;
    }
}
