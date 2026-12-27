using GoldBox.Characters;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por;
using GoldBox.Data.Por.Dosbox;
using F = GoldBox.Core.Ecl.CreatureField;

namespace GoldBox.Core.Tests;

/// <summary>PALADINS AND RANGERS in Pool of Radiance (ours, <see cref="PorKnights"/>): Create, the hall, the fight's rules and the way to Curse.</summary>
public class PorKnightsTests
{
    private const int Human = 7, HalfElf = 4;

    private static PorProgramData Play => PorData.Open().Program()!.Play;

    private static EclCharacter Make(int race, int cls, int seed = 5)
    {
        var cc = new CharacterCreation(Play.CreationTables()!, new TurboPascalRandom((uint)seed).Next);
        cc.PickRace(race);
        cc.PickGender(0);
        cc.PickClass(cls);
        cc.PickAlignment(cc.AlignmentChoices()[0]);
        cc.Roll(PorFight.Kit(PorData.Open())!.Items);
        return cc.Character;
    }

    private static T With<T>(bool on, Func<T> run)
    {
        PorKnights.OfferWhen(() => on);
        try { return run(); }
        finally { PorKnights.OfferWhen(null); }
    }

    private static EclCharacter Knight(int cls, int level, int alignment = 0)
    {
        var c = new EclCharacter();
        c[F.Class] = (byte)cls;
        c[F.Levels + cls] = (byte)level;
        c[F.Alignment] = (byte)alignment;
        c[F.Race] = Human;
        return c;
    }

    [PorFact]
    public void Create_offers_them_only_with_the_option()
    {
        IReadOnlyList<int> Offer(int race)
        {
            var cc = new CharacterCreation(Play.CreationTables()!, _ => 0);
            cc.PickRace(race);
            return cc.ClassChoices();
        }
        var t = Play.CreationTables()!;
        foreach (int race in CharacterCreation.RaceCodes)
        {
            var own = CharacterCreation.ClassesFor(t, race);
            Assert.DoesNotContain(3, own);
            Assert.DoesNotContain(4, own);
            Assert.Equal(own, With(false, () => Offer(race)));
            Assert.Equal([.. own, .. PorKnights.ClassesOf(race)], With(true, () => Offer(race)));
        }
    }

    [PorTheory]
    [InlineData(Human, 3)]
    [InlineData(Human, 4)]
    [InlineData(HalfElf, 4)]
    public void A_new_one_meets_the_rules(int race, int cls)
    {
        for (int seed = 1; seed < 40; seed++)
        {
            var c = Make(race, cls, seed);
            Assert.InRange(c.Word(F.Age), 15, 60);
            Assert.InRange(c.HpMax, 1, 30);
            Assert.True(c[F.Alignment] is 0 or 3 or 6);
            Assert.Equal(cls == 3, c.HasEffect(PorKnights.PaladinEffect));
            Assert.Equal(c[F.Abilities] == 18, c[F.StrengthExceptional] > 0);
            var check = new PorRulesCheck(PorData.Open().Program()!);
            var doc = new PorCharacterCodec().Decode(new NativeCharacter(c.Record, [], [.. c.Effects]));
            Assert.Empty(With(true, () => check.Check(doc)).Where(i => i.Severity == "error"));
            Assert.EndsWith(PorKnights.AllowsIt, Assert.Single(With(false, () => check.Check(doc)), i => i.Severity == "error").Message);
        }
        Assert.Contains(Enumerable.Range(1, 200), s => Make(race, cls, s)[F.StrengthExceptional] > 0);
    }

    [PorTheory]
    [InlineData(3, 175001)]
    [InlineData(4, 150001)]
    public void They_train_to_level_8_without_the_option(int cls, int last)
    {
        var t = PorTrainingTables.From(Play)!;
        var c = Make(Human, cls);
        c[F.Experience + 2] = 0x20; // over two million
        var rng = new TurboPascalRandom(3);
        for (int level = 2; level <= 8; level++)
        {
            var offer = TrainingHall.Check(c, 0x08, cheat: true, t);
            Assert.NotEqual(0, offer.Train);
            int before = c.HpMax;
            TrainingHall.Train(c, offer.Train, cheat: true, t, rng.Next, _ => throw new InvalidOperationException("no spells"));
            Assert.Equal(level, c[F.Levels + cls]);
            Assert.InRange(c.HpMax - before, 1, 10 + 4); // one die a level
        }
        Assert.Equal(last, t.Threshold(cls, 8));
        Assert.Equal(0, TrainingHall.Scan(c, false, t).Ok);
        Assert.Equal(3, c[F.BaseAttacks]);
        Assert.Equal(Fighter8Thac0(), c[F.Thac0Base]);

        byte Fighter8Thac0()
        {
            var f = Knight(2, 8);
            LevelStats.Apply(f, t.Levels);
            Assert.Equal(cls == 3 ? f[F.Saves] - 2 : f[F.Saves], c[F.Saves]);
            return f[F.Thac0Base];
        }
    }

    /// <summary>In the hall itself: the class bits of the program's table (the fighters' hall and, for both, the clerics'), the 1000 gold and the experience.</summary>
    [PorTheory]
    [InlineData(3, 2751)]
    [InlineData(4, 2251)]
    public void The_hall_trains_them(int cls, int second)
    {
        var t = PorTrainingTables.From(Play)!;
        var c = Make(Human, cls);
        c.SetWord(F.Money + 2 * 3, 1000); // gold
        void Xp(int n) => BitConverter.GetBytes(n).CopyTo(c.Record, c.OffsetOf(F.Experience));
        Xp(second - 1);
        Assert.Equal(TrainingRefusal.NotEnoughExperience, TrainingHall.Check(c, 0x08, cheat: false, t).Refusal);
        Xp(second);
        Assert.Equal(TrainingRefusal.WrongClass, TrainingHall.Check(c, 0x01, cheat: false, t).Refusal);
        Assert.Equal(TrainingRefusal.None, TrainingHall.Check(c, 0x02, cheat: false, t).Refusal);
        var offer = TrainingHall.Check(c, 0x08, cheat: false, t);
        Assert.Equal(TrainingRefusal.None, offer.Refusal);
        TrainingHall.Train(c, offer.Train, cheat: false, t, new TurboPascalRandom(3).Next, _ => throw new InvalidOperationException("no spells"));
        Assert.Equal(2, c[F.Levels + cls]);
        Assert.Equal(0, c.Word(F.Money + 2 * 3));
    }

    [PorFact]
    public void The_programs_own_tables_stay_as_they_are()
    {
        var raw = PorData.Open().Program()!;
        Assert.True(PorTrainingTables.From(raw)!.Threshold(3, 2) <= 0);
        Assert.False(raw.LevelTables()!.Knights);
        // and what play reads differs for these two classes only
        var a = PorTrainingTables.From(raw)!;
        var b = PorTrainingTables.From(raw.Play)!;
        foreach (int cls in new[] { 0, 1, 2, 5, 6, 7 })
            for (int l = 1; l < 10; l++)
                Assert.Equal(a.Threshold(cls, l), b.Threshold(cls, l));
        Assert.Same(raw.Play, raw.Play.Play);
    }

    [Fact]
    public void Turning_giants_and_sweeps_follow_the_level()
    {
        Assert.Equal([0, 0, 1, 6], new[] { 1, 2, 3, 8 }.Select(l => Math.Max(0, (int)PorKnights.TurnLevel(Knight(3, l)))));
        Assert.Equal(4, PorKnights.TurnLevel(Knight(0, 4)));
        var foe = new EclCharacter();
        foreach (var (type, more) in new[] { (0, 0), (1, 5), (2, 5), (4, 0), (10, 5) })
        {
            foe[F.CreatureType] = (byte)type;
            Assert.Equal(more, PorKnights.GiantDamage(Knight(4, 5), foe));
            Assert.Equal(0, PorKnights.GiantDamage(Knight(2, 5), foe));
        }
        Assert.Equal(0, PorKnights.GiantDamage(Knight(4, 5), null));
        Assert.Equal(6, PartyTools.SweepBudget(Knight(3, 6)));
    }

    /// <summary>The damage trigger of the effect engine adds the ranger's level against a giant, once, and nothing against others.</summary>
    [Theory]
    [InlineData(4, 1, 12)]
    [InlineData(4, 0, 7)]
    [InlineData(2, 1, 7)]
    public void A_ranger_hits_giants_harder(int cls, int type, int damage)
    {
        var me = Knight(cls, 5);
        var foe = new EclCharacter();
        foe[F.CreatureType] = (byte)type;
        var state = new FightState();
        state.Record(me).Other = foe;
        state.PendingDamage = 7;
        var fx = new EffectHandlers(_ => 0) { List = () => [me, foe] };
        fx.Trigger(FightRules.TriggerDamageAttacker, me, state);
        Assert.Equal(damage, state.PendingDamage);
    }

    [Fact]
    public void View_offers_the_paladins_hands_and_cures()
    {
        var p = Knight(3, 6);
        Assert.Equal([ViewEntry.Heal, ViewEntry.Cure, ViewEntry.Exit], FightItemScreens.ViewEntries(p, 0));
        Assert.Equal([ViewEntry.Exit], FightItemScreens.ViewEntries(p, FightItemScreens.InFight));
        Assert.Equal([ViewEntry.Exit], FightItemScreens.ViewEntries(Knight(4, 6), 0));
        Assert.Equal(CotabAbilityResult.Healed, CotabPaladin.Heal(p, p, (_, n) => n == 12));
        Assert.False(PorKnights.HealShown(p, 0));
        Assert.Equal(2, PorKnights.CuresLeft(p));
        CotabPaladin.Cure(p, p, _ => true, (_, _) => { });
        Assert.Equal(1, PorKnights.CuresLeft(p));
        CotabPaladin.Cure(p, p, _ => true, (_, _) => { });
        Assert.False(PorKnights.CureShown(p, 0));
        Assert.All(p.Effects, e => Assert.Equal(0, e[4])); // the ids are past PoR's handler table: no removal call
        p.Effects.Clear();
        p[FightRules.Status] = 4;
        Assert.Equal([ViewEntry.Exit], FightItemScreens.ViewEntries(p, 0));
    }

    /// <summary>A paladin made by the old class change gets the lasting effect as the party loads, once.</summary>
    [PorFact]
    public void Loading_gives_the_effect()
    {
        var party = new EclParty();
        party.Members.AddRange([Knight(3, 2), Knight(4, 2)]);
        PorParty.RefreshOnLoad(party, PorData.Open().Program()!.LevelTables());
        Assert.Empty(party.Members[0].Effects);
        for (int k = 0; k < 2; k++)
            PorParty.RefreshOnLoad(party, Play.LevelTables());
        Assert.Equal(PorKnights.PaladinEffect, Assert.Single(party.Members[0].Effects)[0]);
        Assert.Empty(party.Members[1].Effects);
    }

    /// <summary>What <see cref="PorKnights.Extend"/> fills in is what Curse's program has.</summary>
    [CotabFact]
    public void The_filled_tables_are_Curses()
    {
        if (!PorData.Present)
            return;
        var curse = CotabProgram.Open(CotabData.Dir!);
        var play = PorTrainingTables.From(Play)!;
        int Saves(int level, int s) => curse.At(CotabProgram.Saves + 3 * 0x3C + level * 5 + s);
        int Xp(int cls, int level) => BitConverter.ToInt32([.. Enumerable.Range(0, 4).Select(b => curse.At(0x4293 + cls * 0x63 + level * 4 + b))]);
        var off = new List<string>();
        foreach (int cls in new[] { 3, 4 })
            for (int level = 2; level <= PorKnights.TopLevel; level++)
                if (play.Threshold(cls, level) != Xp(cls, level))
                    off.Add($"xp {cls} {level}: {play.Threshold(cls, level)} vs {Xp(cls, level)}");
        for (int level = 1; level <= PorKnights.TopLevel; level++)
        {
            var c = Knight(3, level);
            LevelStats.Apply(c, play.Levels);
            for (int s = 0; s < 5; s++)
                if (c[F.Saves + s] != Saves(level, s))
                    off.Add($"save {level} {s}: {c[F.Saves + s]} vs {Saves(level, s)}");
        }
        var good = Play.CreationTables()!;
        var cc = new CharacterCreation(good, _ => 0);
        cc.PickRace(Human);
        cc.PickGender(0);
        cc.PickClass(4);
        Assert.Equal(Enumerable.Range(1, curse.At(CotabProgram.AlignmentsByClass + 4 * 10)).Select(k => (int)curse.At(CotabProgram.AlignmentsByClass + 4 * 10 + k)),
            cc.AlignmentChoices().Select(a => (int)a));
        // Curse's table strays from the printed rules (the fighter's less 2) in three cells: a paladin's petrification at 5 and 6, poison at 8
        Assert.Equal(["save 5 1: 10 vs 9", "save 6 1: 10 vs 9", "save 8 0: 8 vs 9"], off);
    }

    /// <summary>A DOS export leaves the marks of HEAL and CURE out and keeps the rest, a file's tail too.</summary>
    [Fact]
    public void The_dos_game_gets_no_marks()
    {
        byte[] E(byte id) => [id, 1, 0, 0xFF, 0, 0, 0, 0, 0];
        Assert.Equal([.. E(8), .. E(0x22), 0xAA], PorKnights.ForDos([.. E(8), .. E(0x8C), .. E(0x22), .. E(0x8D), .. E(0x8D), 0xAA]));
        Assert.Empty(PorKnights.ForDos(E(0x8C)));
        var n = new NativeCharacter(new byte[EclCharacter.RecordSize], [], [E(0x8C)]);
        var target = CharacterExport.Targets.Single(t => t.Format == PorCharacterCodec.FormatId);
        Assert.Single(target.Files(n, "ANNA", target.Kinds[0])); // the record alone, no empty file
    }

    [Fact]
    public void Company_rules_are_Curses()
    {
        EclCharacter good = Knight(2, 1), evil = Knight(2, 1, 5), paladin = Knight(3, 1), ranger = Knight(4, 1);
        Assert.Null(PorKnights.Refuses([], paladin));
        Assert.Null(PorKnights.Refuses([good, ranger, ranger], paladin));
        Assert.Equal(AddRefusal.SecondOfKind, PorKnights.Refuses([good, evil], paladin));
        Assert.Equal(AddRefusal.Conflict, PorKnights.Refuses([paladin], evil));
        Assert.Equal(AddRefusal.TooMany, PorKnights.Refuses([ranger, ranger, ranger], ranger));
        Assert.Null(PorKnights.Refuses([ranger, ranger, ranger], evil));
    }

    [CotabFact]
    public void Curse_takes_them_with_their_powers()
    {
        var prog = CotabProgram.Open(CotabData.Dir!);
        NativeCharacter Move(int cls)
        {
            var c = Make(Human, cls);
            return CotabPorImport.Convert(new NativeCharacter(c.Record, [], [.. c.Effects]), prog);
        }
        var p = Move(3);
        Assert.Equal(1, p.Record[0x191]);
        Assert.Single(p.Effects, e => e[0] == 8);
        var r = Move(4);
        Assert.Single(r.Effects, e => e[0] == 0x86);
        Assert.Empty(Move(2).Effects);
        var check = new CotabRulesCheck(prog);
        foreach (var n in new[] { p, r })
            Assert.DoesNotContain(check.Check(new CotabCharacterCodec().Decode(n)), i => i.Severity == "error" && i.Field == "classes");
    }
}
