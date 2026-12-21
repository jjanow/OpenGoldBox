using System.Reflection;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// Lane s221-S1's spell routines of CoK v1.2 unit tpov_00ba against the program under emulation (private fixture
/// <c>cok/program-v1.2/s1.json</c>, <c>tools/scripts/cok_s1_oracle.py</c>): each routine run through
/// <see cref="FightSpells.Routine"/> on the same caster levels, targets, effects, dice and saves, with the resolution's
/// arguments and target list, the dice drawn, the heals and the effects left compared; the duration
/// <c>tpov_00ba:0f78</c> (<see cref="FightSpells.Duration"/>) and the range <c>:0ecb</c> (<see cref="FightSpells.Range"/>)
/// for every id.
/// </summary>
public class CokS1OracleTests
{
    private static readonly string? File_ = CokOracleTests.Find("s1.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/s1.json";
        }
    }

    private const int Rec = 0x199, InPlay = 0x189, Hostile = 0x18A;

    private static List<JsonElement>? _trials;

    private static IEnumerable<JsonElement> Trials(string part) =>
        (_trials ??= JsonDocument.Parse(File.ReadAllText(File_!)).RootElement.GetProperty("trials").EnumerateArray().ToList())
            .Where(t => t.GetProperty("part").GetString() == part);

    private static int I(JsonElement e, string name) => e.GetProperty(name).GetInt32();

    private static EclCharacter Cok() => new(new byte[Rec], Rec, CreatureLayout.Cok);

    private static List<JsonElement> Log(JsonElement t, string name) =>
        t.GetProperty("log").EnumerateArray().Where(l => l[0].GetString() == name).ToList();

    /// <summary>The dice the program's tpov_00db:1216 / :1261 rolled, die by die, and the saves of :113a (saved → a 20,
    /// failed → a 1).</summary>
    private sealed class Script(JsonElement t)
    {
        private readonly Queue<int> _dice = new(Log(t, "dice").SelectMany(l => l[3].EnumerateArray().Select(d => d.GetInt32())));
        private readonly Queue<int> _saves = new(Log(t, "save").Select(l => l[4].GetInt32() != 0 ? 20 : 1));
        public int Left => _dice.Count;
        public int Extra { get; private set; }
        public ushort Next(ushort sides)
        {
            var q = sides == 20 && _saves.Count > 0 ? _saves : _dice;
            if (q.Count == 0)
            {
                Extra++;
                return 0;
            }
            return (ushort)(q.Dequeue() - 1);
        }
    }

    private static EclCharacter Caster(JsonElement t)
    {
        var c = Cok();
        var lv = Convert.FromHexString(t.GetProperty("levels").GetString()!);
        lv.CopyTo(c.Record, 0xF9);
        return c;
    }

    private static FightSpells Spells(JsonElement t, Script s, EclCharacter caster, List<EclCharacter> recs, out EffectHandlers fx,
        bool resolveTrapped = false)
    {
        int spell = I(t, "spell");
        var table = SpellInfo.From(Convert.FromHexString(t.GetProperty("table").GetString()!));
        if (resolveTrapped)
            table = table with { Save = 0, Effect = 0 }; // the resolution is trapped in the oracle: its arguments only
        fx = new EffectHandlers(s.Next)
        {
            Cotab = true, Cok = true, CurrentCharacter = () => caster, List = () => recs,
            InCombat = t.TryGetProperty("fight", out var f) && f.GetInt32() == 5,
        };
        fx.Cells.Spell = (byte)spell;
        return new FightSpells(new SpellTable(new Dictionary<int, SpellInfo> { [spell] = table }, 108), fx, s.Next)
        {
            Cotab = true, Cok = true, CotabAsProgram = true,
        };
    }

    private sealed record Seen(List<string> Resolves, List<string> Heals, List<string> Recalcs, List<EclCharacter> Recs, Script Script,
        FightSpells Spells, List<string> Handlers);

    private static Seen Run(JsonElement t)
    {
        int n = I(t, "n");
        var caster = Caster(t);
        var recs = new List<EclCharacter> { caster };
        for (int k = 1; k < n + 2; k++)
            recs.Add(Cok());
        if (t.TryGetProperty("raw", out var raw)) // the whole records, as the oracle placed them (2e4e reads the targets' levels)
        {
            int k = 0;
            foreach (var r in raw.EnumerateArray())
            {
                var b = Convert.FromHexString(r.GetString()!);
                b.AsSpan(0, Math.Min(b.Length, recs[k].Record.Length)).CopyTo(recs[k].Record);
                k++;
            }
        }
        int i = 0;
        foreach (var h in t.GetProperty("hostile").EnumerateArray())
            recs[i++][Hostile] = (byte)h.GetInt32();
        i = 0;
        foreach (var st in t.GetProperty("str").EnumerateArray())
        {
            recs[i].Record[0x10] = (byte)st[0].GetInt32(); // permanent strength, exceptional (tpov_00db:1592 reads them)
            recs[i++].Record[0x1D] = (byte)st[1].GetInt32();
        }
        // the oracle traps the effect add tpov_00db:20f7 (log "addmsg"), whose class 9 runs CoK's magic resistance
        // tpov_00db:04f3 (a d100): with the trap the program rolls none, so the port's records carry none
        if (t.GetProperty("routine").GetString() is "464d" or "4382" or "4801")
            foreach (var r in recs)
                r.Record[EffectHandlers.CokMagicResistanceField] = 0;
        foreach (var r in recs)
        {
            r[InPlay] = 1;
            r.HpMax = 200;
            r.Hp = 100;
        }
        foreach (var e in t.GetProperty("effects").EnumerateArray())
            EffectHandlers.AddEffect(recs[e[1].GetInt32()], (byte)e[0].GetInt32(), 0, 0, false);
        if (t.TryGetProperty("items", out var items)) // 35f5: the item lists +0x143, in list order
            foreach (var it in items.EnumerateArray())
                recs[it[0].GetInt32()].Items.Add(Convert.FromHexString(it[1].GetString()!));
        var script = new Script(t);
        var spells = Spells(t, script, caster, recs, out var fx, resolveTrapped: true);
        var scratch = (FightState)typeof(FightSpells).GetField("_scratch", BindingFlags.NonPublic | BindingFlags.Instance)!
            .GetValue(spells)!;
        scratch.Record(caster).Other = recs[^1];
        for (int k = 1; k <= n; k++)
            spells.Targets.Add(recs[k]);
        var resolves = new List<string>();
        spells.ResolveObserver = (sp, str, rem, dmg, el) =>
            resolves.Add($"extra {script.Extra}|" + $"{el},{dmg},{(rem ? 1 : 0)},{str},{sp} [{string.Join(",", spells.Targets.Select(x => x is null ? "null" : recs.IndexOf(x).ToString()))}]");
        // the item effect tpov_00db:01a8 is trapped in the oracle (log "handler"): the port's call is seen, not run
        var handlers = new List<string>();
        if (t.GetProperty("routine").GetString() == "35f5")
        {
            fx.HandlersObservedOnly = true;
            fx.HandlerObserver = (id, c, node, removed) =>
                handlers.Add($"{(removed ? 1 : 0)} R{recs.IndexOf(c)} {(node is null ? "-" : Convert.ToHexString(node))}");
        }
        var recalcs = new List<string>();
        fx.RecalcObserver = (a, c) => recalcs.Add($"{a} R{recs.IndexOf(c)}");
        var before = recs.Select(r => r.Hp).ToList();
        spells.Routine(I(t, "spell"), caster);
        var heals = recs.Select((r, k) => (r, k)).Where(p => p.r.Hp > before[p.k]).Select(p => $"{p.k}+{p.r.Hp - before[p.k]}").ToList();
        return new Seen(resolves, heals, recalcs, recs, script, spells, handlers);
    }

    /// <summary>The first target's record (DS:6FEB, the list's first slot); 0 when the list is empty.</summary>
    private static int recs1(JsonElement t) => I(t, "n") > 0 ? 1 : 0;

    private static string Want(JsonElement l) =>
        $"{l[1]},{l[2]},{l[3]},{l[4]},{l[5]} [{string.Join(",", l[6].EnumerateArray().Select(x => x.ValueKind == JsonValueKind.Null ? "null" : x.GetInt32().ToString()))}]";

    private static int R(JsonElement e) => e.ValueKind == JsonValueKind.String ? int.Parse(e.GetString()![1..]) : -1;

    /// <summary>The effects each record holds after the program's routine: the trial's, less those tpov_00db:14b7 found
    /// (it removes them) and those tpov_00db:01e9 removed, plus those tpov_00db:1285 added; for every id asked, removed
    /// or added.</summary>
    private static IEnumerable<(int Id, int Who, bool Has)> ProgramEffects(JsonElement t)
    {
        var set = t.GetProperty("effects").EnumerateArray().Select(e => (e[0].GetInt32(), e[1].GetInt32())).ToHashSet();
        var ids = new HashSet<int>(set.Select(p => p.Item1)) { 0x0C, 0x21, 0x22, 0x27, 0x2A, 0x2B, 0x32 };
        foreach (var l in t.GetProperty("log").EnumerateArray())
        {
            switch (l[0].GetString())
            {
                case "has" when l[3].GetInt32() != 0:
                    set.Remove((l[1].GetInt32(), l[2].GetInt32()));
                    break;
                case "remove":
                    ids.Add(l[3].GetInt32());
                    set.Remove((l[3].GetInt32(), R(l[4])));
                    break;
                case "add":
                    ids.Add(l[4].GetInt32());
                    set.Add((l[4].GetInt32(), R(l[5])));
                    break;
                case "addmsg" when l.GetArrayLength() > 9 && l[9].ValueKind == JsonValueKind.String:
                    // the add with its message tpov_00db:20f7 (trapped: the program adds what it is asked to, unless
                    // the target saved, l[3], and a save negates, l[4]: then nothing is added)
                    ids.Add(l[8].GetInt32());
                    if (l[3].GetInt32() == 0 || l[4].GetInt32() == 0)
                        set.Add((l[8].GetInt32(), R(l[9])));
                    break;
            }
        }
        // tpov_00db:01a8 (an effect's handler with its record, Sticks to Snakes' effect 3) is trapped in the oracle: what
        // the handler does to effect 3 is not the program's here, so id 3 is not compared on such a trial
        if (t.GetProperty("log").EnumerateArray().Any(l => l[0].GetString() == "handler"))
            ids.Remove(3);
        int recs = t.GetProperty("hostile").GetArrayLength();
        return from id in ids from who in Enumerable.Range(0, recs) select (id, who, set.Contains((id, who)));
    }

    /// <summary>The recalculations tpov_00db:1743(ability, creature) in order: the routine's own, and those of the
    /// removal tpov_00db:01e9 (trapped in the oracle), which recalculates after 0x0E (ability 5), 0x0C and 0x26 (0) as
    /// <see cref="EffectHandlers.RemoveEffect"/> does. A call on the list's empty first slot (no target) is left out:
    /// the port names nobody (docs/re/original-bugs.md "Single-target spells with no target").</summary>
    private static IEnumerable<string> ProgramRecalcs(JsonElement t)
    {
        foreach (var l in t.GetProperty("log").EnumerateArray())
        {
            string name = l[0].GetString()!;
            if (name == "recalc" && l[2].ValueKind == JsonValueKind.String)
                yield return $"{l[1].GetInt32()} {l[2].GetString()}";
            else if (name == "remove" && l[4].ValueKind == JsonValueKind.String && l[3].GetInt32() is 0x0E or 0x0C or 0x26)
                yield return $"{(l[3].GetInt32() == 0x0E ? 5 : 0)} {l[4].GetString()}";
        }
    }

    public static IEnumerable<object[]> Routines() =>
    [
        ["1efb"], ["1f2c"], ["1fc2"], ["2004"], ["203e"], ["207d"], ["20ab"], ["21d7"], ["230c"], ["23ac"], ["23f3"],
        ["2456"], ["2484"], ["2679"], ["26b2"], ["28c7"], ["2900"], ["293b"], ["2999"], ["300d"], ["3053"], ["3107"],
        ["3124"], ["358a"], ["3705"], ["373e"], ["3991"], ["3d5e"], ["3d9b"], ["3f2c"], ["3f63"], ["3fbd"], ["3feb"],
        ["4914"], ["4957"], ["49a3"], ["49d1"], ["49ff"], ["4a40"], ["2e4e"], ["4098"], ["4214"], ["464d"], ["35f5"], ["4382"], ["24d8"], ["4801"],
    ];

    /// <summary>The routine's resolution calls (arguments and the target list at the call), the dice drawn (all of the
    /// program's, no more) and the hit points healed, as the program.</summary>
    [Theory]
    [MemberData(nameof(Routines))]
    public void Routine_matches_the_program(string routine)
    {
        if (File_ is null)
            return;
        int n = 0, near = 0, none = 0;
        foreach (var t in Trials("spell").Where(t => t.GetProperty("routine").GetString() == routine))
        {
            var s = Run(t);
            string what = $"{routine} {t}";
            if (I(t, "near") == 1 && Log(t, "near").Count > 0)
            {
                // Bless in a fight with an enemy beside a target (tpov_00e6:26e2 answering 1): the port asks the combat
                // map's target list (START 0x2FD3), which a bare test has not; it must ask
                Assert.True(s.Spells.Diagnostics.Any(d => d.StartsWith("Bless's enemy-beside test")), what);
                near++;
                continue;
            }
            if (routine == "2e4e" && I(t, "n") == 0)
            {
                // Strength with no target: the program reads the list's empty first slot (a null pointer, the interrupt
                // table) as the creature, rolls on its bytes and adds 0x26 there (docs/re/original-bugs.md "Single-target
                // spells with no target"); the port names nobody: no die, no effect, no recalculation
                Assert.True(s.Script.Extra == 0 && s.Recalcs.Count == 0, what);
                none++;
                continue;
            }
            // no die short before the resolution; after it the port's resolution may draw its own (attack roll, save),
            // which the oracle's trap does not
            var want = Log(t, "resolve").Select(l => "extra 0|" + Want(l)).ToList();
            Assert.True(want.SequenceEqual(s.Resolves), $"{what}\nresolves: {string.Join(" | ", s.Resolves)}");
            Assert.True(s.Script.Left == 0 && (want.Count > 0 || s.Script.Extra == 0), $"{what}\ndice left {s.Script.Left}, extra {s.Script.Extra}");
            // a heal with no target: the program heals the list's empty first slot (docs/re/original-bugs.md "Single-target
            // spells with no target"); the port heals nobody
            var heals = Log(t, "heal").Where(l => l[3].ValueKind == JsonValueKind.String)
                .Select(l => $"{l[3].GetString()![1..]}+{l[2].GetInt32()}").ToList();
            Assert.True(heals.SequenceEqual(s.Heals), $"{what}\nheals: {string.Join(" ", s.Heals)}");
            var recalcs = ProgramRecalcs(t).ToList();
            Assert.True(recalcs.SequenceEqual(s.Recalcs), $"{what}\nrecalcs: {string.Join(" | ", s.Recalcs)}");
            if (routine == "35f5")
            {
                // tpov_00ba:35f5 with DS:713C set: the item power (handler 120 whatever the id pushed, the kind byte) on
                // the target with the first cursed item, removed; that item unreadied (+0x34 := 0)
                var items = t.GetProperty("items").EnumerateArray().ToList();
                var wantH = Log(t, "handler").Select(l =>
                {
                    int who = recs1(t);
                    var item = items.Where(i => i[0].GetInt32() == who).Select(i => Convert.FromHexString(i[1].GetString()!))
                        .First(b => b[0x36] != 0);
                    item[0x34] = 0;
                    Assert.Equal(item[0x3E], l[6].GetInt32() & 0xFF);
                    return $"{l[1].GetInt32() & 0xFF} R{who} {Convert.ToHexString(item)}";
                }).ToList();
                Assert.True(wantH.SequenceEqual(s.Handlers), $"{what}\nhandlers: {string.Join(" | ", s.Handlers)}");
                // the item the program unreadied: the first cursed one of the first target's list (all items compared)
                int first = recs1(t);
                var progItems = items.Where(i => i[0].GetInt32() == first).Select(i => Convert.FromHexString(i[1].GetString()!)).ToList();
                if (Log(t, "has").Any(l => l[3].GetInt32() == 0) && progItems.FirstOrDefault(b => b[0x36] != 0) is { } cursed)
                    cursed[0x34] = 0;
                Assert.True(progItems.Count == s.Recs[first].Items.Count
                    && progItems.Zip(s.Recs[first].Items).All(p => p.First.AsSpan().SequenceEqual(p.Second)), $"{what}\nitems");
            }
            if (routine is "3991" or "3d5e")
            {
                // tpov_00ba:3865: class 0x12 (tpov_00db:057c) on each slot left after the resolution; the port runs
                // Effects.Trigger on the targets left (FightSpells.OneSideRate)
                var left = s.Spells.Targets.Where(x => x is not null).Select(x => s.Recs.IndexOf(x!));
                Assert.True(Log(t, "trigger").Select(l => l[2].GetInt32()).SequenceEqual(left), $"{what}\ntriggers");
                Assert.True(Log(t, "trigger").All(l => l[1].GetInt32() == FightRules.TriggerRate), what);
            }
            foreach (var (id, who, has) in ProgramEffects(t))
                Assert.True(has == (EffectHandlers.FindEffect(s.Recs[who], (byte)id) is not null), $"{what}\neffect {id:X2} on {who}");
            // each effect tpov_00db:1285 added (removal, param, minutes, id, creature): the port's creature holds one so
            foreach (var add in Log(t, "add").Where(l => l[5].ValueKind == JsonValueKind.String))
            {
                Assert.True(s.Recs[R(add[5])].Effects.Any(e => e.Length > 4 && e[0] == add[4].GetInt32()
                    && add[3].GetInt32() == (e[1] | e[2] << 8) && (add[2].GetInt32() & 0xFF) == e[3]
                    && (add[1].GetInt32() & 0xFF) == e[4]), $"{what}\nadd {add}");
            }
            n++;
        }
        Assert.True(n >= 20 && (routine != "1efb" || near >= 2) && (routine != "2e4e" || none >= 2),
            $"{n} trials, {near} with an enemy beside, {none} with no target");
    }

    /// <summary>tpov_00ba:0f78 for every id: <see cref="FightSpells.Duration"/> with the same casting level, fight
    /// flag and dice.</summary>
    [OracleFact]
    public void Duration_matches_the_program()
    {
        int n = 0;
        foreach (var t in Trials("duration"))
        {
            var script = new Script(t);
            var caster = Caster(t);
            var spells = Spells(t, script, caster, [caster], out _);
            Assert.True(I(t, "ax") == spells.Duration(I(t, "spell")), $"duration {t}");
            n++;
        }
        Assert.True(n >= 300, $"{n} trials");
    }

    /// <summary>tpov_00ba:0ecb for every id: <see cref="FightSpells.Range"/> with the same casting level and item flag.</summary>
    [OracleFact]
    public void Range_matches_the_program()
    {
        int n = 0;
        foreach (var t in Trials("range"))
        {
            var caster = Caster(t);
            var spells = Spells(t, new Script(t), caster, [caster], out _);
            spells.UsingItem = I(t, "item") != 0;
            Assert.True(I(t, "ax") == spells.Range(I(t, "spell")), $"range {t}");
            n++;
        }
        Assert.True(n >= 200, $"{n} trials");
    }

    /// <summary>tpov_00ba:127e (DS:6E3A entry 0, the camp pick) through <see cref="CampCast.PickFor"/>: the same target
    /// mode, list, current character, remembered target DS:710B and member-pick answer give the same done, target list
    /// and remembered target; the member pick sees the old DS:710B, as tpov_00e6:32c7 is asked with it.</summary>
    [OracleFact]
    public void Pick_matches_the_program()
    {
        int n = 0;
        var modes = new HashSet<int>();
        foreach (var t in Trials("pick"))
        {
            var recs = Enumerable.Range(0, I(t, "n")).Select(_ => Cok()).ToList();
            var caster = recs[I(t, "current")];
            var spells = Spells(t, new Script(t), caster, recs, out _);
            EclCharacter? At(JsonElement e) => e.ValueKind == JsonValueKind.Null ? null : recs[e.GetInt32()];
            spells.Globals.Ds6DB5 = At(t.GetProperty("remembered"));
            var asked = new List<EclCharacter?>();
            bool done = CampCast.PickFor(spells, I(t, "spell"), caster, recs, old =>
            {
                asked.Add(old);
                return At(t.GetProperty("answer"));
            });
            string what = $"pick {t}";
            Assert.True(I(t, "done") == (done ? 1 : 0), what);
            Assert.Equal(t.GetProperty("slots").EnumerateArray().Select(e => e.ValueKind == JsonValueKind.Null ? -1 : e.GetInt32()),
                spells.Targets.Select(r => recs.IndexOf(r)));
            var picked = t.GetProperty("picked");
            Assert.True(picked.ValueKind == JsonValueKind.Null ? spells.Globals.Ds6DB5 is null
                : ReferenceEquals(spells.Globals.Ds6DB5, recs[picked.GetInt32()]), what);
            var member = Log(t, "member");
            Assert.True(member.Count == asked.Count, what);
            for (int k = 0; k < member.Count; k++)
                Assert.True(ReferenceEquals(asked[k], At(member[k][1])), what);
            modes.Add(I(t, "mode"));
            n++;
        }
        Assert.True(n >= 100 && modes.IsSupersetOf([1, 2, 4]), $"{n} trials");
    }

    /// <summary>DS:6E3A entry 0 (tpov_00ba:127e) run as a routine is CoK's pick (<see cref="CampCast.PickFor"/>), not
    /// Curse's routine with the "variant not ported" note.</summary>
    [Fact]
    public void Routine_0_is_the_pick()
    {
        var caster = Cok();
        var fx = new EffectHandlers(_ => 0) { Cotab = true, Cok = true, List = () => [caster] };
        var info = SpellInfo.From(Convert.FromHexString("00000000000000010000000000000000"));
        var spells = new FightSpells(new SpellTable(new Dictionary<int, SpellInfo> { [0] = info }, 108), fx, _ => 0)
        {
            Cotab = true, Cok = true,
        };
        spells.Routine(0, caster);
        Assert.DoesNotContain(spells.Diagnostics, d => d.Contains("variant not ported"));
        Assert.Same(caster, Assert.Single(spells.Targets));
        Assert.Same(caster, spells.Globals.Ds6DB5);
    }
}
