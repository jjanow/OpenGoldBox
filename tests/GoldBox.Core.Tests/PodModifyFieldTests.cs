using System.Text.Json;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's Modify field drawing <c>tpov_0075:2526</c> against the program: the private fixture
/// <c>pod/program-v1.10/modify_field.json</c> (<c>tools/scripts/pod_modify_field_oracle.py</c>).
/// </summary>
public class PodModifyFieldTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "modify_field.json");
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
                Skip = "needs the private fixture pod/program-v1.10/modify_field.json";
        }
    }

    [OracleFact]
    public void Field_draw_matches_the_program_tpov_0075_2526_PoD()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var rec = new byte[0x1FE];
            string name = c.GetProperty("name").GetString()!;
            rec[0] = (byte)name.Length;
            System.Text.Encoding.Latin1.GetBytes(name).CopyTo(rec, 1);
            var got = PodModifyField.Draw(c.GetProperty("field").GetInt32(), c.GetProperty("lit").GetInt32() != 0, rec,
                c.GetProperty("cursor").GetInt32()).Select(d => d.ToString()).ToList();
            var want = c.GetProperty("out").EnumerateArray()
                .Select(l => string.Join(",", l.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : x.ToString())))
                .ToList();
            Assert.True(want.SequenceEqual(got), $"case {n}: want [{string.Join("; ", want)}] got [{string.Join("; ", got)}]");
        }
        Assert.True(n >= 300);
    }
}
