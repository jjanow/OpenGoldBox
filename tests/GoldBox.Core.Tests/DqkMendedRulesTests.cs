using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;
using GoldBox.Data.Games;

namespace GoldBox.Core.Tests;

/// <summary>Dark Queen's party rules where the game plays better than the program (original-bugs.md): the switches as the hall sets them, beside the program's own way, which
/// <see cref="DqkPartyRulesTests"/> proves. The numbers are dqk-party.md section 4.1's and the experience table's.</summary>
public sealed class DqkMendedRulesTests
{
    private sealed class DqkTheoryAttribute : TheoryAttribute
    {
        public DqkTheoryAttribute() => Skip = DqkData.Dir is null ? DqkData.SkipReason : null;
    }

    private const int Experience = 0x44, HpMax = 0x89, HpRolled = 0xC0, Hp = 0x198;

    private static readonly Lazy<byte[]> Segment = new(() => DqkRules.SegmentOf(new DqkGameDirectory(DqkData.Dir!))!);

    private static EclCharacter Member(int race, int cls, int xp, params (int Class, byte Level)[] levels)
    {
        var d = new byte[DqkRecord.Size];
        d[DqkRecord.Race] = (byte)race;
        d[DqkRecord.Class] = (byte)cls;
        for (int a = 0; a < 6; a++)
            d[DqkRecord.Abilities + 2 * a] = d[DqkRecord.Abilities + 2 * a + 1] = 13;
        BitConverter.GetBytes(xp).CopyTo(d, Experience);
        foreach (var (k, level) in levels)
        {
            d[DqkRecord.Levels + k] = level;
            if (k == 0)
                d[DqkRecord.Deity] = 1;
            if (k == 1)
                d[DqkRecord.KnightOrder] = 1;
        }
        d[HpMax] = d[HpRolled] = d[Hp] = 40;
        return new EclCharacter(d, DqkRecord.Size, CreatureLayout.Dqk);
    }

    private static int Xp(EclCharacter c) => BitConverter.ToInt32(c.Record, Experience);

    private sealed class Calls(bool yes) : IPodTrainingCalls
    {
        public PodTraining.Refusal Why;
        public int Asked;
        public bool Gate() => true;
        public void Refused(PodTraining.Refusal why) => Why = why;
        public bool Ask(EclCharacter c, IReadOnlyList<(int Class, int Level)> lines)
        {
            Asked++;
            return yes;
        }
        public void Congratulated() { }
        public (int Spell, bool More) Learn(EclCharacter c) => (0, false);
        public bool HasEffect(EclCharacter c, byte id) => c.HasEffect(id);
        public void AddEffect(EclCharacter c, byte id) => throw new InvalidOperationException();
    }

    private static Calls Train(EclCharacter c, bool yes = true, bool asProgram = false, byte hall = 0xFF)
    {
        var ds = Segment.Value;
        var calls = new Calls(yes);
        new PodTraining(ds, PodTables.Dqk) { CutBeforeQuestion = asProgram, Hall = () => hall }.Train(c, false, _ => 0, new PodRecalc(ds, PodTables.Dqk).Class, calls);
        return calls;
    }

    /// <summary>DQK-B3: the class at its race's limit no longer prices the one that rises.</summary>
    [DqkTheory]
    [InlineData(2, 8, 0, 11, 2, 9, 1_000_000, 749_999)] // half-elf cleric and fighter
    [InlineData(5, 8, 0, 10, 2, 5, 750_000, 89_999)] // kender cleric and fighter
    [InlineData(0, 8, 0, 12, 2, 10, 1_250_000, 999_999)] // Silvanesti cleric and fighter
    [InlineData(3, 14, 2, 11, 6, 8, 1_000_001, 500_000)] // mountain dwarf fighter and thief
    public void A_class_at_its_limit_costs_no_experience(int race, int cls, int a, byte levelA, int b, byte levelB, int xp, int program)
    {
        var theirs = Member(race, cls, xp, (a, levelA), (b, levelB));
        Train(theirs, asProgram: true);
        Assert.Equal(program, Xp(theirs));
        var ours = Member(race, cls, xp, (a, levelA), (b, levelB));
        Train(ours);
        Assert.Equal(xp, Xp(ours));
        Assert.Equal((levelA + 1, (int)levelB), (ours.Record[DqkRecord.Levels + a], ours.Record[DqkRecord.Levels + b]));
    }

    /// <summary>A human fighter of 9 with enough for level 12: one level a time, and what is over the price of level 11 goes only when he trains.</summary>
    [DqkFact]
    public void The_experience_is_cut_only_after_Yes()
    {
        EclCharacter Fighter() => Member(6, 2, 1_000_001, (2, 9));
        var c = Fighter();
        Assert.Equal(1, Train(c, yes: false).Asked);
        Assert.Equal((1_000_001, 9), (Xp(c), c.Record[DqkRecord.Levels + 2]));
        Assert.Equal(PodTraining.Refusal.NotTaught, Train(c, hall: 1).Why); // a hall for mages
        Assert.Equal((1_000_001, 9), (Xp(c), c.Record[DqkRecord.Levels + 2]));
        Train(c);
        Assert.Equal((750_000, 10), (Xp(c), c.Record[DqkRecord.Levels + 2]));
        c = Fighter();
        Train(c, yes: false, asProgram: true);
        Assert.Equal((750_000, 9), (Xp(c), c.Record[DqkRecord.Levels + 2]));
    }

    [DqkTheory]
    [InlineData(2, 12, true, false)] // the Sword from 10 on
    [InlineData(2, 9, true, true)]
    [InlineData(2, 18, false, false)] // his own limit
    [InlineData(1, 12, false, false)] // the Crown stays under the race's limit
    [InlineData(3, 12, true, true)] // the Rose
    public void A_half_elf_knight_shows_ready_when_he_can_train(byte order, byte level, bool ready, bool program)
    {
        var c = Member(2, 1, 50_000_000, (1, level));
        c.Record[DqkRecord.KnightOrder] = order;
        Assert.Equal(ready, new PodTraining(Segment.Value, PodTables.Dqk).CanTrain(c.Record));
        Assert.Equal(program, new PodTraining(Segment.Value, PodTables.Dqk) { FaithfulReadyFlag = true }.CanTrain(c.Record));
        Assert.Equal(ready, Train(c).Asked == 1);
    }

    private sealed class NoCalls : IPodModifyCalls
    {
        public void Page() { }
        public void Draw(int field, bool lit) { }
        public void Recalc(EclCharacter c) { }
        public void PagePart() { }
        public void Kept(EclCharacter c) { }
    }

    /// <summary>The hit points Modify allows: a fighter's most by his die of 10, a knight's least from level 10 on as of the ranger's kind.</summary>
    [DqkTheory]
    [InlineData(2, 5, 5, 50, 5, 40)]
    [InlineData(2, 9, 9, 90, 9, 72)]
    [InlineData(1, 9, 10, 100, 10, 100)]
    [InlineData(1, 10, 12, 102, 0, 102)]
    [InlineData(1, 18, 28, 118, 0, 118)]
    public void Least_and_most_hit_points(int cls, byte level, int least, int most, int programLeast, int programMost)
    {
        var c = Member(6, cls, 0, (cls, level));
        var ours = new PodModify(c, Segment.Value, new NoCalls());
        Assert.Equal((least, most), (ours.MinHp(c.Record), ours.MaxHp(c.Record)));
        var program = new PodModify(c, Segment.Value, new NoCalls()) { FaithfulFighterHp = true, FaithfulKnightHp = true };
        Assert.Equal((programLeast, programMost), (program.MinHp(c.Record), program.MaxHp(c.Record)));
    }

    /// <summary>0x08AEC for Constitution as the game runs it: the maximum moves by what the change is worth (a knight counts a level more), effect 0x3E comes once at 20.</summary>
    [DqkFact]
    public void Constitution_moves_the_maximum_by_its_own_share()
    {
        var c = Member(6, 1, 0, (1, 5));
        var recalc = new PodRecalc(Segment.Value, PodTables.Dqk);
        void Constitution(byte value)
        {
            c.Record[DqkRecord.Abilities + 8] = value;
            recalc.Abilities(c, 4);
            recalc.Abilities(c, 4);
        }
        Constitution(16); // 13 before: 2 a level for 6
        Assert.Equal((52, 52, 16), (c.HpMax, c.Hp, c.Record[DqkRecord.Abilities + 9]));
        Constitution(20); // 5 a level
        Assert.Equal((70, 70), (c.HpMax, c.Hp));
        Assert.Single(c.Effects, e => e[0] == 0x3E);
        Constitution(13);
        Assert.Equal((40, 40), (c.HpMax, c.Hp));
        Assert.Empty(c.Effects);
    }

    /// <summary>A knight of the Crown of level 20 with next to no hit points: two levels fall, four points with them.</summary>
    [DqkFact]
    public void The_next_order_leaves_a_weak_knight_alive()
    {
        EclCharacter Knight()
        {
            var c = Member(6, 1, 4_200_000, (1, 20));
            c.Record[HpMax] = c.Record[HpRolled] = c.Record[Hp] = 3;
            return new EclCharacter([.. c.Record], DqkRecord.Size, CreatureLayout.Dqk);
        }
        var recalc = new PodRecalc(Segment.Value, PodTables.Dqk);
        var ours = Knight();
        new PodTraining(Segment.Value, PodTables.Dqk).Advance(ours, recalc.Class);
        Assert.Equal((2, 18), (ours.Record[DqkRecord.KnightOrder], ours.Record[DqkRecord.Levels + 1]));
        Assert.Equal((1, 1, 0), (ours.HpMax, ours.Hp, ours.HpRolled));
        var theirs = Knight();
        new PodTraining(Segment.Value, PodTables.Dqk) { ByteHp = true }.Advance(theirs, recalc.Class);
        Assert.Equal(255, theirs.HpMax);
    }
}
