using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// <see cref="TrainingVisit"/>: the experience above one level, kept or cut when a character trains, and what the hall
/// counts for the rest of the visit; and the checks of the Krynn games, which leave the record alone until then
/// (docs/re/original-bugs.md).
/// </summary>
public class TrainingVisitTests
{
    private static EclCharacter Someone(int xp, string name = "A")
    {
        var c = new EclCharacter(new byte[0x11D]) { Name = name };
        SetXp(c, xp);
        return c;
    }

    private static void SetXp(EclCharacter c, int xp)
    {
        for (int i = 0; i < 4; i++)
            c[CreatureField.Experience + i] = (byte)(xp >> (8 * i));
    }

    private static int Xp(EclCharacter c) =>
        c[CreatureField.Experience] | c[CreatureField.Experience + 1] << 8 | c[CreatureField.Experience + 2] << 16;

    [Fact]
    public void Without_the_option_the_experience_is_cut_and_counted_as_it_stands()
    {
        var v = new TrainingVisit(() => false);
        var c = Someone(9000);
        v.Cut(c, 4999);
        v.Done(c, 4999, 9000);
        Assert.Equal(4999, Xp(c));
        Assert.Equal(4999, v.Counted(c));
        v.Cut(c, 0); // nothing above one level
        Assert.Equal(4999, Xp(c));
    }

    [Fact]
    public void With_the_option_the_record_keeps_it_and_the_visit_counts_what_the_program_would_have_left()
    {
        var v = new TrainingVisit(() => true);
        var c = Someone(9000);
        Assert.Equal(9000, v.Counted(c));
        v.Cut(c, 4999);
        c[CreatureField.Levels]++;
        v.Done(c, 4999, 9000);
        Assert.Equal(9000, Xp(c));
        Assert.Equal(4999, v.Counted(c));
        // another class of the same character trains on what is left, with nothing more to cut
        v.Done(c, 0, 4999);
        Assert.Equal(4999, v.Counted(c));
        // removed and added again: another object, the same character
        var again = new EclCharacter(c.Record.ToArray());
        Assert.Equal(4999, v.Counted(again));
        Assert.Equal(9000, v.Counted(Someone(9000, "B")));
        // experience gained or lost since: the whole total
        SetXp(c, 9100);
        Assert.Equal(9100, v.Counted(c));
        // the next visit
        SetXp(c, 9000);
        Assert.Equal(9000, new TrainingVisit(() => true).Counted(c));
    }

    /// <summary>The Krynn games' check, on Champions' layout: a fighter's levels 2, 3, 4 at 200, 300, 400, trained at 900.</summary>
    [Theory]
    [InlineData(1, CokTraining.Refusal.WrongHall)]
    [InlineData(8, CokTraining.Refusal.None)]
    public void The_krynn_check_leaves_the_experience_and_hands_the_cut_on(byte hall, CokTraining.Refusal expected)
    {
        var tables = KrynnTables.Cok;
        var ds = new byte[0x10000];
        ds[tables.ClassBits + 2] = 8;
        for (int level = 1; level < 18; level++)
            BitConverter.GetBytes(100 * level).CopyTo(ds, tables.XpRows + tables.RowStride * 2 + 4 * level);
        foreach (bool program in new[] { false, true })
        {
            var t = new CokTraining(ds, new CokRecalc(ds, tables)) { CutBeforeQuestion = program };
            var c = new EclCharacter(new byte[CreatureLayout.Cok.RecordSize], CreatureLayout.Cok.RecordSize, CreatureLayout.Cok);
            c.Record[0xF9 + 2] = 1;
            SetXp(c, 900);
            var plan = t.Begin(c, hall, creating: false);
            Assert.Equal(expected, plan.Refusal);
            Assert.Equal(program ? 299 : 900, Xp(c));
            Assert.Equal(program || expected != CokTraining.Refusal.None ? 0 : 299, plan.Cap);
            // once trained to level 2, 299 counted is short of level 3's 300
            c.Record[0xF9 + 2] = 2;
            Assert.Equal(CokTraining.Refusal.NotEnoughXp, t.Begin(c, 8, creating: false, counted: 299).Refusal);
        }
    }
}
