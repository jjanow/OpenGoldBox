using System.Linq;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Data.Cok;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>CoK's cone tpov_00ba:1903 and the breath handlers 4eea (id 84), 5227 (id 90), 50cf (id 85) and 4dc2 (id 78)
/// against the program on made-up combat maps (tools/scripts/cok_effects_d7_oracle.py; docs/re/cok-effects.md
/// section 2), and Fear tpov_00ba:44ed (id 84) on the same maps.</summary>
public class CokEffectsD7Tests
{
    private static readonly string? File_ = CokOracleTests.Find("effects_d7.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/effects_d7.json";
            else if (!CokData.Present)
                Skip = CokData.SkipReason;
        }
    }

    private static readonly Lazy<JsonElement> Root = new(() => JsonDocument.Parse(File.ReadAllText(File_!)).RootElement);
    private static readonly Lazy<FightKit> Kit = new(() => CokFight.Kit(CokData.Open())!);

    private static readonly Dictionary<string, string> Words = new()
    {
        [CokEffectTexts.BreathesPoison] = "breathes poison",
        [EffectTexts.CotabBreathesAcid] = "breathes acid",
        [EffectTexts.CotabBreathes] = "Breathes!",
        [CokEffectTexts.ThrowsFireball] = "throws a fireball",
        [CokEffectTexts.BreathesCold] = "breathes cold",
        [CokEffectTexts.BreathesFire] = "breathes Fire",
    };

    private static readonly Dictionary<string, byte> Ids = new() { ["4eea"] = 84, ["5227"] = 90, ["50cf"] = 85, ["4dc2"] = 78 };

    /// <summary>tpov_00ba:546e runs for ids 6, 83 and 104 (the case's node byte 0).</summary>
    private static byte IdOf(JsonElement t, string kind) =>
        kind == "546e" ? (byte)t.GetProperty("nid").GetInt32() : Ids[kind];

    private static int B(object o) => o is bool b ? (b ? 1 : 0) : Convert.ToInt32(o);

    private sealed class Setup
    {
        public required EclCharacter[] Recs;
        public required EffectHandlers Fx;
        public required FightSpells Spells;
        public required Fight Fight;
        public required (int X, int Y) Caster;
    }

    /// <summary>The case's arena, records and slots (record 0 the current creature in slot 1).</summary>
    private static Setup Lay(JsonElement t, Func<int, ushort> roll)
    {
        var recs = t.GetProperty("recs").EnumerateArray()
            .Select(r => new EclCharacter(Convert.FromHexString(r.GetString()!), 0x199, CreatureLayout.Cok)).ToArray();
        var map = new CombatMap(Kit.Value.Tables) { Cok = true };
        Convert.FromHexString(t.GetProperty("cells").GetString()!).CopyTo(map.Arena.Bytes, CombatArena.HeaderSize);
        var places = t.GetProperty("places").EnumerateArray().ToList();
        var memory = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty { CurrentIndex = 0 } };
        for (int i = 0; i < places.Count; i++)
        {
            memory.Party.Members.Add(recs[i]);
            map.SetSlotCreature(i + 1, recs[i]);
            map.SetSlotPosition(i + 1, places[i][0].GetInt32(), places[i][1].GetInt32());
            map.SetSlotSize(i + 1, places[i][2].GetInt32());
        }
        map.SlotCount = places.Count + 1;
        map.Rebuild();
        Func<ushort, ushort> rng = s => roll(s);
        var fx = new EffectHandlers(rng) { Cotab = true, Cok = true };
        var spells = new FightSpells(Kit.Value.Spells, fx, rng) { Cotab = true, Cok = true };
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), rng,
            new EndActionsController(), map, fx) { Program = FightProgram.Cotab, Cok = true };
        fight.Spells = spells;
        map.State = fight.State;
        fight.State.Current = recs[0];
        var aim = t.GetProperty("aim");
        spells.Aim = (aim[0].GetInt32(), aim[1].GetInt32());
        spells.CotabAsProgram = true; // the cone's sticky listing flag as the program's (Curse's original bug)
        return new Setup
        {
            Recs = recs, Fx = fx, Spells = spells, Fight = fight,
            Caster = (places[0][0].GetInt32(), places[0][1].GetInt32()),
        };
    }

    [OracleFact]
    public void Cone_1903_matches_the_program()
    {
        int n = 0, skipped = 0, residue = 0;
        var fails = new List<string>();
        foreach (var t in Root.Value.GetProperty("trials").EnumerateArray().Where(t => t.GetProperty("kind").GetString() == "cone"))
        {
            var k = Lay(t, _ => 0);
            // aimed at the caster's own square: the program walks its frame's bytes (machine residue, rule (b))
            if (k.Spells.Aim == k.Caster)
            {
                skipped++;
                continue;
            }
            k.Spells.BindFight(k.Fight);
            k.Spells.CokCone(t.GetProperty("length").GetInt32(), t.GetProperty("width").GetInt32(), k.Caster);
            string got = string.Join(",", k.Spells.Targets.Select(c => c is null ? -1 : Array.IndexOf(k.Recs, c)));
            string want = string.Join(",", t.GetProperty("out").GetProperty("listed").EnumerateArray().Select(e => e.GetInt32()));
            // width 2 / 3 with no creature on the main line: the program's side direction is a stack byte never set
            // (BP - 0x76; the emulator's fill 0xEE indexes the tables DS:0D94.. past their 8 entries), Core takes the
            // main line's direction (Curse's fix, FightSpells.CotabCone): machine residue, rule (b)
            if (got != want && k.Spells.Diagnostics.Any(d => d.Contains("stack residue")))
                residue++;
            else if (got != want)
                fails.Add($"trial {n} len {t.GetProperty("length")} width {t.GetProperty("width")} caster {k.Caster} aim {k.Spells.Aim}: {got} vs {want}");
            n++;
        }
        Assert.True(n >= 250 && residue <= 20, $"only {n} trials ({skipped} skipped, {residue} residue)");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(20)));
    }

    [OracleFact]
    public void Breath_handlers_match_the_program()
    {
        int n = 0, n546 = 0, residue = 0;
        var turns = new Dictionary<string, int>();
        var fails = new List<string>();
        foreach (var t in Root.Value.GetProperty("trials").EnumerateArray().Where(t => t.GetProperty("kind").GetString() is not ("cone" or "fear")))
        {
            string kind = t.GetProperty("kind").GetString()!;
            var outObj = t.GetProperty("out");
            var calls = outObj.GetProperty("calls").EnumerateArray().Select(x => x.EnumerateArray().ToArray()).ToList();
            var saves = new Queue<int>(calls.Where(x => x[0].GetString() == "save").Select(x => x[4].GetInt32()));
            var dice = new Queue<int>(calls.Where(x => x[0].GetString() == "dice").SelectMany(x => x[3].EnumerateArray().Select(d => d.GetInt32())));
            var k = Lay(t, sides => sides == 20
                ? (ushort)(saves.Count > 0 && saves.Dequeue() == 1 ? 19 : 0)
                : (ushort)(dice.Count > 0 ? dice.Dequeue() - 1 : 0));
            if (k.Spells.Aim == k.Caster && kind is "4eea" or "5227" or "546e")
                continue; // the cone's own-square residue (as above)
            k.Fx.Attach(k.Fight);
            k.Fight.State.RoundCounter = (byte)t.GetProperty("round").GetInt32();
            k.Fight.State.DamageFlags = 0x55;
            k.Fx.Cells.MultiTarget = 0;
            var pick = t.GetProperty("pick");
            var listed = pick[1].EnumerateArray().Select(e => (EclCharacter?)k.Recs[e.GetInt32()]).ToList();
            k.Fx.CokBreathPick = (s, _) =>
            {
                s.Targets.Clear();
                s.Targets.AddRange(listed);
                return pick[0].GetInt32() != 0;
            };
            k.Fx.CokD4DamageTraced = true;
            var got = new List<string>();
            k.Fx.CokD4Trace = (name, who, a) =>
            {
                int w = who is null ? -1 : Array.IndexOf(k.Recs, who);
                got.Add(name switch
                {
                    "save" => $"save {w} {B(a[0])} {B(a[1])} {B(a[2])}",
                    "damage" => $"damage {w} {B(a[0])} {B(a[1])} {B(a[2])}",
                    "line" => $"line {w} {Words[(string)a[0]]} {B(a[1])} {B(a[2])}",
                    "end" => $"end {w}",
                    "pick" => $"pick {B(a[0])} {B(a[1])}",
                    "hit" or "bolt" or "resolve" => $"{name} " + string.Join(' ', a.Select(B)),
                    "remove" => $"remove {w} {B(a[0])}",
                    _ => name,
                });
            };
            byte[] node = new byte[0x40];
            node[3] = (byte)t.GetProperty("count").GetInt32();
            if (kind == "546e")
                node[0] = IdOf(t, kind);

            const byte before = 0xEE;
            k.Fight.State.Record(k.Recs[0])[CombatRecord.Facing] = before;
            k.Fx.CallHandler(IdOf(t, kind), k.Recs[0], node, false);

            var want = calls.Select(x =>
            {
                var s = x.Select(e => e.ValueKind == JsonValueKind.String ? e.GetString() : e.ToString()).ToArray();
                return s[0] switch
                {
                    "dice" => null,
                    "remove" => string.Join(' ', s[..3]),
                    _ => string.Join(' ', s),
                };
            }).Where(s => s is not null).ToList();
            string res = $"count {node[3]} element {k.Fight.State.DamageFlags} multi {k.Fx.Cells.MultiTarget}";
            string wantRes = $"count {outObj.GetProperty("count")} element {outObj.GetProperty("element")} multi {outObj.GetProperty("multi")}";
            // the breather turned to the first target (tpov_0116:0ad8 stores the direction of tpov_00e6:34e9)
            var turn = outObj.GetProperty("turn");
            if (kind != "50cf" || listed.Count > 0) // the bolt with no target: the program turns to the list's stale first entry, rule (b)
            {
                res += $" facing {k.Fight.State.Record(k.Recs[0])[CombatRecord.Facing]}";
                wantRes += $" facing {(turn.ValueKind == JsonValueKind.Null ? before : turn[1].GetInt32())}";
                if (turn.ValueKind != JsonValueKind.Null)
                    turns[kind] = turns.GetValueOrDefault(kind) + 1;
            }
            bool same = want.SequenceEqual(got) && res == wantRes;
            // 546e's cone: the side direction read from a stack byte never set (as in Cone_1903): machine residue, rule (b)
            if (!same && kind == "546e" && k.Spells.Diagnostics.Any(d => d.Contains("stack residue")))
                residue++;
            else if (!same)
                fails.Add($"trial {n} {kind} {IdOf(t, kind)}:\n want {string.Join(" | ", want)} {wantRes}\n got  {string.Join(" | ", got)} {res}");
            n++;
            if (kind == "546e")
                n546++;
        }
        foreach (var breath in new[] { "4eea", "5227", "50cf", "546e" })
            Assert.True(turns.GetValueOrDefault(breath) >= 15, $"{breath}: only {turns.GetValueOrDefault(breath)} turns");
        Assert.True(n >= 280 && n546 >= 150 && residue <= 20, $"only {n} trials ({n546} of tpov_00ba:546e, {residue} residue)");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(15)));
    }

    /// <summary>Fear tpov_00ba:44ed: the 6-by-3 cone from the caster, a save 4 per target; a failed save adds effect
    /// 0x6F (minutes 0f78(0x54), "runs in terror") and sets the combat record's turned byte, auto-combat and the
    /// NPC byte (0xB3 when below 0x80) and clears the last-attacked pointer; a save prints "is unaffected".</summary>
    [OracleFact]
    public void Fear_44ed_matches_the_program()
    {
        int n = 0, hit = 0, residue = 0;
        var fails = new List<string>();
        foreach (var t in Root.Value.GetProperty("trials").EnumerateArray().Where(t => t.GetProperty("kind").GetString() == "fear"))
        {
            var saves = new Queue<int>(t.GetProperty("saves").EnumerateArray().Select(e => e.GetInt32()));
            var k = Lay(t, sides => sides == 20 ? (ushort)(saves.Count > 0 && saves.Dequeue() == 1 ? 19 : 0) : (ushort)0);
            var combat = t.GetProperty("combat").EnumerateArray().Select(e => Convert.FromHexString(e.GetString()!)).ToArray();
            var npc = t.GetProperty("npc").EnumerateArray().Select(e => e.GetInt32()).ToArray();
            var auto = t.GetProperty("auto").EnumerateArray().Select(e => e.GetInt32()).ToArray();
            for (int i = 0; i < k.Recs.Length && i < combat.Length; i++)
            {
                var rec = k.Fight.Record(k.Recs[i]);
                combat[i].AsSpan(0, CombatRecord.Size).CopyTo(rec.Bytes);
                rec.Other = combat[i].AsSpan(0x0A, 4).ToArray().Any(b => b != 0) ? k.Recs[0] : null;
                k.Recs[i][CreatureField.Npc] = (byte)npc[i];
                k.Recs[i][CreatureField.AutoCombat] = (byte)auto[i];
            }
            k.Spells.BindFight(k.Fight);
            var got = new List<string>();
            k.Spells.Event += (c, _, ev) => { if (ev == EffectEvent.Unaffected) got.Add($"line {Array.IndexOf(k.Recs, c)}"); };
            k.Fx.Event += (c, ev) => { if (ev == EffectEvent.EffectGained) got.Add($"add {Array.IndexOf(k.Recs, c)}"); };

            k.Spells.Routine(84, k.Recs[0]);

            var outObj = t.GetProperty("out");
            var want = outObj.GetProperty("calls").EnumerateArray().Select(x => x.EnumerateArray().ToArray())
                .Where(x => x[0].GetString() != "save")
                .Select(x => $"{(x[0].GetString() == "addmsg" ? "add" : "line")} {x[1].GetInt32()}").ToList();
            var listed = string.Join(",", outObj.GetProperty("listed").EnumerateArray().Select(e => e.GetInt32()));
            var gotListed = string.Join(",", k.Spells.Targets.Select(c => c is null ? -1 : Array.IndexOf(k.Recs, c)));
            var after = outObj.GetProperty("after").EnumerateArray().Select(a => a.EnumerateArray().ToArray()).ToArray();
            var diffs = new List<string>();
            for (int i = 0; i < after.Length; i++)
            {
                var rec = k.Fight.Record(k.Recs[i]);
                string w = $"{after[i][0].GetInt32()} {after[i][1].GetInt32()} {after[i][2].GetString() != "00000000"} {after[i][3].GetInt32()}";
                string g = $"{k.Recs[i][CreatureField.Npc]} {k.Recs[i][CreatureField.AutoCombat]} {rec.Other is not null} {rec[CombatRecord.Turned]}";
                if (w != g)
                    diffs.Add($"rec {i}: want {w} got {g}");
            }
            foreach (var x in outObj.GetProperty("calls").EnumerateArray().Select(x => x.EnumerateArray().ToArray()).Where(x => x[0].GetString() == "addmsg"))
            {
                hit++;
                var e = EffectHandlers.FindEffect(k.Recs[x[1].GetInt32()], (byte)x[2].GetInt32());
                if (e is null || e[1] + (e[2] << 8) != x[3].GetInt32() || e[3] != x[4].GetInt32() || e[4] != x[5].GetInt32())
                    diffs.Add($"rec {x[1]}: effect {(e is null ? "missing" : Convert.ToHexString(e))} vs {string.Join(' ', x.Skip(2).Take(4))}");
            }
            // the cone's side direction read from a stack byte never set (as in Cone_1903): machine residue, rule (b)
            if (listed != gotListed && k.Spells.Diagnostics.Any(d => d.Contains("stack residue")))
                residue++;
            else if (!want.SequenceEqual(got) || listed != gotListed || diffs.Count > 0)
                fails.Add($"trial {n}: listed {gotListed} vs {listed}; got {string.Join(" | ", got)} want {string.Join(" | ", want)}; {string.Join("; ", diffs)}");
            n++;
        }
        Assert.True(n >= 250 && hit >= 50 && residue <= 40, $"only {n} trials, {hit} affected, {residue} residue");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(15)));
    }
}
