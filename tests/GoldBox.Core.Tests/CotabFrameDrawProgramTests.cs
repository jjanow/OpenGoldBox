using System.Text.Json;
using GoldBox.Core.Explore;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's picture frame draw <c>tpov_0110:000a</c> against the program itself: the private fixture
/// <c>cotab/framedraw-oracle.json</c> (<c>tools/scripts/cotab_framedraw_oracle.py</c>, cotab-ecl.md §5 CLEARBOX)
/// holds 600 emulated calls with the copy <c>root:3347</c>, the recolour <c>root:3853</c>, the buffer draw
/// <c>root:2c23</c> and the blit <c>root:3548</c> trapped and logged.
/// </summary>
public class CotabFrameDrawProgramTests
{
    private static readonly string? File_ = CotabData.Fixtures is { } d ? Path.Combine(d, "framedraw-oracle.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture cotab/framedraw-oracle.json";
        }
    }

    private const int Ds = 0x0ABE, ScreenOffset = 0x0B5C, ScreenSegment = 0x5002; // the oracle's marker in DS:5002

    [OracleFact]
    public void The_frame_draw_makes_the_programs_calls()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, drawn = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            int seg = k.GetProperty("segment").GetInt32(), off = k.GetProperty("offset").GetInt32();
            var ours = CotabPictures.FrameDraw(
                (seg | off) != 0, (ushort)k.GetProperty("cell4CFF").GetInt32(), (byte)k.GetProperty("flag").GetInt32(),
                (ushort)k.GetProperty("column").GetInt32(), (ushort)k.GetProperty("row").GetInt32());
            // The program's calls as words, nearest argument first; ours spelled the same way. The buffer draw's two
            // flags are bytes pushed as words: the high byte is what AH held (0xFF after a row of 0), not an argument.
            var want = k.GetProperty("calls").EnumerateArray()
                .Select(c => string.Join(' ', c.EnumerateArray().Select((v, i) =>
                    c[0].GetString() == "picture" && i is 5 or 6 ? (v.GetInt32() & 0xFF).ToString() : v.ToString())))
                .ToArray();
            var got = ours.Select(c => c.Call switch
            {
                CotabPictures.FrameDrawCall.Copy => $"copy {off} {seg} {c.Row} {c.Column}",
                CotabPictures.FrameDrawCall.Recolour => $"recolour {off} {seg} 1 0 {0x0AAA} {Ds} {0x0A9A} {Ds}",
                CotabPictures.FrameDrawCall.Picture => $"picture {ScreenOffset} {ScreenSegment} {off} {seg} 0 0 {c.Row} {c.Column}",
                _ => "blit",
            }).ToArray();
            if (want.Length > 0)
                drawn++;
            if (!want.SequenceEqual(got))
                fails.Add($"case {n}: program [{string.Join("; ", want)}] ours [{string.Join("; ", got)}]");
        }
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(10)));
        Assert.Equal(600, n);
        Assert.InRange(drawn, 300, 600);
    }

    /// <summary>CLEARBOX's call: flag 1 at (3, 3), so the buffer draw at cell (2, 2), the view box's corner, whatever the set.</summary>
    [Fact]
    public void Clearbox_draws_the_loaded_frame_through_the_buffer_at_the_view_boxs_corner()
    {
        Assert.Equal(
            [new(CotabPictures.FrameDrawCall.Picture, 2, 2), new(CotabPictures.FrameDrawCall.Blit, 0, 0)],
            CotabPictures.FrameDraw(true, 0, 1, 3, 3));
        Assert.Empty(CotabPictures.FrameDraw(false, 0, 1, 3, 3));
    }
}
