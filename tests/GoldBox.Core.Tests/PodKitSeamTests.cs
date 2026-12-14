using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// The PoD kit's seams for the other lanes: the icon cell table DS:3FC6 (PoD tpov_0135:0000) reaches the kit and its
/// maps, and PoD's backstab test (PoD tpov_00a1:2720) reads a live fight's combat record (our layout) at the right bytes.
/// </summary>
public class PodKitSeamTests
{
    private static PodProgram Program() => PodProgram.Open(PodData.Dir!) ?? throw new InvalidOperationException("no GAME.EXE");

    [PodFact]
    public void The_kit_carries_the_icon_cells_DS_3FC6_from_the_folder_and_from_the_rules_files()
    {
        var p = Program();
        var items = new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]);
        var want = p.Program.Ds.Slice(0x3FC6, FightKit.PodIconCellBytes).ToArray();
        foreach (var kit in new[] { PodFight.Kit(p, items)!, PodFight.Kit(PodProgramImport.Decode(p), items)! })
        {
            Assert.Equal(want, kit.PodIconCells);
            var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
            var fight = kit.Create(memory, new EncounterState(), _ => 0, new FightStartArea());
            var map = Assert.IsType<CombatMap>(fight.Geometry);
            Assert.Equal(want, map.PodIconCells);
            Assert.True(map.Pod);
            Assert.Equal(PodCombatGeometry.MaxCells, map.IconCells);
            Assert.True(Assert.IsType<EffectHandlers>(fight.Effects).PodRolls); // PoD's class dispatch and rolls
            Assert.Equal(0x1E, kit.Items.ArrowType);
            Assert.Equal(0x0C, kit.Items.BoltType);
            // PoD's AI unit tpov_0062 takes the automatic turns, with the kit's calls
            var ai = Assert.IsType<FightKit.AllQuickController>(fight.Controller).Ai;
            var pod = Assert.IsType<PodAi>(ai.PodTurn);
            Assert.IsType<PodKitAiCalls>(pod.Calls);
            Assert.Equal(kit.AiSteps, pod.Steps);
        }
    }

    /// <summary>PoD's end of round tpov_005f:0fdc runs the clock tpov_00b2:02e7(1, 1) on the global bytes 5..11 (FightKit.WirePodClock; s190 the Client's clock stood still in fights).</summary>
    [PodFact]
    public void The_end_of_round_minute_runs_PoDs_clock_and_effect_countdown()
    {
        var kit = PodFight.Kit(Program(), new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]))!;
        var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
        var fight = kit.Create(memory, new EncounterState(), _ => 0, new FightStartArea());
        memory.PodGlobals[PodClock.FirstGlobal + 1] = 9; // the minutes counter, global byte 5
        memory.PodGlobals[PodClock.FirstGlobal + 2] = 0;
        // a member with two timed effects (0x0C: an empty handler), in a camp interruption's fight (game mode 2 before)
        var m = new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod);
        byte[] ends = [0x0C, 1, 0, 0, 0, 0, 0, 0, 0], stays = [0x0C, 5, 0, 0, 0, 0, 0, 0, 0];
        m.Effects.Add(ends);
        m.Effects.Add(stays);
        memory.Party!.Members.Add(m);
        memory.PodGlobals[PodClock.PartySizeGlobal] = 1;
        memory.GameMode = 2;
        fight.MinutePassed!();
        Assert.Equal(0, memory.PodGlobals[PodClock.FirstGlobal + 1]); // the minute carried into the ten-minute counter (limit 10)
        Assert.Equal(1, memory.PodGlobals[PodClock.FirstGlobal + 2]);
        Assert.DoesNotContain(ends, m.Effects); // 1 minute left: removed
        Assert.Equal(4, stays[1]);              // 5 → 4
        Assert.Equal(2, memory.GameMode);       // the mode put back
    }

    [Fact]
    public void The_backstab_test_reads_the_facing_and_flank_count_of_a_live_record()
    {
        var a = new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod);
        var d = new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod);
        var rec = new CombatRecord();
        rec[CombatRecord.FlankCount] = 2; // PoD raw +0x0E
        rec[CombatRecord.Facing] = 5;     // PoD raw +8
        Assert.True(PodAimRules.IsBackstab(a, d, rec, _ => 1, null, () => 1, () => 5));
        Assert.False(PodAimRules.IsBackstab(a, d, rec, _ => 1, null, () => 1, () => 4));
        rec[CombatRecord.FlankCount] = 1;
        Assert.False(PodAimRules.IsBackstab(a, d, rec, _ => 1, null, () => 1, () => 5));
        // the raw bytes as PoD's memory holds them, loaded as a fight loads them
        var raw = new byte[PodCombatRecord.Size];
        raw[0x0E] = 3;
        raw[8] = 6;
        PodCombatRecord.Load(rec, raw);
        Assert.True(PodAimRules.IsBackstab(a, d, rec, _ => 1, null, () => 0, () => 6));
    }
}
