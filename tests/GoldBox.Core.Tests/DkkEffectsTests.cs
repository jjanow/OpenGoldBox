using System.Text;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dkk;
using GoldBox.Core.Ecl.Profiles;
using Xunit.Abstractions;

namespace GoldBox.Core.Tests;

/// <summary>
/// DKoK's effect handlers, level drain, terrain check and ability recount against the program
/// (tools/scripts/dkk_effects_oracle.py; docs/re/dkk-effects.md). Core runs the same input with its Random fed the program's
/// draws in order; what the program's trapped calls were given must be what Core does. The handlers that cast, pick or use a
/// cone (67, 68 as the drain; 78, 81, 85, 90, 100, 104) are left out of the table run.
/// </summary>
public sealed partial class DkkEffectsTests(ITestOutputHelper output)
{
    private const int Dos = 0xD8;
    private static readonly string? File_ = Find("effects.json");
    private static readonly Lazy<List<JsonElement>> Trials = new(() =>
        [.. JsonDocument.Parse(File.ReadAllText(File_!)).RootElement.GetProperty("trials").EnumerateArray()]);
    private static readonly Lazy<byte[]> Ds = new(() => DkkProgram.Open(DkkData.Open())!.Program.Ds.ToArray());
    private static readonly Lazy<FightKit?> Kit = new(() => DkkFight.Kit(DkkData.Open()));

    private static string? Find(string name)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "dkk", "program-v1.10", name);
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
                Skip = "needs the private fixture dkk/program-v1.10/effects.json";
            else if (!DkkData.Present)
                Skip = DkkData.SkipReason;
        }
    }

    private sealed class Near(int squares = 3) : IFightGeometry
    {
        public int DirectionToward(EclCharacter from, EclCharacter to) => 0;
        public int Distance(EclCharacter a, EclCharacter b) => squares;
    }

    private static EclCharacter Creature(string hex)
    {
        var r = new byte[436];
        Convert.FromHexString(hex).CopyTo(r, 0);
        return new EclCharacter(r, r.Length, CreatureLayout.Dkk);
    }

    private static EclCharacter[] Creatures(JsonElement t) => [.. t.GetProperty("recs").EnumerateArray().Select(r => Creature(r.GetString()!))];

    private static List<JsonElement[]> Calls(JsonElement t) =>
        [.. t.GetProperty("calls").EnumerateArray().Select(x => x.EnumerateArray().ToArray())];

    private static string Name(JsonElement[] call) => call[0].GetString()!;

    /// <summary>An engine on the trial's draws: each die the program rolled, each save it was answered (19 saved, 0 failed).</summary>
    private static EffectHandlers Engine(List<JsonElement[]> calls, out Queue<int> draws, bool inCombat = true, EclMemory? memory = null)
    {
        var q = draws = new Queue<int>();
        foreach (var call in calls)
            if (Name(call) == "dice")
                foreach (var d in call[3].EnumerateArray())
                    q.Enqueue(d.GetInt32() - 1);
            else if (Name(call) == "save")
                q.Enqueue(call[^1].GetInt32() == 1 ? 19 : 0);
        return new EffectHandlers(_ => q.Count > 0 ? (ushort)q.Dequeue() : throw new InvalidOperationException("a draw the program did not make"))
        {
            Cotab = true, Cok = true, Dkk = true, InCombat = inCombat, Geometry = new Near(), Session = memory,
            SpellTable = Kit.Value!.Spells, DkkFaithfulBytes = true, CokFaithfulConResidue = 0xEE, CokFaithfulLevelDivide = true, CokFaithfulStenchOnCarrier = true,
            DkkFeeblemindAsProgram = true, MirrorAsProgram = true,
        };
    }

    private static string? Records(EclCharacter[] recs, byte[][] before, JsonElement back, Func<int, bool> skip)
    {
        int i = 0;
        foreach (var row in back.EnumerateArray())
        {
            byte[] want = (byte[])before[i].Clone();
            foreach (var p in row.EnumerateArray())
                want[p[0].GetInt32()] = (byte)p[1].GetInt32();
            for (int k = 0; k < want.Length; k++)
                if (want[k] != recs[i].Record[k] && !skip(k))
                    return $"rec {i} +0x{k:X} {recs[i].Record[k]:X2} want {want[k]:X2} (was {before[i][k]:X2})";
            i++;
        }
        return null;
    }

    // ---- the handler table ----

    private static readonly int[] Modelled = [0, 1, 2, 3, 4, 6, 7, 0x0A, 0x0B, 0x0C, 0x0E, 0x0F, 0x10, 0x11, 0x16, 0x17];

    /// <summary>The cell DS:BE6A + <paramref name="i"/> in Core; set to <paramref name="v"/> when given.</summary>
    private static int Cell(EffectHandlers fx, FightState f, int i, byte? v = null)
    {
        byte Use(byte now, Action<byte> set)
        {
            if (v is { } n)
                set(n);
            return now;
        }
        return i switch
        {
            0 => Use(fx.Cells.SaveRoll, n => fx.Cells.SaveRoll = n),
            1 => Use(fx.Cells.PendingEffect, n => fx.Cells.PendingEffect = n),
            2 => Use(checked((byte)f.PendingDamage), n => f.PendingDamage = n),
            3 => Use(f.DamageFlags, n => f.DamageFlags = n),
            4 or 5 => Use(f.RateX2, n => f.RateX2 = n),
            6 => Use(fx.Cells.Spell, n => fx.Cells.Spell = n),
            7 => Use(f.DamageDice, n => f.DamageDice = n),
            0x0A => Use(f.TargetBlocked, n => f.TargetBlocked = n),
            0x0B => Use(fx.Cells.Lock, n => fx.Cells.Lock = n),
            0x0C => Use(fx.Cells.MultiTarget, n => fx.Cells.MultiTarget = n),
            0x0E => Use((byte)f.AttackRoll, n => f.AttackRoll = unchecked((sbyte)n)),
            0x0F => Use(f.HitsMade[1], n => f.HitsMade[1] = n),
            0x10 => Use(f.HitsMade[2], n => f.HitsMade[2] = n),
            0x11 => Use(f.Morale, n => f.Morale = n),
            0x16 => Use(fx.Cells.SaveType, n => fx.Cells.SaveType = n),
            0x17 => Use(fx.Cells.SaveSucceeded, n => fx.Cells.SaveSucceeded = n),
            _ => -1,
        };
    }

    private static string? Handler(JsonElement t)
    {
        if (t.TryGetProperty("error", out var err))
            return "the program stopped: " + err.GetString();
        int id = t.GetProperty("id").GetInt32();
        var recs = Creatures(t);
        var (c, cur, other) = (recs[0], recs[1], recs[2]);
        var calls = Calls(t);
        var fx = Engine(calls, out var draws, t.GetProperty("fight").GetInt32() == 5);
        fx.CurrentCharacter = () => cur;
        fx.List = () => recs;
        fx.CokAround = _ => recs;
        var f = new FightState();
        fx.PodUseFightState(f);
        f.Current = cur;
        f.RoundCounter = (byte)t.GetProperty("round").GetInt32();
        var rec = f.Record(c);
        rec.Other = other;
        byte[] combat = Convert.FromHexString(t.GetProperty("combat").GetString()!), cells = Convert.FromHexString(t.GetProperty("cells").GetString()!);
        for (int k = 0; k < CombatRecord.Size; k++)
            if (k is < 0x0A or > 0x0D)
                rec[k] = combat[k];
        foreach (int i in Modelled)
            Cell(fx, f, i, cells[i]);
        if (id == 54) // the program asks DS:9AA5 (never set here: 0) for "saved"; Core asks the save's own cell
            fx.Cells.SaveSucceeded = 0;
        byte[] node = Convert.FromHexString(t.GetProperty("node").GetString()!);
        int lines = 0, recalcs = 0;
        fx.Event += (_, ev) => lines += ev is EffectEvent.StatusDone or EffectEvent.PanelRedrawn ? 0 : 1;
        fx.Recalculate = _ => recalcs++;
        var traced = new List<(string Name, EclCharacter? C, object[] A)>();
        fx.CokD4Trace = (n, who, a) => traced.Add((n, who, a));
        fx.CokD4DamageTraced = fx.CokS2Traced = fx.CokHammerAsProgram = fx.NestedHandlersObservedOnly = true;
        fx.CanRevive = _ => false;
        var before = recs.Select(r => r.Record.ToArray()).ToArray();
        fx.CallHandler((byte)id, c, node, t.GetProperty("removed").GetInt32() == 1);

        if (fx.Diagnostics.FirstOrDefault() is { } diag)
            return id is 71 or 77 or 107 && diag.Contains("a host without that part") ? null : "diagnostic: " + diag; // on a map: CoK's tests
        if (draws.Count > 0)
            return $"{draws.Count} draws left";
        bool saved = calls.Any(x => Name(x) == "save"), added = calls.Any(x => Name(x) == "addmsg"), rolled = calls.Any(x => Name(x) == "dice");
        bool status = calls.Any(x => Name(x) == "status");
        byte[] want = Convert.FromHexString(t.GetProperty("outcells").GetString()!);
        for (int i = 0; i < want.Length; i++)
        {
            if (id == 54 && i == 0x17 || saved && i is 0 or 0x16 or 0x17 || added && i == 1 || rolled && i == 7 || i is 8 or 9 or 0x0D or 0x12 or 0x13 or 0x14 or 0x15 && want[i] == cells[i])
                continue; // cells the trapped calls set themselves: the save, the effect, the dice count
            if (i is >= 0x12 and <= 0x15)
            {
                if (!ReferenceEquals(fx.Cells.Other, other))
                    return "DS:BE7C other";
                continue;
            }
            if (Cell(fx, f, i) is var got && got != want[i])
                return $"DS:{0xBE6A + i:X4} {got} want {want[i]} (was {cells[i]})";
        }
        // a status (trapped) sets +0xC7, +0xC8 and the hit points itself
        if (Records(recs, before, t.GetProperty("out"), k => status && k is 0xC7 or 0xC8 or 0xD6 || k >= Dos) is { } bad)
            return bad;
        byte[] wantCombat = Convert.FromHexString(t.GetProperty("outcombat").GetString()!);
        bool ends = calls.Any(x => Name(x) == "end"); // the trapped end of the actions writes the record itself
        for (int k = 0; k < CombatRecord.Size; k++)
            if (k is < 0x0A or > 0x0D && wantCombat[k] != rec[k] && !ends)
                return $"combat +0x{k:X} {rec[k]:X2} want {wantCombat[k]:X2}";
        if (!Convert.FromHexString(t.GetProperty("outnode").GetString()!).SequenceEqual(node))
            return "node " + Convert.ToHexString(node);

        // effects added (with a message or not), the statuses, the lines, the recalculations, the handlers run in turn
        for (int w = 0; w < 3; w++)
        {
            var adds = calls.Where(x => Name(x) == "add" && x[1].GetInt32() == w)
                .Select(x => (x[2].GetInt32(), x[3].GetInt32(), x[4].GetInt32(), x[5].GetInt32())).ToList();
            if (id == 72 || EffectHandlers.DkkHandlers[id].Kind == DkkEffectKind.Own)
                adds.AddRange(calls.Where(x => Name(x) == "addmsg" && x[1].GetInt32() == w && (x[6].GetInt32() & x[7].GetInt32()) == 0)
                    .Select(x => (x[2].GetInt32(), x[3].GetInt32(), x[4].GetInt32(), x[5].GetInt32())));
            var mine = recs[w].Effects.Select(e => ((int)e[0], e[1] | e[2] << 8, (int)e[3], (int)e[4])).ToList();
            if (!mine.SequenceEqual(adds))
                return $"rec {w} effects {string.Join(" ", mine)} want {string.Join(" ", adds)}";
            if (calls.FirstOrDefault(x => Name(x) == "status" && x[1].GetInt32() == w) is { } s && before[w][0xC7] is not (6 or 7 or 8)
                && recs[w][CreatureField.Status] != s[2].GetInt32())
                return $"rec {w} status {recs[w][CreatureField.Status]} want {s[2]}";
        }
        string Kinds(IEnumerable<string> n) => string.Join(",", n.Where(x => x is "damage" or "drop" or "drop2" or "heal"));
        if (Kinds(calls.Select(Name)) is var p && Kinds(traced.Select(x => x.Name)) is var q && p != q)
            return $"calls {q} want {p}";
        var hurt = traced.Where(x => x.Name == "damage").Select(x => (Array.IndexOf(recs, x.C), (int)x.A[0], (bool)x.A[2])).ToList();
        var hurtWant = calls.Where(x => Name(x) == "damage").Select(x => (x[1].GetInt32(), x[2].GetInt32(), x[4].GetInt32() != 0)).ToList();
        if (!hurt.SequenceEqual(hurtWant))
            return $"damage {string.Join(" ", hurt)} want {string.Join(" ", hurtWant)}";
        if (recalcs != calls.Count(x => Name(x) == "recalc"))
            return $"recalcs {recalcs}";
        int wantLines = calls.Count(x => Name(x) is "line" or "message" or "status" or "healed" or "07ba")
            + (id == 72 || EffectHandlers.DkkHandlers[id].Kind == DkkEffectKind.Own ? calls.Count(x => Name(x) == "addmsg") : 0);
        if (lines != wantLines)
            return $"lines {lines} want {wantLines}";
        // the texts of DKoK's own handlers, by their data segment offsets
        if (EffectHandlers.DkkHandlers[id].Kind == DkkEffectKind.Own && id is not (21 or 87 or 101)) // 21's first line is an event; 87, 101 copy the text
            foreach (var (key, at) in traced.Where(x => x.Name is "line").Select(x => (string)x.A[0])
                         .Zip(calls.Where(x => Name(x) == "line").Select(x => x[2].GetInt32())))
                if (DkkTextCatalog.Segment[key] != at)
                    return $"text {key} want DS:{at:X4}";
        return null;
    }

    [OracleFact]
    public void Handlers_match_the_program()
    {
        var bad = new SortedDictionary<int, (int Count, string First)>();
        var ran = new HashSet<int>();
        foreach (var t in Trials.Value.Where(t => t.GetProperty("kind").GetString() == "handlers"))
        {
            int id = t.GetProperty("id").GetInt32();
            ran.Add(id);
            string? why;
            try
            {
                why = Handler(t);
            }
            catch (Exception ex)
            {
                why = ex.GetType().Name + ": " + ex.Message;
            }
            if (why is not null)
                bad[id] = bad.TryGetValue(id, out var b) ? (b.Count + 1, b.First) : (1, why);
        }
        var sb = new StringBuilder();
        foreach (var (id, (n, why)) in bad)
            sb.AppendLine($"{id} {EffectHandlers.DkkHandlers[id]}: {n} trials, first {why}");
        output.WriteLine(sb.ToString());
        // Core differs on purpose (docs/re/original-bugs.md): 7 the bonus without a weapon (a stack byte in the program; with a
        // weapon: the "gaps" trials). 54 (the wrong cell) and 79 (the stench on its own carrier) are run the program's way.
        bad.Remove(7);
        Assert.True(bad.Count == 0, sb.ToString());
        Assert.Equal(113, ran.Count);
    }

    // ---- the level drain ----

    private static string? Drain(JsonElement t, bool faithful, byte through = 0)
    {
        var all = Creatures(t);
        var c = all[^1];
        var before = c.Record.ToArray();
        var memory = new EclMemory(profile: EclProfiles.Dkk110);
        for (int robe = 1; robe < 8; robe++)
            memory.Write((ushort)(CokExploreRolls.MoonPhaseBase + robe), (ushort)t.GetProperty("moon").GetInt32());
        var calls = Calls(t);
        var fx = Engine(calls, out var draws, memory: memory);
        var f = new FightState();
        fx.PodUseFightState(f);
        int classes = 0;
        string? end = null;
        if (faithful)
            fx.DkkClassRecalc = _ => classes++;
        fx.DkkTraining = new CokTraining(Ds.Value, new CokRecalc(Ds.Value, KrynnTables.Dkk)) { Faithful = true };
        fx.CokD4Trace = (n, _, a) => end = n == "status" ? $"{a[0]} {DkkTextCatalog.Segment[(string)a[1]]}" : end;
        DkkRecord.SetCaster(c.Record, true); // the oracle gave the member one; its records leave the pointers out
        DkkRecord.SetCaster(before, true);
        if (through == 0)
            fx.DkkDrain(c, t.GetProperty("levels").GetInt32());
        else
        {
            f.Record(all[0]).Other = c;
            fx.CallHandler(through, all[0], null, false);
        }
        if (draws.Count > 0)
            return $"{draws.Count} draws left";
        if (classes == 1 && calls.Count(x => Name(x) == "class") == 2 && c.HpMax >= 0 && !Enumerable.Range(0, 8).Any(i => (sbyte)c[CreatureField.Levels + i] > 0))
            return end == $"8 {DkkTextCatalog.Segment[DkkEffectTexts.DrainDies]}" ? null : "end " + end; // no level left for the second: the program drains one below 0
        if (classes != calls.Count(x => Name(x) == "class"))
            return $"{classes} class recalculations";
        string? wantEnd = calls.Where(x => Name(x) == "status").Select(x => $"{x[2]} {x[3]}").FirstOrDefault();
        if (end != wantEnd)
            return $"end {end} want {wantEnd}";
        var back = JsonSerializer.SerializeToElement(new[] { t.GetProperty("out")[all.Length - 1] });
        return Records([c], [before], back, k => end is not null && k is 0xC7 or 0xC8 or 0xD6);
    }

    [OracleFact]
    public void The_level_drain_matches_the_program() => AllMatch("drain", 200, t => Drain(t, true));

    // ---- the clouds' terrain ----

    private sealed class TerrainCalls(EclCharacter c, bool sticks, Queue<int> saves, List<string> log) : ICotabTerrainCalls
    {
        public bool Save(EclCharacter who, int type, int modifier)
        {
            bool saved = saves.Dequeue() == 1;
            log.Add($"save {type} {(byte)modifier} {(saved ? 1 : 0)}");
            return saved;
        }

        public void AddWithMessage(EclCharacter who, byte id, ushort minutes, byte param, bool onRemove, byte negates, bool saved,
            EffectEvent message, string text)
        {
            log.Add($"addmsg {id} {minutes} {param} {(onRemove ? 1 : 0)} {negates} {(saved ? 1 : 0)}");
            if (sticks)
                EffectHandlers.AddEffect(c, id, minutes, param, onRemove);
        }

        public void Handler(byte id, EclCharacter who, byte[]? node) => log.Add($"handler {id}");
        public void Poisoned(EclCharacter who) => log.Add("line");
        public void AddEffect(EclCharacter who, byte id, ushort minutes, byte param, bool onRemove) =>
            log.Add($"add {id} {minutes} {param} {(onRemove ? 1 : 0)}");
        public void Dies(EclCharacter who, byte status) => log.Add($"status {status}");
    }

    private static string? Terrain(JsonElement t)
    {
        var c = Creatures(t)[0];
        foreach (var id in t.GetProperty("have").EnumerateArray())
            EffectHandlers.AddEffect(c, id.GetByte(), 1, 0, false);
        var calls = Calls(t);
        var fx = Engine([.. calls.Where(x => Name(x) == "dice")], out var draws);
        var f = new FightState();
        fx.PodUseFightState(f);
        f.Record(c)[CombatRecord.SpellCast] = (byte)t.GetProperty("spell").GetInt32();
        var log = new List<string>();
        fx.CotabTerrainCalls = new TerrainCalls(c, t.GetProperty("sticks").GetInt32() != 0,
            new Queue<int>(calls.Where(x => Name(x) == "save").Select(x => x[^1].GetInt32())), log);
        fx.CokD4Trace = (n, _, _) => log.Add(n);
        if (c[CreatureField.InPlay] != 0)
            fx.TerrainDkk(c, t.GetProperty("moved").GetInt32() != 0, t.GetProperty("stinking").GetInt32() != 0, t.GetProperty("deadly").GetInt32() != 0);
        var want = calls.Where(x => Name(x) is not ("dice" or "forget")).Select(x => Name(x) switch
        {
            "save" => $"save {x[2]} {x[3]} {x[4]}",
            "addmsg" => $"addmsg {x[2]} {x[3]} {x[4]} {x[5]} {x[6]} {x[7]}",
            "add" => $"add {x[2]} {x[3]} {x[4]} {x[5]}",
            "handler" => $"handler {x[2]}",
            "status" => $"status {x[2]}",
            _ => Name(x),
        });
        return log.SequenceEqual(want) && draws.Count == 0 ? null : $"{string.Join("; ", log)} want {string.Join("; ", want)}";
    }

    [OracleFact]
    public void The_clouds_terrain_matches_the_program() => AllMatch("terrain", 200, Terrain);

    // ---- the ability recount ----

    [OracleFact]
    public void The_ability_recount_matches_the_program() => AllMatch("ability", 120, t =>
    {
        var c = Creatures(t)[0];
        var before = c.Record.ToArray();
        CokAbilities.Recalculate(t.GetProperty("ability").GetInt32(), c, CokAbilities.ClassLevels(Ds.Value, KrynnTables.Dkk), asProgram: true);
        return Records([c], [before], t.GetProperty("out"), _ => false);
    });

    private void AllMatch(string kind, int count, Func<JsonElement, string?> run)
    {
        int n = 0;
        var bad = new List<string>();
        foreach (var t in Trials.Value.Where(t => t.GetProperty("kind").GetString() == kind))
        {
            if (run(t) is { } why)
                bad.Add($"trial {n}: {why}");
            n++;
        }
        output.WriteLine(string.Join("\n", bad.Take(20)));
        Assert.True(bad.Count == 0, $"{bad.Count} of {n}: " + string.Join("\n", bad.Take(8)));
        Assert.Equal(count, n);
    }
}
