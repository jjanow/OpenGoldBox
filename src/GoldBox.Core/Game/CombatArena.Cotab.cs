using GoldBox.Core.Explore;

namespace GoldBox.Core.Game;

/// <summary>
/// Curse of the Azure Bonds' arena builders (v1.3 <c>tpov_005d</c>, docs/re/cotab-fight.md "The arena"). The dungeon
/// arena is PoR's square by square with three changes: the south wall is read too, the north-east corner has one more
/// case, and each square may get Curse's own features (<c>:00d3</c>) instead of PoR's rare features over the whole
/// arena. The wilderness arena is Curse's own: no terrain map, a feature class per area kind, Curse's terrain numbers.
/// Dice are <c>count × (random(sides) + 1)</c> (<c>tpov_00e3:1381</c>), drawn in the order written here.
/// </summary>
public static partial class ArenaBuilder
{
    /// <summary>
    /// <c>tpov_005d:08cd</c>: the 13 × 5 squares around the party (dy −2..2 outer, dx −6..6 inner), each as
    /// <see cref="BuildDungeon"/> draws it (floor and west wall <c>:03fc</c>, north band <c>:04a1</c>, north-west corner
    /// <c>:051e</c>, north-east corner <c>:06f6</c> with Curse's extra case), then <see cref="CotabSquareFeatures"/>
    /// with the square's event-plane bit 0x40 (<c>tpov_0116:07a5</c>: <see cref="AreaMap.Event"/>, 0 off the map
    /// while the script is 0 or 10); Gateway (<paramref name="gtsf"/>) marks a square by the event byte 0x80, and has no
    /// features under water (<paramref name="noFeatures"/>). No rare features afterwards (PoR's 0xC5D1 has no counterpart on this path).
    /// </summary>
    public static void BuildDungeonCotab(CombatArena arena, CombatTables t, AreaMap map, int partyX, int partyY,
        Func<ushort, ushort> random, bool gtsf = false, bool noFeatures = false)
    {
        for (int dy = -2; dy <= 2; dy++)
            for (int dx = -6; dx <= 6; dx++)
            {
                int cx = (sbyte)(byte)(partyX + dx), cy = (sbyte)(byte)(partyY + dy);
                int wallW = WallBetween(map, partyY, cx, cy, Facing.West);   // DS:4A27
                int wallN = WallBetween(map, partyY, cx, cy, Facing.North);  // DS:4A26
                int wallE = WallBetween(map, partyY, cx, cy, Facing.East);   // DS:4A28
                int wallS = WallBetween(map, partyY, cx, cy, Facing.South);  // DS:4A29
                int sx = dx, sy = dy;
                void Plot(int i, int j, int terrain)
                {
                    int x = (sbyte)(byte)(sx * 6 + sy * 5 + 21 + i), y = (sbyte)(byte)(sy * 5 + 10 + j);
                    if (CombatArena.InArena(x, y))
                        arena[x, y] = (byte)(terrain + 1);
                }
                for (int r = 2; r <= 4; r++)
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
                int n0 = wallN == 1 ? 5 : 22, n1 = wallN == 1 ? 10 : 22;
                Plot(3, 0, n0);
                Plot(4, 0, n0);
                Plot(3, 1, n1);
                Plot(4, 1, n1);
                CornerNorthWest(map, partyY, cx, cy, wallN, wallW, Plot);
                CornerNorthEast(map, partyY, cx, cy, wallN, wallE, Plot, cotab: true);
                if (noFeatures)
                    continue; // Gateway under water
                bool marked = gtsf ? map.Event(cx, cy) == 0x80 : (map.Event(cx, cy) & 0x40) != 0; // Gateway tpov_0123:0a6a; DS:4A2D
                CotabSquareFeatures(arena, t, dx, dy, marked, wallN, wallW, wallE, wallS, random);
            }
    }

    /// <summary>
    /// <c>tpov_005d:00d3</c>, one square of the dungeon arena. The square counts as a room (DS:4A2E) when it has a solid
    /// wall (kind 1) on some side, no door face (kind 3) on any, and its solid walls are not only the north and south
    /// pair nor only the east and west pair (a corridor). Then for the six spots (2..3, 2..4) of the square's block: a
    /// cell inside the arena whose tile is 22, on a marked square (event bit 0x40) that is a room, rolls 1d10 (only
    /// when all of that holds); under 6 it becomes terrain 0x1A and each of its four neighbours (DS:034B / 034F steps)
    /// inside the arena with tile 22 rolls 1d10, under 10 becoming 0x1B. These are the cell's byte itself (no + 1).
    /// </summary>
    private static void CotabSquareFeatures(CombatArena arena, CombatTables t, int dx, int dy, bool marked,
        int wallN, int wallW, int wallE, int wallS, Func<ushort, ushort> random)
    {
        bool anySolid = wallN == 1 || wallE == 1 || wallS == 1 || wallW == 1;
        bool notNsOnly = wallN != 1 || wallS != 1 || (wallE == 1 && wallW == 1);
        bool notEwOnly = wallE != 1 || wallW != 1 || (wallN == 1 && wallS == 1);
        bool noDoor = wallN != 3 && wallE != 3 && wallS != 3 && wallW != 3;
        bool room = anySolid && notNsOnly && notEwOnly && noDoor;
        for (int i = 2; i <= 3; i++)
            for (int j = 2; j <= 4; j++)
            {
                int x = (sbyte)(byte)(dx * 6 + dy * 5 + 21 + i + j), y = (sbyte)(byte)(dy * 5 + 10 + j);
                if (!CombatArena.InArena(x, y) || t.Tile(arena[x, y]) != 22 || !marked || !room
                    || FightRules.Dice(random, 1, 10) >= 6)
                    continue;
                arena[x, y] = 0x1A;
                for (int k = 1; k <= 4; k++)
                {
                    int nx = (sbyte)(byte)(t.FeatureStepX(k) + x), ny = (sbyte)(byte)(t.FeatureStepY(k) + y);
                    if (CombatArena.InArena(nx, ny) && t.Tile(arena[nx, ny]) == 22 && FightRules.Dice(random, 1, 10) < 10)
                        arena[nx, ny] = 0x1B;
                }
            }
    }

    // ---- Curse's wilderness ---------------------------------------------------------------------------------------

    /// <summary>
    /// <c>tpov_005d:0fc8</c>, the arena outdoors: every cell 23 (open ground); the feature class is DS:0354[kind]
    /// (<see cref="CombatTables.WildClassOf"/>) for the area kind <paramref name="kind"/> (the byte at area offset 0x342,
    /// VM $4CA1, which the overland scripts set); then the river (<c>:0a00</c>), trees (<c>:0b0b</c>) and features
    /// (<c>:0e4a</c>), each drawing in that order. No rare features.
    /// </summary>
    /// <param name="cok">CoK's <c>tpov_005e:0fc8</c>: the same code with CoK's tall trees (<see cref="CotabTrees"/>);
    /// its caller passes <see cref="CokWildKind"/>.</param>
    public static void BuildWildernessCotab(CombatArena arena, CombatTables t, int kind, Func<ushort, ushort> random,
        bool cok = false)
    {
        Array.Fill(arena.Bytes, Floor, CombatArena.HeaderSize, CombatArena.Width * CombatArena.Height);
        byte cls = t.WildClassOf(kind & 0xFF);
        CotabRiver(arena, cls, random);
        CotabTrees(arena, t, cls, random, cok);
        CotabFeatures(arena, t, cls, random);
    }

    /// <summary>
    /// <c>:0a00</c>: a river on 1d100 ≤ 35 with class bit 0x20, ≤ 75 with bit 0x10 (else ≤ 0: none, the roll still
    /// made). Start column 34 − 5d4, moved left until (column + 2) mod 7 = 0. Rows 0–24: while the column is under 50,
    /// cell (column, row) = 0x3B + 1d2, and when the column is under 49 cell (column + 1, row) = 0x3D + 1d2; then on
    /// 1d20 = 1 a ford (<c>:09ac</c>: 0x40 at (column + 1, row) and 0x41 at (column + 1, row + 1), the second below row
    /// 24 only, both for a column under 49 only); the column moves right. No ford is forced.
    /// </summary>
    private static void CotabRiver(CombatArena a, byte cls, Func<ushort, ushort> random)
    {
        int thresh = 0;
        if ((cls & 0x20) != 0) thresh = 0x23;
        if ((cls & 0x10) != 0) thresh = 0x4B;
        if (FightRules.Dice(random, 1, 100) > thresh)
            return;
        int col = (sbyte)(byte)(0x22 - FightRules.Dice(random, 5, 4));
        while ((col + 2) % 7 > 0)
            col = (sbyte)(byte)(col - 1);
        for (int row = 0; row <= 24; row++)
        {
            if (col >= 50)
                continue;
            Set(a, col, row, (byte)(0x3B + FightRules.Dice(random, 1, 2)));
            if (col < 49)
                Set(a, col + 1, row, (byte)(0x3D + FightRules.Dice(random, 1, 2)));
            if (FightRules.Dice(random, 1, 20) == 1)
            {
                if (col < 49)
                    Set(a, col + 1, row, 0x40);
                if (row < 24 && col < 49)
                    Set(a, col + 1, row + 1, 0x41);
            }
            col = (sbyte)(byte)(col + 1);
        }
    }

    /// <summary>
    /// <c>:0b0b</c>: none with class bit 0x80. Otherwise density 10 %, 5 % with bit 2, then −2 with bit 4, +5 with 0x40,
    /// +10 with 8 (a negative result becomes 1). Columns 0–49 outer, rows 1–24 inner: a cell of tile 22 with tile 22
    /// above rolls 1d100 ≤ density (only then); a second 1d100 above the density makes a tall tree (the cell above
    /// 0x1F + 1d5, the cell 0x24 + 1d5), else a small one (the cell 0x29 + 1d2). CoK's <c>tpov_005e:0b0b</c>
    /// (<paramref name="cok"/>): a tall tree is the cell above 0x1F + 1d6 and the cell 0x25 + 1d4 (its three constants).
    /// </summary>
    private static void CotabTrees(CombatArena a, CombatTables t, byte cls, Func<ushort, ushort> random, bool cok)
    {
        if ((cls & 0x80) != 0)
            return;
        sbyte dens = 10;
        if ((cls & 2) != 0) dens = 5;
        if ((cls & 4) != 0) dens = (sbyte)(dens - 2);
        if ((cls & 0x40) != 0) dens = (sbyte)(dens + 5);
        if ((cls & 8) != 0) dens = (sbyte)(dens + 10);
        if (dens < 0) dens = 1;
        for (int col = 0; col <= 49; col++)
            for (int row = 1; row <= 24; row++)
            {
                if (t.Tile(a[col, row]) != 22 || t.Tile(a[col, row - 1]) != 22 || FightRules.Dice(random, 1, 100) > dens)
                    continue;
                if (FightRules.Dice(random, 1, 100) > dens)
                {
                    a[col, row - 1] = (byte)(0x1F + FightRules.Dice(random, 1, (byte)(cok ? 6 : 5)));
                    a[col, row] = (byte)((cok ? 0x25 : 0x24) + FightRules.Dice(random, 1, (byte)(cok ? 4 : 5)));
                }
                else
                    a[col, row] = (byte)(0x29 + FightRules.Dice(random, 1, 2));
            }
    }

    /// <summary>
    /// <c>:0e4a</c>: a score of 50, 60 with class bit 0x10, then +30 with 0x20, +20 with 0x40, −10 with 4, −20 with 2,
    /// −50 with 0x80, picks the odds of five feature kinds; columns 0–49 outer, rows 0–24 inner, every cell of tile 22
    /// gets <see cref="CotabFeature"/> with the score's odds: −30..9 (15, 30, 0, 0, 0), 10..29 (10, 20, 5, 1, 0),
    /// 30..69 (5, 10, 5, 2, 0), 70..89 (1, 10, 10, 2, 10), 90..110 (1, 10, 15, 5, 15); another score places none.
    /// </summary>
    private static void CotabFeatures(CombatArena a, CombatTables t, byte cls, Func<ushort, ushort> random)
    {
        int score = 50;
        if ((cls & 0x10) != 0) score = 60;
        if ((cls & 0x20) != 0) score += 30;
        if ((cls & 0x40) != 0) score += 20;
        if ((cls & 4) != 0) score -= 10;
        if ((cls & 2) != 0) score -= 20;
        if ((cls & 0x80) != 0) score -= 50;
        (int, int, int, int, int)? odds = score switch
        {
            >= -30 and <= 9 => (15, 30, 0, 0, 0),
            >= 10 and <= 29 => (10, 20, 5, 1, 0),
            >= 30 and <= 69 => (5, 10, 5, 2, 0),
            >= 70 and <= 89 => (1, 10, 10, 2, 10),
            >= 90 and <= 110 => (1, 10, 15, 5, 15),
            _ => null,
        };
        if (odds is not { } o)
            return;
        for (int col = 0; col <= 49; col++)
            for (int row = 0; row <= 24; row++)
                if (t.Tile(a[col, row]) == 22)
                    CotabFeature(a, col, row, o.Item1, o.Item2, o.Item3, o.Item4, o.Item5, random);
    }

    /// <summary>
    /// <c>:0ca2</c>, one cell: r = 1d100 against the running sums of the odds, last argument first: r ≤ p5 →
    /// 0x39 + 1d2; ≤ p5 + p4 → 0x2F + 1d2; ≤ … + p3 → 0x2B + 1d4; ≤ … + p2 → 0x36 + 1d3; ≤ … + p1 → 0x31 + 1d4;
    /// above all of them the cell stays.
    /// </summary>
    private static void CotabFeature(CombatArena a, int col, int row, int p1, int p2, int p3, int p4, int p5,
        Func<ushort, ushort> random)
    {
        int r = FightRules.Dice(random, 1, 100);
        if (r <= p5)
            a[col, row] = (byte)(0x39 + FightRules.Dice(random, 1, 2));
        else if (r <= p5 + p4)
            a[col, row] = (byte)(0x2F + FightRules.Dice(random, 1, 2));
        else if (r <= p5 + p4 + p3)
            a[col, row] = (byte)(0x2B + FightRules.Dice(random, 1, 4));
        else if (r <= p5 + p4 + p3 + p2)
            a[col, row] = (byte)(0x36 + FightRules.Dice(random, 1, 3));
        else if (r <= p5 + p4 + p3 + p2 + p1)
            a[col, row] = (byte)(0x31 + FightRules.Dice(random, 1, 4));
    }
}
