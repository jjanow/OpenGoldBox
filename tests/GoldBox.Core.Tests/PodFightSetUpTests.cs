using System.Text.Json;
using GoldBox.Core.Ecl;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD COMBAT's terrain fighters tpov_0055:1740 (<see cref="PodFightSetUp"/>) against the program under unicorn
/// (tools/scripts/pod_fight_setup_oracle.py → tests/fixtures-private/pod/program-v1.10/fight-setup.json, 300 cases).
/// </summary>
public class PodFightSetUpTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "fight-setup.json");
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
                Skip = "needs the private fixture tests/fixtures-private/pod/program-v1.10/fight-setup.json";
        }
    }

    private static string Hex(byte[] b) => Convert.ToHexString(b).ToLowerInvariant();

    /// <summary>PoD tpov_0055:1740: the loader and icon calls, the records added (bytes, item and effect lists in list
    /// order: the copies' reversed), DS:C595, DS:B029 and the current member are the program's.</summary>
    [OracleFact]
    public void Terrain_fighters_match_tpov_0055_1740()
    {
        var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        var fails = new List<string>();
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var party = new EclParty();
            int members = c.GetProperty("members").GetInt32();
            for (int i = 0; i < members; i++)
                party.Members.Add(new EclCharacter(new byte[0x1FE], 0x1FE));
            party.CurrentIndex = c.GetProperty("current").GetInt32();
            int loaded = c.GetProperty("loaded").GetInt32(), slot = c.GetProperty("slot").GetInt32();
            var calls = new List<string>();
            var added = PodFightSetUp.Run(party, (byte)c.GetProperty("terrain").GetInt32(), ref loaded, ref slot, (id, pic, s) =>
            {
                calls.Add($"tpov_0055:0367 {id}");
                calls.Add($"tpov_013e:0182 {pic} {s}");
                var rec = new EclCharacter(Convert.FromHexString(c.GetProperty("monster").GetString()!), 0x1FE);
                foreach (var it in c.GetProperty("items").EnumerateArray())
                    rec.Items.Add(Convert.FromHexString(it.GetString()!));
                foreach (var ef in c.GetProperty("effects").EnumerateArray())
                    rec.Effects.Add(Convert.FromHexString(ef.GetString()!));
                return rec;
            });
            var r = c.GetProperty("result");
            var want = r.GetProperty("calls").EnumerateArray().Select(x => string.Join(" ", x.EnumerateArray().Select(v =>
                v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetRawText()))).ToList();
            var wantAdded = r.GetProperty("added").EnumerateArray().ToList();
            string first = wantAdded.Count > 0 ? wantAdded[0].GetProperty("record").GetString()! : "";
            bool ok = calls.SequenceEqual(want) && added.Count == wantAdded.Count && loaded == r.GetProperty("loaded").GetInt32()
                && (byte)slot == r.GetProperty("slot").GetInt32() && party.CurrentIndex == r.GetProperty("current").GetInt32()
                && party.Members.Count == members + added.Count;
            for (int k = 0; ok && k < added.Count; k++)
            {
                var rec = (byte[])added[k].Record.Clone();
                foreach (int off in new[] { 0x143, 0x1A7, 0x1E3 })
                    Array.Clear(rec, off, 4);
                string wr = wantAdded[k].GetProperty("record").GetString()!;
                // an item's next pointer (+0x2A) is the list's, not the item's: left out on both sides
                var items = added[k].Items.Select(i => Hex(i[..0x2A]) + Hex(i[0x2E..])).ToList();
                var effects = added[k].Effects.Select(e => Hex(e[..5])).ToList();
                ok = Hex(rec) == (wr == "same" ? first : wr)
                    && items.SequenceEqual(wantAdded[k].GetProperty("items").EnumerateArray().Select(x => x.GetString()!))
                    && effects.SequenceEqual(wantAdded[k].GetProperty("effects").EnumerateArray().Select(x => x.GetString()!));
            }
            if (!ok)
                fails.Add($"case {n}: {string.Join(" | ", calls)} added {added.Count}/{wantAdded.Count} C595 {loaded} B029 {slot}");
        }
        Assert.True(n >= 300, $"only {n}");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(8)));
    }
}
