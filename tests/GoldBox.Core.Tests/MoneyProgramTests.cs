using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Core.Tests;

/// <summary>
/// View's money routines against the program: the fixture <c>program-v1.3/money.json.gz</c> (private, from
/// <c>tools/scripts/por_money_oracle.py</c>) holds the amount input 0x24F1D run on scripted keys (every row-24 draw it
/// made), the drop step 0x2568A, and View's Drop 0x234E1 run whole (0x2581C, 0x24F1D, 0x2568A inside; the list window
/// and the keys from the script). Compared here: <see cref="MoneyInput"/> (the value and the cells after the prompt as
/// the program leaves them after every key), <see cref="FightItemScreens.DropCoins"/> (coins, weight, pool) and
/// <see cref="FightItemScreens.DropMoney"/> (the coin kinds offered per pass, the picks and amounts, the money, weight
/// and pool after).
/// </summary>
public class MoneyProgramTests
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

    internal static IEnumerable<JsonElement> Cases(string kind) =>
        Doc.Value.RootElement.GetProperty("cases").EnumerateArray().Where(k => k.GetProperty("kind").GetString() == kind);

    private static int[] Ints(JsonElement e) => [.. e.EnumerateArray().Select(x => x.GetInt32())];

    /// <summary>Row 24 as the program's draws leave it (40 cells).</summary>
    private sealed class Row
    {
        public readonly char[] Cells = Enumerable.Repeat(' ', 40).ToArray();

        public void Apply(JsonElement x)
        {
            if (x.TryGetProperty("blank", out var b))
            {
                var a = Ints(b);
                for (int i = a[0]; i < Math.Min(40, a[0] + a[3]); i++)
                    Cells[i] = ' ';
            }
            else if (x.TryGetProperty("text", out var t))
            {
                int col = t[0].GetInt32();
                string s = t[3].GetString()!;
                for (int i = 0; i < s.Length && col + i < 40; i++)
                    Cells[col + i] = s[i];
            }
        }
    }

    [OracleFact]
    public void The_amount_input_0x24F1D_answers_and_draws_as_the_program()
    {
        int n = 0, stale = 0;
        foreach (var c in Cases("input"))
        {
            ushort max = (ushort)c.GetProperty("max").GetInt32();
            string prompt = c.GetProperty("prompt").GetString()!;
            var input = new MoneyInput(max);
            var row = new Row();
            int last = -1;
            string where = $"case {n}: max {max}, keys {string.Join(",", Ints(c.GetProperty("keys")))}";
            foreach (var x in c.GetProperty("log").EnumerateArray())
            {
                if (x.TryGetProperty("key", out var k))
                {
                    // before each key: the prompt and the cells after it as MoneyInput models the program's
                    string want = (prompt + input.ProgramCells).PadRight(40)[..40];
                    Assert.True(want == new string(row.Cells), $"{where}: row 24 '{new string(row.Cells)}', engine '{want}'");
                    // the fix (s65): the engine draws the line itself, never the program's stale digits
                    Assert.Equal(input.Typed, input.Shown);
                    if (input.ProgramCells != input.Typed)
                        stale++;
                    last = k.GetInt32();
                    if (last == 8)
                        input.Backspace();
                    else
                        input.Key((char)last);
                    continue;
                }
                if (x.TryGetProperty("text", out var t) && last >= 0)
                    Assert.True(t[0].GetInt32() == prompt.Length && t[1].GetInt32() == 24 && t[2].GetInt32() == 15, $"{where}: the line's place");
                row.Apply(x);
            }
            int value = last == 0x1B ? 0 : input.Value;
            Assert.True(c.GetProperty("value").GetInt32() == value, $"{where}: value {c.GetProperty("value").GetInt32()}, engine {value}");
            Assert.True(row.Cells.All(ch => ch == ' '), $"{where}: row 24 not blanked at the end");
            n++;
        }
        Assert.True(n >= 500 && stale > 50, $"{n} cases, {stale} keys read with stale digits on the screen");
    }

    private static EclCharacter Record(JsonElement e) => new(Convert.FromHexString(e.GetString()!));

    private static uint[] Pool(JsonElement e) => [.. e.EnumerateArray().Select(x => (uint)x.GetInt64())];

    private static int[] Coins(EclCharacter c) => [.. Enumerable.Range(0, 7).Select(k => (int)FightItemScreens.Coins(c, k))];

    [OracleFact]
    public void The_drop_step_0x2568A_matches_DropCoins()
    {
        int n = 0, pooled = 0;
        foreach (var c in Cases("dropCoins"))
        {
            var ch = Record(c.GetProperty("record"));
            var pool = Pool(c.GetProperty("pool"));
            var before = (uint[])pool.Clone();
            byte ctx = (byte)c.GetProperty("context").GetInt32();
            FightItemScreens.DropCoins(ch, c.GetProperty("coin").GetInt32(), (ushort)c.GetProperty("amount").GetInt32(), ctx, pool);
            string where = $"case {n}";
            Assert.Equal(Ints(c.GetProperty("coins")), Coins(ch));
            Assert.True(c.GetProperty("weight").GetInt32() == ch.Word(FightItemScreens.Weight), $"{where}: weight");
            Assert.Equal(Pool(c.GetProperty("poolAfter")), pool);
            if (!pool.SequenceEqual(before))
                pooled++;
            n++;
        }
        Assert.True(n >= 300 && pooled > 30, $"{n} cases, {pooled} into the pool");
    }

    private sealed class Chooser(Func<EclCharacter, IReadOnlyList<int>, (int Kind, ushort Amount)?> coins) : IItemScreenChooser
    {
        public ViewEntry ChooseView(EclCharacter c, IReadOnlyList<ViewEntry> entries) => throw new InvalidOperationException();
        public ItemChoice ChooseItem(EclCharacter c, IReadOnlyList<ItemsEntry> entries, IReadOnlyList<byte[]> items) => throw new InvalidOperationException();
        public (int Kind, ushort Amount)? ChooseCoins(EclCharacter c, IReadOnlyList<int> kinds) => coins(c, kinds);
    }

    /// <summary>The value the money input gives for the keys it reads from <paramref name="keys"/> (to Return / Escape).</summary>
    internal static ushort Amount(Queue<int> keys, ushort max)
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

    /// <summary>The coin kinds a pass of the program's list showed (0x2581C's reading of each row), and its pick.</summary>
    internal static (List<int> Kinds, int? Pick) Pass(JsonElement x)
    {
        var rows = x.GetProperty("list").EnumerateArray().Select(r => r.GetString()!).ToList();
        int? pick = x.GetProperty("pick").ValueKind == JsonValueKind.Null ? null : x.GetProperty("pick").GetInt32();
        return ([.. rows.Select(CoinRows.KindOf)], pick);
    }

    [OracleFact]
    public void View_s_Drop_0x234E1_matches_DropMoney()
    {
        int n = 0, passes = 0, dropped = 0;
        foreach (var c in Cases("drop"))
        {
            var ch = Record(c.GetProperty("record"));
            var pool = Pool(c.GetProperty("pool"));
            byte ctx = (byte)c.GetProperty("context").GetInt32();
            var keys = new Queue<int>(Ints(c.GetProperty("keys")));
            var program = new Queue<JsonElement>(c.GetProperty("log").EnumerateArray().Where(x => x.TryGetProperty("list", out _)));
            string where = $"case {n}";
            var screens = new FightItemScreens(new Chooser((who, kinds) =>
            {
                Assert.True(program.TryDequeue(out var x), $"{where}: the engine asks for coins once more");
                var (shown, pick) = Pass(x);
                // the program lists the kinds held, highest first (each new row is put in front)
                Assert.Equal(kinds.OrderByDescending(k => k), shown);
                passes++;
                if (pick is not { } row)
                    return null;
                int kind = shown[row];
                ushort amount = Amount(keys, FightItemScreens.Coins(who, kind));
                if (amount > 0)
                    dropped++;
                return (kind, amount);
            }));
            screens.DropMoney(ch, ctx, pool);
            Assert.True(program.Count == 0, $"{where}: the program showed {program.Count} more coin lists");
            Assert.Equal(Ints(c.GetProperty("coins")), Coins(ch));
            Assert.True(c.GetProperty("weight").GetInt32() == ch.Word(FightItemScreens.Weight), $"{where}: weight");
            Assert.Equal(Pool(c.GetProperty("poolAfter")), pool);
            n++;
        }
        Assert.True(n >= 300 && passes > 1000 && dropped > 300, $"{n} cases, {passes} lists, {dropped} drops");
    }
}
