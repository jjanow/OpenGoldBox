using System.Buffers.Binary;
using GoldBox.Characters;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Module.Por;

namespace GoldBox.Client.Tests;

/// <summary>
/// The QoL options on a Curse of the Azure Bonds game (PLAN step 1 G8, the QoL check s140): the save list reads Curse's
/// saves, the party HUD's next level is Curse's hall test, and the info panels name only what Curse's program is known
/// to mean by an effect id.
/// </summary>
public class CotabQolTests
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

    [Fact]
    public void The_save_list_reads_a_Curse_save_area_and_clock()
    {
        var d = new byte[CotabSaveGame.Size];
        void Cell(int at, int v) => BinaryPrimitives.WriteUInt16LittleEndian(d.AsSpan(1 + 2 * (at - 0x4B00)), (ushort)v);
        Cell(0x4BF2, 1);                 // the current block: area 1
        Cell(0x4BC5, 1);                 // the map
        int[] clock = [0, 5, 3, 14, 2, 1, 0]; // $4BC6..$4BCC: –, minutes, ten minutes, hours, days, months, years
        for (int i = 0; i < clock.Length; i++)
            Cell(0x4BC6 + i, clock[i]);
        var save = CotabEngineSave.FromOriginal(d, null, new SaveModuleRef { Id = "cotab" },
            source: new SourceRef { Container = "SAVGAMA.DAT" });
        var folder = Path.Combine(Path.GetTempPath(), "goldbox-cotab-qol-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "a.json");
            PorEngineSave.Write(path, save);
            var book = new SaveBook(new ClientSettings(), folder)
            {
                ModuleArea = id => id == 1 ? new AreaDocument { Id = 1, Name = "Tilverton" } : null,
            };
            var e = book.Describe('A', path);
            Assert.Equal("TILVERTON", e.Area);
            Assert.Equal("0.01.02 14:35", e.Time);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>A human (or <paramref name="race"/>) of <paramref name="cls"/> at <paramref name="level"/>, abilities 16.</summary>
    private static EclCharacter Member(int cls, int level, long xp, byte race = 7)
    {
        var c = new EclCharacter(null, 0x1A6, CreatureLayout.Cotab) { Name = "TESTER" };
        var r = c.Record;
        for (int k = 0x10; k <= 0x1D; k++)
            r[k] = 16;
        r[0x74] = race;
        r[0x109 + cls] = (byte)level;
        uint x = (uint)xp;
        r[0x127] = (byte)x; r[0x128] = (byte)(x >> 8); r[0x129] = (byte)(x >> 16); r[0x12A] = (byte)(x >> 24);
        return c;
    }

    [CotabDataFact]
    public void The_HUD_next_level_is_Curses_hall_test()
    {
        var ds = CotabProgram.Open(Dir()!);
        var paladin = NextLevel.OfCotab(Member(3, 5, 25000), ds);
        Assert.Equal((int)(CotabTraining.XpFor(ds, 3, 6) - 25000), paladin.Needed!.Value);
        Assert.Equal((3, 5, (int?)null), (paladin.Class, paladin.Level, paladin.Limit));
        Assert.Equal("NEXT 20001", PartyHud.XpText(Member(3, 5, 25000), c => NextLevel.OfCotab(c, ds)));

        // A dwarf fighter with Strength 16 stops at 7 (tpov_00a7:4d07's limits): the limit shown, then nothing to rise.
        var dwarf = NextLevel.OfCotab(Member(2, 4, 0, race: 1), ds);
        Assert.Equal(7, dwarf.Limit);
        Assert.Equal("L4/7", PartyHud.LevelText(Member(2, 4, 0, race: 1), c => NextLevel.OfCotab(c, ds)));
        Assert.Null(NextLevel.OfCotab(Member(2, 7, 9_999_999, race: 1), ds).Needed);
        Assert.Equal("TRAIN", PartyHud.XpText(Member(3, 5, 9_999_999), c => NextLevel.OfCotab(c, ds)));
    }

    [Fact]
    public void Curses_effect_labels_follow_the_routine_each_id_runs()
    {
        SpellEntry S(int id, int effect, int offensive = 0) => new() { Id = id, Effect = effect, Offensive = offensive };
        var names = Enumerable.Repeat("", 100).ToList();
        names[0] = "Bless";
        names[69] = "Sticks to Snakes";
        names[81] = "Confusion";
        names[87] = "Minor Globe Of Invulnerability";
        names[92] = "Feeblemind";
        names[40] = "Made Up Spell";
        var t = EffectLabels.CotabTable([S(1, 1), S(70, 3, 1), S(82, 35, 1), S(88, 63), S(93, 68, 1), S(41, 0x10, 1)], names);
        Assert.Equal("BLESSED", t[1].Name);                       // PoR's routine, PoR's label
        Assert.Equal(("STICKS>SNAKES", EffectKind.Bad), (t[3].Name, t[3].Kind)); // a new routine: PoR's 3 is not Curse's
        Assert.Equal(("CONFUSED", EffectKind.Bad), (t[35].Name, t[35].Kind));
        Assert.Equal(("MINOR GLOBE", EffectKind.Good), (t[63].Name, t[63].Kind));
        Assert.True(EffectLabels.IsResistanceIn(t, 63));
        Assert.Equal("FEEBLEMINDED", t[68].Name);                 // PoR: a paralysing hit
        Assert.Equal("INVIS. ANIMALS", t[69].Name);               // PoR's 68 routine
        Assert.Equal("FIRE SHIELD", t[0x32].Name);                // PoR: rot
        Assert.Equal("MAGIC SV +CON", t[97].Name);                // the racial ids keep PoR's numbers
        Assert.Equal("ENGULFS", t[57].Name);                      // the engulf special
        Assert.Equal("HOLDING", t[0x90].Name);                    // PoR's 74 routine
        Assert.Equal(("MADE UP SPELL", EffectKind.Bad), (t[0x10].Name, t[0x10].Kind)); // empty routine: the spell's name
        Assert.All(t.Values, v => Assert.True(v.Name.Length <= 14, v.Name));
    }
}
