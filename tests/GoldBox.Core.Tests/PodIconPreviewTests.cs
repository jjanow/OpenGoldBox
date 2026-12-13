using System.Text.Json;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// The icon editor's preview PoD <c>tpov_0075:3a62</c> against the program itself: the private fixture
/// <c>pod/program-v1.10/icon_preview.json</c> (<c>tools/scripts/pod_icon_preview_oracle.py</c>, docs/re/pod-start-menu.md
/// section 3). <see cref="PodIconPreview"/> must make the same calls with the same words in the same order.
/// </summary>
public class PodIconPreviewTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "icon_preview.json");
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
                Skip = "needs the private fixture pod/program-v1.10/icon_preview.json";
        }
    }

    [OracleFact]
    public void Preview_matches_the_program_tpov_0075_3a62_PoD()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var a = c.GetProperty("args").EnumerateArray().Select(x => x.GetInt32()).ToArray();
            var want = c.GetProperty("calls").EnumerateArray()
                .Select(x => string.Join(",", x.EnumerateArray().Select(y => y.ValueKind == JsonValueKind.String ? y.GetString() : y.GetInt32().ToString())))
                .ToList();
            var got = PodIconPreview.Calls((byte)a[0], (byte)a[1]).Select(x => x.ToString()).ToList();
            Assert.Equal(want, got);
        }
        Assert.Equal(200, n);
    }
}
