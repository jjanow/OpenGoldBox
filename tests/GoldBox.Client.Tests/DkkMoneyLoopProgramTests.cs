using System.Globalization;
using System.Text.Json;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>
/// The Client's own shop loop and Take loop on Death Knights' records against the program (<c>tpov_003e:06f3</c>,
/// <c>tpov_009d:0ac4</c> and <c>:09e4</c>; parts shoploop and take of items.json, tools/scripts/dkk_items_oracle.py). Every loop
/// is bounded by the answers of its case.
/// </summary>
public sealed class DkkMoneyLoopProgramTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (Path.Combine(d.FullName, "tests/fixtures-private/dkk/program-v1.10/items.json") is var p && File.Exists(p))
                return p;
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/dkk/program-v1.10/items.json";
        }
    }

    private static List<JsonElement> Part(string name)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        return [.. doc.RootElement.GetProperty(name).Clone().EnumerateArray()];
    }

    private static EclCharacter Make(JsonElement hex)
    {
        var bytes = new byte[436];
        Convert.FromHexString(hex.GetString()!).CopyTo(bytes, 0);
        return new EclCharacter(bytes, bytes.Length, CreatureLayout.Dkk);
    }

    private static int[] Ints(JsonElement e) => [.. e.EnumerateArray().Select(x => x.GetInt32())];

    private static string Coins(EclCharacter c) => string.Join(',', new[] { 4, 5, 6 }.Select(k => FightItemScreens.Coins(c, k)));

    private static TradeContext Trade(Func<PlayerRequest, object?> ask, params EclCharacter[] members)
    {
        var p = new EclParty { CurrentIndex = 0 };
        p.Members.AddRange(members);
        return new()
        {
            Dialog = new Dialog(ask, new TextWindow()) { SotsbMemberKeys = () => true },
            Text = new GameText(),
            Party = p,
            Pool = new uint[7],
            Treasure = [],
            Random = _ => 0,
            Cotab = true,
            CokItemRules = true,
            Dkk = true,
            CotabRecalculate = _ => { },
        };
    }

    [OracleFact]
    public void The_shops_loop_matches_tpov_003e_06f3()
    {
        string[] words = ["BUY", "VIEW", "TAKE", "POOL", "SHARE", "APPR", "EXIT"];
        var cases = Part("shoploop");
        Assert.Equal(7, cases.Count);
        foreach (var c in cases)
        {
            var members = c.GetProperty("records").EnumerateArray().Select(Make).ToArray();
            var menus = new Queue<int>(Ints(c.GetProperty("menus")));
            var answers = new Queue<char>(c.GetProperty("answers").GetString()!);
            var seen = new List<string>();
            TradeContext t = null!;
            t = Trade(r =>
            {
                if (r is ListRequest)
                    return new ListAnswer(-1, 0); // Take left at once
                if (r is not ChoiceRequest q)
                    return null;
                var items = q.Items.ToList();
                if (!items.Contains("BUY"))
                    return items.IndexOf(answers.Dequeue() == 'Y' ? "YES" : "NO");
                var offered = items.Where(w => w != "AMMO").Select(w => Array.FindIndex(words, x => w.StartsWith(x, StringComparison.Ordinal)));
                seen.Add($"{string.Join(',', offered)} pool {string.Join(',', t.Pool.Skip(4))}");
                int pick = menus.Dequeue();
                return pick == 27 ? -1 : items.FindIndex(w => w.StartsWith(words[pick], StringComparison.Ordinal));
            }, members);
            (t.Pool[4], t.Pool[5], t.Pool[6]) = (500, 7, 9);
            VenueScreens.Shop(t);
            Assert.Equal(c.GetProperty("words").EnumerateArray().Select(w => $"{string.Join(',', Ints(w[0]))} pool {string.Join(',', Ints(w[1]))}"), seen);
            Assert.Equal(Ints(c.GetProperty("pool_after")).Select(v => (uint)v), t.Pool.Skip(4));
            Assert.Equal(c.GetProperty("after").EnumerateArray().Select(r => Coins(Make(r))), members.Select(Coins));
            Assert.Empty(menus);
            Assert.Empty(answers);
        }
    }

    /// <summary>The program lists the last kind first, ours the first (the list is the shell's); the kinds, the coin a row stands
    /// for, the amount's limit and what is taken are the program's. Left out: pools whose low word the program takes for the whole
    /// (original bug, fixed) and members the fix keeps from wrapping.</summary>
    [OracleFact]
    public void The_take_loop_matches_tpov_009d_0ac4()
    {
        int run = 0;
        foreach (var c in Part("take"))
        {
            var m = Make(c.GetProperty("record"));
            var pool = c.GetProperty("pool").EnumerateArray().Select(x => x.GetUInt32()).ToArray();
            if (pool.Any(v => v > 65535) || m.Word(CreatureField.Encumbrance) + pool.Sum(v => v) > 65535)
                continue;
            run++;
            var rows = c.GetProperty("rows").EnumerateArray().Select(r => r.EnumerateArray().Select(x => x.GetString()!).ToList()).ToList();
            var amounts = Ints(c.GetProperty("amounts"));
            var limits = c.GetProperty("log").EnumerateArray().Select(x => x.GetString()!).Where(x => x.StartsWith("max", StringComparison.Ordinal)).ToList();
            var asked = new List<string>();
            int list = 0;
            var t = Trade(r =>
            {
                if (r is ListRequest l)
                {
                    // the program's words with our coin names
                    var got = l.Rows.Select(x => x.Split(' ')[^1]).Reverse().ToList();
                    Assert.Equal(rows[list].Select(x => x.Split(' ')[^1]), got);
                    int pick = list == 0 ? c.GetProperty("first").GetInt32() : 0;
                    return list++ == amounts.Length ? new ListAnswer(-1, 0) : new ListAnswer(ListRequest.RowPicked, l.Rows.Count - 1 - pick);
                }
                if (r is not TextRequest q)
                    return null;
                asked.Add($"max {q.Maximum}");
                return Math.Min(amounts[list - 1], (int)q.Maximum!).ToString(CultureInfo.InvariantCulture);
            }, m);
            pool.CopyTo(t.Pool, 4);
            MoneyScreens.Take(t);
            Assert.Equal(limits, asked);
            Assert.Equal(c.GetProperty("pool_after").EnumerateArray().Select(x => x.GetUInt32()), t.Pool.Skip(4));
            var want = Make(c.GetProperty("after"));
            Assert.Equal((Coins(want), want.Word(CreatureField.Encumbrance)), (Coins(m), m.Word(CreatureField.Encumbrance)));
        }
        Assert.True(run >= 40, $"only {run} cases compared");
    }
}
