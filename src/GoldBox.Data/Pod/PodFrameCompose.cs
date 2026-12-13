namespace GoldBox.Data.Pod;

/// <summary>
/// The program's animation-frame step (PoD; docs/re/pod-explore.md section 8.3), the run-time side of
/// <see cref="PodAnimation.Compose"/>: the picture DS:AA59's pixels (from +0x1B, a fixed 0x1E40-byte buffer) become frame
/// <c>i</c> of the frame table DS:AA35 (far pointers; DS:AA1F the packed sizes, DS:AA31 the base frame, kept unpacked).
/// Confirmed under emulation (<c>tools/scripts/pod_startup_oracle.py</c> "frame", <c>PodStartOracleTests</c>).
/// </summary>
public static class PodFrameCompose
{
    // PoD root:11ce the frame step (Compose); PoD root:1160 a delta frame unpacked and XORed (Compose);
    // PoD root:125f the unpacker (Unpack); PoD root:1237 the XOR of two buffers (Compose)

    /// <summary>The buffer every frame step works on (bytes).</summary>
    public const int BufferSize = 0x1E40;

    /// <summary>
    /// <c>root:125f</c>(size, dest, src) (PoD): while fewer than <paramref name="packedSize"/> input bytes are used, a byte
    /// c &lt; 0x80 copies the next c + 1 bytes, any other repeats the next byte 257 − c times. The output is not bounded
    /// by the routine (the caller's buffer is <see cref="BufferSize"/>): here it stops at <paramref name="into"/>'s end.
    /// </summary>
    public static int Unpack(ReadOnlySpan<byte> packed, int packedSize, Span<byte> into)
    {
        int used = 0, i = 0, n = 0;
        while (used < packedSize && i < packed.Length)
        {
            int c = packed[i];
            if (c < 0x80)
            {
                used += c + 2;
                for (int k = 0; k <= c; k++)
                {
                    byte b = i + 1 + k < packed.Length ? packed[i + 1 + k] : (byte)0;
                    if (n < into.Length)
                        into[n] = b;
                    n++;
                }
                i += c + 2;
            }
            else
            {
                used += 2;
                byte b = i + 1 < packed.Length ? packed[i + 1] : (byte)0;
                for (int k = 0; k < 0x101 - c; k++)
                {
                    if (n < into.Length)
                        into[n] = b;
                    n++;
                }
                i += 2;
            }
        }
        return n;
    }

    /// <summary>
    /// <c>root:11ce</c>(frame) (PoD) with no frame table (DS:AA35 nil) does nothing; the base frame is moved into the
    /// picture as it is; any other is unpacked into a fresh buffer (<c>root:1160</c> → <c>root:125f</c>) and XORed with the
    /// base frame into the picture (<c>root:1237</c>(0x1E40, …)), and the buffer freed.
    /// </summary>
    public static void Compose(Span<byte> picture, ReadOnlySpan<byte> baseFrame, ReadOnlySpan<byte> packed, int packedSize, bool isBase)
    {
        if (isBase)
        {
            baseFrame[..Math.Min(BufferSize, baseFrame.Length)].CopyTo(picture);
            return;
        }
        Span<byte> buf = new byte[BufferSize];
        Unpack(packed, packedSize, buf);
        for (int k = 0; k < BufferSize && k < picture.Length; k++)
            picture[k] = (byte)(buf[k] ^ (k < baseFrame.Length ? baseFrame[k] : 0));
    }
}
