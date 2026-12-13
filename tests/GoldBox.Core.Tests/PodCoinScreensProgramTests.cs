using System.IO.Compression;
using System.Text;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's coin screens (<see cref="PodCoinScreens"/>) against the program: the private fixture
/// <c>pod/program-v1.10/pod_view.json.gz</c> (<c>tools/scripts/pod_view_oracle.py GAMEDIR 1000</c>), its "parse",
/// "tradem", "dropm" and "take" cases. Every call out is compared in order (the clear, the pick, the page and its money
/// box, the list's state reset, the list with its rows, top and lit word, the question with its maximum, the transfers,
/// the release), then the members' coin words, the pool, DS:82E2 and DS:AE62 after. The transfers' effects are the
/// oracle's (each routine confirmed in <c>PodMoneyProgramTests</c>).
/// </summary>
public class PodCoinScreensProgramTests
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

    public sealed class CoinFactAttribute : FactAttribute
    {
        public CoinFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture pod/program-v1.10/pod_view.json.gz";
        }
    }

    /// <summary>The program's texts as the oracle logs them.</summary>
    private static readonly PodCoinTexts Texts = new(["Platinum", "Gems", "Jewelry"], ["Platinum ", "Gems ", "Jewelry "],
        "How much ", "How many ", "will you trade? ", "will you drop? ", "will you deposit? ", " will you take? ",
        "trade to?", "select type of coin ", "Select");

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

    /// <summary>The fake host: answers from the case's script, logs in the oracle's words, moves coins as its traps do.</summary>
    private sealed class Calls(List<EclCharacter> party, uint[] pool, JsonElement script, byte lit) : IPodCoinCalls
    {
        public readonly List<string> Log = [];
        public byte Lit = lit;
        private readonly Dictionary<string, Queue<JsonElement>> q = script.EnumerateObject()
            .ToDictionary(p => p.Name, p => new Queue<JsonElement>(p.Value.EnumerateArray()));

        private JsonElement? Next(string k) => q.TryGetValue(k, out var s) && s.Count > 0 ? s.Dequeue() : null;
        private int Who(EclCharacter? c) => c is null ? -1 : party.IndexOf(c);
        private static ushort Coin(EclCharacter c, int k) => c.Word(PodMoney.Coins + 2 * k);
        private static void SetCoin(EclCharacter c, int k, int v) => c.SetWord(PodMoney.Coins + 2 * k, unchecked((ushort)v));

        public void Clear() => Log.Add("clear");
        public EclCharacter? Pick(string prompt, EclCharacter? start)
        {
            Log.Add($"pick,{prompt},1,1,{Who(start)}");
            int k = Next("pick")?.GetInt32() ?? -1;
            return k >= 0 ? party[k] : null;
        }
        public void Page() => Log.Add("page");
        public void Money() => Log.Add("money");
        public void Screen(byte n) => Log.Add($"screen,{n}");
        public void ListInit(byte n) => Log.Add($"listinit,{n}");
        public (byte Key, int? Row) List(PodListBox b, IReadOnlyList<string> rows, ref ushort top)
        {
            Log.Add($"list,{Texts.Heading},{Texts.Word},{b.Left},{b.Top},{b.Right},{b.Bottom},{(b.Exit ? 1 : 0)},{b.Last},1,{top},{Lit},{string.Join("|", rows)}");
            if (Next("list") is not { } a)
                return (9, null);
            var v = a.EnumerateArray().Select(x => x.GetInt32()).ToArray();
            top = (ushort)v[3];
            Lit = (byte)v[4];
            return ((byte)v[0], v[1] >= 0 && v[1] < rows.Count ? v[1] : null);
        }
        public ushort Number(string prompt, uint max)
        {
            Log.Add($"number,{prompt},10,{max}");
            return (ushort)(Next("number")?.GetInt32() ?? 0);
        }
        public void FreeList() => Log.Add("free");
        private bool Move() => (Next("move")?.GetInt32() ?? 1) != 0;
        public void TradeCoins(int kind, ushort n, EclCharacter to, EclCharacter from)
        {
            Log.Add($"tradecoins,{kind},{n},{Who(to)},{Who(from)}");
            if (!Move())
                return;
            SetCoin(from, kind, Coin(from, kind) - n);
            SetCoin(to, kind, Coin(to, kind) + n);
        }
        public void DropCoins(int kind, ushort n, EclCharacter member)
        {
            Log.Add($"dropcoins,{kind},{n},{Who(member)}");
            SetCoin(member, kind, Coin(member, kind) - n);
        }
        public void TakeCoins(int kind, ushort n, EclCharacter member)
        {
            Log.Add($"takecoins,{kind},{n},{Who(member)}");
            if (!Move())
                return;
            uint m = (int)pool[kind] < n ? pool[kind] : n;
            pool[kind] -= m;
            SetCoin(member, kind, Coin(member, kind) + (int)m);
        }
    }

    [CoinFact]
    public void Row_parser_matches_PoD_tpov_00b5_0af2()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Cases("parse"))
        {
            n++;
            string label = "old";
            int? kind = PodCoinScreens.ParseRow(k.GetProperty("row").GetString()!, Texts, ref label);
            if (kind != k.GetProperty("kind_after").GetInt32() || label != k.GetProperty("label").GetString())
                fails.Add($"{k.GetProperty("row")}: program {k.GetProperty("kind_after")} '{k.GetProperty("label")}', engine {kind} '{label}'");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(20)));
        Assert.True(n >= 100, $"coverage: {n}");
    }

    [CoinFact]
    public void Trade_drop_and_take_money_match_PoD_tpov_00aa_274e_2a8a_and_tpov_00b5_0b93()
    {
        var fails = new List<string>();
        var moved = new Dictionary<string, int> { ["tradem"] = 0, ["dropm"] = 0, ["take"] = 0 };
        int n = 0;
        foreach (string kind in new[] { "tradem", "dropm", "take" })
            foreach (var k in Cases(kind))
            {
                n++;
                var party = k.GetProperty("party").EnumerateArray().Select(p => Member(p.GetString()!)).ToList();
                var pool = k.GetProperty("pool").EnumerateArray().Select(p => unchecked((uint)p.GetInt32())).ToArray();
                bool esc = k.GetProperty("aae6").GetInt32() != 0;
                byte mode = (byte)k.GetProperty("mode").GetInt32();
                var calls = new Calls(party, pool, k.GetProperty("script"), 0);
                EclCharacter? sel = party[k.TryGetProperty("sel", out var s) ? s.GetInt32() : 0];
                byte ae62 = 0x77;
                switch (kind)
                {
                    case "tradem":
                        PodCoinScreens.TradeMoney(party[0], ref sel, esc, Texts, calls, doneUnwritten: !k.GetProperty("flag0").GetBoolean());
                        break;
                    case "dropm":
                        PodCoinScreens.DropMoney(party[0], k.GetProperty("flag").GetInt32() != 0, mode, Texts, calls);
                        break;
                    default:
                        if (PodCoinScreens.Take(party[0], pool, esc, Texts, calls) is { } f)
                            ae62 = (byte)(f ? 1 : 0);
                        break;
                }
                var want = k.GetProperty("calls").EnumerateArray().Select(c => c.GetString()!).ToList();
                if (!want.SequenceEqual(calls.Log))
                    fails.Add($"{kind} case {n}: program [{string.Join(" | ", want)}], engine [{string.Join(" | ", calls.Log)}]");
                var after = k.GetProperty("party_after").EnumerateArray().Select(p => Convert.FromHexString(p.GetString()!)).ToList();
                for (int m = 0; m < party.Count; m++)
                    for (int c = 0; c < PodMoney.Kinds; c++)
                    {
                        int at = PodMoney.Coins + 2 * c;
                        if (BitConverter.ToUInt16(after[m], at) != party[m].Word(at))
                            fails.Add($"{kind} case {n}: member {m} coin {c}: program {BitConverter.ToUInt16(after[m], at)}, engine {party[m].Word(at)}");
                    }
                var poolAfter = k.GetProperty("pool_after").EnumerateArray().Select(p => unchecked((uint)p.GetInt64())).ToArray();
                if (!poolAfter.SequenceEqual(pool))
                    fails.Add($"{kind} case {n}: pool program [{string.Join(",", poolAfter)}], engine [{string.Join(",", pool)}]");
                if (kind == "tradem" && k.GetProperty("sel_after").GetInt32() != party.IndexOf(sel!))
                    fails.Add($"{kind} case {n}: DS:82E2 program {k.GetProperty("sel_after")}, engine {party.IndexOf(sel!)}");
                if (k.GetProperty("ae62").GetInt32() != ae62)
                    fails.Add($"{kind} case {n}: DS:AE62 program {k.GetProperty("ae62")}, engine {ae62}");
                if (k.GetProperty("lit_after").GetInt32() != calls.Lit)
                    fails.Add($"{kind} case {n}: DS:AAE5 program {k.GetProperty("lit_after")}, engine {calls.Lit}");
                moved[kind] += calls.Log.Count(l => l.Contains("coins,"));
            }
        Assert.True(fails.Count == 0, $"{fails.Count} differ of {n}:\n" + string.Join("\n", fails.Take(20)));
        Assert.True(n >= 300 && moved.Values.All(v => v > 20), $"coverage: {n} cases, moves {string.Join(", ", moved)}");
    }
}
