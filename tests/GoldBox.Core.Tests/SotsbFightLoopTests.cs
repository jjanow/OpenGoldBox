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

    private static (Fight Fight, List<EclCharacter> All) Build(Scripted controller, int count, IFightGeometry? geometry = null,
        Func<ushort, ushort>? random = null)
    {
        var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
        var all = new List<EclCharacter>();
        for (int i = 0; i < count; i++)
        {
            var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Sotsb);
            all.Add(c);
            memory.Party.Members.Add(c);
        }
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), random ?? (_ => 0), controller,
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

    // tpov_00c9:2558 (s160): a cast begun with a casting time puts the caster back into the order by its new initiative;
    // DS:8F4A − 1 runs that slot again. Initiatives 5, 5, 5 (and 3 for the last in the second row); the dice 1d2 is
    // rolled only on equal initiatives (Random 0 → 1: the other creature moves up; Random 1 → 2: the caster stays).
    [Theory]
    [InlineData(2, 0, new[] { 0, 1, 2, 0 })] // below both: to the end
    [InlineData(4, 0, new[] { 0, 1, 2, 0 })]
    [InlineData(5, 0, new[] { 0, 1, 2, 0 })] // equal, 1d2 = 1 twice: past both
    [InlineData(5, 1, new[] { 0, 0, 1, 2 })] // equal, 1d2 = 2: stays in its slot and runs again at once
    public void A_cast_begun_with_a_casting_time_goes_back_into_the_order_by_initiative(int initiative, int roll, int[] want)
    {
        int rolls = 0;
        var controller = new Scripted((f, c, n) =>
        {
            if (n == 1 && ReferenceEquals(c, f.List[0]))
                f.Postpone(c, (sbyte)initiative);
            else
                f.EndActions(c);
        });
        var (fight, all) = Build(controller, 3, random: _ => { rolls++; return (ushort)roll; });
        fight.TurnsSotsb([.. all]);
        Assert.Equal(want.Select(i => all[i]), controller.Acted);
        Assert.Equal(initiative == 5 ? (roll == 0 ? 2 : 1) : 0, rolls);
        Assert.Empty(fight.Diagnostics);
    }

    [Fact]
    public void A_cast_begun_with_a_casting_time_passes_only_the_faster_creatures()
    {
        var controller = new Scripted((f, c, n) =>
        {
            if (n == 1 && ReferenceEquals(c, f.List[0]))
                f.Postpone(c, 4);
            else
                f.EndActions(c);
        });
        var (fight, all) = Build(controller, 3);
        fight.Record(all[2]).InitiativeValue = 3;
        fight.TurnsSotsb([.. all]);
        Assert.Equal([all[0], all[1], all[0], all[2]], controller.Acted);
    }

    // tpov_0151:2e3b (s161, --aistep): Guard ends the actions; +7 and the message only with combat +0x10 = 0.
    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(1, 0, 0)]
    public void Guard_marks_the_creature_only_when_it_is_not_forced_to_flee(int forced, int guarding, int messages)
    {
        var (fight, all) = Build(new Scripted((f, c, n) => f.EndActions(c)), 1);
        int shown = 0;
        fight.Guarded = _ => shown++;
        fight.Record(all[0])[MonsterAi.ForcedFlee] = (byte)forced;
        fight.Guard(all[0]);
        Assert.Equal(guarding, fight.Record(all[0])[CombatRecord.Guarding]);
        Assert.Equal(0, fight.Record(all[0]).InitiativeValue);
        Assert.Equal(messages, shown);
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
