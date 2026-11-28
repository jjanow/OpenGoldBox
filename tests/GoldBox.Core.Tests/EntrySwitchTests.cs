using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// The game loop's first pass 0x403E (s68): a NEWECL in the entry's vector 4 is not followed at once. The loop reads
/// the first command, runs that command's vector and only then switches (0x41A1 → 0x3EFA). v1.3's one such vector 4
/// is ECL5 block 7's, which with $4AE0 = 1 sends the party to block 0. <c>PorGame.Enter</c> (the
/// Client's <c>--area</c>) had followed it at once.
/// </summary>
public class EntrySwitchTests
{
    [PorFact]
    public void A_switch_in_the_entry_vector_waits_for_the_first_command()
    {
        var content = PorData.Open();
        var host = new ScriptedEclHost();
        var player = new PorPlayer(host, new ScriptedEncounterUi(), new RecordingCombatRunner(), new ScriptedAreaUi());
        var g = PorGame.Enter(content, PorViewArt.Load(content), 7, 8, 8, Facing.North, player, 1,
            started: s => s.Memory.Write(0x4AE0, 1));
        // NEWECL loaded block 0 and ran its init (0x1917); its vectors wait (DS:442F set).
        Assert.Equal(0, g.Vm.CurrentScript);
        Assert.True(g.Vm.ScriptChanged);
        Assert.Equal(4, g.Memory.InterfaceState); // 0x405D: a 3D block
        g.Loop.Execute(AreaCommand.Forward); // vector 0 ($49E3), then the switch
        Assert.False(g.Vm.ScriptChanged);
    }
}
