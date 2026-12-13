using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's Items-page routines (docs/re/pod-town.md section 9, <see cref="PodItems"/>) against the program under unicorn
/// (tools/scripts/pod_items_oracle.py; private fixture tests/fixtures-private/pod/program-v1.10/pod_items.json, 1000 cases,
/// 200 each): the let-go test PoD <c>tpov_00aa:0f54</c>, Join PoD <c>tpov_00aa:1c04</c>, Sell PoD <c>tpov_00aa:21e2</c>, Id
/// PoD <c>tpov_00aa:2564</c>, Appraise PoD <c>tpov_00b5:0eb7</c> (one pass, then Exit): the answer, the messages, the items removed, the counts and hidden bits, platinum, weight
/// and pool.
/// </summary>
public class PodItemsProgramTests
{
    private static readonly string? FixturePath = PodFixture.Find("program-v1.10", "pod_items.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/pod/program-v1.10/pod_items.json";
        }
    }

    /// <summary>PoD <c>tpov_00aa</c> items: every case equals the program.</summary>
    [OracleFact]
    public void Pod_items_routines_match_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var items = c.GetProperty("items").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)).ToList();
            var ch = new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod);
            ch.SetWord(PodMoney.Coins, (ushort)c.GetProperty("platinum").GetInt32());
            ch.SetWord(PodMoney.Weight, (ushort)c.GetProperty("weight").GetInt32());
            ch.Items.AddRange(items);
            var pool = new uint[] { c.GetProperty("pool").GetUInt32(), 0, 0 };
            bool answer = c.GetProperty("answer").GetBoolean();
            var item = items.Count > 0 ? items[c.GetProperty("pick").GetInt32()] : new byte[0x3F];
            var calls = new List<string>();
            string kind = c.GetProperty("kind").GetString()!;
            string tag = $"case {n} ({kind})";
            switch (kind)
            {
                case "letgo":
                    bool ok;
                    switch (PodItems.CanLetGo(item, c.GetProperty("scroll").GetInt32() != 0))
                    {
                        case PodItems.LetGo.Refused: calls.Add("box"); ok = false; break;
                        case PodItems.LetGo.Asks: calls.Add("ask"); ok = answer; break;
                        default: ok = true; break;
                    }
                    Assert.True(c.GetProperty("ret").GetInt32() == (ok ? 1 : 0), tag);
                    break;
                case "join":
                    PodItems.Join(ch, item, o => calls.Add($"remove,{items.IndexOf(o)}"));
                    break;
                case "sell":
                    calls.Add("ask");
                    if (answer)
                    {
                        calls.Add("box");
                        calls.Add($"remove,{items.IndexOf(item)}");
                        if (PodItems.Sell(ch, pool, item, c.GetProperty("allow").GetInt32()))
                            calls.Add("box");
                    }
                    break;
                case "appraise":
                {
                    ch[0x1A6] = (byte)c.GetProperty("count").GetInt32();
                    ch.SetWord(0x14D, (ushort)c.GetProperty("gems").GetInt32());
                    ch.SetWord(0x14F, (ushort)c.GetProperty("jewelry").GetInt32());
                    var rnd = new TurboPascalRandom(c.GetProperty("seed").GetUInt32());
                    calls.Add("dice,100,1");
                    int allow = c.GetProperty("allow").GetInt32();
                    ushort before = ch.Word(PodMoney.Coins);
                    var v = PodItems.Appraise(ch, pool, c.GetProperty("which").GetInt32() == 1, () => c.GetProperty("roll").GetInt32(),
                        rnd.Next, (_, _) => c.GetProperty("keep").GetInt32() == 1, allow, out bool toPool, asProgram: true);
                    Assert.NotNull(v);
                    if (toPool)
                        calls.Add("box");
                    calls.Add("recount"); // tpov_00ec:0ebf after the pass; the loop leaves at once when nothing is left
                    if (ch.Word(0x14D) != 0 || ch.Word(0x14F) != 0)
                        calls.Add("recount"); // the Exit pass
                    Assert.Equal(c.GetProperty("gems_after").GetInt32(), ch.Word(0x14D));
                    Assert.Equal(c.GetProperty("jewelry_after").GetInt32(), ch.Word(0x14F));
                    Assert.Equal(c.GetProperty("seed_after").GetUInt32(), rnd.Seed);
                    var chain = c.GetProperty("chain").EnumerateArray().Select(x => x.GetInt32()).ToList();
                    Assert.True(chain.SequenceEqual(ch.Items.Select(i => items.IndexOf(i))), $"{tag}: chain");
                    if (chain.Contains(-1))
                        Assert.Equal(c.GetProperty("new").GetString()!.Remove(0x2A * 2, 8), // the link aside
                            Convert.ToHexString(ch.Items[^1]).ToLowerInvariant().Remove(0x2A * 2, 8));
                    break;
                }
                case "id":
                    calls.Add("ask");
                    if (answer)
                    {
                        var r = PodItems.Identify(ch, pool, item);
                        if (r == PodItems.IdResult.NotEnoughMoney)
                            calls.Add("box");
                        Assert.True(c.GetProperty("flag").GetInt32() == (r == PodItems.IdResult.Identified ? 1 : 0), tag);
                    }
                    break;
            }
            var want = c.GetProperty("calls").EnumerateArray().Select(x => string.Join(",", x.EnumerateArray().Select(v => v.ToString())));
            Assert.True(want.SequenceEqual(calls), $"{tag}: want {string.Join(" | ", want)} got {string.Join(" | ", calls)}");
            Assert.Equal(c.GetProperty("platinum_after").GetInt32(), ch.Word(PodMoney.Coins));
            Assert.Equal(c.GetProperty("weight_after").GetInt32(), ch.Word(PodMoney.Weight));
            Assert.Equal(c.GetProperty("pool_after").GetUInt32(), pool[0]);
            Assert.True(c.GetProperty("counts_after").EnumerateArray().Select(v => v.GetInt32()).SequenceEqual(items.Select(i => (int)i[PodItems.Count])), tag);
            Assert.True(c.GetProperty("hidden_after").EnumerateArray().Select(v => v.GetInt32()).SequenceEqual(items.Select(i => (int)i[PodItems.Hidden])), tag);
            n++;
        }
        Assert.Equal(1000, n);
    }

    /// <summary>PoD <c>tpov_00aa:21e2</c>: ammunition (types 0x1E, 0x0C) in a stack sells by the twentieth; other stacks by the count.</summary>
    [Fact]
    public void Pod_sell_price_divides_only_ammunition_stacks()
    {
        var arrows = new byte[0x3F];
        arrows[PodItems.Type] = 0x1E;
        arrows[PodItems.Count] = 40;
        arrows[PodItems.Value] = 10;
        Assert.Equal(10, PodItems.SellPrice(arrows)); // 40 × 5 / 20
        arrows[PodItems.Type] = 5;
        Assert.Equal(200, PodItems.SellPrice(arrows)); // 40 × 5
    }
}
