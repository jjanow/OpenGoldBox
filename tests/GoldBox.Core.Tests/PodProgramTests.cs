using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>PoD DOS v1.10's program tables, texts and sound data (docs/re/pod-program-tables.md, sound.md section 11).</summary>
public class PodProgramTests
{
    private static PodProgram Program() => PodProgram.Open(PodData.Dir!) ?? throw new InvalidOperationException("no GAME.EXE");

    [PodFact]
    public void The_tables_are_found_through_their_readers()
    {
        var p = Program();
        Assert.Equal(PodProgram.DataSegmentImage, p.Program.DataSegment);
        var o = p.Offsets;
        Assert.Equal(0x651A, o.Spells);
        Assert.Equal(0x53CD, o.SpellNames);
        Assert.Equal(126, o.SpellCount);
        Assert.Equal(0x333F, o.ItemWords);
        Assert.Equal(125, o.ItemWordCount);
        Assert.Equal(0x71AE, o.Experience);
        Assert.Equal(0x12D, o.ExperienceStride);
        Assert.Equal(0x6EDB, o.ExperienceIncrements);
        Assert.Equal(0x6F57, o.ClassesByRace);
        Assert.Equal(0x08E8, o.AiSteps);
        var l = o.LevelTables!;
        Assert.Equal((0x6D18, 0x79FA, 0x6DDB, 0x6E73, 0x6E76), (l.Thac0, l.Saves, l.ThiefBase, l.ThiefRace, l.ThiefDex));
        Assert.Equal([(0, 0x71D4), (3, 0x755B), (4, 0x7688), (5, 0x77B5)], l.SlotTables);
    }

    [PodFact]
    public void The_decoded_tables_hold_the_programs_values()
    {
        var set = PodProgramImport.Decode(Program());
        Assert.Equal(7, set.Present().Count()); // + the combat map (PoD tpov_0065, PodFightKitTests), the turn-undead table (s185)
        // the AI's step patterns: SotSB's bytes (row 1: 8, 7, 6, 1, 2)
        Assert.Equal([8, 7, 6, 1, 2], set.AiSteps!.Rows[0].Attempts);
        // spell 1 (Bless): cleric, level 1; spell 126: magic-user level 9
        Assert.Equal((0, 1), (set.Spells!.Spells[0].CastClass, set.Spells.Spells[0].Level));
        Assert.Equal((2, 9), (set.Spells.Spells[125].CastClass, set.Spells.Spells[125].Level));
        // experience: fighter level 2 = 2,001, magic-user level 11 = 375,001; past 11: + 250,000 / 375,000 per level
        var xp = set.Experience!;
        Assert.Equal(2001, xp.Classes[2].Levels[0]);
        Assert.Equal(375001, xp.Classes[5].Levels[^1]);
        Assert.Equal([225000, 750000, 250000, 350000, 325000, 375000, 220000], xp.Increments!.PerLevel);
        Assert.Equal(-1, xp.Classes[1].Levels[0]); // the druid's row: no levels
        var ls = set.LevelStats!;
        Assert.Equal(22, ls.Thac0.Classes[2].Levels.Length);
        Assert.Equal(39, ls.Thac0.Classes[2].Levels[0]);
        Assert.Equal(56, ls.Thac0.Classes[2].Levels[21]);
        // thief level 1: the AD&D base (30 / 25 / 20 / 15 / 10 / 10 / 85 / 0)
        var t1 = ls.ThiefBase.Levels[0].Skills;
        Assert.Equal((30, 25, 20, 15, 10, 10, 85, 0), (t1.PickPockets, t1.OpenLocks, t1.FindTraps, t1.MoveSilently,
            t1.HideInShadows, t1.HearNoise, t1.ClimbWalls, t1.ReadLanguages));
        // race 0 is the elf (PoD's codes): pick pockets +5, open locks -5
        Assert.Equal(0, ls.ThiefRace.Races[0].Race);
        Assert.Equal((5, -5), (ls.ThiefRace.Races[0].Skills.PickPockets, ls.ThiefRace.Races[0].Skills.OpenLocks));
        // slot tables: cleric level 1 = one 1st-level spell, magic-user level 29 = 7,7,7,7,6,6,6,6,6
        var cleric = ls.SlotGains!.Single(g => g.Class == 0);
        Assert.Equal([1, 0, 0, 0, 0, 0, 0, 0, 0], cleric.Levels[0].Gains);
        Assert.Equal([7, 7, 7, 7, 6, 6, 6, 6, 6], ls.SlotGains!.Single(g => g.Class == 5).Levels[^1].Gains);
        // race / class list: the elf's 7 classes, the human's 6 (cleric, fighter, magic-user, thief, paladin, ranger)
        var races = set.Creation!.ClassesByRace.Races;
        Assert.Equal(6, races.Count);
        Assert.Equal([2, 5, 6, 13, 14, 15, 16], races[0].Classes);
        Assert.Equal([0, 2, 5, 6, 3, 4], races[5].Classes);
        foreach (var (path, doc) in set.Present())
        {
            var ds = Program().Program.Ds.ToArray();
            Assert.True(PorRulesTables.Encode(doc).All(kv => ds[kv.Key] == kv.Value), path);
            Assert.Equal("GAME.EXE", ((dynamic)doc).Source.Container);
        }
    }

    [PodFact]
    public void The_text_catalogue_reads_its_keys()
    {
        var p = Program();
        var texts = p.Texts();
        int keys = PodTextCatalog.Overlay.Count + PodTextCatalog.Image.Count;
        Assert.Equal(keys + p.ItemWords().Count, texts.Count);
        Assert.True(PodTextCatalog.PairedWithSotsb >= 329, $"{PodTextCatalog.PairedWithSotsb} keys paired");
        Assert.Equal("Elf", texts["PartyMsg.Race0"]);
        Assert.Equal("Human", texts["PartyMsg.Race5"]);
        Assert.Equal("Platinum", texts["PartyMsg.Coin0"]);
        Assert.Equal("Create New Character", texts["PartyMsg.MenuEntry0"]);
        Assert.Equal("Battle Axe", texts["Item.Word1"]);
        Assert.Equal("not here", texts["PodExplore.AreaNotHere"]); // PoD tpov_0068:0214's Area refusal
        // the temple tpov_004c's lines (s211 lane E): DS strings and the unit's own CS strings
        Assert.Equal("is not blind.", texts["PodTemple.NotBlind"]);
        Assert.Equal("has no lost levels.", texts["PodTemple.NotDrained"]);
        Assert.Equal("cannot be raised.", texts["PodTemple.CannotBeRaised"]);
        Assert.Equal("is beyond our help", texts["PodTemple.Gone"]);
        Assert.Equal("is not dead.", texts["PodTemple.NotDead"]);
        Assert.Equal("is not cursed.", texts["PodTemple.NotCursed"]);
        Assert.Equal("is not stoned.", texts["PodTemple.NotStone"]);
        Assert.Equal("is not Diseased", texts["PodTemple.NotDiseased"]);
        Assert.Equal("is cured", texts["PodTemple.Cured"]);
        Assert.Equal("is not poisoned.", texts["PodTemple.NotPoisoned"]);
        Assert.Equal("cast cure anyway? ", texts["PodTemple.CastAnyway"]);
        Assert.Equal("Helm", texts["Fight.PodAltXWord"]); // tpov_00a1 CS:3D65, Alt-X's word (s211)
        Assert.Equal("Bless", p.SpellNames()![0]);
        Assert.Equal("Monster Summoning", p.SpellNames()![125]);
    }

    [PodFact]
    public void Import_writes_text_rules_and_sound()
    {
        var dir = GoldBox.Core.Tests.Support.TestTemp.Track(Path.Combine(Path.GetTempPath(), "goldbox-tests", "podprog-" + Guid.NewGuid().ToString("N")[..8]));
        try
        {
            var r = PodProgramImport.Import(PodData.Dir!, dir);
            Assert.DoesNotContain(r.Notes, n => n.Contains("rebuild", StringComparison.Ordinal));
            Assert.Equal(7, r.RulesTables); // + rules/combatMap.json (PoD tpov_0065), rules/turnUndead.json (tpov_00a1:11ef)
            foreach (var rel in new[] { TextDocument.RelativePath, SpellsDocument.RelativePath, ExperienceDocument.RelativePath,
                         LevelStatsDocument.RelativePath, CreationDocument.RelativePath, CombatMapDocument.RelativePath, TurnUndeadDocument.RelativePath,
                         PodSoundDocument.RelativePath })
                Assert.True(File.Exists(Path.Combine(dir, rel)), rel);
            var sound = ModuleJson.Read<PodSoundDocument>(Path.Combine(dir, PodSoundDocument.RelativePath));
            Assert.Equal(8, sound.Songs.Count);
            Assert.Equal("com", sound.Driver!.Format);
            // every block comes back byte for byte
            foreach (var (name, files) in new[] { ("MUSIC.DAX", sound.Songs.Append(sound.Driver)), ("ZOUNDS.DAX", sound.Effects) })
            {
                var dax = GoldBox.Data.Dax.DaxFile.Open(Directory.EnumerateFiles(PodData.Dir!)
                    .First(f => Path.GetFileName(f).Equals(name, StringComparison.OrdinalIgnoreCase)));
                Assert.Equal(dax.Entries.Count, files.Count());
                foreach (var f in files)
                    Assert.Equal(dax.Block(f.Block), PodSound.Restore(f, File.ReadAllBytes(Path.Combine(dir, f.File))));
            }
            Assert.Equal(11, sound.Effects.Count);
            Assert.Equal(10, sound.Effects.Count(e => e.Format == "8svx"));
            // P1.SMS is MUSIC.DAX block 1 byte for byte
            var p1 = Directory.EnumerateFiles(PodData.Dir!).First(f => Path.GetFileName(f).Equals("P1.SMS", StringComparison.OrdinalIgnoreCase));
            Assert.Equal(File.ReadAllBytes(p1), File.ReadAllBytes(Path.Combine(dir, "audio/dos/music/song1.glbr")));
            var en = ModuleJson.Read<TextDocument>(Path.Combine(dir, TextDocument.RelativePath));
            Assert.Equal(126, en.SpellNames!.Count);
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, true);
        }
    }
}
