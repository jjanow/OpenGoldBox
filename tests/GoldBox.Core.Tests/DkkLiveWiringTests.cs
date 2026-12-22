using GoldBox.Core.Doors;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// The effect engine as play builds it for Death Knights: the engine outside fights (<see cref="PorGame.OutsideEffects"/>) and a
/// fight of the ordinary host. The rules themselves are compared with the program in DkkEffectsTests and DkkCommonProgramTests.
/// </summary>
public sealed class DkkLiveWiringTests
{
    private static readonly Lazy<string> Module =
        new(() => TestImportCache.Import("dkk-module", DkkData.Dir!, importer: (g, o) => DkkImporter.Import(g, o)).Dir);

    [DkkFact]
    public void A_drain_outside_a_fight_takes_a_level()
    {
        var content = GameModule.OpenContent(Module.Value);
        var player = new PorPlayer(new ScriptedEclHost { AnswerFallback = new Random(1) },
            new ScriptedEncounterUi { StopWhenInputMissing = true }, new RecordingCombatRunner(), new NoUi());
        var g = PorGame.LoadDkkSave(content, PorViewArt.Load(content), Path.Combine(DkkData.Dir!, "SAVGAMA.PTY"), player, 1);
        foreach (var fx in new[] { g.OutsideEffects, Assert.IsType<EffectHandlers>(g.Vm.Effects) })
        {
            Assert.True(fx.Dkk);
            Assert.NotNull(fx.DkkTraining);
            Assert.NotNull(fx.DkkClassRecalc);
        }
        var c = g.Memory.Party!.Members[0];
        int Levels() => Enumerable.Range(0, 8).Sum(i => (sbyte)c[CreatureField.Levels + i]);
        int levels = Levels(), max = c.HpMax;
        g.OutsideEffects.DkkDrain(c, 1);
        Assert.Equal(levels - 1, Levels());
        Assert.True(c.HpMax < max);
        Assert.Equal(max, c.HpMaxBeforeDrain);
        // the maximum before the drain stays whole above 255 (docs/re/wide-hp.md section 7)
        c.HpMaxBeforeDrain = 0;
        (c.HpMax, c.Hp, c.HpRolled) = (600, 600, 600);
        g.OutsideEffects.DkkDrain(c, 1);
        Assert.Equal(600, c.HpMaxBeforeDrain);
        int left = c.HpMax; // the game's own ceiling for the levels held (tpov_0092:3454)
        Assert.InRange(left, 1, 599);
        for (int lost = 2; lost > 0; lost--) // both drained levels, each with its share of what is missing
            Assert.True(DkkTempleSpells.Restoration(c, new RestorationCalls(g.OutsideEffects.DkkTraining!)));
        Assert.Equal((600, 600), (c.HpMax, c.Hp));

        // no share to give back but a Constitution bonus to take off: the rolled hit points stop at 0
        g.OutsideEffects.DkkDrain(c, 2);
        c[CreatureField.Abilities + 4] = 19;
        (c.HpMaxBeforeDrain, c.HpMax, c.Hp, c.HpRolled) = (31, 30, 30, 1);
        Assert.True(DkkTempleSpells.Restoration(c, new RestorationCalls(g.OutsideEffects.DkkTraining!)));
        Assert.Equal((30, 30, 0), (c.HpMax, c.Hp, c.HpRolled));
    }

    private sealed class RestorationCalls(CokTraining training) : IDkkTempleCalls
    {
        public CokTraining? Training => training;
        public bool Ask(EclCharacter c, DkkTemple.Text line) => true;
        public void Say(EclCharacter c, DkkTemple.Text line) { }
        public void RemoveEffect(EclCharacter c, byte id, bool locked) { }
        public void Recalculate(EclCharacter c, int which) { }
        public void RestoreHitPoints(EclCharacter c, int amount) { }
        public void RemoveCurse(EclCharacter c) { }
        public byte Dice(int sides, int count) => 1;
        public void RecalculateClass(EclCharacter c) { }
    }

    [Fact]
    public void A_death_knights_record_has_no_second_class()
    {
        var c = new EclCharacter(new byte[DkkRecord.Size], DkkRecord.Size, CreatureLayout.Dkk);
        // Curse's race 7 and first level, and the levels before a drain
        c[0x74] = 7;
        c[0x109] = 9;
        c[CreatureField.LevelsOld] = 9;
        Assert.Equal(0, EclMemory.CotabSecondClassActive(c));
    }

    [DkkFact]
    public void A_fight_keeps_a_cloud_over_the_fallen()
    {
        var fight = new DkkFightFixture(3, 1, (1, 2)).Create();
        var map = Assert.IsType<CombatMap>(fight.Geometry);
        var c = fight.List.First(map.OnMap);
        var (x, y) = map.Position(c);
        map.Arena[x, y] = CombatMap.DkkCloud;
        map.Downed(c, fight.State, sound: false);
        Assert.Equal(CombatMap.DkkCloud, map.Arena[x, y]);
        Assert.False(map.OnMap(c));
    }

    /// <summary>Seeded fights of the ordinary host: the trigger classes the program calls (docs/re/dkk-effects.md) are reached
    /// in play, and the engine has what its handlers ask for (the slots of the readied items, the spell table, the map).</summary>
    [DkkFact]
    public void Fights_reach_the_trigger_classes()
    {
        var seen = new SortedDictionary<int, int>();
        var ran = new SortedSet<int>();
        var said = new SortedSet<string>();
        EffectHandlers? engine = null;
        for (int monster = 1; monster < 128; monster++)
        {
            var f = new DkkFightFixture((uint)monster, 2, (monster, 4));
            if (f.Monsters.Count == 0)
                continue;
            f.Starting = fight =>
            {
                var fx = Assert.IsType<EffectHandlers>(fight.Effects);
                Assert.True(fx is { Dkk: true, Cok: true, Cotab: true, InCombat: true });
                Assert.NotNull(fx.CokEquipment);
                Assert.NotNull(fx.CokWeapon);
                Assert.NotNull(fx.SpellTable);
                Assert.NotNull(fx.AuraRange);
                Assert.NotNull(fx.DkkTraining);
                engine = fx;
                fx.TriggerObserver = (cls, _) => seen[cls] = seen.GetValueOrDefault(cls) + 1;
                fx.HandlerObserver = (id, _, _, _) => ran.Add(id);
            };
            f.Host.Combat();
            said.UnionWith(engine!.Diagnostics);
        }
        string got = string.Join(" ", seen.Select(p => $"{p.Key}:{p.Value}")) + " | " + string.Join(" ", ran);
        int[] want = [0, 1, 2, 3, 4, 5, 6, 7, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 24];
        Assert.True(want.All(seen.ContainsKey), got);
        // the specials of the spell unit (tpov_00a3), each held by a shipped monster
        Assert.True(new[] { 78, 81, 85, 90, 100, 104 }.All(ran.Contains), got);
        Assert.True(said.Count == 0, string.Join("\n", said));
    }

    /// <summary>Class 8 as the fight is set up, before anyone acts: effect 0x59 is readied (its bit 0x10 cleared, tpov_0068:2112).</summary>
    [DkkFact]
    public void The_start_of_a_fight_runs_class_8()
    {
        var f = new DkkFightFixture(3, 1, (1, 2));
        var node = EffectHandlers.AddEffect(f.Party[0], 0x59, 0, 0x13, false);
        f.Create();
        Assert.Equal(0x03, node[3]);
    }

    /// <summary>Spell 112 (Mind Blank) adds effect 0x3A, which the program's class 9 leaves out: in play it stops the five
    /// effects of its handler tpov_0068:1063, and nothing else.</summary>
    [DkkFact]
    public void Mind_Blank_keeps_the_mind_free()
    {
        var f = new DkkFightFixture(3, 1, (1, 2));
        var fight = f.Create();
        var fx = Assert.IsType<EffectHandlers>(fight.Effects);
        Assert.Equal(0x3A, fx.SpellTable![112].Effect);
        var c = f.Party[0];
        EffectHandlers.AddEffect(c, 0x3A, 60, 0, false);
        byte After(byte pending)
        {
            fx.Cells.PendingEffect = pending;
            fx.Trigger(9, c, fight.State);
            return fx.Cells.PendingEffect;
        }
        foreach (byte id in (byte[])[0x0B, 0x23, 0x34, 0x3D, 0x6F])
        {
            fx.DkkMindBlankAsProgram = true;
            Assert.Equal(id, After(id));
            fx.DkkMindBlankAsProgram = false;
            Assert.Equal(0, After(id));
        }
        Assert.Equal(0x2A, After(0x2A));
    }

    private sealed class NoUi : IAreaUi
    {
        public DoorAction? ChooseDoorAction(DoorBarrier barrier, IReadOnlyList<DoorAction> choices) => null;
        public void Bump() { }
        public void Hold(TimeSpan time) { }
        public void Message(AreaMessage message) { }
        public bool Camp() => false;
    }
}
