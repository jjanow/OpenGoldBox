using GoldBox.Core.Shell;
using System.IO.Compression;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's after-combat step, unit <c>tpov_004f</c> (<see cref="PodAfterCombat"/>, docs/re/pod-after-combat.md), against the
/// program run under emulation (<c>tools/scripts/pod_after_combat_oracle.py</c>, private fixture
/// <c>pod/program-v1.10/after_combat.json.gz</c>): per case one routine (PoD tpov_004f:0000 bundle, :0247 share, :051d
/// award, :072b results, :0b99 summary, :107c loot, :1308 removal, :145f the whole step) on made-up lists; the calls out
/// of the unit logged in order, the creatures, the list order, the current creature, the pool, the DS cells and the
/// global bytes compared. The oracle runs the original's bundling test (compared with it kept) and answers a division by
/// 0 with 0 (the fix).
/// </summary>
[Collection(nameof(PodAfterCombatProgramTests))]
public class PodAfterCombatProgramTests
{
    private const int Rec = 0x1FE;
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "after_combat.json.gz");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class AfterFactAttribute : FactAttribute
    {
        public AfterFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture pod/program-v1.10/after_combat.json.gz";
        }
    }

    private static string Entry(JsonElement e) =>
        string.Join(",", e.EnumerateArray().Select(x => x.ValueKind switch
        {
            JsonValueKind.String => x.GetString(),
            JsonValueKind.True => "1",
            JsonValueKind.False => "0",
            _ => x.GetRawText(),
        }));

    /// <summary>The host side, answering as the oracle's traps do and logging in their words.</summary>
    private sealed class Calls(List<EclCharacter> all, Dictionary<EclCharacter, List<byte[]>> owned, EclParty party,
        PodAfterCombatState state, JsonElement answers) : IPodAfterCombatCalls
    {
        public readonly List<string> Log = [];
        public readonly HashSet<EclCharacter> Freed = [];
        private readonly Dictionary<string, int> _asked = [];

        private int Idx(EclCharacter? c) => c is null ? -1 : all.IndexOf(c);
        private int CurIdx => Idx(party.Current);
        internal JsonElement? Next(string kind)
        {
            int k = _asked.GetValueOrDefault(kind);
            _asked[kind] = k + 1;
            var q = answers.GetProperty(kind);
            return k < q.GetArrayLength() ? q[k] : null;
        }

        public void RemoveEffect(EclCharacter c, byte id) => Log.Add($"effect,{Idx(c)},{id}");
        public void NameItem(byte[] item, EclCharacter? owner) =>
            Log.Add(owner is null ? $"name,-1,{state.Items.IndexOf(item)}" : $"name,{Idx(owner)},{owned[owner].IndexOf(item)}");
        public byte LevelCheck(EclCharacter c)
        {
            Log.Add($"ready,{Idx(c)}");
            return (byte)(c[0x172] ^ c[0x173] ^ 0x5A);
        }
        public void Recalculate(EclCharacter c) => Log.Add($"recalc,{Idx(c)}");
        public void CreatureLeft(EclCharacter c, bool freeIcon, bool keepCount) =>
            Log.Add($"leave,{Idx(c)},{(freeIcon ? 1 : 0)},{(keepCount ? 1 : 0)}");
        public void FreeCombatRecord(EclCharacter c)
        {
            Freed.Add(c);
            Log.Add($"freerec,{Idx(c)}");
        }
        public void ClearScreen() => Log.Add("clear");
        public void PartyGoneScreen()
        {
            Log.Add("text2,-1");
            Log.Add("text3,-1");
        }
        public void SummaryScreen(PodSummaryLine line, int share, bool experienceLines, PodSummaryLootLine loot)
        {
            Log.Add($"text,{(int)line},3");
            Log.Add($"shown,{share}");
            if (experienceLines)
            {
                Log.Add("text,-1,5");
                Log.Add($"text,{0x24FC},7");
            }
            if (loot != PodSummaryLootLine.None)
                Log.Add($"text,{(int)loot},10");
            Log.Add("ask,wait,0");
        }
        /// <summary>
        /// The shell's Treasure (<see cref="ShellTreasure"/>) driven by the program's answers: the loot line's entries
        /// logged as the program's codes (view 0 .. exit 5), a word not on the line (the program's 7) answered by going
        /// round again as its loop does, Escape as EXIT, Up / Down as the member keys; the Take menu, the item list and the
        /// exit question as the oracle's traps. The member-mark and question-box calls are presentation and not logged.
        /// </summary>
        public void Treasure(TreasureRules rules) =>
            ShellTreasure.Run(new Shell(this), rules with { MemberKey = code => Log.Add($"move,{code}") });

        private sealed class Shell(Calls c) : IShellUi
        {
            public void Print(string text, bool clearFirst) { }
            public void WaitKey() { }
            public void Pause(int milliseconds) { }
            public int? MenuLine(string? prompt, IReadOnlyList<string> words) => MenuLine(prompt, words, new ShellMenuKeys());
            public int? MenuLine(string? prompt, IReadOnlyList<string> words, ShellMenuKeys keys)
            {
                if (prompt == ShellTreasure.TakePrompt)
                {
                    c.Log.Add("menu,2");
                    byte t = (byte)(c.Next("take")?.GetInt32() ?? 2);
                    c.Log.Add($"ask,take,{t}");
                    return t switch
                    {
                        0 => (int)ShellTreasure.TakeEntry.Money,
                        1 => (int)ShellTreasure.TakeEntry.Items,
                        0x48 or 0x50 => ShellMenuKeys.Member(t),
                        0x1B => null,
                        _ => (int)ShellTreasure.TakeEntry.Exit,
                    };
                }
                var offered = words.Select(w => ShellTreasure.Words.ToList().IndexOf(w)).ToList();
                while (true)
                {
                    foreach (var o in offered)
                        c.Log.Add($"entry,{o}");
                    byte v = (byte)(c.Next("loot")?.GetInt32() ?? 5);
                    if (v is 1 or 3 or 4 && !offered.Contains(v))
                        v = 7;
                    c.Log.Add($"ask,loot,{v}");
                    if (v is 0x48 or 0x50)
                        return ShellMenuKeys.Member(v);
                    if (v == 0x1B)
                        return null;
                    if (offered.IndexOf(v) is var at and >= 0)
                        return at;
                }
            }
            public int? VerticalMenu(string? prompt, IReadOnlyList<string> items) => null;
            public ShellListAnswer? ListPage(string? prompt, IReadOnlyList<string> rows, IReadOnlyList<string> words)
            {
                c.Log.Add("menu,0");
                var a = c.Next("pick");
                bool exit = a is null || a.Value[0].GetInt32() != 0 || rows.Count == 0;
                int cursor = exit ? -1 : a!.Value[1].GetInt32() % rows.Count;
                c.Log.Add(exit ? "pick,1,-1" : $"pick,0,{cursor}");
                return exit ? null : new ShellListAnswer(0, cursor);
            }
            public int? ChooseMember(string prompt) => null;
            public long? Amount(string prompt, long max) => null;
            public bool YesNo(string prompt)
            {
                c.Log.Add("yesno");
                return !(c.Next("yes")?.GetBoolean() ?? true); // the oracle's answer: true leaves; the shell's yes goes back
            }
            public string InputText(string prompt, int maxLength) => "";
            public void TextPage(IReadOnlyList<string> lines) { }
        }

        public void View() => Log.Add("view");
        public void PoolMoney() => Log.Add("poolmoney");
        public void ShareMoney() => Log.Add("sharemoney");
        public void DetectMagic(byte spell) => Log.Add($"detect,{spell}");
        public void TakeMoney() => Log.Add("takemoney");
        public void Redraw() => Log.Add("redraw");
        public void RefreshCurrent() => Log.Add($"refresh,{CurIdx}");
        public bool GiveItem(byte[] item)
        {
            Log.Add($"give,{CurIdx},{state.Items.IndexOf(item)}");
            return (Next("give")?.GetInt32() ?? 0) == 0;
        }
        public void End() => Log.Add("end");
    }

    private static string Hex(byte[] b)
    {
        var c = (byte[])b.Clone();
        Array.Clear(c, 0x2A, 4);
        return Convert.ToHexString(c).ToLowerInvariant();
    }

    [AfterFact]
    public void The_after_combat_step_matches_PoD_tpov_004f()
    {
        using var fs = File.OpenRead(File_!);
        using var gz = new GZipStream(fs, CompressionMode.Decompress);
        using var doc = JsonDocument.Parse(gz);
        var fails = new List<string>();
        var kinds = new Dictionary<string, int>();
        int div0 = 0;
        PodAfterCombat.KeepBundleCompareBug = true;
        PodAfterCombat.KeepFledPoolBug = true;
        try
        {
            int n = 0;
            foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
            {
                n++;
                string kind = k.GetProperty("kind").GetString()!;
                kinds[kind] = kinds.GetValueOrDefault(kind) + 1;
                var why = RunCase(k, kind, ref div0);
                if (why is not null && fails.Count < 15)
                    fails.Add($"case {n} ({kind}): {why}");
            }
        }
        finally
        {
            PodAfterCombat.KeepBundleCompareBug = false;
            PodAfterCombat.KeepFledPoolBug = false;
        }
        Assert.True(fails.Count == 0, string.Join("\n", fails));
        Assert.All(new[] { "bundle", "share", "award", "results", "summary", "loot", "monsters", "driver" },
            x => Assert.True(kinds.GetValueOrDefault(x) >= 100, $"{x}: {kinds.GetValueOrDefault(x)} cases"));
        Assert.True(div0 > 0, "no case divided by 0");
    }

    private static string? RunCase(JsonElement k, string kind, ref int div0)
    {
        var party = new EclParty();
        var all = new List<EclCharacter>();
        var owned = new Dictionary<EclCharacter, List<byte[]>>();
        var recs = new Dictionary<EclCharacter, CombatRecord?>();
        foreach (var r in k.GetProperty("records").EnumerateArray())
        {
            var b = new byte[Rec];
            b[0x1ED] = (byte)r.GetProperty("status").GetInt32();
            b[0x1EE] = (byte)r.GetProperty("inplay").GetInt32();
            b[0x1EF] = (byte)r.GetProperty("hostile").GetInt32();
            b[0x147] = (byte)r.GetProperty("npc").GetInt32();
            b[0xAE] = (byte)r.GetProperty("class").GetInt32();
            var ab = r.GetProperty("ab");
            b[0x11] = (byte)ab[0].GetInt32();
            b[0x13] = (byte)ab[1].GetInt32();
            b[0x15] = (byte)ab[2].GetInt32();
            b[0x17] = (byte)ab[3].GetInt32();
            BitConverter.TryWriteBytes(b.AsSpan(0x172), r.GetProperty("xp").GetUInt32());
            BitConverter.TryWriteBytes(b.AsSpan(0x198), (ushort)r.GetProperty("xpv").GetInt32());
            for (int m = 0; m < 3; m++)
                BitConverter.TryWriteBytes(b.AsSpan(0x14B + 2 * m), (ushort)r.GetProperty("money")[m].GetInt32());
            b[0x1FC] = (byte)r.GetProperty("hp").GetInt32();
            int s = 0;
            foreach (var x in r.GetProperty("spells").EnumerateArray())
                b[0x1E + s++] = (byte)x.GetInt32();
            var c = new EclCharacter(b, Rec, CreatureLayout.Pod);
            foreach (var h in r.GetProperty("items").EnumerateArray())
                c.Items.Add(Convert.FromHexString(h.GetString()!));
            owned[c] = [.. c.Items];
            CombatRecord? cr = null;
            if (r.GetProperty("crec").GetBoolean())
            {
                cr = new CombatRecord();
                cr[CombatRecord.NotParty] = (byte)r.GetProperty("notparty").GetInt32(); // PoD raw +0x12
            }
            recs[c] = cr;
            all.Add(c);
            party.Members.Add(c);
        }
        party.CurrentIndex = k.GetProperty("cur").GetInt32();
        var g = new byte[0x400];
        foreach (var p in k.GetProperty("globals").EnumerateObject())
            g[int.Parse(p.Name)] = (byte)p.Value.GetInt32();
        var cells = k.GetProperty("cells");
        byte C(string n) => (byte)cells.GetProperty(n).GetInt32();
        var state = new PodAfterCombatState
        {
            Demo = (byte)k.GetProperty("demo").GetInt32(),
            Share = k.GetProperty("share_in").GetInt32(),
            PartyGone = C("8814"), MonstersFound = C("7ff4"), Fled = C("7ff5"), LootMoney = C("7ff6"),
            LootItems = C("7ff7"), OutOfPlay = C("c57a"), Won = C("c57f"), TypesText = C("8815"), GameMode = C("880c"),
            D9D92 = C("9d92"), D9D93 = C("9d93"), MenuCursor = C("aae5"),
        };
        Array.Fill(state.B01E, (byte)0x33);
        for (int m = 0; m < 3; m++)
            state.Money[m] = k.GetProperty("money")[m].GetUInt32();
        foreach (var h in k.GetProperty("pool").EnumerateArray())
            state.Items.Add(Convert.FromHexString(h.GetString()!));
        int thrown = k.GetProperty("thrown").GetInt32();
        state.LastThrown = thrown >= 0 ? state.Items[thrown] : null;
        var calls = new Calls(all, owned, party, state, k.GetProperty("answers"));
        var ac = new PodAfterCombat(party, c => recs[c], () => g, state, calls);
        switch (kind)
        {
            case "bundle": ac.Bundle(state.Items[k.GetProperty("target").GetInt32()]); break;
            case "share": state.Share = ac.Share(); break;
            case "award": ac.Award(state.Share); break;
            case "results": ac.Results(); break;
            case "summary": ac.Summary(state.Share); break;
            case "loot": ac.Loot(); break;
            case "monsters": ac.RemoveMonsters(); break;
            case "driver": ac.Run(); break;
        }

        // The shell's presentation is its own (backlog step 18b merge step 7): the current member's mark, the exit
        // question's two lines and its box cleared are not compared; every rule call and answer is.
        var log = k.GetProperty("log").EnumerateArray().Select(Entry)
            .Where(x => !x.StartsWith("mark,", StringComparison.Ordinal) && x is not ("clearask" or "text2,9509" or "text2,9550"))
            .ToList();
        int d0 = log.RemoveAll(x => x == "div0");
        div0 += d0;
        if (d0 != state.Diagnostics.Count)
            return $"divisions by 0: {d0}, diagnostics {state.Diagnostics.Count}";
        for (int i = 0; i < Math.Max(log.Count, calls.Log.Count); i++)
        {
            string a = i < log.Count ? log[i] : "(end)", b = i < calls.Log.Count ? calls.Log[i] : "(end)";
            if (a != b)
                return $"log {i}: program {a}, port {b}";
        }
        int idx = 0;
        foreach (var r in k.GetProperty("after").EnumerateArray())
        {
            var c = all[idx];
            bool crec = recs[c] is not null && !calls.Freed.Contains(c);
            var mine = (c[0x1ED], c[0x1EE], c[0x1FC], BitConverter.ToUInt32(c.Record, 0x172), c[0x1EC], crec);
            var theirs = ((byte)r.GetProperty("status").GetInt32(), (byte)r.GetProperty("inplay").GetInt32(),
                (byte)r.GetProperty("hp").GetInt32(), r.GetProperty("xp").GetUInt32(), (byte)r.GetProperty("ready").GetInt32(),
                r.GetProperty("crec").GetBoolean());
            if (mine != theirs)
                return $"creature {idx}: program {theirs}, port {mine}";
            idx++;
        }
        var order = k.GetProperty("order").EnumerateArray().Select(x => x.GetInt32()).ToList();
        var myOrder = party.Members.Select(m => all.IndexOf(m)).ToList();
        if (!order.SequenceEqual(myOrder))
            return $"order: program [{string.Join(",", order)}], port [{string.Join(",", myOrder)}]";
        if (k.GetProperty("cur_after").GetInt32() != all.IndexOf(party.Current!) && !(party.Current is null && k.GetProperty("cur_after").GetInt32() == -1))
            return $"current: program {k.GetProperty("cur_after").GetInt32()}, port {(party.Current is null ? -1 : all.IndexOf(party.Current))}";
        var pool = k.GetProperty("pool_after").EnumerateArray().Select(x => x.GetString()!).ToList();
        var myPool = state.Items.Select(Hex).ToList();
        if (!pool.SequenceEqual(myPool))
            return $"pool: program {pool.Count} items, port {myPool.Count}";
        for (int m = 0; m < 3; m++)
            if (k.GetProperty("money_after")[m].GetUInt32() != state.Money[m])
                return $"money {m}";
        var ca = k.GetProperty("cells_after");
        var mineCells = new Dictionary<string, byte>
        {
            ["8814"] = state.PartyGone, ["7ff4"] = state.MonstersFound, ["7ff5"] = state.Fled, ["7ff6"] = state.LootMoney,
            ["7ff7"] = state.LootItems, ["c57a"] = state.OutOfPlay, ["c57f"] = state.Won, ["8815"] = state.TypesText,
            ["880c"] = state.GameMode, ["9d92"] = state.D9D92, ["9d93"] = state.D9D93, // DS:AAE5 (the lit word): the shell's
        };
        foreach (var (name, v) in mineCells)
            if (ca.GetProperty(name).GetInt32() != v)
                return $"DS:{name}: program {ca.GetProperty(name).GetInt32()}, port {v}";
        var b01e = k.GetProperty("b01e_after").EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
        if (!b01e.SequenceEqual(state.B01E))
            return "DS:B01E..B023";
        if (k.GetProperty("share_after").GetInt32() != state.Share)
            return $"DS:C57B: program {k.GetProperty("share_after").GetInt32()}, port {state.Share}";
        foreach (var p in k.GetProperty("globals_after").EnumerateObject())
            if (p.Value.GetInt32() != g[int.Parse(p.Name)])
                return $"global byte {p.Name}: program {p.Value.GetInt32()}, port {g[int.Parse(p.Name)]}";
        return null;
    }

    /// <summary>The fix of PoD tpov_004f:0000's bundling test (original-bugs.md): items that differ in +0x3C..+0x3E stay
    /// apart; the original joins them (it compares each list item with itself).</summary>
    [Fact]
    public void PoD_tpov_004f_0000_bundles_only_items_equal_in_0x3C_to_0x3E()
    {
        byte[] Item(byte count, byte b3d)
        {
            var b = new byte[63];
            b[0x2E] = 1;
            b[0x39] = count;
            b[0x3D] = b3d;
            return b;
        }
        foreach (bool bug in new[] { false, true })
        {
            var state = new PodAfterCombatState();
            var head = Item(2, 0);
            state.Items.AddRange([head, Item(3, 1), Item(4, 0)]);
            var g = new byte[0x400];
            PodAfterCombat.KeepBundleCompareBug = bug;
            try
            {
                new PodAfterCombat(new EclParty(), _ => null, () => g, state, null!).Bundle(head);
            }
            finally
            {
                PodAfterCombat.KeepBundleCompareBug = false;
            }
            if (bug)
            {
                Assert.Single(state.Items);
                Assert.Equal(9, head[0x39]);
            }
            else
            {
                Assert.Equal(2, state.Items.Count);
                Assert.Equal(6, head[0x39]);
                Assert.Equal(3, state.Items[1][0x39]);
            }
        }
    }
}
