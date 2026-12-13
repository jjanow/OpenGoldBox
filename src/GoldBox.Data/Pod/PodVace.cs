using System.Buffers.Binary;
using GoldBox.Core.Game;

namespace GoldBox.Data.Pod;

/// <summary>
/// A VACE script (<c>INTRO.ACF</c>, <c>FINAL.ACF</c>; docs/re/pod-vace.md section 2): records <c>[length | opcode &lt;&lt;
/// 8]</c> (length in bytes, the word included) and their payload words.
/// </summary>
public sealed class PodVaceScript
{
    public IReadOnlyList<PodVaceCommand> Commands { get; }

    public PodVaceScript(IReadOnlyList<PodVaceCommand> commands) => Commands = commands;

    public static PodVaceScript Parse(ReadOnlySpan<byte> acf)
    {
        var list = new List<PodVaceCommand>();
        int i = 0;
        while (i + 2 <= acf.Length)
        {
            int n = acf[i], op = acf[i + 1];
            if (n < 2 || n % 2 != 0 || i + n > acf.Length)
                throw new InvalidDataException($"ACF record at 0x{i:X}: length {n}");
            var w = new ushort[(n - 2) / 2];
            for (int k = 0; k < w.Length; k++)
                w[k] = BinaryPrimitives.ReadUInt16LittleEndian(acf[(i + 2 + 2 * k)..]);
            list.Add(new PodVaceCommand(i, op, w));
            i += n;
        }
        if (i != acf.Length)
            throw new InvalidDataException("ACF: a record runs past the end");
        return new PodVaceScript(list);
    }

    /// <summary>The pre-pass's sequences (op 5 records before the first op 1), in order: (frames, bytes).</summary>
    public IReadOnlyList<(int Frames, int Bytes)> Sequences() => PodVacePlayer.Sequences(Commands);

    /// <summary>Op 8's song: (file, number), or null.</summary>
    public (string File, int Number)? Song() => PodVacePlayer.SongOf(Commands);
}

/// <summary>
/// VACE's bitmaps (<c>.BMA</c>; docs/re/pod-vace.md section 3): sequences <c>[u32 size][u16 frames][u32 offset ×
/// frames]</c> then the frames, offsets from the sequence's start. A frame draws only its spans over the screen as it
/// stands (PoD vgadrv:6733, VGA.DRV entry 53).
/// </summary>
public sealed class PodVaceBitmaps : IPodVaceFrames
{
    public const int Width = 320, Height = 200;

    private readonly byte[] _bma;
    private readonly List<int> _frames = [];
    private readonly List<(int Start, int Size, int Frames)> _sequences = [];

    public PodVaceBitmaps(byte[] bma)
    {
        _bma = bma;
        int o = 0;
        while (o < bma.Length)
        {
            if (o + 6 > bma.Length)
                throw new InvalidDataException($"BMA: a sequence header at 0x{o:X} runs past the end");
            int size = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(bma.AsSpan(o)));
            int count = BinaryPrimitives.ReadUInt16LittleEndian(bma.AsSpan(o + 4));
            if (size < 6 + 4 * count || o + size > bma.Length)
                throw new InvalidDataException($"BMA: sequence at 0x{o:X} of size {size}");
            for (int k = 0; k < count; k++)
                _frames.Add(o + checked((int)BinaryPrimitives.ReadUInt32LittleEndian(bma.AsSpan(o + 6 + 4 * k))));
            _sequences.Add((o, size, count));
            o += size;
        }
    }

    /// <summary>Frames over all sequences, in file order (the script's op 3 count).</summary>
    public int FrameCount => _frames.Count;

    /// <summary>The sequences: file offset, byte size, frame count.</summary>
    public IReadOnlyList<(int Start, int Size, int Frames)> Sequences => _sequences;

    /// <summary>
    /// Frame <paramref name="frame"/> (counted over all sequences) onto a 320 × 200 screen of colour indices
    /// (PoD vgadrv:6850..69e9): u16 width, u16 height (skipped); rows: a row byte (FFh ends), spans <c>[u16 x, bit 15
    /// = the row's last][u8 width][u8 data length]</c> and packets: an odd byte <c>c</c> repeats the next byte
    /// <c>(c &gt;&gt; 1) + 1</c> times, an even one copies <c>(c &gt;&gt; 1) + 1</c> bytes. Spans are clipped to the
    /// screen as the driver's window clip does (PoD vgadrv:691c); no frame of PoD's files needs it.
    /// </summary>
    public void Draw(int frame, Span<byte> screen)
    {
        if (screen.Length < Width * Height)
            throw new ArgumentException("the screen is 320 x 200 bytes", nameof(screen));
        var b = _bma;
        int p = _frames[frame] + 4;
        while (true)
        {
            int y = b[p++];
            if (y == 0xFF)
                return;
            while (true)
            {
                int xw = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(p));
                int n = b[p + 3];
                p += 4;
                int x = xw & 0x7FFF, end = p + n;
                while (p < end)
                {
                    int c = b[p++], k = (c >> 1) + 1;
                    bool run = (c & 1) != 0;
                    for (int j = 0; j < k; j++, x++)
                    {
                        byte v = run ? b[p] : b[p + j];
                        if (x < Width && y < Height)
                            screen[y * Width + x] = v;
                    }
                    p += run ? 1 : k;
                }
                if ((xw & 0x8000) != 0)
                    break;
            }
        }
    }
}
