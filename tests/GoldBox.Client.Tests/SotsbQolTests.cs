using System.Buffers.Binary;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Qol;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Module.Sotsb;
using GoldBox.Data.Sotsb;

namespace GoldBox.Client.Tests;

/// <summary>
/// The QoL options on a Secret of the Silver Blades game (PLAN step 2 G8, the QoL check s160): the save list reads
/// SotSB's saves (a new game's script 17), the party HUD's next level is SotSB's hall test and its page reads seven
/// class levels, the info panels name SotSB's own effect ids by their routines, the debug monitor watches SotSB's cells.
/// </summary>
public class SotsbQolTests
{
    private static string? Dir()
    {
        var d = Environment.GetEnvironmentVariable("GOLDBOX_SOTSB_DIR");
        return string.IsNullOrWhiteSpace(d) || !Directory.Exists(d) ? null : d;
    }

    public sealed class SotsbDataFactAttribute : FactAttribute
    {
        public SotsbDataFactAttribute()
        {
            if (Dir() is null)
                Skip = "needs GOLDBOX_SOTSB_DIR";
        }
    }

    private static SaveEntry Describe(int script, int map)
    {
        var d = new byte[SotsbSaveGame.Size];
        void Cell(int at, int v) => BinaryPrimitives.WriteUInt16LittleEndian(d.AsSpan(SotsbSaveGame.Off4B00 + 2 * (at - 0x4B00)), (ushort)v);
        Cell(0x4BF2, script);
        Cell(0x4BC5, map);
        int[] clock = [0, 5, 3, 14, 2, 1, 0]; // $4BC6..$4BCC
        for (int i = 0; i < clock.Length; i++)
            Cell(0x4BC6 + i, clock[i]);
        var save = SotsbEngineSave.FromOriginal(d, null, new SaveModuleRef { Id = "sotsb" },
            new SourceRef { Container = "SAVGAMA.DAT" });
        var folder = Path.Combine(Path.GetTempPath(), "goldbox-sotsb-qol-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "a.json");
            PorEngineSave.Write(path, save);
            var book = new SaveBook(new ClientSettings(), folder)
            {
                ModuleArea = id => id == 17 ? new AreaDocument { Id = 17, Name = "Dream" } : null,
            };
            return book.Describe('A', path);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void The_save_list_reads_a_SotSB_save_and_names_a_new_games_area()
    {
        var e = Describe(16, 16);
        Assert.Equal("AREA 16", e.Area);
        Assert.Equal("0.01.02 14:35", e.Time);
        Assert.Equal("DREAM", Describe(0, 0).Area); // $4BF2 = 0: the area loop starts script 17 (was "AREA 0")
    }

    /// <summary>A SotSB record: <paramref name="cls"/> at <paramref name="level"/>, race 0x6B (6 human), Str 16.</summary>
    private static EclCharacter Member(int cls, int level, int xp, byte race = 6)
    {
        var c = new EclCharacter(null, SotsbSaveGame.RecordFileSize, CreatureLayout.Sotsb) { Name = "TESTER" };
        var r = c.Record;
        for (int k = 0x10; k <= 0x1D; k++)
            r[k] = 16;
        r[0x6B] = race;
        r[0x111 + cls] = (byte)level;
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x12C), xp);
        return c;
    }

    [SotsbDataFact]
    public void The_HUD_next_level_is_SotSBs_hall_test()
    {
        var t = new SotsbTraining(SotsbProgram.StartMenuSegment(new SotsbGameDirectory(Dir()!))!);
        NextLevel Next(EclCharacter c) => NextLevel.OfSotsb(c, t);
        // Save B's paladin (Xvfb s160): level 8, 202,750 EP, the level-9 threshold DS:5064 + 3·0xBB + 4·9 = 350,001.
        var paladin = Next(Member(3, 8, 202_750));
        Assert.Equal(350_001, t.ExperienceFor(3, 9));
        Assert.Equal((147_251, 3, 8, (int?)null), (paladin.Needed!.Value, paladin.Class, paladin.Level, paladin.Limit));
        Assert.Equal("NEXT 147251", PartyHud.XpText(Member(3, 8, 202_750), Next));
        Assert.Equal("TRAIN", PartyHud.XpText(Member(3, 8, 9_999_999), Next));

        // A dwarf (3) fighter (2) with Strength 16 stops at 7 (tpov_00ef:4a8e's exact tests): the limit, then nothing.
        Assert.Equal("L4/7", PartyHud.LevelText(Member(2, 4, 0, race: 3), Next));
        Assert.Null(Next(Member(2, 7, 9_999_999, race: 3)).Needed);

        // The page's level line reads seven classes (it threw on SotSB's record before s160).
        var multi = Member(2, 5, 0);
        multi.Record[0x111 + 6] = 6; // and thief 6
        Assert.Equal("5/6", CreatureFacts.LevelsText(multi));
    }

    [Fact]
    public void SotSBs_effect_labels_follow_the_routine_each_id_runs()
    {
        SpellEntry S(int id, int effect, int offensive = 0) => new() { Id = id, Effect = effect, Offensive = offensive };
        var names = Enumerable.Repeat("", 117).ToList();
        names[4] = "Detect Magic";
        names[11] = "Enlarge";
        names[58] = "spell 59";
        names[92] = "Feeblemind";
        names[79] = "Invisibility to Animals";
        var t = EffectLabels.SotsbTable([S(5, 5), S(12, 0x0C), S(59, 0x71), S(93, 0x44, 1), S(80, 0x45, 1)], names);
        Assert.Equal("BLESSED", t[1].Name);                        // PoR's 1
        Assert.Equal("SAVE+1 HIT-1", t[0x0D].Name);                // new (Curse's 0x0D is suffocation)
        Assert.Equal("SHIELD", t[0x11].Name);
        Assert.Equal("CONFUSED", t[0x23].Name);                    // Curse's 0x23
        Assert.Equal(("FEEBLEMINDED", EffectKind.Bad), (t[0x44].Name, t[0x44].Kind));
        Assert.Equal("INVIS. ANIMALS", t[0x45].Name);
        Assert.Equal(("AC -2", EffectKind.Bad), (t[0x47].Name, t[0x47].Kind)); // Faerie Fire's routine (Curse: 0x07)
        Assert.Equal("STUNNED", t[0x6A].Name);                     // Power Word Stun
        Assert.Equal("MAGIC SV +CON", t[0x61].Name);
        Assert.True(EffectLabels.IsResistanceIn(t, 0x5D));         // NO FIRE
        Assert.Equal(("POISONED", EffectKind.Bad), (t[0x37].Name, t[0x37].Kind)); // empty, read so by 0x16 and :1a67
        Assert.Equal("POISON ATTACK", t[0x40].Name);              // :1a67: "is poisoned", then killed
        Assert.Equal("NO POISON/PARA", t[0x63].Name);
        Assert.Equal("DETECT MAGIC", t[5].Name);                   // empty routines: the spell's name
        Assert.Equal("ENLARGE", t[0x0C].Name);
        Assert.Equal("GIANT STRENGTH", t[0x71].Name);              // :38bd, spell 59 (a placeholder name): read s169
        Assert.Equal(("NO EFFECT", EffectKind.Neutral), (t[0x59].Name, t[0x59].Kind)); // :2b94: a dead write (s169)
        Assert.True(EffectLabels.IsResistanceIn(t, 0x5A));         // the giant slug's (MON1SPC block 42)
        Assert.Equal("IMMUNE BLUNT", t[0x5A].Name);                // ITEMS byte 7 bit 7: the blunt weapons (s170)
        // The type-flag bits by the creatures carrying them and the Rule Book (s169): no "TYPE n" left.
        Assert.Equal("SUMMONED HIT-7", t[0x04].Name);              // Dispel Evil's AC 7 vs summoned (0x15D bit 0)
        Assert.Equal("GIANTS HIT -4", t[0x2F].Name);               // the dwarf's dodge (0x15D bit 2)
        Assert.Equal("+LVL VS GIANTS", t[0x69].Name);              // the ranger's (0x15D bit 3)
        Assert.DoesNotContain(t.Values, v => v.Name.Contains("TYPE"));
        Assert.All(t.Values, v => Assert.True(v.Name.Length <= 14, v.Name));
    }

    [Fact]
    public void Spell_sets_and_rest_memorizes_read_SotSBs_record()
    {
        var c = Member(0, 5, 0);
        c.Record[0x131 + 7 * 0 + 1] = 2;                      // cleric level-1 slots (tpov_00e1:0744)
        int at = c.OffsetOf(CreatureField.SpellsMemorised);   // 0x1E, 75 slots
        Assert.Equal(0x1E, at);
        c.Record[at] = 1;
        c.Record[at + 1] = 3 | 0x80;                          // a pending one
        var store = new SpellSetStore();
        Assert.Equal(1, CampCare.Store(store, [c], null!));
        Assert.Equal([1, 3], store.For("TESTER"));
        FightSpells.RemoveSpell(c, 1, keep: true);            // the rest re-memorises (standard): the cast spell stays pending
        Assert.Equal(1 | 0x80, c.Record[at]);
        FightSpells.RemoveSpell(c, 3 | 0x80, keep: false);    // exact byte: the pending one is found and cleared
        Assert.Equal(0, c.Record[at + 1]);
    }

    [Fact]
    public void The_journal_reads_SotSBs_entry_texts()
    {
        // ECL1 block 16 :8CEE: PRINTCLR, the GOSUB's PRINT "AND YOU RECORD IT AS JOURNAL ENTRY", then PRINT " 57."
        var items = JournalLog.Find("YOU FIND A PIECE OF PAPER. YOU GRAB IT AND YOU RECORD IT AS JOURNAL ENTRY 57.").ToList();
        Assert.Equal([(JournalKind.Entry, 57)], items.Select(i => (i.Kind, i.Number)));
    }

    [Fact]
    public void The_debug_monitor_watches_the_profiles_own_cells()
    {
        Assert.Same(EclMonitor.DefaultWatch, EclMonitor.DefaultWatchFor(EclProfiles.Por13));
        Assert.Equal([0xC04B, 0xC04C, 0xC04D, 0xC04E, 0xC04F, 0x7EC9, 0x4BF2, 0x4BC5, 0x4BE6],
            EclMonitor.DefaultWatchFor(EclProfiles.Sotsb13));
    }
}
