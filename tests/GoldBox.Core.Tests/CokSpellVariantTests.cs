using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK v1.2's spell-routine variants ported by lane s220-E (<c>FightSpells.CokE.cs</c>) against the program under
/// emulation (private fixture <c>cok/program-v1.2/spells.json</c>, <c>tools/scripts/cok_spells_oracle.py</c>): the same
/// dice drawn in the same order, the same heal, the same effect added and the same record changes. The resolution, the
/// bolt and the casting level are trapped in the oracle (their arguments are checked there by hand: element, damage,
/// strength, removal, DS:6B31 at the bolt calls); here the routines that do not reach them are replayed.
/// </summary>
public class CokSpellVariantTests
{
    private static readonly string? File_ = CokOracleTests.Find("spells.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/spells.json";
        }
    }

    private const int Rec = 0x199, Deity = 0x5D, Status = 0x188, InPlay = 0x189, Hp = 0x197, HpMax = 0x62;

    private static IEnumerable<JsonElement> Cases(params string[] routines) =>
        JsonDocument.Parse(File.ReadAllText(File_!)).RootElement.GetProperty("cases").EnumerateArray()
            .Where(c => routines.Contains(c.GetProperty("routine").GetString()));

    /// <summary>The case's dice, die by die, as the random source (value − 1 per draw), and the draws counted.</summary>
    private sealed class Script(JsonElement log)
    {
        private readonly Queue<int> _dice = new(log.EnumerateArray()
            .Where(l => l[0].GetString() == "dice").SelectMany(l => l[3].EnumerateArray().Select(d => d.GetInt32())));
        public int Expected { get; } = log.EnumerateArray().Where(l => l[0].GetString() == "dice").Sum(l => l[3].GetArrayLength());
        public int Drawn { get; private set; }
        public ushort Next(ushort sides)
        {
            Drawn++;
            return (ushort)((_dice.Count > 0 ? _dice.Dequeue() : 1) - 1);
        }
    }

    private static (EclCharacter Caster, EclCharacter Target, FightSpells Spells, Script Script) Run(JsonElement c,
        Action<EclCharacter>? setup = null, Action<FightSpells>? spells = null, bool level = false, bool table = false)
    {
        var caster = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Cok);
        var target = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Cok);
        caster[Deity] = (byte)c.GetProperty("deity").GetInt32();
        target[Status] = (byte)c.GetProperty("status").GetInt32();
        target[Hp] = (byte)c.GetProperty("hp").GetInt32();
        target[HpMax] = 0xFF;
        target[InPlay] = 1;
        if (c.GetProperty("poisoned").GetBoolean())
            EffectHandlers.AddEffect(target, 0x37, 0, 0, false);
        setup?.Invoke(target);
        var script = new Script(c.GetProperty("log"));
        var fx = new EffectHandlers(script.Next) { Cotab = true, Cok = true };
        int spell = c.GetProperty("spell").GetInt32();
        var bytes = new Dictionary<int, SpellInfo>();
        if (table)
            bytes[spell] = SpellInfo.From(new byte[16]); // no save, no effect: the resolution's own work is the oracle's trap
        if (level)
        {
            // the casting level tpov_00e6:29fe answered: a magic-user of that level, casting class 3, no robe
            bytes[spell] = SpellInfo.From(new byte[16]) with { CastClass = 3 };
            caster.Record[0xFE] = (byte)c.GetProperty("level").GetInt32();
            fx.CurrentCharacter = () => caster;
        }
        var sp = new FightSpells(new SpellTable(bytes, 108), fx, script.Next) { Cotab = true, Cok = true };
        spells?.Invoke(sp);
        if (c.GetProperty("count").GetInt32() != 0)
            sp.Targets.Add(target);
        sp.Routine(spell, caster);
        return (caster, target, sp, script);
    }

    private static IEnumerable<JsonElement> Log(JsonElement c, string name) =>
        c.GetProperty("log").EnumerateArray().Where(l => l[0].GetString() == name);

    /// <summary>tpov_00ba:1f57 (id 3) and :3ddc (id 58): the Mishakal die drawn first, the heal the sum.</summary>
    [OracleFact]
    public void Cure_wounds_draw_and_heal_as_the_program()
    {
        int n = 0;
        foreach (var c in Cases("1f57", "3ddc"))
        {
            var (_, t, _, s) = Run(c);
            string what = $"{c.GetProperty("routine")} deity {c.GetProperty("deity")} count {c.GetProperty("count")}";
            Assert.True(s.Expected == s.Drawn, what);
            int hp = c.GetProperty("hp").GetInt32();
            var heal = Log(c, "heal").ToList();
            // the oracle's heal is trapped (it always heals); Core's heals statuses 0, 1, 4, 5 below the maximum
            bool healable = c.GetProperty("status").GetInt32() is 0 or 1 or 4 or 5;
            int want = heal.Count == 0 || !healable ? hp : Math.Min(0xFF, hp + heal[0][2].GetInt32());
            Assert.True(want == t[Hp], $"{what}: HP {t[Hp]}, program {want}");
            n++;
        }
        Assert.True(n >= 20);
    }

    /// <summary>tpov_00ba:4026 (id 66): 2d8 + 3 (caster of Mishakal, deity 4) or + 1, drawn with or without a target,
    /// then the resolution (element 8, the damage, no removal, strength 0).</summary>
    [OracleFact]
    public void Cause_serious_wounds_resolves_as_the_program()
    {
        int n = 0;
        foreach (var c in Cases("4026"))
        {
            var seen = new List<string>();
            var (_, _, _, s) = Run(c, spells: sp => sp.ResolveObserver = (_, str, rem, dmg, el) => seen.Add($"{el},{dmg},{(rem ? 1 : 0)},{str}"));
            string what = $"4026 deity {c.GetProperty("deity")} count {c.GetProperty("count")}";
            Assert.True(s.Expected == s.Drawn, what);
            Assert.Equal(Log(c, "dice").Select(l => $"{l[1]}d{l[2]}"), [$"2d8"]);
            Assert.Equal(Log(c, "resolve").Select(l => $"{l[1]},{l[2]},{l[3]},{l[4]}"), seen);
            n++;
        }
        Assert.True(n >= 10, $"{n} cases");
    }

    /// <summary>tpov_00ba:3d04 (id 51: (casting level)d6, element 0x0C, the bolt with the bonus, 7 squares) and :3ed8
    /// (id 60: 1d6 + 20 on the aimed square, element 4, a 3-square bolt doing 20, no bonus): the dice, then the bolt hit
    /// <c>:39bb</c> and the bolt <c>:3a6f</c> with the element DS:6B31 at each call and their arguments, as the
    /// program (the oracle traps both; Core's <see cref="FightSpells.BoltObserver"/> sees them on entry). The casting
    /// level the oracle answered is the caster's magic-user level here (<see cref="FightSpells.CokCasterLevel"/>).</summary>
    [OracleFact]
    public void Bolt_variants_call_the_bolt_as_the_program()
    {
        int n = 0;
        foreach (var c in Cases("3d04", "3ed8"))
        {
            var seen = new List<string>();
            var (_, _, _, s) = Run(c, spells: sp => sp.BoltObserver = (k, a) => seen.Add($"{k} {string.Join(",", a)}"), level: true);
            string what = $"{c.GetProperty("routine")} level {c.GetProperty("level")}";
            Assert.True(s.Expected == s.Drawn, what);
            var want = c.GetProperty("log").EnumerateArray().Where(l => l[0].GetString() is "hit" or "bolt")
                .Select(l => $"{l[0].GetString()} {string.Join(",", l.EnumerateArray().Skip(1).Select(x => x.GetInt32()))}");
            Assert.True(want.SequenceEqual(seen), $"{what}: {string.Join(" | ", seen)}");
            n++;
        }
        Assert.True(n >= 20, $"{n} cases");
    }

    /// <summary>tpov_00ba:3e53 (id 59): effect 0x71 (Curse's 0x92) for 1d4 × 10 + 40 minutes.</summary>
    [OracleFact]
    public void Strength_21_adds_effect_0x71()
    {
        foreach (var c in Cases("3e53"))
        {
            var (_, t, _, s) = Run(c, t => t[CreatureField.AbilitiesPermanent] = 0x10);
            Assert.Equal(s.Expected, s.Drawn);
            var add = Log(c, "add").Single();
            var e = EffectHandlers.FindEffect(t, 0x71);
            if (c.GetProperty("count").GetInt32() == 0)
            {
                // the program adds to the stale DS:6FEB (the oracle leaves it pointing at the target); Core has nobody
                Assert.Null(e);
                continue;
            }
            Assert.NotNull(e);
            Assert.Equal(add[4].GetInt32(), e![0]);
            Assert.Equal(add[3].GetInt32(), e[1] | e[2] << 8);
            Assert.Equal(add[1].GetInt32(), e[4]);
            Assert.Null(EffectHandlers.FindEffect(t, 0x92));
        }
    }

    /// <summary>tpov_00ba:26eb (id 26): status 1 clears the first target; not poisoned does nothing; poisoned: HP 0 → 1,
    /// status 0, in play 1, effect 0x0F for 10 with param 0xFF (the resolution between is the oracle's).</summary>
    [OracleFact]
    public void Slow_poison_record_changes_match()
    {
        int n = 0;
        foreach (var c in Cases("26eb"))
        {
            if (c.GetProperty("count").GetInt32() == 0)
                continue; // the program reads its stale DS:6FEB; Core has no target
            var seen = new List<string>();
            var (_, t, sp, _) = Run(c, spells: x => x.ResolveObserver = (_, str, rem, dmg, el) => seen.Add($"{el},{dmg},{(rem ? 1 : 0)},{str}"),
                table: true);
            string what = $"26eb status {c.GetProperty("status")} hp {c.GetProperty("hp")} poisoned {c.GetProperty("poisoned")}";
            Assert.True(c.GetProperty("first_cleared").GetBoolean() == (sp.Targets.Count > 0 && sp.Targets[0] is null), what);
            // the resolution's arguments (element, damage, removal, strength), as the program's tpov_00ba:1071 call
            Assert.True(Log(c, "resolve").Select(l => $"{l[1]},{l[2]},{l[3]},{l[4]}").SequenceEqual(seen), $"{what}: {string.Join(" ", seen)}");
            // the record bytes the program changed (status 0x188, in play 0x189, HP 0x197), the rest as they were
            var changed = c.GetProperty("target").EnumerateArray().ToDictionary(x => x[0].GetInt32(), x => x[1].GetInt32());
            Assert.True((changed.TryGetValue(Hp, out var hp) ? hp : c.GetProperty("hp").GetInt32()) == t[Hp], what);
            Assert.True((changed.TryGetValue(Status, out var st) ? st : c.GetProperty("status").GetInt32()) == t[Status], what);
            Assert.True((changed.TryGetValue(InPlay, out var ip) ? ip : 1) == t[InPlay], what);
            // the effect tpov_00db:1285 added (removal, param, minutes, id)
            var add = Log(c, "add").SingleOrDefault();
            var e = EffectHandlers.FindEffect(t, 0x0F);
            Assert.True((add.ValueKind == JsonValueKind.Undefined) == (e is null), what);
            if (e is not null)
                Assert.True(add[4].GetInt32() == e[0] && add[3].GetInt32() == (e[1] | e[2] << 8) && add[2].GetInt32() == e[3] && add[1].GetInt32() == e[4], what);
            n++;
        }
        Assert.True(n >= 8, $"{n} cases");
    }

    /// <summary>tpov_00ba:42a7 (id 71): empty in CoK (Curse's :4777 holds the targets).</summary>
    [OracleFact]
    public void Id_71_does_nothing()
    {
        foreach (var c in Cases("42a7"))
        {
            Assert.Empty(c.GetProperty("log").EnumerateArray());
            var (_, t, _, s) = Run(c);
            Assert.Equal(0, s.Drawn);
            Assert.Equal(c.GetProperty("hp").GetInt32(), t[Hp]);
        }
    }

    /// <summary>tpov_00ba:279a (id 27 Snake Charm): the creatures taken (snake flag +0x13F bit 0x10, in play, not
    /// charmed by effect 0x33, HP within the budget of the current creature's HP) and the budget left (DS:4839).</summary>
    [OracleFact]
    public void Snake_charm_takes_the_creatures_the_program_takes()
    {
        int n = 0, taken = 0;
        foreach (var c in Cases("279a"))
        {
            var recs = c.GetProperty("snakes").EnumerateArray().Select(j =>
            {
                var r = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Cok);
                r[Hp] = (byte)j.GetProperty("hp").GetInt32();
                r[0x13F] = (byte)j.GetProperty("flags").GetInt32();
                r[InPlay] = (byte)j.GetProperty("inplay").GetInt32();
                if (j.GetProperty("charmed").GetBoolean())
                    EffectHandlers.AddEffect(r, 0x33, 0, 0, false);
                return r;
            }).ToList();
            var fx = new EffectHandlers(_ => 0) { Cotab = true, Cok = true, List = () => recs, CurrentCharacter = () => recs[0] };
            var spells = new FightSpells(new SpellTable(new Dictionary<int, SpellInfo>()), fx, _ => 0) { Cotab = true, Cok = true };
            spells.CokSnakeCharmTargets(recs[0]);
            var want = c.GetProperty("taken").EnumerateArray().Select(t => t.GetInt32()).ToList();
            Assert.Equal(want, spells.Targets.Select(t => recs.IndexOf(t!)).ToList());
            Assert.Equal(c.GetProperty("budget").GetInt32(), spells.Globals.Ds4844);
            // the resolution Core calls with (strength 0, no removal, damage 0, element 0): the program's first four bytes
            var resolve = Log(c, "resolve").Single();
            Assert.Equal([0, 0, 0, 0], Enumerable.Range(1, 4).Select(i => resolve[i].GetInt32()).ToArray());
            Assert.All(Log(c, "has"), h => Assert.Equal(0x33, h[1].GetInt32()));
            n++;
            taken += want.Count;
        }
        Assert.True(n >= 30 && taken >= 20, $"{n} cases, {taken} taken");
    }
}
