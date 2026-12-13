using System.IO.Compression;
using System.Text;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's View loop and Items page loop (<see cref="PodViewLoops"/>) against the program: the private fixture
/// <c>pod/program-v1.10/pod_view.json.gz</c> (<c>tools/scripts/pod_view_oracle.py GAMEDIR 1000</c>), its "view" and
/// "items" cases. Every call out is compared in order (the page, the words added, the menu or list with its lit word,
/// redraw flag and top row, the heading's draws, the entries' routines, the boxes, the removals, the recounts), then
/// the item list, the vault, done, DS:AAE5 and DS:82E2 after. The routines behind the entries are the oracle's traps
/// (each confirmed elsewhere); their effects (the removal, the recount) are applied as its traps do.
/// </summary>
public class PodViewLoopsProgramTests
{
    private const int Rec = 0x1FE;

    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "pod_view.json.gz");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class LoopFactAttribute : FactAttribute
    {
        public LoopFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture pod/program-v1.10/pod_view.json.gz";
        }
    }

    /// <summary>The program's texts as the oracle logs them.</summary>
    private static readonly PodItemsTexts Texts = new("Items", "Ready Item", "", "Ready Use Trade Deposit Drop Halve Join Sell Id",
        "Must be readied", "Your ", "will be gone forever", "Lose it? ", "Your ", "will be left in the vault");

    private const string ViewWords = "Items Spells Trade Deposit Drop Lay Cure Exit";

    private static EclCharacter Member(string hex)
    {
        var b = Convert.FromHexString(hex);
        return new EclCharacter(b, Rec, CreatureLayout.Pod) { Name = Encoding.Latin1.GetString(b, 1, Math.Min((int)b[0], 15)) };
    }

    private static List<JsonElement> Cases(string kind)
    {
        using var gz = new GZipStream(File.OpenRead(File_!), CompressionMode.Decompress);
        using var doc = JsonDocument.Parse(gz);
        return doc.RootElement.GetProperty("cases").EnumerateArray().Where(k => k.GetProperty("kind").GetString() == kind)
            .Select(k => k.Clone()).ToList();
    }

    private static int Int(JsonElement k, string name, int fallback = 0) =>
        k.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : fallback;

    /// <summary>The fake host: answers from the case's script, logs in the oracle's words.</summary>
    private sealed class Calls(List<EclCharacter> party, List<byte[]> items, JsonElement script, byte lit)
        : IPodViewCalls, IPodItemsCalls
    {
        public readonly List<string> Log = [];
        public byte Lit { get; set; } = lit;
        private readonly Dictionary<string, Queue<JsonElement>> q = script.EnumerateObject()
            .ToDictionary(p => p.Name, p => new Queue<JsonElement>(p.Value.EnumerateArray()));

        private JsonElement? Next(string k) => q.TryGetValue(k, out var s) && s.Count > 0 ? s.Dequeue() : null;
        private int Take(string k, int fallback) => Next(k) is { } v ? v.GetInt32() : fallback;
        private int Who(EclCharacter c) => party.IndexOf(c);
        private string It(byte[] item) => items.FindIndex(x => ReferenceEquals(x, item)) is var i and >= 0 ? i.ToString() : "x";

        // ---- View ----
        public void Page() => Log.Add("page");

        public byte Menu(IReadOnlyList<int> entries)
        {
            foreach (int e in entries)
                Log.Add($"add,{e}");
            Log.Add($"menu,,{ViewWords},0,0,{Lit}");
            if (Next("menu") is not { } a)
                return 7;
            var v = a.EnumerateArray().Select(x => x.GetInt32()).ToArray();
            Lit = (byte)v[1];
            return (byte)v[0];
        }

        public void ItemsPage(ref bool done)
        {
            Log.Add("items");
            done = Take("itemsdone", 0) != 0;
        }

        public void Spells()
        {
            Log.Add("spells,0,0");
            Take("spells", 0);
        }

        public void TradeMoney() => Log.Add("trademoney");
        public void DropMoney() => Log.Add("dropmoney,1");
        public void Money() => Log.Add("money");
        public void Lay(EclCharacter member) => Log.Add($"lay,{Who(member)}");
        public void Cure(EclCharacter member) => Log.Add($"cure,{Who(member)}");
        public void FightScreen() => Log.Add("fightscreen");
        public void Clear() => Log.Add("clear");

        // ---- the Items page ----
        public void Entries(IReadOnlyList<int> entries)
        {
            foreach (int e in entries)
                Log.Add($"add,{e}");
        }

        public string Name(byte[] item, bool column)
        {
            string k = It(item);
            Log.Add($"name,{k},0,0,{(column ? 1 : 0)},0");
            var name = Encoding.Latin1.GetBytes("ITEM" + k);
            item[0] = (byte)name.Length;
            name.CopyTo(item, 1);
            return "ITEM" + k;
        }

        public void Cls() => Log.Add("cls");
        public void NameLine(EclCharacter member) => Log.Add($"nameline,{Who(member)},1,1,1");
        public void Text(string text, byte x, byte y, byte colour) => Log.Add($"text,{text},{x},{y},{colour},0");

        public (byte Key, int? Row) List(IReadOnlyList<string> rows, ref bool redraw, ref ushort top)
        {
            Log.Add($"list,{Texts.Heading},{Texts.Words},1,5,38,22,1,8,{(redraw ? 1 : 0)},{top},{Lit},{string.Join("|", rows.Select(r => r.Length > 0x28 ? r[..0x28] : r))}");
            if (Next("list") is not { } a)
                return (9, null);
            var v = a.EnumerateArray().Select(x => x.GetInt32()).ToArray();
            redraw = v[2] != 0;
            top = (ushort)v[3];
            Lit = (byte)v[4];
            return ((byte)v[0], v[1] >= 0 && v[1] < rows.Count ? v[1] : null);
        }

        public void Ready(byte[] item) => Log.Add($"ready,{It(item)}");
        public void Message(string text) => Log.Add($"msg,{text}");

        public bool IsScroll(byte[] item)
        {
            Log.Add($"scroll,{It(item)}");
            return Take("scroll", 0) != 0;
        }

        public void Use(byte[] item, ref bool done)
        {
            Log.Add($"use,{It(item)},{(done ? 1 : 0)}");
            done = Take("use", 0) != 0;
        }

        public bool LetGo(byte[] item)
        {
            Log.Add($"letgo,{It(item)}");
            return Take("letgo", 1) != 0;
        }

        public void TradeItem(byte[] item) => Log.Add($"tradeitem,{It(item)}");
        public void Box(string text) => Log.Add($"box,{text},1,21,38,22,14,0,1");
        public void Wait() => Log.Add("wait");

        public bool YesNo(string prompt)
        {
            Log.Add($"yesno,{prompt},78");
            return Take("yesno", 0) != 0;
        }

        public void Remove(EclCharacter member, byte[] item)
        {
            Log.Add($"remove,{Who(member)},{It(item)}");
            member.Items.Remove(item);
        }

        public void ClearBox() => Log.Add("clearbox,1,21,38,22");
        public void Halve(byte[] item) => Log.Add($"halve,{It(item)}");
        public void Join(byte[] item) => Log.Add($"join,{It(item)}");
        public void Sell(byte[] item) => Log.Add($"sell,{It(item)}");

        public void Id(byte[] item, ref bool redraw)
        {
            Log.Add($"id,{It(item)},{(redraw ? 1 : 0)}");
            redraw = Take("id", 0) != 0;
        }

        public void Recount(EclCharacter member)
        {
            Log.Add($"recount,{Who(member)}");
            member.Record[0x1A6] = (byte)member.Items.Count;
        }
    }

    [LoopFact]
    public void View_and_items_loops_match_PoD_tpov_00aa_0c9d_and_1067()
    {
        var fails = new List<string>();
        var seen = new Dictionary<string, int>();
        int n = 0;
        foreach (string kind in new[] { "view", "items" })
            foreach (var k in Cases(kind))
            {
                n++;
                var party = k.GetProperty("party").EnumerateArray().Select(p => Member(p.GetString()!)).ToList();
                var m0 = party[0];
                var items = k.GetProperty("items").EnumerateArray().Select(p => Convert.FromHexString(p.GetString()!)).ToList();
                m0.Items.AddRange(items);
                if (k.TryGetProperty("effect", out var eff) && eff.ValueKind == JsonValueKind.Number)
                    m0.Effects.Add([(byte)eff.GetInt32(), 0, 0, 0, 0, 0, 0, 0, 0]);
                byte mode = (byte)Int(k, "mode", 1);
                bool esc = Int(k, "aae6") != 0;
                var calls = new Calls(party, items, k.GetProperty("script"), (byte)Int(k, "lit"));
                var vault = new List<byte[]>();
                bool done = false;
                EclCharacter? sel = party[Int(k, "sel")];
                if (kind == "view")
                    PodViewLoops.View(m0, mode, esc, ref done, ref sel, calls);
                else
                {
                    bool redrawAll = Int(k, "a7dd") != 0;
                    PodViewLoops.ItemsPage(m0, mode, (byte)Int(k, "g1"), (byte)Int(k, "g13"), Int(k, "fight") != 0, esc,
                        ref done, ref redrawAll, vault, Texts, calls);
                }
                var want = k.GetProperty("calls").EnumerateArray().Select(c => c.GetString()!).ToList();
                if (!want.SequenceEqual(calls.Log))
                {
                    int at = 0;
                    while (at < want.Count && at < calls.Log.Count && want[at] == calls.Log[at])
                        at++;
                    fails.Add($"{kind} case {n}: first difference at call {at}: program [{string.Join(" | ", want.Skip(at).Take(6))}], engine [{string.Join(" | ", calls.Log.Skip(at).Take(6))}]");
                }
                var itemsAfter = k.GetProperty("items_after").EnumerateArray().Select(p => p.ToString()).ToList();
                var ours = m0.Items.Select(it => items.FindIndex(x => ReferenceEquals(x, it)).ToString()).ToList();
                if (!itemsAfter.SequenceEqual(ours))
                    fails.Add($"{kind} case {n}: items program [{string.Join(",", itemsAfter)}], engine [{string.Join(",", ours)}]");
                var vaultAfter = k.GetProperty("vault_after").EnumerateArray().Select(p => p.GetString()!).ToList();
                var vaultOurs = vault.Select(v => Convert.ToHexString(v).ToLowerInvariant()).ToList();
                if (!vaultAfter.SequenceEqual(vaultOurs))
                    fails.Add($"{kind} case {n}: vault program [{string.Join(",", vaultAfter)}], engine [{string.Join(",", vaultOurs)}]");
                if (k.GetProperty("done_after").GetInt32() != (done ? 1 : 0))
                    fails.Add($"{kind} case {n}: done program {k.GetProperty("done_after")}, engine {done}");
                if (k.GetProperty("lit_after").GetInt32() != calls.Lit)
                    fails.Add($"{kind} case {n}: DS:AAE5 program {k.GetProperty("lit_after")}, engine {calls.Lit}");
                if (k.GetProperty("sel_after").GetInt32() != party.IndexOf(sel!))
                    fails.Add($"{kind} case {n}: DS:82E2 program {k.GetProperty("sel_after")}, engine {party.IndexOf(sel!)}");
                foreach (var l in calls.Log)
                {
                    string h = l.Split(',')[0];
                    seen[h] = seen.GetValueOrDefault(h) + 1;
                }
            }
        Assert.True(fails.Count == 0, $"{fails.Count} differ of {n}:\n" + string.Join("\n", fails.Take(20)));
        Assert.True(n >= 500, $"coverage: {n}");
        foreach (string h in new[] { "items", "spells", "trademoney", "dropmoney", "lay", "cure", "fightscreen", "ready",
                     "use", "tradeitem", "remove", "box", "wait", "halve", "join", "sell", "id", "msg" })
            Assert.True(seen.GetValueOrDefault(h) > 0, $"coverage: no '{h}' call");
    }

    /// <summary>The original's endless loop (a count above 0 with an empty list) is left (docs/re/original-bugs.md).</summary>
    [Fact]
    public void Items_page_with_a_stale_count_and_no_items_is_left()
    {
        var m = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Pod);
        m.Record[0x1A6] = 2;
        var calls = new Calls([m], [], JsonDocument.Parse("{}").RootElement, 0);
        bool done = false, all = false;
        PodViewLoops.ItemsPage(m, 1, 0, 0, false, true, ref done, ref all, [], Texts, calls);
        Assert.Empty(calls.Log);
    }
}
