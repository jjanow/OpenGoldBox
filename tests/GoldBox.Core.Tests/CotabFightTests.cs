using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's fight loop and start (<c>tpov_0057</c>, <c>tpov_005d</c>; docs/re/cotab-fight.md) on Core's
/// <see cref="Fight"/> with <see cref="FightProgram.Cotab"/>, on the Tilverton brawl (save A, LOADMON 4 × 10), built
/// headless from Curse's kit. The game host builds the same fight since s101.
/// </summary>
public sealed class CotabFightTests
{
    private static (PorGame Game, FightKit Kit) Brawl()
    {
        var content = new CotabGameDirectory(CotabData.Dir!);
        var program = GoldBox.Characters.CotabProgram.Open(CotabData.Dir!);
        var player = new PorPlayer(new ScriptedEclHost { StopWhenInputMissing = true },
            new ScriptedEncounterUi { StopWhenInputMissing = true }, new RecordingCombatRunner(), null,
            ConfigureVm: vm => GoldBox.Characters.CotabVmHooks.Attach(vm, program, faithful: true));
        var g = PorGame.FromCotabSave(content, PorViewArt.Load(content), Path.Combine(CotabData.Dir!, "SAVGAMA.DAT"), player, 1);
        g.Encounter.ClearMonsters();
        g.Encounter.LoadMonster(4, 10, 4);
        Assert.Equal(10, g.Encounter.State.Monsters.Count);
        var kit = PorFight.Kit(content)!;
        kit.Recalculate = g.Vm.CotabStatRecalc;
        return (g, kit);
    }

    private static FightStartArea Area(PorGame g) =>
        PorFight.Area(g.Memory, (g.Encounter.Map as MapPlanes)?.Planes, g.Vm.CurrentScript);

    [CotabFact]
    public void The_brawl_runs_on_curses_fight_start()
    {
        var (g, kit) = Brawl();
        Assert.Equal(1, Area(g).ViewMode); // Tilverton: the view flag $4BE6 is set, so the 3D arena
        var fight = kit.Create(g.Memory, g.Encounter.State, g.Rng.Next, Area(g));
        Assert.Equal(FightProgram.Cotab, fight.Program);
        Assert.Equal(Fight.CotabIdleRounds, fight.State.RoundLimit);
        Assert.True(fight.List.Count > 10);
        int rounds = fight.Run(200);
        Assert.InRange(rounds, 1, 199);
    }

    [CotabFact]
    public void A_curse_fight_with_no_attack_ends_after_fifteen_rounds()
    {
        var (g, kit) = Brawl();
        var map = new CombatMap(kit.Tables);
        var fight = new Fight(g.Memory, g.Encounter.State, kit.Items, g.Rng.Next, new EndActionsController(), map)
        {
            Program = FightProgram.Cotab,
            Recalculate = kit.Recalculate,
        };
        FightPlacement.Start(fight, map, Area(g));
        Assert.Equal(15, fight.Run(100)); // tpov_0057:09b3: DS:75A8 (15) <= the round DS:75A7
        var por = new Fight(g.Memory, g.Encounter.State, kit.Items, g.Rng.Next, new EndActionsController(), map)
        {
            Recalculate = kit.Recalculate,
        };
        FightPlacement.Start(por, map, Area(g));
        Assert.Equal(40, por.Run(40)); // PoR's fight has no such limit
    }
}
