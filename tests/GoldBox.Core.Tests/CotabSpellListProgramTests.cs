using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's spell lists <c>tpov_00c2:0a74</c>(mode) (docs/re/cotab-spells.md §4) against the program: the private
/// fixture <c>cotab/spelllists-oracle.json</c> (<c>tools/scripts/cotab_spelllist_oracle.py</c>) holds made-up
/// characters run under emulation through every mode (0 in Memory, 1 in Grimoire, 4 to Choose, 5 to Memorize; the
/// scroll modes 2 on Scroll, 3 on Scrolls, 6 to Scribe). Core (<see cref="CotabSpellLists"/>, <see cref="CampSpells"/>
/// with its Curse hook) must give the same rows in the same order: each heading's level, each row's id, pending star
/// and count, and the scrolls' hidden bytes after.
/// </summary>
public class CotabSpellListProgramTests
{
    private static readonly string? File_ = CotabData.Fixtures is { } d ? Path.Combine(d, "spelllists-oracle.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture cotab/spelllists-oracle.json";
            else if (CotabData.Dir is null)
                Skip = "needs GOLDBOX_COTAB_DIR";
        }
    }

    private static readonly Lazy<FightKit> Kit = new(() => PorFight.Kit(new CotabGameDirectory(CotabData.Dir!))!);

    private static EclCharacter Load(JsonElement c)
    {
        var x = new EclCharacter(Convert.FromHexString(c.GetProperty("record").GetString()!), 0x1A6, CreatureLayout.Cotab);
        foreach (var e in c.GetProperty("effects").EnumerateArray())
        {
            var r = new byte[EclCharacter.EffectRecordSize];
            Convert.FromHexString(e.GetString()!).CopyTo(r, 0);
            x.Effects.Add(r);
        }
        foreach (var it in c.GetProperty("items").EnumerateArray())
            x.Items.Add(Convert.FromHexString(it.GetString()!));
        return x;
    }

    /// <summary>The program's nodes as "H{level}" (flag +0x29 = 1; "1st Level" → 1, an empty one → 0) and
    /// "{*}{id}x{count}" rows, the ids from DS:4BB4 in row order.</summary>
    private static string Program(JsonElement res)
    {
        var ids = res.GetProperty("ids").EnumerateArray().Select(x => x.GetInt32()).ToList();
        var parts = new List<string>();
        int row = 0;
        foreach (var n in res.GetProperty("nodes").EnumerateArray())
        {
            string text = n[0].GetString()!;
            if (n[1].GetInt32() != 0)
            {
                parts.Add("H" + (text.Length > 0 && char.IsDigit(text[0]) ? text[0] - '0' : 0));
                continue;
            }
            int count = 1;
            if (text.EndsWith(')'))
                count = int.Parse(text[(text.LastIndexOf('(') + 1)..^1]);
            parts.Add((text.StartsWith(" *") ? "*" : "") + ids[row++] + "x" + count);
        }
        return string.Join(" ", parts);
    }

    private static string Core(List<CampSpellRow> rows) => string.Join(" ", rows.SelectMany(r =>
        (r.HeadingLevel is { } l ? ["H" + l] : Array.Empty<string>())
            .Append((r.Pending ? "*" : "") + r.Spell + "x" + r.Count)));

    [OracleFact]
    public void Lists_match_tpov_00c2_0a74()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var table = Kit.Value.Spells;
        var fails = new List<string>();
        var perMode = new Dictionary<int, int>();
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            int mode = k.GetProperty("mode").GetInt32();
            bool inFight = k.GetProperty("fight").GetInt32() != 0;
            var c = Load(k.GetProperty("creatures")[0]);
            var classes = k.GetProperty("classes").EnumerateObject().ToDictionary(p => int.Parse(p.Name), p => p.Value.GetInt32());
            int Slot(byte[] it) => classes.GetValueOrDefault(it[0x2E]);
            var spells = new CampSpells(table, it => Slot(it) is > 10 and < 14)
            {
                CotabCastable = (ch, id) => FightSpells.CotabCanCast(table[id & 0x7F].CastClass, ch, inFight),
            };
            var rows = mode switch
            {
                2 => c.Items.Count > 0 ? CampSpells.ScrollList(table, c, c.Items[0], Slot(c.Items[0]), cotab: true) : [],
                3 or 6 => spells.List(c, (CampSpells.ListKind)mode, Slot),
                _ => CotabSpellLists.Build(mode, c, table, id => FightSpells.CotabCanCast(table[id & 0x7F].CastClass, c, inFight)),
            };
            var res = k.GetProperty("result");
            string got = Core(rows), want = Program(res);
            if (got != want)
                fails.Add($"case {n} mode {mode}: {got} | program {want}");
            if ((rows.Count > 0 ? 1 : 0) != res.GetProperty("ok").GetInt32())
                fails.Add($"case {n} mode {mode}: ok {rows.Count > 0}");
            var after = res.GetProperty("items").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)).ToList();
            for (int i = 0; i < after.Count && i < c.Items.Count; i++)
                if (after[i][0x35] != c.Items[i][0x35])
                    fails.Add($"case {n} mode {mode}: item {i} hidden {c.Items[i][0x35]} vs {after[i][0x35]}");
            perMode[mode] = perMode.GetValueOrDefault(mode) + 1;
            n++;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(20)));
        Assert.True(perMode.Count == 7 && perMode.Values.All(v => v >= 60), "cases per mode: " + string.Join(", ", perMode));
    }
}
