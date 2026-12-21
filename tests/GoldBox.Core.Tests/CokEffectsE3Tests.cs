using System.Linq;
using System.Text;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cok;
using Xunit.Abstractions;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's effect handlers (table DS:6B94, <c>tpov_0065</c>) against the program: tools/scripts/cok_effects_e3_oracle.py
/// runs each handler's routine on random records, cells and nodes (20 trials per id) with the calls it makes trapped
/// and logged; Core runs <see cref="EffectHandlers.CallHandler"/> (the CoK dispatch) on the same input with its
/// Random fed the program's draws in order. The ids in <see cref="Checked"/> must match on every trial; the report
/// (test output) lists every id's first mismatch.
/// </summary>
public class CokEffectsE3Tests(ITestOutputHelper output)
{
    private static readonly string? File_ = CokOracleTests.Find("effects_e3.json");
    private static readonly Lazy<FightKit?> Kit = new(() => CokData.Present ? CokFight.Kit(CokData.Open()) : null);

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/effects_e3.json";
        }
    }

    /// <summary>Ids that match the program on every trial of the fixture.</summary>
    public static readonly int[] Checked =
    [
        1, 2, 3, 5, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 20, 21, 22, 23, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 39, 40,
        41, 42, 43, 44, 47, 49, 50, 51, 52, 53, 55, 56, 57, 58, 59, 61, 62, 63, 64, 65, 69, 89, 93, 95, 96, 97, 98, 99, 100, 101, 103,
        106, 112, 113,
    ];

    private sealed class Near(int distance) : IFightGeometry
    {
        public int DirectionToward(EclCharacter from, EclCharacter to) => 0;
        public int Distance(EclCharacter a, EclCharacter b) => distance;
    }

    // Cells DS:6B2E + i Core models (EffectCells / FightState), as get/set pairs.
    private static readonly int[] Modelled = [0, 1, 2, 3, 4, 5, 6, 9, 0x0A, 0x0B, 0x0D, 0x0E, 0x0F, 0x10, 0x15, 0x16];

    private static int GetCell(EffectHandlers fx, FightState f, int i) => i switch
    {
        0 => fx.Cells.SaveRoll, 1 => fx.Cells.PendingEffect, 2 => f.PendingDamage, 3 => f.DamageFlags,
        4 => f.RateX2, 5 => fx.Cells.Spell, 6 => f.DamageDice, 0x0A => fx.Cells.Lock, 0x0B => fx.Cells.MultiTarget,
        0x0D => (byte)f.AttackRoll, 0x0E => f.HitsMade[1], 0x0F => f.HitsMade[2], 9 => f.TargetBlocked, 0x10 => f.Morale, 0x15 => fx.Cells.SaveType, 0x16 => fx.Cells.SaveSucceeded,
        _ => -1,
    };

    private static void SetCell(EffectHandlers fx, FightState f, int i, byte v)
    {
        switch (i)
        {
            case 0: fx.Cells.SaveRoll = v; break;
            case 1: fx.Cells.PendingEffect = v; break;
            case 2: f.PendingDamage = v; break;
            case 3: f.DamageFlags = v; break;
            case 4: f.RateX2 = v; break;
            case 5: fx.Cells.Spell = v; break;
            case 6: f.DamageDice = v; break;
            case 0x0A: fx.Cells.Lock = v; break;
            case 0x0B: fx.Cells.MultiTarget = v; break;
            case 0x0D: f.AttackRoll = unchecked((sbyte)v); break;
            case 0x0E: f.HitsMade[1] = v; break;
            case 0x0F: f.HitsMade[2] = v; break;
            case 9: f.TargetBlocked = v; break;
            case 0x10: f.Morale = v; break;
            case 0x15: fx.Cells.SaveType = v; break;
            case 0x16: fx.Cells.SaveSucceeded = v; break;
        }
    }

    /// <summary>Runs every trial; returns id → first mismatch (null when all trials match).</summary>
    public static SortedDictionary<int, string?> Compare(string file)
    {
        var result = new SortedDictionary<int, string?>();
        var root = JsonDocument.Parse(File.ReadAllText(file)).RootElement;
        int n = 0;
        foreach (var t in root.GetProperty("trials").EnumerateArray())
        {
            int id = t.GetProperty("id").GetInt32();
            string? why;
            try
            {
                why = Trial(t);
            }
            catch (Exception ex)
            {
                why = "throws " + ex.GetType().Name + ": " + ex.Message;
            }
            if (!result.TryGetValue(id, out var prev) || prev is null)
                result[id] = why is null ? null : $"trial {n}: {why}";
            n++;
        }
        return result;
    }

    private static string? Trial(JsonElement t)
    {
        int id = t.GetProperty("id").GetInt32();
        var outObj = t.GetProperty("out");
        if (!outObj.TryGetProperty("recs", out var recsOut))
            return "program trial errored";
        int removed = t.GetProperty("removed").GetInt32();
        int fight = t.GetProperty("fight").GetInt32();
        var recs = t.GetProperty("recs").EnumerateArray()
            .Select(r => new EclCharacter(Convert.FromHexString(r.GetString()!), 0x199, CreatureLayout.Cok)).ToArray();
        var (c, cur, other) = (recs[0], recs[1], recs[2]);
        var calls = outObj.GetProperty("calls").EnumerateArray().Select(x => x.EnumerateArray().ToArray()).ToList();

        // The program's draws in order: each die (Random(sides) = draw − 1), each saving throw (19 saved, 0 failed).
        var draws = new Queue<int>();
        foreach (var call in calls)
        {
            string name = call[0].GetString()!;
            if (name == "dice")
                foreach (var d in call[3].EnumerateArray())
                    draws.Enqueue(d.GetInt32() - 1);
            else if (name == "save")
                draws.Enqueue(call[^1].GetInt32() == 1 ? 19 : 0);
        }
        int extra = 0;
        var fx = new EffectHandlers(sides =>
        {
            if (draws.Count > 0)
                return (ushort)draws.Dequeue();
            extra++;
            return 0;
        })
        {
            Cotab = true,
            Cok = true,
            InCombat = fight == 5,
            CurrentCharacter = () => cur,
            List = () => recs,
            Geometry = new Near(3),
            CokFaithfulConResidue = 0xEE,
            CokFaithfulLevelDivide = true,
        };
        var f = new FightState();
        fx.PodUseFightState(f);
        f.Current = cur;
        f.RoundCounter = (byte)t.GetProperty("round").GetInt32();
        var rec = f.Record(c);
        rec.Other = other;
        byte[] combat = Convert.FromHexString(t.GetProperty("combat").GetString()!);
        for (int k = 0; k < CombatRecord.Size; k++)
            if (k < 0x0A || k > 0x0D)
                rec[k] = combat[k];
        byte[] cells = Convert.FromHexString(t.GetProperty("cells").GetString()!);
        foreach (int i in Modelled)
            SetCell(fx, f, i, cells[i]);
        if (id == 63)
        {
            // Minor Globe reads the spell's level byte DS:31B4 + 16 × spell: the game's table (needs the game data);
            // a random spell cell past the table reads other program data (no spell in play has such an id): skipped.
            if (Kit.Value?.Spells is not { } table || cells[5] > table.Size)
                return null;
            fx.SpellTable = table;
        }
        byte[] node = Convert.FromHexString(t.GetProperty("node").GetString()!);
        int lines = 0, recalcs = 0;
        var events = new List<EffectEvent>();
        fx.Event += (_, ev) => { if (ev == EffectEvent.StatusDone) return; lines++; events.Add(ev); }; // StatusDone: the status routine's end, no line
        fx.Recalculate = _ => recalcs++;
        int revives = 0;
        fx.CanRevive = _ => { revives++; return false; }; // tpov_00db:22b7, trapped to answer 0
        // The calls the oracle traps that Core's handlers make for real elsewhere (lane S2, s222): damage, heal, add
        // with message, the item appended / dropped only traced; nested handlers only observed.
        var traced = new List<(string Name, object[] Args)>();
        fx.CokD4Trace = (name, _, a) => traced.Add((name, a));
        fx.CokD4DamageTraced = true;
        fx.CokS2Traced = true;
        fx.CokHammerAsProgram = true;
        fx.NestedHandlersObservedOnly = true;
        var nested = new List<byte>();
        int observed = 0;
        fx.HandlerObserver = (hid, _, _, _) => { if (observed++ > 0) nested.Add(hid); };

        var before = recs.Select(r => r.Record.ToArray()).ToArray();
        fx.CallHandler((byte)id, c, node, removed == 1);

        if (fx.Diagnostics.FirstOrDefault(d => !d.Contains("a CoK variant not ported")) is { } diag)
            return "diagnostic: " + diag;
        if (draws.Count > 0 || extra > 0)
            return $"draws: {draws.Count} left, {extra} extra";

        // Cells.
        byte[] expected = (byte[])cells.Clone();
        foreach (var p in outObj.GetProperty("ds").EnumerateArray())
        {
            int off = p[0].GetInt32(), v = p[1].GetInt32();
            if (off >= 0x6B2E && off < 0x6B2E + expected.Length)
                expected[off - 0x6B2E] = (byte)v;
            else if (off is 0x6B2C or 0x6B2D)
            {
                if (f.TeamCount[off - 0x6B2C] != v)
                    return $"DS:{off:X4} {f.TeamCount[off - 0x6B2C]} want {v}";
            }
            else if (off == 0x714B && v != f.RoundCounter)
                return $"DS:714B {v}";
            else if (off != 0x714B)
                return $"unmodelled DS:{off:X4} := {v}";
        }
        // The saving throw tpov_00db:113a is trapped; Core's sets the roll DS:6B2E and the result DS:6B44 itself.
        bool saved = calls.Any(x => x[0].GetString() == "save");
        for (int i = 0; i < expected.Length; i++)
        {
            if (saved && i is 0 or 0x16)
                continue;
            if (expected[i] == cells[i] && GetCell(fx, f, i) is var g && (g < 0 || g == cells[i]))
                continue;
            if (i is >= 0x11 and <= 0x14)
            {
                if (!ReferenceEquals(fx.Cells.Other, other))
                    return "DS:6B3F other";
                continue;
            }
            int got = GetCell(fx, f, i);
            if (got < 0)
                return $"unmodelled DS:{0x6B2E + i:X4} := {expected[i]}";
            if (got != expected[i])
                return $"DS:{0x6B2E + i:X4} {got} want {expected[i]}";
        }

        // Records (the trapped calls change nothing in them).
        bool status = calls.Any(x => x[0].GetString() == "status");
        var ro = recsOut.EnumerateArray().ToArray();
        for (int i = 0; i < 3; i++)
        {
            byte[] want = (byte[])before[i].Clone();
            foreach (var pair in ro[i].EnumerateArray())
                want[pair[0].GetInt32()] = (byte)pair[1].GetInt32();
            for (int k = 0; k < want.Length; k++)
            {
                if (k is >= 0x183 and <= 0x186)
                    continue;
                if (status && k is 0x188 or 0x189 or 0x197) // tpov_00db:00eb (trapped) sets these itself
                    continue;
                if (want[k] != recs[i].Record[k])
                    return $"rec {i} +0x{k:X} {recs[i].Record[k]:X2} want {want[k]:X2}";
            }
        }
        byte[] outCombat = Convert.FromHexString(outObj.GetProperty("combat").GetString()!);
        for (int k = 0; k < CombatRecord.Size; k++)
            if ((k < 0x0A || k > 0x0D) && outCombat[k] != rec[k])
                return $"combat +0x{k:X} {rec[k]:X2} want {outCombat[k]:X2}";

        // Effects added, removed; statuses; lines.
        var who = new[] { c, cur, other };
        var adds = calls.Where(x => x[0].GetString() == "add").ToList();
        for (int w = 0; w < 3; w++)
        {
            var mine = adds.Where(x => x[1].GetInt32() == w).ToList();
            if (who[w].Effects.Count != mine.Count)
                return $"rec {w} effects {who[w].Effects.Count} want {mine.Count} adds";
            for (int j = 0; j < mine.Count; j++)
            {
                var e = who[w].Effects[j];
                var a = mine[j];
                if (e[0] != a[2].GetInt32() || (e[1] | (e[2] << 8)) != a[3].GetInt32() || e[3] != a[4].GetInt32()
                    || e[4] != a[5].GetInt32())
                    return $"add {Convert.ToHexString(e.AsSpan(0, 5))} want {a[2]},{a[3]},{a[4]},{a[5]}";
            }
        }
        foreach (var s in calls.Where(x => x[0].GetString() == "status"))
        {
            int w = s[^1].GetInt32();
            if (w is >= 0 and < 3 && who[w].Record[0x188] != (byte)s[3].GetInt32())
                return $"status of rec {w}";
        }
        // Lane S2's traced calls: same count, ids and item bytes as the program's.
        string Names(IEnumerable<string> n) => string.Join(",", n);
        string[] tracedKinds = ["damage", "heal", "addmsg", "drop", "drop2"];
        var progTraced = calls.Where(x => tracedKinds.Contains(x[0].GetString())).Select(x => x[0].GetString()!).ToList();
        var coreTraced = traced.Where(x => tracedKinds.Contains(x.Name)).ToList();
        if (Names(progTraced) != Names(coreTraced.Select(x => x.Name)))
            return $"traced calls {Names(coreTraced.Select(x => x.Name))} want {Names(progTraced)}";
        var progAdds = calls.Where(x => x[0].GetString() == "addmsg").Select(x => x[8].GetInt32()).ToList();
        var coreAdds = coreTraced.Where(x => x.Name == "addmsg").Select(x => (int)x.Args[0]).ToList();
        if (!progAdds.SequenceEqual(coreAdds))
            return $"addmsg ids {string.Join(",", coreAdds)} want {string.Join(",", progAdds)}";
        var progItems = calls.Where(x => x[0].GetString() == "drop2").Select(x => x[1].GetString()!.ToUpperInvariant()).ToList();
        var coreItems = coreTraced.Where(x => x.Name == "drop2").Select(x => Convert.ToHexString((byte[])x.Args[0])).ToList();
        if (!progItems.SequenceEqual(coreItems))
            return $"appended item {string.Join(",", coreItems)} want {string.Join(",", progItems)}";
        var progHandlers = calls.Where(x => x[0].GetString() == "handler").Select(x => x[1].GetInt32()).ToList();
        if (!progHandlers.SequenceEqual(nested.Select(h => (int)h)))
            return $"nested handlers {string.Join(",", nested)} want {string.Join(",", progHandlers)}";
        string[] known = ["dice", "save", "add", "remove", "status", "line", "message", "clear", "recalc", "22b7", "distance", "find",
            "damage", "heal", "healed", "addmsg", "handler", "drop", "drop2", "free", "07ba"];
        foreach (var call in calls)
            if (!known.Contains(call[0].GetString()))
                return "unchecked call " + call[0].GetString();
        if (recalcs != calls.Count(x => x[0].GetString() == "recalc"))
            return $"recalcs {recalcs}";
        if (revives != calls.Count(x => x[0].GetString() == "22b7"))
            return $"revive checks {revives}";
        int wantLines = calls.Count(x => x[0].GetString() is "line" or "message" or "status" or "healed" or "07ba");
        if (lines != wantLines)
            return $"lines {lines} ({string.Join(",", events)}) want {wantLines}";
        return null;
    }

    [OracleFact]
    public void E3_handlers_match_the_program()
    {
        var r = Compare(File_!);
        var sb = new StringBuilder();
        foreach (var (id, why) in r)
            sb.AppendLine($"{id} {EffectHandlers.CokHandlers[id - 1].Kind}: {why ?? "ok"}");
        output.WriteLine(sb.ToString());
        if (Environment.GetEnvironmentVariable("E3_REPORT") is { } path)
            File.WriteAllText(path, sb.ToString());
        foreach (int id in Checked)
            Assert.True(r.TryGetValue(id, out var why) && why is null, $"id {id}: {why}");
        Assert.True(r.Count >= 60);
    }
}
