using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>
/// Curse's training learn list (<c>tpov_00a7:4d07</c> → <c>tpov_00af:347c</c> kind 4 → <c>tpov_00c2:0a74</c> mode 4) as the
/// Client's hall builds it (<see cref="PartyMenuFlow.CotabLearnRows"/>): the spells of <c>CotabTraining.Learnable</c>, in
/// <see cref="CotabSpellLists.Build"/>'s order with its level headings. Needs GOLDBOX_COTAB_DIR.
/// </summary>
public class CotabTrainingLearnListTests
{
    private static string? Dir()
    {
        var d = Environment.GetEnvironmentVariable("GOLDBOX_COTAB_DIR");
        return string.IsNullOrWhiteSpace(d) || !Directory.Exists(d) ? null : d;
    }

    public sealed class CotabDataFactAttribute : FactAttribute
    {
        public CotabDataFactAttribute()
        {
            if (Dir() is null)
                Skip = "needs GOLDBOX_COTAB_DIR";
        }
    }

    [CotabDataFact]
    public void ModeFourRowsForANewMage()
    {
        var ds = GoldBox.Characters.CotabProgram.Open(Dir()!);
        var c = new EclCharacter(null, 0x1A6, CreatureLayout.Cotab);
        c[CreatureField.Abilities + 1] = 16;            // Intelligence: the magic-user's castable test
        c[0x10E] = 3;                                     // magic-user level 3
        c[0x12C + 2 * 5 + 1] = 1;                         // "to choose" slots: magic-user levels 1 and 2
        c[0x12C + 2 * 5 + 2] = 1;
        var list = GoldBox.Characters.CotabTraining.Learnable(c.Record, ds);
        Assert.NotEmpty(list);
        var rows = PartyMenuFlow.CotabLearnRows(c, ds, list);
        Assert.NotNull(rows);
        Assert.Equal(list.Order(), rows!.Select(r => r.Spell).Order());
        int Level(int id) => ds.S8(GoldBox.Characters.CotabProgram.Spells + id * 16 + 1);
        var levels = rows.Select(r => Level(r.Spell)).ToList();
        Assert.Equal(levels.Order(), levels);             // by level, each level in id order
        Assert.Equal(1, rows[0].HeadingLevel);
        int firstTwo = levels.IndexOf(2);
        Assert.True(firstTwo > 0);
        Assert.Equal(2, rows[firstTwo].HeadingLevel);
        Assert.Equal(2, rows.Count(r => r.HeadingLevel is not null));
        // a known spell drops out of both
        c[0x78 + list[0]] = 1;
        var fewer = GoldBox.Characters.CotabTraining.Learnable(c.Record, ds);
        Assert.DoesNotContain(list[0], fewer);
        Assert.Equal(fewer.Order(), PartyMenuFlow.CotabLearnRows(c, ds, fewer)!.Select(r => r.Spell).Order());
    }
}
