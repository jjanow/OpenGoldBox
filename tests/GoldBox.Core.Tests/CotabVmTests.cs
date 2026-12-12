using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por;
using Xunit.Abstractions;
using static GoldBox.Core.Tests.Support.Opnd;

namespace GoldBox.Core.Tests;

/// <summary>
/// The Curse handler set (docs/re/cotab-ecl.md): each handler and memory case that differs from PoR's or SotSB's, from
/// the program reading (Curse v1.3 GAME.OVR offsets in the comments), and (with <c>GOLDBOX_COTAB_DIR</c>) every
/// vector of every Curse block run headless.
/// </summary>
public class CotabVmTests(ITestOutputHelper output)
{
    private static EclProfile C => EclProfiles.Cotab13;
    private const int F = 0x4C40; // a free global word
    private const int RecordSize = 0x1A6;

    private static VmRig Rig(EclAsm asm, Action<EclMemory>? setup = null, EclVmPolicy? policy = null) =>
        VmRig.Of(asm, policy, setup, C);

    private static EclAsm Asm() => new(0x8000);

    private static EclCharacter Member(string name, Action<EclCharacter>? setup = null)
    {
        var c = new EclCharacter(null, RecordSize) { Name = name };
        setup?.Invoke(c);
        return c;
    }

    private static EclParty Party(params EclCharacter[] members)
    {
        var p = new EclParty();
        p.Members.AddRange(members);
        p.CurrentIndex = 0;
        return p;
    }

    private static IEnumerable<EclTraceHostCall> HostCalls(VmRig rig) => rig.Trace.Steps.SelectMany(s => s.HostCalls);

    // ---- Memory ------------------------------------------------------------------------------------------------------

    [Fact]
    public void Memory_has_the_moved_areas_and_pors_special_cells()
    {
        var m = new EclMemory(profile: C);
        m.Write(0x4B00, 1);
        m.Write(0x7A00, 3);
        m.Write(0x7C20, 5);
        m.Write(0x9DFF, 0x1234);
        Assert.Equal(1, m.Cells4900[0]);
        Assert.Equal(3, m.Cells9700[0]);
        Assert.Equal(5, m.Cells6B00[0x20]);
        Assert.Equal(0x34, m.Read(0x9DFF));
        Assert.Null(m.Cell(0x4900));
        // Reader OVR 0x8FEE: no $4BEA case (SotSB's facing read), $C04D always facing / 2 (PoR's rule).
        m.Position.Facing = 6;
        m.Write(0x4BEA, 99);
        Assert.Equal(99, m.Read(0x4BEA));
        Assert.Equal(3, m.Read(0xC04D));
        m.Write(0x4BE6, 1);
        Assert.Equal(3, m.Read(0xC04D));
        Assert.Equal(6, m.Read(0x033D));
    }

    [Fact]
    public void A_changed_view_flag_sets_mode_3_or_4()
    {
        var m = new EclMemory(profile: C) { GameMode = 4 };
        m.Write(0x4BE6, 0); // unchanged: nothing
        Assert.Equal((4, 0), (m.GameMode, m.PreviousGameMode));
        m.Write(0x4BE6, 1); // writer OVR 0x8E2A: DS:4FD3 → DS:4FD4, DS:4FD3 = 4
        Assert.Equal((4, 4), (m.GameMode, m.PreviousGameMode));
        m.Write(0x4BE6, 0); // … = 3 for a value of 0
        Assert.Equal((3, 4), (m.GameMode, m.PreviousGameMode));
        m.Write(0x4BFE, 3);
        Assert.True(m.ViewRedrawFlags.HasFlag(ViewRedraw.Sky));
    }

    [Fact]
    public void Disk_cell_stores_the_low_byte()
    {
        var m = new EclMemory(profile: C) { Disk = 1 };
        m.Write(0x7F12, 0x105); // root:66dc: DS:5C09 = old, DS:5C08 = the byte
        Assert.Equal((5, 1), (m.Disk, m.PreviousDisk));
        Assert.Equal(5, m.Read(0x7F12));
        var got = new List<(int, int)>();
        m.WallSetRequested += (slot, set) => got.Add((slot, set));
        m.Write(0x7F22, 0x80);
        m.Write(0x7F24, 0x85);
        m.Write(0x7F26, 0x81);
        Assert.Equal([(2, 5), (3, 1)], got);
    }

    [Fact]
    public void Character_view_reads_map_into_the_422_byte_record()
    {
        var c = Member("A", r =>
        {
            r[0x13] = 7; r[0x19] = 8; r[0x1B] = 13; r[0x74] = 0xFE; r[0x75] = 4; r[0xE0] = 10; r[0xE5] = 0xFF;
            r[0xEA] = 11; r[0xF1] = 12; r[0xF7] = 13; r.SetWord(0xFB, 0x1234); r.SetWord(0x103, 0x5678);
            r[0x10E] = 3; r[0x116] = 9; r[0x119] = 0x80; r[0x11B] = 1; r[0x192] = 3; r.SetWord(0x13C, 0xBEEF);
            r[0x13E] = 14; r[0x196] = 0; r[0x197] = 0; r[0x198] = 1; r[0x1A5] = 16;
        });
        var m = new EclMemory(profile: C) { Party = Party(Member("first"), c) };
        m.Party.CurrentIndex = 1;
        ushort R(int off) => m.Read((ushort)(0x7C00 + off));
        Assert.Equal(7, R(0x15));
        Assert.Equal(8, R(0x18));
        Assert.Equal(0xFFFE, R(0x72)); // record 0x74, signed
        Assert.Equal(4, R(0x73));
        Assert.Equal(10, R(0x9B));
        Assert.Equal(0xFFFF, R(0xA0));
        Assert.Equal(11, R(0xA5)); // record 0xEA (OVR 0x895C: 0xE9 + k − 0xA4)
        Assert.Equal(12, R(0xAC));
        Assert.Equal(13, R(0xB8));
        Assert.Equal(0x1234, R(0xBB));
        Assert.Equal(0x5678, R(0xC3));
        Assert.Equal(3, R(0xC9)); // f = 0: record 0x10E only
        Assert.Equal(0xFF80, R(0xD6));
        Assert.Equal(1, R(0xD8));
        Assert.Equal(1, R(0xE4)); // record 0x192 AND 1
        Assert.Equal(0xBEEF, R(0xF7));
        Assert.Equal(14, R(0xF9));
        Assert.Equal(0x80, R(0x100)); // record 0x196 = 0
        Assert.Equal(0x80, R(0x10C));
        Assert.Equal(16, R(0x11B)); // record 0x1A5
        Assert.Equal(1, R(0x2B1));
        Assert.Equal(1, R(0x2B4));
        Assert.Equal(30, R(0x2CF)); // record 0x1B = 13 → 30
        m.Disk = 2;
        Assert.Equal(2, R(0x312));
        m.Write(0x7F3E, 2);
        Assert.Equal(2, R(0x33E));
        // Offsets with no case read the cell: 0x19, 0x76, 0xC5 and 0x119 are SotSB's cases, 0xCA–0xD0 too.
        foreach (int k in new[] { 0x19, 0x76, 0xC5, 0xCA, 0x119, 0x20 })
        {
            m.Write((ushort)(0x7C00 + k), 77);
            Assert.Equal(77, R(k));
        }
        m.Party.CurrentIndex = -1;
        Assert.Equal(2, R(0x2B1));
    }

    [Fact]
    public void Level_pair_uses_the_second_class_flag()
    {
        // tpov_00fe:13d1: race (record 0x74) 7, the first non-zero of 0x109–0x10F is 8 (at 0x10C), record 0xE6 = 5.
        var c = Member("D", r => { r[0x74] = 7; r[0x10C] = 8; r[0xE6] = 5; r[0x116] = 2; r[0x10E] = 4; });
        var m = new EclMemory(profile: C) { Party = Party(c) };
        Assert.Equal(1, EclMemory.CotabSecondClassActive(c));
        Assert.Equal(2 + 4, m.Read(0x7CC9));
        c[0xE6] = 8;
        Assert.Equal(0, EclMemory.CotabSecondClassActive(c));
        Assert.Equal(4, m.Read(0x7CC9));
        c[0xE6] = 5;
        c[0x74] = 6;
        Assert.Equal(0, EclMemory.CotabSecondClassActive(c));
        // All seven zero: record 0x110 is the level.
        var e = Member("E", r => { r[0x74] = 7; r[0x110] = 3; r[0xE6] = 2; });
        Assert.Equal(1, EclMemory.CotabSecondClassActive(e));
    }

    [Fact]
    public void Reading_7D00_gives_0_after_a_missing_member_and_clears_the_flag()
    {
        var c = Member("A", r => r[0x196] = 1);
        var m = new EclMemory(profile: C) { Party = Party(c) };
        Assert.Equal(1, m.Read(0x7D00));
        m.MemberMissing = true;
        Assert.Equal(0, m.Read(0x7D00)); // OVR 0x8AB5
        Assert.False(m.MemberMissing);   // OVR 0x8AC1
        Assert.Equal(1, m.Read(0x7D00));
    }

    [Fact]
    public void Character_view_writes_set_record_fields()
    {
        var c = Member("A");
        var m = new EclMemory(profile: C) { Party = Party(c) };
        m.Write(0x7C1F, 0x40); // below the byte range: no case
        Assert.Equal(0, c[0x1E]);
        m.Write(0x7C20, 0x41); // OVR 0x8C56: record k − 1
        Assert.Equal(0x41, c[0x1F]);
        m.Write(0x7C70, 0x42);
        Assert.Equal(0x42, c[0x6F]);
        m.Write(0x7CB8, 0xC0);
        Assert.Equal(0xC0 - 0x32, c[0xF7]);
        m.Write(0x7CC3, 0x1234);
        Assert.Equal(0x1234, c.Word(0x103));
        m.Write(0x7CF7, 0xABCD);
        Assert.Equal(0xABCD, c.Word(0x13C));
        m.Write(0x7CF9, 9);
        Assert.Equal(9, c[0x13E]);
        c[0x196] = 1;
        m.Write(0x7D00, 0x87); // PoR's $6C00 rule
        Assert.Equal((0, 7), (c[0x196], c[0x195]));
        m.Write(0x7D0C, 0x81);
        Assert.Equal((1, 1), (c[0x197], c[0x198]));
        Assert.False(m.Ds84D2);
        m.Write(0x7D00, 0); // DS:8B6C
        Assert.True(m.Ds84D2);
        m.Write(0x7C00, 0); // DS:8B6D
        Assert.True(m.Ds84D3);
    }

    [Fact]
    public void Name_cell_and_texts_use_the_late_rules()
    {
        var c = Member("ALIAS");
        var m = new EclMemory(profile: C) { Party = Party(c) };
        Assert.Equal("ALIAS", m.ReadText(0x7C00));
        m.WriteText(0x7C00, "NEW NAME");
        Assert.Equal("NEW NAME", c.Name);
        m.WriteText(0x4C40, "AB");
        m.Write(0x4C41, 0x0100); // tpov_004c:1421 tests the word
        Assert.Equal("A\0", m.ReadText(0x4C40));
        m.Write(0x4C50, 7);
        m.Write(0x4C51, 8);
        m.WriteText(0x4C50, ""); // tpov_004c:105d: only the terminator
        Assert.Equal([0, 8], new[] { m.Read(0x4C50), m.Read(0x4C51) }.Select(x => (int)x));
    }

    // ---- Control flow and script init -------------------------------------------------------------------------------

    [Fact]
    public void Return_with_an_empty_stack_ends_the_run()
    {
        var rig = Rig(Asm().Op(EclOpcodes.Return).Op(EclOpcodes.Save, Imm8(1), Mem(F)));
        var r = rig.Run();
        Assert.Equal(EclStopReason.Exit, r.Reason);
        Assert.Equal(0, rig[F]);
    }

    [Fact]
    public void Script_init_writes_the_cells_and_the_view_flag_without_the_mode_switch()
    {
        var rig = Rig(Asm().Op(EclOpcodes.Exit), m =>
        {
            m.GameMode = 3;
            m.Write(0x4BE6, 0);
            m.Write(0x4C00, 1);
            m.Write(0x4C1F, 1);
            m.Write(0x7F79, 1);
            m.Write(0x7F82, 1);
            m.Write(0x4C20, 1);
        });
        Assert.Equal(255, rig[0x7EE1]);
        Assert.Equal(0, rig[0x7ED2]);
        Assert.Equal(0, rig[0x4BE5]);
        Assert.Equal(1, rig[0x4BE6]);           // OVR 0x82C0 stores 1 into the area
        Assert.Equal(3, rig.Memory.GameMode);   // … directly: the writer's mode switch does not run
        Assert.Equal([0, 0, 0, 0, 1], new[] { 0x4C00, 0x4C1F, 0x7F79, 0x7F82, 0x4C20 }.Select(a => (int)rig[a]));
    }

    [Fact]
    public void Newecl_stores_the_old_id_byte_and_loads_the_new_script()
    {
        var target = Asm().Op(EclOpcodes.Exit).Build();
        var rig = Rig(Asm().Op(EclOpcodes.NewEcl, Imm16(0x111)));
        rig.Vm.Scripts = new OneScript(17, target);
        rig.Vm.SetCurrentScript(3, 1);
        Assert.Equal(EclStopReason.NewScript, rig.Run().Reason);
        Assert.Equal(3, rig[0x4BF2]);
        Assert.Equal(17, rig.Vm.CurrentScript); // low byte of the value
    }

    [Fact]
    public void Script_switch_runs_vectors_4_0_1_and_stores_the_id()
    {
        // Block 17: vector 4 writes 1, vector 0 adds 2, vector 1 adds 4 into F.
        var target = Asm()
            .Vector(4, "v4").Vector(0, "v0").Vector(1, "v1")
            .Label("v4").Op(EclOpcodes.Save, Imm8(1), Mem(F)).Op(EclOpcodes.Exit)
            .Label("v0").Op(EclOpcodes.Add, Mem(F), Imm8(2), Mem(F)).Op(EclOpcodes.Exit)
            .Label("v1").Op(EclOpcodes.Add, Mem(F), Imm8(4), Mem(F)).Op(EclOpcodes.Exit)
            .Build();
        var rig = Rig(Asm().Op(EclOpcodes.NewEcl, Imm8(17)), m => m.Party = Party(Member("A"), Member("B")));
        rig.Vm.Scripts = new OneScript(17, target);
        rig.Vm.SetCurrentScript(3, 1);
        rig.Memory.Write(0x7ED5, 9);
        rig.Run();
        var r = rig.Vm.FollowScriptChanges();
        Assert.Equal(EclStopReason.Exit, r.Reason);
        Assert.Equal(7, rig[F]);
        Assert.Equal(17, rig[0x4BF2]); // after vector 4 without a NEWECL
        Assert.Equal(0, rig[0x7ED5]);
        Assert.False(rig.Vm.ScriptChanged);
    }

    private sealed class OneScript(int id, byte[] block) : IEclScriptSource
    {
        public byte[]? LoadBlock(int disk, int script) => script == id ? block : null;
    }

    // ---- Opcodes ----------------------------------------------------------------------------------------------------

    [Fact]
    public void Div_stores_the_remainder_in_7F3F()
    {
        var rig = Rig(Asm().Op(EclOpcodes.Div, Imm8(17), Imm8(5), Mem(F)).Op(EclOpcodes.Exit));
        rig.Run();
        Assert.Equal((3, 2), (rig[F], rig[0x7F3F])); // OVR 0xAA3
    }

    [Fact]
    public void Clock_passes_amount_and_unit()
    {
        var rig = Rig(Asm().Op(EclOpcodes.Clock, Imm8(30), Imm8(2)).Op(EclOpcodes.Exit));
        rig.Run();
        Assert.Contains("AdvanceClock 30 2", rig.Host.Calls);
    }

    [Theory]
    [InlineData(0x109, true)]  // low byte 9: camp, then EXIT (no guard cell)
    [InlineData(0x003, true)]  // 3: DS:4FE0, then EXIT
    [InlineData(0x000, false)]
    [InlineData(0x008, true)]  // 8: the end game, then START 0x6700 halts the program
    public void Program_compares_the_low_byte(int id, bool exits)
    {
        var asm = Asm().Vector(0, "main").Vector(2, "camp").Vector(3, "camp")
            .Label("main").Op(EclOpcodes.Program, Imm16(id)).Op(EclOpcodes.Save, Imm8(1), Mem(F)).Op(EclOpcodes.Exit)
            .Label("camp").Op(EclOpcodes.Exit);
        var rig = Rig(asm, m => m.Write(0x4C38, 1)); // SotSB's guard cell means nothing here
        rig.Run();
        Assert.Equal(exits ? 0 : 1, rig[F]);
        Assert.Contains(HostCalls(rig), h => h.Name == "Program" && h.Args[0] == (id & 0xFF).ToString());
    }

    [Fact]
    public void Program_3_stops_every_later_run_until_the_host_clears_the_flag()
    {
        var asm = Asm().Vector(4, "v4").Vector(0, "v0")
            .Label("v4").Op(EclOpcodes.Program, Imm8(3)).Op(EclOpcodes.Exit)
            .Label("v0").Op(EclOpcodes.Save, Imm8(1), Mem(F)).Op(EclOpcodes.Exit);
        var rig = Rig(asm);
        rig.Run(4);
        Assert.True(rig.Vm.LeaveArea);
        var r = rig.Run(0); // the run loop (OVR 0x3F10) tests DS:4FE0 before each opcode
        Assert.Equal((EclStopReason.Exit, 0), (r.Reason, r.Steps));
        Assert.Equal(0, rig[F]);
        rig.Vm.LeaveArea = false;
        rig.Run(0);
        Assert.Equal(1, rig[F]);
    }

    [Fact]
    public void Program_8_ends_the_game()
    {
        var rig = Rig(Asm().Op(EclOpcodes.Program, Imm8(8)).Op(EclOpcodes.Save, Imm8(1), Mem(F)).Op(EclOpcodes.Exit));
        var r = rig.Run();
        Assert.True(rig.Vm.GameEnded);
        Assert.Equal(EclStopReason.Exit, r.Reason);
        Assert.Equal(0, rig[F]);
        Assert.Equal(0, rig.Run().Steps);
    }

    [Fact]
    public void A_switch_right_after_a_load_keeps_the_cells()
    {
        // Block 3's vector 4 names block 17 at once. Curse's init leaves DS:4FDB set, and the area loop runs the switch
        // before it clears the flag (OVR 0x4061), so block 17's init keeps $4C00–$4C1F.
        var target = Asm().Vector(4, "v4").Label("v4").Op(EclOpcodes.Exit).Build();
        var rig = Rig(Asm().Vector(4, "v4").Label("v4").Op(EclOpcodes.NewEcl, Imm8(17)));
        rig.Vm.Scripts = new OneScript(17, target);
        rig.Vm.SetCurrentScript(3, 1);
        rig.Memory.StoreRaw(0x4BF2, 3); // a saved game in block 3 (with $4BF2 = 0 the area loop starts script 1)
        rig.Memory.Write(0x4C00, 5);
        rig.Vm.RunLoadedGame();
        Assert.Equal(17, rig.Vm.CurrentScript);
        Assert.Equal(5, rig[0x4C00]);
        Assert.False(rig.Vm.LoadingSave);
        Assert.Equal(17, rig[0x4BF2]);
        // Without a load the same switch clears them.
        var rig2 = Rig(Asm().Vector(4, "v4").Label("v4").Op(EclOpcodes.NewEcl, Imm8(17)));
        rig2.Vm.Scripts = new OneScript(17, target);
        rig2.Memory.Write(0x4C00, 5);
        rig2.Run(4);
        Assert.Equal(0, rig2[0x4C00]);
    }

    [Fact]
    public void Surprise_result_is_written_to_02CB_and_lost()
    {
        var rig = Rig(Asm().Op(EclOpcodes.Surprise, Imm8(0), Imm8(9), Imm8(0), Imm8(0)).Op(EclOpcodes.Exit));
        rig.Host.RandomValues.Enqueue(0);
        rig.Host.RandomValues.Enqueue(0);
        rig.Run();
        Assert.Contains(rig.AllDiagnostics, d => d.Contains("$02CB") && d.Contains("unlisted special"));
        Assert.Equal(0, rig[0x7ECB]);
    }

    [Fact]
    public void Loadfiles_loads_the_map_in_3d_and_the_outdoor_picture_outdoors()
    {
        var asm = Asm().Op(EclOpcodes.LoadFiles, Imm8(49), Imm8(0), Imm8(1)).Op(EclOpcodes.Exit);
        var rig = Rig(asm, m => m.Write(0x7EC9, 5)); // the init sets $4BE6 = 1
        rig.Run();
        Assert.Equal(["LoadMap 49"], rig.Host.Calls);
        Assert.Equal(49, rig[0x4BC5]);
        Assert.Equal(0, rig[0x7EC9]);
        var rig2 = Rig(asm);
        rig2.Memory.Write(0x4BE6, 0);
        rig2.Run();
        Assert.Equal(["LoadOutdoorPicture"], rig2.Host.Calls);
        Assert.Equal(0x79, rig2.Memory.BigPicture); // tpov_0110:080c(0x79): loaded, the PIC set freed
        Assert.Equal(0xFF, rig2.Memory.LoadedPicture);
        Assert.Null(rig2.Memory.BigPictureShown); // the load draws nothing
        // DS:72A4 = 0x50 (PIC 80 loaded): no load (tpov_003c:0c41)
        var rigPic80 = Rig(asm);
        rigPic80.Memory.Write(0x4BE6, 0);
        rigPic80.Memory.LoadedPicture = 0x50;
        rigPic80.Run();
        Assert.Empty(rigPic80.Host.Calls);
        Assert.Equal(0xFF, rigPic80.Memory.BigPicture);
        var rig3 =Rig(Asm().Op(EclOpcodes.LoadFiles, Imm8(49), Imm8(0), Imm8(255)).Op(EclOpcodes.Exit));
        rig3.Memory.Write(0x4BE6, 0);
        rig3.Run();
        Assert.Empty(rig3.Host.Calls);
    }

    [Theory]
    [InlineData(0, 0, 10, 20, 30, "LoadWallSet 1 10|LoadWallSet 2 20|LoadWallSet 3 30")]
    [InlineData(0, 0, 255, 127, 30, "LoadWallSet 1 empty|LoadWallSet 2 127|LoadWallSet 3 30")]
    [InlineData(1, 0, 127, 20, 30, "LoadWallSet 1 0")]
    [InlineData(1, 1, 255, 20, 255, "")]
    [InlineData(1, 1, 10, 20, 30, "LoadWallSet 1 10|LoadWallSet 3 30")]
    [InlineData(1, 1, 10, 20, 127, "LoadWallSet 1 10|LoadWallSet 3 127")]
    public void Loadpieces_follows_pors_two_flags(int f1, int f2, int o1, int o2, int o3, string expected)
    {
        var rig = Rig(Asm().Op(EclOpcodes.LoadPieces, Imm8(o1), Imm8(o2), Imm8(o3)).Op(EclOpcodes.Exit), m =>
        {
            m.Write(0x4BE7, (ushort)f1);
            m.Write(0x4BE8, (ushort)f2);
            m.Write(0x4BE9, 1); // SotSB's third flag: no meaning here
        });
        rig.Run();
        Assert.Equal(expected.Length == 0 ? [] : expected.Split('|'), rig.Host.Calls);
    }

    [Fact]
    public void Loadchar_sets_the_missing_flag_and_removes_when_armed()
    {
        var p = Party(Member("A"), Member("B"), Member("C"));
        var rig = Rig(Asm()
                .Op(EclOpcodes.LoadChar, Imm8(5))
                .Op(EclOpcodes.LoadChar, Imm8(1))
                .Op(EclOpcodes.Save, Imm8(0), Mem(0x7C00))
                .Op(EclOpcodes.Save, Imm8(0), Mem(0x7D00))
                .Op(EclOpcodes.LoadChar, Imm8(0x81))
                .Op(EclOpcodes.Exit),
            m => { m.Party = p; m.Write(0x7F3E, 3); });
        rig.Vm.CommandRead();
        rig.Vm.Step();
        Assert.True(rig.Memory.MemberMissing);
        rig.Vm.Step();
        Assert.False(rig.Memory.MemberMissing);
        Assert.Equal(1, p.CurrentIndex);
        rig.Run();
        Assert.Equal(["A", "C"], p.Members.Select(x => x.Name)); // tpov_00a7:3a25(1, 0)
        Assert.Equal(2, rig[0x7F3E]);
    }

    [Fact]
    public void Dump_removes_the_current_character_and_selects_the_new_one()
    {
        var p = Party(Member("A"), Member("B"), Member("C"));
        p.CurrentIndex = 1;
        var rig = Rig(Asm().Op(EclOpcodes.Dump).Op(EclOpcodes.Exit), m => { m.Party = p; m.Write(0x7F3E, 3); });
        rig.Run();
        Assert.Equal(["A", "C"], p.Members.Select(x => x.Name));
        Assert.Equal("A", p.Current!.Name);
        Assert.Same(p.Current, p.Selected);
        Assert.Equal(2, rig[0x7F3E]);
    }

    [Fact]
    public void Destroyitems_keeps_the_current_character()
    {
        static byte[] Item(byte type)
        {
            var it = new byte[EclCharacter.ItemRecordSize];
            it[0x2E] = type;
            return it;
        }
        var a = Member("A");
        a.Items.AddRange([Item(5), Item(6), Item(5)]);
        var b = Member("B");
        b.Items.Add(Item(5));
        var p = Party(a, b);
        var rig = Rig(Asm().Op(EclOpcodes.DestroyItems, Imm8(5)).Op(EclOpcodes.Exit), m => m.Party = p);
        rig.Run();
        Assert.Equal([6], a.Items.Select(i => (int)i[0x2E]));
        Assert.Empty(b.Items);
        Assert.Equal(0, p.CurrentIndex);
        Assert.Contains(rig.AllDiagnostics, d => d.Contains("tpov_00ed:0c20")); // no recalculation wired
        Assert.DoesNotContain(rig.AllDiagnostics, d => d.Contains("0x28D70"));
    }

    [Fact]
    public void Destroyitems_recalculates_every_member_after_its_items()
    {
        // tpov_003c:32f9 (s145): tpov_00ed:0c20 on each member in list order, also on one that lost nothing.
        static byte[] Item(byte type)
        {
            var it = new byte[EclCharacter.ItemRecordSize];
            it[0x2E] = type;
            return it;
        }
        var a = Member("A");
        a.Items.Add(Item(5));
        var b = Member("B");
        b.Items.Add(Item(6));
        var p = Party(a, b);
        var rig = Rig(Asm().Op(EclOpcodes.DestroyItems, Imm8(5)).Op(EclOpcodes.Exit), m => m.Party = p);
        var seen = new List<string>();
        rig.Vm.CotabStatRecalc = c => seen.Add($"{c.Name} {c.Items.Count}");
        rig.Run();
        Assert.Equal(["A 0", "B 1"], seen);
        Assert.DoesNotContain(rig.AllDiagnostics, d => d.Contains("0c20"));
    }

    [Fact]
    public void Protect_is_the_copy_protection_check()
    {
        var rig = Rig(Asm().Op(EclOpcodes.Protect, Imm8(3)).Op(EclOpcodes.Save, Imm8(1), Mem(F)).Op(EclOpcodes.Exit));
        rig.Memory.PictureShown = true;
        rig.Run();
        Assert.Equal(["CopyProtection"], rig.Host.Calls);
        Assert.False(rig.Memory.PictureShown);
        Assert.Equal(1, rig[F]); // the PC moved past its one operand
    }

    [Fact]
    public void Record_opcodes_run_headless_on_the_422_byte_record()
    {
        // Read for Curse (CotabPartyOpcodeTests): none goes to the host any more; DAMAGE's wipe sets DS:4FE0.
        var asm = Asm()
            .Op(EclOpcodes.PartyStr, Mem(F))
            .Op(EclOpcodes.ChkParty, Imm8(0), Imm8(1), Mem(F), Mem(F + 1), Mem(F + 2), Mem(F + 3))
            .Op(EclOpcodes.Rob, Imm8(1), Imm8(50), Imm8(0))
            .Op(EclOpcodes.AddNpc, Imm8(3), Imm8(80))
            .Op(EclOpcodes.Damage, Imm8(1), Imm8(1), Imm8(6), Imm8(0), Imm8(0))
            .Op(EclOpcodes.Exit);
        var rig = Rig(asm, m => m.Party = Party(Member("A")));
        rig.Host.NpcFactory = _ => new EclCharacter(null, RecordSize) { Name = "N" }; // a missing record halts (tpov_00a1:329c)
        rig.Run();
        Assert.Equal(["CreateNpc 3", "LoadNpcIcon 3 1", "DamageEnd killed"],
            rig.Host.Calls.Where(c => !c.StartsWith("Random", StringComparison.Ordinal)));
        Assert.DoesNotContain(rig.AllDiagnostics, d => d.Contains("no handler set for its 422-byte record"));
        Assert.True(rig.Vm.LeaveArea);
    }

    // ---- Every block, every vector, headless -------------------------------------------------------------------------

    private sealed class AnyDisk(PorGameDirectory dir) : IEclScriptSource
    {
        public byte[]? LoadBlock(int disk, int script) =>
            dir.LoadBlock(disk, script) ?? Enumerable.Range(1, 6).Select(d => dir.LoadBlock(d, script)).FirstOrDefault(b => b is not null);
    }

    /// <summary>
    /// The shipped SAVGAMA.DAT (cotab-ecl.md section 7): disk byte, the three word areas, the script, the position, the mode
    /// bytes, the wall-set slots, the party count and 41-byte member names; the party from CHRDATA1–6.SAV / .FX.
    /// </summary>
    private static void ApplyShippedSave(EclMemory m, string dir)
    {
        var d = File.ReadAllBytes(Path.Combine(dir, "SAVGAMA.DAT"));
        Assert.Equal(13149, d.Length);
        m.Disk = d[0];
        for (int i = 0; i < 1024; i++)
            m.Cells4900[i] = BitConverter.ToUInt16(d, 1 + 2 * i);
        for (int i = 0; i < 1024; i++)
            m.Cells6B00[i] = BitConverter.ToUInt16(d, 2049 + 2 * i);
        for (int i = 0; i < 512; i++)
            m.Cells9700[i] = BitConverter.ToUInt16(d, 4097 + 2 * i);
        m.Position.X = d[12801];
        m.Position.Y = d[12802];
        m.Position.Facing = d[12803];
        m.Position.WallAhead = d[12804];
        m.Position.EventByte = d[12805];
        m.PreviousGameMode = d[12806];
        m.GameMode = d[12807];
        var party = new EclParty();
        for (int k = 0; k < d[12820]; k++)
        {
            int o = 12821 + 41 * k;
            string name = System.Text.Encoding.ASCII.GetString(d, o + 1, d[o]);
            var c = new EclCharacter(File.ReadAllBytes(Path.Combine(dir, name + ".SAV")), RecordSize);
            var fx = Path.Combine(dir, name + ".FX");
            if (File.Exists(fx))
                c.Effects.AddRange(File.ReadAllBytes(fx).Chunk(EclCharacter.EffectRecordSize));
            party.Members.Add(c);
        }
        party.CurrentIndex = 0;
        m.Party = party;
    }

    private static bool PorOnly(ushort a) => a is (>= 0x4900 and <= 0x4AFF) or (>= 0x6B00 and <= 0x6EFF);

    private static void WatchPorAddresses(EclMemory m, ISet<ushort> leaked)
    {
        m.Written += w =>
        {
            if (w.Region != "char" && PorOnly(w.Address))
                leaked.Add(w.Address);
        };
        m.Diagnostic += d =>
        {
            if (!d.Contains("unlisted special address", StringComparison.Ordinal))
                return;
            foreach (System.Text.RegularExpressions.Match x in System.Text.RegularExpressions.Regex.Matches(d, @"\$([0-9A-F]{4})"))
            {
                var a = Convert.ToUInt16(x.Groups[1].Value, 16);
                if (PorOnly(a))
                    leaked.Add(a);
            }
        };
    }

    /// <summary>
    /// Every vector of every Curse v1.3 block, headless from the shipped save's state with the scripted host (menu
    /// choice 0, random 0) and a step budget: no fault, no unhandled opcode, no access to PoR's areas that Curse does
    /// not have ($4900–$4AFF, $6B00–$6EFF).
    /// </summary>
    [CotabFact]
    public void Every_vector_runs_headless_without_faults()
    {
        const int Budget = 5000;
        var dir = new PorGameDirectory(CotabData.Dir!);
        var source = new AnyDisk(dir);
        var reasons = new Dictionary<EclStopReason, int>();
        int runs = 0, steps = 0;
        var faults = new List<string>();
        var special = new SortedDictionary<ushort, int>();
        var leaked = new SortedSet<ushort>();
        var diag = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var (disk, file) in dir.EclFiles())
        {
            foreach (var e in file.Entries)
            {
                for (int v = 0; v < C.VectorCount; v++)
                {
                    var host = new ScriptedEclHost();
                    var memory = new EclMemory(profile: C);
                    var trace = new ListTraceSink();
                    var vm = new EclVm(memory, host) { Scripts = source, Trace = trace };
                    var touched = new List<ushort>();
                    memory.Written += w => { if (w.Region != "char") touched.Add(w.Address); };
                    WatchPorAddresses(memory, leaked);
                    ApplyShippedSave(memory, CotabData.Dir!);
                    memory.Disk = (byte)disk;
                    vm.LoadScript(e.Id, disk);
                    var r = vm.RunVector(v, Budget);
                    runs++;
                    steps += r.Steps;
                    reasons[r.Reason] = reasons.GetValueOrDefault(r.Reason) + 1;
                    if (r.Reason is EclStopReason.Fault or EclStopReason.UnhandledOpcode)
                        faults.Add($"ECL{disk} block {e.Id} vector {v}: {r.Reason} {r.Message}");
                    if (r.Reason == EclStopReason.Budget)
                        output.WriteLine($"budget: ECL{disk} block {e.Id} vector {v}, last PCs " +
                                         string.Join(" ", trace.Steps.TakeLast(6).Select(x => $"{x.Pc:X4}:{x.Op:X2}")));
                    foreach (var d in trace.Steps.SelectMany(s => s.Diagnostics).Concat(vm.Diagnostics))
                        diag[d.Length > 90 ? d[..90] : d] = diag.GetValueOrDefault(d.Length > 90 ? d[..90] : d) + 1;
                    touched.AddRange(trace.Steps.SelectMany(s => s.Reads).Select(x => x.Address));
                    foreach (var a in touched)
                    {
                        if (PorOnly(a))
                            leaked.Add(a);
                        if (memory.Region(a) == "special")
                            special[a] = special.GetValueOrDefault(a) + 1;
                    }
                }
            }
        }
        output.WriteLine($"runs {runs}, steps {steps}, " +
                         string.Join(", ", reasons.OrderBy(x => x.Key).Select(x => $"{x.Key} {x.Value}")));
        output.WriteLine("special addresses: " + string.Join(" ", special.Select(x => $"${x.Key:X4}×{x.Value}")));
        foreach (var f in faults)
            output.WriteLine(f);
        foreach (var (d, n) in diag.OrderByDescending(x => x.Value).Take(40))
            output.WriteLine($"{n}× {d}");
        Assert.Equal(25 * 5, runs);
        Assert.Empty(faults);
        Assert.Empty(leaked);
    }

    /// <summary>
    /// Seeded exploration as SotSB's: random host answers, position and quest flags ($4C00–$4CFF) over the shipped
    /// save, several seeds per vector, the script switch followed. No fault, no unhandled opcode, no PoR-only address,
    /// and every executed instruction one the static analysis decoded (ON GOTO falling into a table aside).
    /// </summary>
    [CotabFact]
    public void Seeded_exploration_runs_without_faults()
    {
        const int Budget = 5000, Seeds = 16;
        var dir = new PorGameDirectory(CotabData.Dir!);
        var source = new AnyDisk(dir);
        var faults = new List<string>();
        var leaked = new SortedSet<ushort>();
        int runs = 0, reached = 0, decoded = 0;
        long steps = 0;
        var ops = new SortedDictionary<byte, int>();
        foreach (var (disk, file) in dir.EclFiles())
        {
            foreach (var e in file.Entries)
            {
                var an = new EclAnalysis(file.Decode(e), C);
                var known = an.Instructions.Keys.Select(o => C.OffsetToAddress(o)).ToHashSet();
                var seen = new HashSet<ushort>();
                for (int v = 0; v < C.VectorCount; v++)
                {
                    for (int seed = 0; seed < Seeds; seed++)
                    {
                        var rng = new Random(seed * 1000 + e.Id * 10 + v);
                        var host = new ScriptedEclHost { AnswerFallback = rng, RandomFallback = rng };
                        var memory = new EclMemory(profile: C);
                        var trace = new ListTraceSink();
                        var vm = new EclVm(memory, host) { Scripts = source };
                        ApplyShippedSave(memory, CotabData.Dir!);
                        memory.Disk = (byte)disk;
                        vm.LoadScript(e.Id, disk);
                        if (seed > 0)
                        {
                            memory.Position.X = (byte)rng.Next(16);
                            memory.Position.Y = (byte)rng.Next(16);
                            memory.Position.Facing = (byte)(2 * rng.Next(4));
                            memory.Position.EventByte = (byte)rng.Next(256);
                            memory.Position.WallAhead = (byte)rng.Next(16);
                            for (int a = 0x100; a <= 0x1FF; a++)
                                memory.Cells4900[a] = (ushort)(rng.Next(4) == 0 ? rng.Next(256) : 0);
                        }
                        WatchPorAddresses(memory, leaked);
                        vm.Trace = trace;
                        var r = vm.RunVector(v, Budget);
                        if (r.Reason == EclStopReason.NewScript)
                            r = vm.FollowScriptChanges(Budget);
                        runs++;
                        steps += r.Steps;
                        if (r.Reason is EclStopReason.Fault or EclStopReason.UnhandledOpcode)
                            faults.Add($"ECL{disk} block {e.Id} vector {v} seed {seed}: {r.Reason} {r.Message}");
                        leaked.UnionWith(trace.Steps.SelectMany(s => s.Reads).Select(x => x.Address).Where(PorOnly));
                        bool afterOnFallThrough = false;
                        foreach (var s in trace.Steps.Where(s => s.Script == e.Id))
                        {
                            ops[s.Op] = ops.GetValueOrDefault(s.Op) + 1;
                            seen.Add(s.Pc);
                            if (!known.Contains(s.Pc))
                            {
                                if (!afterOnFallThrough)
                                    faults.Add($"ECL{disk} block {e.Id} vector {v} seed {seed}: executed {s.Op:X2} at {s.Pc:X4}, not a decoded instruction");
                                break;
                            }
                            afterOnFallThrough = s.Op == EclOpcodes.OnGoto && s.HostCalls.Count == 0
                                && s.NextPc == s.Pc + an.Instructions[C.AddressToOffset(s.Pc)].Size;
                        }
                    }
                }
                reached += seen.Count(known.Contains);
                decoded += known.Count;
            }
        }
        output.WriteLine($"runs {runs}, steps {steps}, instructions reached {reached} of {decoded} decoded");
        output.WriteLine("opcodes executed: " + string.Join(" ", ops.Select(x => $"{x.Key:X2}×{x.Value}")));
        foreach (var f in faults.Take(20))
            output.WriteLine(f);
        Assert.Empty(faults);
        Assert.Empty(leaked);
    }
}
