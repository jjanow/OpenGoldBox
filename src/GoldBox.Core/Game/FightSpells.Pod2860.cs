using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Pools of Darkness v1.10: the spell routines of tpov_00bb that work on the combat map and were left by the s176 lanes
// (docs/re/pod-spells.md sections 5 and 7; s185 lane C): the clouds :2860 (this file), Haste / Slow's :35bd, Dimension
// Door :45ec, 124's :5eb8 and 126's :62b4 (FightSpells.Pod35bd.cs, .Pod45ec.cs, .Pod5eb8.cs, .Pod62b4.cs). Confirmed in a
// fight by tools/scripts/pod_spell_fight_c_oracle.py (PodSpellFightCTests).
public sealed partial class FightSpells
{
    /// <summary>PoD: the routines (tpov_00bb offsets) <see cref="PodMapRoutine"/> runs.</summary>
    public static readonly HashSet<ushort> PodMapRoutines = [0x2860, 0x36EC, 0x3AA1, 0x45EC, 0x5EB8, 0x62B4];

    /// <summary>The routines of <see cref="PodMapRoutines"/>; false for any other.</summary>
    private bool PodMapRoutine(ushort r, int spell, EclCharacter caster)
    {
        var cur = Current ?? caster;
        switch (r)
        {
            case 0x2860: // PoD tpov_00bb:2860 34, 91, 101
                PodCloud(spell, cur);
                return true;
            case 0x36EC: // PoD tpov_00bb:36ec 48 Haste: :35bd(0x2A, the caster's side 0x1EF, CS:36E2)
                PodOneSideRate(spell, 0x2A, cur[0x1EF], caster);
                return true;
            case 0x3AA1: // PoD tpov_00bb:3aa1 55 Slow: :35bd(0x27, the other side tpov_00ec:29f3, CS:3A97)
                PodOneSideRate(spell, 0x27, cur[0x1EF] == 0 ? (byte)1 : (byte)0, caster);
                return true;
            case 0x45EC: // PoD tpov_00bb:45ec 83 Dimension Door
                PodDimensionDoor(spell, cur);
                return true;
            case 0x5EB8: // PoD tpov_00bb:5eb8 124
                PodFourBursts(spell, cur);
                return true;
            case 0x62B4: // PoD tpov_00bb:62b4 126
                PodGate(spell, cur);
                return true;
        }
        return false;
    }

    /// <summary>
    /// PoD <c>tpov_00bb:2860</c>, the clouds of 34 (Stinking Cloud: 4 cells, square type 0x1D), 91 (Cloudkill: 9 cells,
    /// 0x1C) and 101 (Blade Barrier: 4 cells, 0x1B). One routine for the three (Curse had two, <c>tpov_00c2:27eb</c> /
    /// <c>:4f95</c>), and no effect on the caster (Curse's 0x28 / 0x5B with the cloud number): the cloud ends by its
    /// rounds. A zeroed 0x1F-byte node (GetMem): the caster DS:9CEE, the aimed square DS:AE5B / AE5C (+0x1A / +0x1B),
    /// the casting level <c>tpov_00ec:2d90</c>(DS:A7D5, cap 1) at +0x1D and as the rounds left +0x1C (101: × 3, a byte; counted down by <c>tpov_00e2:237b</c>), the
    /// square type +0x1E. For each cell i = 1..count (DS:53E5 + i the direction from the square,
    /// <see cref="CombatMap.PodCloudCells"/>: the square, then east, south-east, south and on round): a cell off the
    /// map (x outside 0..49, y outside 0..24, signed) is not used and keeps its slot 0. Else the slot standing there
    /// (<c>tpov_0135:060f</c>), 0 when an earlier cell already had it; the ground under it
    /// (<c>tpov_0135:14a9</c>, <see cref="CombatMap.GroundPod"/>: under an older cloud its kept ground) kept at
    /// +7 + i; used (+0x10 + i) when that ground is not 0 and its move cost (DS:3EBA) is below 0xFF, and then the
    /// arena cell gets the square type. The node goes at the head of the cloud list DS:AE5D
    /// (<see cref="CombatMap.PodClouds"/>); the view redrawn on the aim (<c>tpov_0135:0a4d</c>, display); then each cell's
    /// slot above 0 gets the terrain check <c>tpov_00e2:0caf</c>(creature, save 1, end of round 0)
    /// (<see cref="EffectHandlers.TerrainPod(EclCharacter, FightState, bool, bool)"/>). No message.
    /// </summary>
    private void PodCloud(int spell, EclCharacter cur)
    {
        if (_fight?.Geometry is not CombatMap map)
        {
            Diag("(b) a host without that part (play wires it): PoD's cloud tpov_00bb:2860 needs the combat map; skipped");
            return;
        }
        int count;
        byte type;
        switch (spell)
        {
            case 0x22: count = 4; type = CombatMap.PodStinkingCloud; break;
            case 0x5B: count = 9; type = CombatMap.PodCloudkill; break;
            case 0x65: count = 4; type = CombatMap.PodBladeBarrier; break;
            default:
                // the program leaves the count an unset stack byte: only 34, 91 and 101 share the routine (rule (b))
                Diag($"PoD tpov_00bb:2860 with spell {spell}: not a cloud; skipped");
                return;
        }
        byte level = PodCasterLevel(Current, Table[spell].CastClass, UsingItem, cap: true);
        var cloud = new CotabCloud
        {
            Caster = cur, X = (sbyte)(byte)Aim.X, Y = (sbyte)(byte)Aim.Y, PodLevel = level,
            PodRounds = spell == 0x65 ? (byte)(level * 3) : level, PodTerrain = type,
        };
        var slots = new int[10];
        for (int i = 1; i <= count; i++)
        {
            int dir = CombatMap.PodCloudCells[i];
            int x = cloud.X + CombatTables.DirDx[dir], y = cloud.Y + CombatTables.DirDy[dir];
            if (x < 0 || x > 0x31 || y < 0 || y > 0x18)
                continue; // not used (the node was zeroed)
            int slot = map.Contents(x, y).Slot;
            for (int j = 1; j < i; j++)
                if (slots[j] == slot)
                    slot = 0;
            slots[i] = slot;
            byte ground = map.GroundPod(x, y);
            cloud.Under[i] = ground;
            cloud.Used[i] = ground > 0 && map.Tables.Cost(ground) < 0xFF;
            if (cloud.Used[i])
            {
                cloud.Shown[i] = map.Arena[x, y];
                map.Arena[x, y] = type;
            }
        }
        map.PodClouds.Insert(0, cloud);
        for (int i = 1; i <= count; i++)
            if (slots[i] > 0 && map.SlotCreature(slots[i]) is { } c)
            {
                PodTerrainSeen?.Invoke(c);
                Effects.TerrainPod(c, F, endOfRound: false, save: true);
            }
    }

    /// <summary>[Test seam] Each terrain check <c>tpov_00e2:0caf</c> the clouds call (the fight oracle logs them).</summary>
    internal Action<EclCharacter>? PodTerrainSeen { get; set; }
}
