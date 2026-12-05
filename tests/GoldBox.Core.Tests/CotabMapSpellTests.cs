using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's budget pick (<c>tpov_008d:2231</c> mode 5, <c>FightSpells.CotabPick.cs</c>; docs/re/cotab-spells.md §15)
/// against the program: the oracle's kind <c>pick</c> runs the fight's target pick for Faerie Fire and Charm Monsters
/// with the aims <c>tpov_008d:201c</c> answered from the case. Dimension Door and Cloud Kill (the map cases of the kind
/// lowroutine) are replayed by <see cref="Low_routines_match_DS_72BA"/>.
/// </summary>
public partial class CotabSpellProgramTests
{
    [OracleFact]
    public void Budget_pick_matches_tpov_008d_2231_mode_5()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Of("pick"))
        {
            var r = Build(k);
            int sp = r.Spell;
            bool ai = k.GetProperty("ai").GetInt32() != 0;
            var aims = new Queue<int>(k.GetProperty("aims").EnumerateArray().Select(x => x.GetInt32()));
            Assert.Equal(FightSpells.CotabBudgetMode, r.Spells.Table[sp].Area & 0x0F);
            var list = r.Spells.CotabBudgetPick(sp, ai, () => aims.Count > 0 && aims.Dequeue() is var a and >= 0 ? r.All[a] : null);
            var res = r.Result;
            string what = $"case {n} spell {sp} ai {(ai ? 1 : 0)}";
            string got = string.Join(" ", list.Select(t => r.All.IndexOf(t)));
            string want = string.Join(" ", res.GetProperty("tlist").EnumerateArray().Select(x => x.GetInt32()));
            if (got != want)
                fails.Add($"{what}: targets {got} vs {want}");
            if (aims.Count != res.GetProperty("aimsLeft").GetInt32())
                fails.Add($"{what}: {aims.Count} aims left vs {res.GetProperty("aimsLeft").GetInt32()}");
            if (res.GetProperty("picked").GetInt32() != 1 || res.GetProperty("multi").GetInt32() != 0)
                fails.Add($"{what}: picked / DS:6FB7 {res.GetProperty("picked")} / {res.GetProperty("multi")}");
            if (r.Rng.Seed != res.GetProperty("seedAfter").GetUInt32())
                fails.Add($"{what}: RandSeed");
            n++;
        }
        Done(fails, n, 100);
    }

    /// <summary>Faerie Fire's pick: size-1 creatures are taken until the total passes the budget (the casting level);
    /// the one that passes it stays listed last (the program's routine <c>:1b24</c> counts it as saved), the aims after
    /// it are not made.</summary>
    [OracleFact]
    public void Faerie_fire_takes_targets_until_the_budget_is_passed()
    {
        var k = Of("pick").First(c => c.GetProperty("spell").GetInt32() == 79);
        var r = Build(k);
        for (int i = 0; i < 8; i++)
            r.All[0].Record[0x109 + i] = (byte)(i is 0 or 4 or 5 ? 12 : 0); // whichever casting class: a budget above 0
        int budget = r.Spells.CasterLevel(79);
        Assert.True(budget > 0);
        var others = Enumerable.Range(0, budget + 3).Select(_ =>
        {
            var c = new EclCharacter(null, 0x1A6, CreatureLayout.Cotab);
            c.Record[0xDE] = 1;
            return c;
        }).ToList();
        var aims = new Queue<EclCharacter>(others);
        var list = r.Spells.CotabBudgetPick(79, false, () => aims.Count > 0 ? aims.Dequeue() : null);
        Assert.Equal(others.Take(budget + 1), list);
        Assert.Equal(2, aims.Count);
        Assert.True(r.Spells.CotabPickOverBudget);
        aims = new Queue<EclCharacter>(others.Take(2));
        r.Spells.CotabBudgetPick(79, false, () => aims.Count > 0 ? aims.Dequeue() : null);
        Assert.Equal(budget >= 2, !r.Spells.CotabPickOverBudget);
    }

    /// <summary>The budget pick fix (decided s108, docs/re/original-bugs.md): <c>:1b24</c> counts Faerie Fire's last
    /// target as saved (no saving throw drawn) only when the pick went over the budget; a pick that ended any other
    /// way gives every target its saving throw. The program counts the last one saved always.</summary>
    [OracleFact]
    public void Budget_pick_saves_the_last_target_only_over_the_budget_with_the_fix()
    {
        var draws = new Dictionary<(bool, bool), long>();
        foreach (bool asProgram in new[] { true, false })
            foreach (bool over in new[] { true, false })
            {
                var r = Build(Of("highroutine").First(c => c.GetProperty("spell").GetInt32() == 79));
                r.Spells.CotabAsProgram = asProgram;
                r.Spells.CotabPickOverBudget = over;
                r.Spells.Targets.Clear();
                foreach (var t in r.All.Skip(1).Take(2))
                {
                    t.Record[0xDE] = 1;
                    t[EffectHandlers.CreatureType] = 0;
                    r.Spells.Targets.Add(t);
                }
                long before = r.Rng.Draws;
                r.Spells.Routine(79, r.Current);
                draws[(asProgram, over)] = r.Rng.Draws - before;
                Assert.False(r.Spells.CotabPickOverBudget);
            }
        Assert.Equal(draws[(true, true)], draws[(true, false)]);
        Assert.Equal(draws[(true, true)], draws[(false, true)]);
        Assert.True(draws[(false, false)] > draws[(false, true)], $"{draws[(false, false)]} vs {draws[(false, true)]}");
    }
}

public partial class CotabSpellProgramTests
{
    /// <summary>Curse's race level limit <c>tpov_00ed:3138</c>(creature, class) run by the program (kind race) against
    /// <see cref="CotabLevels.RaceLimitStops"/> (Restoration's test in a Curse fight and camp).</summary>
    [OracleFact]
    public void Race_level_limit_matches_tpov_00ed_3138()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Of("race"))
        {
            var c = Build(k).All[0];
            int cls = k.GetProperty("cls").GetInt32();
            bool want = k.GetProperty("result").GetProperty("stops").GetInt32() != 0;
            if (CotabLevels.RaceLimitStops(c, cls) != want)
                fails.Add($"case {n}: race {c.Record[0x74]} class {cls} level {(sbyte)c.Record[0x109 + cls]} Str {c.Record[0x11]}: {!want} vs {want}");
            n++;
        }
        Done(fails, n, 300);
    }
}

public partial class CotabSpellProgramTests
{
    /// <summary>Curse's Strength on a creature with no class it tests: the program adds an unset byte; fixed (decided
    /// s108), the creature counts as a fighter: 1d8 drawn, and above 18 the fighter's exceptional Strength
    /// (docs/re/original-bugs.md "Curse: Strength on a creature with no class"). At 18/00 only a fighter is raised.</summary>
    [OracleFact]
    public void Strength_on_a_creature_with_no_class_rolls_as_a_fighter_with_the_fix()
    {
        var r = Build(Of("lowroutine").First(c => c.GetProperty("spell").GetInt32() == 35));
        var t = r.All[1];
        for (int i = 0; i < 8; i++)
            t.Record[0x109 + i] = t.Record[0x111 + i] = 0;
        t.Effects.Clear();
        t[CreatureField.Abilities] = t[CreatureField.AbilitiesPermanent] = 18;
        t[CreatureField.StrengthExceptional] = t[CreatureField.StrengthExceptionalPermanent] = 0;
        long draws = r.Rng.Draws;
        r.Spells.Targets.Clear();
        r.Spells.Targets.Add(t);
        r.Spells.Routine(35, r.Current);
        Assert.True(r.Rng.Draws > draws);
        var e = Assert.Single(t.Effects);
        Assert.Equal(0x26, e[0]);
        Assert.InRange(e[3], 101, 108);
    }

    /// <summary>Curse's Restoration with no class it can restore (no level): the program raises a level byte at an
    /// unset index and the experience to 10,000,000; fixed, the hit points come back and nothing else changes.</summary>
    [OracleFact]
    public void Restoration_with_no_class_keeps_levels_and_experience_with_the_fix()
    {
        var r = Build(Of("lowroutine").First(c => c.GetProperty("spell").GetInt32() == 56));
        var t = r.All[1];
        for (int i = 0; i < 8; i++)
            t.Record[0x109 + i] = 0;
        t[CreatureField.DrainLevels] = 1;
        t[CreatureField.DrainHp] = 4;
        t.SetDWord(CreatureField.Experience, 100);
        byte hp = t[FightRules.Hp];
        var before = (byte[])t.Record.Clone();
        r.Spells.Targets.Clear();
        r.Spells.Targets.Add(t);
        r.Effects.RaceLevelLimit = (_, _) => false;
        r.Effects.LevelStats = _ => { };
        r.Spells.Routine(56, r.Current);
        Assert.Equal(100u, t.DWord(CreatureField.Experience));
        Assert.Equal(before.AsSpan(0x109, 16).ToArray(), t.Record.AsSpan(0x109, 16).ToArray());
        Assert.Equal((byte)(hp + 4), t[FightRules.Hp]);
        Assert.Equal(0, t[CreatureField.DrainLevels]);
    }

    /// <summary>Curse's Restoration on a class past its experience table (docs/re/original-bugs.md "Curse: Restoration
    /// past the experience table"): the table DS:4293 ends with level 12's threshold; the program reads the flag bytes
    /// after it as level 13's (1 for the magic-user, class 5) and raises a level 12 magic-user to 13; fixed, no class
    /// past the table is chosen (as on a module, whose rows carry no such bytes).</summary>
    [OracleFact]
    public void Restoration_past_the_experience_table_gives_no_level_with_the_fix()
    {
        foreach (bool asProgram in new[] { true, false })
        {
            var r = Build(Of("lowroutine").First(c => c.GetProperty("spell").GetInt32() == 56));
            Assert.NotNull(r.Spells.CotabExperienceRows);
            r.Spells.CotabExperienceRows = Kit.Value.CotabExperienceRows; // the program's bytes (a game folder)
            r.Spells.CotabAsProgram = asProgram;
            var t = r.All[1];
            for (int i = 0; i < 8; i++)
                t.Record[0x109 + i] = 0;
            t.Record[0x109 + 5] = 12;
            t[CreatureField.DrainLevels] = 1;
            t[CreatureField.DrainHp] = 4;
            t.SetDWord(CreatureField.Experience, 100);
            r.Spells.Targets.Clear();
            r.Spells.Targets.Add(t);
            r.Effects.RaceLevelLimit = (_, _) => false;
            r.Effects.LevelStats = _ => { };
            r.Spells.Routine(56, r.Current);
            Assert.Equal(asProgram ? 13 : 12, t.Record[0x109 + 5]);
            Assert.Equal(100u, t.DWord(CreatureField.Experience));
            Assert.Equal(0, t[CreatureField.DrainLevels]);
        }
    }

    /// <summary>Curse's Poison when the caster has no last target: the program runs the immunities (class 9) on a nil
    /// record; fixed, they are skipped and the poisonous touch (handler 0x40) still runs.</summary>
    [OracleFact]
    public void Poison_with_no_last_target_skips_the_immunities_with_the_fix()
    {
        var r = Build(Of("highroutine").First(c => c.GetProperty("spell").GetInt32() == 68));
        r.Fight.Record(r.Current).Other = null;
        foreach (var t in r.Case.GetProperty("targets").EnumerateArray())
            r.Spells.Targets.Add(r.All[t.GetInt32()]);
        r.Spells.Routine(68, r.Current);
        Assert.Equal(0x40, r.Effects.Cells.PendingEffect);
    }
}

public partial class CotabSpellProgramTests
{
    /// <summary>Dimension Door onto a taken square (the oracle's blocked map cases): the program leaves the caster with
    /// icon size 0 on the aimed square, off the map; fixed (docs/re/original-bugs.md "Curse: Dimension Door onto a taken
    /// square"), the caster stays on the square it left with its size, and the line is still shown.</summary>
    [OracleFact]
    public void Dimension_door_onto_a_taken_square_leaves_the_caster_in_place_with_the_fix()
    {
        int blocked = 0;
        foreach (var k in Of("lowroutine").Where(c => c.GetProperty("spell").GetInt32() == 83 && c.TryGetProperty("cells", out _)))
        {
            int cur = k.GetProperty("current").GetInt32();
            var place = k.GetProperty("places")[cur];
            var after = k.GetProperty("result").GetProperty("slots")[cur];
            if (after[3].GetInt32() != 0)
                continue; // placed: the fix changes nothing (the replay of every case checks it)
            blocked++;
            var map = new CombatMap(Kit.Value.Tables);
            var r = Build(k, _ => map);
            SetUpMap(k, r, map, []);
            r.Spells.CotabAsProgram = false;
            if (k.TryGetProperty("aim", out var aim))
                r.Spells.Aim = (aim[0].GetInt32(), aim[1].GetInt32());
            var events = new List<EffectEvent>();
            r.Spells.Event += (_, _, e) => events.Add(e);
            r.Spells.Routine(83, r.Current);
            int slot = cur + 1;
            Assert.Equal((place[0].GetInt32(), place[1].GetInt32()),
                ((byte)map.SlotPosition(slot).X, (byte)map.SlotPosition(slot).Y));
            Assert.Equal(place[2].GetInt32(), map.SlotSize(slot));
            Assert.Equal(slot, map.Contents(place[0].GetInt32(), place[1].GetInt32()).Slot);
            Assert.Equal([EffectEvent.SpellTeleported], events);
        }
        Assert.True(blocked >= 5, $"only {blocked} blocked cases");
    }

    /// <summary>The aim fix (decided s111, docs/re/original-bugs.md): the computer's aim only finds an enemy's square,
    /// which is taken, so with the fix the AI never chooses Dimension Door (0xAEAB) and its aim finds no target.</summary>
    [OracleFact]
    public void The_ai_passes_dimension_door_over_with_the_fix()
    {
        var k = Of("lowroutine").First(c => c.GetProperty("spell").GetInt32() == 83 && c.TryGetProperty("cells", out _));
        var map = new CombatMap(Kit.Value.Tables);
        var r = Build(k, _ => map);
        SetUpMap(k, r, map, []);
        r.Spells.CotabAsProgram = false;
        Assert.False(MonsterAi.DecideCast(r.Fight, r.Current, 83, 0));
        Assert.False(r.Spells.AimAuto(r.Fight, r.Current, 83, out var t));
        Assert.Null(t);
    }
}
