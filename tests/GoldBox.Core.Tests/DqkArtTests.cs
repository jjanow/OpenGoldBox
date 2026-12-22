using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;

namespace GoldBox.Core.Tests;

/// <summary>DQK's art parts (docs/re/survey-dqk.md section 5): the kinds' byte orders on small made-up parts, and every
/// part of every <c>.TLB</c> of the game (<c>GOLDBOX_DQK_DIR</c>; skipped without).</summary>
public sealed class DqkArtTests
{
    private static byte[] Part(byte kind, byte columns, byte height, params byte[] body) => [height, 0, 0xFE, 0xFF, 3, 0, columns, kind, .. body];

    [Fact]
    public void Planes_are_whole_and_packed_lines_hold_their_four_planes()
    {
        byte[] body = [.. Enumerable.Range(0, 16).Select(i => (byte)i)]; // 8 × 2
        var planar = DqkPicture.Decode(Part(0x10, 2, 2, body))!;
        Assert.Equal((8, 2, -2, 3), (planar.Width, planar.Height, planar.X, planar.Y));
        Assert.Equal([0, 4, 8, 12, 1, 5, 9, 13, 2, 6, 10, 14, 3, 7, 11, 15], planar.Pixels);
        Assert.Null(planar.Clear);
        var packed = DqkPicture.Decode(Part(0x12, 2, 2, [15, .. body]))!;
        Assert.Equal([0, 2, 4, 6, 1, 3, 5, 7, 8, 10, 12, 14, 9, 11, 13, 15], packed.Pixels);
    }

    [Fact]
    public void See_through_pixels()
    {
        Assert.Equal([false, true, false, false], DqkPicture.Decode(Part(0x15, 1, 1, 1, 0xFF, 0, 4))!.Clear!);
        var masked = DqkPicture.Decode(Part(0x11, 1, 1, 0, 0xFF, 0, 0xFF, 1, 2, 3, 4))!;
        Assert.Equal([1, 2, 3, 4], masked.Pixels);
        Assert.Equal([false, true, false, true], masked.Clear!);
        // Plane 0: skip one, copy one; planes 1 and 2 empty; plane 3: copy two.
        var runs = DqkPicture.Decode(Part(0x17, 2, 1, 0xFF, 1, 9, 0, 0, 0, 2, 7, 8, 0))!;
        Assert.Equal([0, 0, 0, 7, 9, 0, 0, 8], runs.Pixels);
        Assert.Equal([true, true, true, false, false, true, true, false], runs.Clear!);
        Assert.Throws<InvalidDataException>(() => DqkPicture.Decode(Part(0x17, 1, 1, 2, 1, 1, 0)));
        Assert.Throws<InvalidDataException>(() => DqkPicture.Decode(Part(0x10, 1, 1, 1)));
    }

    [DqkFact]
    public void Every_part_decodes()
    {
        var kinds = new SortedDictionary<DqkArtKind, int>();
        int cycles = 0;
        void Walk(string at, HlibFile lib)
        {
            foreach (int id in lib.Ids)
            {
                var part = lib.Entry(id)!;
                if (HlibFile.IsHlib(part))
                {
                    Walk($"{at} {id}", new HlibFile(part));
                    continue;
                }
                var kind = DqkPicture.KindOf(part);
                kinds[kind] = kinds.GetValueOrDefault(kind) + 1;
                if (kind == DqkArtKind.Colours)
                {
                    var c = DqkColours.Decode(part);
                    cycles += c.Cycles.Count;
                    Assert.All(c.Cycles, r => Assert.InRange(r.First + r.Count, 1, 256));
                }
                else if (kind != DqkArtKind.List)
                {
                    var p = DqkPicture.Decode(part);
                    Assert.True(p is not null, $"{at} {id}: kind {kind}");
                    Assert.Equal(p.Width * p.Height, p.Pixels.Length);
                }
            }
        }
        var files = Directory.EnumerateFiles(DqkData.Open().Root, "*.TLB", SearchOption.AllDirectories).ToList();
        Assert.Equal(19, files.Count);
        foreach (var f in files)
            Walk(Path.GetFileName(f), new HlibFile(File.ReadAllBytes(f)));
        Assert.Equal(new Dictionary<DqkArtKind, int>
        {
            [DqkArtKind.Planar] = 392, [DqkArtKind.Masked] = 21, [DqkArtKind.Packed] = 78, [DqkArtKind.Keyed] = 1162,
            [DqkArtKind.Runs] = 197, [DqkArtKind.Colours] = 170, [DqkArtKind.List] = 7,
        }, kinds.ToDictionary());
        Assert.True(cycles > 0);
    }
}
