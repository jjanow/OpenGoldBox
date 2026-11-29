using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;
using GoldBox.Data.Por.Dosbox;
using GoldBox.Data.Games;

namespace GoldBox.Client.Tests;

/// <summary>
/// The overland view draw GAME.OVR 0x2DE38 (tile draw 0x31B5D → START 0x4F14) run against the program: the fixture
/// <c>program-v1.3/overland_draw.json.gz</c> (private, from <c>tools/scripts/por_overland_draw_oracle.py</c>) holds the
/// 120 × 120 view the program drew into the off-screen buffer for random windows and random values of the VM cells the
/// special-location rules read. <see cref="PorOverlandArt.DrawTiles"/> with the module's overland map and tiles must
/// give the same pixels.
/// </summary>
public class OverlandDrawProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "overland_draw.json.gz") : null;

    private static string? Game => Environment.GetEnvironmentVariable("GOLDBOX_POR_DIR") is { } g && Directory.Exists(g) ? g : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/overland_draw.json.gz";
            else if (Game is null)
                Skip = "needs GOLDBOX_POR_DIR";
        }
    }

    [OracleFact]
    public void The_overland_view_draw_matches_the_program()
    {
        using var doc = DrawProgramTests.Load(File_!);
        IGameContent content = PorModule.Open(PorModuleCache.Ensure(Game!, Path.Combine(Path.GetTempPath(), "goldbox-tests", "client-module-cache")));
        var art = PorOverlandArt.Load(content)!;
        var map = content.Overland()!;
        var fails = new List<string>();
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var cells = k.GetProperty("cells").EnumerateObject()
                .ToDictionary(p => Convert.ToUInt16(p.Name, 16), p => (ushort)p.Value.GetInt32());
            int left = k.GetProperty("left").GetInt32(), top = k.GetProperty("top").GetInt32();
            var f = DrawProgramTests.Background(168, 168, k.GetProperty("seed").GetInt32());
            art.DrawTiles(f, 0, 0, map, left, top, a => cells.GetValueOrDefault(a));
            var view = new byte[120 * 120];
            for (int y = 0; y < 120; y++)
                for (int x = 0; x < 120; x++)
                    view[y * 120 + x] = f[x, y];
            string d = DrawProgramTests.Diff(DrawProgramTests.Hex(k.GetProperty("view").GetString()!), view, 120);
            if (d != "")
                fails.Add($"view {left},{top} cells {string.Join(" ", cells.Select(c => $"{c.Key:X4}={c.Value:X}"))}: {d}");
            if (k.GetProperty("outside_changed").GetBoolean())
                fails.Add($"view {left},{top}: the program drew outside the view");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} cases differ:\n" + string.Join("\n", fails.Take(12)));
    }
}
