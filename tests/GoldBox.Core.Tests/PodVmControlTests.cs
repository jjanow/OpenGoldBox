using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's control-flow handlers and the view flags on the VM (docs/re/pod-explore.md sections 9 and 11): GOTO
/// tpov_0040:008a, GOSUB tpov_0040:00a7 (push tpov_0055:11f8), RETURN tpov_0040:0aa2, the init tpov_0055:01c1's C588,
/// PICTURE tpov_0040:07db, CALL 1 tpov_0055:16b9 and EXIT tpov_0040:0000 (PoD).
/// </summary>
public class PodVmControlTests
{
    private sealed class OneBlock(byte[] block) : IEclScriptSource
    {
        public byte[]? LoadBlock(int disk, int script) => block;
    }

    private static (EclVm Vm, ScriptedEclHost Host) Rig(params byte[] code)
    {
        var block = new List<byte> { 0x88, 0x13 };
        for (int k = 0; k < 5; k++)
            block.AddRange([0x00, 0x01, 0x14, 0x80]);
        block.AddRange(code);
        block.Add(0x00);
        var memory = new EclMemory(profile: EclProfiles.Pod110);
        var host = new ScriptedEclHost();
        var vm = new EclVm(memory, host) { Scripts = new OneBlock([.. block]) };
        vm.LoadScript(1, 1);
        return (vm, host);
    }

    /// <summary>PoD tpov_0040:00a7 / tpov_0040:0aa2: GOSUB to a PICTURE, RETURN back to the EXIT after the GOSUB; PoD
    /// tpov_0040:07db sets C584 / C56F, and the EXIT tpov_0040:0000 clears them.</summary>
    [Fact]
    public void Gosub_return_and_picture_flags()
    {
        // 8014 GOSUB 8019; 8018 EXIT; 8019 PICTURE 0x20; 801C RETURN
        var (vm, host) = Rig(0x02, 0x01, 0x19, 0x80, 0x00, 0x0E, 0x00, 0x20, 0x13);
        Assert.True(vm.Memory.PodView.ScriptInit); // tpov_0055:01c1: DS:C588 := 1
        vm.RunVector(0);
        Assert.Contains("Picture 32", host.Calls);
        Assert.Equal(PodPictureKind.Head, vm.Memory.PodView.LastPicture!.Value.Kind);
        Assert.True(vm.Memory.PodView.FrameCopy);
        Assert.False(vm.Memory.PodView.PictureShown); // the EXIT dropped it
        Assert.False(vm.Memory.PodView.PictureOn);
    }

    /// <summary>PoD tpov_0040:008a GOTO over a PICTURE; PoD tpov_0055:16b9 CALL 1 redraws while C588 (the init) is set
    /// and clears it; a second CALL 1 finds no flag.</summary>
    [Fact]
    public void Goto_and_call_1_refresh()
    {
        // 8014 GOTO 801B; 8018 PICTURE 0x20; 801B CALL 1; 801F CALL 1; 8023 EXIT
        var (vm, _) = Rig(0x01, 0x01, 0x1B, 0x80, 0x0E, 0x00, 0x20, 0x2D, 0x01, 0x01, 0x00, 0x2D, 0x01, 0x01, 0x00);
        vm.Memory.GameMode = 4;
        vm.RunVector(0);
        Assert.Null(vm.Memory.PodView.LastPicture);  // skipped by the GOTO
        Assert.False(vm.Memory.PodView.ScriptInit);  // the first CALL 1 cleared it
        Assert.Null(vm.Memory.PodView.LastRefresh);  // the second found no flag
    }

    /// <summary>PoD tpov_0055:16b9: the first CALL 1 after the init redraws with AE7E set: the 3D view while $0022 = 1
    /// and $0024 = 0, else the outdoor picture.</summary>
    [Theory]
    [InlineData(1, PodRedraw.View3D)]
    [InlineData(0, PodRedraw.Outdoors)]
    public void Call_1_after_the_init_redraws(byte g21, PodRedraw kind)
    {
        var (vm, _) = Rig(0x2D, 0x01, 0x01, 0x00);
        vm.Memory.GameMode = 4;
        vm.Memory.PodGlobals[0x21] = g21;
        vm.RunVector(0);
        Assert.Equal(kind, vm.Memory.PodView.LastRefresh!.Value.Kind);
        Assert.False(vm.Memory.PodView.Full);
    }

    /// <summary>PoD tpov_0040:1b58 PRINTRET (0x33), tpov_0040:176a DELAY (0x3A, 600 ms in the host), tpov_0040:1b81
    /// CLEARBOX (0x3D: DS:880F := 0, the 3D frame redrawn by the host); each moves the PC by one; the run loop
    /// tpov_0040:290d stops at the EXIT.</summary>
    [Fact]
    public void Printret_delay_clearbox()
    {
        var (vm, host) = Rig(0x33, 0x3A, 0x3D);
        vm.Memory.PodView.OutdoorPictureUp = true;
        var r = vm.RunVector(0);
        Assert.Equal(["PrintReturn", "Delay", "ClearBox"], host.Calls.Where(c => c is "PrintReturn" or "Delay" or "ClearBox"));
        Assert.False(vm.Memory.PodView.OutdoorPictureUp);
        Assert.Equal(4, r.Steps);
    }

    /// <summary>PoD tpov_0068:0214 word 1 (Area): with $001A set the bottom-row notice for $0012 × 100 ms and no map;
    /// else DS:A9F2 toggled.</summary>
    [Fact]
    public void Area_word_refuses_with_a_notice_while_001A_is_set()
    {
        var (vm, _) = Rig(0x00);
        var loop = new PodAreaLoop(vm);
        var m = vm.Memory;
        m.GameMode = 4;
        m.PodGlobals[0x19] = 1;
        m.PodGlobals[0x11] = 4;
        (string Key, int Ms)? notice = null;
        loop.Notice += (k, ms) => notice = (k, ms);
        Assert.False(loop.Execute(PodCommand.Area));
        Assert.Equal((PodAreaLoop.AreaNotHereKey, 400), notice);
        Assert.Equal(0, m.PodA9F2);
        m.PodGlobals[0x19] = 0;
        loop.Execute(PodCommand.Area);
        Assert.Equal(1, m.PodA9F2);
    }

    /// <summary>PoD tpov_0040:1e4a CALL 3: frame DS:AA34 drawn, AA34 + 1, past AA33 back to AA32.</summary>
    [Fact]
    public void Call_3_steps_the_picture_frames()
    {
        var (vm, _) = Rig(0x2D, 0x01, 0x03, 0x00, 0x2D, 0x01, 0x03, 0x00);
        var f = vm.Memory.PodView;
        (f.LoopFirst, f.LoopLast, f.NextFrame) = (2, 4, 4);
        vm.RunVector(0);
        Assert.Equal((byte)2, f.LastAnimationFrame); // 4 drawn, wrapped to 2, 2 drawn
        Assert.Equal(3, f.NextFrame);
    }
}
