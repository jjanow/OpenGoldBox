using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's Modify <c>tpov_00ef:2653</c> against the program itself: the private fixture
/// <c>sotsb/program-v1.30/modify.json</c> (<c>tools/scripts/sotsb_create_oracle.py GAMEDIR modify</c>) holds records
/// Create made (some given other XP or a dual-class byte, so the routine refuses) and key sequences. Off the name field
/// the keys come from the menu, on it raw; <see cref="SotsbModify"/> must read each key the same way, say the same
/// refusal and leave the same record.
/// </summary>
public class SotsbModifyTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "modify.json");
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
                Skip = "needs the private fixture sotsb/program-v1.30/modify.json";
        }
    }

    [OracleFact]
    public void Modify_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var root = doc.RootElement;
        var ds = Convert.FromHexString(root.GetProperty("ds").GetString()!);
        var recalc = new SotsbRecalc(ds);
        var fails = new List<string>();
        int n = 0, refused = 0, kept = 0;
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            n++;
            string what = $"case {n}";
            var c = new EclCharacter(Convert.FromHexString(k.GetProperty("before").GetString()!), EclCharacter.SotsbRecordSize);
            var said = k.GetProperty("said").EnumerateArray().Select(s => $"{s[0].GetInt32()} {s[1].GetString()}").ToList();
            var keys = k.GetProperty("keys").EnumerateArray()
                .Select(x => (Ext: x[0].GetInt32() != 0, Code: x[1].ValueKind == JsonValueKind.String ? 0x1B : x[1].GetInt32()))
                .ToList();
            var used = k.GetProperty("used").EnumerateArray().Select(u => u[0].GetString()!).ToList();
            var gotSaid = new List<string>();
            var gotUsed = new List<string>();
            if (!SotsbModify.Allowed(c.Record))
            {
                refused++;
                gotSaid.Add($"14 {c.Name} can't be modified.");
            }
            else
            {
                var m = new SotsbModify(c, ds, recalc);
                int i = 0;
                while (!m.Done && i < keys.Count)
                {
                    var (ext, code) = keys[i++];
                    if (m.Field == SotsbModify.NameField)
                    {
                        gotUsed.Add("raw");
                        // an extended raw key is 0, then its code
                        var (key, kext) = ext ? m.NameKey(0, code) : m.NameKey(code);
                        m.Key(key, kext);
                    }
                    else
                    {
                        gotUsed.Add("menu");
                        m.Key(code == 0x1B && !ext ? 0 : code, ext);
                    }
                }
                if (m.Kept)
                    kept++;
            }
            if (!said.SequenceEqual(gotSaid))
                fails.Add($"{what}: said {string.Join("|", said)} / {string.Join("|", gotSaid)}");
            if (!used.SequenceEqual(gotUsed))
                fails.Add($"{what}: keys read {string.Join(",", used)} / {string.Join(",", gotUsed)}");
            var after = Convert.FromHexString(k.GetProperty("after").GetString()!);
            var at = Enumerable.Range(0, after.Length).Where(i => after[i] != c.Record[i]).ToList();
            if (at.Count > 0)
                fails.Add($"{what}: record at {string.Join(",", at.Select(i => $"{i:X}:{after[i]:X2}/{c.Record[i]:X2}"))}");
        }
        Assert.True(n >= 700 && refused > 50 && kept > 200, $"{n} cases, {refused} refused, {kept} kept");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} cases differ:\n" + string.Join("\n", fails.Take(8)));
    }
}
