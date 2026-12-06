using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's memorise routines (docs/re/cotab-spells.md §5) against the program: the private fixture
/// <c>cotab/memorize-oracle.json</c> (<c>tools/scripts/cotab_memorize_oracle.py</c>) holds made-up characters run under
/// emulation through <c>tpov_009d:0032</c> (preparation minutes, +0x72), <c>:018b</c> (pending slots cleared),
/// <c>:028e</c> (slots left per class and level, a word) and <c>:086f</c> (the 84-slot sort). Core's
/// <see cref="CampSpells"/> on a Curse record must give the same answers and bytes.
/// </summary>
public class CotabMemorizeProgramTests
{
    private static readonly string? File_ = CotabData.Fixtures is { } d ? Path.Combine(d, "memorize-oracle.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture cotab/memorize-oracle.json";
            else if (CotabData.Dir is null)
                Skip = "needs GOLDBOX_COTAB_DIR";
        }
    }

    private static readonly Lazy<FightKit> Kit = new(() => PorFight.Kit(new CotabGameDirectory(CotabData.Dir!))!);

    private static EclCharacter Load(JsonElement c)
    {
        var x = new EclCharacter(Convert.FromHexString(c.GetProperty("record").GetString()!), 0x1A6, CreatureLayout.Cotab);
        foreach (var it in c.GetProperty("items").EnumerateArray())
            x.Items.Add(Convert.FromHexString(it.GetString()!));
        return x;
    }

    /// <summary>
    /// The slots' layout (s125, cotab-character-format.md "The memorised slots"): one flat list of 84 bytes from 0x1E.
    /// The codec's sort is the program's <c>:086f</c> on every sort case, and its read (memorised = bytes 1..0x7F,
    /// pending = bytes above 0x7F, in slot order) written back gives the program's sorted bytes again as a multiset
    /// with the empty slots first, on every record the oracle's routines left.
    /// </summary>
    [OracleFact]
    public void The_codec_sorts_and_reads_the_84_slots_as_the_program_leaves_them()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        int sorts = 0, records = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            if (!k.GetProperty("result").TryGetProperty("record", out var after))
                continue;
            byte[] want = Convert.FromHexString(after.GetString()!).AsSpan(0x1E, 84).ToArray();
            if (k.GetProperty("kind").GetString() == "sort")
            {
                byte[] got = Convert.FromHexString(k.GetProperty("creatures")[0].GetProperty("record").GetString()!)
                    .AsSpan(0x1E, 84).ToArray();
                GoldBox.Characters.CotabCharacterCodec.SortSlots(got);
                Assert.Equal(want, got);
                sorts++;
            }
            // the codec's view of the slots and its write of that view
            var memorised = want.Where(b => b is > 0 and < 0x80).ToList();
            var pending = want.Where(b => b >= 0x80).ToList();
            byte[] written = new byte[84];
            memorised.Concat(pending).ToArray().CopyTo(written, 0);
            GoldBox.Characters.CotabCharacterCodec.SortSlots(written);
            Assert.Equal(want.Order(), written.Order());
            int filled = want.Count(b => (b & 0x7F) != 0);             // a pending id 0 (0x80) sorts with the empty slots
            Assert.All(written.Take(84 - filled), b => Assert.Equal(0, b & 0x7F));
            for (int i = 84 - filled + 1; i < 84; i++)
                Assert.True((written[i - 1] & 0x7F) <= (written[i] & 0x7F));
            records++;
        }
        Assert.Equal(60, sorts);
        Assert.True(records >= 60);
    }

    [OracleFact]
    public void Memorise_routines_match_tpov_009d()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var table = Kit.Value.Spells;
        var pairs = doc.RootElement.GetProperty("pairs").EnumerateArray().Select(p => (Cls: p[0].GetInt32(), Lvl: p[1].GetInt32())).ToList();
        var fails = new List<string>();
        var perKind = new Dictionary<string, int>();
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string kind = k.GetProperty("kind").GetString()!;
            if (kind is not ("prep" or "reset" or "count" or "sort"))
                continue; // the s116 screen kinds: Memorize_and_scribe_screens_match_tpov_009d
            var c = Load(k.GetProperty("creatures")[0]);
            var classes = k.GetProperty("classes").EnumerateObject().ToDictionary(p => int.Parse(p.Name), p => p.Value.GetInt32());
            var spells = new CampSpells(table, it => classes.GetValueOrDefault(it[0x2E]) is > 10 and < 14);
            var res = k.GetProperty("result");
            switch (kind)
            {
                case "prep":
                    int m = spells.PrepMinutes(c);
                    if (m != res.GetProperty("minutes").GetInt32())
                        fails.Add($"case {n} prep: {m} vs {res.GetProperty("minutes").GetInt32()}");
                    break;
                case "reset":
                    CampSpells.ResetMemorise(c);
                    break;
                case "count":
                    var want = res.GetProperty("counts").EnumerateArray().Select(x => x.GetInt32()).ToList();
                    for (int i = 0; i < pairs.Count; i++)
                    {
                        int got = spells.SlotsLeftWord(c, pairs[i].Lvl, pairs[i].Cls) & 0xFFFF;
                        if (got != want[i])
                            fails.Add($"case {n} count class {pairs[i].Cls} level {pairs[i].Lvl}: {got} vs {want[i]}");
                    }
                    break;
                case "sort":
                    CampSpells.Sort(c);
                    break;
            }
            var after = Convert.FromHexString(res.GetProperty("record").GetString()!);
            for (int i = 0; i < after.Length; i++)
                if (!Pointer(i) && after[i] != c.Record[i])
                {
                    fails.Add($"case {n} {kind}: record +0x{i:X} {c.Record[i]} vs {after[i]}");
                    break;
                }
            perKind[kind] = perKind.GetValueOrDefault(kind) + 1;
            n++;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(20)));
        Assert.True(perKind.Count == 4 && perKind.Values.All(v => v >= 60), "cases per kind: " + string.Join(", ", perKind));
    }

    /// <summary>
    /// s116: the slot box <c>tpov_009d:05d4</c> (its answer and <c>:028e</c>'s words), Memorize <c>:0955</c> and Scribe
    /// <c>:0bab</c> whole (the program's sequence of lists, questions and messages replayed through Core's marks and
    /// resets, as <c>CampScreens.Memorise</c> / <c>Scribe</c> run them), and the rest's finishes <c>tpov_00b6:0960</c> /
    /// <c>:0a22</c> (<see cref="CampSpells.FinishMemorise"/> / <see cref="CampSpells.FinishScribe"/>).
    /// </summary>
    /// <summary>
    /// The refusal check <c>tpov_009d:03a0</c>(activity) of Cast, Memorize and Scribe (s117) against
    /// <see cref="CampSpells.Check"/> on Curse's memory: the area word [DS:4FB2]+0x1CA (VM $4BE5) refuses Cast alone,
    /// status 1 or in play 0 every activity; the refusal is one <c>tpov_00ed:1788</c> line (colour 10, mode 1).
    /// </summary>
    [OracleFact]
    public void Refusal_check_matches_tpov_009d_03a0()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        var seen = new Dictionary<CampRefusal, int>();
        int n = -1;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            if (k.GetProperty("kind").GetString() != "check")
                continue;
            var c = Load(k.GetProperty("creatures")[0]);
            var memory = new EclMemory(profile: GoldBox.Core.Ecl.Profiles.EclProfiles.Cotab13);
            memory.Write(CampSpells.CotabAntiMagicCell, (ushort)k.GetProperty("area").GetInt32());
            int activity = k.GetProperty("activity").GetInt32();
            var r = CampSpells.Check((CampActivity)activity, c, memory);
            var res = k.GetProperty("result");
            var log = res.GetProperty("log").EnumerateArray().ToList();
            string? text = log.Count > 0 ? log[0][1].GetString() : null;
            var want = res.GetProperty("al").GetInt32() != 0 ? CampRefusal.None
                : text!.StartsWith("cannot", StringComparison.Ordinal) ? CampRefusal.NoMagicHere : CampRefusal.NoCondition;
            if (r != want || log.Count != (want == CampRefusal.None ? 0 : 1))
                fails.Add($"case {n}: activity {activity} {r} vs {want} ({text})");
            if (log.Count > 0 && (log[0][2].GetInt32() != 10 || log[0][3].GetInt32() != 1))
                fails.Add($"case {n}: line arguments {log[0]}");
            string word = activity switch { 1 => "cast any spells", 2 => "memorize spells", 3 => "scribe any scrolls", _ => "" };
            if (want == CampRefusal.NoCondition && text != "is in no condition to " + word)
                fails.Add($"case {n}: text '{text}'");
            seen[want] = seen.GetValueOrDefault(want) + 1;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(20)));
        Assert.True(seen.Count == 3 && seen.Values.Sum() >= 120, "results seen: " + string.Join(", ", seen));
    }

    [OracleFact]
    public void Memorize_and_scribe_screens_match_tpov_009d()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var table = Kit.Value.Spells;
        var fails = new List<string>();
        var perKind = new Dictionary<string, int>();
        var seen = new Dictionary<string, int>();
        int n = -1;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            string kind = k.GetProperty("kind").GetString()!;
            if (kind is "prep" or "reset" or "count" or "sort" or "check")
                continue;
            string at = $"case {n} {kind}";
            var c = Load(k.GetProperty("creatures")[0]);
            var classes = k.GetProperty("classes").EnumerateObject().ToDictionary(p => int.Parse(p.Name), p => p.Value.GetInt32());
            var spells = new CampSpells(table, it => classes.GetValueOrDefault(it[0x2E]) is > 10 and < 14);
            var res = k.GetProperty("result");
            var log = res.TryGetProperty("log", out var lg) ? lg.EnumerateArray().ToList() : [];
            int p = 0;
            JsonElement? Next(string what)
            {
                if (p < log.Count && log[p][0].GetString() == what)
                    return log[p++];
                fails.Add($"{at}: wanted {what} at log {p}, have {(p < log.Count ? log[p].ToString() : "the end")}");
                p = log.Count;
                return null;
            }
            void Text(string what, string text)
            {
                if (Next(what) is { } e && e[1].GetString() != text)
                    fails.Add($"{at}: {what} '{e[1].GetString()}' vs '{text}'");
            }
            bool No() => Next("question") is { } q && q[2].GetString() == "N";
            (int Kind, bool NonEmpty, int Pick)? List()
            {
                if (Next("list") is not { } e)
                    return null;
                return (e[1].GetInt32(), e[3].GetInt32() != 0, e[4].GetInt32());
            }
            switch (kind)
            {
                case "slotbox":
                {
                    bool any = CampSpells.HasSlots(c);
                    if (any != (res.GetProperty("al").GetInt32() != 0))
                        fails.Add($"{at}: any {any}");
                    var want = res.GetProperty("counts").EnumerateArray().Select(x => x.GetInt32()).ToList();
                    for (int i = 0; i < 15; i++)
                        if ((spells.SlotsLeftWord(c, i % 5 + 1, i / 5) & 0xFFFF) != want[i])
                            fails.Add($"{at}: count {i}");
                    break;
                }
                case "memorize":
                {
                    // :0955: the pending list (kind 5) and its question; then while not done the slot box (its panel
                    // line, or the refusal and done), the book (kind 1: 0 done, else the marking); at the end, when
                    // the book was shown, the pending list and the question again; the redraw when a list was drawn.
                    bool done = false;
                    if (List() is { NonEmpty: true })
                    {
                        if (No())
                            CampSpells.ResetMemorise(c);
                        else
                            done = true;
                    }
                    bool shown = false;
                    while (!done && p < log.Count)
                    {
                        if (!CampSpells.HasSlots(c))
                        {
                            Text("panel", "cannot memorize any spells");
                            break;
                        }
                        Text("panel", "can memorize:");
                        if (List() is not { } l)
                            break;
                        shown = true;
                        if (l.Pick == 0)
                            break;
                        spells.MarkMemorise(c, l.Pick);
                    }
                    if (shown && List() is { NonEmpty: true } && No())
                        CampSpells.ResetMemorise(c);
                    if (p < log.Count && log[p][0].GetString() == "redraw")
                        p++;
                    break;
                }
                case "scribe":
                {
                    bool done = false;
                    if (List() is { NonEmpty: true })
                    {
                        if (No())
                            spells.ResetScribe(c);
                        else
                            done = true;
                    }
                    bool shown = false;
                    while (!done && p < log.Count)
                    {
                        if (List() is not { } l)
                            break;
                        if (l.Pick == 0)
                        {
                            if (!l.NonEmpty)
                                Text("panel", "has no copyable scrolls");
                            else
                                shown = true;
                            break;
                        }
                        shown = true;
                        var r = spells.MarkScribe(c, l.Pick);
                        seen[r.ToString()] = seen.GetValueOrDefault(r.ToString()) + 1;
                        switch (r)
                        {
                            case CampSpells.ScribeResult.AlreadyKnown: Text("row", "You already know that spell"); break;
                            case CampSpells.ScribeResult.NoSlot: Text("row", "You can not scribe that spell."); break;
                            case CampSpells.ScribeResult.AlreadyScribing:
                                // one line per matching pending byte on the item that holds it
                                Text("row", "You are already scibing that spell");
                                while (p < log.Count && log[p][0].GetString() == "row" && log[p][1].GetString() == "You are already scibing that spell")
                                    p++;
                                break;
                        }
                    }
                    if (shown && List() is { NonEmpty: true } && No())
                        spells.ResetScribe(c);
                    if (p < log.Count && log[p][0].GetString() == "redraw")
                        p++;
                    break;
                }
                case "finish":
                case "finishScribe":
                {
                    bool done = k.GetProperty("done").GetInt32() != 0;
                    int lvl = kind == "finish"
                        ? spells.FinishMemorise(c, ref done, (_, sp) => { Next("restDraw"); if (Next("message") is { } e && e[1].GetInt32() != sp) fails.Add($"{at}: spell {sp}"); })
                        : spells.FinishScribe(c, ref done, (_, sp) => { Next("restDraw"); if (Next("message") is { } e && e[1].GetInt32() != sp) fails.Add($"{at}: spell {sp}"); }, asProgram: true);
                    if ((lvl & 0xFF) != res.GetProperty("al").GetInt32())
                        fails.Add($"{at}: level {lvl} vs {res.GetProperty("al").GetInt32()}");
                    if ((done ? 1 : 0) != res.GetProperty("done").GetInt32())
                        fails.Add($"{at}: done {done}");
                    break;
                }
            }
            if (p < log.Count)
                fails.Add($"{at}: log left from {p}: {log[p]}");
            var after = Convert.FromHexString(res.GetProperty("record").GetString()!);
            for (int i = 0; i < after.Length; i++)
                if (!Pointer(i) && after[i] != c.Record[i])
                {
                    fails.Add($"{at}: record +0x{i:X} {c.Record[i]} vs {after[i]}");
                    break;
                }
            if (res.TryGetProperty("items", out var its))
            {
                var want = its.EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)).ToList();
                if (want.Count != c.Items.Count)
                    fails.Add($"{at}: items {c.Items.Count} vs {want.Count}");
                else
                    for (int j = 0; j < want.Count; j++)
                        if (!want[j].AsSpan(0, 0x2A).SequenceEqual(c.Items[j].AsSpan(0, 0x2A)) || !want[j].AsSpan(0x2E).SequenceEqual(c.Items[j].AsSpan(0x2E)))
                            fails.Add($"{at}: item {j}");
            }
            perKind[kind] = perKind.GetValueOrDefault(kind) + 1;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(20)));
        Assert.True(perKind.Count == 5 && perKind.Values.All(v => v >= 60), "cases per kind: " + string.Join(", ", perKind));
        Assert.True(seen.Count >= 3, "scribe results seen: " + string.Join(", ", seen));
    }

    /// <summary>original-bugs.md "Scribing finish after a used-up scroll": the fixed scan finds the next scroll's
    /// pending spell after a used-up scroll left the list; the program's stops there and answers 0.</summary>
    [Fact]
    public void Scribing_finish_goes_on_after_a_used_up_scroll()
    {
        var bytes = new byte[101 * 16];
        bytes[16 * 6 + 1] = 2; // spell 7: level 2 (entry 1 first)
        bytes[16 * 8 + 1] = 3; // spell 9: level 3
        var spells = new CampSpells(SpellTable.FromBytes(bytes, 101), _ => true);
        EclCharacter Make()
        {
            var c = new EclCharacter(null, 0x1A6, CreatureLayout.Cotab);
            var a = new byte[0x3F];
            a[0x3C] = 0x87;
            a[0x30] = 0xD2; // one spell: used up, the scroll goes
            var b = new byte[0x3F];
            b[0x3C] = 0x89;
            b[0x30] = 0xD2;
            c.Items.Add(a);
            c.Items.Add(b);
            return c;
        }
        var fixedRun = Make();
        bool done = false;
        Assert.Equal(3, spells.FinishScribe(fixedRun, ref done, (_, _) => { }));
        Assert.Single(fixedRun.Items);
        var program = Make();
        done = false;
        Assert.Equal(0, spells.FinishScribe(program, ref done, (_, _) => { }, asProgram: true));
    }

    /// <summary>The record's pointers (effects, items, combat, next) are the emulator's own.</summary>
    private static bool Pointer(int i) => i is >= 0xF2 and < 0xF6 or >= 0x14D and < 0x151 or >= 0x189 and < 0x191;
}
