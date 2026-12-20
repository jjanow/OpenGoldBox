using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// A PodGame on an installed PoD folder (<see cref="PodGameDirectory"/>, no module) builds its fight kit from the folder's
/// program (<see cref="PodFight.Kit(PodProgram, BaseItemTable)"/>); before s214 the folder answered no rules tables, so
/// the kit was null and every fight was refused.
/// </summary>
[Collection("PodHostScreens")] // the static fight hooks (RunFight)
public sealed class PodFolderKitTests
{
    private static PodGame Folder(string save, IPodPlayer player)
    {
        var pty = PodFightHostingTests.Fixture(Path.Combine("pod", "dosbox-v1.10", "saves", save, "SAVGAMA.PTY"))!;
        var g = new PodGame(new PodGameDirectory(PodData.Dir!), player, 1);
        g.LoadOriginal(File.ReadAllBytes(pty), n => File.Exists(Path.Combine(PodData.Dir!, n)) ? File.ReadAllBytes(Path.Combine(PodData.Dir!, n)) : null, 'A');
        g.UseRecalc(PodProgram.RecalcFor(PodData.Dir!));
        PodHostScreens.Attach(g.Hooks);
        return g;
    }

    [PodFact]
    public void A_game_folder_gives_a_kit_with_the_programs_spells()
    {
        var g = new PodGame(new PodGameDirectory(PodData.Dir!), new PodGameTests.QueuePlayer(), 1);
        var kit = g.Kit;
        Assert.NotNull(kit);
        Assert.True(kit.Pod);
        var expected = PodFight.Kit(PodProgram.Open(PodData.Dir!)!, new PodGameDirectory(PodData.Dir!).ItemTypes()!)!;
        Assert.Equal(expected.SotsbSpellBytes, kit.SotsbSpellBytes);
        Assert.NotNull(kit.PodRecalc);
        Assert.NotNull(kit.PodTurnTable);
    }

    [PodFact]
    public void A_game_folder_runs_the_dragons_gate_fight()
    {
        if (PodFightHostingTests.Fixture(Path.Combine("pod", "dosbox-v1.10", "saves", "dragons", "SAVGAMA.PTY")) is null)
            return;
        var player = new PodGameTests.QueuePlayer();
        var g = Folder("dragons", player);
        Fight? seen = null;
        int hostiles = 0;
        PodHostScreens.RunFight = f =>
        {
            if (seen is not null)
                return; // the gate fight only
            seen = f;
            hostiles = f.List.Count(c => c[FightRules.Hostile] == 1); // before the step after combat clears them
        };
        try
        {
            g.Begin();
        }
        finally
        {
            PodHostScreens.RunFight = null;
        }
        Assert.NotNull(seen);
        Assert.True(hostiles > 0);
        Assert.DoesNotContain("refused FIGHT", player.Log);
    }
}
