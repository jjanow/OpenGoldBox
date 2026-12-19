using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// ECL PROGRAM 1 → the ending → the restart, driven through the VM (s187 lane E; docs/re/pod-end-game.md section 2)
/// from the private DOSBox-X saves <c>end_jumper</c> (script 1, the developers' jumper: CMD, COMMD, program 1) and
/// <c>end_epilogue</c> (script 75 with $02EE = 255: what the restart loads after the final script's PROGRAM 1), checked
/// against DOSBox-X v1.10 (tests/fixtures-private/pod/dosbox-v1.10/end-game).
/// </summary>
public class PodEndGameFlowTests
{
    private static string? Fixture(string rel) => PodFightHostingTests.Fixture(Path.Combine("pod", "dosbox-v1.10", rel));

    private static string Temp(string tag)
    {
        var d = GoldBox.Core.Tests.Support.TestTemp.Track(Path.Combine(Path.GetTempPath(), "goldbox-tests", $"podend-{tag}-{Guid.NewGuid():N}"[..30]));
        Directory.CreateDirectory(d);
        return d;
    }

    [PodFact]
    public void Jumper_program_1_saves_slot_z_as_the_original_plays_the_ending_and_resumes_in_the_saved_script()
    {
        if (Fixture(Path.Combine("saves", "end_jumper", "SAVGAMA.PTY")) is null
            || Fixture(Path.Combine("end-game", "SAVGAMZ.PTY")) is not { } originalZ)
            return;
        var dir = Temp("jumper");
        try
        {
            var player = new PodStartFlowTests.FlowPlayer();
            var g = PodFightHostingTests.FromSave("end_jumper", player);
            byte[]? slotZ = null;
            var flow = new PodGameFlow(g, new PodStartFiles(new PodRosterFolder(dir, null)), null)
            {
                SaveSlotZ = game =>
                {
                    var path = Path.Combine(dir, "z.json");
                    ModuleJson.Write(path, game.Save('Z'));
                    slotZ = PodEngineSave.ToOriginalFiles(PorEngineSave.Read(path))[0].Bytes;
                    return path;
                },
                EraseSlotZ = File.Delete,
            };
            // The jumper's third page (EXP SETUP BPIC CMD TEMPLE PRV NXT): CMD; JOURNAL FX WHMENU PARTY COMMD QUIT: COMMD;
            // "WHAT PROGRAM # DO YOU WISH?" 1. After the restart the same keys with 2 (quit to DOS).
            foreach (ushort a in new ushort[] { 3, 4, 3, 4 })
                player.Answers.Enqueue(a);
            player.Numbers.Enqueue(1);
            player.Numbers.Enqueue(2);

            flow.Enter();
            Assert.True(g.Quit, string.Join(" | ", player.Log));
            Assert.NotNull(slotZ);
            // The slot-Z save equals the original's after the same keys (DOSBox-X: SAVGAMZ.PTY in the program's folder):
            // the global area ($0016 = 1, $02E5 = 1, $02E6 = 2, $00C0 = 1 …), the position and the modes.
            var orig = File.ReadAllBytes(originalZ);
            var diffs = Enumerable.Range(0, 1031).Where(i => slotZ![i] != orig[i]).Select(i => $"{i:X3}: {slotZ![i]:X2} != {orig[i]:X2}");
            Assert.Empty(diffs);

            player.Log.Clear();
            Assert.False(flow.AreaLoopEnded()); // the ending, GAME "1": slot Z loaded, the jumper again, PROGRAM 2 quits
            Assert.Equal("vace ending", player.Log[0]);
            Assert.DoesNotContain("intro", player.Log);
            Assert.DoesNotContain(player.Log, l => l.StartsWith("menu Create", StringComparison.Ordinal)); // no start menu
            Assert.True(player.Log.Contains("menu Exp/Setup/Bpic/Cmd/Temple/Prv/Nxt"), string.Join(" | ", player.Log)); // the jumper's page from slot Z
            Assert.Equal("1", flow.Control.GameArgument);
            Assert.Equal(6, g.Memory.Party!.Members.Count);
            Assert.False(File.Exists(Path.Combine(dir, "z.json"))); // the loader erased slot Z
            Assert.False(flow.AreaLoopEnded()); // PROGRAM 2: CONTROL's loop ends
            Assert.Equal(GoldBox.Core.Game.PodControlStep.Quit, flow.Control.Step);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [PodFact]
    public void Restart_from_the_final_scripts_slot_z_shows_elminsters_closing_pages_and_lands_in_script_24()
    {
        if (Fixture(Path.Combine("saves", "end_epilogue", "SAVGAMA.PTY")) is null)
            return;
        var player = new PodStartFlowTests.FlowPlayer();
        var g = PodFightHostingTests.FromSave("end_epilogue", player);
        g.Begin();
        var prints = player.Log.Where(l => l.StartsWith("print ", StringComparison.Ordinal)).ToList();
        Assert.True(prints.Count > 6, string.Join(" | ", player.Log));
        Assert.Equal("print AS IF FROM FAR AWAY, ELMINSTER SPEAKS.", prints[0]);
        Assert.Contains("print THE CRYSTAL IS ALL GONE. THE FOG OF FORGETFULNESS LIFTS...", prints);
        Assert.Contains(prints, p => p.StartsWith("print YOU STAND ONCE AGAIN ON A PEACEFUL", StringComparison.Ordinal));
        // DOSBox-X (GAME 1 with this save as slot Z): script 24 at 0,5 facing east
        Assert.Equal(24, g.Vm.CurrentScript);
        Assert.Equal((0, 5, 2), (g.Memory.Position.X, g.Memory.Position.Y, g.Memory.Position.Facing));
    }
}
