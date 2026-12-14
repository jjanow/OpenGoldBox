using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's attack rows in unit <c>tpov_00a1</c> against the program run under emulation
/// (<c>tools/scripts/pod_attack_oracle.py</c>, private fixtures <c>pod/program-v1.10/attack-*.json</c>,
/// docs/re/pod-combat.md section 6): the direction PoD <c>tpov_00ec:36c5</c>, the note PoD <c>tpov_00a1:182a</c>, the attacks
/// PoD <c>tpov_00a1:1403</c> with the range penalty PoD <c>tpov_00a1:1c3e</c>, and the hit PoD <c>tpov_00a1:0321</c> with the
/// damage PoD <c>tpov_00ec:2851</c>.
/// </summary>
public class PodAttackProgramTests
{
    private const int Rec = 0x1FE;

    private static string? Find(string name)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", name);
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class AttackFactAttribute : FactAttribute
    {
        public AttackFactAttribute(string name)
        {
            if (Find(name) is null)
                Skip = $"needs the private fixture pod/program-v1.10/{name}";
        }
    }

    private static IEnumerable<JsonElement> Cases(string name)
    {
        var doc = JsonDocument.Parse(File.ReadAllText(Find(name)!));
        return doc.RootElement.GetProperty("cases").EnumerateArray();
    }

    private static sbyte S(int v) => (sbyte)(byte)v;

    [AttackFact("attack-direction.json")]
    public void The_direction_matches_PoD_tpov_00ec_36c5()
    {
        int n = 0;
        foreach (var k in Cases("attack-direction.json"))
        {
            int x0 = S(k.GetProperty("x0").GetInt32()), y0 = S(k.GetProperty("y0").GetInt32());
            int x1 = S(k.GetProperty("x1").GetInt32()), y1 = S(k.GetProperty("y1").GetInt32());
            Assert.True(k.GetProperty("out").GetInt32() == CombatMap.DirectionTowardSotsb(x0, y0, x1, y1),
                $"({x0},{y0}) -> ({x1},{y1})");
            n++;
        }
        Assert.True(n >= 3000);
    }

    private sealed class Effects(List<string> log, List<EclCharacter> all, Action<int, EclCharacter>? onTrigger = null)
        : IFightEffects
    {
        public Action<int, EclCharacter>? OnTrigger { get; set; } = onTrigger;
        public void Trigger(int trigger, EclCharacter c, FightState fight)
        {
            log.Add($"class {trigger} {all.IndexOf(c)}");
            OnTrigger?.Invoke(trigger, c);
        }
        public void Removed(EclCharacter c, byte[] effect) { }
    }

    private static (Fight Fight, List<EclCharacter> All, List<string> Log, GridGeometry Grid) Build(JsonElement k,
        BaseItemTable? items = null, Action<int, EclCharacter>? onTrigger = null)
    {
        var log = new List<string>();
        var all = new List<EclCharacter>();
        var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
        var grid = new GridGeometry();
        var specs = k.GetProperty("creatures").EnumerateArray().ToList();
        foreach (var cr in specs)
        {
            var b = new byte[Rec];
            foreach (var p in cr.GetProperty("rec").EnumerateObject())
                b[int.Parse(p.Name)] = (byte)p.Value.GetInt32();
            var c = new EclCharacter(b, Rec, CreatureLayout.Pod) { Name = $"C{all.Count}" };
            all.Add(c);
            memory.Party.Members.Add(c);
            grid.Place(c, S(cr.GetProperty("x").GetInt32()), S(cr.GetProperty("y").GetInt32()));
        }
        var fight = new Fight(memory, new EncounterState(), items ?? new BaseItemTable(new byte[16 * 128]), _ => 0,
            new EndActionsController(), grid, new Effects(log, all, onTrigger)) { Sotsb = true, Pod = true, Program = FightProgram.Cotab };
        for (int i = 0; i < specs.Count; i++)
        {
            var raw = new byte[PodCombatRecord.Size];
            if (specs[i].TryGetProperty("combat", out var cb))
                foreach (var p in cb.EnumerateObject())
                    raw[int.Parse(p.Name)] = (byte)p.Value.GetInt32();
            PodCombatRecord.Load(fight.Record(all[i]), raw);
        }
        return (fight, all, log, grid);
    }

    [AttackFact("attack-note.json")]
    public void The_note_matches_PoD_tpov_00a1_182a()
    {
        int n = 0;
        foreach (var k in Cases("attack-note.json"))
        {
            var a = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Pod);
            var d = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Pod);
            var grid = new GridGeometry();
            grid.Place(a, k.GetProperty("ax").GetInt32(), k.GetProperty("ay").GetInt32());
            grid.Place(d, k.GetProperty("dx").GetInt32(), k.GetProperty("dy").GetInt32());
            var fight = new Fight(new EclMemory(), new EncounterState(), new BaseItemTable(new byte[16 * 128]), _ => 0,
                new EndActionsController(), grid, NoFightEffects.Instance) { Sotsb = true, Pod = true, Program = FightProgram.Cotab };
            var raw = new byte[PodCombatRecord.Size];
            raw[8] = (byte)k.GetProperty("facing").GetInt32();
            raw[0x0E] = (byte)k.GetProperty("count").GetInt32();
            raw[0x11] = (byte)k.GetProperty("angle").GetInt32();
            PodCombatRecord.Load(fight.Record(d), raw);
            // the note on PoD: SotSB's routine (PoD tpov_00a1:182a), its direction on the grid's squares
            int dir = CombatMap.DirectionTowardSotsb(k.GetProperty("dx").GetInt32(), k.GetProperty("dy").GetInt32(),
                k.GetProperty("ax").GetInt32(), k.GetProperty("ay").GetInt32());
            Fight.NoteAttackPod(fight.Record(d), dir);
            var got = PodCombatRecord.Raw(fight.Record(d));
            var o = k.GetProperty("out");
            Assert.Equal(o.GetProperty("count").GetInt32(), got[0x0E]);
            Assert.Equal(o.GetProperty("angle").GetInt32(), got[0x11]);
            Assert.Equal(o.GetProperty("facing").GetInt32(), got[8]);
            n++;
        }
        Assert.Equal(400, n);
    }

    private sealed class Calls(Fight fight, JsonElement k, List<string> log, List<EclCharacter> all) : PodAttackCalls(fight)
    {
        private readonly Queue<int> _helpless = Q(k, "helpless"), _rolls = Q(k, "rolls"), _damages = Q(k, "damages"),
            _downs = Q(k, "downs");
        private static Queue<int> Q(JsonElement k, string name) =>
            new(k.TryGetProperty(name, out var v) ? v.EnumerateArray().Select(e => e.GetInt32()) : []);
        private static int Next(Queue<int> q) => q.Count > 0 ? q.Dequeue() : 0;
        private int I(EclCharacter c) => all.IndexOf(c);
        private readonly byte[]? _weapon = k.TryGetProperty("weapon", out var w) && w.ValueKind == JsonValueKind.Number
            ? MakeItem((byte)w.GetInt32()) : null;
        private static byte[] MakeItem(byte type)
        {
            var it = new byte[0x40];
            it[0x2E] = type;
            return it;
        }

        public override bool Helpless(EclCharacter c)
        {
            int v = Next(_helpless);
            log.Add($"helpless {I(c)} {v}");
            return v != 0;
        }
        public override void Recalc(EclCharacter c) => log.Add($"recalc {I(c)}");
        public override bool Backstab(EclCharacter att, EclCharacter def)
        {
            log.Add($"backstab {I(att)} {I(def)}");
            return k.GetProperty("backstab").GetInt32() != 0;
        }
        public override byte Distance(EclCharacter att, EclCharacter def)
        {
            log.Add($"distance {I(att)} {I(def)}");
            return (byte)k.GetProperty("distance").GetInt32();
        }
        public override bool Ranged(EclCharacter c)
        {
            log.Add($"ranged {I(c)}");
            return k.GetProperty("ranged").GetInt32() != 0;
        }
        public override byte[]? Weapon(EclCharacter c) => I(c) == 0 ? _weapon : null;
        public override int Direction(EclCharacter from, EclCharacter to)
        {
            var g = (GridGeometry)fight.Geometry;
            var (x0, y0) = g.At(from);
            var (x1, y1) = g.At(to);
            return CombatMap.DirectionTowardSotsb(x0, y0, x1, y1);
        }
        public override bool Roll(EclCharacter att, EclCharacter def, byte defense)
        {
            int v = Next(_rolls);
            log.Add($"roll {defense} {v}");
            return v != 0;
        }
        public override int Damage(EclCharacter att, EclCharacter def, int phase)
        {
            int v = Next(_damages);
            log.Add($"damage {phase} {v}");
            fight.State.PendingDamage = (byte)v;
            return v;
        }
        public override void Hit(EclCharacter att, EclCharacter def, bool hit, int manner, int damage, int shown)
        {
            log.Add($"hit {(hit ? 1 : 0)} {shown & 0xFFFF} {damage & 0xFFFF} {manner}");
            int v = Next(_downs);
            if ((v & 1) != 0)
                def[FightRules.InPlay] = 0;
            if ((v & 2) != 0)
                att[FightRules.InPlay] = 0;
        }
        public override void RemoveInvisibility(EclCharacter c) => log.Add($"invis {I(c)}");
        public override void Sound(Sound.SoundCue cue) => log.Add(cue == GoldBox.Core.Sound.SoundCue.Impact ? "sound hit" : "sound miss");
        public override bool EndActions(EclCharacter c)
        {
            log.Add($"end {I(c)}"); // the program's end of actions is trapped: nothing written
            return true;
        }
        public override void ForgetSpell(EclCharacter c, byte spell) => log.Add($"spell {I(c)} {spell}");
        public override void Drop(EclCharacter c) => log.Add($"drop {I(c)}");
        public override void RemoveFromMap(EclCharacter c) => log.Add($"remove {I(c)}");
    }

    private static string Entry(JsonElement e) =>
        string.Join(' ', e.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetInt32().ToString()));

    [AttackFact("attack-attacks.json")]
    public void The_attacks_match_PoD_tpov_00a1_1403_with_the_range_penalty_1c3e()
    {
        var fails = new List<string>();
        int n = 0, hits = 0, far = 0;
        foreach (var k in Cases("attack-attacks.json"))
        {
            n++;
            var table = new byte[16 * 128];
            if (k.GetProperty("weapon").ValueKind == JsonValueKind.Number)
            {
                var row = k.GetProperty("row").EnumerateArray().Select(v => (byte)v.GetInt32()).ToArray();
                row.CopyTo(table, 16 * k.GetProperty("weapon").GetInt32());
            }
            var (fight, all, log, _) = Build(k, new BaseItemTable(table));
            fight.PodCalls = new Calls(fight, k, log, all);
            var ammo = k.GetProperty("ammo").GetInt32() != 0 ? new byte[0x40] : null;
            var outcome = fight.RollAttacksPod(all[0], all[1], k.GetProperty("behind").GetInt32() != 0, ammo);
            var o = k.GetProperty("out");
            var want = o.GetProperty("log").EnumerateArray().Select(Entry).ToList();
            if (!want.SequenceEqual(log))
                fails.Add($"case {n}: log [{string.Join(", ", log)}] != [{string.Join(", ", want)}]");
            if ((outcome.ActionsDone ? 1 : 0) != o.GetProperty("done").GetInt32())
                fails.Add($"case {n}: done");
            var cells = o.GetProperty("cells").EnumerateArray().Select(v => v.GetInt32()).ToArray();
            var st = fight.State;
            if (st.HitsMade[1] != cells[0] || st.HitsMade[2] != cells[1] || st.AttacksMade[1] != cells[2] ||
                st.AttacksMade[2] != cells[3] || st.PendingDamage != (byte)cells[4])
                fails.Add($"case {n}: cells {st.HitsMade[1]},{st.HitsMade[2]},{st.AttacksMade[1]},{st.AttacksMade[2]},{st.PendingDamage}");
            var att = o.GetProperty("att").EnumerateArray().Select(v => (byte)v.GetInt32()).ToArray();
            if (!att.SequenceEqual(all[0].Record.AsSpan(0x1F4, 8).ToArray()))
                fails.Add($"case {n}: attacker 0x1F4..");
            var ac = o.GetProperty("att_combat").EnumerateArray().Select(v => (byte)v.GetInt32()).ToArray();
            if (!ac.SequenceEqual(PodCombatRecord.Raw(fight.Record(all[0]))))
                fails.Add($"case {n}: attacker combat {Convert.ToHexString(PodCombatRecord.Raw(fight.Record(all[0])))}");
            hits += cells[0] + cells[1];
            far += k.GetProperty("distance").GetInt32() > 1 ? 1 : 0;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}:\n" + string.Join("\n", fails.Take(10)));
        Assert.True(hits > 100 && far > 100, $"hits {hits}, far {far}");
    }

    [AttackFact("attack-hit.json")]
    public void The_hit_matches_PoD_tpov_00a1_0321_with_the_word_damage_tpov_00ec_2851()
    {
        var fails = new List<string>();
        int n = 0, removed = 0;
        foreach (var k in Cases("attack-hit.json"))
        {
            n++;
            EclCharacter? defender = null;
            var (fight, all, log, _) = Build(k, onTrigger: (t, c) =>
            {
                if (t == FightRules.TriggerHpZero && k.GetProperty("revive").GetInt32() != 0)
                    defender![FightRules.InPlay] = 1;
            });
            defender = all[1];
            fight.PodCalls = new Calls(fight, k, log, all);
            fight.State.TeamCount[0] = fight.State.TeamCount[1] = 5;
            fight.HitPod(all[0], all[1], k.GetProperty("hit").GetInt32() != 0, k.GetProperty("manner").GetInt32(),
                k.GetProperty("damage").GetInt32(), k.GetProperty("shown").GetInt32());
            var o = k.GetProperty("out");
            var want = o.GetProperty("log").EnumerateArray().Select(Entry).ToList();
            var got = log.Select(s => s.StartsWith("class ") ? string.Join(' ', s.Split(' ').Take(2)) : s).ToList();
            if (!want.SequenceEqual(got))
                fails.Add($"case {n}: log [{string.Join(", ", got)}] != [{string.Join(", ", want)}]");
            var d = o.GetProperty("def").EnumerateArray().Select(v => (byte)v.GetInt32()).ToArray();
            if (all[1][FightRules.Status] != d[0] || all[1][FightRules.InPlay] != d[1] || all[1][FightRules.Hp] != d[2])
                fails.Add($"case {n}: defender {all[1][FightRules.Status]},{all[1][FightRules.InPlay]},{all[1][FightRules.Hp]}");
            var dc = o.GetProperty("def_combat").EnumerateArray().Select(v => (byte)v.GetInt32()).ToArray();
            if (!dc.SequenceEqual(PodCombatRecord.Raw(fight.Record(all[1]))))
                fails.Add($"case {n}: defender combat {Convert.ToHexString(PodCombatRecord.Raw(fight.Record(all[1])))}");
            var teams = o.GetProperty("teams").EnumerateArray().Select(v => v.GetInt32()).ToArray();
            if (fight.State.TeamCount[0] != teams[0] || fight.State.TeamCount[1] != teams[1])
                fails.Add($"case {n}: teams");
            removed += got.Count(s => s.StartsWith("remove"));
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}:\n" + string.Join("\n", fails.Take(10)));
        Assert.True(removed > 50, $"removed {removed}");
    }

    private sealed class TerrainCalls(JsonElement k, List<string> log) : IPodTerrainCalls
    {
        private readonly Queue<int> _saves = new(k.GetProperty("saves").EnumerateArray().Select(v => v.GetInt32()));
        public byte Scan(EclCharacter c)
        {
            log.Add("scan 8");
            return (byte)k.GetProperty("kind").GetInt32();
        }
        public bool Save(EclCharacter c, int type, int modifier)
        {
            int v = _saves.Count > 0 ? _saves.Dequeue() : 0;
            log.Add($"save {type} {(byte)modifier} {v}");
            return v != 0;
        }
        public void AddWithMessage(EclCharacter c, byte id, ushort minutes, byte param, bool saved, EffectEvent message, string text)
        {
            log.Add($"addmsg {id} {minutes} {param} {(saved ? 1 : 0)}");
            if (k.GetProperty("block").GetInt32() == 0)
                c.Effects.Add([id, 0, 0, 0, 0, 0, 0, 0, 0]);
        }
        public void Handler(byte id, EclCharacter c, byte[]? node) => log.Add($"handler {id} {(node is null ? "nil" : "node")}");
        public void SpellLost(EclCharacter c)
        {
            log.Add("line 12");
            log.Add($"spell {Spell()}");
            log.Add("end");
        }
        private byte Spell() => (byte)k.GetProperty("creature").GetProperty("combat").GetProperty("0").GetInt32();
        public void Poisoned(EclCharacter c) => log.Add("line 10");
        public void AddEffect(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove) =>
            log.Add($"add {id} {minutes} {param} {(onRemove ? 1 : 0)}");
        public void Dies(EclCharacter c, byte status) => log.Add($"status {status}");
        public void Class(EclCharacter c, int cls)
        {
            log.Add($"class {cls}");
            if (k.GetProperty("zero").GetInt32() != 0)
                FxState!.PendingDamage = 0;
        }
        public FightState? FxState;
        public void Cut(EclCharacter c) => log.Add("line 10");
        public void Damage(EclCharacter c, ushort damage) => log.Add($"damage {damage} {FxState!.DamageFlags}");
    }

    [AttackFact("attack-terrain.json")]
    public void The_terrain_check_matches_PoD_tpov_00e2_0caf()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Cases("attack-terrain.json"))
        {
            n++;
            var b = new byte[Rec];
            foreach (var p in k.GetProperty("creature").GetProperty("rec").EnumerateObject())
                b[int.Parse(p.Name)] = (byte)p.Value.GetInt32();
            var c = new EclCharacter(b, Rec, CreatureLayout.Pod);
            foreach (var e in k.GetProperty("effects").EnumerateArray())
                c.Effects.Add([(byte)e.GetInt32(), 0, 0, 0, 0, 0, 0, 0, 0]);
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var log = new List<string>();
            var fx = new EffectHandlers(rng.Next) { Cotab = true, PodRolls = true };
            var state = new FightState();
            var raw = new byte[PodCombatRecord.Size];
            raw[0] = (byte)k.GetProperty("creature").GetProperty("combat").GetProperty("0").GetInt32();
            PodCombatRecord.Load(state.Record(c), raw);
            var calls = new TerrainCalls(k, log) { FxState = state };
            fx.PodTerrainCalls = calls;
            fx.Cells.Spell = 0x55;
            state.DamageFlags = 0x55;
            state.PendingDamage = 0x55;
            fx.TerrainPod(c, state, k.GetProperty("end").GetInt32() != 0, k.GetProperty("save").GetInt32() != 0);
            var o = k.GetProperty("out");
            var want = o.GetProperty("log").EnumerateArray().Select(Entry).ToList();
            if (!want.SequenceEqual(log))
                fails.Add($"case {n}: log [{string.Join(", ", log)}] != [{string.Join(", ", want)}]");
            var cells = o.GetProperty("cells").EnumerateArray().Select(v => v.GetInt32()).ToArray();
            if (fx.Cells.Spell != cells[0] || state.DamageFlags != cells[1])
                fails.Add($"case {n}: cells {fx.Cells.Spell},{state.DamageFlags} != {cells[0]},{cells[1]}");
            if (cells[2] != 0x5555 && state.PendingDamage != (byte)cells[2])
                fails.Add($"case {n}: A7D8 {state.PendingDamage} != {cells[2]}");
            if (rng.Seed != o.GetProperty("seed").GetUInt32())
                fails.Add($"case {n}: RandSeed");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}:\n" + string.Join("\n", fails.Take(10)));
    }

    private sealed class MoveCalls(Fight fight, FightMoves moves, JsonElement k, List<string> log, List<EclCharacter> all)
        : PodMoveCalls(fight, moves)
    {
        private int _counts, _attacks;
        private readonly Queue<int> _cones = new(k.TryGetProperty("cones", out var v) ? v.EnumerateArray().Select(e => e.GetInt32()) : []);
        private int I(EclCharacter c) => all.IndexOf(c);
        private int Per(string key, EclCharacter c)
        {
            var a = k.GetProperty(key);
            int i = I(c);
            int v = i >= 0 && i < a.GetArrayLength() ? a[i].GetInt32() : 0;
            log.Add($"{key} {i} {v}");
            return v;
        }
        private List<EclCharacter?> Count(EclCharacter c, int range)
        {
            var lists = k.GetProperty("lists");
            int n = _counts++;
            var l = n < lists.GetArrayLength() ? lists[n].EnumerateArray().Select(e => (EclCharacter?)all[e.GetInt32()]).ToList() : [];
            var (x, y) = ((GridGeometry)fight.Geometry).At(c);
            log.Add($"count 0 {range} {I(c)} {x} {y}");
            return l;
        }
        public override List<EclCharacter?> Enemies(EclCharacter c) => Count(c, 1);
        public override List<EclCharacter?> EnemiesAfterStep(EclCharacter c, int direction)
        {
            var g = (GridGeometry)fight.Geometry;
            var (x, y) = g.At(c);
            g.Place(c, (sbyte)(byte)(x + CombatTables.DirDx[direction]), (sbyte)(byte)(y + CombatTables.DirDy[direction]));
            var l = Count(c, 1);
            g.Place(c, x, y);
            return l;
        }
        public override int EnemiesInRange(EclCharacter c, int range) => Count(c, range).Count;
        public override bool Helpless(EclCharacter c) => Per("helpless", c) != 0;
        public override bool HasEffect(EclCharacter c, byte id)
        {
            int v = k.GetProperty("fx1b")[I(c)].GetInt32();
            log.Add($"effect {I(c)} {id} {v}");
            return v != 0;
        }
        public override bool CanTarget(EclCharacter mover, EclCharacter attacker) => Per("target", attacker) != 0;
        public override bool Ranged(EclCharacter c) => Per("ranged", c) != 0;
        public override bool Thrown(EclCharacter c) => Per("thrown", c) != 0;
        public override bool InCone(EclCharacter attacker, EclCharacter mover, int dir)
        {
            int v = _cones.Count > 0 ? _cones.Dequeue() : 0;
            log.Add($"cone {dir} {v}");
            return v != 0;
        }
        public override void Attack(EclCharacter attacker, EclCharacter mover)
        {
            var rec = fight.Record(attacker);
            log.Add($"attack {I(attacker)} {I(mover)} 1 {rec[CombatRecord.AttackPhase]} {attacker[CreatureField.Attacks]} {attacker[CreatureField.Attacks + 1]}");
            rec.Other = all[^1]; // the attack sets the target; the free attacks put it back
            if (k.GetProperty("downs").EnumerateArray().Any(e => e.GetInt32() == _attacks))
                mover[FightRules.InPlay] = 0;
            _attacks++;
        }
        public override void Panel(EclCharacter c) => log.Add($"panel {I(c)}");
        public override void GuardView(EclCharacter mover)
        {
            var (x, y) = ((GridGeometry)fight.Geometry).At(mover);
            log.Add($"view {x} {y} 2 8");
        }
        public override void GuardAttack(EclCharacter guard, EclCharacter mover)
        {
            log.Add($"note {I(guard)} {I(mover)}");
            var rec = fight.Record(guard);
            log.Add($"attack {I(guard)} {I(mover)} 0 {rec[CombatRecord.AttackPhase]} {guard[CreatureField.Attacks]} {guard[CreatureField.Attacks + 1]}");
            if (k.GetProperty("downs").EnumerateArray().Any(e => e.GetInt32() == _attacks))
                mover[FightRules.InPlay] = 0;
            _attacks++;
        }
        public override byte Movement(EclCharacter c)
        {
            log.Add($"movement {I(c)}");
            return (byte)k.GetProperty("movement").GetInt32();
        }
        public override byte FastestEnemy(EclCharacter c)
        {
            log.Add($"fastest {I(c)}");
            return (byte)k.GetProperty("fastest").GetInt32();
        }
        public override void Fled(EclCharacter c) => log.Add($"fled {I(c)} 3");
        public override void EndActions(EclCharacter c) => log.Add($"end {I(c)}");
    }

    [AttackFact("attack-free.json")]
    public void The_free_attacks_match_PoD_tpov_00a1_0979()
    {
        var fails = new List<string>();
        int n = 0, attacks = 0;
        foreach (var k in Cases("attack-free.json"))
        {
            n++;
            var (fight, all, log, _) = Build(k);
            var moves = new FightMoves(new CombatMap(new CombatTables(new byte[66 * CombatTables.TerrainEntrySize],
                new byte[64], new byte[16], new byte[16], new byte[4], new byte[8], new byte[8], new byte[60])));
            moves.PodCalls = new MoveCalls(fight, moves, k, log, all);
            moves.FreeAttacksPod(fight, all[0], k.GetProperty("dir").GetInt32());
            var o = k.GetProperty("out");
            var want = o.GetProperty("log").EnumerateArray().Select(Entry).ToList();
            if (!want.SequenceEqual(log))
                fails.Add($"case {n}: log [{string.Join(", ", log)}] != [{string.Join(", ", want)}]");
            var recs = o.GetProperty("records").EnumerateArray().ToList();
            for (int i = 0; i < all.Count; i++)
            {
                var r = recs[i].EnumerateArray().Select(v => (byte)v.GetInt32()).ToArray();
                var got = all[i].Record.AsSpan(0x1F4, 2).ToArray().Concat(PodCombatRecord.Raw(fight.Record(all[i]))).ToArray();
                // +9..+0xC: the program's target pointer (put back to its old value, nil here) is not ours
                for (int b = 2 + 9; b < 2 + 13; b++)
                    got[b] = r[b];
                if (!got.SequenceEqual(r))
                    fails.Add($"case {n}: creature {i} {Convert.ToHexString(got)} != {Convert.ToHexString(r)}");
            }
            attacks += log.Count(s => s.StartsWith("attack"));
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}:\n" + string.Join("\n", fails.Take(10)));
        Assert.True(attacks > 100, $"attacks {attacks}");
    }

    /// <summary>PoD <c>tpov_00a1:067f</c>, the guards after a step (<see cref="FightMoves.GuardsAttackPod"/>), on 400
    /// cases of <c>pod_attack_oracle.py guards</c>: the calls in order and the mover's in-play byte and combat records
    /// after (the guard byte cleared).</summary>
    [AttackFact("attack-guards.json")]
    public void The_guards_match_PoD_tpov_00a1_067f()
    {
        var fails = new List<string>();
        int n = 0, attacks = 0;
        foreach (var k in Cases("attack-guards.json"))
        {
            n++;
            var (fight, all, log, _) = Build(k);
            var moves = new FightMoves(new CombatMap(new CombatTables(new byte[66 * CombatTables.TerrainEntrySize],
                new byte[64], new byte[16], new byte[16], new byte[4], new byte[8], new byte[8], new byte[60])));
            moves.PodCalls = new MoveCalls(fight, moves, k, log, all);
            moves.GuardsAttackPod(fight, all[0]);
            var o = k.GetProperty("out");
            var want = o.GetProperty("log").EnumerateArray().Select(Entry).ToList();
            if (!want.SequenceEqual(log))
                fails.Add($"case {n}: log [{string.Join(", ", log)}] != [{string.Join(", ", want)}]");
            var recs = o.GetProperty("records").EnumerateArray().ToList();
            for (int i = 0; i < all.Count; i++)
            {
                var r = recs[i].EnumerateArray().Select(v => (byte)v.GetInt32()).ToArray();
                var got = new[] { all[i].Record[0x1EE] }.Concat(PodCombatRecord.Raw(fight.Record(all[i]))).ToArray();
                for (int b = 1 + 9; b < 1 + 13; b++) // +9..+0xC: the trapped attack's target pointer
                    got[b] = r[b];
                if (!got.SequenceEqual(r))
                    fails.Add($"case {n}: creature {i} {Convert.ToHexString(got)} != {Convert.ToHexString(r)}");
            }
            attacks += log.Count(s => s.StartsWith("attack"));
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}:\n" + string.Join("\n", fails.Take(10)));
        Assert.True(attacks > 100, $"attacks {attacks}");
    }

    [AttackFact("attack-flee.json")]
    public void The_flee_matches_PoD_tpov_00a1_0daa()
    {
        var fails = new List<string>();
        int n = 0, away = 0;
        foreach (var k in Cases("attack-flee.json"))
        {
            n++;
            var (fight0, all, log, _) = Build(k);
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var fight = new Fight(fight0.Memory, new EncounterState(), fight0.Items, rng.Next, new EndActionsController(),
                fight0.Geometry, NoFightEffects.Instance) { Sotsb = true, Pod = true, Program = FightProgram.Cotab };
            var moves = new FightMoves(new CombatMap(new CombatTables(new byte[66 * CombatTables.TerrainEntrySize],
                new byte[64], new byte[16], new byte[16], new byte[4], new byte[8], new byte[8], new byte[60])));
            moves.PodCalls = new MoveCalls(fight, moves, k, log, all);
            fight.State.FleeMessage = (c, gone) => { if (!gone) log.Add("line"); };
            bool got = moves.FleePod(fight, all[0]);
            var o = k.GetProperty("out");
            var want = o.GetProperty("log").EnumerateArray().Select(Entry).ToList();
            if (!want.SequenceEqual(log))
                fails.Add($"case {n}: log [{string.Join(", ", log)}] != [{string.Join(", ", want)}]");
            if (rng.Seed != o.GetProperty("seed").GetUInt32())
                fails.Add($"case {n}: RandSeed");
            if ((got ? 1 : 0) != o.GetProperty("ax").GetInt32())
                fails.Add($"case {n}: result");
            away += log.Any(s => s.StartsWith("fled")) ? 1 : 0;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}:\n" + string.Join("\n", fails.Take(10)));
        Assert.True(away > 100 && away < n - 100, $"away {away}");
    }

    private sealed class InvisLog(Fight fight, List<string> log) : PodAttackCalls(fight)
    {
        public override void RemoveInvisibility(EclCharacter c) => log.Add("invis");
    }

    [AttackFact("attack-roll.json")]
    public void The_attack_roll_matches_PoD_tpov_00e2_11c2()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Cases("attack-roll.json"))
        {
            n++;
            var log = new List<string>();
            var all = new List<EclCharacter>();
            foreach (var cr in k.GetProperty("creatures").EnumerateArray())
            {
                var b = new byte[Rec];
                foreach (var p in cr.GetProperty("rec").EnumerateObject())
                    b[int.Parse(p.Name)] = (byte)p.Value.GetInt32();
                all.Add(new EclCharacter(b, Rec, CreatureLayout.Pod));
            }
            var memory = new EclMemory(profile: GoldBox.Core.Ecl.Profiles.EclProfiles.Pod110);
            var g = memory.PodGlobals;
            (g[0], g[0x26], g[0x2E]) = ((byte)k.GetProperty("g0").GetInt32(), (byte)k.GetProperty("g26").GetInt32(),
                (byte)k.GetProperty("g2e").GetInt32());
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            int delta = k.GetProperty("delta").GetInt32();
            var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), rng.Next,
                new EndActionsController(), new GridGeometry(), new Effects(log, all)) { Sotsb = true, Pod = true, Program = FightProgram.Cotab };
            fight.PodCalls = new InvisLog(fight, log);
            fight.PodHighRoll = k.GetProperty("high").GetInt32() != 0;
            var fx = (Effects)fight.Effects;
            fx.OnTrigger = (t, c) =>
            {
                if (t == FightRules.TriggerAttackRollAttacker)
                    fight.State.AttackRoll = (sbyte)(byte)(fight.State.AttackRoll + delta);
            };
            bool hit = fight.AttackRollPod(all[0], all[1], (byte)k.GetProperty("defense").GetInt32());
            var o = k.GetProperty("out");
            var want = o.GetProperty("log").EnumerateArray().Select(Entry).ToList();
            var got = log.Select(s => s.StartsWith("class ") ? string.Join(' ', s.Split(' ').Take(2)) : s).ToList();
            if (!want.SequenceEqual(got))
                fails.Add($"case {n}: log [{string.Join(", ", got)}] != [{string.Join(", ", want)}]");
            if ((hit ? 1 : 0) != o.GetProperty("hit").GetInt32() || (byte)fight.State.AttackRoll != o.GetProperty("roll").GetInt32()
                || (fight.PodHighRoll ? 1 : 0) != o.GetProperty("high").GetInt32())
                fails.Add($"case {n}: hit {hit} roll {fight.State.AttackRoll} high {fight.PodHighRoll}");
            if (rng.Seed != o.GetProperty("seed").GetUInt32())
                fails.Add($"case {n}: RandSeed");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}:\n" + string.Join("\n", fails.Take(10)));
    }

    private sealed class WholeCalls(Fight fight, JsonElement k, List<string> log, List<EclCharacter> all,
        List<byte[]> items) : PodAttackCalls(fight)
    {
        private int I(EclCharacter c) => all.IndexOf(c);
        private int It(byte[] item) => items.FindIndex(x => ReferenceEquals(x, item));
        public override int Direction(EclCharacter from, EclCharacter to)
        {
            var g = (GridGeometry)fight.Geometry;
            var (x0, y0) = g.At(from);
            var (x1, y1) = g.At(to);
            return CombatMap.DirectionTowardSotsb(x0, y0, x1, y1);
        }
        public override void Panel(EclCharacter c) => log.Add($"panel {I(c)}");
        public override void Missile(EclCharacter att, EclCharacter def, byte[] item) => log.Add($"missile {It(item)} {I(def)} {I(att)}");
        public override byte[]? Weapon(EclCharacter c) => I(c) == 0 ? items[0] : null;
        public override FightRules.AttackOutcome Attacks(EclCharacter att, EclCharacter def, bool fromBehind, byte[]? ammo)
        {
            log.Add($"attacks {I(att)} {I(def)} {(fromBehind ? 1 : 0)} {(ammo is null ? 1 : It(ammo))}");
            fight.State.AttacksMade[1] = (byte)k.GetProperty("made").GetInt32();
            return new FightRules.AttackOutcome(false, false, k.GetProperty("done").GetInt32() != 0, 0, 0);
        }
        public override bool Thrown(EclCharacter c)
        {
            log.Add($"thrown {I(c)}");
            return k.GetProperty("thrown").GetInt32() != 0;
        }
        public override void FreeItem(EclCharacter c, byte[] item) => log.Add($"free {It(item)} {I(c)}");
        public override void Recalc(EclCharacter c) => log.Add($"recalc {I(c)}");
        public override bool EndActions(EclCharacter c)
        {
            log.Add($"end {I(c)}");
            return true;
        }
    }

    [AttackFact("attack-attack.json")]
    public void The_attack_matches_PoD_tpov_00a1_18b9_with_the_off_view_facing_fixed()
    {
        var fails = new List<string>();
        int n = 0, fixedFacings = 0, thrownCopies = 0;
        foreach (var k in Cases("attack-attack.json"))
        {
            n++;
            var (fight, all, log, _) = Build(k);
            var items = new List<byte[]>();
            var weapon = new byte[0x40];
            weapon[0x2E] = (byte)k.GetProperty("weapon").GetInt32();
            items.Add(weapon);
            byte[]? ammo = null;
            if (k.GetProperty("ammo").ValueKind == JsonValueKind.Array)
            {
                var a = k.GetProperty("ammo").EnumerateArray().Select(v => (byte)v.GetInt32()).ToArray();
                ammo = new byte[0x40];
                (ammo[0x2E], ammo[0x34], ammo[0x39], ammo[0x3D]) = (a[0], 1, a[1], a[2]);
            }
            items.Add(ammo ?? []);
            var treasure = fight.Encounter.TreasureItems;
            treasure.Clear();
            foreach (var t in k.GetProperty("treasure").EnumerateArray())
            {
                var it = new byte[0x40];
                (it[0x2E], it[0x34]) = ((byte)t.GetInt32(), 1);
                items.Add(it);
                treasure.Add(it);
            }
            fight.Encounter.LastThrownItem = k.GetProperty("last").ValueKind == JsonValueKind.Number
                ? treasure[k.GetProperty("last").GetInt32()] : null;
            fight.PodCalls = new WholeCalls(fight, k, log, all, items);
            fight.State.RoundCounter = (byte)k.GetProperty("round").GetInt32();
            var dRec = fight.Record(all[1]);
            bool turned = dRec[CombatRecord.FlankCount] < 2 && k.GetProperty("behind").GetInt32() == 0;
            fight.MakeAttackPod(all[0], all[1], k.GetProperty("behind").GetInt32() != 0, ammo);
            var o = k.GetProperty("out");
            var want = o.GetProperty("log").EnumerateArray().Select(Entry).Where(e => !e.StartsWith("redraw")).ToList();
            if (!want.SequenceEqual(log))
                fails.Add($"case {n}: log [{string.Join(", ", log)}] != [{string.Join(", ", want)}]");
            var facing = o.GetProperty("facing").EnumerateArray().Select(v => v.GetInt32()).ToArray();
            int dFacing = dRec[CombatRecord.Facing];
            bool offView = turned && k.GetProperty("view")[1].GetInt32() == 0;
            if (offView)
            {
                fixedFacings++;
                if ((dFacing + 4) % 8 != facing[0]) // the program's facing away (original bug, fixed here)
                    fails.Add($"case {n}: off-view defender facing {dFacing} vs program {facing[0]}");
            }
            else if (dFacing != facing[0])
                fails.Add($"case {n}: defender facing {dFacing} != {facing[0]}");
            if (fight.Record(all[0])[CombatRecord.Facing] != facing[1])
                fails.Add($"case {n}: attacker facing");
            if (!ReferenceEquals(fight.Record(all[0]).Other, all[o.GetProperty("other").GetInt32()]))
                fails.Add($"case {n}: attacker target");
            if (fight.State.RoundLimit != o.GetProperty("limit").GetInt32())
                fails.Add($"case {n}: round limit");
            if (fight.State.Current is not null)
                fails.Add($"case {n}: current not put back");
            if (ammo is not null && ammo[0x39] != o.GetProperty("ammo_count").GetInt32())
                fails.Add($"case {n}: ammo count {ammo[0x39]}");
            int k0 = 2 + k.GetProperty("treasure").GetArrayLength();
            string Ent(int idx, byte[] it) => $"{(idx < 0 ? "new" : idx.ToString())} {it[0x2E]} {it[0x34]} {it[0x39]}";
            var gotT = treasure.Select(it => Ent(items.FindIndex(x => ReferenceEquals(x, it)), it)).ToList();
            var wantT = o.GetProperty("treasure").EnumerateArray().Select(e =>
            {
                var a = e.EnumerateArray().Select(v => v.GetInt32()).ToArray();
                return $"{(a[0] >= k0 || a[0] < 0 ? "new" : a[0].ToString())} {a[1]} {a[2]} {a[3]}";
            }).ToList();
            if (!wantT.SequenceEqual(gotT))
                fails.Add($"case {n}: treasure [{string.Join(", ", gotT)}] != [{string.Join(", ", wantT)}]");
            int last = o.GetProperty("last").GetInt32();
            int gotLast = fight.Encounter.LastThrownItem is { } lt ? items.FindIndex(x => ReferenceEquals(x, lt)) : -1;
            if (last >= k0)
            {
                thrownCopies++;
                if (gotLast >= 0 || fight.Encounter.LastThrownItem is null)
                    fails.Add($"case {n}: last thrown not the copy");
            }
            else if (gotLast != last)
                fails.Add($"case {n}: last thrown {gotLast} != {last}");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}:\n" + string.Join("\n", fails.Take(10)));
        Assert.True(fixedFacings > 30 && thrownCopies > 5, $"off view {fixedFacings}, copies {thrownCopies}");
    }

    private sealed class TurnLog(Fight fight, JsonElement k, List<string> log, List<EclCharacter> all, byte[] table)
        : PodTurnCalls(fight, i => (sbyte)table[i])
    {
        private int I(EclCharacter? c) => c is null ? -1 : all.IndexOf(c);
        public override IReadOnlyList<EclCharacter?> Enemies(EclCharacter c)
        {
            log.Add("count 255");
            return k.GetProperty("list").EnumerateArray().Select(v => all[v.GetInt32()])
                .Where(e => e[FightRules.InPlay] != 0).Select(e => (EclCharacter?)e).ToList();
        }
        public override byte ClassLevel(EclCharacter c, byte cls)
        {
            log.Add($"level {cls}");
            return k.GetProperty("levels").TryGetProperty(cls.ToString(), out var v) ? (byte)v.GetInt32() : (byte)0;
        }
        public override byte Global(int n) => (byte)k.GetProperty("g0e").GetInt32();
        public override void Shown(EclCharacter t)
        {
            log.Add($"show {I(t)}");
            log.Add($"panel {I(t)}");
        }
        public override void Flees(EclCharacter t)
        {
            log.Add($"fled {I(t)} 3");
            t[FightRules.Status] = (byte)CreatureStatus.Fled;
            t[FightRules.InPlay] = 0;
        }
        public override void RemoveFromMap(EclCharacter t) => log.Add($"remove {I(t)}");
        public override void Line(EclCharacter? c, PodTurnLine line) =>
            log.Add(line == PodTurnLine.NothingHappens ? "nothing" : $"line {I(c)}");
        public override void CountTeams() => log.Add("teams");
        public override bool EndActions(EclCharacter c)
        {
            log.Add($"end {I(c)}");
            return true;
        }
    }

    [AttackFact("attack-turn.json")]
    public void Turn_undead_matches_PoD_tpov_00a1_10d8_with_its_target_1329()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Find("attack-turn.json")!));
        var table = Convert.FromHexString(doc.RootElement.GetProperty("table").GetString()!);
        var fails = new List<string>();
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var (fight0, all, log, _) = Build(k);
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var fight = new Fight(fight0.Memory, new EncounterState(), fight0.Items, rng.Next, new EndActionsController(),
                fight0.Geometry, NoFightEffects.Instance) { Sotsb = true, Pod = true, Program = FightProgram.Cotab };
            for (int i = 0; i < all.Count; i++)
                PodCombatRecord.Load(fight.Record(all[i]), PodCombatRecord.Raw(fight0.Record(all[i])));
            bool r = PodTurnUndead.Run(fight, all[0], new TurnLog(fight, k, log, all, table));
            var o = k.GetProperty("out");
            var want = o.GetProperty("log").EnumerateArray().Select(Entry).ToList();
            if (!want.SequenceEqual(log))
                fails.Add($"case {n}: log [{string.Join(", ", log)}] != [{string.Join(", ", want)}]");
            if (rng.Seed != o.GetProperty("seed").GetUInt32())
                fails.Add($"case {n}: RandSeed");
            var cs = o.GetProperty("creatures").EnumerateArray().ToList();
            for (int i = 0; i < all.Count; i++)
            {
                var w = cs[i].EnumerateArray().Select(v => v.GetInt32()).ToArray();
                var raw = PodCombatRecord.Raw(fight.Record(all[i]));
                if (all[i][FightRules.Status] != w[0] || all[i][FightRules.InPlay] != w[1] || raw[0x10] != w[2])
                    fails.Add($"case {n}: creature {i}");
            }
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}:\n" + string.Join("\n", fails.Take(10)));
    }
}
