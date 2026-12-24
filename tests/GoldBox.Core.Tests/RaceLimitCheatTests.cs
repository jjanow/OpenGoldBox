using System.Text.Json;
using GoldBox.Characters;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por;
using GoldBox.Data.Por.Dosbox;
using F = GoldBox.Core.Ecl.CreatureField;

namespace GoldBox.Core.Tests;

/// <summary>
/// IGNORE RACE LIMITS (ours, <see cref="RaceLimitCheat"/>) in the six games. Off: Create's lists are the program's and a race's
/// limits stop training. On: every race is offered what any race is, each such character can be made and has an age, and
/// every race trains exactly as far as a human.
/// </summary>
public class RaceLimitCheatTests
{
    private const int EnoughXp = 100_000_000;

    /// <summary>One character being made: the steps the shell's Create runs.</summary>
    private sealed record Making(Action<int> Race, Func<IReadOnlyList<int>> Classes, Action<int> Class, Func<byte[]> Finish);

    /// <summary>A game: its races, its human, its own class list by race, Create, the record's age, and whether a class at a level
    /// may rise by the hall's own check.</summary>
    private sealed record Game(IReadOnlyList<int> Races, int Human, Func<int, IReadOnlyList<int>> Own, Func<Making> Make,
        Func<byte[], int> Age, Func<byte[], int> ClassOf, Func<int, int, int, byte, bool> Rises, IRulesCheck Rules, ICharacterCodec Codec, int Slots = 7)
    {
        /// <summary>The errors of the character manager's rules check on a made record.</summary>
        public List<RuleIssue> Errors(byte[] record) =>
            [.. Rules.Check(Codec.Decode(new NativeCharacter(record, [], []))).Where(i => i.Severity == "error")];
    }

    private static int Word(byte[] r, int at) => r[at] | r[at + 1] << 8;

    private static void Check(Game g)
    {
        bool on = false;
        RaceLimitCheat.IgnoreWhen(() => on);
        try
        {
            // off: the program's lists
            foreach (int race in g.Races)
            {
                var m = g.Make();
                m.Race(race);
                Assert.Equal(g.Own(race), m.Classes());
            }
            // off: some race is stopped where a human is not
            var stops = Levels(g).Where(x => g.Rises(g.Human, x.Slot, x.Level, x.Ability) && !g.Rises(x.Race, x.Slot, x.Level, x.Ability)).ToList();
            Assert.NotEmpty(stops);
            var human = Levels(g).Where(x => x.Race == g.Human).ToDictionary(x => x, x => g.Rises(x.Race, x.Slot, x.Level, x.Ability));

            on = true;
            var all = g.Races.SelectMany(g.Own).Distinct().Order().ToList();
            foreach (int race in g.Races)
            {
                var m = g.Make();
                m.Race(race);
                var offered = m.Classes();
                // a human stays with one class: two are how the later games mark one who changed class
                Assert.Equal(race == g.Human ? all.Where(c => c < 8) : all, offered.Order());
                Assert.Equal(g.Own(race), offered.Take(g.Own(race).Count)); // the race's own stay first, in their order
                foreach (int cls in offered)
                {
                    var make = g.Make();
                    make.Race(race);
                    make.Class(cls);
                    var r = make.Finish();
                    Assert.True(g.ClassOf(r) == cls, $"race {race} class {cls}: {g.ClassOf(r)}");
                    Assert.True(g.Age(r) >= 15, $"race {race} class {cls}: age {g.Age(r)}");
                    // the rules check: silent with the option on; off, it names the option on what the race is not offered
                    var errors = g.Errors(r);
                    Assert.True(errors.Count == 0, $"race {race} class {cls}: {string.Join("; ", errors)}");
                    on = false;
                    var named = g.Errors(r).Where(i => i.Field == "classes").ToList();
                    on = true;
                    if (g.Own(race).Contains(cls))
                        Assert.Empty(named);
                    else
                        Assert.EndsWith(RaceLimitCheat.AllowsIt, Assert.Single(named).Message);
                }
            }
            foreach (var x in Levels(g))
                Assert.True(human[x with { Race = g.Human }] == g.Rises(x.Race, x.Slot, x.Level, x.Ability), $"{x}");

            on = false; // read at every use
            Assert.All(stops, x => Assert.False(g.Rises(x.Race, x.Slot, x.Level, x.Ability)));
        }
        finally
        {
            RaceLimitCheat.IgnoreWhen(null);
        }
    }

    private static IEnumerable<(int Race, int Slot, int Level, byte Ability)> Levels(Game g) =>
        from race in g.Races
        from slot in Enumerable.Range(0, g.Slots)
        from level in Enumerable.Range(1, 40)
        from ability in new byte[] { 16, 17, 18 }
        select (race, slot, level, ability);

    private static void Set32(byte[] r, int at, int v) => BitConverter.GetBytes(v).CopyTo(r, at);

    private static JsonElement Fixture(params string[] path) =>
        JsonDocument.Parse(File.ReadAllBytes(Path.Combine([Path.GetDirectoryName(CotabData.Fixtures!)!, .. path]))).RootElement;

    [PorFact]
    public void Pool_of_Radiance()
    {
        var content = PorData.Open();
        var t = content.Program()!.CreationTables()!;
        var items = PorFight.Kit(content)!.Items;
        var hall = PorTrainingTables.From(content.Program())!;
        Check(new Game(CharacterCreation.RaceCodes, 7, race => CharacterCreation.ClassesFor(t, race), () =>
        {
            var cc = new CharacterCreation(t, new TurboPascalRandom(5).Next);
            return new(race => { cc.PickRace(race); cc.PickGender(0); }, cc.ClassChoices, cc.PickClass, () =>
            {
                cc.PickAlignment(cc.AlignmentChoices()[0]);
                cc.Roll(items);
                return cc.Character.Record;
            });
        }, r => new EclCharacter(r, r.Length).Word(F.Age), r => new EclCharacter(r, r.Length)[F.Class], (race, slot, level, ability) =>
        {
            var c = new EclCharacter(new byte[285], 285);
            c[F.Race] = (byte)race;
            c[F.Levels + slot] = (byte)level;
            c[0x10] = ability;
            return level <= 9 && TrainingHall.Scan(c, false, hall, EnoughXp).Ok != 0; // DS:409B holds levels to 10
        }, new PorRulesCheck(content.Program()!), new PorCharacterCodec()));
    }

    [CotabFact]
    public void Curse()
    {
        var ds = CotabProgram.Open(CotabData.Dir!);
        Check(new Game(CotabCharacterCreation.RaceCodes, 7, race => CotabCharacterCreation.ClassesFor(ds, race), () =>
        {
            var cc = new CotabCharacterCreation(ds, new TurboPascalRandom(5).Next);
            return new(race => { cc.PickRace(race); cc.PickGender(0); }, cc.ClassChoices, cc.PickClass, () =>
            {
                cc.PickAlignment(cc.AlignmentChoices()[0]);
                cc.Roll();
                return cc.Record;
            });
        }, r => Word(r, 0x76), r => r[0x75], (race, slot, level, ability) =>
        {
            var r = new byte[0x1A6];
            r[0x74] = (byte)race;
            r[0x109 + slot] = (byte)level;
            r[0x11] = r[0x15] = ability;
            Set32(r, 0x127, EnoughXp);
            return level <= 12 && CotabTraining.Trainable(r, ds) != 0
                && CotabTraining.Check(r, ds, 0xFF, free: true) is { Refusal: CotabTraining.Refusal.None, Mask: not 0 };
        }, new CotabRulesCheck(ds), new CotabCharacterCodec()));
    }

    [CotabFact]
    public void Silver_Blades()
    {
        var ds = Convert.FromHexString(Fixture("sotsb", "program-v1.30", "create.json").GetProperty("ds").GetString()!);
        var recalc = new SotsbRecalc(ds);
        var training = new SotsbTraining(ds);
        Check(new Game(SotsbCharacterCreation.RaceCodes, 6, race => SotsbCharacterCreation.ClassesFor(ds, race), () =>
        {
            var rng = new TurboPascalRandom(5);
            var cc = new SotsbCharacterCreation(ds, n => rng.Next((ushort)n), recalc);
            return new(race => { cc.PickRace(race); cc.PickGender(0); }, cc.ClassChoices, cc.PickClass, () =>
            {
                cc.PickAlignment(cc.AlignmentChoices()[0]);
                cc.Roll();
                return cc.Record;
            });
        }, r => Word(r, 0x6E), r => r[0x6C], (race, slot, level, ability) =>
        {
            var c = new EclCharacter(new byte[CreatureLayout.Sotsb.RecordSize], CreatureLayout.Sotsb.RecordSize, CreatureLayout.Sotsb);
            var r = c.Record;
            r[0x6B] = (byte)race;
            r[0x111 + slot] = (byte)level;
            r[0x11] = r[0x13] = ability;
            Set32(r, 0x12C, EnoughXp);
            return level <= 17 && training.Check(c, 0xFF, free: false, creating: true).Mask != 0;
        }, new SotsbRulesCheck(ds, recalc), new SotsbCharacterCodec()));
    }

    [CotabFact]
    public void Pools_of_Darkness()
    {
        var ds = Convert.FromHexString(Fixture("pod", "program-v1.10", "create.json").GetProperty("ds").GetString()!);
        var recalc = new PodRecalc(ds);
        var training = new PodTraining(ds);
        IReadOnlyList<int> Own(int race) => [.. ds.Skip(PodCharacterCreation.ClassesByRace + 14 * race + 1).Take(ds[PodCharacterCreation.ClassesByRace + 14 * race]).Select(b => (int)b)];
        Check(new Game([.. Enumerable.Range(0, PodCharacterCreation.RaceCount)], 5, Own, () =>
        {
            var rng = new TurboPascalRandom(5);
            var cc = new PodCharacterCreation(ds, n => rng.Next((ushort)n), new PodCreationRecalcs(recalc), training);
            return new(race => { cc.PickRace(race); cc.PickGender(0); }, cc.ClassChoices, cc.PickClass, () =>
            {
                cc.PickAlignment(cc.AlignmentChoices()[0]);
                cc.Roll();
                return cc.Record;
            });
        }, r => Word(r, 0xB0), r => r[0xAE], (race, slot, level, ability) =>
        {
            var c = new EclCharacter(new byte[CreatureLayout.Pod.RecordSize], CreatureLayout.Pod.RecordSize, CreatureLayout.Pod);
            var r = c.Record;
            r[0xAD] = (byte)race;
            r[0x151 + slot] = (byte)level;
            r[0x11] = r[0x13] = ability;
            Set32(r, 0x172, EnoughXp);
            bool rises = training.Check(c, creating: true).Mask != 0;
            if (slot != 1 && (RaceLimitCheat.Ignored || race == 5)) // no druids in the game: its limit is 0
                Assert.Equal(rises, training.CanTrain(r)); // the page's flag says the same
            return rises;
        }, new PodRulesCheck(ds), new PodCharacterCodec()));
    }

    [CokFact]
    public void Champions()
    {
        var cok = new GoldBox.Data.Games.CokGameDirectory(CokData.Dir!);
        var kit = GoldBox.Data.Cok.CokFight.Kit(cok)!;
        Krynn(GoldBox.Data.Cok.CokProgram.Open(cok)!.Program.Ds.ToArray(), kit.CokRecalc!, kit.CokTraining!, KrynnTables.Cok, CreatureLayout.Cok);
    }

    [DkkFact]
    public void Death_Knights()
    {
        var dir = DkkData.Open();
        var kit = GoldBox.Data.Dkk.DkkFight.Kit(dir)!;
        Krynn(GoldBox.Data.Dkk.DkkRecalcRules.SegmentOf(dir)!, kit.CokRecalc!, kit.CokTraining!, KrynnTables.Dkk, CreatureLayout.Dkk);
    }

    private static void Krynn(byte[] ds, CokRecalc recalc, CokTraining training, KrynnTables tables, CreatureLayout layout)
    {
        static KrynnRecord Of(byte[] r) => r;
        Check(new Game([.. Enumerable.Range(0, CokCharacterCreation.RaceCount)], 6, race => CokCharacterCreation.ClassesFor(ds, race, tables), () =>
        {
            var cc = new CokCharacterCreation(ds, new Random(5).Next, recalc, training);
            return new(race => { cc.PickRace(race); cc.PickGender(0); }, cc.ClassChoices, cc.PickClass, () =>
            {
                if (cc.AsksDeity)
                    cc.PickDeity(cc.DeityChoices()[0]);
                cc.PickAlignment(cc.AlignmentChoices()[0]);
                cc.Roll();
                return cc.Record;
            });
        }, r => Of(r).Word(F.Age), r => Of(r)[F.Class], (race, slot, level, ability) =>
        {
            var c = new EclCharacter(new byte[layout.RecordSize], layout.RecordSize, layout);
            KrynnRecord r = c.Record;
            r[F.Race] = (byte)race;
            r[F.Levels + slot] = (byte)level;
            r[F.AbilitiesPermanent] = ability;
            r[F.KnightOrder] = r[F.Robe] = r[F.Deity] = 1;
            r.Xp = EnoughXp;
            return level < CokTraining.TopLevel && training.NextNeed(r, slot, level) is not null && training.Begin(c, 0xFF, creating: true).Trained != 0;
        }, new CokRulesCheck(ds, recalc, training), layout == CreatureLayout.Dkk ? new DkkCharacterCodec() : new CokCharacterCodec(), Slots: 8));
    }
}
