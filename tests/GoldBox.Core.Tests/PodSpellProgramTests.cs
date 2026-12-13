using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's spells (unit <c>tpov_00bb</c>, docs/re/pod-spells.md) against the program itself: the private fixture
/// <c>pod/program-v1.10/spells.json</c> (<c>tools/scripts/pod_spell_oracle.py</c>) holds the spell and routine tables
/// after the builder <c>tpov_00bb:6dfb</c>, and made-up characters run through the castable test <c>:0000</c>, the casting
/// level <c>tpov_00ec:2d90</c> with range <c>:0d5b</c> and duration <c>:0e1d</c>, the dice <c>tpov_00e2:1374</c> and the
/// lists <c>:09de</c>. Core must give the same answers and RandSeed.
/// </summary>
public sealed partial class PodSpellProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "spells.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture pod/program-v1.10/spells.json";
        }
    }

    private const int Rec = 0x1FE;

    private static readonly Lazy<JsonDocument> Doc = new(() => JsonDocument.Parse(File.ReadAllText(File_!)));

    /// <summary>The program's spell table (DS:651A + 16, ids 1..126) as the oracle read it.</summary>
    private static readonly Lazy<SpellTable> Table = new(() => SpellTable.FromBytes(
        Convert.FromHexString(Doc.Value.RootElement.GetProperty("table").GetProperty("spells").GetString()!), FightSpells.PodLastId));

    private static IEnumerable<JsonElement> Of(string kind) =>
        Doc.Value.RootElement.GetProperty("cases").EnumerateArray().Where(c => c.GetProperty("kind").GetString() == kind);

    private static EclCharacter Load(JsonElement c) =>
        new(Convert.FromHexString(c.GetProperty("record").GetString()!), Rec, CreatureLayout.Pod);

    private static void Done(List<string> fails, int n, int min)
    {
        Assert.True(n >= min, $"only {n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(30)));
    }

    private static (FightSpells Spells, TurboPascalRandom Rng) Build(JsonElement k, EclCharacter? current)
    {
        var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
        var fx = new EffectHandlers(rng.Next) { CurrentCharacter = () => current };
        return (new FightSpells(Table.Value, fx, rng.Next) { Pod = true }, rng);
    }

    /// <summary>PoD: the routine table DS:AB3E + 4·id after tpov_00bb:6dfb is <see cref="FightSpells.PodRoutines"/>.</summary>
    [OracleFact]
    public void The_routine_table_is_the_programs_tpov_00bb_6dfb()
    {
        var t = Doc.Value.RootElement.GetProperty("table");
        var routines = t.GetProperty("routines").EnumerateArray().Select(r => r.GetInt32()).ToArray();
        Assert.Equal(routines, FightSpells.PodRoutines.Select(r => (int)r));
        Assert.Equal(126 * 16, Convert.FromHexString(t.GetProperty("spells").GetString()!).Length);
    }

    /// <summary>PoD tpov_00bb:0000 (castable), with tpov_0102:1276 / :0c12 (class levels, old class).</summary>
    [OracleFact]
    public void Castable_matches_tpov_00bb_0000()
    {
        var fails = new List<string>();
        int n = 0, yes = 0;
        foreach (var k in Of("cancast"))
        {
            var c = Load(k.GetProperty("creatures")[0]);
            int id = k.GetProperty("id").GetInt32();
            // ids 127 (AND 0x7F) reads the bytes past the table; the lists never hold it
            if ((id & 0x7F) > FightSpells.PodLastId)
                continue;
            bool got = FightSpells.PodCanCast(Table.Value[id & 0x7F].CastClass, c, k.GetProperty("scroll").GetInt32() != 0,
                k.GetProperty("fight").GetInt32() != 0);
            int want = k.GetProperty("result").GetProperty("answer").GetInt32();
            yes += want;
            if ((got ? 1 : 0) != want)
                fails.Add($"case {n} id {id}: {got}");
            n++;
        }
        Assert.True(yes > 30, $"{yes} castable");
        Done(fails, n, 350);
    }

    /// <summary>PoD tpov_00ec:2d90 (casting level, cap 0 / 1), tpov_00bb:0d5b (range), :0e1d (duration).</summary>
    [OracleFact]
    public void Casting_level_range_and_duration_match_tpov_00ec_2d90()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Of("level"))
        {
            var c = Load(k.GetProperty("creatures")[0]);
            var (s, rng) = Build(k, c);
            int id = k.GetProperty("id").GetInt32();
            s.UsingItem = k.GetProperty("item").GetInt32() != 0;
            var res = k.GetProperty("result");
            byte level = FightSpells.PodCasterLevel(c, Table.Value[id].CastClass, s.UsingItem, k.GetProperty("cap").GetInt32() != 0);
            byte range = s.Range(id);
            ushort duration = s.Duration(id);
            if (level != res.GetProperty("level").GetInt32() || range != res.GetProperty("range").GetInt32() ||
                duration != res.GetProperty("duration").GetInt32() || rng.Seed != res.GetProperty("seedAfter").GetUInt32())
                fails.Add($"case {n} id {id}: level {level} range {range} duration {duration} ({res})");
            n++;
        }
        Done(fails, n, 350);
    }

    /// <summary>PoD tpov_00e2:1374(count, sides): count dice of the sides, each Random(sides) + 1, a byte sum.</summary>
    [OracleFact]
    public void Dice_match_tpov_00e2_1374()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Of("dice"))
        {
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            byte got = FightRules.Dice(rng.Next, (byte)k.GetProperty("count").GetInt32(), (byte)k.GetProperty("sides").GetInt32());
            var res = k.GetProperty("result");
            if (got != res.GetProperty("value").GetInt32() || rng.Seed != res.GetProperty("seedAfter").GetUInt32())
                fails.Add($"case {n}: {got} ({res})");
            n++;
        }
        Done(fails, n, 90);
    }

    /// <summary>PoD tpov_00bb:09de(mode) for modes 0, 1, 4, 5 with the row builder :0502 and the heading pass: the ids
    /// DS:83BF, counts DS:8332 and the node list DS:832E (headings by level, rows pending or not).</summary>
    [OracleFact]
    public void Lists_match_tpov_00bb_09de()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Of("list"))
        {
            var c = Load(k.GetProperty("creatures")[0]);
            int mode = k.GetProperty("mode").GetInt32();
            var rows = PodSpellLists.Build(mode, c, Table.Value, id => FightSpells.PodCanCast(Table.Value[id].CastClass, c, false, false));
            var res = k.GetProperty("result");
            var ids = res.GetProperty("ids").EnumerateArray().Select(x => x.GetInt32()).TakeWhile(x => x != 0).ToList();
            var counts = res.GetProperty("counts").EnumerateArray().Select(x => x.GetInt32()).Take(ids.Count).ToList();
            var nodes = new List<string>();
            foreach (var r in rows)
            {
                if (r.HeadingLevel is { } h)
                    nodes.Add($"h{h}");
                nodes.Add(r.Pending ? "r1" : "r0");
            }
            var want = res.GetProperty("nodes").EnumerateArray().Select(x => x[0].GetString() + x[1].GetInt32()).ToList();
            bool okWant = res.GetProperty("ok").GetInt32() != 0;
            if (!ids.SequenceEqual(rows.Select(r => r.Spell)) || !counts.SequenceEqual(rows.Select(r => r.Count)) ||
                !nodes.SequenceEqual(want) || okWant != rows.Count > 0)
                fails.Add($"case {n} mode {mode}: ids [{string.Join(",", rows.Select(r => r.Spell))}] want [{string.Join(",", ids)}]; " +
                          $"nodes {string.Join(" ", nodes)} want {string.Join(" ", want)}");
            n++;
        }
        Done(fails, n, 200);
    }
}
