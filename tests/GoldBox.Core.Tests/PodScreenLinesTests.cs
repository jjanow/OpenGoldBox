using System.Text.Json;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's screen-line routines of root segments 0142 and 047F against the program itself: the private fixture
/// <c>pod/program-v1.10/root_lines.json</c> (<c>tools/scripts/pod_root_lines_oracle.py</c>, docs/re/pod-start-menu.md
/// section 11): PoD <c>root:15e7</c>, <c>root:160f</c>, <c>root:56f7</c>, <c>root:578d</c>, <c>root:5715</c>,
/// <c>root:5754</c> make the same calls; PoD <c>root:57e0</c> pads the same.
/// </summary>
public class PodScreenLinesTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "root_lines.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture pod/program-v1.10/root_lines.json";
        }
    }

    [OracleFact]
    public void Screen_lines_match_the_program_root_15e7_160f_56f7_578d_5715_5754_57e0_PoD()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            string r = c.GetProperty("routine").GetString()!;
            var a = c.GetProperty("args").EnumerateArray().Select(x => x.GetInt32()).ToArray();
            if (r == "root:57e0")
            {
                Assert.Equal(c.GetProperty("out").GetString(), PodScreenLines.PadLeft(c.GetProperty("text").GetString()!, a[0]));
                continue;
            }
            var want = c.GetProperty("calls").EnumerateArray()
                .Select(x => string.Join(",", x.EnumerateArray().Select(y => y.ValueKind == JsonValueKind.String ? y.GetString() : y.GetInt32().ToString())))
                .ToList();
            string? text = want.Select(w => w.Split(',')).Where(p => p[0] is "root:531e" or "root:4b44").Select(p => p[^1]).FirstOrDefault();
            var got = (r switch
            {
                "root:15e7" => PodScreenLines.WindowCleared(),
                "root:160f" => PodScreenLines.UpperWindowCleared(),
                "root:578d" => PodScreenLines.BottomCleared(),
                "root:5715" => PodScreenLines.PressKey(text!),
                "root:5754" => PodScreenLines.Loading(text!),
                _ => PodScreenLines.BoxBlank((byte)a[0], (byte)a[1], (byte)a[2], (byte)a[3]),
            }).Select(x => x.ToString()).ToList();
            Assert.Equal(want, got);
        }
        Assert.Equal(305, n);
    }
}
