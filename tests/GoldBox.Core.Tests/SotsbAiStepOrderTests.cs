using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's AI step <c>tpov_0090:08ce</c> (read s160, docs/re/sotsb-party.md §4b "The AI"): after the move it ends the
/// actions of a creature out of play or helpless (<c>tpov_0151:0e75</c>) <b>before</b> the terrain check
/// <c>tpov_0145:0c52(1, c)</c> and tests nothing after it; the menu's Move (<c>tpov_0089:1194</c>) tests helplessness
/// after the terrain.
/// </summary>
public class SotsbAiStepOrderTests
{
    private const int Rec = 0x1B7;

    private sealed class Terrain(Action<EclCharacter, Fight> onTerrain) : IFightEffects
    {
        public Fight? Fight;
        public void Trigger(int trigger, EclCharacter c, FightState fight) { }
        public void Removed(EclCharacter c, byte[] effect) { }
        public void TerrainCotab(EclCharacter c, FightState fight, bool moved) => onTerrain(c, Fight!);
    }

    private static (Fight Fight, EclCharacter Mover) Build(Terrain terrain)
    {
        var tables = new CombatTables(new byte[66 * CombatTables.TerrainEntrySize], new byte[64], new byte[16], new byte[16],
            new byte[4], new byte[8], new byte[8], new byte[60]);
        var map = new CombatMap(tables) { Sotsb = true };
        var memory = new EclMemory(profile: EclProfiles.Sotsb13) { Party = new EclParty { CurrentIndex = 0 } };
        var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Sotsb);
        c[FightRules.InPlay] = 1;
        memory.Party.Members.Add(c);
        map.SlotCount = 1;
        map.SetSlotCreature(1, c);
        map.SetSlotPosition(1, 10, 10);
        map.SetSlotSize(1, 1);
        map.Rebuild();
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), _ => 0,
            new SotsbFightLoopTestsController(), map, terrain) { Sotsb = true, Program = FightProgram.Cotab };
        terrain.Fight = fight;
        fight.Moves = new FightMoves(map);
        fight.Record(c).InitiativeValue = 5; // movement +6 stays 0: no move, only the tests around it
        return (fight, c);
    }

    private sealed class SotsbFightLoopTestsController : IFightController
    {
        public void Act(Fight fight, EclCharacter creature, bool auto) => fight.EndActions(creature);
    }

    [Theory]
    [InlineData(true, 0)]  // the AI step: helpless before the terrain → actions ended first
    [InlineData(false, 5)] // the menu's Move: not ended by the step (its caller tests after the terrain)
    public void A_helpless_creature_has_its_actions_ended_before_the_terrain_only_in_the_AI_step(bool ai, int want)
    {
        int seen = -1;
        var terrain = new Terrain((c, f) => seen = f.Record(c).InitiativeValue);
        var (fight, c) = Build(terrain);
        c.Effects.Add([0x33, 0, 0, 0, 0, 0, 0, 0, 0]); // a helpless effect (FightRules.HelplessEffects)
        fight.SotsbAiStepping = ai;
        fight.Moves.StepCotab(fight, c, 2);
        Assert.Equal(want, seen);
    }

    [Fact]
    public void A_creature_the_terrain_leaves_helpless_keeps_its_actions_in_the_AI_step()
    {
        var terrain = new Terrain((c, f) => c.Effects.Add([0x33, 0, 0, 0, 0, 0, 0, 0, 0]));
        var (fight, c) = Build(terrain);
        fight.SotsbAiStepping = true;
        fight.Moves.StepCotab(fight, c, 2);
        Assert.Equal(5, fight.Record(c).InitiativeValue);
    }
}
