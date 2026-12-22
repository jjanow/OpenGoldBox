using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Data.Dkk;
using GoldBox.Core.Tests.Support;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>Death Knights' FIX with the program's faults fixed (docs/re/original-bugs.md, "Death Knights of Krynn (camp FIX)").</summary>
public sealed class DkkCampFixTests
{
    private static EclCharacter Member(int hp, int max, bool caster = true)
    {
        var r = new byte[CreatureLayout.Dkk.RecordSize];
        DkkRecord.SetCaster(r, caster);
        var c = new EclCharacter(r, r.Length, CreatureLayout.Dkk);
        c[CreatureField.InPlay] = 1;
        c[CreatureField.Abilities + 2] = 18;
        (c.HpMax, c.Hp) = (max, hp);
        return c;
    }

    /// <summary>The minutes of the two rests, and the FIX run on the members.</summary>
    private static List<int> Run(byte[]? classLevels, params EclCharacter[] members)
    {
        var p = new EclParty { CurrentIndex = 0 };
        p.Members.AddRange(members);
        var m = new EclMemory(profile: EclProfiles.Dkk110) { Party = p };
        var state = new CampState();
        var spells = new CampSpells(new SpellTable(new Dictionary<int, SpellInfo>()), _ => false) { Cok = true, Dkk = true };
        var minutes = new List<int>();
        var fix = new DkkCampFix(new CampRest(m, state, spells, _ => 0, (_, _) => { }, _ => false), _ => 0)
        {
            ClassLevels = classLevels,
            QuietRest = () =>
            {
                minutes.Add(state.RestTime[CampTime.Hours] * 60 + state.RestTime[CampTime.TenMinutes] * 10 + state.RestTime[CampTime.Minutes]);
                return false;
            },
        };
        Assert.False(fix.Run(null!));
        return minutes;
    }

    [Fact]
    public void The_first_rest_counts_only_members_who_cast()
    {
        var cleric = Member(10, 10);
        cleric[CreatureField.ClericSlots] = 2;
        Assert.Equal(240 + 30, Run(null, cleric, Member(1, 101))[0]);
        // 13 missing of the cleric's 27: halved. The program's 14 left over and the fighter's 27 would make it a fifth
        Assert.Equal(270 / 2, Run(null, cleric, Member(1, 14, caster: false))[0]);
    }

    [Fact]
    public void The_first_rest_divides_by_the_whole_quotient()
    {
        EclCharacter Priest(int hp)
        {
            var c = Member(hp, 10);
            foreach (int level in new[] { 1, 5, 6 })
                c[CreatureField.ClericSlots + (level - 1)] = 1;
            c[CreatureField.DruidSlots + 1] = 1;
            return c;
        }
        // 27 + 27 + 78 + 90 a priest, two of them, 1 missing: 480 + 15 + 30 + 75 + 90 minutes by 444 (its low byte is 188)
        Assert.Equal(690 / 444, Run(null, Priest(10), Priest(9))[0]);
    }

    /// <summary>Raise Dead takes the Constitution point for good and the maximum HP by the class table; race 2 is never raised.</summary>
    [DkkFact]
    public void Raise_dead_costs_a_point_of_constitution_and_its_hit_points()
    {
        var table = DkkFight.Kit(DkkData.Open()).CotabClassLevels;
        Assert.NotNull(table);
        foreach (int cls in new[] { 2, 3 }) // fighter; class 3 counts as the others, 2 a level above 15
        {
            var cleric = Member(10, 10);
            cleric[CreatureField.SpellsMemorised] = DkkCampFix.RaiseDead;
            var dead = Member(0, 60, caster: false);
            dead[CreatureField.Status] = 6;
            dead[CreatureField.InPlay] = 0;
            dead[CreatureField.Race] = 3;
            dead[CreatureField.Levels + cls] = 5;
            dead[CreatureField.Abilities + 4] = dead[CreatureField.AbilitiesPermanent + 4] = 16;
            int loss = CokAbilities.ConstitutionHitPoints(dead, 16, table)!.Value - CokAbilities.ConstitutionHitPoints(dead, 15, table)!.Value;
            Assert.Equal(5, loss);
            Run(table, cleric, dead);
            Assert.Equal((0, 1, 15, 15, 55), ((int)dead[CreatureField.Status], (int)dead[CreatureField.InPlay],
                (int)dead[CreatureField.Abilities + 4], (int)dead[CreatureField.AbilitiesPermanent + 4], dead.HpMax));
        }
        var priest = Member(10, 10);
        priest[CreatureField.SpellsMemorised] = DkkCampFix.RaiseDead;
        var elf = Member(0, 60, caster: false);
        (elf[CreatureField.Status], elf[CreatureField.Race]) = (6, 2);
        Run(table, priest, elf);
        Assert.Equal(6, elf[CreatureField.Status]);
    }
}
