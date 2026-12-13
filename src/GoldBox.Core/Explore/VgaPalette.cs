namespace GoldBox.Core.Explore;

/// <summary>
/// The VGA DAC of a 256-colour Gold Box game (PoD; later Dark Queen of Krynn and Buck Rogers): 256 entries of 6-bit
/// R, G, B. Each picture owns a range of it (its <c>paletteRange</c>, docs/re/pod-art.md section 1) and loading the
/// picture writes its colours there (PoD's loader <c>root:1ce9</c> copies them to the shadow DS:D51E + 3·first). An
/// <see cref="IndexedFrame"/> drawn in VGA holds these indices; <see cref="Rgb8"/> gives the colours to show.
/// </summary>
public sealed class VgaPalette
{
    public const int Size = 256;

    private readonly byte[] _rgb6 = new byte[Size * 3];

    /// <summary>Bumped on every change, so a front end uploads the colours only when they changed.</summary>
    public int Version { get; private set; }

    /// <summary>
    /// A DAC with colours 0–15 set to the 16 EGA colours (the VGA BIOS's mode-13h defaults, which every PoD block whose
    /// range starts at 0, <c>CURSOR</c> and <c>8X8D0</c> 202, also carries) and the rest black.
    /// </summary>
    public static VgaPalette WithEga()
    {
        var p = new VgaPalette();
        for (int i = 0; i < 16; i++)
        {
            int lo = (i & 8) != 0 ? 21 : 0;
            int r = ((i & 4) != 0 ? 42 : 0) + lo, g = ((i & 2) != 0 ? 42 : 0) + lo, b = ((i & 1) != 0 ? 42 : 0) + lo;
            if (i == 6)
                g = 21; // brown
            p._rgb6[3 * i] = (byte)r;
            p._rgb6[3 * i + 1] = (byte)g;
            p._rgb6[3 * i + 2] = (byte)b;
        }
        return p;
    }

    /// <summary>Entries <paramref name="first"/>.. from 6-bit triplets (values above 63 are masked to 6 bits, as the DAC does).</summary>
    public void Load(int first, ReadOnlySpan<byte> rgb6)
    {
        if (first < 0 || first * 3 + rgb6.Length > _rgb6.Length || rgb6.Length % 3 != 0)
            throw new ArgumentOutOfRangeException(nameof(first), "the colours do not fit the 256 entries");
        for (int i = 0; i < rgb6.Length; i++)
            _rgb6[first * 3 + i] = (byte)(rgb6[i] & 63);
        Version++;
    }

    /// <summary>Copies <paramref name="count"/> entries from <paramref name="first"/> of another palette (PoD <c>root:3b11</c>).</summary>
    public void CopyFrom(VgaPalette other, int first, int count) =>
        Load(first, other._rgb6.AsSpan(first * 3, count * 3));

    /// <summary>The 6-bit triplets, index × 3.</summary>
    public ReadOnlySpan<byte> Rgb6 => _rgb6;

    /// <summary>Entry <paramref name="i"/> as 8-bit R, G, B: v·4 + v/16 (63 → 255).</summary>
    public (byte R, byte G, byte B) Colour(int i) =>
        (Expand(_rgb6[3 * i]), Expand(_rgb6[3 * i + 1]), Expand(_rgb6[3 * i + 2]));

    /// <summary>All 256 entries as 8-bit triplets.</summary>
    public byte[] Rgb8()
    {
        var r = new byte[_rgb6.Length];
        for (int i = 0; i < r.Length; i++)
            r[i] = Expand(_rgb6[i]);
        return r;
    }

    public VgaPalette Clone()
    {
        var p = new VgaPalette();
        _rgb6.CopyTo(p._rgb6, 0);
        return p;
    }

    private static byte Expand(byte v) => (byte)(v << 2 | v >> 4);
}

/// <summary>
/// The VGA picture draws (docs/re/pod-view3d.md section 6). Checked pixel for pixel against DOSBox-X: the plain PoD
/// <c>root:24f0</c> (flags bit 0 clear) → PoD <c>root:4541</c> → PoD <c>root:46d2</c> (backdrops, pictures), the masked
/// PoD <c>root:23f4</c> → PoD <c>root:448b</c> (wall tiles) and the plain one → PoD <c>root:43e8</c> (area map). Read only: the
/// masked picture draw PoD <c>root:4541</c> → PoD <c>root:4731</c> (sprites) and the fills PoD <c>root:3727</c> (hidden under the
/// backdrop). A picture's bytes are screen indices and go to the frame unchanged; the masked draw skips the picture's see-through
/// colour (the loader's argument, stored at picture + 0x16: 13 for the tiles and sky pictures). Unlike the EGA
/// draw (<see cref="IndexedFrame.DrawTile"/>), an unmasked VGA draw keeps colour 13 as colour 13: the VGA branch of the
/// loader (PoD <c>root:202f</c>) copies the block's bytes as they are and builds no mask.
/// </summary>
public static class VgaDraw
{
    /// <summary>Draws a <paramref name="w"/>×<paramref name="h"/> picture with its top-left pixel at (x, y), clipped to the frame.</summary>
    public static void Picture(IndexedFrame f, int x, int y, int w, int h, ReadOnlySpan<byte> px, int? seeThrough = null)
    {
        for (int r = 0; r < h; r++)
        {
            int yy = y + r;
            if (yy < 0 || yy >= f.Height)
                continue;
            for (int c = 0; c < w; c++)
            {
                int xx = x + c;
                if (xx < 0 || xx >= f.Width)
                    continue;
                byte p = px[r * w + c];
                if (seeThrough is { } k && p == k)
                    continue;
                f.Pixels[yy * f.Width + xx] = p;
            }
        }
    }

    /// <summary>Draws a picture clipped to a box (the view's 88×88 at (bx, by)).</summary>
    public static void PictureIn(IndexedFrame f, int bx, int by, int bw, int bh, int x, int y, int w, int h,
        ReadOnlySpan<byte> px, int? seeThrough = null)
    {
        for (int r = 0; r < h; r++)
        {
            int yy = y + r;
            if (yy < by || yy >= by + bh || yy < 0 || yy >= f.Height)
                continue;
            for (int c = 0; c < w; c++)
            {
                int xx = x + c;
                if (xx < bx || xx >= bx + bw || xx < 0 || xx >= f.Width)
                    continue;
                byte p = px[r * w + c];
                if (seeThrough is { } k && p == k)
                    continue;
                f.Pixels[yy * f.Width + xx] = p;
            }
        }
    }
}
