using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>Champions of Krynn v1.2's rules on the combat map where they are not Curse's (<see cref="FightKit.Cok"/>).</summary>
public sealed partial class CombatMap
{
    /// <summary>CoK's map rules (<see cref="FightKit.Cok"/>).</summary>
    public bool Cok { get; init; }

    /// <summary>Death Knights of Krynn v1.10 (backlog step 5): set together with <see cref="Cok"/>, whose routines run where the
    /// two programs agree; a test for a Death Knights difference comes before the Champions one.</summary>
    public bool Dkk { get; init; }

    /// <summary>The terrain CoK's probe <c>tpov_0116:0c9d</c> flags second (<see cref="CotabProbe.Has1C"/>) where
    /// Curse's <c>tpov_0121:0d04</c> flags 0x1C; 0x1C then counts by its move cost. No spell lays 0x1D: it is
    /// the acid pool of a dying creature (handler 70, <see cref="EffectHandlers.CokPoolType"/>; CoK's Stinking Cloud lays
    /// 0x1E with body 0x1F, <c>tpov_00ba:29de</c>; Curse's Cloudkill has no CoK partner).</summary>
    public const int CokProbeSecond = 0x1D;

    /// <summary>
    /// CoK's round start <c>tpov_0088:0000</c>: cast allowed (+1) = 0 when the probe <c>tpov_0116:0c9d</c>(creature, 8,
    /// ...) flags terrain 0x1E (Stinking Cloud, <c>tpov_00ba:29de</c>) under the creature. The round start passes one
    /// byte for both the slot and the terrain (as SotSB's <see cref="CastBlockedSotsb"/>), so a slot stored reads back
    /// as the terrain in the next cell's test: the probe's walk is kept here with that shared byte
    /// (<c>cok_c3_map_oracle.py</c> "cast", CokCombatMapProgramTests).
    /// </summary>
    public bool CastBlockedCok(EclCharacter c)
    {
        byte shared = 0x17; // slot := 0, then terrain := 0x17 into the same byte
        byte best = 1;
        bool has1E = false;
        int me = Slot(c);
        int x = (sbyte)_x[me], y = (sbyte)_y[me];
        int size = me == 0 ? SlotCount : _size[me];
        for (int i = 0; i < IconCells; i++)
        {
            if (!IconCell(size, i, out int dx, out int dy))
                continue;
            var (s, t) = Contents(x + dx + CombatTables.DirDx[CombatTables.Center], y + dy + CombatTables.DirDy[CombatTables.Center]);
            if (s == me)
                s = 0;
            if (s != 0)
                shared = (byte)s;
            if (t == 0 || shared == 0)
                shared = 0;
            else if (t == 0x1E)
                has1E = true;
            else if (t != CokProbeSecond && best <= Tables.Cost(t)) // 0x1D sets the other flag
            {
                best = Tables.Cost(t);
                shared = (byte)t;
            }
        }
        return has1E;
    }
}

public static partial class ArenaBuilder
{
    /// <summary>CoK's wilderness class index (<c>tpov_005e:0fc8</c>: DS:45EC = 15, whatever the area; Curse's
    /// <c>tpov_005d:0fc8</c> reads the area kind). <see cref="CombatTables.WildClassOf"/> then reads CoK's table DS:0432.
    /// The rest of CoK's arena is Curse's code on CoK's tables (CokArenaProgramTests, cok_arena_oracle.py).</summary>
    public const int CokWildKind = 15;
}
