using System.Linq;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Data.Cok;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>CoK's blow weapon tpov_0065:13a9, the handlers tpov_0065:1dc5 (id 67, loses weapon) and :23a4 (id 71,
/// reflects the spell) and the effect removal tpov_00db:01e9 against the program on made-up combat maps
/// (tools/scripts/cok_effects_d8_oracle.py; docs/re/cok-effects.md section 2).</summary>
public class CokEffectsD8Tests
{
    private static readonly string? File_ = CokOracleTests.Find("effects_d8.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/effects_d8.json";
            else if (!CokData.Present)
                Skip = CokData.SkipReason;
        }
    }

    private static readonly Lazy<JsonElement> Root = new(() => JsonDocument.Parse(File.ReadAllText(File_!)).RootElement);
    private static readonly Lazy<FightKit> Kit = new(() => CokFight.Kit(CokData.Open())!);

    private static readonly Dictionary<string, string> Words = new()
    {
        [CokEffectTexts.LosesWeapon] = "loses his weapon",
        [CokEffectTexts.Reflects] = "reflects the spell",
    };

    private static int B(object o) => o is bool b ? (b ? 1 : 0) : Convert.ToInt32(o);

    private static IEnumerable<JsonElement> Trials(string kind) =>
        Root.Value.GetProperty("trials").EnumerateArray().Where(t => t.GetProperty("kind").GetString() == kind);

    private static string Want(JsonElement call, params string[] drop)
    {
        var s = call.EnumerateArray().Select(e => e.ValueKind == JsonValueKind.String ? e.GetString()! : e.ToString()).ToArray();
        return drop.Contains(s[0]) ? "" : string.Join(' ', s);
    }

    private sealed class Setup
    {
        public required EclCharacter[] Recs;
        public required EffectHandlers Fx;
        public required FightSpells Spells;
        public required Fight Fight;
        public required byte[]?[] Items;
    }

    /// <summary>The case's arena, records and slots (record 0 the current creature in slot 1), the striker's weapon
    /// and ammunition (items 0..2 in slots +0x147, +0x173, +0x177) and their item-table bytes.</summary>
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
        var table = new BaseItemTable(new byte[16 * 128]);
        var items = new byte[]?[3];
        if (t.TryGetProperty("items", out var its))
        {
            var flags = t.GetProperty("flags").EnumerateArray().ToArray();
            int k = 0;
            foreach (var it in its.EnumerateArray())
            {
                if (it.ValueKind == JsonValueKind.String)
                {
                    items[k] = Convert.FromHexString(it.GetString()!);
                    table.Set(items[k]![0x2E], 14, (byte)flags[k].GetInt32());
                    recs[0].Items.Add(items[k]!);
                }
                k++;
            }
        }
        Func<ushort, ushort> rng = s => roll(s);
        var fx = new EffectHandlers(rng) { Cotab = true, Cok = true };
        var spells = new FightSpells(Kit.Value.Spells, fx, rng) { Cotab = true, Cok = true };
        var fight = new Fight(memory, new EncounterState(), table, rng, new EndActionsController(), map, fx)
            { Program = FightProgram.Cotab, Cok = true };
        fight.Spells = spells;
        map.State = fight.State;
        fight.State.Current = recs[0];
        var eq = new byte[]?[13];
        eq[0] = items[0];
        eq[11] = items[1];
        eq[12] = items[2];
        fx.CokEquipment = c => ReferenceEquals(c, recs[0]) ? eq : new byte[]?[13];
        fx.Attach(fight);
        fx.SpellTable = Kit.Value.Spells;
        return new Setup { Recs = recs, Fx = fx, Spells = spells, Fight = fight, Items = items };
    }

    private static int ItemIndex(Setup k, byte[]? w) => w is null ? -1 : Array.FindIndex(k.Items, i => ReferenceEquals(i, w));

    private static string Got(Setup k, string name, EclCharacter? who, object[] a)
    {
        int w = who is null ? -1 : Array.IndexOf(k.Recs, who);
        return name switch
        {
            "line" => $"line {w} {Words[(string)a[0]]} {B(a[1])} {B(a[2])}",
            "unready" => $"unready {ItemIndex(k, (byte[])a[0])}",
            "unlink" => $"unlink {ItemIndex(k, (byte[])a[0])} {w}",
            _ => $"{name} " + string.Join(' ', a.Select(B)),
        };
    }

    [OracleFact]
    public void Blow_weapon_13a9_matches_the_program()
    {
        int n = 0;
        var fails = new List<string>();
        foreach (var t in Trials("13a9"))
        {
            var k = Lay(t, _ => 0);
            var got = ItemIndex(k, k.Fx.CokMissileOf(k.Recs[0]));
            var o = t.GetProperty("out").GetProperty("item");
            int want = o.ValueKind == JsonValueKind.Null ? -1 : o.GetInt32();
            if (got != want)
                fails.Add($"trial {n} flags {t.GetProperty("flags")}: {got} vs {want}");
            n++;
        }
        Assert.True(n >= 150, $"only {n} trials");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(20)));
    }

    [OracleFact]
    public void Loses_weapon_1dc5_matches_the_program()
    {
        int n = 0, disarmed = 0;
        var fails = new List<string>();
        foreach (var t in Trials("1dc5"))
        {
            int rolls = 0;
            int roll = t.GetProperty("roll").GetInt32();
            var k = Lay(t, s => { rolls++; return (ushort)(s == 20 ? roll - 1 : 0); });
            k.Recs[0].Record[0x17] = (byte)t.GetProperty("dex").GetInt32();
            k.Fx.Cells.Spell = (byte)t.GetProperty("spell").GetInt32();
            k.Fx.CokInDeathThroes = t.GetProperty("throes").GetInt32() != 0;
            int n0 = k.Recs.Length;
            if (t.GetProperty("held").GetString() is { } held)
                k.Fight.Encounter.CokHeldItems.Add((k.Recs[2 % n0], Convert.FromHexString(held)));
            k.Fx.CokD8UnreadyTraced = true;
            var got = new List<string>();
            k.Fx.CokD4Trace = (name, who, a) => got.Add(Got(k, name, who, a));
            var carrier = k.Recs[t.GetProperty("carrier").GetInt32()];

            k.Fx.CallHandler(67, carrier, new byte[EclCharacter.EffectRecordSize], false);

            var outObj = t.GetProperty("out");
            var want = outObj.GetProperty("calls").EnumerateArray().Select(c => Want(c, "roll", "getmem")).Where(s => s != "").ToList();
            string res = $"rolls {rolls} weapon {ItemIndex(k, k.Fx.CokEquipment!(k.Recs[0])[0])} held "
                + string.Join(",", k.Fight.Encounter.CokHeldItems.Select(h => Convert.ToHexString(h.Item).ToLowerInvariant() + ":" + Array.IndexOf(k.Recs, h.Owner)));
            var ow = outObj.GetProperty("weapon");
            string wantRes = $"rolls 1 weapon {(ow.ValueKind == JsonValueKind.Null ? -1 : ow.GetInt32())} held "
                + string.Join(",", outObj.GetProperty("held").EnumerateArray().Select(h => h[0].GetString() + ":" + h[1].GetInt32()));
            if (!want.SequenceEqual(got) || res != wantRes)
                fails.Add($"trial {n}:\n want {string.Join(" | ", want)} {wantRes}\n got  {string.Join(" | ", got)} {res}");
            if (want.Any(s => s.StartsWith("unlink")))
                disarmed++;
            n++;
        }
        Assert.True(n >= 250 && disarmed >= 5, $"only {n} trials, {disarmed} disarmed");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(10)));
    }

    [OracleFact]
    public void Reflects_23a4_matches_the_program()
    {
        int n = 0, reflected = 0;
        var fails = new List<string>();
        foreach (var t in Trials("23a4"))
        {
            int rolls = 0;
            int roll = t.GetProperty("roll").GetInt32();
            var k = Lay(t, s => { rolls++; return (ushort)(s == 10 ? roll - 1 : 0); });
            int spell = t.GetProperty("spell").GetInt32();
            k.Fx.Cells.Spell = (byte)spell;
            Assert.Equal(t.GetProperty("area").GetInt32(), Kit.Value.Spells[spell].Area);
            var listed = t.GetProperty("listed").EnumerateArray().Select(e => (EclCharacter?)k.Recs[e.GetInt32()]).ToList();
            k.Spells.Targets.Clear();
            k.Spells.Targets.AddRange(listed);
            k.Spells.Aim = (0x77, 0x77);
            var got = new List<string>();
            k.Fx.CokD4Trace = (name, who, a) => got.Add(Got(k, name, who, a));
            var carrier = k.Recs[t.GetProperty("carrier").GetInt32()];

            var flights = new List<FlightAnimation>();
            k.Fight.State.Flight = flights.Add;

            var cell = k.Fx.CokCallHandlerVar(71, carrier, new byte[EclCharacter.EffectRecordSize], false);

            // the bolt tpov_00e6:1ba6(0x1E, 1, carrier's square, the new first target's square): COMSPR 5's first picture
            if (ReferenceEquals(cell, carrier) || k.Spells.Targets.Count == 0)
                Assert.Empty(flights);
            else
            {
                var bolt = Assert.Single(flights);
                var (from, to) = (t.GetProperty("places")[t.GetProperty("carrier").GetInt32()], t.GetProperty("places")[Array.IndexOf(k.Recs, k.Spells.Targets[0])]);
                Assert.Equal((from[0].GetInt32(), from[1].GetInt32(), to[0].GetInt32(), to[1].GetInt32()), (bolt.FromX, bolt.FromY, bolt.ToX, bolt.ToY));
                Assert.Equal(30, bolt.DelayMs);
                Assert.Equal([new FlightFrame(5, false, false)], bolt.Frames);
            }

            var outObj = t.GetProperty("out");
            var want = outObj.GetProperty("calls").EnumerateArray().Select(c => Want(c, "roll")).Where(s => s != "").ToList();
            var aim = outObj.GetProperty("aim");
            // the caller's creature variable (the program's var parameter): the caster after a reflection
            string res = $"rolls {rolls} listed {string.Join(",", k.Spells.Targets.Select(c => Array.IndexOf(k.Recs, c)))} aim {k.Spells.Aim.X},{k.Spells.Aim.Y} cell {Array.IndexOf(k.Recs, cell)}";
            string wantRes = $"rolls 1 listed {string.Join(",", outObj.GetProperty("listed").EnumerateArray().Select(e => e.GetInt32()))} aim {aim[0]},{aim[1]} cell {outObj.GetProperty("cell")}";
            if (!want.SequenceEqual(got) || res != wantRes)
                fails.Add($"trial {n} spell {spell}:\n want {string.Join(" | ", want)} {wantRes}\n got  {string.Join(" | ", got)} {res}");
            if (want.Count > 0)
                reflected++;
            n++;
        }
        Assert.True(n >= 120 && reflected >= 30, $"only {n} trials, {reflected} reflected");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(10)));
    }

    /// <summary>s221 S4: in play the handler runs inside the damage's class 6 (tpov_00db:1db7 passes the address of its
    /// creature parameter through tpov_00db:057c): a reflection turns the damage onto the caster.</summary>
    [OracleFact]
    public void Reflected_damage_lands_on_the_caster()
    {
        var t = Trials("23a4").First(t => t.GetProperty("out").GetProperty("cell").GetInt32() != t.GetProperty("carrier").GetInt32());
        int roll = t.GetProperty("roll").GetInt32();
        var k = Lay(t, s => (ushort)(s == 10 ? roll - 1 : 0));
        k.Fx.Cells.Spell = (byte)t.GetProperty("spell").GetInt32();
        k.Spells.Targets.Clear();
        k.Spells.Targets.AddRange(t.GetProperty("listed").EnumerateArray().Select(e => (EclCharacter?)k.Recs[e.GetInt32()]));
        var carrier = k.Recs[t.GetProperty("carrier").GetInt32()];
        var caster = k.Recs[t.GetProperty("out").GetProperty("cell").GetInt32()];
        foreach (var r in k.Recs)
        {
            r.Effects.Clear();
            r.Record[EffectHandlers.CokMagicResistanceField] = 0;
            r.Hp = 50;
        }
        carrier.Effects.Add([0x47, 0, 0, 0, 0, 0, 0, 0, 0]);

        k.Fx.NonWeaponDamage(carrier, 7, 0, saved: false);

        Assert.Equal(50, carrier.Hp);
        Assert.Equal(43, caster.Hp);
    }

    [OracleFact]
    public void Remove_01e9_matches_the_program()
    {
        int n = 0;
        var fails = new List<string>();
        foreach (var t in Trials("01e9"))
        {
            var recs = t.GetProperty("recs").EnumerateArray()
                .Select(r => new EclCharacter(Convert.FromHexString(r.GetString()!), 0x199, CreatureLayout.Cok)).ToArray();
            var c = recs[t.GetProperty("who").GetInt32()];
            c.Effects.Clear();
            var nodes = new List<byte[]>();
            foreach (var e in t.GetProperty("chain").EnumerateArray())
            {
                var node = new byte[EclCharacter.EffectRecordSize];
                node[0] = (byte)e[0].GetInt32();
                node[4] = (byte)e[1].GetInt32();
                nodes.Add(node);
                c.Effects.Add(node);
            }
            var fx = new EffectHandlers(_ => 0) { Cotab = true, Cok = true, HandlersObservedOnly = true };
            var got = new List<string>();
            fx.HandlerObserver = (id, who, node, removed) => got.Add($"handler {id} {nodes.IndexOf(node!)} {(removed ? 1 : 0)}");
            fx.RecalcObserver = (mode, who) => got.Add($"recount {mode} {Array.IndexOf(recs, who)}");
            fx.CotabRecalcObservedOnly = true;
            var before = c.Effects.ToList();

            fx.RemoveEffect(c, (byte)t.GetProperty("id").GetInt32());

            int gone = before.FindIndex(e => !c.Effects.Contains(e));
            if (gone >= 0)
                got.Insert(got.FindIndex(s => s.StartsWith("recount")) is int r and >= 0 ? r : got.Count, $"freemem 9 {gone}");
            var outObj = t.GetProperty("out");
            var want = outObj.GetProperty("calls").EnumerateArray().Select(x => Want(x)).ToList();
            string left = string.Join(",", c.Effects.Select(e => nodes.IndexOf(e)));
            string wantLeft = string.Join(",", outObj.GetProperty("left").EnumerateArray().Select(e => e.GetInt32()));
            if (!want.SequenceEqual(got) || left != wantLeft)
                fails.Add($"trial {n}:\n want {string.Join(" | ", want)} left {wantLeft}\n got  {string.Join(" | ", got)} left {left}");
            n++;
        }
        Assert.True(n >= 150, $"only {n} trials");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(10)));
    }
}
