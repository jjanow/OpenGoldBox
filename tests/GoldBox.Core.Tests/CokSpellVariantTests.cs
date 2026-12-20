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
        Action<EclCharacter>? setup = null)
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
        var spells = new FightSpells(new SpellTable(new Dictionary<int, SpellInfo>()), fx, script.Next) { Cotab = true, Cok = true };
        if (c.GetProperty("count").GetInt32() != 0)
            spells.Targets.Add(target);
        spells.Routine(c.GetProperty("spell").GetInt32(), caster);
        return (caster, target, spells, script);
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
        foreach (var c in Cases("26eb"))
        {
            if (c.GetProperty("count").GetInt32() == 0)
                continue; // the program reads its stale DS:6FEB; Core has no target
            bool resolves = Log(c, "resolve").Any();
            if (resolves)
                continue; // the resolution needs a fight; its arguments are checked in the oracle
            var (_, t, sp, _) = Run(c);
            Assert.Equal(c.GetProperty("first_cleared").GetBoolean(), sp.Targets.Count > 0 && sp.Targets[0] is null);
            Assert.Equal(c.GetProperty("hp").GetInt32(), t[Hp]);
            Assert.Null(EffectHandlers.FindEffect(t, 0x0F));
        }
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
