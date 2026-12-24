using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// The PoD attack rows, the terrain check and the age flag reach a kit-made PoD fight: the attack runs PoD's attacks
/// PoD tpov_00a1:1403, the end of round and the AI's step PoD's terrain check PoD tpov_00e2:0caf, the clock's year carry
/// PoD tpov_00b2:02a1 and the Haste handler's PoD tpov_007c:0eb6 set the age flag the fight end's ageing reads, and PoD's
/// item table has the second bolt type 0x4A (PoD tpov_00ec:0ebf).
/// </summary>
public class PodAttackWiringTests
{
    private const int Rec = 0x1FE;

    private static Fight KitFight(EclMemory memory)
    {
        var p = PodProgram.Open(PodData.Dir!) ?? throw new InvalidOperationException("no GAME.EXE");
        var items = new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]);
        var kit = PodFight.Kit(p, items)!;
        return kit.Create(memory, new EncounterState(), _ => 0, new FightStartArea());
    }

    private static EclCharacter Creature(byte side)
    {
        var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Pod);
        c[FightRules.InPlay] = 1;
        c[FightRules.Hostile] = side;
        c[FightRules.Hp] = 20;
        return c;
    }

    private sealed class LogCalls(Fight fight, List<string> log) : PodAttackCalls(fight)
    {
        public override bool Roll(EclCharacter att, EclCharacter def, byte defense)
        {
            log.Add("roll");
            return false;
        }
        public override byte Distance(EclCharacter att, EclCharacter def) => 1;
    }

    private sealed class LogTerrain(List<string> log) : IPodTerrainCalls
    {
        public byte Scan(EclCharacter c)
        {
            log.Add("scan");
            return 0;
        }
        public bool Save(EclCharacter c, int type, int modifier) => false;
        public void AddWithMessage(EclCharacter c, byte id, ushort minutes, byte param, bool saved, EffectEvent message, string text) { }
        public void Handler(byte id, EclCharacter c, byte[]? node) { }
        public void SpellLost(EclCharacter c) { }
        public void Poisoned(EclCharacter c) { }
        public void AddEffect(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove) { }
        public void Dies(EclCharacter c, byte status) { }
        public void Class(EclCharacter c, int cls) { }
        public void Cut(EclCharacter c) { }
        public void Damage(EclCharacter c, ushort damage) { }
    }

    [PodFact]
    public void A_kit_made_PoD_fight_attacks_with_PoD_tpov_00a1_1403_and_checks_the_terrain_with_tpov_00e2_0caf()
    {
        var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
        var fight = KitFight(memory);
        Assert.True(fight.Pod);
        var a = Creature(0);
        var d = Creature(1);
        a[CreatureField.Attacks] = 1;
        fight.Record(a)[CombatRecord.AttackPhase] = 1;
        var log = new List<string>();
        fight.PodCalls = new LogCalls(fight, log);
        var outcome = fight.MakeAttack(a, d, false, null);
        Assert.Equal(["roll"], log);
        Assert.Equal(1, outcome.Attacks);
        Assert.Equal(1, fight.Record(a)[CombatRecord.MadeAttack]);

        var fx = Assert.IsType<EffectHandlers>(fight.Effects);
        fx.PodTerrainCalls = new LogTerrain(log);
        log.Clear();
        fight.Effects.Terrain(d, fight.State);                 // the end of round: (1, 0)
        fight.Effects.TerrainCotab(d, fight.State, true);      // the Move: (0, 0)
        var ai = Assert.IsType<PodAi>(Assert.IsType<FightKit.AllQuickController>(fight.Controller).Ai.PodTurn);
        ai.Calls.Terrain(d);                                   // the AI's step (PoD tpov_0062:0bca): (0, 0)
        Assert.Equal(["scan", "scan", "scan"], log);
    }

    [Fact]
    public void The_terrain_check_skips_the_stinking_cloud_at_the_end_of_round_and_saves_against_the_blade_barrier_only_when_asked()
    {
        var log = new List<string>();
        var fx = new EffectHandlers(_ => 0) { Cotab = true, PodRolls = true };
        var calls = new ScriptedTerrain(log);
        fx.PodTerrainCalls = calls;
        var c = Creature(1);
        var state = new FightState();
        calls.Kind = CombatMap.PodStinkingCloud;
        fx.TerrainPod(c, state, true, false);
        Assert.Empty(log);
        fx.TerrainPod(c, state, false, false);
        Assert.Equal(["save 0 0", "addmsg 31"], log); // failed: nausea
        log.Clear();
        calls.Kind = CombatMap.PodBladeBarrier;
        fx.TerrainPod(c, state, true, false);
        Assert.Equal(["class 9", "cut"], log);
        log.Clear();
        fx.TerrainPod(c, state, false, true);
        Assert.Equal(["class 9", "save 4 0", "cut"], log);
    }

    /// <summary>PoD DS:A7DC is the multi-target cell: the terrain check <c>tpov_00e2:0caf</c> sets it (<c>:0cc3</c>) for
    /// Mirror Image's handler <c>tpov_007c:0903</c> and leaves it 0 (<c>:1121</c>).</summary>
    [Fact]
    public void The_terrain_check_sets_and_clears_the_multi_target_cell_PoD_DS_A7DC()
    {
        var fx = new EffectHandlers(_ => 0) { Cotab = true, PodRolls = true };
        var calls = new ScriptedTerrain([]) { Kind = 0 };
        byte seen = 0xEE;
        calls.OnScan = () => seen = fx.Cells.MultiTarget;
        fx.PodTerrainCalls = calls;
        fx.Cells.MultiTarget = 0;
        fx.TerrainPod(Creature(1), new FightState(), false, false);
        Assert.Equal(1, seen);
        Assert.Equal(0, fx.Cells.MultiTarget);
        Assert.False(fx.PodInTerrain);
    }

    private sealed class ScriptedTerrain(List<string> log) : IPodTerrainCalls
    {
        public byte Kind;
        public Action? OnScan;
        public byte Scan(EclCharacter c)
        {
            OnScan?.Invoke();
            return Kind;
        }
        public bool Save(EclCharacter c, int type, int modifier)
        {
            log.Add($"save {type} {modifier}");
            return false;
        }
        public void AddWithMessage(EclCharacter c, byte id, ushort minutes, byte param, bool saved, EffectEvent message, string text) =>
            log.Add($"addmsg {id}");
        public void Handler(byte id, EclCharacter c, byte[]? node) => log.Add($"handler {id}");
        public void SpellLost(EclCharacter c) => log.Add("spell");
        public void Poisoned(EclCharacter c) => log.Add("poisoned");
        public void AddEffect(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove) => log.Add($"add {id}");
        public void Dies(EclCharacter c, byte status) => log.Add($"dies {status}");
        public void Class(EclCharacter c, int cls) => log.Add($"class {cls}");
        public void Cut(EclCharacter c) => log.Add("cut");
        public void Damage(EclCharacter c, ushort damage) { }
    }

    [Fact]
    public void The_clock_year_carry_sets_the_age_flag_PoD_tpov_00b2_02a1()
    {
        var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
        var g = memory.PodGlobals;
        g[PodExplore.ClockFirstByte + 6] = 99;
        g[PodExplore.ClockFirstByte + 5] = 11;
        g[PodExplore.ClockFirstByte + 4] = 29;
        Assert.Equal(0, memory.SotsbAgeChanged.Value);
        Assert.True(PodExplore.AdvanceClock(memory, 4, 1, []));
        Assert.Equal(1, memory.SotsbAgeChanged.Value);
    }

    [Fact]
    public void The_haste_handler_sets_the_age_flag_PoD_tpov_007c_0eb6()
    {
        var fx = new EffectHandlers(_ => 0) { Cotab = true, PodRolls = true };
        fx.UsePodEngine();
        var c = Creature(0);
        Assert.Equal(0, fx.SotsbCell7D44);
        fx.PodRun(0x27, c, new byte[9], false);
        Assert.Equal(1, fx.SotsbCell7D44);
        Assert.Equal(1, c.Record[0xB0]); // a year older
    }

    [PodFact]
    public void A_kit_made_fight_shares_the_game_age_flag_so_the_fight_end_ages()
    {
        var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
        var fight = KitFight(memory);
        memory.SotsbAgeChanged.Value = 1;
        Assert.Equal(1, Assert.IsType<EffectHandlers>(fight.Effects).SotsbCell7D44);
    }

    [Fact]
    public void The_PoD_item_table_puts_type_0x4A_in_the_bolts_slot_PoD_tpov_00ec_0ebf()
    {
        var items = new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]).WithPodTypes();
        Assert.Equal((byte)0x4A, items.SecondBoltType);
        var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Pod);
        var bolt = new byte[0x40];
        bolt[0x2E] = 0x4A;
        bolt[CombatRules.ItemEquipped] = 1;
        c.Items.Add(bolt);
        Assert.Same(bolt, FightRules.Equipment(c, items)[FightRules.SlotBolts]);
        Assert.Null(FightRules.Equipment(c, items.WithSotsbTypes())[FightRules.SlotBolts]);
    }

    [PodFact]
    public void The_PoD_kit_item_table_has_the_second_bolt_type()
    {
        var p = PodProgram.Open(PodData.Dir!)!;
        var kit = PodFight.Kit(p, new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]))!;
        Assert.Equal((byte)0x4A, kit.Items.SecondBoltType);
        Assert.Equal((byte)0x0C, kit.Items.BoltType);
    }

    [PodFact]
    public void The_kit_recalculation_reads_the_program_tables_and_is_left_unset_from_the_rules_files()
    {
        var p = PodProgram.Open(PodData.Dir!)!;
        var items = new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]);
        var ds = p.Program.Ds;
        var r = Assert.IsType<PodRecalc>(PodFight.Kit(p, items)!.PodRecalc);
        foreach (int off in new[] { PodRecalc.Thac0, PodRecalc.ClassItemBits, PodRecalc.ThiefBase, PodRecalc.Saves, PodRecalc.Spells })
            for (int k = 0; k < 16; k++)
                Assert.Equal(ds[off + k], r.D(off + k));
        // the rules files do not carry the recalculation's tables (class items DS:6DB2, thief DS:6DDB, saves DS:79FA)
        Assert.Null(PodFight.Kit(GoldBox.Data.Module.Pod.PodProgramImport.Decode(p), items)!.PodRecalc);
    }

    /// <summary>PoD tpov_00e2:149c on a kit-made fight: a surrendering creature (PodKitAiCalls.Surrender) leaves play
    /// with status 4 and 0 hit points, and PoD's drop list tpov_00e2:15a0 (not Curse's) takes its effects.</summary>
    [PodFact]
    public void Pod_out_of_play_tpov_00e2_149c_drops_pods_list()
    {
        var f = KitFight(new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } });
        var c = Creature(1);
        c.Effects.Add([0x03, 10, 0, 0, 0, 0, 0, 0, 0]); // on PoD's list, not on Curse's
        c.Effects.Add([0x07, 10, 0, 0, 0, 0, 0, 0, 0]); // on Curse's list, not on PoD's
        new PodKitAiCalls(f, new PodAim(f, new SpellTable(new Dictionary<int, SpellInfo>()))).Surrender(c);
        Assert.Equal(0, c[FightRules.InPlay]);
        Assert.Equal((byte)CreatureStatus.Unconscious, c[FightRules.Status]);
        Assert.Equal(0, c[FightRules.Hp]);
        Assert.DoesNotContain(c.Effects, e => e[0] == 0x03);
        Assert.Contains(c.Effects, e => e[0] == 0x07);
    }

    /// <summary>The gaze handler 0x3A (PoD tpov_007c:134e) on a kit-made fight: DS:AB3E's pick reaches the fight's
    /// pick (EffectHandlers.PodFightPick, PoD tpov_00a1:1f46, answered here), the picked creature fails its save and is
    /// stoned through the status line PoD tpov_00e2:0000.</summary>
    [PodFact]
    public void A_gaze_picks_through_the_fight_and_stones()
    {
        var f = KitFight(new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } });
        var fx = (EffectHandlers)f.Effects;
        fx.InCombat = true;
        var c = Creature(1);
        var t = Creature(0);
        int picks = 0;
        fx.PodSpellPickSeam = (s, spell) =>
        {
            picks++;
            Assert.Equal(0x3D, spell);
            s.Targets.Clear();
            s.Targets.Add(t);
            return true;
        };
        var unit = fx.PodEngine!;
        unit.Mode = 5;
        unit.CombatOf = _ => new PodCombat(new byte[0x16]);
        c[0x1EF] = t[0x1EF] = 1; // one of its own side: tpov_00ec:29f3 gives the side it fights against
        fx.PodRun(0x3A, c, null, false);
        Assert.Equal((1, 0), (picks, (int)t[0x1ED]));
        t[0x1EF] = 0;
        fx.PodRun(0x3A, c, null, false);
        Assert.Equal(2, picks);
        Assert.Equal(7, t[0x1ED]);
        Assert.Equal(0, t[0x1EE]);
    }

    /// <summary>The charm gaze 0x7C (PoD tpov_00bb:6b64) leaves DS:A7D5 at 10 in the program, so weapon blows pass for a
    /// spell until the next cast; ours clears it (docs/re/original-bugs.md).</summary>
    [PodTheory]
    [InlineData(false, 0)]
    [InlineData(true, 10)]
    public void The_charm_gaze_leaves_no_spell_behind(bool asProgram, int left)
    {
        var f = KitFight(new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } });
        var fx = (EffectHandlers)f.Effects;
        fx.InCombat = true;
        fx.MirrorAsProgram = asProgram;
        var c = Creature(1);
        var t = Creature(0);
        c[0x1EF] = 1;
        int picks = 0;
        fx.PodSpellPickSeam = (s, spell) =>
        {
            picks += spell == 10 ? 1 : 0;
            s.Targets.Clear();
            s.Targets.Add(t);
            return true;
        };
        var unit = fx.PodEngine!;
        unit.Mode = 5;
        unit.CombatOf = _ => new PodCombat(new byte[0x16]);
        fx.PodRun(0x7C, c, null, false);
        Assert.Equal((1, left), (picks, (int)fx.Cells.Spell));
    }

    /// <summary>Handler 0x73 (PoD tpov_007c:2e7e) reads DS:A7E9, the fight's natural 17+ hit (Fight.PodHighRoll): set,
    /// its target dies (status 6, tpov_00e2:0000); clear, nothing.</summary>
    [PodTheory]
    [InlineData(true, 6)]
    [InlineData(false, 0)]
    public void The_sharpness_handler_reads_the_fights_high_roll(bool high, int status)
    {
        var f = KitFight(new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } });
        var fx = (EffectHandlers)f.Effects;
        var t = Creature(0);
        var unit = fx.PodEngine!;
        unit.Mode = 5;
        unit.CombatOf = _ => new PodCombat(new byte[0x16]) { Target = t };
        f.PodHighRoll = high;
        fx.PodRun(0x73, Creature(1), null, false);
        Assert.Equal(status, t[0x1ED]);
    }

    /// <summary>The fight pick's aim carries the casting level PoD tpov_00ec:2d90(0, spell) (FightSpells.CasterLevel),
    /// the budget of 0x4F in the pick's mode 5: a character with no cleric, magic-user or ranger level casts at 6.</summary>
    [PodFact]
    public void The_pick_aim_carries_the_casting_level()
    {
        var f = KitFight(new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } });
        var fx = (EffectHandlers)f.Effects;
        var s = Assert.IsType<FightSpells>(f.Spells);
        var c = Creature(1);
        fx.CurrentCharacter = () => c;
        var aim = EffectHandlers.PodPickAim(f, s);
        Assert.NotNull(aim.CastLevelSeam);
        Assert.Equal(6, aim.CastLevelSeam!(0x4F));
        Assert.Equal(s.CasterLevel(0x4F), aim.CastLevelSeam(0x4F));
    }
}
