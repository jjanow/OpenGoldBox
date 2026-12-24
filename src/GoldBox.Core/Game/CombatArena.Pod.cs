using GoldBox.Core.Explore;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's arena builders (<c>tpov_0065</c>, docs/re/pod-combat.md section 2). The 3D arena is Curse's
/// square by square without Curse's square features, on an arena first filled with terrain 0x16; the outdoor arena is
/// PoD's own (open ground 0x45, a river when the global byte 0x32 is set, trees and features of PoD's numbers, the
/// feature class of area kind 15). Dice are <c>count × (random(sides) + 1)</c> (<c>tpov_00e2:1374</c>), drawn in the
/// order written here. The unit's initialiser PoD <c>tpov_0065:1e18</c> is empty (nothing to port).
/// </summary>
public static partial class ArenaBuilder
{
    /// <summary>PoD's open-ground tile (terrain byte 3), which the outdoor arena's trees and features grow on
    /// (<c>tpov_0065:09a1</c>, <c>:0cb6</c>: DS:3EBD + 4t = 0x25).</summary>
    public const byte PodOpenTile = 0x25;

    /// <summary>PoD's outdoor fill (<c>tpov_0065:0e34</c>) and the area kind whose feature class it reads (DS:821E = 15,
    /// <c>:0723</c>: DS:097C[15]).</summary>
    public const byte PodOutdoorFill = 0x45, PodOutdoorKind = 15;

    /// <summary>
    /// PoD <c>tpov_0065:065f</c>: the arena filled with 0x16, then the 13 × 5 squares around the party (dy −2..2 outer,
    /// dx −6..6 inner), each with its four walls (<c>:010f</c> west, north, east, south: <see cref="WallBetween"/>), the
    /// floor and west wall (<c>:0183</c>), the north band (<c>:0228</c>), the north-west corner (<c>:02a5</c>) and the
    /// north-east corner (<c>:047b</c>), PoD's corners (<see cref="CornerNorthWest"/>, <see cref="CornerNorthEast"/>
    /// with <c>pod</c>). No square features and no dice. <paramref name="dqk"/>: Dark Queen's 0x2C397, one corner apart.
    /// </summary>
    public static void BuildDungeonPod(CombatArena arena, AreaMap map, int partyX, int partyY, bool dqk = false) =>
        BuildDungeonPod(arena, map, partyX, partyY, null, dqk);

    /// <summary><paramref name="features"/>: run after each square (square dx, dy, its cell, the north, west and east
    /// walls), for DKoK's marked rooms (<see cref="BuildDungeonDkk"/>).</summary>
    private static void BuildDungeonPod(CombatArena arena, AreaMap map, int partyX, int partyY,
        Action<int, int, int, int, int, int, int>? features, bool dqk = false)
    {
        Array.Fill(arena.Bytes, (byte)0x16, CombatArena.HeaderSize, CombatArena.Width * CombatArena.Height);
        for (int dy = -2; dy <= 2; dy++)
            for (int dx = -6; dx <= 6; dx++)
            {
                int cx = (sbyte)(byte)(partyX + dx), cy = (sbyte)(byte)(partyY + dy);
                int wallW = WallBetween(map, partyY, cx, cy, Facing.West);   // DS:8219
                int wallN = WallBetween(map, partyY, cx, cy, Facing.North);  // DS:8218
                int wallE = WallBetween(map, partyY, cx, cy, Facing.East);   // DS:821A
                int sx = dx, sy = dy;
                void Plot(int i, int j, int terrain) // PoD tpov_0065:0000: one spot, clipped to the arena
                {
                    int x = (sbyte)(byte)(sx * 6 + sy * 5 + 21 + i), y = (sbyte)(byte)(sy * 5 + 10 + j);
                    if (CombatArena.InArena(x, y))
                        arena[x, y] = (byte)(terrain + 1);
                }
                for (int r = 2; r <= 4; r++) // PoD tpov_0065:0183: the floor and the west wall
                    for (int c = 0; c <= 5; c++)
                        Plot(c, r, 22);
                if (wallW == 1)
                    for (int r = 2; r <= 4; r++)
                    {
                        Plot(r - 1, r, 4);
                        Plot(r, r, 3);
                        Plot(r + 1, r, 13);
                    }
                else if (wallW == 3)
                {
                    Plot(1, 2, 8);
                    Plot(5, 4, 0);
                }
                int n0 = wallN == 1 ? 5 : 22, n1 = wallN == 1 ? 10 : 22; // PoD tpov_0065:0228: the north band
                Plot(3, 0, n0);
                Plot(4, 0, n0);
                Plot(3, 1, n1);
                Plot(4, 1, n1);
                CornerNorthWest(map, partyY, cx, cy, wallN, wallW, Plot, pod: true, dqk: dqk);
                CornerNorthEast(map, partyY, cx, cy, wallN, wallE, Plot, cotab: true, pod: true);
                features?.Invoke(dx, dy, cx, cy, wallN, wallW, wallE);
            }
    }

    /// <summary>
    /// PoD <c>tpov_0065:0e34</c>, the arena outdoors: every cell 0x45; the feature class is DS:097C[15]
    /// (<see cref="CombatTables.WildClassOf"/>; DS:821E is set to 15 here, nothing else writes it; Dark Queen 0x2CB2B: DS:5D7B[<paramref name="kind"/>], the global byte $01A2); then the river
    /// (<c>:0803</c>, when <paramref name="river"/>: the global byte 0x32, VM $0033), trees (<c>:09a1</c>) and features
    /// (<c>:0cb6</c>). The global bytes 0xC3 / 0xC4 are read into locals and not used.
    /// </summary>
    public static void BuildOutdoorPod(CombatArena arena, CombatTables t, bool river, Func<ushort, ushort> random,
        bool dqk = false, byte kind = PodOutdoorKind)
    {
        Array.Fill(arena.Bytes, PodOutdoorFill, CombatArena.HeaderSize, CombatArena.Width * CombatArena.Height);
        byte cls = t.WildClassOf(kind);
        if (river)
            PodRiver(arena, random);
        PodTrees(arena, t, cls, random);
        PodFeatures(arena, t, cls, random, dqk);
    }

    /// <summary>
    /// PoD <c>tpov_0065:0803</c>: start column 0x22 − 5d4, moved left until (column + 2) mod 7 = 0; fords = 1. Rows
    /// 0..24 (none once the column is past 49): cell (column) = 0x34; while the column is under 49, 1d20 ≤ fords lays a
    /// ford at column + 1 (<see cref="PodFord"/>, fords back to 1), else fords + 1 and the river's water: column + 1 =
    /// 0x34 + 1d2, + 2 = 0x37 and + 3 = 0x37 (each while the column before it is under 49), + 4 = 0x37 + 1d2 (column +
    /// 3 under 49); then column + 5 = 0x34 when column + 4 is under 49; the column moves right.
    /// </summary>
    private static void PodRiver(CombatArena a, Func<ushort, ushort> random)
    {
        int col = (sbyte)(byte)(0x22 - FightRules.Dice(random, 5, 4));
        while ((col + 2) % 7 > 0)
            col = (sbyte)(byte)(col - 1);
        int fords = 1;
        for (int row = 0; row <= 0x18; row++)
        {
            if (col > 0x31)
                continue;
            a[col, row] = 0x34;
            if (col < 0x31)
            {
                if (FightRules.Dice(random, 1, 20) <= fords)
                {
                    PodFord(a, row, col + 1, random);
                    fords = 1;
                }
                else
                {
                    fords = (byte)(fords + 1);
                    a[col + 1, row] = (byte)(0x34 + FightRules.Dice(random, 1, 2));
                    if (col + 1 < 0x31)
                        a[col + 2, row] = 0x37;
                    if (col + 2 < 0x31)
                        a[col + 3, row] = 0x37;
                    if (col + 3 < 0x31)
                        a[col + 4, row] = (byte)(0x37 + FightRules.Dice(random, 1, 2));
                }
            }
            if (col + 4 < 0x31)
                a[col + 5, row] = 0x34;
            col = (sbyte)(byte)(col + 1);
        }
    }

    /// <summary>PoD <c>tpov_0065:073e</c>, a ford at (<paramref name="c"/>, <paramref name="row"/>): 0x3A; while
    /// <paramref name="c"/> is under 49, <paramref name="c"/> + 1 = 0x3A + 1d2, then + 2 = 0x3A + 1d2 (c + 1 under 49) and
    /// + 3 = 0x3D (c + 2 under 49).</summary>
    private static void PodFord(CombatArena a, int row, int c, Func<ushort, ushort> random)
    {
        a[c, row] = 0x3A;
        if (c >= 0x31)
            return;
        a[c + 1, row] = (byte)(0x3A + FightRules.Dice(random, 1, 2));
        if (c + 1 < 0x31)
            a[c + 2, row] = (byte)(0x3A + FightRules.Dice(random, 1, 2));
        if (c + 2 < 0x31)
            a[c + 3, row] = 0x3D;
    }

    /// <summary>
    /// PoD <c>tpov_0065:09a1</c>: none with class bit 0x80. Otherwise density 5, −3 with bit 2, −3 with 4, +2 with 0x40,
    /// +5 with 8 (signed; negative becomes 1). Columns 0..49 outer, rows 1..24 inner: a cell of tile 0x25 with tile 0x25
    /// above rolls 1d100 ≤ density (only then); a second 1d100 above the density makes a tall tree (the cell above 0x1F
    /// + 1d5, the cell 0x24 + 1d5), else a small one (the cell 0x29 + 1d2). Curse's <c>tpov_005d:0b0b</c> with PoD's
    /// numbers.
    /// </summary>
    private static void PodTrees(CombatArena a, CombatTables t, byte cls, Func<ushort, ushort> random)
    {
        if ((cls & 0x80) != 0)
            return;
        sbyte dens = 5;
        if ((cls & 2) != 0) dens = (sbyte)(dens - 3);
        if ((cls & 4) != 0) dens = (sbyte)(dens - 3);
        if ((cls & 0x40) != 0) dens = (sbyte)(dens + 2);
        if ((cls & 8) != 0) dens = (sbyte)(dens + 5);
        if (dens < 0) dens = 1;
        for (int col = 0; col <= 0x31; col++)
            for (int row = 1; row <= 0x18; row++)
            {
                if (t.Tile(a[col, row]) != PodOpenTile || t.Tile(a[col, row - 1]) != PodOpenTile
                    || FightRules.Dice(random, 1, 100) > dens)
                    continue;
                if (FightRules.Dice(random, 1, 100) > dens)
                {
                    a[col, row - 1] = (byte)(0x1F + FightRules.Dice(random, 1, 5));
                    a[col, row] = (byte)(0x24 + FightRules.Dice(random, 1, 5));
                }
                else
                    a[col, row] = (byte)(0x29 + FightRules.Dice(random, 1, 2));
            }
    }

    /// <summary>
    /// PoD <c>tpov_0065:0cb6</c>: a score of 50, +10 with class bit 0x10, +30 with 0x20, +20 with 0x40, −10 with 4, −20
    /// with 2, −50 with 0x80 picks the odds (a, b, c, d, e): −30..9 (0, 0, 0, 30, 15), 10..29 (0, 1, 5, 20, 10), 30..69
    /// (0, 2, 5, 10, 5), 70..89 (10, 2, 10, 10, 1), 90..110 (15, 5, 15, 10, 1); another score places none. Columns 0..49
    /// outer, rows 0..24 inner: every cell of tile 0x25 gets <see cref="PodFeature"/>.
    /// </summary>
    internal static void PodFeatures(CombatArena a, CombatTables t, byte cls, Func<ushort, ushort> random, bool dqk)
    {
        int score = 50;
        if ((cls & 0x10) != 0) score += 10;
        if ((cls & 0x20) != 0) score += 30;
        if ((cls & 0x40) != 0) score += 20;
        if ((cls & 4) != 0) score -= 10;
        if ((cls & 2) != 0) score -= 20;
        if ((cls & 0x80) != 0) score -= 50;
        (int, int, int, int, int)? odds = score switch
        {
            >= -30 and <= 9 => (0, 0, 0, 30, 15),
            >= 10 and <= 29 => (0, 1, 5, 20, 10),
            >= 30 and <= 69 => (0, 2, 5, 10, 5),
            >= 70 and <= 89 => (10, 2, 10, 10, 1),
            >= 90 and <= 110 => (15, 5, 15, 10, 1),
            _ => null,
        };
        if (odds is not { } o)
            return;
        for (int col = 0; col <= 0x31; col++)
            for (int row = 0; row <= 0x18; row++)
                if (t.Tile(a[col, row]) == PodOpenTile)
                    PodFeature(a, col, row, o.Item1, o.Item2, o.Item3, o.Item4, o.Item5, random, dqk);
    }

    /// <summary>
    /// PoD <c>tpov_0065:0b38</c>, one cell: r = 1d100; r ≤ a → 0x31 + 1d2; ≤ a + b → 0x2C; ≤ a + b + 1 → 0x2C + 1d5;
    /// ≤ a + b + c + d → 0x44; ≤ a + b + c + d + e → 0x3D + 1d6; above all of them the cell stays. (The third test adds 1,
    /// not c, as the program does.)
    /// </summary>
    private static void PodFeature(CombatArena a, int col, int row, int pa, int pb, int pc, int pd, int pe,
        Func<ushort, ushort> random, bool dqk)
    {
        int r = FightRules.Dice(random, 1, 100);
        if (r <= pa)
            a[col, row] = (byte)(0x31 + FightRules.Dice(random, 1, 2));
        else if (r <= pa + pb + (dqk ? 1 : 0)) // Dark Queen 0x2C9D3 adds the 1 here too: its third branch is dead
            a[col, row] = 0x2C;
        else if (r <= pa + pb + 1)
            a[col, row] = (byte)(0x2C + FightRules.Dice(random, 1, 5));
        else if (r <= pa + pb + pc + pd)
            a[col, row] = 0x44;
        else if (r <= pa + pb + pc + pd + pe)
            a[col, row] = (byte)(0x3D + FightRules.Dice(random, 1, 6));
    }
}
