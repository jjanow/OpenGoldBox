using System.IO.Compression;
using System.Text;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's shop menu and Buy loops (<see cref="PodShopLoops"/>) against the program: the private fixture
/// <c>pod/program-v1.10/pod_shop_loops.json.gz</c> (<c>tools/scripts/pod_shop_loops_oracle.py GAMEDIR 600</c>), its "shop" and "buy"
/// cases. Every call out is compared in order (the clears, the party list, the names, the words added, the menu or
/// list with its lit word, redraw flag, top row and the node handed in, the funds lines, the entries, the boxes and
/// question, the copies, the messages), then the member's record, the pool, the stock, DS:AAE5, DS:7FF8 and DS:880C
/// after. The routines behind the entries are the oracle's traps (each confirmed elsewhere).
/// </summary>
public class PodShopLoopsProgramTests
{
    private const int Rec = 0x1FE;

    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "pod_shop_loops.json.gz");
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
                Skip = "needs the private fixture pod/program-v1.10/pod_shop_loops.json.gz";
        }
    }

    /// <summary>The program's texts, as the oracle read them (the fixture's "texts").</summary>
    private static PodShopTexts Texts
    {
        get
        {
            using var gz = new GZipStream(File.OpenRead(File_!), CompressionMode.Decompress);
            using var doc = JsonDocument.Parse(gz);
            var t = doc.RootElement.GetProperty("texts");
            string T(string k) => t.GetProperty(k).GetString()!;
            return new(T("personal"), T("pooled"), T("buysCounted"), T("buys"), T("notEnough"), T("leftMoney"), T("goBack"));
        }
    }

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
    private sealed class Calls(EclCharacter current, List<byte[]> stock, uint[] pool, int priceClass, JsonElement script,
        byte lit, byte mode) : IPodShopCalls, IPodBuyCalls
    {
        public readonly List<string> Log = [];
        private readonly uint[] pool = pool;
        private readonly Dictionary<string, Queue<JsonElement>> q = script.EnumerateObject()
            .ToDictionary(p => p.Name, p => new Queue<JsonElement>(p.Value.EnumerateArray()));

        private JsonElement? Next(string k) => q.TryGetValue(k, out var s) && s.Count > 0 ? s.Dequeue() : null;
        private int Take(string k, int fallback) => Next(k) is { } v ? v.GetInt32() : fallback;
        private string It(byte[]? item) =>
            item is null ? "nil" : stock.FindIndex(x => ReferenceEquals(x, item)) is var i and >= 0 ? i.ToString() : "x";

        public byte GameMode { get; set; } = mode;
        public byte PreviousMode { get; set; } = 0x55;
        public byte C578 { get; set; } = 7;
        public byte Ae62 { set { } }
        public byte Lit { get; set; } = lit;
        public byte Extended { get; private set; }
        public byte Redraw { get; set; }
        public IReadOnlyList<byte[]> Stock => stock;
        public EclCharacter Current => current;
        public ref uint PoolPlatinum => ref pool[0];
        public int PriceClass => priceClass;

        public void Clear() => Log.Add($"clear,{C578}");
        public void Party() => Log.Add("party,0");
        public void ClearPool() => Array.Clear(pool);

        public void Name(byte[] item)
        {
            string k = It(item);
            Log.Add($"name,{k},0,0,0,0");
            var name = Encoding.Latin1.GetBytes("ITEM" + k);
            item[0] = (byte)name.Length;
            name.CopyTo(item, 1);
        }

        public bool PoolHasMoney() => pool.Any(p => p != 0);
        public void ListInit(byte n) => Log.Add($"listinit,{n}");
        public void Add(byte code) => Log.Add($"add,{code}");

        public byte Menu()
        {
            Log.Add($"menu,,Buy View Take Pool Share Appraise Exit,1,0,{Lit}");
            if (Next("menu") is not { } a)
            {
                Extended = 0;
                return 6;
            }
            var v = a.EnumerateArray().Select(x => x.GetInt32()).ToArray();
            Lit = (byte)v[1];
            Extended = (byte)v[2];
            return (byte)v[0];
        }

        public void MemberKey(byte key) => Log.Add($"memberkey,{key}");
        public void Buy() => Log.Add("buy");

        public void View()
        {
            Log.Add("view");
            Take("viewdone", 0);
        }

        private void Entry(string name)
        {
            Log.Add(name);
            if (Next(name + "pool") is { } p)
                pool[0] = unchecked((uint)p.GetInt32());
        }

        public void Take() => Entry("take");
        public void Pool() => Entry("pool");
        public void Share() => Entry("share");

        public bool Appraise()
        {
            Log.Add("appraise");
            return Take("appraise", 0) != 0;
        }

        public void Box(string text, byte colour, byte flag) => Log.Add($"box,{text},1,17,38,22,{colour},0,{flag}");

        public bool Yes()
        {
            Log.Add("yesno,,89");
            return Take("yesno", 0) != 0;
        }

        public void ClearBox() => Log.Add("clearbox2,1,17,38,22");

        // ---- Buy ----
        public void Screen() => Log.Add("screen,0");
        public void Text(string text, byte x, byte y, byte colour) => Log.Add($"text,{text},{x},{y},{colour},0");

        public byte List(ref ushort top, ref byte[]? picked)
        {
            Log.Add($"handed,{It(picked)}");
            var rows = string.Join("|", stock.Select(PodShopLoops.Name));
            Log.Add($"list,items : ,Buy,1,1,38,18,1,0,{Redraw},{top},{Lit},{rows}");
            int[] v = Next("list") is { } a ? a.EnumerateArray().Select(x => x.GetInt32()).ToArray() : [0x1B, -1, 0, 0, Lit, 1];
            picked = v[1] >= 0 && v[1] < stock.Count ? stock[v[1]] : null;
            Redraw = (byte)v[2];
            top = (ushort)v[3];
            Lit = (byte)v[4];
            Extended = (byte)v[5];
            return (byte)v[0];
        }

        public bool Copy(byte[] item)
        {
            Log.Add($"copy,{It(item)}");
            return Take("copy", 0) != 0;
        }

        public void Message(string text) => Log.Add($"msg,{text}");
    }

    [LoopFact]
    public void Shop_menu_and_buy_loops_match_PoD_tpov_0052_071e_and_0484()
    {
        var texts = Texts;
        var fails = new List<string>();
        var seen = new Dictionary<string, int>();
        int n = 0;
        foreach (string kind in new[] { "shop", "buy" })
            foreach (var k in Cases(kind))
            {
                // a price class not among the eight: the program charges its stack's leftover word (original-bugs.md,
                // fixed: PodShop.Price charges the value); those cases are not compared
                if (kind == "buy" && !PodShop.PriceClasses.Contains(Int(k, "cls", 16)))
                    continue;
                n++;
                var party = k.GetProperty("party").EnumerateArray().Select(p => Member(p.GetString()!)).ToList();
                var m0 = party[0];
                var stock = k.GetProperty("items").EnumerateArray().Select(p => Convert.FromHexString(p.GetString()!)).ToList();
                var pool = k.GetProperty("pool").EnumerateArray().Select(p => unchecked((uint)p.GetInt64())).ToArray();
                var calls = new Calls(m0, stock, pool, Int(k, "cls", 16), k.GetProperty("script"), (byte)Int(k, "lit"),
                    (byte)Int(k, "mode", 1));
                if (kind == "shop")
                    PodShopLoops.Menu(calls, texts);
                else
                    PodShopLoops.Buy(calls, texts);
                var want = k.GetProperty("calls").EnumerateArray().Select(c => c.GetString()!).ToList();
                if (!want.SequenceEqual(calls.Log))
                {
                    int at = 0;
                    while (at < want.Count && at < calls.Log.Count && want[at] == calls.Log[at])
                        at++;
                    fails.Add($"{kind} case {n}: first difference at call {at}: program [{string.Join(" | ", want.Skip(at).Take(6))}], engine [{string.Join(" | ", calls.Log.Skip(at).Take(6))}]");
                }
                var rec = Convert.FromHexString(k.GetProperty("party_after")[0].GetString()!);
                if (BitConverter.ToUInt16(rec, PodShop.Platinum) != m0.Word(PodShop.Platinum))
                    fails.Add($"{kind} case {n}: platinum program {BitConverter.ToUInt16(rec, PodShop.Platinum)}, engine {m0.Word(PodShop.Platinum)}");
                var poolAfter = k.GetProperty("pool_after").EnumerateArray().Select(p => unchecked((uint)p.GetInt64())).ToArray();
                if (!poolAfter.SequenceEqual(pool))
                    fails.Add($"{kind} case {n}: pool program [{string.Join(",", poolAfter)}], engine [{string.Join(",", pool)}]");
                // the list links +0x2A..+0x2D are the oracle's own pointers
                static string NoLink(byte[] it) => Convert.ToHexString(it[..0x2A]) + Convert.ToHexString(it[0x2E..]);
                var stockAfter = k.GetProperty("stock_after").EnumerateArray().Select(p => NoLink(Convert.FromHexString(p.GetString()!))).ToList();
                var ours = stock.Select(NoLink).ToList();
                if (!stockAfter.SequenceEqual(ours))
                    fails.Add($"{kind} case {n}: stock differs");
                if (k.GetProperty("lit_after").GetInt32() != calls.Lit)
                    fails.Add($"{kind} case {n}: DS:AAE5 program {k.GetProperty("lit_after")}, engine {calls.Lit}");
                if (kind == "buy" && k.GetProperty("redraw_after").GetInt32() != calls.Redraw)
                    fails.Add($"{kind} case {n}: DS:7FF8 program {k.GetProperty("redraw_after")}, engine {calls.Redraw}");
                if (k.GetProperty("mode_after").GetInt32() != calls.GameMode)
                    fails.Add($"{kind} case {n}: DS:880C program {k.GetProperty("mode_after")}, engine {calls.GameMode}");
                foreach (var l in calls.Log)
                {
                    string h = l.Split(',')[0];
                    seen[h] = seen.GetValueOrDefault(h) + 1;
                }
            }
        Assert.True(fails.Count == 0, $"{fails.Count} differ of {n}:\n" + string.Join("\n", fails.Take(20)));
        Assert.True(n >= 550, $"coverage: {n}");
        foreach (string h in new[] { "buy", "view", "take", "pool", "share", "appraise", "memberkey", "box", "yesno",
                     "clearbox2", "copy", "msg", "text", "handed" })
            Assert.True(seen.GetValueOrDefault(h) > 0, $"coverage: no '{h}' call");
    }

    /// <summary>The original's nil purchase (a word with no node, only from an empty stock) is left
    /// (docs/re/original-bugs.md "Buy with an empty stock").</summary>
    [Fact]
    public void Buy_with_an_empty_stock_is_left()
    {
        var m = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Pod);
        var calls = new Calls(m, [], new uint[3], 16, JsonDocument.Parse("""{"list":[[0,-1,0,0,0,0]]}""").RootElement, 0, 1);
        PodShopLoops.Buy(calls, new PodShopTexts("P", "Q", " b ", " ba ", "no", "l", "g"));
        Assert.DoesNotContain(calls.Log, l => l.StartsWith("copy", StringComparison.Ordinal) || l.StartsWith("msg", StringComparison.Ordinal));
        Assert.Equal(1, calls.Log.Count(l => l.StartsWith("list,", StringComparison.Ordinal)));
    }
}
