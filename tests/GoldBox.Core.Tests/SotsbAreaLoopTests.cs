using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Tests.Support;
using static GoldBox.Core.Tests.Support.Opnd;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's area loop in the VM (docs/re/sotsb-party.md §4; <c>tpov_0050:3db9</c>, OVR 0x49C4; switch
/// <c>tpov_0050:3c5c</c>): Curse's loop with SotSB's new-game scripts and disks, the entry's party test, the members
/// removed at the end, and the clock's year carry.
/// </summary>
public class SotsbAreaLoopTests
{
    private static EclProfile S => EclProfiles.Sotsb13;
    private const int F = 0x4C40;

    private static EclAsm Asm() => new(0x8000);

    private sealed class Scripts(Dictionary<int, byte[]> blocks) : IEclScriptSource
    {
        public List<(int Disk, int Script)> Loaded { get; } = [];
        public byte[]? LoadBlock(int disk, int script)
        {
            Loaded.Add((disk, script));
            return blocks.GetValueOrDefault(script);
        }
    }

    /// <summary>DIV <c>tpov_0050:0149</c> (OVR 0xD54) stores the remainder v1 mod v2 in the view area at 0x67E, $7F3F,
    /// before the quotient, as Curse's (G9 s160).</summary>
    [Fact]
    public void Div_stores_the_remainder_in_7F3F()
    {
        var rig = VmRig.Of(Asm().Op(EclOpcodes.Div, Imm8(17), Imm8(5), Mem(F)).Op(EclOpcodes.Exit), null, null, S);
        rig.Run();
        Assert.Equal((3, 2), (rig[F], rig[0x7F3F]));
    }

    /// <summary>Vector 4 stores 16 in F, vector 0 adds 1, vector 1 adds 4.</summary>
    private static EclAsm Block() =>
        Asm().Vector(4, "v4").Vector(0, "v0").Vector(1, "v1")
            .Label("v4").Op(EclOpcodes.Save, Imm8(16), Mem(F)).Op(EclOpcodes.Exit)
            .Label("v1").Op(EclOpcodes.Add, Mem(F), Imm8(4), Mem(F)).Op(EclOpcodes.Exit)
            .Label("v0").Op(EclOpcodes.Add, Mem(F), Imm8(1), Mem(F)).Op(EclOpcodes.Exit);

    private static EclCharacter Member(string name, byte inPlay = 1)
    {
        var c = new EclCharacter(null, EclCharacter.SotsbRecordSize) { Name = name };
        c[0x1A7] = inPlay;
        return c;
    }

    private static EclParty Party(params EclCharacter[] members)
    {
        var p = new EclParty();
        p.Members.AddRange(members);
        p.CurrentIndex = 0;
        return p;
    }

    [Fact]
    public void The_profile_carries_the_area_loop_rules()
    {
        var s = S.AreaLoop;
        Assert.Equal(EclScriptSwitchShape.Cotab, s.ScriptSwitch);
        Assert.Equal((17, 3), (s.NewGameScript, s.NewGameAlternateScript));
        Assert.Equal(((byte)2, (byte)1), s.NewGameDisks);
        Assert.Null(s.LeaveAreaProgramId); // PROGRAM ids 0 and 9 only
        Assert.Equal(((byte)4, (byte)3), s.EntryGameModes);
        Assert.Equal((ushort)0x7ED5, s.EdgeStepCell);
        Assert.Equal((ushort)0x7ECA, s.SearchModeCell);
        Assert.Equal((ushort)0x7EC9, s.StepCancelCell);
        Assert.Equal((byte)4, s.StepGameMode);
        Assert.Equal(((ushort)0x4BF0, (ushort)0x4BF1), s.StepFromCells);
        Assert.Equal((ushort)0x4BC6, s.ClockFirstCell);
        Assert.Equal((ushort)100, s.ClockYearLimit);
        Assert.True(s.StepFromSignExtended && s.CommandReadWritesScriptId && s.InitKeepsLoadingFlag && s.ClockYearWraps
                    && s.EntryLeavesWhenPartyOut && s.PartyRemovedAtEnd);
        Assert.False(s.InitStoresViewFlagRaw);
        Assert.False(S.ScriptBytesSaved);
    }

    [Fact]
    public void A_new_game_starts_script_17_on_disk_2_and_the_demo_script_3_on_disk_1()
    {
        var one = Block().Build();
        var rig = VmRig.Of(Block(), profile: S);
        var src = new Scripts(new() { [17] = one, [3] = one });
        rig.Vm.Scripts = src;
        rig.Memory.Party = Party(Member("A"));
        rig.Memory.Disk = 1;
        rig.Memory.StoreRaw(0x4BE6, 0);
        var r = rig.Vm.RunAreaEntry();
        Assert.Equal(EclStopReason.Exit, r.Reason);
        Assert.Equal([(2, 17)], src.Loaded);
        Assert.Equal(2, rig.Memory.Disk);
        Assert.Equal(17, rig[0x4BF2]);
        Assert.Equal(16, rig[F]);
        Assert.Equal(3, rig.Memory.GameMode); // DS:67E7 = 4, then 3 with $4BE6 = 0
        Assert.False(rig.Vm.LeaveArea);

        var demo = VmRig.Of(Block(), profile: S);
        var src2 = new Scripts(new() { [3] = one });
        demo.Vm.Scripts = src2;
        demo.Vm.NewGameAlternate = true;
        var party = Party(Member("A", 0), Member("B"));
        demo.Memory.Party = party;
        demo.Memory.Write(0x7F3E, 2);
        demo.Vm.RunAreaEntry();
        Assert.Equal([(1, 3)], src2.Loaded);
        Assert.False(demo.Vm.LeaveArea); // DS:67F5 stays 0 with the demo flag set
        Assert.Equal(0, demo[0x4BF2]);
        Assert.Empty(party.Members);     // tpov_00ef:38a4(1, 1) until the list is empty
        Assert.Equal(2, demo[0x7F3E]);   // not counted down
    }

    [Fact]
    public void A_loaded_game_reloads_its_script_by_id()
    {
        var one = Block().Build();
        var rig = VmRig.Of(Block(), profile: S);
        var src = new Scripts(new() { [33] = one });
        rig.Vm.Scripts = src;
        rig.Memory.Party = Party(Member("A"));
        rig.Memory.Disk = 1;
        rig.Memory.Write(0x4BF2, 33);
        rig.Vm.RunLoadedGame();
        Assert.Equal([(1, 33)], src.Loaded); // SotSB saves no script bytes (tpov_007d:032c always loads)
        Assert.Equal(16, rig[F]);
        Assert.False(rig.Vm.LoadingSave);
    }

    [Fact]
    public void A_party_with_no_member_in_play_ends_the_loop_and_every_member_is_removed()
    {
        var one = Block().Build();
        var rig = VmRig.Of(Block(), profile: S);
        rig.Vm.Scripts = new Scripts(new() { [33] = one });
        var party = Party(Member("A", 0), Member("B", 0));
        rig.Memory.Party = party;
        rig.Memory.Write(0x7F3E, 2);
        rig.Memory.Write(0x4BF2, 33);
        rig.Vm.RunLoadedGame();
        Assert.True(rig.Vm.LeaveArea); // DS:67F5 = tpov_0050:3d56 at entry
        Assert.Equal(0, rig[F]);       // so the run loop tpov_0050:3bf2 dispatched nothing of vector 4
        Assert.Equal(33, rig[0x4BF2]); // the write after vector 4 is outside the run loop
        rig.Memory.GameMode = 4;
        int steps = 0;
        var c = rig.Vm.RunStepCommand(_ => steps++);
        Assert.True(c.AreaLoopEnded);
        Assert.Equal(0, steps);
        Assert.Equal(0, rig[F]);        // vector 0 did not run
        Assert.Empty(party.Members);    // tpov_00ef:38a4(1, 0) on each member
        Assert.Equal(0, rig[0x7F3E]);   // counted down
        Assert.False(rig.Vm.LeaveArea);
    }

    [Fact]
    public void A_step_runs_vectors_0_and_1_and_a_damage_that_kills_the_party_ends_the_loop()
    {
        var kill = Asm().Vector(4, "v4").Vector(0, "v0").Vector(1, "v1")
            .Label("v4").Op(EclOpcodes.Exit)
            .Label("v1").Op(EclOpcodes.Exit)
            .Label("v0").Op(EclOpcodes.Damage, Imm8(0xE0), Imm8(10), Imm8(10), Imm8(200), Imm8(0))
            .Op(EclOpcodes.Save, Imm8(7), Mem(F)).Op(EclOpcodes.Exit);
        var rig = VmRig.Of(kill, profile: S);
        rig.Vm.Scripts = new Scripts(new() { [33] = kill.Build() });
        var party = Party(Member("A"));
        party.Members[0][0x1B5] = 5;
        rig.Memory.Party = party;
        rig.Memory.Write(0x7F3E, 1);
        rig.Memory.Write(0x4BF2, 33);
        rig.Vm.RunLoadedGame();
        rig.Memory.GameMode = 4;
        int steps = 0;
        var c = rig.Vm.RunStepCommand(_ => steps++);
        Assert.Equal(0, steps);          // DS:67F5 set by DAMAGE: no step
        Assert.Equal(0, rig[F]);         // and the run loop stopped right after DAMAGE: the SAVE did not run
        Assert.True(c.AreaLoopEnded);
        Assert.Empty(party.Members);
    }

    [Fact]
    public void The_year_carry_wraps_at_100_and_ages_the_party()
    {
        var m = new EclMemory(profile: S) { Party = Party(Member("A")) };
        m.Party!.Members[0].SetWord(0x6E, 20);
        m.Write(0x4BC6 + GameClock.Years, 99);
        m.Write(0x4BC6 + GameClock.Months, 11);
        m.Write(0x4BC6 + GameClock.Days, 29);
        m.Write(0x4BC6 + GameClock.Hours, 23);
        m.Write(0x4BC6 + GameClock.TenMinutes, 5);
        m.Write(0x4BC6 + GameClock.Minutes, 9);
        Assert.Equal(0, m.SotsbAgeChanged.Value);
        GameClock.Advance(m, GameClock.Minutes, 1);
        Assert.Equal(0, m.Read(0x4BC6 + GameClock.Years));
        Assert.Equal(21, m.Party.Members[0].Word(0x6E));
        // tpov_010c:0240 also sets DS:7D44: the next fight's end runs the ageing test (the fight's engine shares the cell)
        Assert.Equal(1, m.SotsbAgeChanged.Value);
        var fx = new GoldBox.Core.Game.EffectHandlers(_ => 0) { SotsbAgeChanged = m.SotsbAgeChanged };
        Assert.Equal(1, fx.SotsbCell7D44);
        fx.SotsbCell7D44 = 0; // the fight's end clears it
        Assert.Equal(0, m.SotsbAgeChanged.Value);
    }

    /// <summary>DS:7D44 is one program global (s160): the VM's own effect engine (DAMAGE's class-12 run and the other
    /// handler calls outside a fight) shares the game's cell, so Haste <c>tpov_00a4:1002</c> run there is seen by the
    /// next fight's end.</summary>
    [Fact]
    public void The_vms_effect_engine_shares_the_age_changed_cell()
    {
        var m = new EclMemory(profile: EclProfiles.Sotsb13);
        var vm = new EclVm(m, new ScriptedEclHost());
        vm.Effects.SotsbCell7D44 = 1;
        Assert.Equal(1, m.SotsbAgeChanged.Value);
    }

    /// <summary>
    /// The shipped save (slot A, $4BF2 = 0: a new game) through the area loop's entry on the player's files: script 17
    /// from disk 2, vector 4, then forward-key commands with a host step that never moves (vectors 0 and 1 each time):
    /// no fault, no unhandled opcode, and the party stays in play.
    /// </summary>
    [SotsbFact]
    public void The_shipped_save_enters_its_area_and_runs_commands()
    {
        var dir = SotsbData.Open();
        var host = new ScriptedEclHost();
        var memory = new EclMemory(profile: S);
        SotsbVmTests.ApplyShippedSave(memory, SotsbData.Dir!);
        var vm = new EclVm(memory, host) { Scripts = new SotsbVmTests.AnyDisk(dir) };
        Assert.Equal(0, memory.Read(0x4BF2)); // the shipped save is a new game: the area loop picks script 17, disk 2
        var r = vm.RunLoadedGame();
        Assert.Equal(16, vm.CurrentScript); // script 17's vector 4 switches to 16 (its NEWECL, after it sets disk 1 through $7F12)
        Assert.Contains(r.Reason, new[] { EclStopReason.Exit, EclStopReason.NewScript });
        Assert.False(vm.LeaveArea);
        for (int k = 0; k < 5; k++)
        {
            memory.GameMode = 4;
            var c = vm.RunStepCommand(_ => { });
            Assert.DoesNotContain(c.Last.Reason, new[] { EclStopReason.Fault, EclStopReason.UnhandledOpcode });
            Assert.False(c.AreaLoopEnded);
        }
        Assert.NotEmpty(memory.Party!.Members);
        Assert.NotEqual(0, memory.Read(0x4BF2));
    }
}
