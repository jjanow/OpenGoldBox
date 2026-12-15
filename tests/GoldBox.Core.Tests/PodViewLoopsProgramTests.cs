using System.IO.Compression;
using System.Text;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's View and Items rules (<see cref="PodItemsRules"/>) on the shell's View and Items (<see cref="ShellView"/>,
/// <see cref="ShellItems"/>; backlog step 18b merge step 9) against the program: the private fixture
/// <c>pod/program-v1.10/pod_view.json.gz</c> (<c>tools/scripts/pod_view_oracle.py GAMEDIR 1000</c>), its "view" and "items"
/// cases, the program's picks answered through the shell. The calls that are rules are compared in order (the entries
/// offered each round, the entries' routines, the let-go tests, the boxes and questions, the removals, the recounts),
/// then the item list, the vault and done after. The program's pages (its page draws, heading, list arguments, lit word,
/// redraw flags) are the shell's now and are not compared.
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
    private static readonly PodItemsTexts Texts = PodItemsTexts.Plain;

    private static readonly string[] ViewCodes = ["ITEMS", "SPELLS", "TRADE", "DEPOSIT", "DROP", "LAY", "CURE", "EXIT"];
    private static readonly string[] ItemsCodes = ["READY", "USE", "TRADE", "DEPOSIT", "DROP", "HALVE", "JOIN", "SELL", "ID"];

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

    /// <summary>The fake front end and host: answers from the case's script, logs in the oracle's words.</summary>
    private sealed class Calls(List<EclCharacter> party, List<byte[]> items, JsonElement script, bool escapeLeaves)
        : IShellUi, IPodItemsCalls
    {
        public readonly List<string> Log = [];

        /// <summary>The script answered a key the menu did not offer (the oracle feeds any key; a menu of the shell
        /// answers only the words it shows): the case is not one play can reach.</summary>
        public bool Unreachable { get; private set; }

        private readonly Dictionary<string, Queue<JsonElement>> q = script.EnumerateObject()
            .ToDictionary(p => p.Name, p => new Queue<JsonElement>(p.Value.EnumerateArray()));

        private JsonElement? Next(string k) => q.TryGetValue(k, out var s) && s.Count > 0 ? s.Dequeue() : null;
        private int Take(string k, int fallback) => Next(k) is { } v ? v.GetInt32() : fallback;
        private int Who(EclCharacter c) => party.IndexOf(c);
        private string It(byte[] item) => items.FindIndex(x => ReferenceEquals(x, item)) is var i and >= 0 ? i.ToString() : "x";

        // ---- the shell's View page: the program's menu keys ----
        public int? SheetMenu(EclCharacter member, ShellSheet sheet, IReadOnlyList<string> words, ShellMenuKeys keys)
        {
            var codes = words.Select(w => Array.IndexOf(ViewCodes, w)).ToList();
            while (true)
            {
                foreach (int e in codes)
                    Log.Add($"add,{e}");
                int key = Next("menu") is { } a ? a.EnumerateArray().First().GetInt32() : 7;
                if (key == 0x1B && escapeLeaves)
                    return null;
                if (codes.IndexOf(key) is var i and >= 0)
                    return i;
                if (key is >= 0 and <= 7)
                {
                    Unreachable = true;
                    return null;
                }
                // any other key (an Escape the menu does not leave on) does nothing: the menu again
            }
        }

        // ---- the shell's Items page: the program's list answers ----
        public ShellListAnswer? ListPage(ShellListPage page)
        {
            var codes = page.Words.Select(w => Array.IndexOf(ItemsCodes, w)).ToList();
            foreach (int e in codes)
                Log.Add($"add,{e}");
            if (Next("list") is not { } a)
                return null;
            var v = a.EnumerateArray().Select(x => x.GetInt32()).ToArray();
            int key = v[0];
            int? row = v[1] >= 0 && v[1] < page.Rows.Count ? v[1] : null;
            if (key == 9 || (key == 0x1B && escapeLeaves))
                return null;
            if (codes.IndexOf(key) is var i and >= 0)
                return new ShellListAnswer(i, row);
            if (key is >= 0 and <= 8)
            {
                Unreachable = true;
                return null;
            }
            return new ShellListAnswer(0, null); // any other key: no entry, the stat pass, the list again
        }

        /// <summary>The rows' names (the Ready column; the page's call, not logged), written into the item as the program does.</summary>
        public string RowName(byte[] item)
        {
            string k = It(item);
            var name = Encoding.Latin1.GetBytes("ITEM" + k);
            item[0] = (byte)name.Length;
            name.CopyTo(item, 1);
            return "ITEM" + k;
        }

        /// <summary>The list's scripted answer as the program's key and row (the entries logged as offered).</summary>
        public (int Key, int? Row) ProgramList(IReadOnlyList<int> entries, int rows)
        {
            foreach (int e in entries)
                Log.Add($"add,{e}");
            if (Next("list") is not { } a)
                return (9, null);
            var v = a.EnumerateArray().Select(x => x.GetInt32()).ToArray();
            return (v[0], v[1] >= 0 && v[1] < rows ? v[1] : null);
        }

        public bool Items(ref bool done)
        {
            Log.Add("items");
            return done = Take("itemsdone", 0) != 0;
        }

        // ---- the Items commands' host (IPodItemsCalls) ----
        public string Name(byte[] item)
        {
            string k = It(item);
            Log.Add($"name,{k},0,0,0,0");
            var name = Encoding.Latin1.GetBytes("ITEM" + k); // the program's routine writes the name into the item
            item[0] = (byte)name.Length;
            name.CopyTo(item, 1);
            return "ITEM" + k;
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

        public void Id(byte[] item)
        {
            Log.Add($"id,{It(item)}");
            Take("id", 0);
        }

        public void Recount(EclCharacter member)
        {
            Log.Add($"recount,{Who(member)}");
            member.Record[0x1A6] = (byte)member.Items.Count;
        }

        // ---- not asked ----
        public void Print(string text, bool clearFirst) => throw new NotSupportedException();
        public void WaitKey() => throw new NotSupportedException();
        public void Pause(int milliseconds) => throw new NotSupportedException();
        public int? MenuLine(string? prompt, IReadOnlyList<string> words) => throw new NotSupportedException();
        public int? VerticalMenu(string? prompt, IReadOnlyList<string> items) => throw new NotSupportedException();
        public ShellListAnswer? ListPage(string? prompt, IReadOnlyList<string> rows, IReadOnlyList<string> words) => throw new NotSupportedException();
        public int? ChooseMember(string prompt) => throw new NotSupportedException();
        public long? Amount(string prompt, long max) => throw new NotSupportedException();
        bool IShellUi.YesNo(string prompt) => throw new NotSupportedException();
        public string InputText(string prompt, int maxLength) => throw new NotSupportedException();
        public void TextPage(IReadOnlyList<string> lines) => throw new NotSupportedException();
    }

    /// <summary>The program's calls that are rules (its pages' draws and arguments are the shell's now).</summary>
    private static bool IsRule(string call)
    {
        var f = call.Split(',');
        return f[0] switch
        {
            "page" or "menu" or "money" or "fightscreen" or "clear" or "cls" or "nameline" or "text" or "list" => false,
            "name" => f.Length > 4 && f[4] == "0", // the rows' names (with the Ready column) are the page's
            _ => true,
        };
    }

    /// <summary>Id's redraw flag is the page's: the call compared without it.</summary>
    private static string Rule(string call) => call.StartsWith("id,", StringComparison.Ordinal) ? string.Join(",", call.Split(',').Take(2)) : call;

    private static ViewRules View(EclCharacter m, byte mode, Calls calls) => new()
    {
        Member = m,
        Entries = c => PodItemsRules.ViewEntries(c, mode),
        Sheet = c => new ShellSheet { Name = c.Name },
        Word = e => e == ViewEntry.Drop && mode == 10 ? "DEPOSIT" : null,
        Command = (e, c) =>
        {
            bool done = false;
            switch (PodItemsRules.ViewKey(e, mode))
            {
                case 0:
                    calls.Items(ref done);
                    break;
                case 1:
                    calls.Log.Add("spells,0,0");
                    break;
                case 2:
                    calls.Log.Add("trademoney");
                    break;
                case 3:
                case 4:
                    calls.Log.Add("dropmoney,1");
                    break;
                case 5:
                    calls.Log.Add($"lay,0");
                    break;
                case 6:
                    calls.Log.Add($"cure,0");
                    break;
            }
            return done;
        },
    };

    private static ItemsRules Items(EclCharacter m, byte mode, byte g1, byte g13, bool fight, List<byte[]> vault, Calls calls) => new()
    {
        Member = m,
        Entries = c => PodItemsRules.ItemsEntries(c, mode, g1, g13, fight),
        Row = it => calls.RowName(it),
        Open = PodItemsRules.ItemsOpen,
        Word = e => e == ItemsEntry.Drop && mode == 10 ? "DEPOSIT" : null,
        Command = (e, c, item, d) => PodItemsRules.Command(c, item, PodItemsRules.ItemsKey(e, mode), mode, d, vault, Texts, calls),
        After = calls.Recount,
    };

    /// <summary>The Items entries' rule (<see cref="PodItemsRules.Command"/>) on the program's own keys, offered or not:
    /// each scripted answer's entry on its row, then the stat pass, until Exit, done or no items.</summary>
    private static bool ProgramKeys(EclCharacter m, byte mode, byte g1, byte g13, bool fight, bool esc, List<byte[]> vault, Calls calls)
    {
        bool done = false;
        while (!done && PodItemsRules.ItemsOpen(m))
        {
            var (key, row) = calls.ProgramList(PodTownScreens.ItemsEntries(m, mode, g1, g13, fight), m.Items.Count);
            if (key == 0x1B && esc)
                key = 9;
            var list = m.Items.ToList();
            if (row is int r && r < list.Count && key < 9)
                done = PodItemsRules.Command(m, list[r], key, mode, done, vault, Texts, calls);
            calls.Recount(m);
            if (key == 9)
                break;
        }
        return done;
    }

    [LoopFact]
    public void View_and_items_rules_match_PoD_tpov_00aa_0c9d_and_1067()
    {
        var fails = new List<string>();
        var seen = new Dictionary<string, int>();
        int n = 0, unreachable = 0;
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
                var calls = new Calls(party, items, k.GetProperty("script"), esc);
                var vault = new List<byte[]>();
                var before = items.Select(i => (byte[])i.Clone()).ToList();
                var recordBefore = (byte[])m0.Record.Clone();
                bool done = kind == "view"
                    ? ShellView.Run(calls, View(m0, mode, calls))
                    : ShellItems.Run(calls, Items(m0, mode, (byte)Int(k, "g1"), (byte)Int(k, "g13"), Int(k, "fight") != 0, vault, calls));
                if (calls.Unreachable && kind == "items")
                {
                    // the key was not offered (the oracle's fuzzed script): the entries' rule itself still answers for it,
                    // run on the program's own keys
                    unreachable++;
                    calls = new Calls(party, items, k.GetProperty("script"), esc);
                    for (int i = 0; i < items.Count; i++)
                        before[i].CopyTo(items[i], 0);
                    recordBefore.CopyTo(m0.Record, 0);
                    m0.Items.Clear();
                    m0.Items.AddRange(items);
                    vault.Clear();
                    done = ProgramKeys(m0, mode, (byte)Int(k, "g1"), (byte)Int(k, "g13"), Int(k, "fight") != 0, esc, vault, calls);
                }
                else if (calls.Unreachable)
                {
                    unreachable++;
                    continue;
                }
                var want = k.GetProperty("calls").EnumerateArray().Select(c => c.GetString()!).Where(IsRule).Select(Rule).ToList();
                var ours = calls.Log.Select(Rule).ToList();
                if (!want.SequenceEqual(ours))
                {
                    int at = 0;
                    while (at < want.Count && at < ours.Count && want[at] == ours[at])
                        at++;
                    fails.Add($"{kind} case {n}: first difference at call {at}: program [{string.Join(" | ", want.Skip(at).Take(6))}], engine [{string.Join(" | ", ours.Skip(at).Take(6))}]");
                }
                var itemsAfter = k.GetProperty("items_after").EnumerateArray().Select(p => p.ToString()).ToList();
                var left = m0.Items.Select(it => items.FindIndex(x => ReferenceEquals(x, it)).ToString()).ToList();
                if (!itemsAfter.SequenceEqual(left))
                    fails.Add($"{kind} case {n}: items program [{string.Join(",", itemsAfter)}], engine [{string.Join(",", left)}]");
                var vaultAfter = k.GetProperty("vault_after").EnumerateArray().Select(p => p.GetString()!).ToList();
                var vaultOurs = vault.Select(v => Convert.ToHexString(v).ToLowerInvariant()).ToList();
                if (!vaultAfter.SequenceEqual(vaultOurs))
                    fails.Add($"{kind} case {n}: vault program [{string.Join(",", vaultAfter)}], engine [{string.Join(",", vaultOurs)}]");
                if (k.GetProperty("done_after").GetInt32() != (done ? 1 : 0))
                    fails.Add($"{kind} case {n}: done program {k.GetProperty("done_after")}, engine {done}");
                foreach (var l in calls.Log)
                {
                    string h = l.Split(',')[0];
                    seen[h] = seen.GetValueOrDefault(h) + 1;
                }
            }
        Assert.True(fails.Count == 0, $"{fails.Count} differ of {n}:\n" + string.Join("\n", fails.Take(20)));
        Assert.True(n - unreachable >= 150, $"coverage: {n - unreachable} of {n} reachable");
        foreach (string h in new[] { "items", "spells", "trademoney", "dropmoney", "lay", "cure", "ready",
                     "use", "tradeitem", "remove", "box", "wait", "halve", "join", "sell", "id", "msg" })
            Assert.True(seen.GetValueOrDefault(h) > 0, $"coverage: no '{h}' call");
    }

    /// <summary>The original's endless loop (a count above 0 with an empty list) is left (docs/re/original-bugs.md).</summary>
    [Fact]
    public void Items_page_with_a_stale_count_and_no_items_is_left()
    {
        var m = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Pod);
        m.Record[0x1A6] = 2;
        var calls = new Calls([m], [], JsonDocument.Parse("{}").RootElement, true);
        Assert.False(ShellItems.Run(calls, Items(m, 1, 0, 0, false, [], calls)));
        Assert.Empty(calls.Log);
    }
}
