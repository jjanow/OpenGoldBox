namespace GoldBox.Client;

/// <summary>
/// How the 320×200 frame is scaled to the window (QoL, docs/qol-plan.md "Lane I"; ours, no original has it: the DOS
/// game draws to the card's own 320×200 mode). The first value is the Client's display as before.
/// </summary>
public enum FrameScaling
{
    /// <summary>The default (settings word "sharp"; "original" before s207, still read): the largest whole multiple that fits, square sharp pixels (nearest neighbour), black bars around.</summary>
    Sharp,
    /// <summary>The largest size that fits with the frame's aspect kept, nearest neighbour: pixels of uneven size.</summary>
    Fill,
    /// <summary>As <see cref="Fill"/>, with linear filtering (soft edges, no uneven pixels).</summary>
    Smooth,
    /// <summary>Scale2x (EPX) on the palette indices first, then fitted as <see cref="Smooth"/>.</summary>
    Scale2x,
    /// <summary>Scale3x on the palette indices first, then fitted as <see cref="Smooth"/>.</summary>
    Scale3x,
}

/// <summary>The scaling words (settings file and options row) and the pixel-art scalers, with no graphics device.</summary>
public static class FrameScalers
{
    /// <summary>The settings file's word for a value (lower case).</summary>
    public static string Word(FrameScaling s) => s.ToString().ToLowerInvariant();

    /// <summary>The value of a settings word, or null for an unknown one.</summary>
    public static FrameScaling? Parse(string? word) =>
        string.Equals(word?.Trim(), "original", StringComparison.OrdinalIgnoreCase) ? FrameScaling.Sharp :
        Enum.TryParse<FrameScaling>(word, ignoreCase: true, out var s) && Enum.IsDefined(s) ? s : null;

    /// <summary>The options row's word.</summary>
    public static string Label(FrameScaling s) => s.ToString().ToUpperInvariant();

    /// <summary>The scaler's factor (1: none).</summary>
    public static int Factor(FrameScaling s) => s switch { FrameScaling.Scale2x => 2, FrameScaling.Scale3x => 3, _ => 1 };

    /// <summary>Linear filtering when drawn (point sampling for Sharp and Fill).</summary>
    public static bool Filtered(FrameScaling s) => s is not (FrameScaling.Sharp or FrameScaling.Fill);

    /// <summary>
    /// The frame's place in a <paramref name="viewWidth"/> × <paramref name="viewHeight"/> window, centred: Sharp a
    /// whole multiple of <paramref name="width"/> × <paramref name="height"/> (at least 1), the others the largest size
    /// with that aspect. <paramref name="height"/> is 240 under the 4:3 stretch.
    /// </summary>
    public static (int X, int Y, int W, int H) Place(FrameScaling s, int viewWidth, int viewHeight, int width, int height)
    {
        int w, h;
        if (s == FrameScaling.Sharp)
        {
            int k = Math.Max(1, Math.Min(viewWidth / width, viewHeight / height));
            (w, h) = (width * k, height * k);
        }
        else if ((long)viewWidth * height <= (long)viewHeight * width)
            (w, h) = (Math.Max(1, viewWidth), Math.Max(1, (int)((long)viewWidth * height / width)));
        else
            (w, h) = (Math.Max(1, (int)((long)viewHeight * width / height)), Math.Max(1, viewHeight));
        return ((viewWidth - w) / 2, (viewHeight - h) / 2, w, h);
    }

    /// <summary>
    /// Scale2x / EPX (A. Mazzoleni's AdvanceMAME rule, written from its published description): each pixel P with
    /// neighbours B (up), D (left), F (right), H (down) becomes 2×2; the top-left copies D when D = B, D ≠ H and B ≠ F
    /// (and so on round the square), else P. Edges repeat the border pixel. Works on palette indices, so no new colours.
    /// </summary>
    public static void Scale2x(ReadOnlySpan<byte> src, int width, int height, Span<byte> dst)
    {
        int dw = width * 2;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                byte p = src[y * width + x];
                byte b = src[Math.Max(0, y - 1) * width + x], h = src[Math.Min(height - 1, y + 1) * width + x];
                byte d = src[y * width + Math.Max(0, x - 1)], f = src[y * width + Math.Min(width - 1, x + 1)];
                byte e0 = p, e1 = p, e2 = p, e3 = p;
                if (b != h && d != f)
                {
                    if (d == b) e0 = d;
                    if (b == f) e1 = f;
                    if (d == h) e2 = d;
                    if (h == f) e3 = f;
                }
                int o = 2 * y * dw + 2 * x;
                dst[o] = e0;
                dst[o + 1] = e1;
                dst[o + dw] = e2;
                dst[o + dw + 1] = e3;
            }
    }

    /// <summary>
    /// Scale3x (AdvanceMAME, from its published description): each pixel E with its eight neighbours A B C / D F / G H I
    /// becomes 3×3; when B ≠ H and D ≠ F the corners copy the matching edge pair and the edge cells copy it where the
    /// diagonal neighbour differs, else E. Edges repeat the border pixel.
    /// </summary>
    public static void Scale3x(ReadOnlySpan<byte> src, int width, int height, Span<byte> dst)
    {
        int dw = width * 3;
        for (int y = 0; y < height; y++)
        {
            int ym = Math.Max(0, y - 1) * width, y0 = y * width, yp = Math.Min(height - 1, y + 1) * width;
            for (int x = 0; x < width; x++)
            {
                int xm = Math.Max(0, x - 1), xp = Math.Min(width - 1, x + 1);
                byte a = src[ym + xm], b = src[ym + x], c = src[ym + xp];
                byte d = src[y0 + xm], e = src[y0 + x], f = src[y0 + xp];
                byte g = src[yp + xm], h = src[yp + x], i = src[yp + xp];
                byte e0 = e, e1 = e, e2 = e, e3 = e, e5 = e, e6 = e, e7 = e, e8 = e;
                if (b != h && d != f)
                {
                    if (d == b) e0 = d;
                    if ((d == b && e != c) || (b == f && e != a)) e1 = b;
                    if (b == f) e2 = f;
                    if ((d == b && e != g) || (d == h && e != a)) e3 = d;
                    if ((b == f && e != i) || (h == f && e != c)) e5 = f;
                    if (d == h) e6 = d;
                    if ((d == h && e != i) || (h == f && e != g)) e7 = h;
                    if (h == f) e8 = f;
                }
                int o = 3 * y * dw + 3 * x;
                dst[o] = e0; dst[o + 1] = e1; dst[o + 2] = e2;
                dst[o + dw] = e3; dst[o + dw + 1] = e; dst[o + dw + 2] = e5;
                dst[o + 2 * dw] = e6; dst[o + 2 * dw + 1] = e7; dst[o + 2 * dw + 2] = e8;
            }
        }
    }

    /// <summary>The frame's indices scaled by <paramref name="s"/>'s factor into <paramref name="dst"/> (a copy for 1).</summary>
    public static void Apply(FrameScaling s, ReadOnlySpan<byte> src, int width, int height, Span<byte> dst)
    {
        switch (Factor(s))
        {
            case 2: Scale2x(src, width, height, dst); break;
            case 3: Scale3x(src, width, height, dst); break;
            default: src.CopyTo(dst); break;
        }
    }
}
