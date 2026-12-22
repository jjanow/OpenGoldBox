using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>DKoK fights on the game's own kit with hit points above 255 (the record's byte is full, the value is kept
/// beside it), the kender's yell and Alt-X from the fight menu.</summary>
public sealed class DkkFightHpTests
{
    /// <summary>A whole fight above 255 hit points: every blow takes its damage and no more, whoever stands has hit points
    /// left, and one side is out at the end.</summary>
    [DkkTheory]
    [InlineData(26, 4, 11u)]
    [InlineData(67, 3, 12u)]
    public void A_whole_fight_above_255_hit_points(int monster, int count, uint seed)
    {
        var f = new DkkFightFixture(seed, 2, (monster, count));
        var all = f.Party.Concat(f.Monsters).ToList();
        foreach (var c in f.Party)
            (c.HpMax, c.Hp) = (900, 900);
        foreach (var c in f.Monsters)
            (c.HpMax, c.Hp) = (300, 300);
        var before = all.ToDictionary(c => c, c => c.Hp);
        int hits = 0, above = 0, crossed = 0;
        var wrong = new List<string>();
        f.Starting = fight =>
        {
            fight.State.AttackMessage = Blow;
        };
        f.Host.FightBuilder = state => f.Kit.Create(f.Memory, state, n =>
        {
            foreach (var x in all) // a cure since the last draw; every blow draws before it lands
                before[x] = x.Hp;
            return f.Rng.Next(n);
        }, f.Area);
        void Blow(AttackMessage m)
        {
            var c = m.Defender;
            if (m.Hit)
            {
                int was = before[c], want = m.Manner == 3 ? 0 : Math.Max(0, was - m.Damage); // 3 = a helpless one is killed
                hits++;
                above += was > 255 && c.Hp > 255 ? 1 : 0;
                crossed += was > 255 && c.Hp <= 255 ? 1 : 0;
                if (c.Hp != want)
                    wrong.Add($"{c.Name}: {was} - {m.Damage} = {c.Hp}, manner {m.Manner} by {m.Attacker.Name}");
            }
        }
        f.Host.Combat();
        Assert.True(wrong.Count == 0, string.Join("\n", wrong.Take(10)));
        Assert.True(above > 5 && crossed >= count, $"{hits} hits, {above} above 255, {crossed} crossed it");
        Assert.All(all.Where(c => c[FightRules.InPlay] != 0), c => Assert.True(c.Hp > 0));
        // 26: past the byte's hit points, so past round 100; 67: still fighting at round 241, where the program stops it
        Assert.Contains(0, f.Fought!.State.TeamCount.Take(2).Select(v => (int)v));
    }

    /// <summary>The enemies' percentage (<c>tpov_0089:2a6f</c>) above the byte and above the word of 20 x the sum.</summary>
    [DkkFact]
    public void The_enemies_percentage_counts_hit_points_above_255()
    {
        var f = new DkkFightFixture(5, 2, (26, 4));
        var fight = f.Create();
        foreach (var c in f.Monsters)
            (c.HpMax, c.Hp) = (1000, 1000);
        FightRules.UpdateHostileHpPercent(fight.List, fight.State);
        Assert.Equal(100, fight.State.HostileHpPercent);
        f.Monsters[0].Hp = 0;
        f.Monsters[0][FightRules.InPlay] = 0;
        f.Monsters[1].Hp = 500;
        FightRules.UpdateHostileHpPercent(fight.List, fight.State);
        Assert.Equal(60, fight.State.HostileHpPercent); // 20 x 2500 / 4000 = 12, x 5
    }

    /// <summary>A helpless creature goes down at one blow whatever its hit points (effect 0x34, <c>tpov_0089:148f</c>'s 5 above them).</summary>
    [DkkFact]
    public void A_helpless_creature_above_255_hit_points_goes_down_at_one_blow()
    {
        var f = new DkkFightFixture(5, 2, (26, 1));
        var fight = f.Create();
        var victim = f.Monsters[0];
        (victim.HpMax, victim.Hp) = (700, 700);
        victim.Effects.Add([0x34, 0, 0, 0xFF, 0, 0, 0, 0, 0]);
        var by = f.Party[0];
        fight.State.Current = by;
        by[FightRules.AttacksLeft + 1] = 1;
        fight.Record(by)[CombatRecord.AttackPhase] = 1;
        fight.Attack(by, victim, false, null);
        Assert.Equal(0, victim[FightRules.InPlay]);
        Assert.Equal(0, victim[FightRules.InPlay]);
        Assert.Equal(0, victim.Hp);
    }

    /// <summary>The menu offers a kender Yell once a fight; taking it gives the enemies that fail their save effect 0x5B
    /// (<c>tpov_00c5:0000</c>) and ends the kender's turn.</summary>
    [DkkFact]
    public void A_kender_yells_from_the_menu_once()
    {
        var f = new DkkFightFixture(3, 2, (26, 6));
        EncounterHostStart(f, out var fight, out var chooser);
        var kender = f.Party[0];
        kender[CreatureField.Race] = Fight.CokKenderRace;
        foreach (var m in f.Monsters)
            m[CombatRules.Int] = 10;
        fight.State.Current = kender;
        fight.Controller.Act(fight, kender, false);
        Assert.Same(kender, fight.CokYeller);
        int taunted = f.Monsters.Count(m => m.HasEffect(Fight.CokYellEffect));
        Assert.InRange(taunted, 1, 6);
        Assert.DoesNotContain(f.Party, p => p.HasEffect(Fight.CokYellEffect));
        Assert.Equal(0, fight.Record(kender).InitiativeValue);
        Assert.Equal([true], chooser.Offered);
        fight.Controller.Act(fight, kender, false);
        Assert.Equal([true, false], chooser.Offered);
    }

    /// <summary>The idle limit (DS:C472, a byte): fifteen rounds without an attack, also across round 255.</summary>
    [Theory]
    [InlineData(20, 34, false)]
    [InlineData(20, 35, true)]
    [InlineData(240, 254, false)]
    [InlineData(240, 255, true)]
    [InlineData(241, 242, false)]
    [InlineData(250, 255, false)]
    public void The_idle_limit_does_not_wrap(int attacked, int round, bool over)
    {
        var state = new FightState { RoundCounter = (byte)round, RoundLimit = (byte)(attacked + Fight.CotabIdleRounds) };
        Assert.Equal(over, state.IdleRoundsOver);
    }

    /// <summary>Alt-X (<c>tpov_0089:3efb</c>, Champions' instruction for instruction): the word ParamStr(2) must equal is in
    /// the program's texts; every enemy is dead and off the map, every creature's actions end.</summary>
    [DkkTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Alt_x_works_with_the_program_word_only(bool given)
    {
        string word = GoldBox.Data.Dkk.DkkProgram.Open(DkkData.Open())!.Texts()[GoldBox.Data.Cotab.CotabTextCatalog.DebugWordKey];
        Assert.Equal("Helm", word); // DS:3B47
        var f = new DkkFightFixture(3, 2, (26, 3));
        f.Kit.AltXEnabled = () => CotabTitle.IsDebugWord(CotabTitle.ParamStr(given ? "X Helm" : "X helm", 2), word);
        EncounterHostStart(f, out var fight, out var chooser);
        chooser.AltX = true;
        fight.State.Current = f.Party[0];
        var menu = new FightMenu(fight, f.Party[0], chooser) { CheatEnabled = ((MenuController)fight.Controller).CheatEnabled };
        Assert.Equal(given, menu.Perform(FightCommand.GodsIntervene));
        Assert.All(f.Monsters, m => Assert.Equal(given ? (6, 0) : (0, 1), (m[FightRules.Status], m[FightRules.InPlay])));
        Assert.All(f.Party, m => Assert.Equal(1, m[FightRules.InPlay]));
        if (given)
            Assert.All(fight.List, m => Assert.Equal(0, fight.Record(m).InitiativeValue));
    }

    private static void EncounterHostStart(DkkFightFixture f, out Fight fight, out Yeller chooser)
    {
        var c = chooser = new Yeller();
        f.Host.FightBuilder = state => f.Kit.Create(f.Memory, state, f.Rng.Next, f.Area, c);
        fight = f.Create();
    }

    private sealed class Yeller : IFightMenuChooser
    {
        public readonly List<bool> Offered = [];
        public bool AltX;
        public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries)
        {
            if (AltX)
                return FightCommand.GodsIntervene;
            Offered.Add(entries.Contains(FightCommand.Yell));
            return Offered[^1] ? FightCommand.Yell : FightCommand.End;
        }
        public void Notice(FightNotice notice, EclCharacter? who) { }
        public AimKey ChooseAim(FightMenu menu, AimView view) => throw new InvalidOperationException();
        public ManualInput ChooseManual(FightMenu menu, ManualView view) => throw new InvalidOperationException();
        public bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally) => throw new InvalidOperationException();
        public MoveInput ChooseMove(FightMenu menu, int movementLeft) => throw new InvalidOperationException();
        public bool ConfirmFlee(FightMenu menu) => throw new InvalidOperationException();
        public int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable) => throw new InvalidOperationException();
    }
}
