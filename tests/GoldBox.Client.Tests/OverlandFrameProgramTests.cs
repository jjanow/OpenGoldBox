using System.Text.Json;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Client.Tests;

/// <summary>
/// The overland interface's window layout 0x2E03F against the program itself: the private fixture
/// <c>program-v1.3/overland_frame.json</c> (<c>tools/scripts/por_overlandframe_oracle.py</c>, por_textdraw_oracle.py's EGA model) holds
/// the screen after its three windows. The Client must draw the same: the windows (1, 1)–(15, 15), (17, 1)–(38, 15) and
/// (1, 17)–(38, 22) in that order, each blanked and framed (<see cref="Chrome.Clear"/>, <see cref="Chrome.Box"/>; the
/// Amiga branch of ExploreScreen draws them so), and the DOS branch's frame cells (the outer box, the two dividers and
/// the braid cells (16, 0), (0, 16), (39, 16) with none at (16, 16) while <see cref="AreaLoop.OverlandLayout"/>) must
/// equal the program's frame cells.
/// </summary>
public class OverlandFrameProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "overland_frame.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/overland_frame.json";
        }
    }

    private static readonly (int X0, int Y0, int X1, int Y1)[] Windows = [(1, 1, 15, 15), (17, 1, 38, 15), (1, 17, 38, 22)];

    private static bool FrameCell(int c, int r) =>
        ((r is 0 or 16 or 23) && c <= 39) || ((c is 0 or 16 or 39) && r <= 23 && (c != 16 || r <= 16));

    [OracleFact]
    public void Overland_layout_matches_0x2E03F()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            Assert.True(k.GetProperty("error").ValueKind == JsonValueKind.Null);
            var want = TextDrawProgramTests.ProgramScreen(k);
            int seed = k.GetProperty("seed").GetInt32();
            // The windows as the Client composes them.
            var f = TextDrawProgramTests.Patterned(seed);
            foreach (var (x0, y0, x1, y1) in Windows)
            {
                for (int r = y0; r <= y1; r++)
                    Chrome.Clear(f, x0, r, x1 - x0 + 1);
                Chrome.Box(f, x0 - 1, y0 - 1, x1 + 1, y1 + 1);
            }
            Assert.Null(TextDrawProgramTests.Diff(want, f));
            // The DOS branch's frame (ExploreScreen: the outer box, the dividers, the braid cells but (16, 16)).
            var g = TextDrawProgramTests.Patterned(seed);
            Chrome.Box(g, 0, 0, 39, 23);
            Chrome.HLine(g, 16, 1, 38);
            Chrome.VLine(g, 16, 1, 15);
            foreach (var (c, r) in new[] { (16, 0), (0, 16), (39, 16) })
                Chrome.BraidCell(g, c, r, true);
            for (int r = 0; r < 25; r++)
                for (int c = 0; c < 40; c++)
                    if (FrameCell(c, r))
                        for (int j = 0; j < 8; j++)
                            for (int i = 0; i < 8; i++)
                                Assert.True(want[c * 8 + i, r * 8 + j] == g[c * 8 + i, r * 8 + j],
                                    $"seed {seed}: DOS frame cell ({c},{r}) pixel ({i},{j}): {g[c * 8 + i, r * 8 + j]}, program {want[c * 8 + i, r * 8 + j]}");
            n++;
        }
        Assert.True(n >= 10, $"{n} cases");
    }
}
