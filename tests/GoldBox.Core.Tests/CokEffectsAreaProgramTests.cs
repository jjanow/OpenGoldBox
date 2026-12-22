using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Data.Cok;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>CoK's area handlers 15cd (id 48), 18b9 (60), 1c54 (66), 1f97 (68), 34f9 (107), the blow 0208 (7), 176b (54),
/// Dispel Magic tpov_00ba:320f alone and by 26a5 (74), the missile dodge 1330, the add 00ba, the bolt hit
/// tpov_00ba:39bb and the distance tpov_00e6:2888 against the program (tools/scripts/cok_effects_area_oracle.py;
/// docs/re/cok-effects.md section 2).</summary>
public class CokEffectsAreaProgramTests
{
    private const int Rec = 0x199;
    private static readonly string? File_ = CokOracleTests.Find("effects_area.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/effects_area.json";
            else if (!CokData.Present)
                Skip = CokData.SkipReason;
        }
    }

    public sealed class OracleTheoryAttribute : TheoryAttribute
    {
        public OracleTheoryAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/effects_area.json";
            else if (!CokData.Present)
                Skip = CokData.SkipReason;
        }
    }

    private static readonly Lazy<JsonElement> Root = new(() => JsonDocument.Parse(File.ReadAllText(File_!)).RootElement);
    private static readonly Lazy<FightKit> Kit = new(() => CokFight.Kit(CokData.Open())!);

    private static readonly Dictionary<string, string> Words = new()
    {
        [CokEffectTexts.Immolates] = "immolates",
        [CokEffectTexts.Explodes] = "explodes!",
        [CokEffectTexts.Stunned] = "is stunned",
        [CokEffectTexts.Zapped] = "gets zapped!",
    };

    private static int I(JsonElement e) => e.GetInt32();
    private static int I(JsonElement t, string name) => t.GetProperty(name).GetInt32();
    private static int B(object o) => o is bool b ? (b ? 1 : 0) : Convert.ToInt32(o);
    private static List<JsonElement> Trials(string kind) =>
        Root.Value.GetProperty("trials").EnumerateArray().Where(t => t.GetProperty("kind").GetString() == kind).ToList();
    private static List<JsonElement[]> Calls(JsonElement t, params string[] names) =>
        t.GetProperty("out").GetProperty("calls").EnumerateArray().Select(c => c.EnumerateArray().ToArray())
            .Where(c => names.Length == 0 || names.Contains(c[0].GetString())).ToList();
    private static string Text(IEnumerable<JsonElement> call) =>
        string.Join(' ', call.Select(e => e.ValueKind == JsonValueKind.String ? e.GetString() : e.ToString()));

    private sealed class Setup
    {
        public required EclCharacter[] Recs;
        public required EffectHandlers Fx;
        public required FightSpells Spells;
        public required Fight Fight;
        public required CombatMap Map;
        public required EclCharacter Carrier;
        public int Of(EclCharacter? c) => c is null ? -1 : Array.IndexOf(Recs, c);
    }

    private static Setup Lay(JsonElement t, Func<int, ushort> roll)
    {
        using var z = new ZLibStream(new MemoryStream(Convert.FromBase64String(t.GetProperty("z").GetString()!)), CompressionMode.Decompress);
        using var m = new MemoryStream();
        z.CopyTo(m);
        var raw = m.ToArray();
        var places = t.GetProperty("places").EnumerateArray().ToList();
        Assert.Equal(1250 + Rec * places.Count, raw.Length);
        var recs = places.Select((_, i) => new EclCharacter(raw[(1250 + Rec * i)..(1250 + Rec * (i + 1))], Rec, CreatureLayout.Cok)).ToArray();
        var map = new CombatMap(Kit.Value.Tables) { Cok = true };
        raw.AsSpan(0, 1250).CopyTo(map.Arena.Bytes.AsSpan(CombatArena.HeaderSize));
        var memory = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty { CurrentIndex = 0 } };
        for (int i = 0; i < places.Count; i++)
        {
            memory.Party.Members.Add(recs[i]);
            map.SetSlotCreature(i + 1, recs[i]);
            map.SetSlotPosition(i + 1, I(places[i][0]), I(places[i][1]));
            map.SetSlotSize(i + 1, I(places[i][2]));
        }
        map.SlotCount = places.Count + 1;
        map.Rebuild();
        Func<ushort, ushort> rng = s => roll(s);
        var fx = new EffectHandlers(rng) { Cotab = true, Cok = true };
        var spells = new FightSpells(Kit.Value.Spells, fx, rng) { Cotab = true, Cok = true };
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), rng,
            new EndActionsController(), map, fx) { Program = FightProgram.Cotab, Cok = true };
        fight.Spells = spells;
        spells.BindFight(fight);
        map.State = fight.State;
        fight.State.Current = recs[0];
        spells.Aim = (I(t.GetProperty("aim")[0]), I(t.GetProperty("aim")[1]));
        fx.CokEquipment = _ => new byte[]?[13];
        fx.Attach(fight);
        fx.SpellTable = Kit.Value.Spells;
        return new Setup { Recs = recs, Fx = fx, Spells = spells, Fight = fight, Map = map, Carrier = recs[I(t, "carrier")] };
    }

    private static void Check(int n, int least, List<string> fails)
    {
        Assert.True(n >= least, $"only {n} trials");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(10)));
    }

    /// <summary>15cd, 18b9 and 1c54: the calls in order; a scripted damage takes a creature out of play, so the in-play
    /// test is the one made at that creature's turn.</summary>
    [OracleTheory]
    [InlineData("15cd", 48)]
    [InlineData("18b9", 60)]
    [InlineData("1c54", 66)]
    public void Area_handlers_match_the_program(string kind, int id)
    {
        int n = 0, some = 0, wrapped = 0;
        var fails = new List<string>();
        foreach (var t in Trials(kind))
        {
            var dice = new Queue<int>(Calls(t, "dice").SelectMany(c => c[3].EnumerateArray().Select(I)));
            var saves = new Queue<int>(Calls(t, "save").Select(c => I(c[4])));
            var sides = new List<int>();
            var k = Lay(t, s =>
            {
                if (s == 20)
                    return (ushort)(saves.Count > 0 && saves.Dequeue() == 1 ? 19 : 0);
                sides.Add(s);
                return (ushort)(dice.Count > 0 ? dice.Dequeue() - 1 : 0);
            });
            foreach (var d in t.GetProperty("downed").EnumerateArray())
                k.Recs[I(d)].Record[0x189] = 0;
            var kills = new Queue<JsonElement>(t.GetProperty("kills").EnumerateArray());
            k.Fx.CokD4DamageTraced = true;
            var got = new List<string>();
            k.Fx.CokD4Trace = (name, who, a) =>
            {
                got.Add(name switch
                {
                    "line" => $"line {k.Of(who)} {Words[(string)a[0]]} {B(a[1])} {B(a[2])}",
                    "status" => $"status {k.Of(who)} {B(a[0])} {Words[(string)a[1]]}",
                    "end" => $"end {k.Of(who)}",
                    "throes" => name,
                    _ => $"{name} {k.Of(who)} " + string.Join(' ', a.Select(B)),
                });
                if (name == "damage" && kills.Count > 0 && kills.Dequeue() is { ValueKind: JsonValueKind.Number } v)
                    k.Recs[I(v)].Record[0x189] = 0;
            };
            k.Fx.CallHandler((byte)id, k.Carrier, new byte[EclCharacter.EffectRecordSize], I(t, "removed") != 0);

            var want = Calls(t).Where(c => c[0].GetString() != "dice").Select(Text).ToList();
            var wantSides = Calls(t, "dice").SelectMany(c => Enumerable.Repeat(I(c[2]), I(c[1]))).ToList();
            if (id == 48 && I(t.GetProperty("out"), "listed") == 0)
            {
                // Original bug (docs/re/original-bugs.md, "CoK id 48 empty list"): with nobody listed (mostly a carrier
                // on blocked terrain) count - 1 wraps to 255 and the loop runs over the stack. Ours: the
                // line only.
                Assert.True(want.Count > 250);
                want = want.Take(1).ToList();
                wantSides.Clear();
                wrapped++;
            }
            if (!want.SequenceEqual(got) || !wantSides.SequenceEqual(sides))
                fails.Add($"trial {n}:\n want {string.Join(" | ", want)} d {string.Join(",", wantSides)}\n got  {string.Join(" | ", got)} d {string.Join(",", sides)}");
            if (want.Any(s => s.StartsWith("damage")))
                some++;
            n++;
        }
        Assert.True(some >= 40, $"only {some} with damage");
        Assert.True(wrapped <= 4, $"{wrapped} trials with an empty list");
        Check(n, 120, fails);
    }

    [OracleFact]
    public void Death_throes_queue_1f97_matches_the_program()
    {
        int n = 0;
        var fails = new List<string>();
        foreach (var t in Trials("1f97"))
        {
            var k = Lay(t, _ => 0);
            for (int i = 0; i < I(t, "count"); i++)
                k.Fight.QueueCokDeathThroes(new EclCharacter(new byte[Rec], Rec, CreatureLayout.Cok));
            var c = k.Carrier;
            int before = c.Record[0x188];
            c.Record[0x189] = (byte)I(t, "inplay");
            c.Effects.Clear();
            c.Effects.Add([0x44, 0, 0, 0, 0, 0, 0, 0, 0]);

            k.Fx.CallHandler(68, c, c.Effects[0], false);

            var list = k.Fight.CokDeathThroes;
            string got = $"count {list.Count} status {c.Record[0x188]} removed {1 - c.Effects.Count} slots "
                + string.Join(",", list.Select((x, i) => (i, k.Of(x))).Where(p => p.Item2 >= 0));
            var o = t.GetProperty("out");
            var removes = Calls(t, "remove");
            Assert.All(removes, r => Assert.Equal($"remove {I(t, "carrier")} 68 0 0", Text(r)));
            string want = $"count {I(o, "count")} status {I(o, "status")} removed {removes.Count} slots "
                + string.Join(",", o.GetProperty("slots").EnumerateArray().Select(s => (I(s[0]), I(s[1]))));
            if (got != want)
                fails.Add($"trial {n} ({before}): {got} vs {want}");
            n++;
        }
        Check(n, 80, fails);
    }

    [OracleFact]
    public void Berserk_34f9_matches_the_program()
    {
        int n = 0;
        var fails = new List<string>();
        foreach (var t in Trials("34f9"))
        {
            var o = t.GetProperty("out");
            bool removed = I(t, "removed") != 0;
            if (!removed && I(o, "listed") < 2)
                continue; // the second entry is an older search's (machine residue, rule (b))
            var k = Lay(t, _ => 0);
            var c = k.Carrier;
            c.Record[0xE7] = (byte)I(t, "npc");
            byte[] node = [107, 0, 0, (byte)I(t, "param"), 1, 0, 0, 0, 0];

            k.Fx.CallHandler(107, c, node, removed);

            string got = $"npc {c.Record[0xE7]} side {c.Record[0x18A]} auto {c.Record[0x18B]}" + (removed ? "" : $" other {k.Of(k.Fight.Record(c).Other)}");
            string want = $"npc {I(o, "npc")} side {I(o, "side")} auto {I(o, "auto")}" + (removed ? "" : $" other {I(o, "other")}");
            if (got != want)
                fails.Add($"trial {n} removed {removed}: {got} vs {want}");
            n++;
        }
        Check(n, 150, fails);
    }

    [OracleFact]
    public void Weapon_blow_0208_matches_the_program()
    {
        int n = 0, near = 0;
        var fails = new List<string>();
        foreach (var t in Trials("0208"))
        {
            var dice = new Queue<int>(Calls(t, "dice").SelectMany(c => c[3].EnumerateArray().Select(I)));
            var sides = new List<int>();
            var k = Lay(t, s => { sides.Add(s); return (ushort)(dice.Count > 0 ? dice.Dequeue() - 1 : 0); });
            var c = k.Carrier;
            Convert.FromHexString(t.GetProperty("rec").GetString()!).CopyTo(c.Record, 0);
            c.Effects.Clear();
            var weapon = t.GetProperty("weapon").GetString() is { } w ? Convert.FromHexString(w) : null;
            k.Fx.CokWeapon = who => ReferenceEquals(who, c) ? weapon : null;
            k.Fight.Record(c).Other = k.Recs[I(t, "other")];

            k.Fx.CallHandler(7, c, new byte[EclCharacter.EffectRecordSize], false);

            var o = t.GetProperty("out");
            var want = Calls(t, "dice").Select(d => I(d[2])).ToList();
            // no weapon: the program adds a stack byte never set (original bug, fixed: docs/re/original-bugs.md)
            bool same = weapon is null || k.Fight.State.PendingDamage == I(o, "damage");
            if (!same || c.Record[0x18C] != I(o, "thac0") || !want.SequenceEqual(sides))
                fails.Add($"trial {n}: damage {k.Fight.State.PendingDamage} thac0 {c.Record[0x18C]} d{string.Join(",", sides)} vs {o}");
            if (want[0] == 6)
                near++;
            n++;
        }
        Assert.True(near is >= 40 and <= 210, $"{near} near");
        Check(n, 250, fails);
    }

    [OracleFact]
    public void Element_guard_176b_matches_the_program()
    {
        int n = 0;
        var fails = new List<string>();
        foreach (var t in Trials("176b"))
        {
            var k = Lay(t, _ => 0);
            k.Fight.State.DamageFlags = (byte)I(t, "flags");
            // the program tests DS:5885, the "game saved" flag, for the save's result (original bug, fixed: the save's
            // own cell; docs/re/original-bugs.md): the same truth table
            k.Fx.Cells.SaveSucceeded = (byte)I(t, "game_saved");
            k.Fight.State.PendingDamage = (byte)I(t.GetProperty("before")[0]);
            k.Fx.Cells.SaveRoll = (byte)I(t.GetProperty("before")[1]);

            k.Fx.CallHandler(54, k.Carrier, new byte[EclCharacter.EffectRecordSize], false);

            var o = t.GetProperty("out");
            if (k.Fight.State.PendingDamage != I(o, "damage") || k.Fx.Cells.SaveRoll != I(o, "roll"))
                fails.Add($"trial {n} flags {I(t, "flags")}: {k.Fight.State.PendingDamage} {k.Fx.Cells.SaveRoll} vs {o}");
            n++;
        }
        Check(n, 60, fails);
    }

    [OracleFact]
    public void Missile_dodge_1330_matches_the_program()
    {
        int n = 0, dodged = 0;
        var fails = new List<string>();
        foreach (var t in Trials("1330"))
        {
            var rolls = new Queue<int>(Calls(t, "roll").Select(r => I(r[3])));
            var got = new List<string>();
            var k = Lay(t, s =>
            {
                int r = rolls.Count > 0 ? rolls.Dequeue() : 1;
                got.Add($"roll 1 {s} {r}");
                return (ushort)(r - 1);
            });
            var slots = new byte[]?[13];
            slots[0] = t.GetProperty("weapon").GetString() is { } w ? Convert.FromHexString(w) : null;
            k.Fx.CokEquipment = c => ReferenceEquals(c, k.Recs[0]) ? slots : new byte[]?[13];
            k.Fx.Event += (c, ev) => got.Add(ev == EffectEvent.MissileDodged ? $"line {k.Of(c)} Avoids it 10 1" : ev.ToString());
            var f = k.Fight.State;
            f.PendingDamage = (byte)I(t.GetProperty("before")[0]);
            f.AttackRoll = (sbyte)(byte)I(t.GetProperty("before")[1]);
            f.HitsMade[1] = (byte)I(t, "hits");

            k.Fx.CokDodgeMissile(k.Carrier, (byte)I(t, "chance"));

            var o = t.GetProperty("out");
            var want = Calls(t).Select(Text).ToList();
            string res = $"{f.PendingDamage} {(byte)f.AttackRoll} {f.HitsMade[1]}", wantRes = $"{I(o, "damage")} {I(o, "roll")} {I(o, "hits")}";
            if (!want.SequenceEqual(got) || res != wantRes)
                fails.Add($"trial {n}: {string.Join(" | ", got)} {res} vs {string.Join(" | ", want)} {wantRes}");
            if (want.Count > 1)
                dodged++;
            n++;
        }
        Assert.True(dodged >= 15, $"only {dodged} dodged");
        Check(n, 160, fails);
    }

    [OracleFact]
    public void Add_unless_locked_00ba_matches_the_program()
    {
        int n = 0;
        foreach (var t in Trials("00ba"))
        {
            var k = Lay(t, _ => 0);
            var a = t.GetProperty("args");
            foreach (var r in k.Recs)
                r.Effects.Clear();
            k.Fx.Cells.Lock = (byte)I(t, "lock");
            bool ret = k.Fx.CokAddEffectIfNoLock(k.Carrier, (byte)I(a[0]), (byte)I(a[1]), (ushort)I(a[2]));
            var got = k.Recs.SelectMany(r => r.Effects.Select(e => $"adds {k.Of(r)} {e[0]} {e[1] | e[2] << 8} {e[3]} {e[4]}"));
            Assert.Equal(Calls(t).Select(Text), got);
            Assert.Equal(I(t.GetProperty("out"), "ret") != 0, ret);
            n++;
        }
        Assert.True(n >= 40);
    }

    [OracleFact]
    public void Distance_2888_matches_the_program()
    {
        int n = 0;
        var fails = new List<string>();
        var seen = new HashSet<int>();
        foreach (var t in Trials("2888"))
        {
            var k = Lay(t, _ => 0);
            int got = (byte)k.Map.Distance(k.Carrier, k.Recs[I(t, "other")]), want = I(t.GetProperty("out"), "distance");
            seen.Add(want);
            if (got != want)
                fails.Add($"trial {n} {t.GetProperty("places")} {I(t, "carrier")} to {I(t, "other")}: {got} vs {want}");
            n++;
        }
        Assert.True(seen.Count >= 5, string.Join(",", seen));
        Check(n, 250, fails);
    }

    /// <summary>39bb: the creature struck, the save's type (every other type gives the other result), the damage halved
    /// on a save, and the rebound.</summary>
    [OracleFact]
    public void Bolt_hit_39bb_matches_the_program()
    {
        int n = 0, struck = 0, rebounds = 0;
        var fails = new List<string>();
        foreach (var t in Trials("39bb"))
        {
            var save = Calls(t, "save").FirstOrDefault();
            var damage = Calls(t, "damage").FirstOrDefault();
            bool saved = save is not null && I(save[4]) != 0;
            var k = Lay(t, _ => 9); // the save's d20: 10
            foreach (var r in k.Recs)
            {
                r.Hp = 200;
                for (int s = 0; s < 5; s++)
                    r[CreatureField.Saves + s] = (byte)(s == I(t, "type") == saved ? 1 : 99);
            }
            k.Fight.Memory.StoreRaw( FightSpells.CotabFireballRangeCell, (ushort)I(t, "cell4BE6"));
            bool rebound = I(t, "rebound") != 0;

            k.Spells.CotabBoltHit(ref rebound, I(t, "last"), I(t, "type"), (byte)I(t, "damage"), I(t, "x"), I(t, "y"));

            string got = $"rebound {rebound} hp " + string.Join(",", k.Recs.Select(r => r.Hp));
            int[] hp = k.Recs.Select(_ => 200).ToArray();
            if (damage is not null)
            {
                struck++;
                Assert.Equal((2, saved ? 1 : 0, I(t, "damage")), (I(damage[3]), I(damage[4]), I(damage[2])));
                Assert.Equal((I(t, "type"), 0, I(damage[1])), (I(save![2]), I(save[3]), I(save[1])));
                hp[I(damage[1])] -= saved ? I(t, "damage") / 2 : I(t, "damage");
            }
            bool wr = I(t.GetProperty("out"), "rebound") != 0;
            rebounds += wr ? 1 : 0;
            string want = $"rebound {wr} hp " + string.Join(",", hp);
            if (got != want)
                fails.Add($"trial {n}: {got} vs {want}");
            n++;
        }
        Assert.True(struck >= 80 && rebounds >= 10, $"{struck} struck, {rebounds} rebounds");
        Check(n, 250, fails);
    }

    /// <summary>320f and the handler 26a5 (a d20 of 1 casts it with the spell, list and aim as they stand): the rolls,
    /// the effects removed, the texts, the clouds tried and the redraws.</summary>
    [OracleTheory]
    [InlineData("320f", 250)]
    [InlineData("26a5", 80)]
    public void Dispel_magic_matches_the_program(string kind, int least)
    {
        int n = 0, gone = 0, tried = 0;
        var fails = new List<string>();
        foreach (var t in Trials(kind))
        {
            var rolls = new Queue<int>(Calls(t, "roll").Select(r => I(r[3])));
            var got = new List<string>();
            var k = Lay(t, s =>
            {
                int r = rolls.Count > 0 ? rolls.Dequeue() : 1;
                got.Add($"roll 1 {s} {r}");
                return (ushort)(r - 1);
            });
            var nodes = new List<byte[]>();
            for (int i = 0; i < k.Recs.Length; i++)
            {
                var lv = t.GetProperty("levels")[i];
                Convert.FromHexString(lv[0].GetString()!).CopyTo(k.Recs[i].Record, 0xF9);
                k.Recs[i].Record[0x5A] = (byte)I(lv[1]);
                k.Recs[i].Record[0xD7] = (byte)I(lv[2]);
                k.Recs[i].Effects.Clear();
                foreach (var e in t.GetProperty("effects")[i].EnumerateArray())
                {
                    byte[] node = [(byte)I(e[0]), 0, 0, (byte)I(e[1]), (byte)I(e[2]), 0, 0, 0, 0];
                    nodes.Add(node);
                    k.Recs[i].Effects.Add(node);
                }
            }
            foreach (var cl in t.GetProperty("clouds").EnumerateArray())
                k.Fx.CotabClouds.Add(new CotabCloud
                    { Caster = k.Recs[I(cl[0])], X = I(cl[1]), Y = I(cl[2]), Index = I(cl[3]), DispelTried = I(cl[4]) != 0 });
            var clouds = k.Fx.CotabClouds.ToList();
            k.Spells.Targets.Clear();
            k.Spells.Targets.AddRange(t.GetProperty("listed").EnumerateArray().Select(e => (EclCharacter?)k.Recs[I(e)]));
            k.Fx.Cells.Spell = (byte)I(t, "spell");
            if (kind == "320f")
                k.Fx.HandlersObservedOnly = true;
            else
                k.Fx.NestedHandlersObservedOnly = true;
            k.Fx.HandlerObserver = (id, _, node, removed) =>
            {
                if (id != 74)
                    got.Add($"handler {id} {nodes.IndexOf(node!)} {(removed ? 1 : 0)}");
            };
            k.Fx.RecalcObserver = (mode, who) => got.Add($"recount {mode} {k.Of(who)}");
            k.Fx.CotabRecalcObservedOnly = true;
            k.Fx.Leaving = (_, node, _) => got.Add($"freemem 9 {nodes.IndexOf(node)}");
            k.Spells.Event += (c, _, ev) => got.Add(ev == EffectEvent.SpellMagicDispelled ? $"message {k.Of(c)}" : ev.ToString());
            k.Spells.CokDispelRedrawSeen = (_, _) => got.Add("redraw 8 3");

            if (kind == "320f")
                k.Spells.CokDispelFromEffect();
            else
                k.Fx.CallHandler(74, k.Carrier, new byte[EclCharacter.EffectRecordSize], false);

            var o = t.GetProperty("out");
            var want = Calls(t).Select(Text).ToList();
            if (clouds.Count == 0) // the program redraws for a cloud's terrain square even with no cloud there: drawing only
                want.RemoveAll(w => w.StartsWith("redraw"));
            string res = "left " + string.Join(",", k.Recs.SelectMany(r => r.Effects.Select(e => nodes.IndexOf(e))))
                + " tried " + string.Join(",", clouds.Select(c => c.DispelTried ? 1 : 0));
            string wantRes = "left " + string.Join(",", o.GetProperty("left").EnumerateArray().Select(I))
                + " tried " + string.Join(",", o.GetProperty("tried").EnumerateArray().Select(I));
            if (!want.SequenceEqual(got) || res != wantRes)
                fails.Add($"trial {n} spell {I(t, "spell")}:\n want {string.Join(" | ", want)} {wantRes}\n got  {string.Join(" | ", got)} {res}");
            gone += want.Any(s => s.StartsWith("freemem")) ? 1 : 0;
            tried += want.Any(s => s.StartsWith("redraw")) ? 1 : 0;
            n++;
        }
        Assert.True(gone >= 20 && tried >= 20, $"{gone} with a removal, {tried} with a cloud's square");
        Check(n, least, fails);
    }

    /// <summary>The kit's own fight, nothing recalculated by the test: the fight start fills every combatant's weapon
    /// slot (+0x147), and id 41, the program's one caller of 1330 (tpov_0065:1412), dodges a plain weapon from afar.</summary>
    [CokFact]
    public void Id_41_dodges_in_a_fight_the_kit_starts()
    {
        int armed = 0, monstersArmed = 0, dodged = 0;
        foreach (int monster in new[] { 1, 4, 9, 11 })
        {
            var f = new CokFightFixture(monster, count: 2, distance: 3);
            var fight = f.Create();
            var fx = Assert.IsType<EffectHandlers>(fight.Effects);
            foreach (var a in f.Party.Concat(f.Monsters))
            {
                var scan = FightRules.Equipment(a, fight.Items)[FightRules.SlotWeapon];
                var slot = fx.CokEquipment!(a)[0];
                Assert.True(ReferenceEquals(scan, slot), $"monster {monster}, {a.Name}: the slot is not the readied weapon");
                if (scan is null)
                    continue;
                armed++;
                monstersArmed += f.Monsters.Contains(a) ? 1 : 0;
                if (fx.CokMissileOf(a)![0x32] != 0)
                    continue;
                var c = (f.Party.Contains(a) ? f.Monsters : f.Party).First();
                fight.State.Current = a;
                fight.State.PendingDamage = 9;
                fx.CallHandler(41, c, new byte[EclCharacter.EffectRecordSize], false);
                bool far = fight.Geometry.Distance(a, c) > 1;
                Assert.Equal(far ? 0 : 9, fight.State.PendingDamage);
                dodged += far ? 1 : 0;
            }
        }
        Assert.True(armed > 0 && monstersArmed > 0 && dodged > 0, $"{armed} armed, {monstersArmed} monsters, {dodged} dodged");
    }

    /// <summary>The table's builders tpov_0065:38ea / tpov_00ba:58ed fill 120 entries (addresses:
    /// <see cref="CokDispatchTests"/>): every id runs a port, none a "missing" or "not ported" fallback.</summary>
    [OracleFact]
    public void Every_table_entry_runs_a_port()
    {
        var t = Trials("15cd").First(t => t.GetProperty("places").GetArrayLength() >= 4);
        var bad = new List<string>();
        for (int id = 1; id <= 120; id++)
            foreach (bool removed in new[] { false, true })
            {
                var k = Lay(t, _ => 0);
                foreach (var r in k.Recs)
                    r.Hp = r[CreatureField.HpMax] = 50;
                k.Fight.Record(k.Carrier).Other = k.Recs[1];
                var node = new byte[0x40];
                node[0] = (byte)id;
                k.Fx.CallHandler((byte)id, k.Carrier, node, removed);
                bad.AddRange(k.Fx.Diagnostics.Concat(k.Spells.Diagnostics).Select(d => $"{id} {removed}: {d}"));
            }
        Assert.DoesNotContain(bad, d => d.Contains("Missing") || d.Contains("not ported") || d.Contains("not modelled") || d.Contains("outside the table"));
    }
}
