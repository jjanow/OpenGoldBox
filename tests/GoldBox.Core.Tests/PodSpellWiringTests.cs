using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's spell unit wired to lane R's ports (<see cref="FightSpells.PodWire"/>, s176 lane E3): Restoration PoD
/// tpov_00bb:4eb8 through the routine table, the heal PoD tpov_00e2:212c and the recalculation PoD tpov_00e2:186e on
/// both the routines' and the handlers' seams, the item add PoD tpov_00ec:19de. The program side of each is pinned by
/// its own oracle (PodRecalcTests, PodSpellRoutineTests); these check the connections.
/// </summary>
public sealed class PodSpellWiringTests
{
    private static (FightSpells Spells, EclCharacter C) Make(byte[] ds)
    {
        var fx = new EffectHandlers(_ => 0) { Cotab = true, PodRolls = true };
        var table = SpellTable.FromBytes(new byte[16 * FightSpells.PodLastId], FightSpells.PodLastId);
        var spells = new FightSpells(table, fx, _ => 0) { Pod = true, Cotab = true };
        spells.PodWire(new PodRecalc(ds));
        var c = new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod);
        fx.List = () => [c];
        return (spells, c);
    }

    [Fact]
    public void PodWire_sets_the_heal_recalculation_and_item_add_seams_of_PoD_tpov_00e2_212c_186e_and_tpov_00ec_19de()
    {
        var (spells, c) = Make(new byte[0x10000]);
        var s = spells.Effects.PodSeams;
        Assert.NotNull(spells.PodRecalc);
        Assert.NotNull(spells.PodRestore);
        Assert.NotNull(s.ClassRecalc);
        Assert.NotNull(s.LevelXp);
        // the heal (PoD tpov_00e2:212c): HP 0x1FC + amount up to the maximum 0xB2, status 0
        c.Record[0xB2] = 20;
        c.Record[0x1FC] = 5;
        Assert.True(spells.PodHeal!(c, 30, 0));
        Assert.Equal(20, c.Record[0x1FC]);
        c.Record[0x1FC] = 5;
        Assert.True(s.Heal!(c, 3, 1));
        Assert.Equal(8, c.Record[0x1FC]);
        // the item add (PoD tpov_00ec:19de): a copy appended
        var item = new byte[0x3F];
        item[0x2E] = 6;
        s.AddItem!(c, item);
        Assert.Single(c.Items);
        Assert.NotSame(item, c.Items[0]);
        Assert.Equal(item, c.Items[0]);
    }

    [Fact]
    public void Spell_102_runs_PoD_Restoration_tpov_00bb_4eb8_on_the_first_target()
    {
        if (PodRecalcTests.ProgramDs.Value is not { } ds)
            return; // needs the private fixture pod/program-v1.10/recalc.json.gz
        Assert.True(FightSpells.PodModelled(102));
        var (spells, c) = Make(ds);
        c.Record[0x151] = 3; // fighter level 3, drained from 5
        c.Record[0x15F] = 5;
        spells.Targets.Add(c);
        spells.Routine(102, c);
        Assert.Equal(4, c.Record[0x151]);
        Assert.Empty(spells.Diagnostics);
    }
}
