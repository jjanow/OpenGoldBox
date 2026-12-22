using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// s227 lane P: CoK's terrain routine tpov_00db:0dc3 (Curse's tpov_00e3:0e47), and the status-10 test the CoK damage
// routines make before a creature leaves the map.
public sealed partial class EffectHandlers
{
    /// <summary>
    /// CoK's terrain <c>tpov_00db:0dc3(moved, c)</c>, for a creature in play; the cells under it are read with CoK's probe
    /// in place (<see cref="CombatMap.ProbeCotab"/>, direction 8): one of 0x1E (Stinking Cloud) and one of 0x1D.
    /// <list type="number">
    /// <item>On 0x1E and <paramref name="moved"/>, not undead (+0xDA = 0), without effects 0x1F and 0x63: a saving throw
    /// (type 0, modifier 0). The current creature becomes the cloud's caster for the call
    /// (<see cref="CotabCloudCaster"/>, CoK's <c>:0c95</c> on DS:7111). Failed: nausea 0x1F for 1d4 + 1 minutes, then its
    /// handler with the record found. Saved: coughing 0x1E, also for 1d4 + 1 minutes (Curse: 1 minute), and the handler
    /// of 0x1E with a nil record (the out pointer of the 0x63 search, not found).</item>
    /// <item>Then, on 0x1D and whether it moved or not: 1d6 damage (<c>:1261</c>, <c>:1db7</c>(c, damage, 0, 0): no
    /// save). No spell lays 0x1D: it is the acid pool a dying creature leaves (handler 70, <see cref="CokPoolType"/>).
    /// Curse's poison and death test of its second cloud (0x1C) is gone.</item>
    /// </list>
    /// </summary>
    private void TerrainCok(EclCharacter c, bool moved)
    {
        if (c[InPlay] == 0)
            return;
        var calls = CotabTerrainCalls ?? this;
        if (Map is not { } map)
        {
            if (InCombat)
                Diag("(b) a host without that part (play wires it): CoK terrain check needs the combat map; skipped");
            return;
        }
        var probe = map.ProbeCotab(c, CombatTables.Center);
        if (probe.Has1E && moved && c.Record[CokUndeadByte] == 0 && FindEffect(c, 0x1F) is null &&
            FindEffect(c, 0x63) is null)
        {
            bool saved = calls.Save(c, 0, 0);
            var current = F.Current;
            var (x, y) = map.Position(c);
            F.Current = CotabCloudCaster(x, y);
            ushort minutes = (ushort)(Dice(1, 4) + 1);
            if (saved)
            {
                calls.AddWithMessage(c, 0x1E, minutes, 0xFF, false, 0, saved, EffectEvent.Coughing, EffectTexts.Coughs);
                if (FindEffect(c, 0x1E) is not null)
                    calls.Handler(0x1E, c, null);
            }
            else
            {
                calls.AddWithMessage(c, 0x1F, minutes, 0xFF, false, 0, saved, EffectEvent.EffectGained, EffectTexts.Nausea);
                if (FindEffect(c, 0x1F) is { } node)
                    calls.Handler(0x1F, c, node);
            }
            F.Current = current;
        }
        if (probe.Has1C) // CoK's probe flags 0x1D here (CombatMap.CokProbeSecond)
            NonWeaponDamage(c, DamageDiceRoll(1, 6), 0, false);
    }

    /// <summary>+0xDA of the CoK record, the undead index (0 = not undead), read by <c>tpov_00db:0dc3</c>.</summary>
    private const int CokUndeadByte = 0xDA;

    /// <summary>
    /// The last test before a dropped creature leaves the map: still out of play and, in CoK, not waiting for its death
    /// throes (status 10; <c>tpov_00db:00eb</c>, <c>:1db7</c>, the weapon hit <c>tpov_0088:033e</c>). Such a creature stays
    /// on its square until <see cref="Fight.RunCokDeathThroes"/> has hurt its neighbours.
    /// </summary>
    internal static bool LeavesMap(EclCharacter c, bool cok) =>
        c[InPlay] == 0 && !(cok && c[Status] == Fight.CokStatusDeathThroes);
}
