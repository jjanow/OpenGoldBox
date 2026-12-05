using System.Buffers.Binary;
using GoldBox.Data.Por;

namespace GoldBox.Data.Cotab;

/// <summary>
/// Locates Curse's stone window frame tables (docs/re/cotab-frame.md) in START.EXE: the frame routines <c>root:1330</c>
/// (full window), <c>root:1466</c> (3D layout), <c>root:16c7</c> (fight) and the dividers each read a table cell as
/// <c>mov al,[di+imm16] / xor ah,ah / add ax,imm16</c> (8A 85 · 30 E4 · 05). v1.3: 24 such reads in root:1330–17FD.
/// </summary>
public static class CotabWindowFrame
{
    private const int Outer = 0x11E, View = 0x114;

    /// <summary>The tables, or null unless every one is found and fits the data segment.</summary>
    public static Module.WindowFrameDocument? Read(PorProgram p)
    {
        var img = p.Image;
        int end = Math.Min(p.DataSegment, img.Length);
        var hits = new List<(int Table, int Base)>();
        for (int i = 0; i + 9 <= end; i++)
            if (img[i] == 0x8A && img[i + 1] == 0x85 && img[i + 4] == 0x30 && img[i + 5] == 0xE4 && img[i + 6] == 0x05)
            {
                int b = BinaryPrimitives.ReadUInt16LittleEndian(img.AsSpan(i + 7));
                if (b is Outer or View)
                    hits.Add((BinaryPrimitives.ReadUInt16LittleEndian(img.AsSpan(i + 2)), b));
            }
        // root:1330 (top, left, right, bottom) then root:1403's two dividers, root:1466's divider, middle column and the
        // view box's four sides.
        int k = -1;
        for (int i = 0; i + 12 <= hits.Count && k < 0; i++)
            if (hits.Skip(i).Take(8).All(h => h.Base == Outer) && hits.Skip(i + 8).Take(4).All(h => h.Base == View))
                k = i;
        if (k < 0)
            return null;
        int top = hits[k].Table, left = hits[k + 1].Table, right = hits[k + 2].Table, bottom = hits[k + 3].Table;
        int divider = hits[k + 4].Table, middle = hits[k + 7].Table;
        // root:16c7: top, then three columns (0, 22, 39), then the bottom table at row 22.
        int f = -1;
        for (int i = 0; i + 5 <= hits.Count && f < 0; i++)
            if (hits[i].Table == top && hits[i + 4].Table == bottom && hits.Skip(i).Take(5).All(h => h.Base == Outer)
                && hits[i + 1].Table != left && hits[i + 1].Table != divider)
                f = i;
        if (f < 0)
            return null;
        var ds = p.Ds.ToArray();
        int[]? T(int at, int n) => at + n <= ds.Length ? [.. ds.AsSpan(at, n).ToArray().Select(b => (int)b)] : null;
        var doc = new Module.WindowFrameDocument
        {
            Top = T(top, 40)!, Divider = T(divider, 40)!, Bottom = T(bottom, 40)!,
            Left = T(left, 24)!, Middle = T(middle, 17)!, Right = T(right, 24)!,
            ViewTop = T(hits[k + 8].Table, 15)!, ViewBottom = T(hits[k + 9].Table, 15)!,
            ViewLeft = T(hits[k + 10].Table, 15)!, ViewRight = T(hits[k + 11].Table, 15)!,
            FightLeft = T(hits[f + 1].Table, 23)!, FightMiddle = T(hits[f + 2].Table, 23)!, FightRight = T(hits[f + 3].Table, 23)!,
            Source = [top, divider, bottom, left, middle, right, hits[k + 8].Table, hits[k + 9].Table, hits[k + 10].Table,
                hits[k + 11].Table, hits[f + 1].Table, hits[f + 2].Table, hits[f + 3].Table],
        };
        int[]?[] all = [doc.Top, doc.Divider, doc.Bottom, doc.Left, doc.Middle, doc.Right, doc.ViewTop, doc.ViewBottom,
            doc.ViewLeft, doc.ViewRight, doc.FightLeft, doc.FightMiddle, doc.FightRight];
        // Ten pieces per symbol run (0x11E–0x127, 0x114–0x11D).
        return all.All(t => t is not null && t.All(v => v < 10)) ? doc : null;
    }
}
