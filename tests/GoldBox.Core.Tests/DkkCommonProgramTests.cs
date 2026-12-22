using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dkk;

namespace GoldBox.Core.Tests;

/// <summary>
/// DKoK v1.10's effect engine, common fight rules and combat map against the program (tools/scripts/dkk_common_oracle.py;
/// docs/re/dkk-effects.md "Checked against the program"): Core runs the same made-up creatures, with its Random fed the
/// program's draws.
/// </summary>
public sealed partial class DkkCommonProgramTests
{
    private const int Dos = 0xD8; // the record's bytes; Core's own cells follow
    private static readonly string? File_ = Find();
    private static readonly Lazy<List<JsonElement>> Trials = new(() =>
        [.. JsonDocument.Parse(File.ReadAllText(File_!)).RootElement.GetProperty("trials").EnumerateArray()]);
    private static readonly Lazy<FightKit> Kit = new(() => DkkFight.Kit(DkkData.Open())!);

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "dkk", "program-v1.10", "common.json");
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
                Skip = "needs the private fixture dkk/program-v1.10/common.json";
            else if (!DkkData.Present)
                Skip = DkkData.SkipReason;
        }
    }

    private static void Each(string kind, int atLeast, Func<JsonElement, string?> one)
    {
        var all = Trials.Value.Where(t => t.GetProperty("kind").GetString() == kind).ToList();
        Assert.True(all.Count >= atLeast, $"{kind}: {all.Count} trials");
        var bad = all.Select((t, i) => one(t) is { } why ? $"{kind} {i}: {why}" : null).Where(x => x is not null).ToList();
        Assert.True(bad.Count == 0, $"{bad.Count} of {all.Count} differ\n" + string.Join("\n", bad.Take(12)));
    }

    private static int Int(JsonElement t, string name) => t.GetProperty(name).GetInt32();
    private static int[] Ints(JsonElement t) => [.. t.EnumerateArray().Select(v => v.GetInt32())];
    private static byte[] Hex(JsonElement t) => Convert.FromHexString(t.GetString()!);
    private static List<JsonElement> List(JsonElement t, string name) => [.. t.GetProperty(name).EnumerateArray()];

    private static EclCharacter Creature(JsonElement hex, JsonElement effects = default)
    {
        var r = new byte[DkkRecord.Size];
        Hex(hex).CopyTo(r, 0);
        var c = new EclCharacter(r, r.Length, CreatureLayout.Dkk);
        if (effects.ValueKind == JsonValueKind.Array)
            foreach (var n in effects.EnumerateArray().Select(Ints))
                c.Effects.Add([(byte)n[0], (byte)n[1], (byte)(n[1] >> 8), (byte)n[2], (byte)n[3], 0, 0, 0, 0]);
        return c;
    }

    private static EclCharacter One(JsonElement t) =>
        Creature(t.GetProperty("recs")[0], t.TryGetProperty("effects", out var e) ? e : default);

    private static string Chain(EclCharacter c) => string.Join(" ", c.Effects.Select(e => $"{e[0]},{e[1] | e[2] << 8},{e[3]},{e[4]}"));
    private static string Chain(JsonElement nodes) => string.Join(" ", nodes.EnumerateArray().Select(n => string.Join(",", Ints(n))));

    private static int[][] Calls(JsonElement t, string name) =>
        [.. List(t, "calls").Where(c => c[0].GetString() == name).Select(c => c.EnumerateArray().Skip(1).Where(v => v.ValueKind == JsonValueKind.Number).Select(v => v.GetInt32()).ToArray())];

    /// <summary>The first byte of the record that is not what the program left, or null.</summary>
    private static string? Record(EclCharacter c, JsonElement hex, JsonElement back)
    {
        byte[] want = Hex(hex);
        foreach (var p in back.EnumerateArray().Select(Ints))
            want[p[0]] = (byte)p[1];
        for (int k = 0; k < Dos; k++)
            if (c.Record[k] != want[k])
                return $"rec +0x{k:X} {c.Record[k]:X2} want {want[k]:X2}";
        return null;
    }

    private sealed class Engine
    {
        public readonly EffectHandlers Fx;
        public readonly FightState State = new();
        public readonly List<EffectEvent> Events = [];
        public int Left;
        public readonly Queue<int> Draws = new();

        public Engine(JsonElement t, bool fight = true, EclMemory? memory = null)
        {
            foreach (var call in List(t, "calls"))
                if (call[0].GetString() == "dice")
                    foreach (var d in call[3].EnumerateArray())
                        Draws.Enqueue(d.GetInt32() - 1);
            Fx = new EffectHandlers(_ => Draws.Count > 0 ? (ushort)Draws.Dequeue() : throw new InvalidOperationException("a draw the program did not make"))
            {
                Cotab = true, Cok = true, Dkk = true, InCombat = fight, Session = memory, SpellTable = Kit.Value.Spells,
            };
            Fx.PodUseFightState(State);
            Fx.Event += (_, ev) => Events.Add(ev);
            Fx.LeaveMap = _ => Left++;
        }
    }

    // ---- the engine ----

    [OracleFact]
    public void Trigger_classes_run_the_programs_ids() => Each("classes", 25, t =>
    {
        int cls = Int(t, "cls");
        var ids = List(t, "ids");
        bool resist = ids.Count > 0 && ids[0].ValueKind == JsonValueKind.String;
        var want = ids.Skip(resist ? 1 : 0).Select(v => (byte)v.GetInt32()).ToArray();
        byte[] have = EffectHandlers.DkkClasses.TryGetValue(cls, out var mine) ? mine : [];
        return !have.SequenceEqual(want) ? $"class {cls}: {Convert.ToHexString(have)} want {Convert.ToHexString(want)}"
            : EffectHandlers.CokResistClasses.Contains(cls) != resist ? $"class {cls}: magic resistance" : null;
    });

    /// <summary>Classes 6 and 9 hold only ids the creature does not carry, so what class 9 leaves is the resistance alone.</summary>
    [OracleFact]
    public void Magic_resistance_matches_the_program() => Each("resist", 300, t =>
    {
        var e = new Engine(t);
        int[] cells = Ints(t.GetProperty("cells")), want = Ints(t.GetProperty("out"));
        e.Fx.CasterLevel = _ => (byte)Int(t, "level");
        e.Fx.Cells.PendingEffect = (byte)cells[0];
        e.State.PendingDamage = (byte)cells[1];
        e.State.DamageFlags = (byte)cells[2];
        e.Fx.Trigger(9, One(t), e.State);
        return e.Draws.Count > 0 ? "a draw left"
            : (e.Fx.Cells.PendingEffect, e.State.PendingDamage, e.State.DamageFlags) is var got && got != (want[0], want[1], want[2]) ? $"{got} want {string.Join(",", want)}" : null;
    });

    [OracleFact]
    public void Saving_throws_match_the_program() => Each("save", 300, t =>
    {
        var memory = new EclMemory(profile: EclProfiles.Dkk110) { Party = new EclParty() };
        int[] phases = Ints(t.GetProperty("phases")), want = Ints(t.GetProperty("out"));
        for (int i = 0; i < phases.Length; i++)
            memory.Write((ushort)(DkkEclRules.MoonPhaseBase + i), (ushort)phases[i]);
        var e = new Engine(t, memory: memory);
        bool saved = e.Fx.SavingThrow(One(t), Int(t, "type"), (sbyte)(byte)Int(t, "bonus"));
        return saved != (Int(t, "saved") == 1) ? $"saved {saved}"
            : e.Fx.Cells.SaveRoll != want[0] || e.Fx.Cells.SaveSucceeded != want[1] ? $"roll {e.Fx.Cells.SaveRoll} want {want[0]}" : null;
    });

    [OracleFact]
    public void A_drop_takes_the_programs_effects() => Each("drop", 200, t =>
    {
        var c = One(t);
        Fight.CokDropEffects(c, new Engine(t).Fx);
        string got = Chain(c), want = Chain(t.GetProperty("after"));
        return got != want ? $"left {got} want {want}" : Record(c, t.GetProperty("recs")[0], t.GetProperty("out")[0]);
    });

    [OracleFact]
    public void Damage_outside_blows_matches_the_program() => Each("damage", 400, t =>
    {
        var c = One(t);
        bool fight = Int(t, "fight") == 5;
        var e = new Engine(t, fight);
        e.State.TeamCount[0] = e.State.TeamCount[1] = 6;
        var rec = e.State.Record(c);
        byte[] combat = Hex(t.GetProperty("combat")), after = Hex(t.GetProperty("outcombat"));
        for (int k = 0; k < CombatRecord.Size; k++)
            if (k is < 0x0A or > 0x0D)
                rec[k] = combat[k];
        e.Fx.NonWeaponDamage(c, (byte)Int(t, "damage"), (byte)Int(t, "cut"), Int(t, "saved") == 1);
        if (Record(c, t.GetProperty("recs")[0], t.GetProperty("out")[0]) is { } bad)
            return bad;
        bool ends = Calls(t, "end").Length > 0; // the end of the actions, trapped there, writes the combat record itself
        for (int k = 0; k < CombatRecord.Size; k++)
            if (k is < 0x0A or > 0x0D && rec[k] != after[k] && !(ends && k is 0 or 3 or 6 or 7))
                return $"combat +0x{k:X} {rec[k]:X2} want {after[k]:X2}";
        if (!e.State.TeamCount.Select(v => (int)v).SequenceEqual(Ints(t.GetProperty("teams"))))
            return "team counts " + string.Join(",", e.State.TeamCount);
        return e.Left != Calls(t, "falls").Length ? $"leaves the map {e.Left}"
            : e.Events.Contains(EffectEvent.CastingLost) != (Calls(t, "forget").Length > 0) ? "the spell being cast" : null;
    });

    [OracleFact]
    public void A_status_matches_the_program() => Each("status", 150, t =>
    {
        var c = One(t);
        var e = new Engine(t);
        e.Fx.InflictStatus(c, (byte)Int(t, "status"), EffectEvent.EffectGained);
        return Record(c, t.GetProperty("recs")[0], t.GetProperty("out")[0])
            ?? (e.Left != Calls(t, "falls").Length ? $"leaves the map {e.Left}" : null);
    });

    [OracleFact]
    public void Healing_matches_the_program() => Each("heal", 200, t =>
    {
        var c = One(t);
        bool done = new Engine(Trials.Value.First(x => x.GetProperty("kind").GetString() == "yell"), Int(t, "fight") == 5).Fx.RestoreHitPoints(c, Int(t, "amount"), Int(t, "below") != 0);
        return done != (Int(t, "done") == 1) ? $"done {done}" : Record(c, t.GetProperty("recs")[0], t.GetProperty("out")[0]);
    });

    [OracleFact]
    public void An_effect_with_its_line_matches_the_program() => Each("gain", 200, t =>
    {
        var c = One(t);
        new Engine(t).Fx.AddEffectWithMessage(c, (byte)Int(t, "id"), (ushort)Int(t, "minutes"), (byte)Int(t, "param"), Int(t, "flag") != 0,
            (byte)Int(t, "negates"), Int(t, "saved") == 1, EffectEvent.EffectGained);
        string got = Chain(c), want = Chain(t.GetProperty("after"));
        return got != want ? $"{got} want {want}" : null;
    });

    [OracleFact]
    public void A_yell_asks_and_taunts_the_programs_creatures() => Each("yell", 200, t =>
    {
        var effects = List(t, "effects");
        var recs = List(t, "recs").Select((r, i) => Creature(r, effects[i])).ToList();
        var saves = Calls(t, "save"); // creature, type, bonus, saved
        int asked = 0;
        var log = new List<int>();
        var got = Fight.CokYellTargets(recs, recs[0], c =>
        {
            log.Add(recs.IndexOf(c));
            return saves[asked++][^1] == 1;
        }).Select(c => recs.IndexOf(c)).ToList();
        var added = Calls(t, "addmsg");
        return saves.Any(s => s[1] != 4 || s[2] != 0) || added.Any(a => a[1] != Fight.CokYellEffect || a[3] != 0xFF) ? "the program's arguments"
            : !log.SequenceEqual(saves.Select(s => s[0])) ? $"saves {string.Join(",", log)}"
            : !got.SequenceEqual(added.Select(a => a[0])) ? $"taunted {string.Join(",", got)}" : null;
    });

    [OracleFact]
    public void Ranged_weapons_and_ammunition_match_the_program() => Each("ammo", 200, t =>
    {
        var c = One(t);
        var table = new BaseItemTable(Hex(t.GetProperty("table"))).WithCokTypes();
        c.Items.AddRange(List(t, "items").Select(Hex));
        bool ranged = FightRules.HasRangedWeapon(c, table), thrown = FightRules.HasThrowableWeapon(c, table);
        bool found = FightRules.FindRangedAmmo(c, table, out var ammo);
        int which = ammo is null ? -1 : c.Items.IndexOf(ammo);
        // :31cf, the type a spent weapon is not counted down for: the drop leaves another item's count alone
        var spent = new byte[EclCharacter.ItemRecordSize];
        spent[0x39] = 2;
        var made = new FightState();
        made.AttacksMade[1] = 1;
        FightRules.DropSpentWeapon(c, spent, made, new EncounterState(), table);
        if (spent[0x39] == 2 != (Int(t, "type43") == 1))
            return "type 0x43";
        return (ranged, thrown, found, which) is var got && got != (Int(t, "ranged") == 1, Int(t, "thrown") == 1, Int(t, "found") == 1, Int(t, "which")) ? $"{got}" : null;
    });

    // ---- the map ----

    private static string? State(string what, CombatMap map, FightState state, List<EclCharacter> recs, byte[] ground, JsonElement want, bool moves)
    {
        byte[] cells = (byte[])ground.Clone();
        foreach (var p in List(want, "ground").Select(Ints))
            cells[p[0]] = (byte)p[1];
        for (int i = 0; i < cells.Length; i++)
            if (map.Arena.Bytes[CombatArena.HeaderSize + i] is var g && g != cells[i])
                return $"{what} square {i % CombatArena.Width},{i / CombatArena.Width} {g:X2} want {cells[i]:X2}";
        var slots = List(want, "slots").Select(Ints).ToList();
        for (int i = 0; i < slots.Count; i++)
            if (map.SlotPosition(i + 1) is var (x, y) && ((byte)x, (byte)y, (byte)map.SlotSize(i + 1)) != (slots[i][0], slots[i][1], slots[i][3]))
                return $"{what} slot {i} {x},{y} size {map.SlotSize(i + 1)} want {string.Join(",", slots[i])}";
        // an entry the program cleared (nil, 0,0,0) is a null here; the bodies laid before have no creature of ours
        var bodies = List(want, "bodies").Select(Ints).ToList();
        var mine = map.Bodies.Select(b => b is null ? "0,0,0" : $"{b.X},{b.Y},{b.Terrain}").ToList();
        if (!mine.SequenceEqual(bodies.Select(b => $"{b[1]},{b[2]},{b[3]}")))
            return $"{what} bodies {string.Join(" ", mine)} want {string.Join(" ", bodies.Select(b => string.Join(",", b)))}";
        var combats = List(want, "combats").Select(Hex).ToList();
        for (int i = 0; moves && i < recs.Count; i++)
            for (int k = 0; k < CombatRecord.Size; k++)
                if (k is not 0 and (< 0x0A or > 0x0D) && state.Record(recs[i])[k] != combats[i][k])
                    return $"{what} combat {i} +0x{k:X} {state.Record(recs[i])[k]:X2} want {combats[i][k]:X2}";
        return null;
    }

    /// <summary>The probe, the ground under clouds and bodies, distance, direction and the count of enemies; then a placing and a
    /// fall. The fall clears the spell being cast here (combat +0): the program leaves it, and nothing reads it after.</summary>
    [OracleFact]
    public void The_combat_map_matches_the_program() => Each("map", 250, t =>
    {
        var map = new CombatMap(Kit.Value.Tables) { Cok = true, Dkk = true };
        byte[] ground = Hex(t.GetProperty("ground"));
        Hex(t.GetProperty("header")).CopyTo(map.Arena.Bytes, 0);
        ground.CopyTo(map.Arena.Bytes, CombatArena.HeaderSize);
        var effects = List(t, "effects");
        var recs = List(t, "recs").Select((r, i) => Creature(r, effects[i])).ToList();
        var state = new FightState();
        var combats = List(t, "combats").Select(Hex).ToList();
        var slots = List(t, "slots").Select(Ints).ToList();
        for (int i = 0; i < recs.Count; i++)
        {
            map.SetSlotCreature(i + 1, recs[i]);
            map.SetSlotPosition(i + 1, slots[i][0], slots[i][1]);
            map.SetSlotSize(i + 1, slots[i][2]);
            for (int k = 0; k < CombatRecord.Size; k++)
                if (k is < 0x0A or > 0x0D)
                    state.Record(recs[i])[k] = combats[i][k];
        }
        map.SlotCount = recs.Count + 1;
        foreach (var b in List(t, "bodies").Select(Ints))
            map.Bodies.Add(new CombatMap.Body(new EclCharacter(new byte[DkkRecord.Size], DkkRecord.Size, CreatureLayout.Dkk), b[0], b[1], (byte)b[2]));
        foreach (var cl in List(t, "clouds"))
        {
            var cloud = new CotabCloud { Caster = recs[0], X = cl[0].GetInt32(), Y = cl[1].GetInt32() };
            for (int i = 1; i <= 9; i++)
                (cloud.Used[i], cloud.Under[i]) = (cl[2][i - 1].GetInt32() != 0, (byte)cl[3][i - 1].GetInt32());
            map.PodClouds.Add(cloud);
        }
        map.Rebuild();
        map.CokYeller = recs[Int(t, "yeller")];
        var (a, b2) = (recs[Int(t, "a")], recs[Int(t, "b")]);

        var probes = List(t, "probes").Select(Ints).ToList();
        for (int d = 0; d < probes.Count; d++)
        {
            var p = map.ProbeCotab(a, d);
            if ((p.Slot, p.Terrain, p.Has1E, p.Has1C) != (probes[d][0], probes[d][1], probes[d][2] == 1, probes[d][3] == 1))
                return $"probe {d}: {p} want {string.Join(",", probes[d])}";
        }
        foreach (var u in List(t, "under").Select(Ints))
            if (map.GroundDkk(u[0], u[1]) != u[2])
                return $"ground {u[0]},{u[1]} {map.GroundDkk(u[0], u[1]):X2} want {u[2]:X2}";
        if (map.Distance(a, b2) != Int(t, "distance"))
            return $"distance {map.Distance(a, b2)} want {Int(t, "distance")}";
        if (CombatMap.DirectionTowardCok(slots[Int(t, "a")][0], slots[Int(t, "a")][1], slots[Int(t, "b")][0], slots[Int(t, "b")][1]) is var dir && dir != Int(t, "direction"))
            return $"direction {dir} want {Int(t, "direction")}";
        map.CountTargets(a, Int(t, "range"));
        if (!map.PotentialTargets.SequenceEqual(Ints(t.GetProperty("found"))))
            return $"enemies {string.Join(",", map.PotentialTargets)} want {string.Join(",", Ints(t.GetProperty("found")))}";
        var fight = new Fight(new EclMemory(profile: EclProfiles.Dkk110) { Party = new EclParty() }, new EncounterState(), Kit.Value.Items,
            _ => throw new InvalidOperationException("a draw"), new EndActionsController(), map) { Cok = true, Dkk = true, Program = FightProgram.Cotab, CokYeller = map.CokYeller };
        foreach (var (near, key) in new[] { (FightSearch.EnemiesNear(fight, a, Int(t, "range")), "found"), (FightSearch.OwnSideNear(fight, a, Int(t, "range")), "own") })
            if (near.Select(x => recs.IndexOf(x) + 1).ToArray() is var got && !got.SequenceEqual(Ints(t.GetProperty(key))))
                return $"{key} {string.Join(",", got)} want {string.Join(",", Ints(t.GetProperty(key)))}";

        var place = t.GetProperty("place");
        if (map.TryPlace(b2, Int(place, "x"), Int(place, "y"), Int(place, "moving") == 1, state) != (Int(place, "ok") == 1))
            return $"placing {1 - Int(place, "ok")}";
        if (State("placing", map, state, recs, ground, place, true) is { } bad)
            return bad;
        map.Downed(a, state, false);
        return State("fall", map, state, recs, ground, t.GetProperty("fall"), true);
    });
}
