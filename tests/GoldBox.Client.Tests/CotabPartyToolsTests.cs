using GoldBox.Characters;
using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Por;
using Xunit.Abstractions;

namespace GoldBox.Client.Tests;

/// <summary>
/// The party tools on a Curse of the Azure Bonds game (docs/party-tools.md "On Curse", PLAN step 1 G7): LEVEL UP runs
/// Curse's training <c>tpov_00a7:4d07</c>, FIX STATS its class recalculation <c>tpov_00fe:03c6</c>, FIX DRAIN its
/// Restoration <c>tpov_00c2:3d68</c>; PoR's class conversions are not offered. Needs GOLDBOX_COTAB_DIR.
/// </summary>
public class CotabPartyToolsTests(ITestOutputHelper output)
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

    private sealed class Host : IScreenHost
    {
        public void Push(IScreen screen) { }
        public void Pop() { }
        public void Quit() { }
        public void SaveBindings() { }
    }

    private static void Press(IScreen s, ActionInput input, GameAction a)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        input.Inject(a);
        s.Update(input);
    }

    /// <summary>A human of <paramref name="cls"/> at <paramref name="level"/> with every ability 16 and the experience
    /// <paramref name="xp"/>, recalculated as Curse's training does.</summary>
    private static EclCharacter Member(CotabProgram ds, int cls, int level, long xp)
    {
        var c = new EclCharacter(null, 0x1A6, CreatureLayout.Cotab) { Name = "TESTER" };
        var r = c.Record;
        for (int k = 0x10; k <= 0x1D; k++)
            r[k] = 16;
        r[0x74] = 7;                 // human
        r[0x75] = (byte)cls;         // single class
        r[0x109 + cls] = (byte)level;
        r[0xE5] = (byte)level;       // the highest level
        r[0x78] = 10;                // max HP
        r[0x1A4] = 10;               // HP
        uint x = (uint)xp;
        r[0x127] = (byte)x; r[0x128] = (byte)(x >> 8); r[0x129] = (byte)(x >> 16); r[0x12A] = (byte)(x >> 24);
        CotabPorImport.RecalcClassStats(r, ds, 0);
        return c;
    }

    /// <summary>Curse's hall check leaves the experience on a refusal and before the question; it hands the cut on, and one
    /// visit with the experience kept gives no second level (docs/re/original-bugs.md).</summary>
    [CotabDataFact]
    public void The_hall_check_cuts_no_experience()
    {
        var ds = CotabProgram.Open(Dir()!)!;
        int xp = (int)CotabTraining.XpFor(ds, 2, 8), cut = (int)CotabTraining.XpFor(ds, 2, 5) - 1;
        var c = Member(ds, 2, 3, xp);
        Assert.Equal((CotabTraining.Refusal.WrongHall, 0), (CotabTraining.Check(c.Record, ds, 0, free: true) is var no ? (no.Refusal, no.Cap) : default));
        Assert.Equal(xp, CotabTraining.Xp(c.Record));
        var (refusal, mask, cap) = CotabTraining.Check(c.Record, ds, 0xFF, free: true);
        Assert.Equal((CotabTraining.Refusal.None, cut), (refusal, cap));
        Assert.Equal(xp, CotabTraining.Xp(c.Record));
        var visit = new TrainingVisit(() => true);
        visit.Cut(c, cap);
        CotabTraining.Train(c.Record, ds, _ => 0, mask, CotabTraining.Fixes.Fixed, _ => 0, free: true, who: c);
        visit.Done(c, cap, xp);
        Assert.Equal((4, xp), (c.Record[0x109 + 2], (int)CotabTraining.Xp(c.Record)));
        Assert.Equal(CotabTraining.Refusal.NotEnoughXp, CotabTraining.Check(c.Record, ds, 0xFF, true, counted: visit.Counted(c)).Refusal);
        Assert.Equal(CotabTraining.Refusal.None, CotabTraining.Check(c.Record, ds, 0xFF, true, counted: new TrainingVisit(() => true).Counted(c)).Refusal);
    }

    [CotabDataFact]
    public void Level_up_runs_Curses_training_to_the_level_the_experience_buys()
    {
        var ds = CotabProgram.Open(Dir()!);
        long xp = CotabTraining.XpFor(ds, 2, 4);              // a fighter's experience for level 4
        var c = Member(ds, 2, 1, xp);
        Assert.Equal([(2, 2)], CotabPartyTools.CanRise(c, ds));
        var rng = new Random(7);
        int n = CotabPartyTools.LevelUp(c, ds, m => (ushort)rng.Next(m), _ => throw new InvalidOperationException("no spell for a fighter"),
            CotabTraining.Fixes.Fixed);
        Assert.Equal(3, n);                                   // 1 → 4, three trainings
        Assert.Equal(4, c.Record[0x109 + 2]);
        Assert.Equal(xp, CotabTraining.Xp(c.Record));         // no experience cap written, nothing lost
        Assert.True(c.Record[0x78] > 10 && c.Record[0x78] - c.Record[0x1A4] == 0); // HP rose, the damage kept (none)
        Assert.Empty(CotabPartyTools.CanRise(c, ds));
        Assert.Equal(0, CotabPartyTools.LevelUp(c, ds, _ => 0, _ => 0, CotabTraining.Fixes.Fixed));

        var hurt = Member(ds, 2, 1, xp);
        hurt.Record[0x195] = 4;                               // unconscious: the hall's first test
        Assert.Equal(0, CotabPartyTools.LevelUp(hurt, ds, _ => 0, _ => 0, CotabTraining.Fixes.Fixed));
        Assert.Equal(1, hurt.Record[0x109 + 2]);

        var drained = Member(ds, 2, 1, CotabTraining.XpFor(ds, 2, 2)); // two levels drained of 700 HP (wide-hp.md section 7)
        drained.Record[0xE7] = 2;
        drained.DrainedHp = 700;
        Assert.Equal(1, CotabPartyTools.LevelUp(drained, ds, _ => 0, _ => 0, CotabTraining.Fixes.Fixed));
        Assert.Equal((350, 1), (drained.DrainedHp, drained.Record[0xE7]));
    }

    [CotabDataFact]
    public void A_new_magic_user_level_offers_the_halls_learn_list()
    {
        var ds = CotabProgram.Open(Dir()!);
        var c = Member(ds, 5, 1, CotabTraining.XpFor(ds, 5, 2));
        IReadOnlyList<int>? offered = null;
        int n = CotabPartyTools.LevelUp(c, ds, _ => 0, list => { offered = list; return list[^1]; }, CotabTraining.Fixes.Fixed);
        Assert.Equal(1, n);
        Assert.NotNull(offered);
        Assert.Equal(1, c.Record[0x78 + offered![^1]]);
    }

    /// <summary>Curse's experience table ends at level 12: a class there has no next threshold for the tool, whatever
    /// lies after the table in the program (the bytes Restoration's original bug read, original-bugs.md).</summary>
    [CotabDataFact]
    public void No_class_rises_past_the_experience_tables_last_level()
    {
        var ds = CotabProgram.Open(Dir()!);
        for (int cls = 0; cls <= 7; cls++)
            output.WriteLine($"class {cls}: level 12 {CotabTraining.XpFor(ds, cls, 12)}, after it {CotabTraining.XpFor(ds, cls, 13)}");
        foreach (int cls in new[] { 0, 2, 5, 6 })
        {
            var c = Member(ds, cls, CotabPartyTools.LastLevel, 50_000_000);
            Assert.Equal(0, CotabPartyTools.Trainable(c.Record, ds));
            Assert.Equal(0, CotabPartyTools.LevelUp(c, ds, _ => 0, l => l[0], CotabTraining.Fixes.Fixed));
        }
    }

    [CotabDataFact]
    public void Fix_drain_gives_the_levels_back_through_Curses_Restoration()
    {
        var dir = Dir()!;
        var ds = CotabProgram.Open(dir);
        var kit = PorFight.Kit(new CotabGameDirectory(dir))!;
        Assert.NotNull(kit.CotabExperienceRows);
        var c = Member(ds, 2, 3, CotabTraining.XpFor(ds, 2, 3));
        c.Record[0xE7] = 2;                                   // two levels drained
        c.Record[0xE8] = 8;                                   // and 8 max HP with them
        var party = new EclParty();
        party.Members.Add(c);
        var effects = new EffectHandlers(_ => 0) { Cotab = true, List = () => party.Members };
        FightKit.WireLevels(effects, null, m => CotabPorImport.RecalcClassStats(m.Record, ds, 0));
        var spells = new FightSpells(kit.Spells, effects, _ => 0) { Cotab = true, CotabExperienceRows = kit.CotabExperienceRows };
        int n = PartyTools.CotabFixDrain(c, spells);
        Assert.Equal(2, n);
        Assert.Equal(0, c.Record[0xE7]);
        Assert.Equal(0, c.Record[0xE8]);
        Assert.Equal(5, c.Record[0x109 + 2]);                 // 3 + the two levels
        Assert.Equal(18, c.Record[0x78]);                     // the drained HP back
        Assert.True(CotabTraining.Xp(c.Record) >= CotabTraining.XpFor(ds, 2, 5));
    }

    [CotabDataFact]
    public void The_page_on_Curse_lists_Curses_tools_and_no_class_conversion()
    {
        var ds = CotabProgram.Open(Dir()!);
        var c = Member(ds, 2, 1, CotabTraining.XpFor(ds, 2, 3));
        var party = new EclParty();
        party.Members.Add(c);
        var s = new ClientSettings { ToolLevelUp = true, ToolFixStats = true, ToolClassConversion = true };
        int recalcs = 0, classRecalcs = 0;
        PartyToolsContext Context(CotabProgram? hall) => new()
        {
            Party = () => party,
            Settings = s,
            Cotab = true,
            CotabHall = hall,
            Recalculate = _ => recalcs++,
            ClassRecalc = m => { classRecalcs++; CotabPorImport.RecalcClassStats(m.Record, ds, 0); },
        };
        var screen = new PartyToolsScreen(TestFont(), new Host(), Context(ds));
        Assert.Equal(["LEVEL UP", "FIX STATS (THE PARTY)", "BACK"], screen.RowLabels);
        var input = new ActionInput(InputBindings.Defaults());
        Press(screen, input, GameAction.Confirm);             // LEVEL UP → the member list
        Press(screen, input, GameAction.Confirm);             // TESTER
        Assert.Equal(3, c.Record[0x109 + 2]);
        Assert.Equal("TESTER TRAINED 2 TIMES.", screen.Note);
        Assert.Equal(1, recalcs);                              // Curse's recalculation, not PoR's START 0x1758
        Press(screen, input, GameAction.MenuDown);
        Assert.Equal("FIX STATS (THE PARTY)", screen.SelectedLabel);
        Press(screen, input, GameAction.Confirm);
        Assert.Equal(1, classRecalcs);
        // a module alone (no --cotab): no hit dice, class bits nor Constitution table, so no LEVEL UP
        Assert.Equal(["FIX STATS (THE PARTY)", "BACK"], new PartyToolsScreen(TestFont(), new Host(), Context(null)).RowLabels);
    }

    private static TextFont TestFont() => new(new byte[177 * 8]);
}
