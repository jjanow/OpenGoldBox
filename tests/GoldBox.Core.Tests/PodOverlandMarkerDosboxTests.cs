using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's overland party marker (tpov_00ff:0000 / :00cc, <see cref="PodOverlandMarker"/>) against DOSBox-X frames
/// (tests/fixtures-private/pod/dosbox-v1.10/view/overland_a/b/c.png, s176 lane A3): the gate save's NEWECL to script 17
/// at ($0025, $0026) = (6, 12), then Up (6, 11), then Right (7, 11). Between two frames only the two marker cells
/// change, and they are cell (x + 1, y + 1) of 8 × 8 pixels.
/// </summary>
public class PodOverlandMarkerDosboxTests
{
    private static string? Frame(string name)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "dosbox-v1.10", "view", name + ".png");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class FrameFactAttribute : FactAttribute
    {
        public FrameFactAttribute()
        {
            if (Frame("overland_a") is null)
                Skip = "needs the private frames pod/dosbox-v1.10/view/overland_*.png";
        }
    }

    private static (int X0, int Y0, int X1, int Y1) DiffBox(string a, string b)
    {
        var (w, h, pa) = GoldBox.Data.Module.IndexedPng.Decode(File.ReadAllBytes(Frame(a)!));
        var ra = GoldBox.Data.Module.IndexedPng.Palette(File.ReadAllBytes(Frame(a)!))!;
        var (_, _, pb) = GoldBox.Data.Module.IndexedPng.Decode(File.ReadAllBytes(Frame(b)!));
        var rb = GoldBox.Data.Module.IndexedPng.Palette(File.ReadAllBytes(Frame(b)!))!;
        int x0 = w, y0 = h, x1 = -1, y1 = -1;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = pa[y * w + x], j = pb[y * w + x];
                if (ra[3 * i] == rb[3 * j] && ra[3 * i + 1] == rb[3 * j + 1] && ra[3 * i + 2] == rb[3 * j + 2])
                    continue;
                (x0, y0, x1, y1) = (Math.Min(x0, x), Math.Min(y0, y), Math.Max(x1, x), Math.Max(y1, y));
            }
        return (x0, y0, x1, y1);
    }

    private static (int X, int Y) Pixel(int x, int y)
    {
        var m = new EclMemory(profile: EclProfiles.Pod110);
        m.PodGlobals[PodExplore.OverlandXByte] = (byte)x;
        m.PodGlobals[PodExplore.OverlandYByte] = (byte)y;
        var (c, r) = PodOverlandMarker.CellOf(m);
        return (c * PodOverlandMarker.Cell, r * PodOverlandMarker.Cell);
    }

    [FrameFact]
    public void Marker_cells_match_the_dosbox_frames()
    {
        // Up: (6, 12) → (6, 11): the changed pixels span both cells, one column of cells
        var (ax, ay) = Pixel(6, 12);
        var (bx, by) = Pixel(6, 11);
        Assert.Equal((Math.Min(ax, bx), Math.Min(ay, by)), (DiffBox("overland_a", "overland_b").X0, DiffBox("overland_a", "overland_b").Y0));
        var ab = DiffBox("overland_a", "overland_b");
        Assert.True(ab.X1 < bx + 8 && ab.Y1 < ay + 8, $"{ab}");
        Assert.Equal((56, 96), (bx, by));
        // Right: (6, 11) → (7, 11)
        var (cx, cy) = Pixel(7, 11);
        var bc = DiffBox("overland_b", "overland_c");
        Assert.Equal((bx, by), (bc.X0, bc.Y0));
        Assert.True(bc.X1 < cx + 8 && bc.Y1 < cy + 8 && bc.X1 >= cx, $"{bc}");
    }
}
