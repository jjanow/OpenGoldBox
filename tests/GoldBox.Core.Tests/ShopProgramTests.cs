using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Core.Tests;

/// <summary>
/// The temple's pay question 0x4636 and the shop's Buy 0x7035 against the program itself (shop-format.md): private fixture
/// <c>program-v1.3/shop.json</c> made by <c>tools/scripts/por_shop_oracle.py</c>. The answer, the record, its items,
/// the pool and the row-24 messages must equal the program's (<see cref="Money.Pay"/>, <see cref="ShopRules.Buy"/>).
/// </summary>
public class ShopProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "shop.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/shop.json";
        }
    }

    private static readonly Lazy<JsonElement> Root = new(() => JsonDocument.Parse(File.ReadAllText(File_!)).RootElement);

    private static bool PointerByte(int b) => b is >= 0x7F and < 0x83 or >= 0xC8 and < 0xCC or >= 0xCC and < 0x100 or >= 0x104 and < 0x10C;

    private static uint[] Pool(JsonElement a) => a.EnumerateArray().Select(v => v.GetUInt32()).ToArray();

    private static void Compare(string what, EclCharacter c, string wantHex, List<string> fails)
    {
        var w = Convert.FromHexString(wantHex);
        for (int b = 0; b < EclCharacter.RecordSize; b++)
            if (!PointerByte(b) && w[b] != c[b])
                fails.Add($"{what} +{b:X2}: {c[b]} vs {w[b]}");
    }

    [OracleFact]
    public void The_temple_pay_question_matches_0x4636()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Root.Value.GetProperty("pay").EnumerateArray())
        {
            string what = $"pay {n++}";
            var c = new EclCharacter(Convert.FromHexString(k.GetProperty("record").GetString()!));
            var pool = Pool(k.GetProperty("pool"));
            int answer = k.GetProperty("answer").GetInt32(), messages = 0;
            if (answer == 'Y' && Money.Pay(c, pool, (ushort)k.GetProperty("price").GetInt32(), wideCharacterTotal: false) == Money.Payer.None)
            {
                answer = 'N'; // not enough: the row-24 message and the answer N
                messages++;
            }
            if (answer != k.GetProperty("result").GetInt32() || messages != k.GetProperty("messages").GetInt32())
                fails.Add($"{what}: {(char)answer} / {messages} vs {(char)k.GetProperty("result").GetInt32()} / {k.GetProperty("messages")}");
            Compare(what, c, k.GetProperty("after").GetString()!, fails);
            if (!pool.SequenceEqual(Pool(k.GetProperty("poolAfter"))))
                fails.Add($"{what}: pool {string.Join(",", pool)}");
        }
        Assert.True(n >= 100);
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(30)));
    }

    [OracleFact]
    public void Buy_matches_0x7035()
    {
        var table = new BaseItemTable(Convert.FromHexString(Root.Value.GetProperty("items_5582").GetString()!));
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Root.Value.GetProperty("buy").EnumerateArray())
        {
            string what = $"buy {n++}";
            var c = new EclCharacter(Convert.FromHexString(k.GetProperty("record").GetString()!));
            foreach (var it in k.GetProperty("items").EnumerateArray())
                c.Items.Add(Convert.FromHexString(it.GetString()!));
            var pool = Pool(k.GetProperty("pool"));
            var stock = k.GetProperty("stock").EnumerateArray().Select(s => Convert.FromHexString(s.GetString()!)).ToList();
            int messages = 0;
            foreach (var step in k.GetProperty("log").EnumerateArray())
            {
                int key = step[0].GetInt32();
                if (key != 'B' && key != 13)
                    break;
                var r = ShopRules.Buy(c, pool, stock[step[1].GetInt32()], Carrying.StrengthAllowance(c), x => StatRecalc.Recalculate(x, table));
                if (r != ShopRules.BuyResult.Bought)
                    messages++; // not enough money (0x2233) or the copy step's refusal message
            }
            if (messages != k.GetProperty("messages").GetInt32())
                fails.Add($"{what}: {messages} messages vs {k.GetProperty("messages")}");
            Compare(what, c, k.GetProperty("after").GetString()!, fails);
            var want = k.GetProperty("itemsAfter").EnumerateArray().Select(x => x.GetString()!).ToList();
            var have = c.Items.Select(i =>
            {
                var b = (byte[])i.Clone();
                Array.Clear(b, 0x2A, 4);
                return Convert.ToHexString(b).ToLowerInvariant();
            }).ToList();
            var wantNoLink = want.Select(x => x[..(0x2A * 2)] + "00000000" + x[(0x2E * 2)..]).ToList();
            if (!wantNoLink.SequenceEqual(have))
                fails.Add($"{what}: items [{string.Join(" ", have)}] vs [{string.Join(" ", wantNoLink)}]");
            if (!pool.SequenceEqual(Pool(k.GetProperty("poolAfter"))))
                fails.Add($"{what}: pool {string.Join(",", pool)} vs {string.Join(",", Pool(k.GetProperty("poolAfter")))}");
            int si = 0;
            foreach (var s in k.GetProperty("stockAfter").EnumerateArray())
            {
                var w = Convert.FromHexString(s.GetString()!);
                for (int b = 0; b < w.Length; b++)
                    if (b is < 0x2A or >= 0x2E && w[b] != stock[si][b])
                        fails.Add($"{what}: stock {si} +{b:X2} {stock[si][b]:X2} vs {w[b]:X2}");
                si++;
            }
        }
        Assert.True(n >= 100);
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(30)));
    }
}
