using System.Text.Json;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Client.Tests;

/// <summary>
/// The money Trade 0x23190 against the program: the fixture <c>program-v1.3/money.json.gz</c> (private, from
/// <c>tools/scripts/por_money_oracle.py</c>: 0x23190 run whole with 0x2581C, the input 0x24F1D and the transfer
/// 0x250D5 inside, the member pick START 0x37E8 and the coin list 0x2D669 answered from the script). The Client's
/// <c>CharacterView.TradeMoney</c> runs on the same members with the same answers: the redraws, the member pick's
/// start (DS:471A), the coin kinds offered per pass, the refusals (row 24), the coins of every member after and the
/// trade target after are compared. Weights: 0x250D5 moves neither weight word (an original bug fixed in s42,
/// <see cref="TradeRules.GiveCoins"/>), so before each coin list the members' weights are put back to the program's
/// (unchanged) values and the refusal test reads the same weight. The cases with the unwritten flag [bp−0x131] at 0
/// ('flag0': the program goes back to the redraw and the pick after the first coin list is left) are left out: the
/// Client ends Trade there, as the program does with a non-zero byte (the oracle's stack fill), see camp.md "Trade".
/// </summary>
public class MoneyTradeProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "money.json.gz") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/money.json.gz";
        }
    }

    private static readonly Lazy<JsonDocument> Doc = new(() =>
    {
        using var z = new System.IO.Compression.GZipStream(File.OpenRead(File_!), System.IO.Compression.CompressionMode.Decompress);
        return JsonDocument.Parse(z);
    });

    private static int[] Ints(JsonElement e) => [.. e.EnumerateArray().Select(x => x.GetInt32())];

    private static ushort Amount(Queue<int> keys, ushort max)
    {
        var input = new MoneyInput(max);
        while (keys.TryDequeue(out int k))
        {
            if (k == 13)
                return input.Value;
            if (k == 0x1B)
                return 0;
            if (k == 8)
                input.Backspace();
            else
                input.Key((char)k);
        }
        throw new InvalidOperationException("keys ran out");
    }

    [OracleFact]
    public void The_money_Trade_0x23190_matches_TradeMoney()
    {
        int n = 0, gives = 0, refused = 0, again = 0;
        foreach (var c in Doc.Value.RootElement.GetProperty("cases").EnumerateArray()
                     .Where(k => k.GetProperty("kind").GetString() == "trade" && !k.GetProperty("flag0").GetBoolean()))
        {
            string where = $"trade case {n}";
            var members = c.GetProperty("records").EnumerateArray().Select(r => new EclCharacter(Convert.FromHexString(r.GetString()!))).ToList();
            var weights = members.Select(m => m.Word(Money.Weight)).ToList();
            var party = new EclParty();
            party.Members.AddRange(members);
            var giver = members[c.GetProperty("giver").GetInt32()];
            party.CurrentIndex = c.GetProperty("giver").GetInt32();
            var log = c.GetProperty("log").EnumerateArray().ToList();
            var program = new Queue<JsonElement>(log.Where(x =>
                x.TryGetProperty("memberPick", out _) || x.TryGetProperty("list", out _) || x.TryGetProperty("message", out _)
                || (x.TryGetProperty("call", out var k) && k.GetString() == "redraw")));
            var keys = new Queue<int>(Ints(c.GetProperty("keys")));
            var pickAnswers = new Queue<object?>();
            var lit = new List<EclCharacter?>();
            JsonElement Next(string what)
            {
                Assert.True(program.TryDequeue(out var x), $"{where}: the engine goes on to {what}, the program had ended");
                return x;
            }
            var t = new TradeContext
            {
                Dialog = new Dialog(r =>
                {
                    switch (r)
                    {
                        case ChoiceRequest:
                            if (pickAnswers.Count == 0)
                            {
                                // a new member pick: its start is the lit member, DS:471A
                                var x = Next("a member pick");
                                Assert.True(x.TryGetProperty("memberPick", out var mp), $"{where}: the engine picks a member, the program {x}");
                                int start = x.GetProperty("start").GetInt32();
                                Assert.True(start == (lit[^1] is { } l ? members.IndexOf(l) : -1), $"{where}: the pick's start");
                                if (mp.ValueKind == JsonValueKind.Null)
                                    return 1; // Exit
                                pickAnswers.Enqueue(TradeContext.MemberPick - mp.GetInt32());
                                pickAnswers.Enqueue(0); // Select
                            }
                            return pickAnswers.Dequeue();
                        case DelayRequest:
                        {
                            var x = Next("a row-24 message");
                            Assert.True(x.TryGetProperty("message", out _), $"{where}: the engine refuses, the program {x}");
                            refused++;
                            return null;
                        }
                        default:
                            throw new InvalidOperationException($"unexpected {r}");
                    }
                }, new TextWindow()),
                Text = new GameText(),
                Party = party,
                Pool = new uint[7],
                Treasure = [],
                Random = _ => 0,
                Memory = new EclMemory { GameSpeed = 2 },
                InterfaceRedraw = () =>
                {
                    var x = Next("a redraw");
                    Assert.True(x.TryGetProperty("call", out _), $"{where}: the engine redraws, the program {x}");
                },
                RosterDrawnLit = who => lit.Add(who),
                TradeTarget = members[c.GetProperty("start").GetInt32()],
            };
            CharacterView.TradeMoney(t, giver, (who, kinds, words) =>
            {
                for (int i = 0; i < members.Count; i++)
                    members[i].SetWord(Money.Weight, weights[i]); // the program's weights (0x250D5 moves none)
                var x = Next("a coin list");
                Assert.True(x.TryGetProperty("list", out var rows), $"{where}: the engine shows coins, the program {x}");
                var shown = rows.EnumerateArray().Select(r => CoinRows.KindOf(r.GetString()!)).ToList();
                Assert.Equal(kinds.OrderByDescending(k => k), shown);
                if (x.GetProperty("pick").ValueKind == JsonValueKind.Null)
                    return null;
                int kind = shown[x.GetProperty("pick").GetInt32()];
                gives++;
                return (kind, Amount(keys, FightItemScreens.Coins(who, kind)));
            });
            Assert.True(program.Count == 0, $"{where}: the program went on: {(program.Count > 0 ? program.Peek() : default)}");
            for (int i = 0; i < members.Count; i++)
                Assert.True(Ints(c.GetProperty("coins")[i]).SequenceEqual(Enumerable.Range(0, 7).Select(k => (int)FightItemScreens.Coins(members[i], k))),
                    $"{where}: member {i}'s coins");
            int target = c.GetProperty("target").GetInt32();
            Assert.True(target == (t.TradeTarget is { } tt ? members.IndexOf(tt) : -1), $"{where}: the trade target");
            if (log.Count(x => x.TryGetProperty("call", out var k) && k.GetString() == "redraw") > 1)
                again++;
            n++;
        }
        Assert.True(n >= 190 && gives > 1000 && refused > 200 && again > 50, $"{n} cases, {gives} transfers, {refused} refused, {again} back to the pick");
    }

    /// <summary>
    /// View's Drop 0x234E1 (the fixture's "drop" cases) against the Client's own copy for the hall, camp, shop / temple,
    /// loot and command-line View (<c>CharacterView.DropMoney</c>; the fight's is Core's, MoneyProgramTests): the venue
    /// from the case's DS:49F3 (5, the fight, left out), the kinds per coin list, the picks and amounts, the coins,
    /// weight and pool after.
    /// </summary>
    [OracleFact]
    public void View_s_Drop_0x234E1_matches_CharacterView_DropMoney()
    {
        int n = 0, lists = 0;
        foreach (var c in Doc.Value.RootElement.GetProperty("cases").EnumerateArray()
                     .Where(k => k.GetProperty("kind").GetString() == "drop" && k.GetProperty("context").GetInt32() != 5))
        {
            string where = $"drop case {n}";
            var ch = new EclCharacter(Convert.FromHexString(c.GetProperty("record").GetString()!));
            var venue = c.GetProperty("context").GetInt32() switch
            {
                0 => Venue.PartyMenu,
                1 => Venue.Shop,
                2 => Venue.Camp,
                6 => Venue.Loot,
                _ => Venue.Explore,
            };
            var pool = c.GetProperty("pool").EnumerateArray().Select(x => (uint)x.GetInt64()).ToArray();
            var keys = new Queue<int>(Ints(c.GetProperty("keys")));
            var program = new Queue<JsonElement>(c.GetProperty("log").EnumerateArray().Where(x => x.TryGetProperty("list", out _)));
            var party = new EclParty();
            party.Members.Add(ch);
            var t = new TradeContext
            {
                Dialog = new Dialog(r => throw new InvalidOperationException($"unexpected {r}"), new TextWindow()),
                Text = new GameText(),
                Party = party,
                Pool = pool,
                Treasure = [],
                Random = _ => 0,
                Memory = new EclMemory { GameSpeed = 2 },
            };
            CharacterView.DropMoney(t, ch, venue, (who, kinds, words) =>
            {
                Assert.Equal(ch.Word(Money.Weight), who.Word(Money.Weight)); // the page under the list (fixed, s233)
                Assert.True(program.TryDequeue(out var x), $"{where}: the engine shows coins once more");
                var shown = x.GetProperty("list").EnumerateArray().Select(r => CoinRows.KindOf(r.GetString()!)).ToList();
                Assert.Equal(kinds.OrderByDescending(k => k), shown);
                lists++;
                if (x.GetProperty("pick").ValueKind == JsonValueKind.Null)
                    return null;
                int kind = shown[x.GetProperty("pick").GetInt32()];
                return (kind, Amount(keys, FightItemScreens.Coins(ch, kind)));
            }, new EclCharacter(ch.Record));
            Assert.True(program.Count == 0, $"{where}: the program showed {program.Count} more coin lists");
            Assert.Equal(Ints(c.GetProperty("coins")), Enumerable.Range(0, 7).Select(k => (int)FightItemScreens.Coins(ch, k)));
            Assert.True(c.GetProperty("weight").GetInt32() == ch.Word(Money.Weight), $"{where}: weight");
            Assert.Equal(c.GetProperty("poolAfter").EnumerateArray().Select(x => (uint)x.GetInt64()), pool);
            n++;
        }
        Assert.True(n >= 200 && lists > 1000, $"{n} cases, {lists} lists");
    }

    /// <summary>
    /// The page under Drop's coin list keeps the member's own record size and layout (s211 Curse check F2: a Curse or
    /// SotSB member was copied into PoR's 0x11D-byte layout and the page read a garbage sheet: MONSTER, AC 60, HP 6/0).
    /// </summary>
    [Theory]
    [InlineData(0x11D)]
    [InlineData(0x1A6)]
    [InlineData(0x1B7)]
    public void Drop_s_page_copy_keeps_the_members_layout(int size)
    {
        var ch = new EclCharacter(null, size) { Name = "BAKSHI" };
        ch.SetWord(CreatureField.Encumbrance, 123);
        ch.SetWord(CreatureField.Money + 2 * 6, 300);
        ch.Items.Add(new byte[EclCharacter.ItemRecordSize]);
        ch.Effects.Add(new byte[EclCharacter.EffectRecordSize]);
        var party = new EclParty();
        party.Members.Add(ch);
        var t = new TradeContext
        {
            Dialog = new Dialog(r => throw new InvalidOperationException($"unexpected {r}"), new TextWindow()),
            Text = new GameText(),
            Party = party,
            Pool = new uint[7],
            Treasure = [],
            Random = _ => 0,
            Memory = new EclMemory { GameSpeed = 2 },
        };
        EclCharacter? seen = null;
        var shown = CharacterView.DropMoney(t, ch, Venue.PartyMenu, (who, kinds, words) =>
        {
            seen = who;
            return null;
        }, ch);
        Assert.NotNull(seen);
        foreach (var page in new[] { seen!, shown })
        {
            Assert.Equal(size, page.Record.Length);
            Assert.Same(ch.Layout, page.Layout);
            Assert.Equal("BAKSHI", page.Name);
            Assert.Equal(123, page.Word(CreatureField.Encumbrance));
            Assert.Equal(300, page.Word(CreatureField.Money + 2 * 6));
            Assert.Single(page.Items);
            Assert.Single(page.Effects);
        }
    }
}
