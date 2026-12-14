namespace GoldBox.Core.Game;

public sealed partial class CombatMap
{
    /// <summary>One cloud node of PoD's list DS:AE5D as <see cref="RestampPodClouds"/> reads it: the square (+0x1A / +0x1B,
    /// signed bytes), the cells used (+0x10 + i, i = 1..9) and the cloud's terrain byte +0x1E.</summary>
    public readonly record struct PodCloudNode(int X, int Y, IReadOnlyList<bool> Used, byte Terrain);

    /// <summary>
    /// PoD <c>tpov_00e2:22b0</c>, called by the end-of-round cloud step <c>tpov_00e2:237b</c> (handler 40): every cloud
    /// of DS:AE5D in list order writes its terrain byte (+0x1E) on each of its used cells i = 1..9, the square + the
    /// direction DS:53E5[i] (<see cref="PodCloudCells"/>), at arena byte 7 + (y + dy) · 50 + (x + dx) of DS:A6E0 (signed
    /// bytes, no bounds; a later cloud's write wins). Not Curse's cloud search <c>tpov_00e3:0d03</c> (the ledger's pairing):
    /// it restores the clouds on the arena after the round. A write outside the arena's bytes lands past it in the program
    /// `[?]`; here it is dropped. Confirmed under emulation (<c>pod_map_bits_oracle.py</c> "clouds").
    /// </summary>
    public static void RestampPodClouds(byte[] arena, IEnumerable<PodCloudNode> clouds)
    {
        foreach (var cl in clouds)
            for (int i = 1; i <= 9; i++)
            {
                if (i >= cl.Used.Count || !cl.Used[i])
                    continue;
                int d = PodCloudCells[i];
                int at = CombatArena.HeaderSize + ((sbyte)(byte)cl.Y + CombatTables.DirDy[d]) * CombatArena.Width
                    + (sbyte)(byte)cl.X + CombatTables.DirDx[d];
                if (at >= 0 && at < arena.Length)
                    arena[at] = cl.Terrain;
            }
    }
}
