namespace GoldBox.Core.Game;

public sealed partial class EffectHandlers
{
    /// <summary>
    /// PoD <c>tpov_00e2:237b</c>(flag), the clouds of the one list DS:AE5D (<see cref="CombatMap.PodClouds"/>) ended:
    /// flag 0 (the end of round) ends each cloud whose rounds +0x1C are below 2 (signed; Dark Queen unsigned) and takes 1 off every other
    /// one; flag 1 (Dispel Magic, <c>tpov_00bb:3012</c>) ends each cloud whose +0x1C is 0xFF. An ended cloud: each used
    /// cell i (+0x10 + i; the cloud's square +0x1A / +0x1B + direction DS:53E5 + i, bytes added signed) gets 0x1F when an
    /// entry of the body list DS:A6A0 + 7k (k = 1..DS:A6DF, <see cref="CombatMap.Bodies"/>) with a pointer lies on it,
    /// else the ground it covered (+7 + i); the node leaves the list (FreeMem). When any ended: every remaining cloud's
    /// used cells are written again with its type +0x1E (<c>tpov_00e2:22b0</c>, <see cref="PodRedrawClouds"/>) and the
    /// line "The air clears a little..." (CS:2360, <c>tpov_00ec:1aac</c>; <see cref="EffectEvent.AirClears"/> on the
    /// current creature). Dark Queen 0x09507 names a blade barrier first, and acid in place of the air. Confirmed against <c>tools/scripts/pod_spell_fight_oracle.py</c> kind "clouds"
    /// (PodSpellFightTests).
    /// </summary>
    public void PodEndClouds(byte flag)
    {
        if (Map is not { } map)
        {
            Diag("(b) a host without that part (play wires it): PoD's clouds (tpov_00e2:237b) need the combat map; skipped");
            return;
        }
        bool any = false, blades = false, acid = false;
        foreach (var cl in map.PodClouds.ToList())
        {
            bool end = flag == 0 ? (Dqk ? cl.PodRounds : (sbyte)cl.PodRounds) < 2 : cl.PodRounds == 0xFF;
            if (!end)
            {
                if (flag == 0)
                    cl.PodRounds--;
                continue;
            }
            for (int i = 1; i <= 9; i++)
            {
                if (!cl.Used[i])
                    continue;
                int d = CombatMap.PodCloudCells[i];
                sbyte x = (sbyte)(cl.X + CombatTables.DirDx[d]), y = (sbyte)(cl.Y + CombatTables.DirDy[d]);
                bool body = map.Bodies.Any(b => b is not null && (sbyte)(byte)b.X == x && (sbyte)(byte)b.Y == y);
                SetCell(map, x, y, body ? ArenaBuilder.Body : cl.Under[i]);
            }
            any = true;
            blades |= cl.PodTerrain == CombatMap.PodBladeBarrier;
            acid |= cl.PodTerrain == DqkAcid;
            map.PodClouds.Remove(cl);
        }
        if (!any)
            return;
        PodRedrawClouds(map);
        if ((CurrentCharacter() ?? List().FirstOrDefault()) is { } c)
        {
            if (Dqk && blades) // 0x09507: the blades' line, then the acid's or the air's
                Emit(c, EffectEvent.BladesEnd);
            Emit(c, Dqk && acid ? EffectEvent.AcidDrains : EffectEvent.AirClears);
        }
    }

    /// <summary>PoD <c>tpov_00e2:22b0</c>: every cloud of DS:AE5D in order, each used cell (as in
    /// <see cref="PodEndClouds"/>) written with the cloud's type +0x1E.</summary>
    internal static void PodRedrawClouds(CombatMap map)
    {
        foreach (var cl in map.PodClouds)
            for (int i = 1; i <= 9; i++)
            {
                if (!cl.Used[i])
                    continue;
                int d = CombatMap.PodCloudCells[i];
                SetCell(map, (sbyte)(cl.X + CombatTables.DirDx[d]), (sbyte)(cl.Y + CombatTables.DirDy[d]), cl.PodTerrain);
            }
    }
}
