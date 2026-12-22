using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cok;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's camp Scribe <c>tpov_009a:132b</c>, its finish while resting <c>tpov_00af:0b71</c> and the effect timeout
/// <c>tpov_00af:0171</c> against the program (<c>tools/scripts/cok_campmagic_oracle.py</c>, lane s227 K): the records,
/// the items, the order of the lists, questions, lines and removals.
/// </summary>
public class CokCampMagicProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "campmagic.json");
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
                Skip = "needs the private fixture cok/program-v1.2/campmagic.json";
            else if (!CokData.Present)
                Skip = CokData.SkipReason;
        }
    }

    private static IEnumerable<JsonElement> Trials(string kind)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        return doc.RootElement.GetProperty("trials").EnumerateArray().Where(t => t.GetProperty("kind").GetString() == kind)
            .Select(t => t.Clone()).ToList();
    }

    private static CampSpells Spells() =>
        new(CokFight.Kit(CokData.Open())!.Spells, CokSpellLists.IsScroll) { Cok = true };

    private static EclCharacter Reader(JsonElement t)
    {
        var c = new EclCharacter(Convert.FromHexString(t.GetProperty("recs")[0].GetString()!), CreatureLayout.Cok.RecordSize, CreatureLayout.Cok);
        c.Items.AddRange(t.GetProperty("items").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)));
        return c;
    }

    /// <summary>The record and the items the program left; its list pointers (effects, items, the next record) are no field.</summary>
    private static string? Differs(JsonElement t, EclCharacter c)
    {
        var after = Convert.FromHexString(t.GetProperty("recordAfter").GetString()!);
        for (int i = 0; i < after.Length; i++)
            if (i is not (>= 0xE3 and < 0xE7 or >= 0x143 and < 0x17B or >= 0x17F and < 0x187) && after[i] != c.Record[i])
                return $"record +0x{i:X}: program {after[i]:X2}, ours {c.Record[i]:X2}";
        string want = string.Join(" ", t.GetProperty("itemsAfter").EnumerateArray().Select(x => x.GetString()));
        string have = string.Join(" ", c.Items.Select(x => Convert.ToHexString(x).ToLowerInvariant()));
        return want == have ? null : $"items: program {want}\nours {have}";
    }

    [OracleFact]
    public void Scribe_matches_tpov_009a_132b()
    {
        var spells = Spells();
        var fails = new List<string>();
        var seen = new Dictionary<CampSpells.ScribeResult, int>();
        int n = 0;
        foreach (var t in Trials("scribe"))
        {
            n++;
            var c = Reader(t);
            var log = new Queue<JsonElement>(t.GetProperty("log").EnumerateArray());
            JsonElement? Next(string what)
            {
                if (log.TryPeek(out var e) && e[0].GetString() == what)
                    return log.Dequeue();
                fails.Add($"{n}: wanted {what}, the program has {(log.Count > 0 ? log.Peek().ToString() : "the end")}");
                log.Clear();
                return null;
            }
            void Line(string what, string text)
            {
                if (Next(what) is { } e && e[1].GetString() != text)
                    fails.Add($"{n}: {what} {e[1]} vs {text}");
            }
            // what our builder lists for the mode is what the program's builder lists (CokSpellListProgramTests)
            (bool Any, int Pick)? List(int mode)
            {
                if (Next("list") is not { } e)
                    return null;
                if (e[1].GetInt32() != mode)
                    fails.Add($"{n}: list {e[1]} vs {mode}");
                return (e[3].GetInt32() != 0, e[4].GetInt32());
            }
            bool No() => Next("question") is { } q && q[2].GetString() == "N";
            bool done = false, shown = false;
            if (List(6) is { Any: true })
            {
                if (No())
                    spells.ResetScribe(c);
                else
                    done = true;
            }
            while (!done && log.Count > 0)
            {
                if (List(3) is not { } l)
                    break;
                shown |= l.Any;
                if (l.Pick == 0)
                {
                    if (!l.Any)
                        Line("panel", "has no copyable scrolls");
                    break;
                }
                var r = spells.MarkScribe(c, l.Pick);
                seen[r] = seen.GetValueOrDefault(r) + 1;
                if (r == CampSpells.ScribeResult.AlreadyKnown)
                    Line("row", "You already know that spell");
                else if (r == CampSpells.ScribeResult.NoSlot)
                    Line("row", "You can not scribe that spell.");
                else if (r == CampSpells.ScribeResult.AlreadyScribing)
                {
                    const string already = "You are already scibing that spell"; // the program's spelling
                    Line("row", already); // one line per pending byte with the spell
                    while (log.TryPeek(out var e) && e[0].GetString() == "row" && e[1].GetString() == already)
                        log.Dequeue();
                }
            }
            if (shown && List(6) is { Any: true } && No())
                spells.ResetScribe(c);
            if (log.TryPeek(out var last) && last[0].GetString() == "redraw")
                log.Dequeue();
            if (log.Count > 0)
                fails.Add($"{n}: left {log.Peek()}");
            if (Differs(t, c) is { } d)
                fails.Add($"{n}: {d}");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differ of {n}:\n" + string.Join("\n", fails.Take(8)));
        Assert.True(n >= 200 && seen.Count >= 4, $"{n} trials, results " + string.Join(", ", seen));
    }

    [OracleFact]
    public void The_scribing_finish_matches_tpov_00af_0b71()
    {
        var spells = Spells();
        var fails = new List<string>();
        int n = 0, learnt = 0, used = 0;
        foreach (var t in Trials("finish"))
        {
            n++;
            var c = Reader(t);
            int count = c.Items.Count;
            var got = new List<int>();
            bool done = t.GetProperty("done").GetInt32() != 0;
            int level = spells.FinishScribe(c, ref done, (_, sp) => got.Add(sp), asProgram: true);
            var want = t.GetProperty("log").EnumerateArray().Select(x => x[1].GetInt32()).ToList();
            learnt += got.Count;
            used += c.Items.Count < count ? 1 : 0;
            string have = $"level {level & 0xFF} done {(done ? 1 : 0)} spells {string.Join(",", got)}";
            string exp = $"level {t.GetProperty("al").GetInt32()} done {t.GetProperty("doneAfter").GetInt32()} spells {string.Join(",", want)}";
            if (have != exp)
                fails.Add($"{n}: program {exp}, ours {have}");
            if (Differs(t, c) is { } d)
                fails.Add($"{n}: {d}");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differ of {n}:\n" + string.Join("\n", fails.Take(8)));
        Assert.True(n >= 200 && learnt > 50 && used > 15, $"{n} trials, {learnt} learnt, {used} scrolls used up");
    }

    [OracleFact]
    public void The_effect_timeout_matches_tpov_00af_0171()
    {
        var fails = new List<string>();
        int n = 0, removed = 0;
        foreach (var t in Trials("timeout"))
        {
            n++;
            var memory = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty() };
            var party = memory.Party.Members;
            foreach (var fx in t.GetProperty("effects").EnumerateArray())
            {
                var c = new EclCharacter(new byte[CreatureLayout.Cok.RecordSize], CreatureLayout.Cok.RecordSize, CreatureLayout.Cok);
                foreach (var e in fx.EnumerateArray())
                    c.Effects.Add([e[0].GetByte(), (byte)e[1].GetInt32(), (byte)(e[1].GetInt32() >> 8), 0, 0, 0, 0, 0, 0]);
                party.Add(c);
            }
            memory.Write(memory.Profile.Cells.PartySize, (ushort)party.Count);
            var flags = t.GetProperty("flags").EnumerateArray().Select(x => x.GetByte()).ToArray();
            var log = new List<string>();
            CampTime.TimeOutEffects(memory, flags, t.GetProperty("camping").GetInt32() != 0, t.GetProperty("count").GetInt32(),
                t.GetProperty("unit").GetInt32(), (c, e) =>
                {
                    log.Add($"{party.IndexOf(c)}:{c.Effects.IndexOf(e)}:{e[0]}");
                    c.Effects.Remove(e);
                });
            removed += log.Count;
            string have = string.Join(" ", log) + " | " + string.Join(";", party.Select(c => string.Join(",", c.Effects.Select(e => $"{e[0]}={e[1] | e[2] << 8}"))))
                + " | " + string.Join(",", flags);
            string want = string.Join(" ", t.GetProperty("log").EnumerateArray().Select(x => $"{x[1]}:{x[2]}:{x[3]}")) + " | "
                + string.Join(";", t.GetProperty("effectsAfter").EnumerateArray().Select(c => string.Join(",", c.EnumerateArray().Select(e => $"{e[0]}={e[1]}"))))
                + " | " + string.Join(",", t.GetProperty("flagsAfter").EnumerateArray().Select(x => x.GetInt32()));
            if (have != want)
                fails.Add($"{n}: program {want}\n  ours {have}");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differ of {n}:\n" + string.Join("\n", fails.Take(6)));
        Assert.True(n >= 200 && removed > 300, $"{n} trials, {removed} removals");
    }
}
