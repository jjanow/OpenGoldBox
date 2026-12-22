using System.Linq;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cok;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's <c>tpov_0088</c> routines around the attack and the computer's cast against the program itself
/// (tools/scripts/cok_h_oracle.py, private fixture <c>cok/program-v1.2/h_attack_pick.json</c>): the attacks left
/// <c>:0e80</c>, the round start <c>:0000</c>, the cure target <c>:1eed</c>, the computer's aim <c>:210b</c> inside the
/// target pick <c>:2337</c>, and the hit <c>:033e</c>, on random records and made-up combat maps.
/// </summary>
public class CokSpellPickProgramTests
{
    private static readonly string? File_ = CokOracleTests.Find("h_attack_pick.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/h_attack_pick.json";
            else if (!CokData.Present)
                Skip = CokData.SkipReason;
        }
    }

    private static readonly Lazy<JsonElement> Root = new(() => JsonDocument.Parse(File.ReadAllText(File_!)).RootElement);
    private static readonly Lazy<FightKit> Kit = new(() => CokFight.Kit(CokData.Open())!);
    internal static SpellTable RealSpells => Kit.Value.Spells;

    private static int[] Ints(JsonElement e) => e.EnumerateArray().Select(x => x.GetInt32()).ToArray();
    private static byte[] Hex(JsonElement e) => Convert.FromHexString(e.GetString()!);
    private static string Hex(byte[] b) => Convert.ToHexString(b).ToLowerInvariant();
    private static List<string> Log(JsonElement c) => c.GetProperty("log").EnumerateArray()
        .Select(l => string.Join(" ", l.EnumerateArray().Select(x => x.ToString()))).ToList();

    /// <summary>Logs every trigger; 0x12 adds the case's bump to the rate, 0x0D sets status and in play when asked.</summary>
    private sealed class Recorder(List<string> log, int bump, byte[]? zero) : IFightEffects
    {
        public List<EclCharacter> Recs = [];

        public void Trigger(int trigger, EclCharacter c, FightState fight)
        {
            log.Add($"trig {Recs.FindIndex(x => ReferenceEquals(x, c))} {trigger}");
            if (trigger == FightRules.TriggerRate)
                fight.RateX2 = (byte)(fight.RateX2 + bump);
            else if (trigger == FightRules.TriggerHpZero && zero is not null)
                (c[FightRules.Status], c[FightRules.InPlay]) = (zero[0], zero[1]);
        }

        public void Removed(EclCharacter c, byte[] effect) { }
    }

    private static EclCharacter Creature(byte[]? record = null) => new(record ?? new byte[0x199], 0x199, CreatureLayout.Cok);

    /// <summary>The readied items of a case and their item table rows (types 2, 0x1E arrows and 0x0C bolts).</summary>
    private static byte[] Items(JsonElement c, EclCharacter who)
    {
        var table = new byte[16 * 256];
        int k = 0;
        foreach (var it in c.GetProperty("items").EnumerateArray())
        {
            Hex(it[0]).CopyTo(table, 16 * new[] { 2, 0x1E, 0x0C }[k++]);
            if (it[1].ValueKind != JsonValueKind.Null)
                who.Items.Add(Hex(it[1]));
        }
        return table;
    }

    /// <summary>The fight; CoK's arrow and bolt types are SotSB's (0x1E / 0x0C, CokRecalc).</summary>
    private static Fight Fight_(List<EclCharacter> recs, byte[] table, Func<ushort, ushort> rng, CombatMap map, IFightEffects fx)
    {
        var memory = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty { CurrentIndex = 0 } };
        memory.Party.Members.AddRange(recs);
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable(table).WithCokTypes(), rng, new EndActionsController(), map, fx)
        { Program = FightProgram.Cotab, Cok = true };
        map.State = fight.State;
        fight.State.Current = recs[0];
        return fight;
    }

    private static CombatMap Scene(JsonElement c, List<EclCharacter> recs)
    {
        var map = new CombatMap(Kit.Value.Tables) { Cok = true };
        Hex(c.GetProperty("cells")).CopyTo(map.Arena.Bytes, CombatArena.HeaderSize);
        var places = c.GetProperty("places").EnumerateArray().Select(Ints).ToList();
        for (int i = 0; i < places.Count; i++)
        {
            map.SetSlotCreature(i + 1, recs[i]);
            map.SetSlotPosition(i + 1, places[i][0], places[i][1]);
            map.SetSlotSize(i + 1, places[i][2]);
        }
        map.SlotCount = places.Count + 1;
        map.Rebuild();
        return map;
    }

    private static void Done(List<string> fails, int n, int least)
    {
        Assert.True(n >= least, $"only {n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differences in {n} cases:\n" + string.Join("\n", fails.Take(20)));
    }

    [OracleFact]
    public void Attacks_left_0e80_match_the_program()
    {
        var fails = new List<string>();
        int n = 0, ranged = 0;
        foreach (var c in Root.Value.GetProperty("recalc").EnumerateArray())
        {
            n++;
            var who = Creature(Hex(c.GetProperty("rec")));
            var log = new List<string>();
            var fx = new Recorder(log, c.GetProperty("bump").GetInt32(), null) { Recs = [who] };
            var items = new BaseItemTable(Items(c, who)).WithCokTypes();
            var state = new FightState { RoundCounter = (byte)c.GetProperty("round").GetInt32(), CalculatingMovement = true };
            var rec = new CombatRecord();
            Hex(c.GetProperty("combat")).CopyTo(rec.Bytes, 0);
            ranged += FightRules.HasRangedWeapon(who, items) && FightRules.FindRangedAmmo(who, items, out _) ? 1 : 0;
            FightRules.RecalcAttacksLeft(who, rec, items, state, fx, cotab: true);
            string got = $"{who[CreatureField.Attacks]} rate {state.RateX2} moving {(state.CalculatingMovement ? 1 : 0)} {string.Join(";", log)}";
            string want = $"{c.GetProperty("attacks")} rate {c.GetProperty("rate")} moving {c.GetProperty("moving")} {string.Join(";", Log(c))}";
            if (got != want)
                fails.Add($"case {n}: {got} != {want}");
        }
        Assert.True(ranged > 100, $"only {ranged} with a ranged weapon and its ammunition");
        Done(fails, n, 800);
    }

    [OracleFact]
    public void Round_start_0000_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0, blocked = 0;
        foreach (var c in Root.Value.GetProperty("round").EnumerateArray())
        {
            n++;
            var recs = c.GetProperty("places").EnumerateArray().Select(_ => Creature()).ToList();
            recs[0] = Creature(Hex(c.GetProperty("rec")));
            var log = new List<string>();
            var fx = new Recorder(log, c.GetProperty("bump").GetInt32(), null) { Recs = recs };
            var rng = new TurboPascalRandom(c.GetProperty("seed").GetUInt32());
            var fight = Fight_(recs, Items(c, recs[0]), rng.Next, Scene(c, recs), fx);
            fight.State.RoundCounter = (byte)c.GetProperty("round").GetInt32();
            EncounterHost.WriteCell(fight.Memory, FightRules.SurpriseCell, (ushort)c.GetProperty("surprise").GetInt32());
            fight.Memory.Write(FightRules.CotabPartyMoveCell, (ushort)c.GetProperty("party").GetInt32());
            var rec = fight.Record(recs[0]);
            Hex(c.GetProperty("combat")).CopyTo(rec.Bytes, 0);
            fight.BeginRoundCok(recs[0]);
            var want = Hex(c.GetProperty("combatAfter"));
            blocked += want[1] == 0 ? 1 : 0;
            if (Hex(rec.Bytes[..22]) != Hex(want))
                fails.Add($"case {n}: combat {Hex(rec.Bytes[..22])} != {Hex(want)}");
            var after = Hex(c.GetProperty("recAfter"));
            var diff = Enumerable.Range(0, 0x199).Where(i => recs[0].Record[i] != after[i]).ToList();
            if (diff.Count > 0)
                fails.Add($"case {n}: record at {string.Join(",", diff.Select(i => $"{i:X}: {recs[0].Record[i]:X2} != {after[i]:X2}"))}");
            if (!log.SequenceEqual(Log(c)) || rng.Seed != c.GetProperty("seedAfter").GetUInt32())
                fails.Add($"case {n}: triggers {string.Join(";", log)} != {string.Join(";", Log(c))} or the seed");
        }
        Assert.True(blocked > 20, $"only {blocked} on a cloud");
        Done(fails, n, 300);
    }

    [OracleFact]
    public void Cure_target_1eed_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0, living = 0, body = 0;
        foreach (var c in Root.Value.GetProperty("cure").EnumerateArray())
        {
            n++;
            var recs = new List<EclCharacter>();
            foreach (var hp in c.GetProperty("hp").EnumerateArray().Select(Ints))
            {
                var r = Creature();
                (r[FightRules.Hostile], r[FightRules.Hp], r[FightSpells.MaxHp]) = ((byte)hp[0], (byte)hp[1], (byte)hp[2]);
                recs.Add(r);
            }
            var map = Scene(c, recs);
            var bodies = new List<EclCharacter>();
            foreach (var b in c.GetProperty("bodies").EnumerateArray())
            {
                var r = Creature();
                r[FightRules.Status] = (byte)b[2].GetInt32();
                bodies.Add(r);
                map.Bodies.Add(b[3].GetBoolean() ? new CombatMap.Body(r, b[0].GetInt32(), b[1].GetInt32(), 0) : null);
            }
            Func<ushort, ushort> rng = _ => 0;
            var fx = new EffectHandlers(rng) { Cotab = true, Cok = true };
            var spells = new FightSpells(Kit.Value.Spells, fx, rng) { Cotab = true, Cok = true };
            var fight = Fight_(recs, new byte[16 * 256], rng, map, fx);
            var t = spells.CureTarget(fight, recs[0]);
            string got = t is null ? "none" : recs.IndexOf(t) is >= 0 and var k ? $"c {k}" : $"b {bodies.IndexOf(t)}";
            var w = c.GetProperty("result");
            string want = w.ValueKind == JsonValueKind.Null ? "none" : $"{w[0].GetString()} {w[1].GetInt32()}";
            if (got != want || (c.GetProperty("al").GetInt32() != 0) != (t is not null))
                fails.Add($"case {n}: {got} != {want}");
            living += want[0] == 'c' ? 1 : 0;
            body += want[0] == 'b' ? 1 : 0;
        }
        Assert.True(living > 100 && body > 50, $"{living} living, {body} bodies");
        Done(fails, n, 500);
    }

    [OracleFact]
    public void Computer_pick_2337_and_aim_210b_match_the_program()
    {
        var fails = new List<string>();
        int n = 0, squares = 0;
        foreach (var c in Root.Value.GetProperty("pick").EnumerateArray())
        {
            n++;
            int spell = c.GetProperty("spell").GetInt32();
            var recs = c.GetProperty("places").EnumerateArray().Select(_ => Creature()).ToList();
            recs[0] = Creature(Hex(c.GetProperty("rec")));
            var (sides, sizes, levels) = (Ints(c.GetProperty("sides")), Ints(c.GetProperty("sizes")), Ints(c.GetProperty("levels")));
            for (int i = 1; i < recs.Count; i++)
                (recs[i].Record[0x18A], recs[i].Record[0x189], recs[i].Record[0xCF], recs[i].Record[0xD6]) =
                    ((byte)sides[i], 1, (byte)sizes[i], (byte)levels[i]);
            foreach (int i in Ints(c.GetProperty("helpless")))
                recs[i].Effects.Add([0x33, 0, 0, 0xFF, 0, 0, 0, 0, 0]);
            var hps = c.GetProperty("hps").EnumerateArray().Select(Ints).ToList();
            for (int i = 1; i < recs.Count; i++)
                (recs[i][FightRules.Hp], recs[i][FightSpells.MaxHp]) = ((byte)hps[i][0], (byte)hps[i][1]);
            var map = Scene(c, recs);
            var rng = new TurboPascalRandom(c.GetProperty("seed").GetUInt32());
            var fx = new EffectHandlers(rng.Next) { Cotab = true, Cok = true };
            var spells = new FightSpells(Kit.Value.Spells, fx, rng.Next) { Cotab = true, Cok = true, CotabAsProgram = true };
            var fight = Fight_(recs, new byte[16 * 256], rng.Next, map, fx);
            fight.Spells = spells;
            spells.BindFight(fight);
            var answers = Ints(c.GetProperty("answers"));
            var log = new List<string>();
            spells.CokAimSeam = (who, range) =>
            {
                int a = log.Count < answers.Length ? answers[log.Count] : -1;
                log.Add($"search {recs.IndexOf(who)} {range & 0xFF} 0 1"); // AimAuto passes (own side) false, (any) true
                fight.Record(who).Other = a < 0 ? null : recs[a];
                return a >= 0;
            };
            int other = c.GetProperty("other").GetInt32();
            fight.Record(recs[0]).Other = other < 0 ? null : recs[other];
            bool picked = spells.PickAuto(fight, recs[0], spell);
            string got = $"{(picked ? 1 : 0)} [{string.Join(",", spells.Targets.Select(t => recs.IndexOf(t!)))}] multi {fx.Cells.MultiTarget} {string.Join(";", log)} seed {rng.Seed}";
            string want = $"{c.GetProperty("picked")} [{string.Join(",", Ints(c.GetProperty("targets")))}] multi {c.GetProperty("multi")} {string.Join(";", Log(c))} seed {c.GetProperty("seedAfter")}";
            var aim = Ints(c.GetProperty("aim"));
            if (picked)
            {
                squares++;
                got += $" at {spells.AimedSquare.X},{spells.AimedSquare.Y}";
                want += $" at {aim[0]},{aim[1]}";
            }
            if (got != want)
                fails.Add($"case {n} spell {spell:X} mode {c.GetProperty("mode")} answers {string.Join(",", answers)}: {got} != {want}");
        }
        Assert.True(squares > 500, $"only {squares} picked");
        Done(fails, n, 1080);
    }

    [OracleFact]
    public void Hit_033e_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0, off = 0, lost = 0, stays = 0;
        foreach (var c in Root.Value.GetProperty("hit").EnumerateArray())
        {
            n++;
            var recs = c.GetProperty("places").EnumerateArray().Select(_ => Creature()).ToList();
            for (int i = 0; i < 2; i++)
                recs[i] = Creature(Hex(c.GetProperty("recs")[i]));
            var log = new List<string>();
            var zero = c.GetProperty("zero");
            var fx = new Recorder(log, 0, zero.ValueKind == JsonValueKind.Null ? null : Ints(zero).Select(x => (byte)x).ToArray()) { Recs = recs };
            var map = Scene(c, recs);
            var fight = Fight_(recs, new byte[16 * 256], _ => 0, map, fx);
            for (int i = 0; i < 2; i++)
                Hex(c.GetProperty("combats")[i]).CopyTo(fight.Record(recs[i]).Bytes, 0);
            bool casting = fight.Record(recs[1])[CombatRecord.SpellCast] != 0;
            fight.HitCotab(recs[0], recs[1], c.GetProperty("hit").GetInt32() != 0, c.GetProperty("manner").GetInt32(),
                (byte)c.GetProperty("damage").GetInt32(), (byte)c.GetProperty("shown").GetInt32());
            bool removed = !map.OnMap(recs[1]);
            if (removed)
                log.Add("off 1");
            if (!log.SequenceEqual(Log(c)))
                fails.Add($"case {n}: {string.Join(";", log)} != {string.Join(";", Log(c))}");
            off += removed ? 1 : 0;
            stays += !removed && recs[1][FightRules.InPlay] == 0 ? 1 : 0;
            lost += casting && c.GetProperty("damage").GetInt32() > 0 ? 1 : 0;
            for (int i = 0; i < 2; i++)
            {
                var want = Hex(c.GetProperty("recsAfter")[i]);
                var diff = Enumerable.Range(0, 0x199).Where(k => recs[i].Record[k] != want[k]).ToList();
                if (diff.Count > 0)
                    fails.Add($"case {n}: record {i} at {string.Join(",", diff.Select(k => $"{k:X}: {recs[i].Record[k]:X2} != {want[k]:X2}"))}");
                var comb = Hex(c.GetProperty("combatsAfter")[i]);
                if (i == 1 && removed) // the map removal (trapped in the program) clears these
                    comb[0] = comb[3] = comb[6] = comb[7] = 0;
                string got = Hex(fight.Record(recs[i]).Bytes[..22]);
                if (got != Hex(comb))
                    fails.Add($"case {n}: combat {i} {got} != {Hex(comb)}");
            }
        }
        Assert.True(off > 50 && stays > 20 && lost > 100, $"{off} off the map, {stays} stay, {lost} spells lost");
        Done(fails, n, 500);
    }
}
