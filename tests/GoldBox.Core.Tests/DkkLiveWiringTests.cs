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

    private sealed class NoUi : IAreaUi
    {
        public DoorAction? ChooseDoorAction(DoorBarrier barrier, IReadOnlyList<DoorAction> choices) => null;
        public void Bump() { }
        public void Hold(TimeSpan time) { }
        public void Message(AreaMessage message) { }
        public bool Camp() => false;
    }
}
