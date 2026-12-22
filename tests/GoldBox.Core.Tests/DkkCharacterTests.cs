using GoldBox.Characters;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dkk;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dkk;
using F = GoldBox.Core.Ecl.CreatureField;

namespace GoldBox.Core.Tests;

/// <summary>
/// The character manager's rules check of Death Knights of Krynn characters (<see cref="CokRulesCheck"/> on
/// <see cref="KrynnTables.Dkk"/>, docs/re/dkk-party.md sections 1 to 4): the shipped party, what the program saved, what Create and
/// Train make and a Champions import are legal; a broken field is named.
/// </summary>
public class DkkCharacterTests
{
    private static readonly DkkCharacterCodec Codec = new();

    private static CharacterDocument Shipped(int n) =>
        CharacterImport.Read(PorCharacterFiles.Find(DkkData.Dir!, $"CHRDATA{n}.GAM")!).Single();

    private static string List(IEnumerable<RuleIssue> issues) => string.Join("; ", issues);

    private static string[] Errors(CokRulesCheck check, CharacterDocument c) =>
        [.. check.Check(c).Where(i => i.Severity == "error").Select(i => i.Field).Distinct()];

    private static string[] Warnings(CokRulesCheck check, CharacterDocument c)
    {
        var all = check.Check(c);
        Assert.All(all, i => Assert.Equal("warning", i.Severity));
        return [.. all.Select(i => i.Field)];
    }

    private static CharacterDocument Document(EclCharacter c) =>
        Codec.Decode(new NativeCharacter([.. c.Record], [.. c.Items], [.. c.Effects])) with
        {
            HitPoints = new HitPoints { Max = c.HpMax, Current = c.Hp, Rolled = c.HpRolled },
        };

    [DkkFact]
    public void The_shipped_party_is_legal_from_the_folder()
    {
        var check = CokRulesCheck.DkkFromGame(DkkData.Dir!);
        for (int n = 1; n <= 6; n++)
            Assert.Equal("", List(check.Check(Shipped(n))));
    }

    [DkkFact]
    public void The_shipped_party_is_legal_from_the_imported_module()
    {
        var dir = TestImportCache.Import("dkk-module", DkkData.Dir!, importer: (g, o) => DkkImporter.Import(g, o)).Dir;
        var check = CokRulesCheck.DkkFromModule(GameModule.Open(dir));
        for (int n = 1; n <= 6; n++)
            Assert.Equal("", List(check.Check(Shipped(n))));
    }

    [DkkFact]
    public void What_create_and_train_make_is_legal()
    {
        var dir = DkkData.Open();
        var kit = DkkFight.Kit(dir)!;
        var (recalc, training, ds) = (kit.CokRecalc!, kit.CokTraining!, DkkRecalcRules.SegmentOf(dir)!);
        var templates = dir.ItemTemplates()!.Chunk(17).ToArray();
        var check = CokRulesCheck.DkkFromGame(DkkData.Dir!);
        var rng = new Random(233);
        var wrong = new List<string>();
        int made = 0;
        CokCharacterCreation Make(int race, int gender, int cls)
        {
            var make = new CokCharacterCreation(ds, rng.Next, recalc, training)
            {
                ItemTemplate = id => id >= 1 && id <= templates.Length ? templates[id - 1] : null,
            };
            make.PickRace(race);
            make.PickGender(gender);
            make.PickClass(cls);
            return make;
        }
        void Look(CokCharacterCreation make, string what)
        {
            var issues = check.Check(Document(make.Character));
            if (issues.Count > 0)
                wrong.Add($"{what}: race {make.Record[0x20]} gender {make.Record[0x55]} class {make.Record[0x21]} "
                    + $"deity {make.Record[0x23]} alignment {make.Record[0x56]}: {List(issues)}");
        }
        for (int race = 0; race < CokCharacterCreation.RaceCount; race++)
            for (int gender = 0; gender < 2; gender++)
                foreach (int cls in CokCharacterCreation.ClassesFor(ds, race, KrynnTables.Dkk))
                    foreach (int deity in Make(race, gender, cls) is { AsksDeity: true } asks ? asks.DeityChoices() : [0])
                    {
                        var list = Make(race, gender, cls);
                        if (deity > 0)
                            list.PickDeity(deity);
                        foreach (int alignment in list.AlignmentChoices())
                        {
                            var make = Make(race, gender, cls);
                            if (deity > 0)
                                make.PickDeity(deity);
                            make.PickAlignment(alignment);
                            make.Roll();
                            make.SetName("MADE");
                            make.Keep();
                            make.Save();
                            made++;
                            Look(make, "created");

                            // up to the top of its rows and its race's limits
                            var c = make.Character;
                            KrynnRecord r = c.Record;
                            r.Xp = 4_000_000;
                            while (training.Begin(c, 0xFF, creating: false) is { Trains: true } plan)
                            {
                                training.LevelUp(c, plan.Trained, creating: false, (sides, count) => count * sides);
                                r.Xp = 4_000_000;
                            }
                            recalc.Stat(c);
                            Look(make, "trained");
                        }
                    }
        Assert.True(made > 500, $"{made} characters");
        Assert.True(wrong.Count == 0, $"{wrong.Count}:\n" + string.Join("\n", wrong.Take(40)));
    }

    /// <summary>Champions' own characters, made and trained to the top there, through the import: legal, what Champions' rules allow and
    /// Death Knights' do not a warning that says so.</summary>
    [BothGamesFact]
    public void Champions_at_their_highest_levels_come_over_legal()
    {
        var cok = new GoldBox.Data.Games.CokGameDirectory(CokData.Dir!);
        var kit = GoldBox.Data.Cok.CokFight.Kit(cok)!;
        var (recalc, training, ds) = (kit.CokRecalc!, kit.CokTraining!, GoldBox.Data.Cok.CokProgram.Open(cok)!.Program.Ds.ToArray());
        var own = CokRulesCheck.FromGame(CokData.Dir!);
        var check = CokRulesCheck.DkkFromGame(DkkData.Dir!);
        var import = DkkCharacterFiles.RecalculationsOf(DkkFight.Kit(DkkData.Open()));
        var rng = new Random(234);
        var wrong = new List<string>();
        var over = new HashSet<string>();
        for (int race = 0; race < CokCharacterCreation.RaceCount; race++)
            for (int gender = 0; gender < 2; gender++)
                foreach (int cls in CokCharacterCreation.ClassesFor(ds, race))
                    for (int n = 0; n < 6; n++)
                    {
                        var make = new CokCharacterCreation(ds, rng.Next, recalc, training);
                        make.PickRace(race);
                        make.PickGender(gender);
                        make.PickClass(cls);
                        if (make.AsksDeity)
                            make.PickDeity(make.DeityChoices()[rng.Next(make.DeityChoices().Count)]);
                        make.PickAlignment(make.AlignmentChoices()[rng.Next(make.AlignmentChoices().Count)]);
                        make.Roll();
                        make.Keep();
                        make.Save();
                        var c = make.Character;
                        KrynnRecord r = c.Record;
                        r.Xp = 9_000_000;
                        while (training.Begin(c, 0xFF, creating: false) is { Trains: true } plan)
                        {
                            training.LevelUp(c, plan.Trained, creating: false, (sides, count) => count * sides);
                            r.Xp = 9_000_000;
                        }
                        recalc.Stat(c);
                        var native = new NativeCharacter([.. c.Record], [.. c.Items], [.. c.Effects]);
                        var before = own.Check(new CokCharacterCodec().Decode(native));
                        var doc = Codec.Decode(DkkCharacterFiles.FromCok(native, import));
                        wrong.AddRange(before.Select(i => $"Champions, race {race} class {cls}: {i}"));
                        foreach (var i in check.Check(doc))
                            if (i.Severity == "warning" && i.Message.Contains("only a character from Champions", StringComparison.Ordinal))
                                over.Add($"{race} {i.Field}");
                            else
                                wrong.Add($"race {race} class {cls}: {i}");
                    }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong.Take(40)));
        Assert.Contains("3 classes.thief", over);       // a mountain dwarf stops at level 8 here, at 9 in Champions
    }

    /// <summary>The check's constants for a Champions character are the two programs' tables.</summary>
    [BothGamesFact]
    public void What_only_champions_allows_is_what_its_tables_say()
    {
        var (cok, dkk) = (GoldBox.Data.Cok.CokProgram.Open(new GoldBox.Data.Games.CokGameDirectory(CokData.Dir!))!.Program.Ds.ToArray(),
            DkkRecalcRules.SegmentOf(DkkData.Open())!);
        var (c, d) = (KrynnTables.Cok, KrynnTables.Dkk);
        for (int cls = 0; cls < CokRulesCheck.ChampionsNoMinimum.Length; cls++)
            if (cls is not (1 or 3))        // druid and paladin: no Champions character is one
                for (int k = 0; k < 6; k++)
                {
                    int was = cok[c.ClassMinimums + 6 * cls + k], now = dkk[d.ClassMinimums + 6 * cls + k];
                    bool free = (CokRulesCheck.ChampionsNoMinimum[cls] >> k & 1) != 0;
                    Assert.Equal((cls, k, free ? 0 : now, free), (cls, k, was, was < now));
                }
        for (int race = 0; race < CokCharacterCreation.RaceCount; race++)
        {
            for (int k = 0; k < 16; k++)
                Assert.Equal((race, k, race == 1 && k == 8 ? CokRulesCheck.ChampionsWisdom : dkk[d.AbilityLimits + 16 * race + k]),
                    (race, k, cok[c.AbilityLimits + 16 * race + k]));
            Assert.Subset(CokCharacterCreation.ClassesFor(dkk, race, d).ToHashSet(), CokCharacterCreation.ClassesFor(cok, race).ToHashSet());
        }
        var own = CokRulesCheck.FromGame(CokData.Dir!);
        Assert.Equal(CokRulesCheck.ChampionsThief, own.MaxLevel(9));

        // alignments (the deities' part is one routine for both) and Champions' top levels fit here, but for the mountain dwarf thief
        for (int cls = 0; cls < 17; cls++)
            Assert.Equal(0, cok[c.AlignmentsByClass + cls] & ~dkk[d.AlignmentsByClass + cls]);
        int[] top = [own.MaxLevel(0), 0, own.MaxLevel(2), 0, own.MaxLevel(6), own.MaxLevel(7), own.MaxLevel(9), own.MaxLevel(3)];
        for (int race = 0; race < CokCharacterCreation.RaceCount; race++)
            foreach (int slot in CokCharacterCreation.ClassesFor(cok, race).Where(x => x < 8))
            {
                // a Champions kender has Strength 16 at most, so stops at 5 as a fighter or ranger there too (CokTraining.AtRaceLimit)
                int most = race == 5 && (slot is 2 or 4) ? 5 : top[slot];
                Assert.Equal((race, slot, (race, slot) == (3, 6)), (race, slot, most > dkk[d.RaceLimits!.Value + 8 * race + slot]));
            }
        Assert.Equal(16, cok[c.AbilityLimits + 16 * 5 + 2]);
    }

    [DkkFact]
    public void The_rules_check_names_what_the_game_would_not_make()
    {
        var check = CokRulesCheck.DkkFromGame(DkkData.Dir!);
        var party = Enumerable.Range(1, 6).Select(Shipped).ToList();
        CharacterDocument knight = party[0], paladin = party[1], ranger = party[2], mage = party[3], kender = party[4];
        string[] Named(CharacterDocument c) => Errors(check, c);
        CharacterDocument Permanent(CharacterDocument c, Func<Abilities, Abilities> change) =>
            c with { Abilities = change(c.Abilities) with { Original = change(c.Abilities.Original!) } };

        Assert.Equal(["race"], Named(knight with { Race = "monster" }));
        Assert.Contains("gender", Named(knight with { Gender = "code-3" }));
        Assert.Contains("classes", Named(knight with { Race = "kender" }));
        Assert.Contains("alignment", Named(paladin with { Alignment = "neutral-good" }));
        Assert.Contains("alignment", Named(ranger with { Alignment = "true-neutral" }));
        Assert.Equal(["krynn.order"], Named(knight with { Krynn = null }));
        Assert.Equal(["krynn.order"], Named(paladin with { Krynn = new KrynnInfo { Order = "crown" } }));
        Assert.Equal(["krynn.deity"], Named(kender with { Krynn = null }));
        Assert.Equal(["krynn.robe"], Named(mage with { Krynn = mage.Krynn! with { Robe = "red" } }));
        Assert.Equal(["krynn.robe"], Named(kender with { Krynn = kender.Krynn! with { Robe = "white" } }));

        // levels: the row ends at 14, a race may stop before it
        CharacterDocument At(CharacterDocument c, int cls, int level) =>
            c with { Classes = [.. c.Classes.Select((x, i) => i == cls ? x with { Level = level } : x)], Experience = 9_000_000 };
        Assert.Equal(["classes.knight"], Named(At(knight, 0, 15)));
        Assert.Empty(Named(At(knight, 0, 14)));
        Assert.Empty(Named(At(kender, 0, 12)));
        Assert.Equal(["classes.cleric"], Named(At(kender, 0, 13)));
        Assert.Empty(Named(At(kender, 1, 18)));
        Assert.Equal(["classes.thief"], Named(At(kender, 1, 19)));
        Assert.Contains("classes.paladin", Named(At(paladin, 0, 0)));

        Assert.Equal(["abilities.cha"], Named(Permanent(paladin, a => a with { Cha = 16 })));
        Assert.Equal(["abilities.str"], Named(Permanent(kender, a => a with { Str = 17 })));
        Assert.Equal(["abilities.strExc"], Named(Permanent(mage, a => a with { StrExc = 76 })));
        Assert.Equal(["abilities.strExc"], Named(Permanent(kender, a => a with { StrExc = 1 })));
        Assert.Equal(["hitPoints.current"], Named(knight with { HitPoints = knight.HitPoints with { Current = 200 } }));
        Assert.Empty(Named(mage with { Spells = mage.Spells! with { Known = [.. mage.Spells.Known.Union([0x72])] } }));
        Assert.Contains("spells", Named(mage with { Spells = mage.Spells! with { Known = [0x73] } }));
        Assert.Contains("items.0", Named(knight with { Items = [knight.Items[0] with { Type = 128 }] }));
        var record = kender.Native!.Record.ToArray();
        DkkRecord.SetCaster(record, false);
        Assert.Equal(["spells"], Named(Codec.Decode(new NativeCharacter(record, [], []))));
        Assert.Empty(Named(Codec.Decode(new NativeCharacter(record, [], [])) with { Npc = new NpcInfo { Morale = 50 } }));  // a monster's record
        Assert.Equal(["game"], Named(new PorCharacterCodec().Decode(new NativeCharacter(PorCharacterCodec.Template(), [], []))));
        Assert.Contains("transfer it to dkk-dos", check.Check(new CokCharacterCodec().Decode(new NativeCharacter(CokCharacterCodec.Template(), [], [])))
            .Single().Message);
    }

    [DkkFact]
    public void What_the_game_itself_can_leave_is_a_warning()
    {
        var check = CokRulesCheck.DkkFromGame(DkkData.Dir!);
        CharacterDocument knight = Shipped(1), mage = Shipped(4), kender = Shipped(5);
        Assert.Equal(["classes.knight"], Warnings(check, knight with { Experience = 1000 }));
        Assert.Equal(["edited"], Warnings(check, knight with { Edited = true }));
        Assert.Contains("derived", Warnings(check, knight with { Saves = [1, 1, 1, 1, 1] }));

        // the petition page raises a knight it called unqualified (docs/re/original-bugs.md)
        var rose = knight with
        {
            Krynn = new KrynnInfo { Order = "rose" }, Experience = 9_000_000,
            Abilities = knight.Abilities with { Con = 14, Original = knight.Abilities.Original! with { Con = 14 } },
        };
        Assert.Contains("abilities.con", Warnings(check, rose));

        // a level drain down to 0 in one class of three (tpov_0068:14c7): the mage keeps the robe, the fighter 18/75
        var kit = DkkFight.Kit(DkkData.Open())!;
        foreach (var (slot, name) in new[] { (5, "magic-user"), (2, "fighter"), (0, "cleric") })
        {
            var c = DkkSaved(mage);
            KrynnRecord r = c.Record;
            (r[F.LevelsOld + slot], r[F.Levels + slot]) = (r[F.Levels + slot], 0);
            for (int load = 0; load < 2; load++) // the statistics come before the class values: a second load settles them
                DkkCokImport.Recalculations(kit.CokRecalc!)(c);
            Assert.Equal(["classes." + name], Warnings(check, Document(c)));
        }

        // a thief with spells (the editor can give them): the game makes no .WIZ for one
        Assert.Contains("spells", Warnings(check, kender with
        {
            Classes = [new ClassLevel { Class = "thief", Level = 8 }], Krynn = null, Experience = 210_003,
            Native = kender.Native! with { Record = ThiefOnly(kender.Native.Record) },
        }));
    }

    private static EclCharacter DkkSaved(CharacterDocument doc)
    {
        var n = Codec.Encode(doc);
        var c = new EclCharacter([.. n.Record], DkkRecord.Size, CreatureLayout.Dkk);
        c.Items.AddRange(n.Items);
        c.Effects.AddRange(n.Effects);
        return c;
    }

    private static byte[] ThiefOnly(IEnumerable<byte> record)
    {
        byte[] b = [.. record];
        KrynnRecord r = b;
        (r[F.Class], r[F.Levels], r[F.Deity]) = (6, 0, 0);
        return b;
    }

    [DkkFact]
    public void The_tool_checks_a_death_knights_character()
    {
        var lib = Path.Combine(CharacterManagerTests.TempDir(), "lib");
        (int Code, string Out, string Err) Run(params string[] a)
        {
            var (o, e) = (new StringWriter(), new StringWriter());
            return (new CharacterCli(o, e).Run(["--library", lib, .. a]), o.ToString(), e.ToString());
        }
        Assert.Equal(0, Run("import", DkkData.Dir!).Code);
        var knight = new CharacterLibrary(lib).List().First(c => c.Krynn?.Order == "crown");
        var module = TestImportCache.Import("dkk-module", DkkData.Dir!, importer: (g, o) => DkkImporter.Import(g, o)).Dir;
        foreach (var (kind, dir) in new[] { ("--game", DkkData.Dir!), ("--module", module) })
        {
            var check = Run("check", knight.Id, kind, dir);
            Assert.Equal((0, true), (check.Code, check.Out.Contains("legal under dkk rules", StringComparison.Ordinal)));
        }
        Assert.Equal(0, Run("edit", knight.Id, "str=3", "--apply").Code);
        Assert.Equal(3, Run("check", knight.Id, "--game", DkkData.Dir!).Code);
        Assert.Contains("takes --game DIR or --module DIR", Run("check", knight.Id, "--folder", DkkData.Dir!).Err);
    }

    /// <summary>What v1.10 itself saved under DOSBox-X: the party in play (the fixtures' four saves) and Champions' party imported.</summary>
    [ProgramSavesTheory]
    [InlineData("save_gate")]
    [InlineData("save_outpost")]
    [InlineData("save_vault")]
    [InlineData("save_overland")]
    [InlineData("import/dkk")]
    [InlineData("import/dkk-roster")]
    public void What_the_program_saved_is_legal(string folder)
    {
        var check = CokRulesCheck.DkkFromGame(DkkData.Dir!);
        var party = CharacterImport.Read(Directory.EnumerateFiles(Saves(folder)!, "*.PTY").Single());
        Assert.NotEmpty(party);
        Assert.Equal("", string.Join("\n", party.Select(c => (c.Name, Issues: List(check.Check(c)))).Where(x => x.Issues != "")));
    }

    private static string? Saves(string folder)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (Path.Combine(d.FullName, "tests", "fixtures-private", "dkk", "dosbox-v1.10", folder) is var p && Directory.Exists(p))
                return p;
        return null;
    }

    private sealed class ProgramSavesTheoryAttribute : TheoryAttribute
    {
        public ProgramSavesTheoryAttribute()
        {
            if (!DkkData.Present || Saves("import") is null)
                Skip = DkkData.SkipReason + " and tests/fixtures-private/dkk/dosbox-v1.10";
        }
    }

    private sealed class BothGamesFactAttribute : FactAttribute
    {
        public BothGamesFactAttribute()
        {
            if (!DkkData.Present || !CokData.Present)
                Skip = DkkData.SkipReason + " and the Champions of Krynn files (" + CokData.EnvVar + ")";
        }
    }
}
