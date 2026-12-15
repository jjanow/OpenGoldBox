using GoldBox.Core.Shell;
using GoldBox.Core.Tests.Support;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's shop menu and Buy (PoD <c>tpov_0052:071e</c> / <c>:0484</c>) as the shell's shop (<see cref="ShellShop"/>, backlog
/// step 18b merge step 8) on PoD's rules, against the program: the private fixture
/// <c>pod/program-v1.10/pod_shop_loops.json.gz</c> (<c>tools/scripts/pod_shop_loops_oracle.py GAMEDIR 600</c>), its "shop"
/// and "buy" cases, the shell driven by the program's answers. Compared in order: the entries offered each round (Take
/// and Share only with money in the pool), the entries run, the member keys, the exit question, the copies and the
/// purchase lines; then the member's platinum, the pool and the stock. The program's presentation calls (the clears,
/// the party list, the names, the funds lines, the list's window, lit word, top row and redraw flag, the boxes) are not
/// compared (the shell's own); the routines behind the entries are the oracle's traps (each confirmed elsewhere).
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
            return new(T("buysCounted"), T("buys"), T("notEnough"), T("leftMoney"), T("goBack"));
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

    /// <summary>The program's calls this test compares (the rest are presentation).</summary>
    private static readonly string[] Compared = ["add", "buy", "view", "take", "pool", "share", "appraise", "memberkey", "yesno", "copy", "msg"];

    /// <summary>The shell driven by the case's script, logging in the oracle's words.</summary>
    private sealed class Run(EclCharacter current, List<byte[]> stock, uint[] pool, int priceClass, JsonElement script, PodShopTexts texts)
    {
        public readonly List<string> Log = [];
        private readonly Dictionary<string, Queue<JsonElement>> q = script.EnumerateObject()
            .ToDictionary(p => p.Name, p => new Queue<JsonElement>(p.Value.EnumerateArray()));

        private JsonElement? Next(string k) => q.TryGetValue(k, out var s) && s.Count > 0 ? s.Dequeue() : null;
        private int Take(string k, int fallback) => Next(k) is { } v ? v.GetInt32() : fallback;
        private string It(byte[] item) => stock.FindIndex(x => ReferenceEquals(x, item)) is var i and >= 0 ? i.ToString() : "x";

        /// <summary>A word the program answered that is not on the shell's line (the program runs it anyway; the harness
        /// runs the same entry, the shell's line answering nothing).</summary>
        public bool OffLine;

        private ShopVenue? _venue;

        private void Entry(string name)
        {
            Log.Add(name);
            if (Next(name + "pool") is { } p)
                pool[0] = unchecked((uint)p.GetInt32());
        }

        public ScriptShell Shell => new()
        {
            // the menu: the codes offered (Buy 0 .. Exit 6), the program's answer [key, lit, extended]
            OnMenuLine = (_, words, _) =>
            {
                var codes = words.Select(w => ShellShop.Words.ToList().IndexOf(w)).Select(i => i == (int)ShellShop.Entry.Exit ? 6 : i).ToList();
                // the program adds the entries one by one only without money in the pool (with money: all seven at once,
                // tpov_0052:071e's list init, not an "add" call)
                if (!codes.Contains((int)ShellShop.Entry.Take))
                    foreach (var c in codes)
                        Log.Add($"add,{c}");
                if (Next("menu") is not { } a)
                    return codes.Count - 1;
                var v = a.EnumerateArray().Select(x => x.GetInt32()).ToArray();
                // tpov_0052:071e: an extended Up / Down picks the member, an extended Escape is Exit; any other key is
                // taken as the entry's code whether extended or not (a code not on the line, or no code, does nothing)
                if (v[2] != 0 && v[0] is 0x48 or 0x50)
                    return ShellMenuKeys.Member(v[0]);
                if (v[2] != 0 && v[0] == 0x1B)
                    return null;
                if (v[0] is >= 0 and <= 5 && !codes.Contains(v[0]) && _venue is { } venue)
                {
                    // the program runs the word anyway (the fuzz's key: Take or Share with an empty pool); the shell does
                    // not offer it, so the harness runs the same entry as the program did and the line answers nothing
                    OffLine = true;
                    Action? entry = v[0] switch
                    {
                        0 => () => venue.Stock(),
                        1 => venue.View,
                        2 => venue.Take,
                        3 => venue.Pool,
                        4 => venue.Share,
                        _ => venue.Appraise,
                    };
                    entry?.Invoke();
                    return 99;
                }
                return codes.IndexOf(v[0]) is var at and >= 0 ? at : 99;
            },
            // Buy's list: [key, row, redraw, top, lit, extended]; Exit / Escape or no row leaves
            OnListPage = (_, rows, _) =>
            {
                int[] v = Next("list") is { } a ? a.EnumerateArray().Select(x => x.GetInt32()).ToArray() : [0x1B, -1, 0, 0, 0, 1];
                return (v[0] == 0x1B && v[5] != 0) || v[1] < 0 || v[1] >= rows.Count ? null : new ShellListAnswer(0, v[1]);
            },
            OnYesNo = _ =>
            {
                Log.Add("yesno,,89");
                return Take("yesno", 0) != 0;
            },
        };

        /// <summary>PoD's shop rules as the host wires them, the entries the oracle's traps.</summary>
        public ShopVenue Venue(bool trapBuy) => _venue = new()
        {
            PoolMoney = () => pool.Any(p => p != 0),
            Stock = () =>
            {
                if (trapBuy)
                {
                    Log.Add("buy");
                    return [];
                }
                return [.. stock.Select(it => PodShop.BuyRow(it, "ITEM" + It(it), priceClass))];
            },
            Buy = k =>
            {
                var item = stock[k];
                var r = PodShop.Buy(current, ref pool[0], PodShop.Price(item, priceClass), () =>
                {
                    Log.Add($"copy,{It(item)}");
                    return Take("copy", 0) == 0;
                });
                string? said = r switch
                {
                    PodShop.BuyResult.Bought => current.Name + (item[0x39] > 0 ? texts.BuysCounted : texts.Buys) + "ITEM" + It(item),
                    PodShop.BuyResult.NotEnoughMoney => texts.NotEnough,
                    _ => null,
                };
                if (said is not null)
                    Log.Add($"msg,{said}");
                return said;
            },
            View = () =>
            {
                Log.Add("view");
                Take("viewdone", 0);
            },
            Take = () => Entry("take"),
            Pool = () => Entry("pool"),
            Share = () => Entry("share"),
            Appraise = () =>
            {
                Log.Add("appraise");
                Take("appraise", 0);
            },
            MemberKey = c => Log.Add($"memberkey,{c}"),
            MoneyLeft = texts.LeftMoney,
            GoBack = texts.GoBack,
        };
    }

    [LoopFact]
    public void Shop_menu_and_buy_on_the_shell_match_PoD_tpov_0052_071e_and_0484()
    {
        var texts = Texts;
        var fails = new List<string>();
        var seen = new Dictionary<string, int>();
        int n = 0, offLine = 0;
        foreach (string kind in new[] { "shop", "buy" })
            foreach (var k in Cases(kind))
            {
                // a price class not among the eight: the program charges its stack's leftover word (original-bugs.md,
                // fixed: PodShop.Price charges the value); those cases are not compared
                if (kind == "buy" && !PodShop.PriceClasses.Contains(Int(k, "cls", 16)))
                    continue;
                var party = k.GetProperty("party").EnumerateArray().Select(p => Member(p.GetString()!)).ToList();
                var m0 = party[0];
                var stock = k.GetProperty("items").EnumerateArray().Select(p => Convert.FromHexString(p.GetString()!)).ToList();
                var pool = k.GetProperty("pool").EnumerateArray().Select(p => unchecked((uint)p.GetInt64())).ToArray();
                var run = new Run(m0, stock, pool, Int(k, "cls", 16), k.GetProperty("script"), texts);
                if (kind == "shop")
                {
                    Array.Clear(pool); // tpov_0052:071e clears the pool on entry
                    ShellShop.Run(run.Shell, run.Venue(trapBuy: true));
                }
                else
                    ShellShop.Buy(run.Shell, run.Venue(trapBuy: false));
                n++;
                if (run.OffLine)
                    offLine++;
                var want = k.GetProperty("calls").EnumerateArray().Select(c => c.GetString()!)
                    .Where(c => Compared.Contains(c.Split(',')[0])).ToList();
                if (!want.SequenceEqual(run.Log))
                {
                    int at = 0;
                    while (at < want.Count && at < run.Log.Count && want[at] == run.Log[at])
                        at++;
                    fails.Add($"{kind} case {n}: first difference at call {at}: program [{string.Join(" | ", want.Skip(at).Take(6))}], shell [{string.Join(" | ", run.Log.Skip(at).Take(6))}]");
                }
                foreach (var l in run.Log)
                {
                    string h = l.Split(',')[0];
                    seen[h] = seen.GetValueOrDefault(h) + 1;
                }
                var rec = Convert.FromHexString(k.GetProperty("party_after")[0].GetString()!);
                if (BitConverter.ToUInt16(rec, PodShop.Platinum) != m0.Word(PodShop.Platinum))
                    fails.Add($"{kind} case {n}: platinum program {BitConverter.ToUInt16(rec, PodShop.Platinum)}, shell {m0.Word(PodShop.Platinum)}");
                var poolAfter = k.GetProperty("pool_after").EnumerateArray().Select(p => unchecked((uint)p.GetInt64())).ToArray();
                if (!poolAfter.SequenceEqual(pool))
                    fails.Add($"{kind} case {n}: pool program [{string.Join(",", poolAfter)}], shell [{string.Join(",", pool)}]");
                // the stock's bytes after +0x2E (the name field and the list links are the oracle's own)
                static string Bytes(byte[] it) => Convert.ToHexString(it[0x2E..]);
                var stockAfter = k.GetProperty("stock_after").EnumerateArray().Select(p => Bytes(Convert.FromHexString(p.GetString()!))).ToList();
                if (!stockAfter.SequenceEqual(stock.Select(Bytes)))
                    fails.Add($"{kind} case {n}: stock differs");
            }
        Assert.True(fails.Count == 0, $"{fails.Count} differ of {n}:\n" + string.Join("\n", fails.Take(20)));
        Assert.True(n >= 450 && n - offLine >= 300, $"coverage: {n} ({offLine} with a key off the line)");
        var missing = new[] { "add", "buy", "view", "take", "pool", "share", "appraise", "memberkey", "yesno", "copy", "msg" }
            .Where(h => seen.GetValueOrDefault(h) == 0).ToList();
        Assert.True(missing.Count == 0, $"coverage: no '{string.Join("', '", missing)}' call");
    }

    /// <summary>The original's nil purchase (a word with no node, only from an empty stock) is left
    /// (docs/re/original-bugs.md "Buy with an empty stock"): the shell's Buy asks nothing with no stock.</summary>
    [Fact]
    public void Buy_with_an_empty_stock_is_left()
    {
        int asked = 0, bought = 0;
        ShellShop.Buy(new ScriptShell { OnListPage = (_, _, _) => { asked++; return new ShellListAnswer(0, 0); } },
            new ShopVenue { PoolMoney = () => false, Stock = () => [], Buy = _ => { bought++; return null; } });
        Assert.Equal((0, 0), (asked, bought));
    }
}
