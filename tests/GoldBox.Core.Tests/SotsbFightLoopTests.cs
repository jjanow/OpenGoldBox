using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's turn loop (<c>tpov_0089:011d</c>: Delay <c>tpov_0089:1614</c>, the quick keys of <c>tpov_0089:0a05</c>), the
/// body types of <c>tpov_018b:0deb</c> and a cloud's end, and the third cloud list (docs/re/sotsb-party.md §4b).
/// </summary>
public class SotsbFightLoopTests
{
    private const int Rec = 0x1B7;

    private sealed class Scripted(Action<Fight, EclCharacter, int> act) : IFightController
    {
        public readonly List<EclCharacter> Acted = [];

        public void Act(Fight fight, EclCharacter creature, bool auto)
        {
            Acted.Add(creature);
            act(fight, creature, Acted.Count(c => ReferenceEquals(c, creature)));
        }
    }

    private static (Fight Fight, List<EclCharacter> All) Build(Scripted controller, int count, IFightGeometry? geometry = null)
    {
        var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
        var all = new List<EclCharacter>();
        for (int i = 0; i < count; i++)
        {
            var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Sotsb);
            all.Add(c);
            memory.Party.Members.Add(c);
        }
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), _ => 0, controller,
            geometry ?? new GridGeometry()) { Sotsb = true, Program = FightProgram.Cotab };
        foreach (var c in all)
            fight.Record(c).InitiativeValue = 5;
        return (fight, all);
    }

    [Fact]
    public void Delay_moves_the_creature_to_the_end_of_the_order_and_the_next_one_takes_its_slot()
    {
        var controller = new Scripted((f, c, n) =>
        {
            if (n == 1 && ReferenceEquals(c, f.List[0]))
                f.Delay(c);
            else
                f.EndActions(c);
        });
        var (fight, all) = Build(controller, 3);
        fight.TurnsSotsb([.. all]);
        Assert.Equal([all[0], all[1], all[2], all[0]], controller.Acted);
        Assert.Empty(fight.Diagnostics);
    }

    [Fact]
    public void The_quick_keys_run_the_same_slot_again_with_initiative_0x13()
    {
        var seen = new List<sbyte>();
        var controller = new Scripted((f, c, n) =>
        {
            seen.Add(f.Record(c).InitiativeValue);
            if (n == 1 && ReferenceEquals(c, f.List[1]))
                f.Record(c).InitiativeValue = Fight.SotsbQuickInitiative; // tpov_0089:0a05 keys 0x10 / 0x1E
            else
                f.EndActions(c);
        });
        var (fight, all) = Build(controller, 3);
        fight.TurnsSotsb([.. all]);
        Assert.Equal([all[0], all[1], all[1], all[2]], controller.Acted);
        Assert.Equal(0x13, seen[2]);
    }

    [Fact]
    public void A_creature_with_no_initiative_left_gets_trigger_7_only()
    {
        var controller = new Scripted((f, c, n) => f.EndActions(c));
        var (fight, all) = Build(controller, 2);
        fight.Record(all[0]).InitiativeValue = 0;
        fight.TurnsSotsb([.. all]);
        Assert.Equal([all[1]], controller.Acted);
    }

    private static CombatMap Map()
    {
        var tables = new CombatTables(new byte[66 * CombatTables.TerrainEntrySize], new byte[64], new byte[16],
            new byte[16], new byte[4], new byte[8], new byte[8], new byte[60]);
        return new CombatMap(tables) { Sotsb = true };
    }

    [Theory]
    [InlineData(6, 0x17, 0x1E)]
    [InlineData(7, 0x17, 0x1C)]
    [InlineData(6, 0x1B, 0x1E)]
    [InlineData(6, 0x1D, 0x1D)]
    [InlineData(7, 0x1D, 0x1D)]
    public void A_party_body_takes_SotSBs_type_unless_on_a_stinking_cloud(byte status, byte under, byte want)
    {
        var map = Map();
        var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Sotsb);
        c[FightRules.Status] = status;
        map.SlotCount = 1;
        map.SetSlotCreature(1, c);
        map.SetSlotPosition(1, 10, 10);
        map.SetSlotSize(1, 1);
        map.Arena[10, 10] = under;
        map.Downed(c, new FightState(), sound: false);
        Assert.Equal(want, map.Arena[10, 10]);
        Assert.Equal(under, map.Bodies.Single()!.Terrain);
    }

    [Fact]
    public void A_clouds_end_puts_back_the_bodys_own_type_where_the_program_reads_the_casters()
    {
        var caster = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Sotsb);
        var stone = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Sotsb);
        stone[FightRules.Status] = (byte)CreatureStatus.Petrified;
        var body = new CombatMap.Body(stone, 3, 4, 0x17);
        var effects = new EffectHandlers(_ => 0) { Sotsb = true };
        Assert.Equal(CombatMap.SotsbBodyPetrified, effects.SotsbCloudBody(body, caster));
        effects.SotsbCloudBodyAsProgram = true;
        Assert.Equal(CombatMap.SotsbBody, effects.SotsbCloudBody(body, caster));
    }
}
