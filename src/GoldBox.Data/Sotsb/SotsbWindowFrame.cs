using System.Buffers.Binary;
using GoldBox.Data.Por;

namespace GoldBox.Data.Sotsb;

/// <summary>
/// Finds SotSB's frame symbols (<see cref="Module.LineFrameDocument"/>, docs/re/sotsb-start-menu.md §6) in the expanded
/// START.EXE image. The symbols are immediates of the frame routines, each pushed before the far call to the symbol
/// drawer <c>tpov_020c:01c4</c>(0, 0, symbol, row, column):
/// <list type="bullet">
/// <item>the divider <c>root:1a90</c>(row): <c>mov al,[bp-1]; push ax; mov al,[bp+6]; push ax; mov ax,ACROSS; push ax</c>,
/// then the caps at row − 1 (<c>dec ax</c>, CAPBOTTOM) and row + 1 (<c>inc ax</c>, CAPTOP);</item>
/// <item>the 3D layout <c>root:1c69</c>: column 16's piece picked as <c>[bp-3]</c> = middle, first (row 1), last (row 15),
/// plus an <c>add ax,imm16</c>; the view box's rows (<c>mov al,2; push ax; mov ax,VIEWACROSS</c>) and its columns' pieces
/// for rows 3 / 13 the same way.</item>
/// </list>
/// </summary>
public static class SotsbWindowFrame
{
    private static readonly byte?[] Divider =
        [0x8A, 0x46, 0xFF, 0x50, 0x8A, 0x46, 0x06, 0x50, 0xB8, null, null, 0x50, 0xB0, 0x00, 0x50, 0xB0, 0x00, 0x50, 0x9A];
    private static readonly byte?[] CapAbove = [0x8A, 0x46, 0x06, 0x30, 0xE4, 0x48, 0x50, 0xB8, null, null, 0x50];
    private static readonly byte?[] CapBelow = [0x8A, 0x46, 0x06, 0x30, 0xE4, 0x40, 0x50, 0xB8, null, null, 0x50];

    // mov [bp-3],MID; cmp [bp-2],FIRST; jne +6; mov [bp-3],TOP; jmp +10; cmp [bp-2],LAST; jne +4; mov [bp-3],BOTTOM
    private static byte?[] Pick(byte first, byte last) =>
        [0xC6, 0x46, 0xFD, null, 0x80, 0x7E, 0xFE, first, 0x75, 0x06, 0xC6, 0x46, 0xFD, null, 0xEB, 0x0A,
         0x80, 0x7E, 0xFE, last, 0x75, 0x04, 0xC6, 0x46, 0xFD, null];
    private static readonly byte?[] ViewRow = [0xB0, 0x02, 0x50, 0xB8, null, null, 0x50];

    /// <summary>The symbols, or null unless every piece is found.</summary>
    public static Module.LineFrameDocument? Read(PorProgram p) => Read(p.Image);

    public static Module.LineFrameDocument? Read(byte[] img)
    {
        int d = Find(img, Divider, 0);
        if (d < 0)
            return null;
        int above = Find(img, CapAbove, d, 64), below = Find(img, CapBelow, d, 64);
        int column = Find(img, Pick(0x01, 0x0F), 0);
        if (above < 0 || below < 0 || column < 0)
            return null;
        int box = Find(img, Pick(0x03, 0x0D), column, 160);
        int viewRow = Find(img, ViewRow, column, 160);
        if (box < 0 || viewRow < 0 || Add(img, column + 26) is not { } add1 || Add(img, box + 26) is not { } add2)
            return null;
        return new Module.LineFrameDocument
        {
            Across = Word(img, d + 9),
            CapBottom = Word(img, above + 8),
            CapTop = Word(img, below + 8),
            Down = img[column + 3] + add1,
            ViewAcross = Word(img, viewRow + 4),
            ViewDown = img[box + 3] + add2,
            ViewCapTop = img[box + 13] + add2,
            ViewCapBottom = img[box + 25] + add2,
            Source = [d, column],
        } is var doc && doc.CapTop == img[column + 13] + add1 && doc.CapBottom == img[column + 25] + add1 ? doc : null;
    }

    // The `add ax,imm16` (05 lo hi) that turns the picked byte into a symbol, within the next 16 bytes.
    private static int? Add(byte[] img, int from)
    {
        for (int i = from; i < Math.Min(img.Length - 2, from + 16); i++)
            if (img[i] == 0x05)
                return Word(img, i + 1);
        return null;
    }

    private static int Word(byte[] img, int at) => BinaryPrimitives.ReadUInt16LittleEndian(img.AsSpan(at));

    private static int Find(byte[] img, byte?[] pattern, int from, int within = int.MaxValue)
    {
        int end = (int)Math.Min((long)img.Length - pattern.Length, (long)from + within);
        for (int i = from; i <= end; i++)
        {
            int k = 0;
            while (k < pattern.Length && (pattern[k] is not { } b || img[i + k] == b))
                k++;
            if (k == pattern.Length)
                return i;
        }
        return -1;
    }
}
