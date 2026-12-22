using System.Text;
using System.Text.Json;
using GoldBox.Core.Game;
using GoldBox.Data.Cok;
using GoldBox.Data.Cotab;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's item name routine <c>tpov_00e6:0488</c> (<see cref="ItemNames.Compose"/> with <c>cok</c>) against the program
/// under unicorn (tools/scripts/cok_names_oracle.py; private fixture tests/fixtures-private/cok/program-v1.2/names.json,
/// 1000 items): the name stored in the item, with the "* " of a party that has effect 5.
/// </summary>
public class CokItemNamesProgramTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "names.json");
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
                Skip = "needs the private fixture tests/fixtures-private/cok/program-v1.2/names.json";
            else if (!CokData.Present)
                Skip = CokData.SkipReason;
        }
    }

    /// <summary>Every case without the readied column (our pages draw that column themselves) equals the program.</summary>
    [OracleFact]
    public void Item_names_match_the_program()
    {
        var words = CokProgram.Open(CokData.Open())!.ItemWords();
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0;
        var wrong = new List<string>();
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            if (c.GetProperty("column").GetInt32() != 0)
                continue;
            var hex = c.GetProperty("item").GetString()!;
            string want = Encoding.Latin1.GetString(Convert.FromHexString(c.GetProperty("name").GetString()!));
            string got = ItemNames.Compose(Convert.FromHexString(hex),
                w => words.GetValueOrDefault(CotabTextCatalog.ItemWordKey + w, ""), c.GetProperty("detect").GetBoolean(), cotab: true, cok: true);
            if (want != got)
                wrong.Add($"{hex[0x5C..]}: want [{want}] got [{got}]");
            n++;
        }
        Assert.True(wrong.Count == 0, $"{wrong.Count} of {n}: " + string.Join("\n", wrong.Take(12)));
        Assert.True(n > 500);
    }
}
