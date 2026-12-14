namespace GoldBox.Core.Explore;

/// <summary>One colour-cycling range of an encounter picture: colours First..First+Count−1 rotate every Rate time units.</summary>
public readonly record struct VgaColourCycle(int First, int Count, int Rate);

/// <summary>
/// PoD's encounter-picture colour cycling (docs/re/pod-view3d.md section 7). The picture loader's PoD
/// PoD <c>tpov_0111:0000(id)</c> picks a 12-byte entry of the program's table (four ranges of first, count, rate) for the
/// pictures that cycle; the wait loop PoD <c>tpov_0108:1309</c> rotates a range through PoD <c>tpov_0111:0bd8(i)</c>
/// when its time has come.
/// </summary>
public static class PodColourCycling
{
    /// <summary>
    /// PoD <c>tpov_0111:0000</c>: the table entry of picture <paramref name="pictureId"/> (DS:0CB0 + 12k), or null when it
    /// does not cycle (DS:AA08 := 0). Ids 7, 0x80, 0x85, 0x88, 0x89, 0x8B, 0x8E, 0x95 are entries 0–7; 0xF0..0xF6 are 8–14.
    /// </summary>
    public static int? TableIndex(int pictureId) => pictureId switch
    {
        7 => 0,
        0x80 => 1,
        0x85 => 2,
        0x88 => 3,
        0x89 => 4,
        0x8B => 5,
        0x8E => 6,
        0x95 => 7,
        >= 0xF0 and <= 0xF6 => pictureId - 0xF0 + 8,
        _ => null,
    };

    /// <summary>The ranges of a 12-byte entry (first, count, rate × 4); a range with count 0 is unused.</summary>
    public static IReadOnlyList<VgaColourCycle> Ranges(ReadOnlySpan<byte> entry)
    {
        var r = new List<VgaColourCycle>(4);
        for (int i = 0; i + 3 <= entry.Length && i < 12; i += 3)
            if (entry[i + 1] != 0)
                r.Add(new VgaColourCycle(entry[i], entry[i + 1], entry[i + 2]));
        return r;
    }

    /// <summary>
    /// PoD <c>tpov_0111:0bd8</c> on the picture's colours (DS:CC1E): entries First+1..First+Count−1 take the ones below
    /// them and the last goes to First (a rotation by one entry upwards); the result goes to the DAC too.
    /// </summary>
    public static void Rotate(VgaPalette picture, VgaColourCycle c)
    {
        var src = picture.Rgb6.Slice(c.First * 3, c.Count * 3).ToArray();
        var dst = new byte[src.Length];
        src.AsSpan(0, (c.Count - 1) * 3).CopyTo(dst.AsSpan(3));
        src.AsSpan((c.Count - 1) * 3, 3).CopyTo(dst);
        picture.Load(c.First, dst);
    }

    /// <summary>
    /// The wait loop's test (PoD <c>tpov_0108:1229</c>..<c>:12f9</c>): a range turns when its rate is not 0 and the time since
    /// its last turn (the clock <c>root:047f:0bad</c>, DOS GetTime as hundredths of a second since midnight) exceeds the rate
    /// (<c>:129b</c>), or 5 × the rate (<c>:1269</c>..<c>:126d</c>) while the song state DS:92C0 is 2. Why: the music driver's
    /// function 0 (block 0 CS:02F0) sets PIT channel 0 to divisor 4000h and hooks INT 1Ch (CS:2BA9), so the BIOS tick and
    /// with it DOS's clock run 4 × fast until function 3 (CS:031D) puts divisor 0 back, which is exactly while DS:92C0 = 2;
    /// the × 5 is the program's compensation, a little over (a period of 1.25 × the rate in real time). A machine
    /// artifact (decisions.md rule (b)): the Client's clock is real time, so it passes false and every range turns at its
    /// rate, music or not (s187).
    /// </summary>
    public static bool Due(VgaColourCycle c, long elapsed, bool soundState2) =>
        c.Rate != 0 && (soundState2 ? 5L * c.Rate : c.Rate) < elapsed;
}

/// <summary>
/// The frame order of a PIC / SPRIT animation (docs/re/pod-art.md section 3): frames 0..n−1 in turn, then on from the
/// loop frame (DS:AA32). How long each frame stays (the per-frame byte DS:AA16, tenths of a second) and when the
/// program steps it: <see cref="PodPictureAnimation"/> (PoD <c>tpov_0108:1009</c>, checked against DOSBox-X).
/// </summary>
public static class VgaAnimation
{
    public static int Next(int frame, int frames, int loopFrame) => frame + 1 < frames ? frame + 1 : Math.Clamp(loopFrame, 0, frames - 1);
}

/// <summary>
/// PoD's combat-free encounter sprites (SPRIT, docs/re/pod-art.md section 3); the swap and the draw checked against
/// DOSBox-X (PodSpriteTests: SPRIT 27, the dragons at Kuto's gate).
/// </summary>
public static class PodSprite
{
    /// <summary>The see-through colour of a prepared sprite frame.</summary>
    public const byte SeeThrough = 13;

    /// <summary>
    /// PoD <c>tpov_0111:07fa</c> (sprites only, DS:AA15 set): after a frame is composed, every byte 0 becomes 13 and every
    /// 13 becomes 0 over the 0x1E40 bytes of an 88 × 88 frame, so 13 is the see-through key and black stays drawable.
    /// </summary>
    public static byte[] Prepare(ReadOnlySpan<byte> composed)
    {
        var r = composed.ToArray();
        for (int i = 0; i < r.Length; i++)
            r[i] = r[i] switch { 0 => SeeThrough, SeeThrough => 0, var v => v };
        return r;
    }

    /// <summary>
    /// PoD <c>tpov_0111:0a91(n)</c>: frame n − 1 (n = 1..3; anything else stops the program with a message) at view cell
    /// (2, 2) through PoD <c>root:24f0(…, 1, 0, 2, 2)</c>, masked (the picture's see-through colour), then the screen flush.
    /// Draws into the frame with the view's top-left pixel at (x, y).
    /// </summary>
    public static void Draw(IndexedFrame f, int x, int y, IReadOnlyList<byte[]> prepared, int n, int width = 88, int height = 88)
    {
        if (n is < 1 or > 3 || n > prepared.Count)
            throw new ArgumentOutOfRangeException(nameof(n), n, "sprite frames are 1..3");
        VgaDraw.Picture(f, x, y, width, height, prepared[n - 1], SeeThrough);
    }
}
