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
    private static (PorGame Game, FightKit Kit) Brawl(RecordingCombatRunner? runner = null)
    {
        var content = new CotabGameDirectory(CotabData.Dir!);
        var program = GoldBox.Characters.CotabProgram.Open(CotabData.Dir!);
        var player = new PorPlayer(new ScriptedEclHost { StopWhenInputMissing = true },
            new ScriptedEncounterUi { StopWhenInputMissing = true }, runner ?? new RecordingCombatRunner(), null,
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

    /// <summary>
    /// COMBAT on Curse (<c>tpov_003c:17e4</c>): the host builds the fight, runs it and then Curse's after-combat step
    /// (<c>tpov_0045:17a2</c>, <see cref="AfterCombat"/> on Curse's cells): the monsters leave the list, $7EC8 counts the
    /// ones out of play, and on a win every member in play gains its part of the share (<see cref="AfterCombat.ExperienceForCotab"/>).
    /// </summary>
    [CotabFact]
    public void Combat_runs_curses_after_combat_step()
    {
        var runner = new RecordingCombatRunner();
        var (g, kit) = Brawl(runner);
        var host = g.Encounter;
        host.FightBuilder = state => kit.Create(g.Memory, state, g.Rng.Next, Area(g));
        var party = g.Memory.Party!.Members.Take(EncounterHost.ReadCell(g.Memory, AfterCombat.PartySize)).ToList();
        var xp = party.ToDictionary(c => c, c => c.DWord(CombatRules.Experience));
        var monsters = g.Encounter.State.Monsters.ToList();
        int worth = monsters.Sum(CombatRules.CreatureExperience);
        Assert.True(worth > 0, "the brawl's monsters carry experience");
        host.Combat();
        Assert.DoesNotContain(g.Memory.Party.Members, monsters.Contains);
        var calls = runner.Calls;
        Assert.Contains(calls, c => c.StartsWith("Loot", StringComparison.Ordinal) || c == "PartyDestroyed");
        Assert.True(EncounterHost.ReadCell(g.Memory, AfterCombat.MonstersDefeated) > 0);
        if (calls.FirstOrDefault(c => c.StartsWith("Loot", StringComparison.Ordinal)) is { } loot
            && int.Parse(loot[5..], System.Globalization.CultureInfo.InvariantCulture) is var share and > 0)
        {
            // The award runs before the revivals, so a member's state after the step does not say whether it gained:
            // each one has its old experience or its old experience plus its part.
            foreach (var c in party)
                Assert.Contains(c.DWord(CombatRules.Experience), new[] { xp[c], xp[c] + (uint)AfterCombat.ExperienceForCotab(c, share) });
            Assert.Contains(party, c => c.DWord(CombatRules.Experience) > xp[c]);
        }
        else // seed 1 wins the brawl; a later change to the fight may need another seed here
            Assert.Fail($"the brawl was not won: {string.Join(", ", calls)}");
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

    /// <summary>
    /// The placement (<c>tpov_005d:17fe</c>, OVR 0xEF6E / 0xEF9F) reads the monsters' distance from Curse's own cell
    /// $7EC1 (area DS:4FB6 + 0x582), which COMBAT (<c>tpov_003c:17e4</c> with <c>tpov_004c:04b4</c>) sets to 2 outdoors
    /// whatever the script did. Reading PoR's $6DC1 gave 0: the monsters stood among the party (s121 save D; DOSBox-X
    /// has them two placement steps north, out of the 7 × 7 view).
    /// </summary>
    [CotabFact]
    public void Placement_reads_curses_distance_cell()
    {
        static int Nearest(int distance)
        {
            var (g, kit) = Brawl();
            g.Memory.Write(g.Memory.Profile.Cells.ViewFlag, 0); // outdoors: the wilderness arena, no walls in the way
            EncounterHost.WriteCell(g.Memory, FightPlacement.DistanceCell, (ushort)distance);
            var map = new CombatMap(kit.Tables);
            var fight = new Fight(g.Memory, g.Encounter.State, kit.Items, g.Rng.Next, new EndActionsController(), map)
            {
                Program = FightProgram.Cotab,
                Recalculate = kit.Recalculate,
            };
            FightPlacement.Start(fight, map, Area(g));
            int nearest = int.MaxValue;
            foreach (var a in fight.List.Where(c => c[FightRules.Hostile] == 0))
                foreach (var b in fight.List.Where(c => c[FightRules.Hostile] != 0))
                {
                    var (ax, ay) = map.Position(a);
                    var (bx, by) = map.Position(b);
                    nearest = Math.Min(nearest, Math.Max(Math.Abs(ax - bx), Math.Abs(ay - by)));
                }
            return nearest;
        }

        int beside = Nearest(0), apart = Nearest(2);
        Assert.Equal(1, beside);
        Assert.True(apart >= 4, $"nearest monster {apart} squares away");
    }

    /// <summary>
    /// <c>tpov_005d:1030</c>: Curse picks the ground tiles (DUNGCOM / WILDCOM) and the builder by the view flag $4BE6,
    /// not by DS:49FA; PoR by DS:49FA = 1 (0xD81B). The Client's combat screen draws with the same choice.
    /// </summary>
    [Fact]
    public void DungeonArenaFollowsTheViewFlagOnCurse()
    {
        var m = new EclMemory(profile: GoldBox.Core.Ecl.Profiles.EclProfiles.Cotab13) { ViewMode = 1 };
        m.Write(m.Profile.Cells.ViewFlag, 0);
        Assert.False(PorFight.DungeonArena(m)); // outdoors (save C's SAVE 0 → $4BE6): the wilderness
        Assert.Equal(0, PorFight.Area(m, null, 80).ViewMode);
        m.Write(m.Profile.Cells.ViewFlag, 1);
        m.ViewMode = 0;
        Assert.True(PorFight.DungeonArena(m));
        Assert.Equal(1, PorFight.Area(m, null, 80).ViewMode);
        var por = new EclMemory { ViewMode = 1 };
        Assert.True(PorFight.DungeonArena(por));
        por.ViewMode = 3;
        Assert.False(PorFight.DungeonArena(por));
    }
}
