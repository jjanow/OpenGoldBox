using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>Text keys of CoK's acid pool handlers (70, 80; the front end words them; the program's are cited).</summary>
public static class CokD5Texts
{
    public const string Acid = "EffectMsg.CokAcid", // tpov_0065 CS:2022 (handler 70)
        AcidGone = "EffectMsg.CokAcidGone", // tpov_0065 CS:2C96 (handler 80)
        GatesIn = "EffectMsg.CokGatesIn"; // tpov_0065 CS:2721 (handler 76)

    /// <summary>Every key of this group.</summary>
    public static readonly IReadOnlyList<string> All = [Acid, AcidGone, GatesIn];
}

// CoK v1.2's acid pool (s221 lane D5; docs/re/cok-effects.md section 2): handler 70 (tpov_0065:2037, class 13, the
// HP-zero trigger) leaves a one-cell pool where a creature dies, handler 80 (tpov_0065:2cad) is effect 0x50's, the
// pool going. Read from the cok12 decompilation and disassembly; oracle tools/scripts/cok_effects_d5_oracle.py
// (CokEffectsD5Tests).
public sealed partial class EffectHandlers
{
    /// <summary>CoK's pool list DS:7119: 0x1E-byte nodes as the cloud list DS:7111's (owner +0, next +4, the kept
    /// terrain +8, x +0x1A, y +0x1B, number +0x1C), one cell (<see cref="CokPoolCells"/>), drawn as
    /// <see cref="CokPoolType"/>.</summary>
    public List<CotabCloud> CokPools { get; } = [];

    /// <summary>The pool's one cell: its own square (direction 8).</summary>
    public static readonly int[] CokPoolCells = [0, 8];

    /// <summary>The pool's terrain byte. A creature standing on it takes 1d6 a step and at
    /// the end of each round (<see cref="TerrainCok"/>).</summary>
    public const byte CokPoolType = 0x1D;

    /// <summary>The effect a pool carries on its maker (its removal runs handler 80).</summary>
    public const byte CokPoolEffect = 0x50;

    /// <summary>
    /// <c>tpov_0065:2037</c> (id 70), when the creature's HP (+0x197) is 0 or it is out of play (+0x189 = 0): its number
    /// = the pools of DS:7119 it made, the list's last node not looked at (the walk stops on the node with no next; kept,
    /// the numbers only pair a pool with its effect); a new node joins the list's end; effect 0x50 for 1d6 minutes
    /// (<c>tpov_00db:1216</c>(1, 6), its low byte), parameter the number, on-remove set (<c>tpov_00db:1285</c>); the pool
    /// lies on the creature's square (<c>tpov_0116:0bcb / 0bf3</c>); the terrain kept (+8) is the square's
    /// (<c>tpov_0116:0493</c>), but on a cloud (0x1E) the last cloud cell of DS:7111 on the square whose own kept
    /// terrain is not 0x1E gives its kept terrain, and on a body (0x1F) the last body on the square gives its kept
    /// terrain. Original bug, fixed (docs/re/original-bugs.md "CoK acid pool on a body"): the program compares the
    /// bodies with DS:710F / 7110 plus the direction (DS:1ED6 / 1EDF) indexed by its local BP-0xE, which it never
    /// writes (stack left over), not with the pool's square. Then the square becomes 0x1D, the view is drawn again (display) and the line CS:2022 (row 10).
    /// </summary>
    private void CokAcidPool(EclCharacter c)
    {
        if (c[CreatureField.Hp] != 0 && c[InPlay] != 0)
            return;
        var list = CokPools;
        int number = list.Take(Math.Max(0, list.Count - 1)).Count(k => ReferenceEquals(k.Caster, c));
        var map = Map;
        var (x, y) = map is not null ? map.Position(c) : (0, 0);
        var pool = new CotabCloud { Caster = c, Index = (byte)number, X = x, Y = y };
        pool.Used[1] = true;
        list.Add(pool);
        byte minutes = (byte)Dice(1, 6);
        CokD4Trace?.Invoke("add1285", c, [CokPoolEffect, (int)minutes, number & 0xFF, true]);
        AddEffect(c, CokPoolEffect, minutes, (byte)number, true);
        if (map is null)
        {
            Diag("(b) a host without that part (play wires it): CoK's acid pool needs the combat map; no square");
            D4Line(c, CokD5Texts.Acid, false);
            return;
        }
        byte kept = (byte)map.Contents(x, y).Terrain;
        if (kept == 0x1E)
        {
            foreach (var k in CotabClouds)
                for (int i = 1; i <= 4; i++)
                    if (k.Used[i] && k.Cell(CotabCloud.Cells1, i) == (x, y) && k.Under[i] != 0x1E)
                        kept = k.Under[i];
        }
        else if (kept == 0x1F)
        {
            foreach (var body in map.Bodies)
                if (body is not null && body.X == x && body.Y == y)
                    kept = body.Terrain;
        }
        pool.Under[1] = kept;
        SetCell(map, x, y, CokPoolType);
        D4Line(c, CokD5Texts.Acid, false);
    }

    /// <summary>
    /// <c>tpov_0065:2cad</c> (id 80, effect 0x50's handler, removal or not): the first pool of DS:7119 made by the
    /// creature whose number is the record's parameter (node[3]); none → nothing. Found: the message CS:2C96
    /// (<c>tpov_00e6:1827</c>, row 24), its square gets 0x1F when a body (a nonzero creature pointer) lies on it, else
    /// its kept terrain; the node leaves the list (FreeMem); every cloud cell of DS:7111 drawn as 0x1E, then every
    /// remaining pool as 0x1D.
    /// </summary>
    private void CokAcidGone(EclCharacter c, byte[]? node)
    {
        int n = node is { Length: > 3 } ? node[3] : 0;
        var pool = CokPools.FirstOrDefault(k => ReferenceEquals(k.Caster, c) && k.Index == n);
        if (pool is null)
            return;
        CokD4Trace?.Invoke("message", c, [CokD5Texts.AcidGone]);
        CotabLine(c, CokD5Texts.AcidGone, 24, false);
        CokPools.Remove(pool);
        if (Map is not { } map)
        {
            Diag("(b) a host without that part (play wires it): CoK's acid pool needs the combat map; no square");
            return;
        }
        bool body = map.Bodies.Any(b => b is not null && b.X == pool.X && b.Y == pool.Y);
        SetCell(map, pool.X, pool.Y, body ? (byte)0x1F : pool.Under[1]);
        foreach (var k in CotabClouds)
            for (int i = 1; i <= 4; i++)
                if (k.Used[i])
                {
                    var (cx, cy) = k.Cell(CotabCloud.Cells1, i);
                    SetCell(map, cx, cy, 0x1E);
                }
        foreach (var k in CokPools)
            SetCell(map, k.X, k.Y, CokPoolType);
    }
}
