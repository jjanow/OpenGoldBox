using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// A girdle of dwarvenkind (item kind 6: Constitution + 1) put on and taken off again leaves the maximum hit points as they
/// were. The programs rebuild them from the rolled ones, which changes a multi-class character for good: its hit points were
/// divided by the classes and rounded at every level (docs/re/original-bugs.md, "Constitution items"). The programs' rebuild
/// stays in their oracle tests (<see cref="CotabSpellProgramTests.Ability_recalculation_matches_tpov_00e3_18d9"/>).
/// </summary>
public class GirdleHitPointsTests
{
    private static readonly byte[] ClassLevels = [10, 15, 10, 10, 11, 12, 11, 19]; // DS:3EBB (cotab-spells.md section 12)

    private static EclCharacter Member(CreatureLayout layout)
    {
        var c = new EclCharacter(new byte[layout.RecordSize], layout.RecordSize, layout);
        c[CreatureField.AbilitiesPermanent + 4] = c[CreatureField.Abilities + 4] = 18;
        c[CreatureField.Levels + 2] = 5; // fighter 5, magic-user 5, thief 6
        c[CreatureField.Levels + 5] = 5;
        c[CreatureField.Levels + 6] = 6;
        c.HpRolled = 21;
        c.HpMax = 41; // the programs' formula gives 21 + (20 + 10 + 12) div 3 = 35
        c.Hp = 30;
        var girdle = new byte[0x43];
        girdle[0x3E] = 0x86;
        c.Items.Add(girdle);
        return c;
    }

    private static void Check(EclCharacter c, Action recalculate)
    {
        for (int k = 0; k < 2; k++)
        {
            c.Items[0][0x34] = 1;
            recalculate();
            Assert.Equal((19, 42, 31), ((int)c[CreatureField.Abilities + 4], c.HpMax, c.Hp)); // (25 + 10 + 12) div 3 = 15 for 14
            c.Items[0][0x34] = 0;
            recalculate();
            Assert.Equal((18, 41, 30), ((int)c[CreatureField.Abilities + 4], c.HpMax, c.Hp));
        }
    }

    [Fact]
    public void Curse()
    {
        var c = Member(CreatureLayout.Cotab);
        Check(c, () => CotabAbilities.Recalculate(4, c, ClassLevels));
    }

    [Fact]
    public void Silver_blades()
    {
        var c = Member(CreatureLayout.Sotsb);
        Check(c, () => SotsbAbilities.Recalculate(4, c, ClassLevels));
    }

    [Fact]
    public void Champions()
    {
        var c = Member(CreatureLayout.Cok);
        Check(c, () => CokAbilities.Recalculate(4, c, ClassLevels));
    }

    [Fact]
    public void Pools_of_darkness()
    {
        var ds = new byte[0x10000];
        ClassLevels.CopyTo(ds, PodRecalc.NameLevels);
        var c = Member(CreatureLayout.Pod);
        var recalc = new PodRecalc(ds);
        // no item raises Constitution there; the recalculation (which the program makes the rebuild) changes nothing
        c.Items[0][0x34] = 1;
        recalc.Abilities(c, 4);
        Assert.Equal((18, 41, 30), ((int)c[CreatureField.Abilities + 4], c.HpMax, c.Hp));
        c[CreatureField.AbilitiesPermanent + 4] = 17; // a point lost for good: (20 + 10 + 12) div 3 = 14 becomes (15 + 10 + 12) div 3 = 12
        recalc.Abilities(c, 4);
        Assert.Equal((17, 39, 28), ((int)c[CreatureField.Abilities + 4], c.HpMax, c.Hp));
    }
}
