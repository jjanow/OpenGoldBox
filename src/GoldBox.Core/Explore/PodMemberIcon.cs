using GoldBox.Core.Ecl;

namespace GoldBox.Core.Explore;

/// <summary>
/// PoD's picture recolour <c>root:3051</c> and the party member's combat icon build <c>tpov_006e:07ff</c> with its
/// merge <c>tpov_006e:0723</c> (docs/re/pod-art.md section 10), ported whole; confirmed by the program
/// (<c>tools/scripts/pod_member_icon_oracle.py</c>, PodMemberIconProgramTests).
/// </summary>
public static class PodMemberIcon
{
    /// <summary>The record's icon bytes: head, body (weapon), slot, size, the six colour bytes.</summary>
    public const int Head = 0x19A, Body = 0x19B, Slot = 0x19C, Size = 0x19D, Colours = 0x19E;

    /// <summary>The icon slot the head is loaded into and freed from (PoD <c>tpov_013e:0101(11)</c>).</summary>
    public const int ScratchSlot = 11;

    /// <summary>DS:6DDD[1..6]: the colour each of the six colour bytes recolours (its low nibble; + 8 its high).</summary>
    public static ReadOnlySpan<byte> Pairs => [1, 2, 3, 4, 6, 7];

    /// <summary>DS:3DBC: the plane bits of the planar layout (video mode 0).</summary>
    public static ReadOnlySpan<byte> Planes => [1, 2, 4, 8];

    /// <summary>
    /// The size letter DS:09B5[size] the build appends to "CHEAD" / "CBODY": only size 2 reads 'T' (DS:09B5 = 01 'S' 'T'
    /// 04, and no 'T' / 't' in the 256 bytes from there), and the loader keeps only whether the letter is 'T'.
    /// </summary>
    public static bool Tall(int size) => (byte)size == 2;

    /// <summary>
    /// PoD <c>root:3051(picture, random, index, to, from)</c> on the picture's data (<paramref name="items"/> items of
    /// <paramref name="rows"/> rows of <paramref name="groups"/> groups of 8 pixels; an item is rows · groups · 8 bytes in
    /// VGA (<paramref name="video"/> = DS:8834 = 2), rows · groups · 4 else). A negative index is 0 (the "&lt; 0, every
    /// item" test is made again inside the colour loop after the index was set to 0, so only item 0 is recoloured and
    /// copied back). The routine reads the item as it was and writes a copy (moved back at the end), so the colours do
    /// not chain. For each i of 0..15 with from[i] ≠ to[i]:
    /// <list type="bullet">
    /// <item>0 (planar: per row, groups of 4 plane bytes, plane k = DS:3DBC[k], bit 7 the left pixel): the group's
    /// mask is 0xFF, or with <paramref name="random"/> Random(256) AND Random(256); the pixels of colour from[i] in it
    /// take to[i]'s plane bits.</item>
    /// <item>1 (two pixels a byte, high nibble first): each nibble equal to from[i] (with random: and Random(4) = 0,
    /// drawn only for a match) becomes to[i] (to[i] · 16 for the high nibble, a byte).</item>
    /// <item>2 (VGA, a byte a pixel): each byte equal to from[i] becomes to[i], unless from[i] equals the copy's byte
    /// +0x16, which <c>root:35d4</c> leaves 0 (its GetMem block is zeroed): colour 0 is never recoloured. No random
    /// draws.</item>
    /// </list>
    /// Returns DS:B16D as the routine leaves it: the item index (a byte) when some entry differs and the mode is 0..2,
    /// else null (untouched).
    /// </summary>
    public static int? Recolour(int video, Span<byte> data, int rows, int groups, int index, bool random,
        ReadOnlySpan<byte> from, ReadOnlySpan<byte> to, TurboPascalRandom rnd)
    {
        if (index < 0)
            index = 0;
        int size = rows * groups * (video == 2 ? 8 : 4);
        int at = (ushort)(index * size);
        var orig = data.Slice(at, size).ToArray();
        var copy = (byte[])orig.Clone();
        int? b16d = null;
        for (int i = 0; i < 16; i++)
        {
            if (from[i] == to[i])
                continue;
            switch (video)
            {
                case 0:
                {
                    b16d = (byte)index;
                    Span<byte> want = stackalloc byte[4];
                    for (int k = 0; k < 4; k++)
                        want[k] = (byte)((from[i] & Planes[k]) == 0 ? 0xFF : 0);
                    for (int g = 0, o = 0; g < rows * groups; g++, o += 4)
                    {
                        byte m = 0xFF;
                        if (random)
                        {
                            byte b4 = (byte)rnd.Next(0x100);
                            byte b5 = (byte)rnd.Next(0x100);
                            m = (byte)(b5 & b4);
                        }
                        for (int k = 0; k < 4; k++)
                            m = (byte)((orig[o + k] ^ want[k]) & m);
                        for (int k = 0; k < 4; k++)
                            copy[o + k] = (to[i] & Planes[k]) == 0 ? (byte)(copy[o + k] & ~m) : (byte)(copy[o + k] | m);
                    }
                    break;
                }
                case 1:
                {
                    b16d = (byte)index;
                    byte hiFrom = (byte)(from[i] << 4), hiTo = (byte)(to[i] << 4);
                    for (int o = 0; o < size; o++)
                    {
                        if ((orig[o] & 0xF0) == hiFrom && (!random || rnd.Next(4) == 0))
                            copy[o] = (byte)((copy[o] & 0x0F) | hiTo);
                        if ((orig[o] & 0x0F) == from[i] && (!random || rnd.Next(4) == 0))
                            copy[o] = (byte)((copy[o] & 0xF0) | to[i]);
                    }
                    break;
                }
                case 2:
                    b16d = (byte)index;
                    if (from[i] == 0) // the copy's +0x16
                        break;
                    for (int o = 0; o < size; o++)
                        if (orig[o] == from[i])
                            copy[o] = to[i];
                    break;
            }
        }
        copy.CopyTo(data[at..]);
        return b16d;
    }

    /// <summary>
    /// PoD <c>tpov_006e:0723(dest, src)</c>: over the source's item size, in VGA each source byte other than its
    /// see-through byte (+0x16) is copied into the destination; in the other modes ORed into it; then, when the
    /// destination has a mask, its mask bytes are ANDed with the source's.
    /// </summary>
    public static void Merge(int video, Span<byte> dest, Span<byte> destMask, ReadOnlySpan<byte> src, byte srcSeeThrough,
        ReadOnlySpan<byte> srcMask, bool destHasMask)
    {
        for (int k = 0; k < src.Length; k++)
        {
            if (video == 2)
            {
                if (src[k] != srcSeeThrough)
                    dest[k] = src[k];
            }
            else
                dest[k] |= src[k];
            if (destHasMask)
                destMask[k] &= srcMask[k];
        }
    }

    /// <summary>
    /// The colour lists <c>tpov_006e:07ff</c> (and the icon editor's <c>tpov_0075:3b04</c>) hand to root:3051: from =
    /// 0..15; to = 0..15 but to[DS:6DDD[i]] := the low nibble and to[DS:6DDD[i] + 8] := the high nibble of colour byte
    /// i (1..6).
    /// </summary>
    public static byte[] ColourMap(ReadOnlySpan<byte> colours)
    {
        var map = new byte[16];
        for (int k = 0; k < 16; k++)
            map[k] = (byte)k;
        for (int i = 0; i < 6; i++)
        {
            map[Pairs[i]] = (byte)(colours[i] & 0xF);
            map[Pairs[i] + 8] = (byte)(colours[i] >> 4);
        }
        return map;
    }

    /// <summary>The identity list 0..15 (the build's <c>from</c>).</summary>
    public static ReadOnlySpan<byte> Identity => [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15];

    /// <summary>One still as the icon slot holds it: its data (one item), rows, groups of 8 pixels, see-through byte and mask.</summary>
    public sealed record Picture(byte[] Data, int Rows, int Groups, byte SeeThrough, byte[]? Mask);

    /// <summary>
    /// PoD <c>tpov_006e:07ff(flag)</c> for the current record <paramref name="record"/>: the icon loader
    /// <c>tpov_013e:0182</c> puts "CHEAD" + the size letter, block +0x19A, in slot 11 (<see cref="PodCombatIcons.Loads"/>:
    /// pose 1 the same block) and "CBODY" + the letter, block +0x19B, in the record's slot +0x19C (pose 1 block + 0x80);
    /// <paramref name="load"/> gives each (name, block, slot, pose)'s picture. Per pose the head is merged into the body
    /// (<see cref="Merge"/>, the head the source), then with a <paramref name="flag"/> other than 0 both body poses are
    /// recoloured by <see cref="Recolour"/>(item 0, no random, <see cref="Identity"/> → <see cref="ColourMap"/>); slot 11
    /// is freed, the key buffer flushed. Returns the slot's two pictures (changed in place).
    /// </summary>
    public static Picture?[] Build(int video, ReadOnlySpan<byte> record, int flag, Func<string, int, int, int, Picture?> load,
        TurboPascalRandom rnd)
    {
        string t = Tall(record[Size]) ? "T" : "S";
        var heads = PodCombatIcons.Loads("CHEAD" + t, record[Head]);
        var bodies = PodCombatIcons.Loads("CBODY" + t, record[Body]);
        int slot = record[Slot];
        var head = new Picture?[2];
        var body = new Picture?[2];
        for (int p = 0; p < 2; p++)
            head[p] = load(heads[p].Name, heads[p].Block, ScratchSlot, p);
        for (int p = 0; p < 2; p++)
            body[p] = load(bodies[p].Name, bodies[p].Block, slot, p);
        for (int p = 0; p < 2; p++)
            if (body[p] is { } b && head[p] is { } h)
                Merge(video, b.Data, b.Mask ?? [], h.Data, h.SeeThrough, h.Mask ?? new byte[h.Data.Length], b.Mask is not null);
        if (flag != 0)
        {
            var to = ColourMap(record.Slice(Colours, 6));
            foreach (var b in body)
                if (b is not null)
                    Recolour(video, b.Data, b.Rows, b.Groups, 0, false, Identity, to, rnd);
        }
        return body;
    }
}
