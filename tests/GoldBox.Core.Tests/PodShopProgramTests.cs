using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's shop and ROB (docs/re/pod-town.md) against the program under unicorn (tools/scripts/pod_shop_oracle.py; private
/// fixture tests/fixtures-private/pod/program-v1.10/pod_shop.json, 900 cases): the carry test PoD <c>tpov_00aa:2dd0</c>
/// (<see cref="PodShop.Refuses"/>), Buy PoD <c>tpov_0052:0484</c> (<see cref="PodShop.Price"/>, <see cref="PodShop.Buy"/>),
/// ROB PoD <c>tpov_0040:1556</c> / <c>tpov_0055:1314</c> / <c>tpov_0055:1399</c> (<see cref="PodRob"/>); and a purchase in
/// DOSBox-X byte for byte (trace_shop_buy).
/// </summary>
public class PodShopProgramTests
{
    private static readonly string? FixturePath = Find("program-v1.10", "pod_shop.json");

    private static string? Find(string dir, string file)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", dir, file);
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
                Skip = "needs the private fixture tests/fixtures-private/pod/program-v1.10/pod_shop.json";
        }
    }

    private static IEnumerable<JsonElement> Cases(string kind)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        return doc.RootElement.GetProperty("cases").EnumerateArray()
            .Where(c => c.GetProperty("kind").GetString() == kind).Select(c => c.Clone()).ToList();
    }

    private static byte[] Hex(JsonElement e) => Convert.FromHexString(e.GetString()!);

    private static EclCharacter Member(byte[] record, IEnumerable<byte[]> items)
    {
        var c = new EclCharacter(record, record.Length, CreatureLayout.Pod);
        c.Items.AddRange(items);
        return c;
    }

    private static List<string> Calls(JsonElement c, params string[] names) =>
        c.GetProperty("calls").EnumerateArray()
            .Where(x => names.Contains(x[0].GetString()))
            .Select(x => string.Join(",", x.EnumerateArray().Select(v => v.ToString()))).ToList();

    /// <summary>PoD <c>tpov_00aa:2dd0</c>: the carry test on 300 cases (item cap and stacking, weight against the allowance).</summary>
    [OracleFact]
    public void Pod_carry_test_tpov_00aa_2dd0_matches_the_program()
    {
        int n = 0;
        foreach (var c in Cases("carry"))
        {
            var m = Member(Hex(c.GetProperty("record")), c.GetProperty("items").EnumerateArray().Select(Hex));
            bool refused = PodShop.Refuses(m, Hex(c.GetProperty("item")), c.GetProperty("flag").GetInt32() != 0);
            Assert.True((c.GetProperty("refused").GetInt32() != 0) == refused, $"carry case {n}");
            n++;
        }
        Assert.Equal(300, n);
    }

    /// <summary>
    /// PoD <c>tpov_0052:0484</c>: Buy's price, who pays and what is left, on the 300 buy cases; a class Buy does not know
    /// charges a stale stack word in the program (original bug, fixed: <see cref="PodShop.Price"/>), so those cases
    /// check only that the program did something other than the fixed price.
    /// </summary>
    [OracleFact]
    public void Pod_buy_tpov_0052_0484_matches_the_program()
    {
        int n = 0, known = 0;
        foreach (var c in Cases("buy"))
        {
            n++;
            int cls = c.GetProperty("class").GetInt32();
            if (!PodShop.PriceClasses.Contains(cls))
                continue;
            known++;
            var m = Member(Hex(c.GetProperty("record")), []);
            uint pool = c.GetProperty("pool").GetUInt32();
            bool refuse = c.GetProperty("refuse").GetInt32() != 0;
            bool copied = false;
            var r = PodShop.Buy(m, ref pool, PodShop.Price(Hex(c.GetProperty("item")), cls), () =>
            {
                copied = true;
                return !refuse;
            });
            var calls = Calls(c, "copy", "poor");
            Assert.Equal(calls.Any(x => x.StartsWith("copy", StringComparison.Ordinal)), copied);
            Assert.Equal(c.GetProperty("member").GetInt32(), m.Word(PodShop.Platinum));
            Assert.Equal(c.GetProperty("pool_after").GetUInt32(), pool);
            Assert.Equal(copied ? (refuse ? PodShop.BuyResult.Refused : PodShop.BuyResult.Bought) : PodShop.BuyResult.NotEnoughMoney, r);
        }
        Assert.Equal(300, n);
        Assert.True(known > 200, $"{known} cases with a known class");
    }

    /// <summary>
    /// PoD ROB <c>tpov_0040:1556</c> (money <c>tpov_0055:1314</c>, items <c>tpov_0055:1399</c>) on 300 cases: the money words, the
    /// d100 rolls asked for, and which items are unreadied and removed, in order. The program unreadies on the current
    /// character (original bug); the test only checks the item and its member.
    /// </summary>
    [OracleFact]
    public void Pod_rob_tpov_0040_1556_matches_the_program()
    {
        int n = 0;
        foreach (var c in Cases("rob"))
        {
            var members = c.GetProperty("members").EnumerateArray()
                .Select(x => Member(Hex(x.GetProperty("record")), x.GetProperty("items").EnumerateArray().Select(Hex))).ToList();
            var original = members.Select(m => m.Items.ToList()).ToList();
            var rolls = new Queue<int>(c.GetProperty("rolls").EnumerateArray().Select(x => x.GetInt32()));
            var log = new List<string>();
            int who = c.GetProperty("who").GetInt32(), cur = c.GetProperty("current").GetInt32();
            byte pct = (byte)c.GetProperty("pct").GetInt32(), chance = (byte)c.GetProperty("chance").GetInt32();
            var robbed = who == 0 ? [members[cur]] : members;
            foreach (var m in robbed)
            {
                int mi = members.IndexOf(m);
                PodRob.Money(m, pct);
                PodRob.Items(m, chance, () =>
                {
                    int r = rolls.Count > 0 ? rolls.Dequeue() : 1;
                    log.Add($"dice,1,100,{r}");
                    return r;
                }, (mm, it) => log.Add($"unready,{mi},{original[mi].IndexOf(it)}"));
            }
            // The program's order: per item, dice then (unready) then remove. Rebuild ours the same way.
            var expected = Calls(c, "dice", "unready", "remove");
            var ours = new List<string>();
            int k = 0;
            foreach (var m in robbed)
            {
                int mi = members.IndexOf(m);
                for (int ii = 0; ii < original[mi].Count; ii++)
                {
                    ours.Add(log.Where(x => x.StartsWith("dice", StringComparison.Ordinal)).ElementAt(k++));
                    if (!m.Items.Contains(original[mi][ii]))
                    {
                        if (log.Contains($"unready,{mi},{ii}"))
                            ours.Add($"unready,{mi},{ii}");
                        ours.Add($"remove,{mi},{ii}");
                    }
                }
            }
            Assert.Equal(expected, ours);
            var money = c.GetProperty("money").EnumerateArray().ToList();
            for (int i = 0; i < members.Count; i++)
                for (int w = 0; w < 3; w++)
                    Assert.Equal(money[i][w].GetInt32(), members[i].Word(PodRecord.Money + 2 * w));
            n++;
        }
        Assert.Equal(300, n);
    }

    /// <summary>
    /// A purchase in DOSBox-X (PoD <c>tpov_0052:0484</c> → <c>:035e</c>; trace_shop_buy): Binky buys the bowyer's first row
    /// (Staff Sling, 1 platinum, class 16) with 200 platinum and an empty pool; the record and items the game saved
    /// after it (slot B) equal the engine's: platinum 199, item count 6, carried weight (word 0x1E1) 960 → 1020 (the recount runs
    /// before the payment), the copy appended. The stock item is taken from the saved copy (its name field holds the
    /// list row), so the item half checks the copy step, not the stock builder.
    /// </summary>
    [PodTraceTheory]
    [InlineData("trace_shop_buy")]
    public void Pod_purchase_equals_DOSBox_byte_for_byte(string dir)
    {
        var root = PodTraceReplayTests.Fixtures!;
        var dump = PodTraceDump.Read(Path.Combine(root, dir, "trace.txt"));
        var after = File.ReadAllBytes(Path.Combine(root, dir, "after", "CHRDATB1.SAV"));
        var afterThg = File.ReadAllBytes(Path.Combine(root, dir, "after", "CHRDATB1.THG"));
        var m = Member(dump.Records[0].ToArray(), dump.Items[0].Select(x => x.ToArray()));
        // The stock item as the shop held it: the saved copy (its name field still holds the list row) without its link.
        var stock = afterThg.AsSpan(afterThg.Length - PodShop.ItemSize).ToArray();
        Assert.Equal(PodShop.ListRow("Staff Sling", 1), System.Text.Encoding.ASCII.GetString(stock, 1, PodShop.RowWidth));
        uint pool = 0;
        ushort price = PodShop.Price(stock, 16);
        Assert.Equal(1, price);
        var r = PodShop.Buy(m, ref pool, price, () => PodShop.Copy(m, stock, PodShop.Recount));
        Assert.Equal(PodShop.BuyResult.Bought, r);
        int[] pointers = [0x143, 0x1A7, 0x1AB, 0x1AF, 0x1B3, 0x1CF, 0x1D7, 0x1E3];
        bool IsPointer(int i) => pointers.Any(p => i >= p && i < p + 4);
        // The readied-pointer block 0x1AB..0x1DE and the far pointers are memory, not compared.
        for (int i = 0; i < after.Length; i++)
            if (!IsPointer(i) && !(i >= 0x1AB && i < 0x1DF))
                Assert.True(after[i] == m.Record[i], $"record byte 0x{i:X3}: DOSBox {after[i]}, engine {m.Record[i]}");
        Assert.Equal(afterThg.Length / PodShop.ItemSize, m.Items.Count);
        for (int k = 0; k < m.Items.Count; k++)
            for (int i = 0; i < PodShop.ItemSize; i++)
                if (i < 0x2A || i >= 0x2E)
                    Assert.Equal(afterThg[k * PodShop.ItemSize + i], m.Items[k][i]);
    }
}
