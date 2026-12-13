using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's money routines (unit <c>tpov_00b5</c>, docs/re/pod-town.md section 8, <see cref="PodMoney"/>) against the program
/// under unicorn (tools/scripts/pod_money_oracle.py; private fixture tests/fixtures-private/pod/program-v1.10/pod_money.json,
/// 700 cases, 100 per routine): the carry test PoD <c>tpov_00b5:005e</c>, AddPlatinum PoD <c>tpov_00b5:010d</c>, Trade PoD
/// <c>tpov_00b5:0368</c>, Pool PoD <c>tpov_00b5:0453</c>, Share PoD <c>tpov_00b5:0567</c>, Drop PoD <c>tpov_00b5:0966</c>, Take
/// PoD <c>tpov_00b5:09f5</c>: the members' three money words and weight, the pool, the flag and the message.
/// </summary>
public class PodMoneyProgramTests
{
    private static readonly string? FixturePath = PodFixture.Find("program-v1.10", "pod_money.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/pod/program-v1.10/pod_money.json";
        }
    }

    /// <summary>PoD <c>tpov_00b5</c>: every case equals the program.</summary>
    [OracleFact]
    public void Pod_money_routines_match_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var allow = new Dictionary<EclCharacter, int>();
            var party = c.GetProperty("members").EnumerateArray().Select(m =>
            {
                var ch = new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod);
                var coins = m.GetProperty("coins").EnumerateArray().Select(v => (ushort)v.GetInt32()).ToArray();
                for (int k = 0; k < 3; k++)
                    ch.SetWord(PodMoney.Coins + 2 * k, coins[k]);
                ch.SetWord(PodMoney.Weight, (ushort)m.GetProperty("weight").GetInt32());
                ch[PodMoney.Npc] = (byte)m.GetProperty("npc").GetInt32();
                allow[ch] = (ushort)m.GetProperty("allow").GetInt32();
                return ch;
            }).ToList();
            var pool = c.GetProperty("pool").EnumerateArray().Select(v => v.GetUInt32()).ToArray();
            uint amount = c.GetProperty("n").GetUInt32();
            int kind = c.GetProperty("kind_").GetInt32();
            string what = c.GetProperty("kind").GetString()!;
            var me = party[0];
            var calls = new List<string>();
            bool flagSet = false, flag = false;
            switch (what)
            {
                case "over":
                    bool over = PodMoney.Overloaded(me, amount, allow[me], out ushort room);
                    Assert.Equal(c.GetProperty("ret").GetInt32(), over ? 1 : 0);
                    Assert.Equal(c.GetProperty("room").GetUInt32(), room);
                    break;
                case "addplat":
                    if (PodMoney.AddPlatinum(me, pool, (ushort)amount, allow[me]))
                        calls.Add("box");
                    break;
                case "trade":
                    if (!PodMoney.Trade(party[0], party[1], kind, amount, allow[party[1]]))
                        calls.AddRange(["box", "root:550a", "root:6a11"]);
                    break;
                case "pool":
                    flag = PodMoney.Pool(party, pool);
                    flagSet = true;
                    break;
                case "share":
                    flag = PodMoney.Share(party, pool, x => allow[x]);
                    flagSet = true;
                    break;
                case "drop":
                    PodMoney.Drop(me, pool, kind, amount, c.GetProperty("screen").GetInt32());
                    break;
                case "take":
                    if (!PodMoney.Take(me, pool, kind, amount, allow[me]))
                        calls.AddRange(["box", "root:550a", "root:6a11"]);
                    break;
            }
            string tag = $"case {n} ({what})";
            Assert.True(c.GetProperty("calls").EnumerateArray().Select(x => x.GetString()).SequenceEqual(calls), tag);
            var after = c.GetProperty("after").EnumerateArray().ToList();
            for (int m = 0; m < party.Count; m++)
            {
                var want = after[m].EnumerateArray().Select(v => v.GetInt32());
                var got = new[] { party[m].Word(PodMoney.Coins), party[m].Word(PodMoney.Coins + 2), party[m].Word(PodMoney.Coins + 4),
                    party[m].Word(PodMoney.Weight) }.Select(v => (int)v);
                Assert.True(want.SequenceEqual(got), $"{tag} member {m}: want {string.Join(",", want)} got {string.Join(",", got)}");
            }
            Assert.True(c.GetProperty("pool_after").EnumerateArray().Select(v => v.GetUInt32()).SequenceEqual(pool),
                $"{tag} pool: want {c.GetProperty("pool_after")} got {string.Join(",", pool)}");
            if (flagSet)
                Assert.Equal(c.GetProperty("flag").GetInt32(), flag ? 1 : 0);
            n++;
        }
        Assert.Equal(700, n);
    }
}
