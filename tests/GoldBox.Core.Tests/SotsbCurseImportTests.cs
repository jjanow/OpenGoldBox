using System.Text.Json;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's import of a Curse character <c>tpov_00f8:13c3</c> against the program itself: the private fixture
/// <c>sotsb/program-v1.30/curse_import.json</c> (<c>tools/scripts/sotsb_curse_import_oracle.py</c>) holds made-up
/// 0x1A6-byte Curse records and the 439-byte records the routine made of them.
/// </summary>
public class SotsbCurseImportTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "curse_import.json");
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
                Skip = "needs the private fixture sotsb/program-v1.30/curse_import.json";
        }
    }

    [OracleFact]
    public void Import_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var root = doc.RootElement;
        var ds = new byte[0x10000];
        int b = root.GetProperty("ds_base").GetInt32();
        Convert.FromHexString(root.GetProperty("ds").GetString()!).CopyTo(ds, b);
        var fails = new List<string>();
        int n = 0, hangs = 0;
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            n++;
            var guy = Convert.FromHexString(k.GetProperty("guy").GetString()!);
            var got = SotsbCurseImport.Import(guy, ds);
            if (k.GetProperty("record").ValueKind == JsonValueKind.Null)
            {
                // the program loops for ever on a name of spaces only (original bug): the port leaves it empty
                hangs++;
                if (got[0] != 0)
                    fails.Add($"case {n}: a name of spaces should end empty");
                continue;
            }
            var want = Convert.FromHexString(k.GetProperty("record").GetString()!);
            var at = Enumerable.Range(0, want.Length).Where(i => want[i] != got[i]).ToList();
            if (at.Count > 0)
                fails.Add($"case {n}: at {string.Join(",", at.Take(12).Select(i => $"{i:X}:{want[i]:X2}/{got[i]:X2}"))}");
        }
        Assert.True(n - hangs > 500, $"{n} cases, {hangs} hangs");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} cases differ:\n" + string.Join("\n", fails.Take(8)));
    }
}
