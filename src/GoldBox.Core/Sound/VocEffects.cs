namespace GoldBox.Core.Sound;

/// <summary>A digitized effect: unsigned 8-bit samples (80h = 0) and their rate.</summary>
public sealed record DigitizedEffect(int Rate, byte[] Samples)
{
    /// <summary>The samples as floats in −1..1.</summary>
    public float[] ToFloat() => [.. Samples.Select(b => (b - 128) / 128f)];
}

/// <summary>
/// A Creative Voice File with marker blocks, as The Dark Queen of Krynn's SFXDQ.VOC (docs/re/sound.md section 16): the Sound Blaster driver
/// looks a marker up and plays the sound block after it.
/// </summary>
public static class VocEffects
{
    /// <summary>The sound after each marker; empty when <paramref name="file"/> is no VOC file. A sound in a codec that is neither
    /// 8-bit PCM (0) nor 4-bit ADPCM (1) is left out.</summary>
    public static SortedDictionary<int, DigitizedEffect> Read(byte[] file)
    {
        var found = new SortedDictionary<int, DigitizedEffect>();
        if (file.Length < 0x1A || !file.AsSpan(0, 19).SequenceEqual("Creative Voice File"u8))
            return found;
        int marker = -1;
        for (int at = file[0x14] | file[0x15] << 8; at + 4 <= file.Length && file[at] != 0;)
        {
            int size = file[at + 1] | file[at + 2] << 8 | file[at + 3] << 16, data = at + 4;
            if (data + size > file.Length)
                break;
            if (file[at] == 4 && size >= 2)
                marker = file[data] | file[data + 1] << 8;
            else if (file[at] == 1 && size > 2 && marker >= 0)
            {
                int rate = 1_000_000 / (256 - file[data]);
                var body = file.AsSpan(data + 2, size - 2);
                if (file[data + 1] == 0)
                    found.TryAdd(marker, new DigitizedEffect(rate, body.ToArray()));
                else if (file[data + 1] == 1)
                    found.TryAdd(marker, new DigitizedEffect(rate, Adpcm4(body)));
                marker = -1;
            }
            at = data + size;
        }
        return found;
    }

    /// <summary>
    /// The Sound Blaster DSP's 4-bit ADPCM (command 75h: the first byte is the reference): per nibble, high first, a magnitude of three bits
    /// and a sign; the step (a shift of 0-3) grows from magnitude 5 and falls at 0. The half step added to each difference is what brings the
    /// game's sounds back to rest at their end (without it they drift).
    /// </summary>
    public static byte[] Adpcm4(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
            return [];
        var samples = new byte[1 + (data.Length - 1) * 2];
        int value = samples[0] = data[0], step = 0, n = 1;
        foreach (byte b in data[1..])
            for (int shift = 4; shift >= 0; shift -= 4)
            {
                int nibble = b >> shift & 15, magnitude = nibble & 7;
                int difference = (magnitude << step) + ((1 << step) >> 1);
                value = Math.Clamp(value + ((nibble & 8) != 0 ? -difference : difference), 0, 255);
                samples[n++] = (byte)value;
                step = magnitude >= 5 ? Math.Min(step + 1, 3) : magnitude == 0 ? Math.Max(step - 1, 0) : step;
            }
        return samples;
    }
}
