using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// Every effect handler of Curse's table DS:6FC4 (docs/re/cotab-spells.md §10) against the program: the private
/// fixture <c>cotab/handlers-oracle.json</c> (<c>tools/scripts/cotab_handler_oracle.py</c>) runs each handler through
/// <c>tpov_00e3:00c7</c>(id, creature, record, removed) on three made-up creatures on an open combat map, the current
/// character, the carrier and another, each combat record's other creature set. Core's
/// <see cref="EffectHandlers.CallHandler"/> must leave the same cells, combat records, creatures, effects, items and
/// RandSeed.
/// </summary>
public partial class CotabSpellProgramTests
{
    private static readonly string? HandlerFile = CotabData.Fixtures is { } d ? Path.Combine(d, "handlers-oracle.json") : null;

    public sealed class HandlerOracleFactAttribute : FactAttribute
    {
        public HandlerOracleFactAttribute()
        {
            if (HandlerFile is null || !File.Exists(HandlerFile))
                Skip = "needs the private fixture cotab/handlers-oracle.json";
            else if (CotabData.Dir is null)
                Skip = "needs GOLDBOX_COTAB_DIR";
        }
    }

    private static readonly Lazy<List<JsonElement>> HandlerCases = new(() =>
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(HandlerFile!));
        return doc.RootElement.GetProperty("cases").EnumerateArray().Select(e => e.Clone()).ToList();
    });

    /// <summary>The ids not compared: 0x36, whose original bug (DS:5D0B for DS:6FC2) Core fixes
    /// (<see cref="CotabEffectHandlerTests"/> Save_class_elements; docs/re/original-bugs.md); 0x93, an item handler
    /// (CotabEffectHandlerTests).</summary>
    private static readonly HashSet<int> HandlersNotPorted = [0x36, 0x93];

    /// <summary>Cases whose result is the program's undefined data, not compared: an item handler (0x93) given an effect
    /// record reads +0x3D past its 9 bytes; a hold (0x8B, 0x90) whose param names a combat slot past the case's
    /// creatures reads a stale entry of DS:6D4F; Constitution's save bonus (0x61) for a Constitution outside 4..20 reads
    /// stack residue (the s50 fix, docs/re/original-bugs.md).</summary>
    private static bool Undefined(JsonElement k, int id)
    {
        var who = k.GetProperty("creatures")[k.GetProperty("who").GetInt32()];
        var rec = Convert.FromHexString(who.GetProperty("record").GetString()!);
        int node = k.GetProperty("node").GetInt32();
        if (id is 0x8B or 0x90 && node >= 0)
        {
            byte slot = Convert.FromHexString(who.GetProperty("effects")[node].GetString()!)[3];
            return slot == 0 || slot > k.GetProperty("places").GetArrayLength();
        }
        return id == 0x61 && rec[0x19] is < 4 or > 20;
    }

    /// <summary>Replays one handler case; its differences go to <paramref name="fails"/>. With
    /// <paramref name="asProgram"/> false the s111 fixes are on and nothing is compared (the run is returned).</summary>
    private static Run ReplayHandler(JsonElement k, int n, List<string> fails, bool asProgram = true)
    {
        var map = new CombatMap(Kit.Value.Tables);
        var r = Build(k, _ => map);
        Array.Fill(map.Arena.Bytes, (byte)23, CombatArena.HeaderSize, 1250);
        var places = k.GetProperty("places").EnumerateArray().ToList();
        for (int i = 0; i < places.Count; i++)
        {
            map.SetSlotCreature(i + 1, r.All[i]);
            map.SetSlotPosition(i + 1, places[i][0].GetInt32(), places[i][1].GetInt32());
            map.SetSlotSize(i + 1, places[i][2].GetInt32());
        }
        map.SlotCount = places.Count + 1;
        map.Rebuild();
        r.Effects.Geometry = map;
        map.State = r.Fight.State;
        if (r.InFight) // Curse's map removal tpov_0121:0e6f leaves the combat record alone outside a fight
            r.Effects.LeaveMap = c => map.Remove(c, shown: true);
        r.Effects.CotabMirrorAsProgram = true;
        r.Effects.CotabElectricityAsProgram = true;
        r.Spells.CotabAsProgram = asProgram; // the paralysing gaze's pick (the s111 fix) off as the program
        var others = k.GetProperty("others").EnumerateArray().Select(x => x.GetInt32()).ToList();
        var combats = k.GetProperty("combats").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)).ToList();
        for (int i = 0; i < r.All.Count; i++)
        {
            var rec = r.Fight.Record(r.All[i]);
            combats[i].AsSpan(0, CombatRecord.Size).CopyTo(rec.Bytes);
            rec.Other = r.All[others[i]];
        }
        var cells = k.GetProperty("cells");
        byte Cell(int a) => (byte)cells.GetProperty(a.ToString()).GetInt32();
        var fx = r.Effects;
        var f = r.Fight.State;
        fx.Cells.SaveRoll = Cell(0x6FAC);
        fx.Cells.PendingEffect = Cell(0x6FAD);
        f.PendingDamage = Cell(0x6FAE);
        f.DamageFlags = Cell(0x6FAF);
        f.RateX2 = Cell(0x6FB0);
        fx.Cells.Spell = Cell(0x6FB1);
        f.CalculatingMovement = Cell(0x6FB4) != 0;
        f.TargetBlocked = Cell(0x6FB5);
        fx.Cells.Lock = Cell(0x6FB6);
        fx.Cells.MultiTarget = Cell(0x6FB7);
        f.AttackRoll = (sbyte)Cell(0x6FB9);
        fx.Cells.SaveSucceeded = Cell(0x6FC2);
        f.DamageDice = Cell(0x6FB2);
        f.HitsMade[1] = Cell(0x6FBA);
        f.HitsMade[2] = Cell(0x6FBB);
        fx.Cells.SaveType = Cell(0x6FC1);
        byte id = (byte)k.GetProperty("id").GetInt32();
        var who = r.All[k.GetProperty("who").GetInt32()];
        int node = k.GetProperty("node").GetInt32();
        bool removed = k.GetProperty("removed").GetInt32() != 0;
        var before = (byte[])who.Record.Clone();
        fx.CallHandler(id, who, node >= 0 ? who.Effects[node] : null, removed);
        if (!asProgram)
            return r;

        string what = $"case {n} handler 0x{id:X2}";
        var res = r.Result;
        if (res.TryGetProperty("divideError", out _))
        {
            // the program stops with a divide error (0x8D, docs/re/original-bugs.md): Core's fix, the signed quotient
            short v = (short)((sbyte)before[0x10C] + (sbyte)before[0x114] * EclMemory.CotabSecondClassActive(who) - 1);
            if (id != 0x8D || !removed || v >= 0 || who.Record[0x191] != (byte)(v / 5 + 1))
                fails.Add($"{what}: divide error case, +0x191 {who.Record[0x191]} (sum {v})");
            return r;
        }
        var want = res.GetProperty("cells");
        var got = new Dictionary<int, byte>
        {
            [0x6FAC] = fx.Cells.SaveRoll, [0x6FAD] = fx.Cells.PendingEffect, [0x6FAE] = f.PendingDamage,
            [0x6FAF] = f.DamageFlags, [0x6FB0] = f.RateX2, [0x6FB1] = fx.Cells.Spell,
            [0x6FB4] = (byte)(f.CalculatingMovement ? 1 : 0), [0x6FB5] = f.TargetBlocked, [0x6FB6] = fx.Cells.Lock,
            [0x6FB7] = fx.Cells.MultiTarget, [0x6FB9] = (byte)f.AttackRoll, [0x6FC2] = fx.Cells.SaveSucceeded,
            [0x6FB2] = f.DamageDice, [0x6FBA] = f.HitsMade[1], [0x6FBB] = f.HitsMade[2], [0x6FC1] = fx.Cells.SaveType,
        };
        foreach (var (a, v) in got)
            if (v != want.GetProperty(a.ToString()).GetInt32())
                fails.Add($"{what}: DS:{a:X4} {v} vs {want.GetProperty(a.ToString()).GetInt32()}");
        int wantOther = res.GetProperty("other").GetInt32();
        if (wantOther != -1 && (fx.Cells.Other is null ? -2 : r.All.IndexOf(fx.Cells.Other)) is var go && go != wantOther
            && !(wantOther == -2 && go == -1))
            fails.Add($"{what}: DS:6FBD other {go} vs {wantOther}");
        bool endsActions = res.GetProperty("log").EnumerateArray().Any(e => e[0].GetString() == "actionsEnd");
        var wantC = res.GetProperty("combats").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)).ToList();
        var wantO = res.GetProperty("combatOthers").EnumerateArray().Select(x => x.GetInt32()).ToList();
        // the facing tpov_0121:0b3f is trapped by the oracle (logged with its direction): a cast's caster (0x57's
        // casts, the current character) faces the logged direction
        var faces = res.GetProperty("log").EnumerateArray().Where(e => e[0].GetString() == "face").ToList();
        if (faces.Count > 0)
            wantC[k.GetProperty("current").GetInt32()][CombatRecord.Facing] = (byte)faces[^1][3].GetInt32();
        for (int i = 0; i < r.All.Count; i++)
        {
            var rec = r.Fight.Record(r.All[i]);
            // the actions end tpov_00ed:27e4 is trapped by the oracle (logged, nothing changed): Core's
            // FightRules.EndActions changes are not compared there
            var a = (byte[])rec.Bytes.Clone();
            var b = wantC[i].AsSpan(0, CombatRecord.Size).ToArray();
            for (int j = 0x0A; j < 0x0E; j++)
                a[j] = b[j] = 0;
            if (!endsActions && Convert.ToHexString(a) != Convert.ToHexString(b))
                fails.Add($"{what}: combat {i} {Convert.ToHexString(a)} vs {Convert.ToHexString(b)}");
            int o = rec.Other is null ? -2 : r.All.IndexOf(rec.Other);
            if (o != wantO[i])
                fails.Add($"{what}: combat {i} other {o} vs {wantO[i]}");
        }
        Compare(fails, what, r);
        return r;
    }

    /// <summary>The paralysing gaze 0x7E fix (decided s111, docs/re/original-bugs.md): the program picks with spell
    /// 0x24, not offensive, so its aim takes the gazer and the gaze never lands (every oracle case); fixed, it picks
    /// with spell 0x41 as the stoning gaze does, so it finds an enemy and the hold 0x34 can land.</summary>
    [HandlerOracleFact]
    public void Paralysing_gaze_finds_a_target_with_the_fix()
    {
        int cases = 0, aimed = 0, held = 0, n = 0;
        foreach (var k in HandlerCases.Value)
        {
            n++;
            if (k.GetProperty("id").GetInt32() != 0x7E || k.GetProperty("result").TryGetProperty("nilRead", out _)
                || k.GetProperty("result").TryGetProperty("undefined", out _))
                continue;
            cases++;
            var r = ReplayHandler(k, n, [], asProgram: false);
            var who = r.All[k.GetProperty("who").GetInt32()];
            if (r.Effects.Cells.Other is { } o && !ReferenceEquals(o, who))
            {
                aimed++;
                if (EffectHandlers.FindEffect(o, 0x34) is not null)
                    held++;
            }
        }
        Assert.True(cases > 0, "no 0x7E case");
        Assert.True(aimed > 0, $"the gaze aimed at no one in {cases} cases");
        Assert.True(held > 0, $"the gaze held no one in {aimed} aimed cases");
    }

    [HandlerOracleFact]
    public void Every_handler_of_DS_6FC4_matches_the_program()
    {
        var fails = new List<string>();
        var perId = new SortedDictionary<int, int>();
        int n = 0, nil = 0, divide = 0;
        foreach (var k in HandlerCases.Value)
        {
            int id = k.GetProperty("id").GetInt32();
            perId[id] = perId.GetValueOrDefault(id) + 1;
            if (k.GetProperty("result").TryGetProperty("divideError", out _))
                divide++;
            else if (k.GetProperty("result").TryGetProperty("nilRead", out _) || k.GetProperty("result").TryGetProperty("undefined", out _))
            {
                nil++; // the handler read through a nil record or creature (low memory): not compared
                n++;
                continue;
            }
            if (!HandlersNotPorted.Contains(id) && !Undefined(k, id))
            {
                try
                {
                    ReplayHandler(k, n, fails);
                }
                catch (Exception x)
                {
                    fails.Add($"case {n} handler 0x{id:X2}: {x.GetType().Name} {x.StackTrace?.Split('\n')[0].Trim()}");
                }
            }
            n++;
        }
        var byId = fails.Select(x => x.Split(' ')[3]).GroupBy(x => x).Select(g => $"{g.Key}:{g.Count()}");
        Assert.True(fails.Count == 0, $"handlers (fails): {string.Join(" ", byId)}\n" + string.Join("\n", fails.Take(200)));
        Assert.True(perId.Count >= 130, $"{perId.Count} ids");
        Assert.True(nil * 5 < n, $"{nil} of {n} cases read through nil");
        Assert.True(divide > 0, "no divide-error case of 0x8D");
        Done(fails, n, 1500);
    }

    /// <summary>The handler 0x54 fix (decided s108, docs/re/original-bugs.md): electricity heals the 1d8 the handler
    /// rolls, at most max HP; the program adds a flat 8 to the byte (no cap, wrapping past 255).</summary>
    [OracleFact]
    public void Electricity_heals_its_1d8_up_to_max_hp_with_the_fix()
    {
        foreach (bool asProgram in new[] { true, false })
            foreach (var (hp, max) in new (byte, byte)[] { (10, 100), (95, 100), (250, 255) })
            {
                var r = Build(Of("lowroutine").First());
                var c = r.Current;
                c[FightRules.Hp] = hp;
                c[FightRules.HpMax] = max;
                r.Fight.State.DamageFlags = 4;
                r.Effects.CotabElectricityAsProgram = asProgram;
                var twin = new TurboPascalRandom(r.Rng.Seed);
                byte roll = FightRules.Dice(x => (ushort)twin.Next(x), 1, 8);
                r.Effects.CallHandler(0x54, c, null, false);
                byte want = asProgram ? (byte)(hp + 8) : (byte)Math.Min(hp + roll, max);
                Assert.Equal(want, c[FightRules.Hp]);
            }
    }
}
