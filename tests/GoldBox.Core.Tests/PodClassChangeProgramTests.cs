using System.Text;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's Human Change Classes PoD <c>tpov_0102:0e0c</c> with PoD <c>tpov_0102:0af3</c>, <c>:0b4a</c>, <c>:0ba1</c>,
/// <c>:0bf2</c>, <c>:0c3b</c> (<see cref="PodClassChange"/>) against the program under unicorn
/// (tools/scripts/pod_classchange_oracle.py; private fixture tests/fixtures-private/pod/program-v1.10/pod_classchange.json,
/// 1200 cases): the messages, the list offered, the menu turns, the answer, the record and the readied bytes after.
/// </summary>
public class PodClassChangeProgramTests
{
    private static readonly string? FixturePath = PodFixture.Find("program-v1.10", "pod_classchange.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/pod/program-v1.10/pod_classchange.json";
            else if (!Support.PodData.Present)
                Skip = Support.PodData.SkipReason;
        }
    }

    /// <summary>PoD <c>tpov_0102:0e0c</c>: every case equals the program.</summary>
    [OracleFact]
    public void Pod_class_change_matches_the_program()
    {
        var recalc = GoldBox.Data.Pod.PodProgram.RecalcFor(Support.PodData.Dir!)!;
        var change = new PodClassChange(recalc.D);
        string Name(int k)
        {
            int a = PodClassChange.ClassNames + k * 27;
            return Encoding.Latin1.GetString(Enumerable.Range(1, recalc.D(a)).Select(i => recalc.D(a + i)).ToArray());
        }
        int Shown(int cls)
        {
            for (int k = 0; k < 8; k++)
                if (Name(k) == Name(cls))
                    return k;
            return -1;
        }
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string tag = $"case {n}";
            var rec = Convert.FromHexString(c.GetProperty("record").GetString()!);
            var ch = new EclCharacter(rec, 0x1FE, CreatureLayout.Pod);
            var items = c.GetProperty("items").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)).ToList();
            ch.Items.AddRange(items);
            var script = new Queue<int[]>(c.GetProperty("script").EnumerateArray()
                .Select(a => a.EnumerateArray().Select(x => x.GetInt32()).ToArray()));
            var calls = new List<string>();
            int answer = PodClassChange.None;
            switch (PodClassChange.Check(ch.Record))
            {
                case PodClassChange.Gate.NotConscious:
                    calls.Add("line,conscious,14,0");
                    break;
                case PodClassChange.Gate.DoesNotQualify:
                    calls.Add("line,noqualify,4,15");
                    break;
                default:
                    var list = change.Choices(ch.Record);
                    if (list.Count == 0)
                    {
                        calls.Add("line,noqualify,4,15");
                        calls.Add("free");
                        break;
                    }
                    while (true)
                    {
                        calls.Add($"menu,[{string.Join(",", list.Select(Shown))}],1");
                        var a = script.Count > 0 ? script.Dequeue() : [1];
                        if (a[0] == 1)
                            break;
                        if (a[0] != 0)
                            continue;
                        int picked = list[Math.Min(a[1], list.Count - 1)];
                        int cls = change.ClassOfName(Name(picked), Name);
                        calls.Add("free");
                        calls.Add($"line,now,{cls},10,0");
                        answer = PodClassChange.Change(ch, cls, _ =>
                        {
                            foreach (var r in new[] { "02f5", "0594", "06d7", "0738", "0970" })
                                calls.Add("recalc," + r);
                        }, t => recalc.D(PodRecalc.ItemTable + t * 16 + 13));
                        break;
                    }
                    break;
            }
            var want = c.GetProperty("calls").EnumerateArray().Select(a => string.Join(",", a.EnumerateArray().Select(x =>
                x.ValueKind switch
                {
                    JsonValueKind.String => x.GetString(),
                    JsonValueKind.Array => "[" + string.Join(",", x.EnumerateArray().Select(y => y.GetRawText())) + "]",
                    _ => x.GetRawText(),
                }))).ToList();
            Assert.True(want.SequenceEqual(calls), $"{tag}: want [{string.Join("; ", want)}] got [{string.Join("; ", calls)}]");
            Assert.True(c.GetProperty("answer").GetInt32() == answer, $"{tag}: answer");
            var after = Convert.FromHexString(c.GetProperty("record_after").GetString()!);
            for (int k = 0; k < 0x1FE; k++)
                if (k is < 0x1A7 or > 0x1AA)
                    Assert.True(after[k] == ch.Record[k], $"{tag}: record +0x{k:X} want {after[k]} got {ch.Record[k]}");
            var ready = c.GetProperty("readied_after").EnumerateArray().Select(x => x.GetInt32()).ToList();
            for (int i = 0; i < items.Count; i++)
                Assert.True(ready[i] == items[i][0x34], $"{tag}: item {i} readied");
            n++;
        }
        Assert.Equal(1200, n);
    }
}
