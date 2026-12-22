using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>Death Knights of Krynn v1.10's rules on the combat map where they are not Champions' (<see cref="Dkk"/>).</summary>
public sealed partial class CombatMap
{
    /// <summary>The squares the probe <c>tpov_0102:0e33</c> flags: a Stinking Cloud (Champions 0x1E) and the second cloud
    /// (Champions 0x1D).</summary>
    public const int DkkCloud = 0x1D, DkkSecondCloud = 0x1C;

    /// <summary>
    /// The probe <c>tpov_0102:0e33</c>: Champions' walk (<c>tpov_0116:0c9d</c>, <see cref="ProbeCotab"/>) with its own cloud
    /// squares, and a cloud square also counts for the terrain by its move cost (Champions leaves it out).
    /// </summary>
    private CotabProbe ProbeDkk(EclCharacter c, int dir)
    {
        int other = 0, terrain = 0x17, best = 1;
        bool cloud = false, second = false;
        int slot = Slot(c);
        int x = (sbyte)_x[slot], y = (sbyte)_y[slot];
        for (int i = 0; i < IconCells; i++)
        {
            if (!IconCell(_size[slot], i, out int dx, out int dy))
                continue;
            var (s, t) = Contents(x + dx + CombatTables.DirDx[dir], y + dy + CombatTables.DirDy[dir]);
            if (s != slot && s != 0)
                other = s;
            cloud |= t == DkkCloud;
            second |= t == DkkSecondCloud;
            if (t == 0 || terrain == 0)
                terrain = 0;
            else if (best <= Tables.Cost(t))
            {
                best = Tables.Cost(t);
                terrain = t;
            }
        }
        return new CotabProbe(other, terrain, cloud, second);
    }

    /// <summary>The ground under a square (<c>tpov_0102:152e</c>): the square; under a cloud (0x1C, 0x1D) what the last cloud
    /// cell of the list lying there covered (<see cref="PodClouds"/>); under a body what the last body covered. Read at the
    /// fight's start and when a creature falls (<c>:0fbd</c>, <see cref="Downed"/>).</summary>
    public byte GroundDkk(int x, int y)
    {
        byte t = Arena[x, y];
        if (t is DkkCloud or DkkSecondCloud)
        {
            foreach (var cl in PodClouds)
                for (int i = 1; i <= 9; i++)
                    if (cl.Used[i] && (sbyte)(byte)cl.X + CombatTables.DirDx[PodCloudCells[i]] == x &&
                        (sbyte)(byte)cl.Y + CombatTables.DirDy[PodCloudCells[i]] == y)
                        t = cl.Under[i];
        }
        else if (t == ArenaBuilder.Body)
            foreach (var b in Bodies)
                if (b is not null && (byte)b.X == (byte)x && (byte)b.Y == (byte)y)
                    t = (byte)b.Terrain;
        return t;
    }

    /// <summary>The last terrain of the table, and the one the drawer takes for 0 or anything past it (<c>tpov_0102:010d</c>).</summary>
    public const byte DkkLastTerrain = 0x45, DkkNoTerrain = 0x15;

    /// <summary>The terrains drawn as a picture over the ground (the set <c>tpov_0102:00ed</c>): two clouds, a statue, a body.</summary>
    public static bool IsDkkOverlay(byte terrain) => terrain is >= 0x1C and <= 0x1F;

    /// <summary>The ground the drawer <c>tpov_0102:010d</c> puts under such a picture: what the cloud or the body covered (a body
    /// under a cloud: what the body covered), a terrain the table has.</summary>
    public byte GroundShownDkk(int x, int y)
    {
        byte t = GroundPod(x, y);
        if (t == ArenaBuilder.Body)
            foreach (var b in Bodies)
                if (b is not null && (byte)b.X == (byte)x && (byte)b.Y == (byte)y)
                    t = b.Terrain;
        return t is 0 or > DkkLastTerrain ? DkkNoTerrain : t;
    }

    /// <summary>The round start <c>tpov_0089:0000</c>: no casting on a Stinking Cloud square (the probe's first flag).</summary>
    public bool CastBlockedDkk(EclCharacter c) => ProbeDkk(c, CombatTables.Center).Has1E;
}
