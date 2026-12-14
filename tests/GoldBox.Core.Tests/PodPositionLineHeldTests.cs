using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's position line (<c>tpov_00ec:301c</c>) is drawn only at fixed points; a script's writes to the square or the
/// facing show at the next one. DOSBox-X s190: block 75's 8B53 SAVE #3 → $0011 (facing W) after the duel pages, then
/// PICTURE, PRINTCLR, SETUPMON, WAITKEY: Xoham's page keeps "8,8 S" as the end of the minions' fight drew it.
/// </summary>
public class PodPositionLineHeldTests
{
    private sealed class OneBlock(byte[] block) : IEclScriptSource
    {
        public byte[]? LoadBlock(int disk, int script) => block;
    }

    private static EclMemory Run(params byte[] code)
    {
        var block = new List<byte> { 0x88, 0x13 };
        for (int k = 0; k < 5; k++)
            block.AddRange([0x00, 0x01, 0x14, 0x80]);
        block.AddRange(code);
        block.Add(0x00);
        var memory = new EclMemory(profile: EclProfiles.Pod110);
        var vm = new EclVm(memory, new ScriptedEclHost()) { Scripts = new OneBlock([.. block]) };
        vm.LoadScript(1, 1);
        memory.GameMode = 4;
        memory.Position.X = 8;
        memory.Position.Y = 8;
        memory.Position.Facing = 4; // S
        vm.RunFrom(0x8014);
        return memory;
    }

    private static readonly byte[] FacingWest = [0x09, 0x00, 0x03, 0x01, 0x11, 0x00]; // block 75's 8B53: SAVE #3, [$0011]
    private static readonly byte[] Picture31 = [0x0E, 0x00, 0x1F];                   // 8B9C: PICTURE #31
    private static readonly byte[] Call1 = [0x2D, 0x01, 0x01, 0x00];                  // CALL 1, the view refresh

    [Fact]
    public void A_facing_write_is_not_on_the_line_until_a_draw_point()
    {
        var m = Run([.. FacingWest, .. Picture31]);
        Assert.Equal(6, m.Position.Facing);
        Assert.Equal(((byte)8, (byte)8, (byte)4), m.PodLineHeld);
    }

    [Fact]
    public void The_view_refresh_draws_the_line_again()
    {
        var m = Run([.. FacingWest, .. Call1]);
        Assert.Null(m.PodLineHeld);
    }

    [Fact]
    public void The_command_read_draws_the_line_again()
    {
        var m = Run(FacingWest);
        GoldBox.Core.Explore.PodExplore.CommandRead(m);
        Assert.Null(m.PodLineHeld);
    }
}
