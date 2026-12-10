using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's scrolls and the pick outside a fight against the program: the private fixture
/// <c>sotsb/program-v1.30/scrolls.json</c> (<c>tools/scripts/sotsb_scroll_oracle.py</c>): the readable test
/// <c>tpov_0113:6440</c>, the scroll lists <c>:0b3e</c> modes 2, 7, 3, 6 (<c>:08dd</c>, <c>:09f5</c>, <c>:0a62</c>, the
/// row builder <c>:03ff</c>), the spend <c>:647f</c> and the pick <c>:1253</c> (<see cref="CampCast.PickFor"/>).
/// </summary>
public sealed partial class SotsbSpellProgramTests
{
    private static readonly string? ScrollFile = Find("scrolls.json");

    private static string? Find(string name)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", name);
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class ScrollFactAttribute : FactAttribute
    {
        public ScrollFactAttribute()
        {
            if (ScrollFile is null || File_ is null)
                Skip = "needs the private fixtures sotsb/program-v1.30/scrolls.json and spells.json";
            else if (!SotsbData.Present)
                Skip = SotsbData.SkipReason;
        }
    }

    private static readonly Lazy<JsonDocument> ScrollDoc = new(() => JsonDocument.Parse(File.ReadAllText(ScrollFile!)));

    private static IEnumerable<JsonElement> ScrollCases(string kind) =>
        ScrollDoc.Value.RootElement.GetProperty("cases").EnumerateArray().Where(c => c.GetProperty("kind").GetString() == kind);

    /// <summary>The case's items in the engine's form: a bundle's pieces appended, the pointers +0x2A / +0x3F nil.</summary>
    private static List<byte[]> ScrollItems(JsonElement items) =>
        [.. items.EnumerateArray().Select(recs => recs.EnumerateArray().SelectMany(r =>
        {
            var b = Convert.FromHexString(r.GetString()!);
            Array.Clear(b, 0x2A, 4);
            Array.Clear(b, 0x3F, 4);
            return b;
        }).ToArray())];

    private static string ItemsText(IEnumerable<byte[]> items) => string.Join(" | ", items.Select(it =>
    {
        var b = (byte[])it.Clone();
        for (int k = 0; k + SotsbScrolls.Rec <= b.Length; k += SotsbScrolls.Rec)
        {
            Array.Clear(b, k + 0x2A, 4);
            Array.Clear(b, k + 0x3F, 4);
        }
        return Convert.ToHexString(b);
    }));

    private static (EclCharacter C, Func<byte, int> Class) ScrollReader(JsonElement k)
    {
        var c = Load(k.GetProperty("creatures")[0]);
        c.Items.AddRange(ScrollItems(k.GetProperty("items")));
        var classes = k.GetProperty("classes").EnumerateArray().ToDictionary(p => p[0].GetInt32(), p => p[1].GetInt32());
        return (c, t => classes.GetValueOrDefault(t));
    }

    [ScrollFact]
    public void Readable_matches_tpov_0113_6440()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in ScrollCases("readable"))
        {
            var it = Convert.FromHexString(k.GetProperty("item").GetString()!);
            if ((SotsbScrolls.Readable(it) ? 1 : 0) != k.GetProperty("result").GetProperty("answer").GetInt32())
                fails.Add($"case {n} type {it[0x2E]:X2}");
            n++;
        }
        Done(fails, n, 100);
    }

    /// <summary><c>tpov_0113:0b3e</c> modes 2, 7, 3, 6: the answer, the ids DS:60E9, the stars and headings of the node
    /// list, the record each row came from (DS:64D2) and the items after (the identification's +0x35).</summary>
    [ScrollFact]
    public void Scroll_lists_match_tpov_0113_0b3e()
    {
        var fails = new List<string>();
        int n = 0, rows = 0;
        var table = Kit.Value.Spells;
        foreach (var k in ScrollCases("scroll"))
        {
            var (c, cls) = ScrollReader(k);
            int mode = k.GetProperty("mode").GetInt32(), at = k.GetProperty("at").GetInt32();
            byte[]? item = at >= 0 && at < c.Items.Count ? c.Items[at] : null;
            bool CanCast(byte b) => FightSpells.SotsbCanCast(table[b & 0x7F].CastClass, c, true, false);
            var raw = SotsbScrolls.Rows(mode, c, item, CanCast, cls);
            // the list again on fresh copies for the rows as shown (Rows identified the items above)
            var (c2, cls2) = ScrollReader(k);
            var got = SotsbScrolls.List(mode, c2, table, at >= 0 && at < c2.Items.Count ? c2.Items[at] : null,
                b => FightSpells.SotsbCanCast(table[b & 0x7F].CastClass, c2, true, false), cls2);
            var res = k.GetProperty("result");
            string what = $"case {n} mode {mode}";
            var ids = res.GetProperty("ids").EnumerateArray().Select(v => v.GetInt32()).Take(got.Count + 1).ToList();
            if ((got.Count > 0 ? 1 : 0) != res.GetProperty("ok").GetInt32())
                fails.Add($"{what}: answer");
            if (!got.Select(r => r.Spell).Append(0).SequenceEqual(ids))
                fails.Add($"{what}: ids {string.Join(",", got.Select(r => r.Spell))} vs {string.Join(",", ids)}");
            var want = res.GetProperty("nodes").EnumerateArray().Select(node =>
            {
                string text = node[0].GetString()!;
                return node[1].GetInt32() == 1 ? $"H{text[0]}" : text.StartsWith(" *", StringComparison.Ordinal) ? "*" : "-";
            }).ToList();
            var have = new List<string>();
            foreach (var row in got)
            {
                if (row.HeadingLevel is { } h)
                    have.Add(h == 0 ? "H " : $"H{h}");
                have.Add(row.Pending ? "*" : "-");
            }
            if (!have.SequenceEqual(want))
                fails.Add($"{what}: nodes {string.Join("", have)} vs {string.Join("", want)}");
            string where = string.Join(" ", raw.Select(r => $"{c.Items.IndexOf(r.Item)}.{r.Piece}"));
            string wantWhere = string.Join(" ", res.GetProperty("rows").EnumerateArray().Select(r => $"{r[0].GetInt32()}.{r[1].GetInt32()}"));
            if (where != wantWhere)
                fails.Add($"{what}: rows {where} vs {wantWhere}");
            string items = ItemsText(c.Items), wantItems = ItemsText(ScrollItems(res.GetProperty("items")));
            if (items != wantItems)
                fails.Add($"{what}: items");
            rows += got.Count;
            n++;
        }
        Assert.True(rows > 300, $"{rows} rows");
        Done(fails, n, 400);
    }

    /// <summary><c>tpov_0113:647f</c>(c, item, spell): the items after.</summary>
    [ScrollFact]
    public void Scroll_spend_matches_tpov_0113_647f()
    {
        var fails = new List<string>();
        int n = 0, changed = 0;
        foreach (var k in ScrollCases("spend"))
        {
            var (c, _) = ScrollReader(k);
            var before = ItemsText(c.Items);
            SotsbScrolls.Spend(c, c.Items[k.GetProperty("at").GetInt32()], k.GetProperty("spell").GetInt32());
            string have = ItemsText(c.Items), want = ItemsText(ScrollItems(k.GetProperty("result").GetProperty("items")));
            if (have != want)
                fails.Add($"case {n} spell {k.GetProperty("spell").GetInt32()}:\n {have}\n {want}");
            if (have != before)
                changed++;
            n++;
        }
        Assert.True(changed > 50, $"{changed} spends changed something");
        Done(fails, n, 200);
    }

    /// <summary><c>tpov_0113:1253</c>(spell, ai, var done) outside a fight for every spell: done, the remembered target
    /// DS:8D87 and the target list DS:8C66 / DS:8C67 (the member pick answered as the oracle's).</summary>
    [ScrollFact]
    public void Pick_outside_a_fight_matches_tpov_0113_1253()
    {
        var fails = new List<string>();
        int n = 0;
        var modes = new HashSet<int>();
        foreach (var k in ScrollCases("pick"))
        {
            var r = Build(k);
            int sp = k.GetProperty("spell").GetInt32(), cur = k.GetProperty("current").GetInt32();
            int rem = k.GetProperty("remembered").GetInt32();
            r.Memory.SpellGlobals.Ds6DB5 = rem >= 0 ? r.All[rem] : null;
            var members = new Queue<int>(k.GetProperty("members").EnumerateArray().Select(a => a.GetInt32()));
            bool done = CampCast.PickFor(r.Spells, sp, r.All[cur], r.All, _ =>
            {
                int m = members.Count > 0 ? members.Dequeue() : -1;
                return m >= 0 && m < r.All.Count ? r.All[m] : null;
            });
            modes.Add(r.Spells.Table[sp].Target);
            var res = k.GetProperty("result");
            string what = $"case {n} spell {sp} mode {r.Spells.Table[sp].Target}";
            if ((done ? 1 : 0) != res.GetProperty("done").GetInt32())
                fails.Add($"{what}: done {done}");
            string targets = string.Join(",", r.Spells.Targets.Select(t => t is null ? -1 : r.All.IndexOf(t)));
            string wantTargets = string.Join(",", res.GetProperty("targets").EnumerateArray().Select(t => t.GetInt32()));
            if (targets != wantTargets)
                fails.Add($"{what}: targets {targets} vs {wantTargets}");
            var g = r.Memory.SpellGlobals.Ds6DB5;
            if ((g is null ? -1 : r.All.IndexOf(g)) != res.GetProperty("remembered").GetInt32())
                fails.Add($"{what}: remembered");
            n++;
        }
        Assert.True(modes.Count >= 4, $"target modes {string.Join(",", modes)}");
        Done(fails, n, 300);
    }
}
