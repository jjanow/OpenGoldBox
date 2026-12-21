using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cok;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's spell lists <c>tpov_00ba:0b21</c>(mode) for modes 0, 5 and 1 (<see cref="CokSpellLists"/>) against the
/// program: tools/scripts/cok_spelllist_oracle.py runs the routine on random current records (fixture
/// cok/program-v1.2/spelllist.json, 80 cases a mode). Each heading's place, each row's id, star and count must match.
/// The scroll modes 2, 3, 6 (<c>:0981</c>, <c>:0a6f</c>; <see cref="CokSpellLists.Scrolls"/>) have their own cases in
/// the same fixture: the reader's items, effects and the class byte of each item type; there each row's item and every
/// item's +0x35 afterwards must match too.
/// </summary>
public class CokSpellListProgramTests
{
    private static readonly string? File_ = CokOracleTests.Find("spelllist.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/spelllist.json";
            else if (!CokData.Present)
                Skip = CokData.SkipReason;
        }
    }

    /// <summary>The program's nodes ("H?" headings, "{*}x{count}" rows) with the row ids from DS:473A.</summary>
    private static string Program(JsonElement res)
    {
        var ids = res.GetProperty("ids").EnumerateArray().Select(x => x.GetInt32()).ToList();
        int row = 0;
        return string.Join(" ", res.GetProperty("nodes").EnumerateArray().Select(n =>
        {
            string t = n.GetString()!;
            if (t[0] == 'H')
                return "H";
            return (t[0] == '*' ? "*" : "") + ids[row++] + t[t.IndexOf('x')..];
        }));
    }

    private static string Core(List<CampSpellRow> rows) => string.Join(" ", rows.SelectMany(r =>
        (r.HeadingLevel is not null ? ["H"] : Array.Empty<string>())
            .Append((r.Pending ? "*" : "") + r.Spell + "x" + r.Count)));

    [OracleFact]
    public void Lists_match_tpov_00ba_0b21()
    {
        var table = (CokFight.Kit(CokData.Open()) ?? throw new InvalidOperationException("no CoK fight kit")).Spells;
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        var perMode = new Dictionary<int, int>();
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            int mode = k.GetProperty("mode").GetInt32();
            if (mode is 2 or 3 or 6)
                continue;
            var c = new EclCharacter(Convert.FromHexString(k.GetProperty("rec").GetString()!), 0x199, CreatureLayout.Cok);
            var rows = CokSpellLists.Build(mode, c, table, k.GetProperty("fight").GetInt32() == CokSpellLists.FightMode);
            var res = k.GetProperty("result");
            string got = Core(rows), want = Program(res);
            if (got != want)
                fails.Add($"case {n} mode {mode}: {got} | program {want}");
            if ((rows.Count > 0 ? 1 : 0) != res.GetProperty("ok").GetInt32())
                fails.Add($"case {n} mode {mode}: ok {rows.Count > 0}");
            perMode[mode] = perMode.GetValueOrDefault(mode) + 1;
            n++;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(20)));
        Assert.True(perMode.Count == 3 && perMode.Values.All(v => v >= 80), "cases per mode: " + string.Join(", ", perMode));
    }

    [OracleFact]
    public void Scroll_lists_match_tpov_00ba_0981_and_0a6f()
    {
        var table = (CokFight.Kit(CokData.Open()) ?? throw new InvalidOperationException("no CoK fight kit")).Spells;
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        var perMode = new Dictionary<int, int>();
        int n = 0, rowsSeen = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            int mode = k.GetProperty("mode").GetInt32();
            if (mode is not (2 or 3 or 6))
                continue;
            var c = new EclCharacter(Convert.FromHexString(k.GetProperty("rec").GetString()!), 0x199, CreatureLayout.Cok);
            var items = k.GetProperty("items").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)).ToList();
            c.Items.AddRange(items);
            foreach (var id in k.GetProperty("fx").EnumerateArray())
                c.Effects.Add([(byte)id.GetInt32(), 0, 0, 0, 0]);
            var classes = k.GetProperty("classes").EnumerateObject().ToDictionary(p => int.Parse(p.Name), p => p.Value.GetInt32());
            var rows = CokSpellLists.Scrolls(mode, c, table, items.FirstOrDefault(), it => classes.GetValueOrDefault(it[CokSpellLists.ItemType]));
            var res = k.GetProperty("result");
            string got = Core(rows), want = Program(res);
            if (got != want)
                fails.Add($"case {n} mode {mode}: {got} | program {want}");
            if ((rows.Count > 0 ? 1 : 0) != res.GetProperty("ok").GetInt32())
                fails.Add($"case {n} mode {mode}: ok {rows.Count > 0}");
            if (mode != 2)
            {
                string gi = string.Join(",", rows.Select(r => items.IndexOf(r.Scroll!)));
                string wi = string.Join(",", res.GetProperty("rowitems").EnumerateArray().Select(x => x.GetInt32()));
                if (gi != wi)
                    fails.Add($"case {n} mode {mode}: items {gi} | program {wi}");
            }
            string gh = string.Join(",", items.Select(it => it[CokSpellLists.Hidden]));
            string wh = string.Join(",", res.GetProperty("hidden").EnumerateArray().Select(x => x.GetInt32()));
            if (gh != wh)
                fails.Add($"case {n} mode {mode}: +0x35 {gh} | program {wh}");
            rowsSeen += rows.Count;
            perMode[mode] = perMode.GetValueOrDefault(mode) + 1;
            n++;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(20)));
        Assert.True(perMode.Count == 3 && perMode.Values.All(v => v >= 60) && rowsSeen >= 150,
            "cases per mode: " + string.Join(", ", perMode) + "; rows " + rowsSeen);
    }
}
