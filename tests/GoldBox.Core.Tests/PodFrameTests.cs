using System.Text.Json;
using GoldBox.Core.Explore;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's window frames (docs/re/pod-view3d.md section 5) against the program (fixture <c>pod/program-v1.10/frame.json</c>,
/// <c>tools/scripts/pod_frame_oracle.py</c>) and DOSBox-X (the frames of <c>pod/dosbox-v1.10/view/</c>).
/// </summary>
public sealed class PodFrameTests
{
    private static string Path_(params string[] parts)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine([d.FullName, "tests", "fixtures-private", "pod", .. parts]);
            if (File.Exists(p))
                return p;
        }
        throw new FileNotFoundException(string.Join("/", parts));
    }

    private static readonly Lazy<IReadOnlyDictionary<string, PodFrame.Layout>> Layouts =
        new(() => PodFrames.Layouts(PodProgram.Open(PodData.Dir!)!)!);

    /// <summary>
    /// PoD <c>tpov_017e:02e6</c> on 200 random runs and the five layouts PoD <c>root:14e6</c>, <c>root:1557</c>,
    /// PoD <c>root:153b</c>, <c>root:159b</c>, <c>root:14f4</c>: every piece put (in order) and CLEARBOX, and the text window.
    /// </summary>
    [PodFact]
    public void The_frames_are_the_programs()
    {
        var root = JsonDocument.Parse(File.ReadAllText(Path_("program-v1.10", "frame.json"))).RootElement;
        static List<int[]> Puts(JsonElement log) => [.. log.EnumerateArray().Where(e => e[0].GetString() == "put")
            .Select(e => e.EnumerateArray().Skip(1).Select(v => v.GetInt32()).ToArray())];
        foreach (var r in root.GetProperty("runs").EnumerateArray())
        {
            var a = r.GetProperty("args").EnumerateArray().Select(v => v.GetInt32()).ToArray();
            var got = Puts(r.GetProperty("log"));
            var want = PodFrame.Run(a[0], a[1], a[2], a[3], a[4], a[5]);
            Assert.Equal(want.Select(p => new[] { 0, 0, 296 + p.Piece, p.Row, p.Column }), got);
        }
        var names = new Dictionary<int, string> { [0x14E6] = "outer", [0x1557] = "text", [0x153B] = "view", [0x159B] = "wide", [0x14F4] = "clearOuter" };
        foreach (var l in root.GetProperty("layouts").EnumerateArray())
        {
            var layout = Layouts.Value[names[l.GetProperty("at").GetInt32()]];
            Assert.Equal(layout.Pieces.Select(p => new[] { 0, 0, 296 + p.Piece, p.Row, p.Column }), Puts(l.GetProperty("log")));
            var clears = l.GetProperty("log").EnumerateArray().Where(e => e[0].GetString() == "clear")
                .Select(e => new PodFrame.Box(e[1].GetInt32(), e[2].GetInt32(), e[3].GetInt32(), e[4].GetInt32())).ToList();
            Assert.Equal(layout.Clears, clears);
            var w = l.GetProperty("window").EnumerateArray().Select(v => v.GetInt32()).ToArray();
            if (layout.TextWindow is { } t)
                Assert.Equal([t.X1, t.Y1, t.X2, t.Y2], w);
        }
    }

    /// <summary>
    /// The 3D screen's frame (layout PoD <c>root:153b</c>) drawn with BORDERS 0 (<c>temple_n</c>) and BORDERS 1
    /// (<c>view_kind4</c>, global byte 0x39 = 1), each piece plain at pixel (8·col, 8·row) through a DAC with the block's
    /// colours 16..31: every frame cell's pixels equal DOSBox-X.
    /// </summary>
    [PodTheory]
    [InlineData("temple_n", 0)]
    [InlineData("view_kind4", 1)]
    public void The_frame_matches_dosbox(string frame, int borders)
    {
        var bytes = File.ReadAllBytes(Path_("dosbox-v1.10", "view", frame + ".png"));
        var (_, _, px) = IndexedPng.Decode(bytes);
        var rgb = IndexedPng.Palette(bytes)!;
        var art = PodViewArt.FromGameDirectory(PodData.Dir!);
        art.LoadBorders(borders);
        var b = art.Blocks[2]!;
        var dac = VgaPalette.WithEga();
        dac.Load(b.Colours.First, b.Colours.Rgb6);
        var f = new IndexedFrame(320, 200);
        var pieces = Layouts.Value["view"].Pieces;
        foreach (var p in pieces)
            VgaDraw.Picture(f, 8 * p.Column, 8 * p.Row, 8, 8, b.Items[p.Piece]);
        int diff = 0, cells = 0;
        foreach (var (c, r) in pieces.Select(p => (p.Column, p.Row)).Distinct())
        {
            cells++;
            for (int y = 8 * r; y < 8 * r + 8; y++)
                for (int x = 8 * c; x < 8 * c + 8; x++)
                {
                    int k = px[y * 320 + x];
                    if (dac.Colour(f[x, y]) != (rgb[3 * k], rgb[3 * k + 1], rgb[3 * k + 2]))
                        diff++;
                }
        }
        Assert.True(cells > 150);
        Assert.Equal(0, diff);
    }
}
