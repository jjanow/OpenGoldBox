using System.Text;
using System.Text.Json;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's shop stock list <c>tpov_004a:004e</c> (<see cref="CokShop.ListPrice"/> in <see cref="CotabVenues.ListRow"/>,
/// the rows the Client's Buy list shows) against the program under unicorn (tools/scripts/cok_shoplist_oracle.py;
/// private fixture tests/fixtures-private/cok/program-v1.2/shoplist.json, 300 cases): each row and the value words after.
/// </summary>
public class CokShopListProgramTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "shoplist.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/cok/program-v1.2/shoplist.json";
        }
    }

    /// <summary>CoK <c>tpov_004a:004e</c>: every row and every value word after equals the program.</summary>
    [OracleFact]
    public void Cok_shop_list_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            int cls = c.GetProperty("class").GetInt32();
            var rows = c.GetProperty("rows").EnumerateArray().Select(r => r.GetString()!).ToList();
            var after = c.GetProperty("values_after").EnumerateArray().Select(v => v.GetInt32()).ToList();
            int k = 0;
            foreach (var h in c.GetProperty("items").EnumerateArray())
            {
                var it = Convert.FromHexString(h.GetString()!);
                string name = Encoding.Latin1.GetString(it, 1, it[0]);
                string row = CotabVenues.ListRow(name, CokShop.ListPrice(it, cls));
                Assert.True(rows[k] == row, $"case {n} item {k}: '{rows[k]}' vs '{row}'");
                Assert.True(after[k] == (it[0x3A] | it[0x3B] << 8), $"case {n} item {k}: value");
                k++;
            }
            Assert.Equal(rows.Count, k);
            n++;
        }
        Assert.Equal(300, n);
    }
}
