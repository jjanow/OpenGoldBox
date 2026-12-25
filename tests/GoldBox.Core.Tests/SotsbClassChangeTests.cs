using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's class change <c>tpov_0164:0f49</c> against the program itself: the private fixture
/// <c>sotsb/program-v1.30/classchange.json</c> (<c>tools/scripts/sotsb_classchange_oracle.py</c>) holds made-up records,
/// items and list answers. <see cref="SotsbClassChange"/> with <see cref="SotsbRecalc.AfterClassChange"/> must offer the
/// same classes, say the same and leave the same record and readied bytes.
/// </summary>
public class SotsbClassChangeTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "classchange.json");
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
                Skip = "needs the private fixture sotsb/program-v1.30/classchange.json";
        }
    }

    [OracleFact]
    public void Change_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var root = doc.RootElement;
        var ds = Convert.FromHexString(root.GetProperty("ds").GetString()!);
        string ClassName(int k) => System.Text.Encoding.Latin1.GetString(ds, SotsbTraining.ClassNames + 27 * k + 1,
            ds[SotsbTraining.ClassNames + 27 * k]);
        var change = new SotsbClassChange(ds);
        var recalc = new SotsbRecalc(ds) { FaithfulHumanThiefRow = true, FaithfulAttackRate = true, ThiefDexAsProgram = true }; // the program's row 6 (oracle)
        var fails = new List<string>();
        int n = 0, changed = 0;
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            n++;
            var c = new EclCharacter(Convert.FromHexString(k.GetProperty("record").GetString()!), EclCharacter.SotsbRecordSize);
            c.Items.AddRange(k.GetProperty("items").EnumerateArray().Select(i => Convert.FromHexString(i.GetString()!)));
            var table = k.GetProperty("table").EnumerateObject()
                .ToDictionary(p => int.Parse(p.Name), p => Convert.FromHexString(p.Value.GetString()!));
            int pick = k.GetProperty("pick").GetInt32();
            var log = new List<string>();
            int answer = SotsbClassChange.None;
            string notQualified = $"say 15 4 {c.Name} doesn't qualify.";
            var choices = SotsbClassChange.MayChange(c.Record) ? change.Choices(c.Record) : null;
            if (choices is not { Count: > 0 })
                log.Add(notQualified);
            else
            {
                log.Add("list " + string.Join(" ", choices.Select(ClassName)));
                if (pick >= 0)
                {
                    int cls = choices[pick % choices.Count];
                    string name = c.Name;
                    SotsbClassChange.Change(c, cls, recalc.AfterClassChange,
                        t => table.TryGetValue(t, out var e) ? e[13] : (byte)0);
                    log.Add($"say 0 10 {name} is now a 1st level {ClassName(cls)}.");
                    answer = cls;
                    changed++;
                }
            }
            var o = k.GetProperty("out");
            string what = $"case {n}";
            var want = o.GetProperty("log").EnumerateArray().Select(l => string.Join(" ", l.EnumerateArray().Select(x =>
                x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetInt32().ToString()))).ToList();
            if (!want.SequenceEqual(log))
                fails.Add($"{what}: log\n  want {string.Join("; ", want)}\n  got  {string.Join("; ", log)}");
            if (o.GetProperty("answer").GetInt32() != answer)
                fails.Add($"{what}: answer {o.GetProperty("answer").GetInt32()} / {answer}");
            var rec = Convert.FromHexString(o.GetProperty("record").GetString()!);
            var at = Enumerable.Range(0, rec.Length).Where(i => (i < 0x161 || i >= 0x165) && rec[i] != c.Record[i]).ToList();
            if (at.Count > 0)
                fails.Add($"{what}: record at {string.Join(",", at.Select(i => $"{i:X}:{rec[i]:X2}/{c.Record[i]:X2}"))}");
            var readied = o.GetProperty("readied").EnumerateArray().Select(v => v.GetInt32()).ToList();
            if (!readied.SequenceEqual(c.Items.Select(i => (int)i[0x34])))
                fails.Add($"{what}: readied");
        }
        Assert.True(changed > 100, $"{changed} changes");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} cases differ:\n" + string.Join("\n", fails.Take(6)));
    }
}
