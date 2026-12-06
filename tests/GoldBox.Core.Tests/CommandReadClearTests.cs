using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Tests.Support;
using static GoldBox.Core.Tests.Support.Opnd;

namespace GoldBox.Core.Tests;

/// <summary>
/// The command read's text-window clear (PoR 0x17054's way out, <c>tpov_0072:0d22</c>, read s127; Curse
/// <c>tpov_0099:0b35</c>, s125): the program byte DS:84E4 (Curse DS:8B80) is set to 0 by PRINT / PRINTCLR, VMENU and
/// ENCMENU and to 1 by the read as it clears the window on its way out; only the keys that end the read get there.
/// DOSBox-X s127 (PoR, EGA, 10000 cycles, test save `step-text`): a text a step printed stood through Right, A, A and
/// S and was gone after L; after E the camp opened on an empty window.
/// </summary>
public class CommandReadClearTests
{
    private const int F = 0x4A20;

    private static AreaLoop Loop(EclAsm asm)
    {
        var vm = new EclVm(new EclMemory(), new ScriptedEclHost());
        vm.LoadScriptBlock(asm.Build(), 3, 2);
        return new AreaLoop(vm, new TurboPascalRandom(1), new NullUi());
    }

    [Fact]
    public void The_byte_is_zero_at_start_up_and_the_first_read_that_ends_clears()
    {
        var loop = Loop(new EclAsm().Op(EclOpcodes.Exit));
        Assert.False(loop.Memory.TextWindowCleared);                     // the program's zeroed data
        Assert.False(loop.ReadClearsTextWindow(AreaCommand.TurnLeft));   // the read loops: nothing tested, nothing stored
        Assert.False(loop.Memory.TextWindowCleared);
        Assert.True(loop.ReadClearsTextWindow(AreaCommand.Forward));
        Assert.True(loop.Memory.TextWindowCleared);
        Assert.False(loop.ReadClearsTextWindow(AreaCommand.Forward));    // nothing printed since: no clear
    }

    public static TheoryData<byte, bool> Opcodes => new()
    {
        { EclOpcodes.Print, true }, { EclOpcodes.PrintClr, true }, { EclOpcodes.VMenu, true }, { EclOpcodes.EncMenu, true },
        { EclOpcodes.PrintRet, false }, { EclOpcodes.Picture, false }, { EclOpcodes.HMenu, false },
    };

    [Theory]
    [MemberData(nameof(Opcodes))]
    public void Print_printclr_vmenu_and_encmenu_store_zero_and_nothing_else_does(byte op, bool stores)
    {
        var asm = new EclAsm();
        switch (op)
        {
            case EclOpcodes.Print or EclOpcodes.PrintClr: asm.Op(op, Text("A TEXT")); break;
            case EclOpcodes.VMenu: asm.Op(op, Mem(F), Text("PICK"), Imm8(2), Text("ONE"), Text("TWO")); break;
            case EclOpcodes.EncMenu:
                asm.Op(op, Imm8(1), Imm8(2), Imm8(3), Mem(F + 8), Imm8(1), Imm8(2), Imm8(3), Imm8(4), Imm8(5),
                    Text("A"), Text("B"), Text("C"), Imm8(1), Imm8(1));
                break;
            case EclOpcodes.Picture: asm.Op(op, Imm8(7)); break;
            case EclOpcodes.HMenu: asm.Op(op, Mem(F), Imm8(1), Text("WAIT")); break;
            default: asm.Op(op); break;
        }
        var loop = Loop(asm.Op(EclOpcodes.Exit));
        loop.Memory.TextWindowCleared = true;
        loop.Vm.RunVector(0);
        Assert.Equal(!stores, loop.Memory.TextWindowCleared);
    }

    [Fact]
    public void Only_the_keys_that_end_the_read_clear_and_each_text_is_cleared_once()
    {
        var loop = Loop(new EclAsm().Op(EclOpcodes.PrintClr, Text("A TEXT")).Op(EclOpcodes.Exit));
        loop.Vm.RunVector(0);
        Assert.False(loop.Memory.TextWindowCleared);
        // 3D view (DS:49FA = 1): the turns, A, S, C and V loop inside the routine; the overland's arrows are no keys here
        foreach (var c in new[] { AreaCommand.TurnLeft, AreaCommand.TurnRight, AreaCommand.TurnAround, AreaCommand.AreaMap,
                     AreaCommand.Search, AreaCommand.View, AreaCommand.Cast, AreaCommand.TravelNorth, AreaCommand.TravelWest })
        {
            Assert.False(loop.EndsRead(c));
            Assert.False(loop.ReadClearsTextWindow(c));
        }
        Assert.False(loop.Memory.TextWindowCleared);
        foreach (var c in new[] { AreaCommand.Forward, AreaCommand.Look, AreaCommand.Encamp, AreaCommand.Pass })
        {
            Assert.True(loop.EndsRead(c));
            loop.Memory.TextWindowCleared = false;
            Assert.True(loop.ReadClearsTextWindow(c));
            Assert.True(loop.Memory.TextWindowCleared);
            Assert.False(loop.ReadClearsTextWindow(c));
        }
        // the overland (DS:49FA 2–4): each arrow ends the read, Up as a step key does not exist
        loop.Memory.ViewMode = 3;
        foreach (var c in new[] { AreaCommand.TravelNorth, AreaCommand.TravelEast, AreaCommand.TravelSouth, AreaCommand.TravelWest,
                     AreaCommand.Look, AreaCommand.Encamp })
            Assert.True(loop.EndsRead(c));
        foreach (var c in new[] { AreaCommand.Forward, AreaCommand.TurnLeft, AreaCommand.Search, AreaCommand.View, AreaCommand.Cast })
            Assert.False(loop.EndsRead(c));
    }

    private sealed class NullUi : IAreaUi
    {
        public void Message(AreaMessage message) { }
        public void Bump() { }
        public Doors.DoorAction? ChooseDoorAction(Doors.DoorBarrier barrier, IReadOnlyList<Doors.DoorAction> choices) => null;
        public bool Camp() => false;
    }
}
