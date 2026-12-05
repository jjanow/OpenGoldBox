using System.Text.Json;
using GoldBox.Core.Explore;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's 3D backdrop against the program itself: the private fixture <c>cotab/backdrop-oracle.json</c>
/// (<c>tools/scripts/cotab_backdrop_oracle.py</c>, cotab-program-tables.md §4b) holds the CGA band maps
/// <c>tpov_010d:0014</c> / <c>:0048</c> / <c>:007c</c> on every byte, the draw <c>tpov_0116:0184</c> (its fills and
/// pictures logged) and the redraw <c>tpov_010d:00ba</c> run under emulation on made-up states.
/// </summary>
public class CotabBackdropProgramTests
{
    private static readonly string? File_ = CotabData.Fixtures is { } d ? Path.Combine(d, "backdrop-oracle.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture cotab/backdrop-oracle.json";
        }
    }

    private static int[] Ints(JsonElement e) => e.EnumerateArray().Select(v => v.GetInt32()).ToArray();

    [OracleFact]
    public void Backdrop_routines_match_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var sky = Ints(doc.RootElement.GetProperty("skyList")).Select(v => (byte)v).ToArray();
        var fails = new List<string>();
        var kinds = new Dictionary<string, int>();
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string kind = k.GetProperty("kind").GetString()!;
            kinds[kind] = kinds.GetValueOrDefault(kind) + 1;
            if (kind == "map")
            {
                byte arg = (byte)k.GetProperty("arg").GetInt32();
                int want = k.GetProperty("result").GetInt32();
                string r = k.GetProperty("routine").GetString()!;
                int got = r switch
                {
                    "horizon1" => BackdropRule.Horizon1(arg),
                    "horizon2" => BackdropRule.Horizon2(arg),
                    _ => BackdropRule.Ground(arg),
                };
                if (got != want)
                    fails.Add($"{r}({arg:X2}): {got} != {want}");
            }
            else if (kind == "draw")
            {
                int video = k.GetProperty("video").GetInt32();
                var b = Ints(k.GetProperty("bands"));
                int facing = k.GetProperty("facing").GetInt32(), hour = k.GetProperty("hour").GetInt32();
                int ev = k.GetProperty("event").GetInt32();
                var want = new List<string>();
                foreach (var c in k.GetProperty("calls").EnumerateArray())
                {
                    var w = c.EnumerateArray().ToArray();
                    // fill: screen ptr (2 words), pattern ptr (2), colour, rows, x, y, last; picture: screen ptr (2),
                    // picture ptr (offset = the DS pointer's address, segment), flag, flag, row, column
                    want.Add(w[0].GetString() == "fill"
                        ? $"fill {w[5].GetInt32()} {w[6].GetInt32()} y{w[8].GetInt32()}"
                        : $"pic {w[3].GetInt32():X4} {w[5].GetInt32()},{w[6].GetInt32()} {w[7].GetInt32()},{w[8].GetInt32()}");
                }
                var bd = new Backdrop((byte)b[0], (byte)b[1], (byte)b[2], (byte)b[3]);
                var got = CotabBackdrop.Fills(video, bd).Select(f => $"fill {f.Colour} {f.Rows} y{f.Y}")
                    .Concat(CotabBackdrop.Pictures(video, (byte)b[0], ev, facing, hour)
                        .Select(p => $"pic {(int)p.Picture:X4} 1,0 {p.Row},{p.Column}")).ToList();
                if (!got.SequenceEqual(want))
                    fails.Add($"draw video {video} bands {string.Join(",", b)} facing {facing} hour {hour} event {ev:X2}: " +
                              $"[{string.Join("; ", got)}] != [{string.Join("; ", want)}]");
            }
            else
            {
                var bf = Ints(k.GetProperty("before"));
                var words = k.GetProperty("words");
                var s0 = new CotabBackdrop.RedrawState((byte)bf[0], (byte)bf[1], (byte)bf[2], (byte)bf[3], (byte)bf[4], 0,
                    (byte)k.GetProperty("ds759ABefore").GetInt32());
                var (s, walls, clear) = CotabBackdrop.Redraw(s0, sky, k.GetProperty("video").GetInt32(),
                    k.GetProperty("flag8B81").GetInt32() != 0, (byte)k.GetProperty("c7602").GetInt32(),
                    (byte)k.GetProperty("c7603").GetInt32(), (byte)k.GetProperty("ds72A4").GetInt32(),
                    (byte)k.GetProperty("ds4FE0").GetInt32(), words.GetProperty("1CC").GetInt32(),
                    words.GetProperty("1F6").GetInt32(), words.GetProperty("1FA").GetInt32(), words.GetProperty("1FC").GetInt32(),
                    (byte)k.GetProperty("event").GetInt32());
                var after = Ints(k.GetProperty("after"));
                var calls = k.GetProperty("calls").EnumerateArray().Select(c => c[0].GetString()).ToList();
                int ev722D = k.GetProperty("ds722D").GetInt32();
                if (s.Sky != after[0] || s.Horizon1 != after[1] || s.Horizon2 != after[2] || s.Ground != after[3]
                    || s.B7228 != after[4] || s.B759A != k.GetProperty("ds759A").GetInt32()
                    || (walls && s.EventHere != ev722D)
                    || walls != calls.Contains("walls") || clear != calls.Contains("clear"))
                    fails.Add($"redraw {k}: got {s} walls {walls} clear {clear}");
            }
        }
        Assert.True(kinds.GetValueOrDefault("map") == 768 && kinds.GetValueOrDefault("draw") > 500 && kinds.GetValueOrDefault("redraw") > 500,
            string.Join(", ", kinds));
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(20)));
    }
}
