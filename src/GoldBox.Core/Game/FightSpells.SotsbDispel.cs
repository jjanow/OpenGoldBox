namespace GoldBox.Core.Game;

/// <summary>
/// SotSB's Dispel Magic <c>tpov_0113:3337</c>: Curse's <c>tpov_00c2:31e4</c> (the effects of the first target, the
/// same chances) with SotSB's square test over three cloud lists (docs/re/sotsb-party.md section 4b "Dispel Magic").
/// </summary>
public sealed partial class FightSpells
{
    /// <summary>
    /// <c>tpov_0113:3337</c>'s clouds: DS:90AB = 0..8 walks the aimed square (DS:8D8B / 8D8C) and its eight neighbours
    /// (north first, clockwise) as Curse's. The square's terrain (<c>tpov_018b:0483</c>) picks the list: 0x1B the
    /// cloudkill list DS:8D95 (9 cells, effect 0x5B), 0x1A the third list DS:8D8D (1 cell, effect 0x64), 0x1D the
    /// stinking list DS:8D91 (4 cells, effect 0x28); every cloud of the list with a cell i on the square and +0x1D = 0
    /// is tested (<c>tpov_0113:3285</c> = Curse's <c>:3126</c>, the second-class test <c>tpov_0164:0d6b</c> of the
    /// current creature DS:7D38): failed → +0x1D = 1; passed → the caster's first effect of the list's id whose param ÷
    /// 16 is the cloud's number is removed (<c>tpov_0145:00a6</c>; its handler ends the cloud; with none found the
    /// program passes a nil record: rule (b) degenerate, the engine removes nothing). The cells are placed by DS:349F + i for every
    /// list, the stinking list's table (DS:349F + 1..9 = 8 2 3 4 8 0 1 2 3, Curse's): for the cloudkill list cells 2..9
    /// are the wrong ones, Curse's original bug, fixed the same way (<see cref="CotabDispelCellsAsProgram"/>); the
    /// third list's one cell is the centre in both tables.
    /// </summary>
    /// <summary>[Test seam] <see cref="SotsbDispelClouds"/> in <paramref name="fight"/> at casting level
    /// <paramref name="lvl"/> (the oracle's <c>--dispel</c> cases).</summary>
    internal void SotsbDispelCloudsFor(Fight fight, byte lvl)
    {
        Bind(fight);
        SotsbDispelClouds(lvl);
    }

    private void SotsbDispelClouds(byte lvl)
    {
        if (Effects.CotabClouds.Count == 0 && Effects.CotabClouds2.Count == 0 && Effects.SotsbClouds3.Count == 0)
            return;
        if (_fight?.Geometry is not CombatMap map)
        {
            Diag("(b) a host without that part (play wires it): Dispel Magic's cloud test needs the combat map; skipped");
            return;
        }
        int ax = (sbyte)(byte)Aim.X, ay = (sbyte)(byte)Aim.Y, x = ax, y = ay;
        for (int step = 0; step <= 8; step++)
        {
            switch (step)
            {
                case 0: x = ax; y = ay; break;
                case 1: y = ay - 1; break;
                case 2: x = ax + 1; break;
                case 3: y = ay; break;
                case 4: y = ay + 1; break;
                case 5: x = ax; break;
                case 6: x = ax - 1; break;
                case 7: y = ay; break;
                case 8: y = ay - 1; break;
            }
            int terrain = map.Contents(x, y).Terrain;
            (List<CotabCloud> list, int cells, byte id, int[] table) = terrain switch
            {
                CombatMap.SotsbCloudkill => (Effects.CotabClouds2, 9, (byte)0x5B,
                    CotabDispelCellsAsProgram ? CotabCloud.Cells1Extended : CotabCloud.Cells2),
                EffectHandlers.SotsbCloud3Type => (Effects.SotsbClouds3, 1, (byte)0x64, EffectHandlers.SotsbCloud3Cells),
                CombatMap.SotsbStinkingCloud => (Effects.CotabClouds, 4, (byte)0x28, CotabCloud.Cells1Extended),
                _ => (null!, 0, (byte)0, null!),
            };
            if (cells == 0)
                continue;
            int at = 0;
            while (at < list.Count)
            {
                var k = list[at];
                CotabCloud? next = at + 1 < list.Count ? list[at + 1] : null;
                for (int i = 1; i <= cells; i++)
                {
                    if (x != k.X + CombatTables.DirDx[table[i]] || y != k.Y + CombatTables.DirDy[table[i]] ||
                        k.DispelTried)
                        continue;
                    if (!CotabDispelCloudRoll(lvl, k.Caster))
                    {
                        k.DispelTried = true;
                        continue;
                    }
                    var node = k.Caster.Effects.FirstOrDefault(e => e[0] == id && e[3] >> 4 == k.Index);
                    if (node is not null)
                    {
                        int ki = list.IndexOf(k);
                        if (ki >= 0)
                            next = ki + 1 < list.Count ? list[ki + 1] : null;
                        Effects.RemoveEffect(k.Caster, id, node);
                    }
                }
                int kk = list.IndexOf(k);
                if (kk >= 0)
                    next = kk + 1 < list.Count ? list[kk + 1] : null;
                int ni = next is null ? -1 : list.IndexOf(next);
                at = ni >= 0 ? ni : list.Count;
            }
        }
    }
}
