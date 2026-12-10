using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cotab;
using static GoldBox.Core.Tests.Support.Opnd;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's area loop in the VM (docs/re/cotab-ecl.md §7; area loop <c>tpov_003c:3758</c>, OVR 0x4061; loader
/// <c>tpov_00a1:37b5</c>): the profile's area-loop rules, the area entry, the command-loop step and the save loader.
/// </summary>
public class CotabAreaLoopTests
{
    private static EclProfile C => EclProfiles.Cotab13;
    private const int F = 0x4C40, G = 0x4C41; // free global words

    private static EclAsm Asm() => new(0x8000);

    private sealed class Scripts(Dictionary<int, byte[]> blocks) : IEclScriptSource
    {
        public List<int> Loaded { get; } = [];
        public byte[]? LoadBlock(int disk, int script)
        {
            Loaded.Add(script);
            return blocks.GetValueOrDefault(script);
        }
    }

    /// <summary>Vector 0 adds 1 to F, vector 1 adds 4; vector 4 stores 16. <paramref name="v0"/> replaces vector 0's body.</summary>
    private static EclAsm Block(Func<EclAsm, EclAsm>? v0 = null)
    {
        var a = Asm().Vector(4, "v4").Vector(0, "v0").Vector(1, "v1")
            .Label("v4").Op(EclOpcodes.Save, Imm8(16), Mem(F)).Op(EclOpcodes.Exit)
            .Label("v1").Op(EclOpcodes.Add, Mem(F), Imm8(4), Mem(F)).Op(EclOpcodes.Exit)
            .Label("v0");
        return (v0 ?? (x => x.Op(EclOpcodes.Add, Mem(F), Imm8(1), Mem(F)))).Invoke(a).Op(EclOpcodes.Exit);
    }

    [Fact]
    public void Profiles_carry_the_area_loop_rules()
    {
        var c = C.AreaLoop;
        Assert.Equal(EclScriptSwitchShape.Cotab, c.ScriptSwitch);
        Assert.Equal((1, 82), (c.NewGameScript, c.NewGameAlternateScript));
        Assert.Equal((ushort)3, c.LeaveAreaProgramId);
        Assert.Equal(((byte)3, (byte)4), c.ViewFlagGameModes);
        Assert.Equal(((byte)4, (byte)3), c.EntryGameModes);
        Assert.Equal((ushort)0x7ED5, c.EdgeStepCell);
        Assert.Equal((ushort)0x7F3F, c.DivRemainderCell);
        Assert.Equal(((ushort)0x4BF0, (ushort)0x4BF1), c.StepFromCells);
        Assert.True(c.StepFromSignExtended && c.CommandReadWritesScriptId && c.InitKeepsLoadingFlag && c.InitStoresViewFlagRaw);

        var p = EclProfiles.Por13.AreaLoop;
        Assert.Equal(EclScriptSwitchShape.Por13, p.ScriptSwitch);
        Assert.Equal(EclVm.EdgeStepCell, p.EdgeStepCell);
        Assert.Equal(((ushort)0x49F0, (ushort)0x49F1), p.StepFromCells);
        Assert.Null(p.NewGameScript);
        Assert.Null(p.LeaveAreaProgramId);
        Assert.Null(p.ViewFlagGameModes);
        Assert.Null(p.DivRemainderCell);
        Assert.False(p.StepFromSignExtended || p.CommandReadWritesScriptId || p.InitKeepsLoadingFlag);

        var s = EclProfiles.Sotsb13.AreaLoop; // SotsbAreaLoopTests
        Assert.Equal(EclScriptSwitchShape.Cotab, s.ScriptSwitch);
        Assert.Equal(((byte)4, (byte)4), s.ViewFlagGameModes);
    }

    [Fact]
    public void A_step_writes_the_old_position_sign_extended_then_runs_vector_1()
    {
        var rig = VmRig.Of(Block(), profile: C);
        rig.Vm.SetCurrentScript(5, 1);
        rig.Memory.GameMode = 4; // the 3D view: tpov_0099:0b80 steps
        rig.Memory.Position.X = 0xFF; // -1: off the map's west edge
        rig.Memory.Position.Y = 3;
        rig.Memory.PictureShown = true;
        (ushort X, ushort Y)? seen = null;
        var res = rig.Vm.RunStepCommand(m =>
        {
            seen = (m.Read(0x4BF0), m.Read(0x4BF1)); // OVR 0x4279–0x428E: before the step
            m.Position.X = 0;
        }, leavesMap: true);
        Assert.Equal(((ushort)0xFFFF, (ushort)3), seen);
        Assert.True(res.Stepped);
        Assert.True(res.PositionChanged);
        Assert.False(res.AreaLoopEnded);
        Assert.Equal(1 + 4, rig[F]);
        Assert.Equal(1, rig[0x7ED5]);
        Assert.False(rig.Memory.PictureShown); // DS:8B7C = 0
        Assert.True(rig.Memory.PictureArmed);  // DS:8B7D = 1
        Assert.Equal(5, rig[0x4BF2]);          // the top-of-loop command read
    }

    [Fact]
    public void A_refused_step_runs_both_vectors_and_plays_no_sound()
    {
        var rig = VmRig.Of(Block(), profile: C);
        rig.Memory.Position.X = 4;
        rig.Memory.Position.Y = 4;
        var res = rig.Vm.RunStepCommand(_ => { });
        Assert.True(res.Stepped);
        Assert.False(res.PositionChanged);
        Assert.Equal(5, rig[F]);
    }

    /// <summary>
    /// The script switch <c>tpov_003c:3677</c> runs vector 4 before its view redraw: the start is announced before any
    /// of the new script's code, the end after its vectors 4, 0 and 1 (the Client keeps the old view between the
    /// start and the first redraw; DOSBox-X s122, script 1's view under script 3's entry text).
    /// </summary>
    [Fact]
    public void A_script_switch_announces_its_start_before_vector_4_and_its_end_after_vector_1()
    {
        var target = Block().Build();
        var rig = VmRig.Of(Block(a => a.Op(EclOpcodes.NewEcl, Imm8(17))), profile: C);
        rig.Vm.Scripts = new Scripts(new() { [17] = target });
        rig.Memory.Write(F, 0);
        var seen = new List<string>();
        rig.Vm.ScriptSwitchStarted += () => seen.Add($"start {rig[F]}");
        rig.Vm.ScriptSwitchRedrawn += () => seen.Add($"redraw {rig[F]}");
        rig.Vm.ScriptSwitchEnded += () => seen.Add($"end {rig[F]}");
        rig.Vm.RunStepCommand(_ => { });
        // No files loaded by this vector 4, so the rule draws no view: start (F as the old script left it), end (16 + 1 + 4).
        Assert.Equal(["start 0", "end 21"], seen);
    }

    [Fact]
    public void No_step_after_a_newecl_in_vector_0()
    {
        var target = Block().Build();
        var rig = VmRig.Of(Block(a => a.Op(EclOpcodes.NewEcl, Imm8(17))), profile: C);
        rig.Vm.Scripts = new Scripts(new() { [17] = target });
        rig.Memory.Write(0x4BF0, 0x55);
        bool stepped = false;
        var res = rig.Vm.RunStepCommand(_ => stepped = true);
        Assert.False(stepped);
        Assert.False(res.Stepped);
        Assert.Equal(0x55, rig[0x4BF0]);
        // The switch ran block 17's vectors 4, 0 and 1: 16 + 1 + 4.
        Assert.Equal(21, rig[F]);
        Assert.Equal(17, rig[0x4BF2]);
    }

    [Fact]
    public void Program_3_in_vector_0_ends_the_area_loop_without_a_step()
    {
        var rig = VmRig.Of(Block(a => a.Op(EclOpcodes.Program, Imm8(3))), profile: C);
        rig.Memory.Write(0x4BF0, 0x55);
        bool stepped = false;
        var res = rig.Vm.RunStepCommand(_ => stepped = true);
        Assert.False(stepped);
        Assert.True(res.AreaLoopEnded);
        Assert.False(rig.Vm.LeaveArea); // DS:4FE0 := 0 as the loop ends
        Assert.Equal(0x55, rig[0x4BF0]);
        Assert.Equal(0, rig[F]);       // vector 1 did not run
    }

    [Fact]
    public void A_host_stop_in_vector_0_does_not_step()
    {
        var rig = VmRig.Of(Block(), profile: C);
        rig.Vm.ExternalStop = true; // the host pauses the run
        bool stepped = false;
        var res = rig.Vm.RunStepCommand(_ => stepped = true);
        Assert.Equal(EclStopReason.ExternalStop, res.Last.Reason);
        Assert.False(stepped || res.Stepped);
        Assert.Equal(0, rig[F]);
    }

    [Fact]
    public void Only_the_top_of_loop_command_read_stores_the_script_id()
    {
        var rig = VmRig.Of(Block(), profile: C);
        rig.Vm.SetCurrentScript(9, 1);
        rig.Vm.CommandRead(false);
        Assert.Equal(0, rig[0x4BF2]);
        rig.Vm.CommandRead();
        Assert.Equal(9, rig[0x4BF2]);
        // PoR's AreaLoop writes $49F2 itself: the VM's command read does not.
        var por = VmRig.Of(new EclAsm().Op(EclOpcodes.Exit));
        por.Vm.SetCurrentScript(9, 0);
        por.Vm.CommandRead();
        Assert.Equal(0, por[0x49F2]);
    }

    [Fact]
    public void A_7ECA_command_runs_vector_1_with_7ECA_1_then_restores_bit_0()
    {
        var rig = VmRig.Of(Asm().Vector(1, "v1").Label("v1").Op(EclOpcodes.Save, Mem(0x7ECA), Mem(G)).Op(EclOpcodes.Exit), profile: C);
        rig.Memory.StoreRaw(0x7ECA, 3);
        var res = rig.Vm.RunLookCommand(); // the profile's Search / Look cell $7ECA
        Assert.False(res.Stepped);
        Assert.Equal(1, rig[G]);
        Assert.Equal(1, rig.Memory.Cells6B00[0x2CA]); // 3 AND 1
    }

    [Fact]
    public void The_camp_key_runs_vector_2_the_menu_and_vector_3_when_a_rest_was_interrupted()
    {
        var asm = Asm().Vector(2, "v2").Vector(3, "v3")
            .Label("v2").Op(EclOpcodes.Save, Imm8(1), Mem(G)).Op(EclOpcodes.Exit)
            .Label("v3").Op(EclOpcodes.Save, Imm8(2), Mem(G + 2)).Op(EclOpcodes.Exit);
        var rig = VmRig.Of(asm, profile: C);
        rig.Host.CampInterrupted.Enqueue(true);
        var res = rig.Vm.RunCampCommand();
        Assert.False(res.Stepped);
        Assert.False(res.AreaLoopEnded);
        Assert.Equal(1, rig[G]);
        Assert.Equal(2, rig[G + 2]);
        Assert.Contains("Program 9", rig.Host.Calls);
        rig.Vm.LeaveArea = true; // DS:4FE0 set: the key loop is not entered
        rig.Memory.Write(G, 0);
        Assert.True(rig.Vm.RunCampCommand().AreaLoopEnded);
        Assert.Equal(0, rig[G]);
    }

    [Fact]
    public void A_newecl_in_the_camps_vector_3_switches_after_the_next_keys_vector_0_without_a_step()
    {
        // tpov_003c:3758: the camp key (:3094) does not run the switch :3677; its flag DS:47F9 stays set, the next key
        // runs vector 0 (:3607(DS:4FC3)) of the block NEWECL already loaded, then, the flag set, :3677 instead of the
        // step. ECL2 block 1, ECL3 block 17
        // and ECL4 block 32 reach a NEWECL from vector 3 (s150 scan).
        var target = Block().Build();
        var asm = Block(a => a.Op(EclOpcodes.Save, Imm8(7), Mem(G))).Vector(2, "v2").Vector(3, "v3")
            .Label("v2").Op(EclOpcodes.Exit)
            .Label("v3").Op(EclOpcodes.NewEcl, Imm8(17)).Op(EclOpcodes.Exit);
        var rig = VmRig.Of(asm, profile: C);
        rig.Vm.Scripts = new Scripts(new() { [17] = target });
        rig.Vm.SetCurrentScript(9, 1);
        rig.Host.CampInterrupted.Enqueue(true);
        rig.Vm.RunCampCommand();
        Assert.True(rig.Vm.ScriptChanged);
        Assert.Equal(0, rig[F]); // not switched yet
        bool stepped = false;
        var res = rig.Vm.RunStepCommand(_ => stepped = true);
        Assert.False(stepped);
        Assert.False(res.Stepped);
        Assert.Equal(0, rig[G]);  // the old block's vector 0 is gone: NEWECL loaded block 17 at once
        Assert.Equal(21, rig[F]); // block 17's vector 0 (F + 1, overwritten), then the switch: vectors 4, 0 and 1
        Assert.False(rig.Vm.ScriptChanged);
    }

    [Fact]
    public void The_forward_key_sets_7ED5_only_off_the_grid_through_a_passable_face()
    {
        var rig = VmRig.Of(Block(), profile: C);
        var p = rig.Memory.Position;
        p.X = 15; p.Y = 3; p.Facing = 2; // east, on the east edge
        rig.Memory.Write(0x7ED5, 1);
        Assert.False(rig.Vm.ForwardKey(0)); // impassable face: $7ED5 = 0
        Assert.Equal(0, rig[0x7ED5]);
        Assert.True(rig.Vm.ForwardKey(1));
        Assert.Equal(1, rig[0x7ED5]);
        Assert.Equal(15, p.X);
        p.X = 7;
        Assert.False(rig.Vm.ForwardKey(1)); // inside the grid
        Assert.Equal(0, rig[0x7ED5]);
        p.X = 0; p.Y = 0; p.Facing = 7; // north-west from the corner
        Assert.True(rig.Vm.ForwardKey(2));
    }

    [Fact]
    public void The_step_runs_only_in_mode_4_and_7EC9_255_cancels_it()
    {
        var rig = VmRig.Of(Block(), profile: C);
        int steps = 0;
        rig.Memory.GameMode = 4;
        rig.Vm.RunStepCommand(_ => steps++);
        Assert.Equal(1, steps);
        // vector 0 sets $7EC9 = 255: no step, the cell back to 0
        var cancel = VmRig.Of(Block(a => a.Op(EclOpcodes.Save, Imm16(255), Mem(0x7EC9))), profile: C);
        cancel.Memory.GameMode = 4;
        cancel.Vm.RunStepCommand(_ => steps++);
        Assert.Equal(1, steps);
        Assert.Equal(0, cancel[0x7EC9]);
        // the command read clears it; mode 3 does not step
        var c2 = VmRig.Of(Block(), profile: C);
        c2.Memory.StoreRaw(0x7EC9, 300);
        c2.Memory.GameMode = 3;
        c2.Vm.RunStepCommand(_ => steps++);
        Assert.Equal(1, steps);
        Assert.Equal(0, c2[0x7EC9]);
    }

    [Fact]
    public void A_new_game_starts_script_1_and_the_4FD5_start_script_82()
    {
        var one = Block().Build();
        var rig = VmRig.Of(Block(), profile: C);
        var src = new Scripts(new() { [1] = one, [82] = one });
        rig.Vm.Scripts = src;
        rig.Memory.Disk = 2;
        rig.Memory.StoreRaw(0x4BE6, 0); // the rig's own init left 1
        var r = rig.Vm.RunLoadedGame();
        Assert.Equal(EclStopReason.Exit, r.Reason);
        Assert.Equal([1], src.Loaded);
        Assert.Equal(1, rig[0x4BF2]);
        Assert.Equal(3, rig.Memory.GameMode); // DS:4FD3 = 4, then 3 with $4BE6 = 0 at entry
        Assert.False(rig.Vm.LoadingSave);     // DS:4FDB = 0 after vector 4

        var alt = VmRig.Of(Block(), profile: C);
        var src2 = new Scripts(new() { [82] = one });
        alt.Vm.Scripts = src2;
        alt.Vm.NewGameAlternate = true;
        alt.Memory.StoreRaw(0x4BE6, 1);
        var party = new EclParty();
        party.Members.AddRange([CotabPartyOpcodeTests.Member("A"), CotabPartyOpcodeTests.Member("B"), CotabPartyOpcodeTests.Member("C")]);
        party.CurrentIndex = 1;
        alt.Memory.Party = party;
        alt.Memory.Write(0x7F3E, 3);
        alt.Vm.RunLoadedGame();
        Assert.Equal([82], src2.Loaded);
        Assert.Equal(0, alt[0x4BF2]);        // vector 4 only: no $4BF2 write
        Assert.Equal(4, alt.Memory.GameMode);
        Assert.Empty(party.Members);         // the demo's tpov_00a7:3a25(1, 1) until the list is empty
        Assert.Equal(3, alt[0x7F3E]);        // p2 = 1: the party size is not counted down
    }

    /// <summary>A loaded game ($4BF2 = 7) whose vector 4 is <paramref name="v4"/>; the events the area entry raised, in order.</summary>
    private static (List<string> Events, VmRig Rig) LoadedEntry(Func<EclAsm, EclAsm> v4, int script = 7, int viewFlag = 1)
    {
        var block = v4(Asm().Vector(4, "v4").Vector(0, "v0").Vector(1, "v0").Label("v0").Op(EclOpcodes.Exit).Label("v4"))
            .Op(EclOpcodes.Exit);
        var rig = VmRig.Of(block, profile: C);
        rig.Vm.Scripts = new Scripts(new() { [1] = block.Build() });
        rig.Memory.Disk = 2;
        rig.Memory.Write(0x4BF2, (ushort)script);
        rig.Memory.StoreRaw(0x4BE6, (ushort)viewFlag);
        if (script != 0)
            rig.Vm.SetCurrentScript(script, 2);
        var events = new List<string>();
        rig.Vm.EntryInterfaceDue += () =>
        {
            events.Add("interface");
            GoldBox.Core.Explore.CotabPictures.InterfaceRedraw(rig.Memory, outdoors: false, leftArea: false); // tpov_00ed:2a29
        };
        rig.Vm.EntryViewRedraw += () => events.Add(rig.Memory.BigPictureRedraw ? "view" : "view without DS:759A");
        rig.Vm.EntryLayoutDrawn += () => events.Add("layout");
        Assert.Equal(EclStopReason.Exit, rig.Vm.RunLoadedGame().Reason);
        return (events, rig);
    }

    [Fact]
    public void A_loaded_games_vector_4_is_followed_by_the_redraw_and_the_view()
    {
        // tpov_003c:3852: DS:4FD3 != 3 and DS:4FDB != 0: with DS:8B88 = 1 the redraw tpov_00ed:2a29, then DS:759A := 1 and
        // the view redraw tpov_010d:00ba (save A: the arm picture comes down after the opening's text).
        var (events, rig) = LoadedEntry(a => a.Op(EclOpcodes.Picture, Imm8(2)));
        Assert.Equal(["interface", "view"], events);
        Assert.False(rig.Memory.EntryLayoutDue); // DS:8B88 := 0 by the redraw's mode 4
        Assert.False(rig.Vm.LoadingSave);

        // CLEARBOX in vector 4 clears DS:8B88: the view redraw alone.
        Assert.Equal(["view"], LoadedEntry(a => a.Op(EclOpcodes.ClearBox)).Events);
        // On the overland (DS:4FD3 = 3) nothing is drawn after the vector.
        Assert.Empty(LoadedEntry(a => a, viewFlag: 0).Events);
        // A script word of 0 (a new game's memory) starts with DS:8B88 = 0: the view redraw alone under DS:4FDB.
        Assert.Equal(["view"], LoadedEntry(a => a, script: 0).Events);
        // Not a loaded game (DS:4FDB = 0): nothing.
        var fresh = VmRig.Of(Block(), profile: C);
        fresh.Vm.Scripts = new Scripts(new() { [1] = Block().Build() });
        fresh.Memory.Disk = 2;
        int raised = 0;
        fresh.Vm.EntryInterfaceDue += () => raised++;
        fresh.Vm.EntryViewRedraw += () => raised++;
        fresh.Vm.RunAreaEntry();
        Assert.Equal(0, raised);
    }

    [Fact]
    public void The_load_pair_draws_the_layout_once_after_the_overland()
    {
        // tpov_003c:0d8d: LOADFILES and LOADPIECES both ran in this loop (DS:47FC / 47FD), DS:4FD4 = 3, DS:4FD3 != 3 and
        // DS:8B88 set: the 3D layout, list and position line; DS:8B88 := 0, so the loop's redraw is the view alone.
        Func<EclAsm, EclAsm> pair = a => a
            .Op(EclOpcodes.LoadFiles, Imm8(255), Imm8(255), Imm8(255))
            .Op(EclOpcodes.LoadPieces, Imm8(255), Imm8(255), Imm8(255));
        var (events, rig) = LoadedEntry(a => pair(a.Op(EclOpcodes.Save, Imm8(0), Mem(0x4BE6)).Op(EclOpcodes.Save, Imm8(1), Mem(0x4BE6))));
        Assert.Equal(["layout", "view"], events);
        Assert.True(rig.Memory.FilesLoadedInLoop && rig.Memory.PiecesLoadedInLoop);
        // With the mode before still 3D (DS:4FD4 != 3) the pair draws nothing and DS:8B88 stays for the loop's redraw.
        Assert.Equal(["interface", "view"], LoadedEntry(pair).Events);
        // One of the two alone: nothing.
        Assert.Equal(["interface", "view"], LoadedEntry(a => a.Op(EclOpcodes.Save, Imm8(0), Mem(0x4BE6))
            .Op(EclOpcodes.Save, Imm8(1), Mem(0x4BE6)).Op(EclOpcodes.LoadFiles, Imm8(255), Imm8(255), Imm8(255))).Events);
    }

    [Fact]
    public void A_loaded_game_keeps_the_saved_script_bytes()
    {
        var rig = VmRig.Of(Block(), profile: C);
        var src = new Scripts([]);
        rig.Vm.Scripts = src;
        rig.Memory.Write(0x4BF2, 7);
        rig.Vm.SetCurrentScript(7, 1);
        rig.Vm.RunLoadedGame();
        Assert.Empty(src.Loaded);
        Assert.Equal(16, rig[F]);
        // An area entry not from a save reloads the script by id.
        rig.Vm.LoadingSave = false;
        Assert.Throws<EclVmFault>(() => rig.Vm.RunAreaEntry());
        Assert.Equal([7], src.Loaded);
    }

    [Fact]
    public void The_loaders_map_rule_needs_4BE6_the_mode_and_a_first_wall_set()
    {
        var d = new byte[CotabSaveGame.Size];
        d[CotabSaveGame.OffMode] = 4;
        d[CotabSaveGame.OffWallSets] = 2;      // slot 1: WALLDEF id 2, symbol slot 1
        d[CotabSaveGame.OffWallSets + 2] = 1;
        d[CotabSaveGame.OffWallSets + 8] = 5;  // slot 3: id 5
        var sg = new CotabSaveGame(d);
        var on = sg.Load(1);
        Assert.True(on.ReadsMap);
        Assert.Equal([((short)2, (short)1), ((short)5, (short)0)], on.WallSetLoads);
        Assert.False(sg.Load(0).ReadsMap);
        Assert.True(sg.Load(0).BigPicture121);
        d[CotabSaveGame.OffMode] = 0;
        Assert.False(new CotabSaveGame(d).Load(1).ReadsMap);
        d[CotabSaveGame.OffMode] = 4;
        d[CotabSaveGame.OffWallSets] = 0;
        var noMap = new CotabSaveGame(d).Load(1);
        Assert.False(noMap.ReadsMap);
        Assert.Single(noMap.WallSetLoads);
    }

    private static string ShippedSave() => new[] { CotabData.Dir!, Path.Combine(CotabData.Dir!, "SAVE") }
        .Select(x => Path.Combine(x, "SAVGAMA.DAT")).First(File.Exists);

    private static byte[]? ReadBeside(string save, string name) =>
        new[] { Path.GetDirectoryName(save)!, CotabData.Dir!, Path.Combine(CotabData.Dir!, "SAVE") }
            .Select(x => Path.Combine(x, name)).FirstOrDefault(File.Exists) is { } f ? File.ReadAllBytes(f) : null;

    private static byte[] Bytes(Span<ushort> s) => System.Runtime.InteropServices.MemoryMarshal.AsBytes(s).ToArray();

    [CotabFact]
    public void The_shipped_save_loads_into_the_vm()
    {
        string path = ShippedSave();
        var bytes = File.ReadAllBytes(path);
        var sg = new CotabSaveGame(bytes);
        var memory = new EclMemory(profile: C);
        var vm = new EclVm(memory, new ScriptedEclHost());
        var load = sg.ApplyTo(vm, name => ReadBeside(path, name));

        Assert.Equal(bytes[CotabSaveGame.Off4B00..CotabSaveGame.Off7C00], Bytes(memory.Cells4900));
        Assert.Equal(bytes[CotabSaveGame.Off7C00..CotabSaveGame.Off7A00], Bytes(memory.Cells6B00));
        Assert.Equal(bytes[CotabSaveGame.Off7A00..CotabSaveGame.OffScript], Bytes(memory.Cells9700));
        Assert.Equal(bytes[CotabSaveGame.OffScript..CotabSaveGame.OffPosition], memory.ScriptArea[..CotabSaveGame.ScriptSize].ToArray());
        Assert.Equal(sg.Position.ToArray(), new[] { memory.Position.X, memory.Position.Y, memory.Position.Facing,
            memory.Position.WallAhead, memory.Position.EventByte });
        Assert.Equal(sg.DiskCell, memory.Disk);
        Assert.Equal(sg.Disk, memory.Disk);           // the writer copies the disk byte into $7F12
        Assert.Equal((sg.Mode, (byte)0), (memory.PreviousGameMode, memory.GameMode));
        Assert.Equal(sg.PartySize, memory.Party!.Members.Count);
        Assert.Equal(0, sg.ScriptId);                 // a new game
        var plain = sg.Load(sg.Cell(0x4BE6));
        Assert.Equal((plain.ReadsMap, plain.BigPicture121), (load.ReadsMap, load.BigPicture121));
        Assert.Equal(plain.WallSetLoads, load.WallSetLoads);
        // tpov_00a1:360a per member: slots 0..n-1 and $7F3E = n; tpov_00a1:0c90: three roster files per member
        Assert.Equal(Enumerable.Range(0, sg.PartySize).Select(i => (byte)i), memory.Party.Members.Select(c => c[CreatureField.IconOrder]));
        Assert.Equal(sg.PartySize, memory.Read(0x7F3E));
        Assert.Equal(3 * sg.PartySize, load.ErasedFiles.Count);
        Assert.DoesNotContain(load.ErasedFiles, f => f.StartsWith('.'));
        Assert.Equal(((byte)(sg.Cell(0x4BFF) >> 1), (byte)(sg.Cell(0x4BFF) & 1), (byte)sg.Cell(0x4BFC)), (load.Ds4FD7, load.Ds4FD8, load.Ds4FC2));
    }

    /// <summary>
    /// LoadChar on the VM's loader (<c>tpov_00a1:22a0</c> per member, <see cref="EclVm.CotabLoadRecalc"/>): the shipped
    /// save A with the members of a private fixture (items, specials, class changes) loads to the records and items
    /// the program wrote after the same Load in DOSBox-X (Save Current Game D), stale far pointers aside; the game
    /// speed $4BFC goes to DS:4FC2.
    /// </summary>
    [CotabTheory]
    [InlineData("items2")]
    [InlineData("swg")]
    [InlineData("npc")] // items2 with members 2, 4 and 6 as NPCs (0xF7 = 0x8A): the second 03c6 of tpov_00a1:360a (s125)
    public void A_load_recalculates_each_member_as_the_program(string fixture)
    {
        string dir = Path.Combine(CotabData.Fixtures!, fixture);
        string save = ShippedSave();
        var sg = new CotabSaveGame(File.ReadAllBytes(save));
        var memory = new EclMemory(profile: C);
        var vm = new EclVm(memory, new ScriptedEclHost());
        GoldBox.Characters.CotabVmHooks.Attach(vm, GoldBox.Characters.CotabProgram.Open(CotabData.Dir!), faithful: true);
        sg.ApplyTo(vm, name =>
            File.Exists(Path.Combine(dir, name + ".in")) ? File.ReadAllBytes(Path.Combine(dir, name + ".in"))
            : name.EndsWith(".SWG", StringComparison.OrdinalIgnoreCase) ? null : ReadBeside(save, name));
        Assert.DoesNotContain(vm.Diagnostics, d => d.Contains("LoadChar", StringComparison.Ordinal));
        Assert.Equal((byte)sg.Cell(0x4BFC), memory.GameSpeed);

        // stale far pointers: effects 0xF2, items 0x14D, readied 0x151-0x184, next 0x189, combat 0x18D
        static bool Stale(int o) => o is >= 0xF2 and < 0xF6 || o is >= 0x14D and < 0x185 || o is >= 0x189 and < 0x191;
        var members = memory.Party!.Members;
        Assert.Equal(6, members.Count);
        for (int k = 0; k < members.Count; k++)
        {
            var want = File.ReadAllBytes(Path.Combine(dir, $"CHRDATD{k + 1}.SAV"));
            var got = members[k].Record;
            Assert.Equal(want.Length, got.Length);
            var diff = Enumerable.Range(0, want.Length).Where(o => !Stale(o) && want[o] != got[o]).Select(o => $"0x{o:X3}").ToList();
            Assert.True(diff.Count == 0, $"member {k + 1}: {string.Join(' ', diff)}");
            string swg = Path.Combine(dir, $"CHRDATD{k + 1}.SWG");
            var items = File.Exists(swg) ? File.ReadAllBytes(swg).Chunk(63).ToList() : [];
            Assert.Equal(items.Count, members[k].Items.Count);
            for (int n = 0; n < items.Count; n++)
            {
                var (a, b) = (items[n].ToArray(), members[k].Items[n].ToArray());
                a.AsSpan(0x2A, 4).Clear();
                Assert.Equal(a, b);
            }
        }
    }

    [CotabFact]
    public void The_engine_save_route_loads_the_same_vm_state()
    {
        string path = ShippedSave();
        var bytes = File.ReadAllBytes(path);
        var direct = new EclMemory(profile: C);
        new CotabSaveGame(bytes).ApplyTo(new EclVm(direct, new ScriptedEclHost()), name => ReadBeside(path, name));

        // The importer's route: SAVGAMA.DAT → engine save (saves/a.json) → original files → the same loader.
        var doc = CotabEngineSave.FromOriginal(bytes, name => ReadBeside(path, name), new SaveModuleRef { Id = "cotab" },
            source: new SourceRef { Container = "SAVGAMA.DAT" });
        var files = CotabEngineSave.ToOriginalFiles(doc, 'A').ToDictionary(f => f.Name, f => f.Bytes, StringComparer.OrdinalIgnoreCase);
        var viaEngine = new EclMemory(profile: C);
        var sg = new CotabSaveGame(files[CotabSaveGame.FileName('A')]);
        sg.ApplyTo(new EclVm(viaEngine, new ScriptedEclHost()), name => files.GetValueOrDefault(name));

        Assert.Equal(Bytes(direct.Cells4900), Bytes(viaEngine.Cells4900));
        Assert.Equal(Bytes(direct.Cells6B00), Bytes(viaEngine.Cells6B00));
        Assert.Equal(Bytes(direct.Cells9700), Bytes(viaEngine.Cells9700));
        Assert.Equal(direct.ScriptArea.ToArray(), viaEngine.ScriptArea.ToArray());
        Assert.Equal((direct.Position.X, direct.Position.Y, direct.Position.Facing, direct.Disk, direct.PreviousGameMode),
            (viaEngine.Position.X, viaEngine.Position.Y, viaEngine.Position.Facing, viaEngine.Disk, viaEngine.PreviousGameMode));
        Assert.Equal(direct.Party!.Members.Count, viaEngine.Party!.Members.Count);
        for (int k = 0; k < direct.Party.Members.Count; k++)
        {
            Assert.Equal(direct.Party.Members[k].Record, viaEngine.Party.Members[k].Record);
            Assert.Equal(direct.Party.Members[k].Items.Count, viaEngine.Party.Members[k].Items.Count);
            Assert.Equal(direct.Party.Members[k].Effects.Count, viaEngine.Party.Members[k].Effects.Count);
        }
    }
}
