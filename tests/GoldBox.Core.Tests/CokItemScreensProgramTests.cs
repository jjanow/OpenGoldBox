using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's Halve <c>tpov_00a8:2234</c> and Join <c>tpov_00a8:22e4</c> (Curse's, <see cref="FightItemScreens.Halve"/> /
/// <see cref="FightItemScreens.Join"/>) and Appraise <c>tpov_00b3:1929</c> (<see cref="CokShop.Appraise"/>, driven by
/// the menu loop as the program runs it) against the program under unicorn (tools/scripts/cok_items_oracle.py; private
/// fixture tests/fixtures-private/cok/program-v1.2/item_screens.json, 300 cases each): the item list after (bytes and
/// which item each node was), the record and the pool after, and the messages.
/// </summary>
public class CokItemScreensProgramTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "item_screens.json");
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
                Skip = "needs the private fixture tests/fixtures-private/cok/program-v1.2/item_screens.json";
        }
    }

    private static (EclCharacter C, List<byte[]> Items) Make(JsonElement c)
    {
        var rec = Convert.FromHexString(c.GetProperty("record").GetString()!);
        Array.Clear(rec, 0x143, 4);
        var ch = new EclCharacter(rec, 0x199, CreatureLayout.Cok);
        var items = c.GetProperty("items").EnumerateArray().Select(x =>
        {
            var b = Convert.FromHexString(x.GetString()!);
            Array.Clear(b, 0x2A, 4);
            return b;
        }).ToList();
        ch.Items.AddRange(items);
        return (ch, items);
    }

    private static void SameList(JsonElement c, EclCharacter ch, List<byte[]> items, string tag)
    {
        var after = c.GetProperty("list_after").EnumerateArray().ToList();
        Assert.True(after.Count == ch.Items.Count, $"{tag}: list length");
        for (int k = 0; k < after.Count; k++)
        {
            int from = after[k].GetProperty("from").GetInt32();
            if (from >= 0)
                Assert.True(ReferenceEquals(items[from], ch.Items[k]), $"{tag}: node {k} is item {from}");
            else
                Assert.False(items.Any(x => ReferenceEquals(x, ch.Items[k])), $"{tag}: node {k} is new");
            Assert.True(after[k].GetProperty("item").GetString()!.Equals(Convert.ToHexString(ch.Items[k]),
                StringComparison.OrdinalIgnoreCase), $"{tag}: node {k} bytes");
        }
        Assert.True(c.GetProperty("record_after").GetString()!.Equals(Convert.ToHexString(ch.Record),
            StringComparison.OrdinalIgnoreCase), $"{tag}: record");
    }

    private static List<string> Log(JsonElement c) =>
        c.GetProperty("log").EnumerateArray().Select(x => x[0].GetString()!).ToList();

    /// <summary>Halve: a copy with half the count after the item, or the message with a count below 2.</summary>
    [OracleFact]
    public void Halve_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0, halved = 0;
        foreach (var c in doc.RootElement.GetProperty("halve").EnumerateArray())
        {
            var (ch, items) = Make(c);
            bool ok = FightItemScreens.Halve(ch, items[c.GetProperty("at").GetInt32()]);
            Assert.True(ok == !Log(c).Contains("message"), $"case {n}: message");
            SameList(c, ch, items, $"halve {n}");
            halved += ok ? 1 : 0;
            n++;
        }
        Assert.Equal(300, n);
        Assert.InRange(halved, 100, 290);
    }

    /// <summary>Join: matching items folded into the chosen one up to 255 each, the emptied ones freed.</summary>
    [OracleFact]
    public void Join_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0, joined = 0;
        foreach (var c in doc.RootElement.GetProperty("join").EnumerateArray())
        {
            var (ch, items) = Make(c);
            FightItemScreens.Join(ch, items[c.GetProperty("at").GetInt32()]);
            int freed = Log(c).Count(x => x == "free");
            Assert.True(items.Count - ch.Items.Count == freed, $"case {n}: freed");
            SameList(c, ch, items, $"join {n}");
            joined += freed > 0 ? 1 : 0;
            n++;
        }
        Assert.Equal(300, n);
        Assert.InRange(joined, 30, 290);
    }

    /// <summary>
    /// Appraise, the program's loop around <see cref="CokShop.Appraise"/>: none of either → the message and result 0;
    /// else until E or Escape (or none left): G / J appraise one (the next key answers Keep / Sell), other keys do
    /// nothing; the recount after each pass. The program's empty-list loss is kept (asProgram).
    /// </summary>
    [OracleFact]
    public void Appraise_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0, kept = 0, sold = 0;
        foreach (var c in doc.RootElement.GetProperty("appraise").EnumerateArray())
        {
            string tag = $"appraise {n}";
            var (ch, items) = Make(c);
            var pool = c.GetProperty("pool").EnumerateArray().Select(x => x.GetUInt32()).ToArray();
            var keys = new Queue<char>(c.GetProperty("keys").GetString()!);
            var rolls = new Queue<int>(c.GetProperty("rolls").EnumerateArray().Select(x => x.GetInt32()));
            var draws = new Queue<int>(c.GetProperty("draws").EnumerateArray().Select(x => x.GetInt32()));
            int allowance = c.GetProperty("allowance").GetInt32();
            char Next() => keys.Count > 0 ? keys.Dequeue() : 'E';
            var log = new List<string>();
            int result = 1;
            if (ch.Word(CokShop.Gems) == 0 && ch.Word(CokShop.Jewelry) == 0)
            {
                log.Add("message");
                result = 0;
            }
            else
                while (ch.Word(CokShop.Gems) != 0 || ch.Word(CokShop.Jewelry) != 0)
                {
                    char k = Next();
                    log.Add("menu");
                    if (k is 'G' or 'J')
                    {
                        int before = ch.Items.Count;
                        var v = CokShop.Appraise(ch, pool, k == 'J', () => rolls.Count > 0 ? rolls.Dequeue() : 1,
                            m => (ushort)((draws.Count > 0 ? draws.Dequeue() : 0) % m),
                            (_, _) => { log.Add("menu"); return Next() == 'K'; }, allowance, out bool toPool,
                            asProgram: true);
                        if (v is not null)
                        {
                            if (toPool)
                                log.AddRange(["message", "overloaded"]);
                            if (ch.Items.Count > before) kept++;
                            else sold++;
                        }
                    }
                    log.Add("recount");
                    if (k is 'E' or '0')
                        break;
                }
            Assert.True(result == c.GetProperty("result").GetInt32(), $"{tag}: result");
            Assert.Equal(Log(c).Where(x => x is "message" or "overloaded" or "recount" or "menu"), log);
            SameList(c, ch, items, tag);
            Assert.True(pool.SequenceEqual(c.GetProperty("pool_after").EnumerateArray().Select(x => x.GetUInt32())),
                $"{tag}: pool");
            n++;
        }
        Assert.Equal(300, n);
        Assert.True(kept > 4 && sold > 50, $"kept {kept}, sold {sold}");
    }
    /// <summary>The original bug fixed (docs/re/original-bugs.md "Appraise with an empty pack"): a gem kept with an empty
    /// pack becomes the first item; asProgram loses it as the program does.</summary>
    [Fact]
    public void A_gem_kept_with_an_empty_pack_is_not_lost()
    {
        foreach (bool asProgram in new[] { false, true })
        {
            var ch = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
            ch.SetWord(CokShop.Gems, 1);
            var v = CokShop.Appraise(ch, new uint[5], false, () => 100, _ => 0, (_, canKeep) => canKeep, 0, out bool toPool,
                asProgram);
            Assert.Equal((ushort)2500, v);
            Assert.False(toPool);
            Assert.Equal(0, ch.Word(CokShop.Gems));
            Assert.Equal(0, ch.Word(CokShop.Steel));
            Assert.Equal(asProgram ? 0 : 1, ch.Items.Count);
            if (!asProgram)
                Assert.Equal(2500, BitConverter.ToUInt16(ch.Items[0], 0x3A));
        }
    }
}
