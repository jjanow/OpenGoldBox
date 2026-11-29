using GoldBox.Characters;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// The GBC party tools and item cheats (<see cref="PartyTools"/>, docs/party-tools.md): the plain record edits on
/// synthetic records, and with the player's PoR v1.3 program the tools that call the engine's ported routines (the
/// hall's level-up, the level stats, Restoration, the rest's heal) on save A's party.
/// </summary>
public class PartyToolsTests
{
    private static byte[] Item(byte type, byte count = 0, sbyte plus = 0, bool readied = false, byte hidden = 0)
    {
        var it = new byte[63];
        it[0x2E] = type;
        it[0x39] = count;
        it[0x32] = (byte)plus;
        it[0x34] = (byte)(readied ? 1 : 0);
        it[0x35] = hidden;
        return it;
    }

    [Fact]
    public void Converted_paladins_and_rangers_sweep_by_their_level_only_with_the_option()
    {
        var c = new EclCharacter();
        c[0x2F] = 3;          // paladin
        c[0x96 + 3] = 5;
        c[0x6B] = 1;          // what the recalculation gives with fighter level 0
        var old = PartyTools.ConvertedSweeps;
        try
        {
            PartyTools.ConvertedSweeps = () => false;
            Assert.Equal(1, PartyTools.SweepBudget(c));
            PartyTools.ConvertedSweeps = () => true;
            Assert.Equal(5, PartyTools.SweepBudget(c));
            c[0x2F] = 4; c[0x96 + 4] = 6; c[0x96 + 3] = 0;   // ranger
            Assert.Equal(6, PartyTools.SweepBudget(c));
            c[0x10E] = 1;                                       // the other side: PoR's budget
            Assert.Equal(1, PartyTools.SweepBudget(c));
            c[0x10E] = 0; c[0x96 + 2] = 2;                      // has a fighter level: PoR's budget
            Assert.Equal(1, PartyTools.SweepBudget(c));
            c[0x96 + 2] = 0; c[0x2F] = 2;                       // a fighter: PoR's budget
            Assert.Equal(1, PartyTools.SweepBudget(c));
            Assert.Equal(1, c[0x6B]);                           // the record is never changed
        }
        finally
        {
            PartyTools.ConvertedSweeps = old;
        }
    }

    [Fact]
    public void Identify_tops_up_ammunition_and_turns_quick_off()
    {
        var c = new EclCharacter();
        c.Items.AddRange([Item(0x49, 3), Item(0x1C, 10, plus: 2), Item(9, 50), Item(9, 0), Item(5, 1, hidden: 6)]);
        Assert.Equal(1, PartyTools.IdentifyAll(c));
        Assert.All(c.Items, it => Assert.Equal(0, it[0x35]));
        Assert.Equal(1, PartyTools.TopUpAmmo(c, 50, 0));           // arrows: +2 bolts too magic, darts full, 0-count kept
        Assert.Equal(50, c.Items[0][0x39]);
        Assert.Equal(10, c.Items[1][0x39]);
        Assert.Equal(0, c.Items[3][0x39]);
        Assert.Equal(1, PartyTools.TopUpAmmo(c, 50, 2));
        Assert.Equal(0, PartyTools.TopUpAmmo(c, 20, 3));           // never lowers

        var pc = new EclCharacter();
        var npc = new EclCharacter();
        var animated = new EclCharacter();
        pc[0x10F] = npc[0x10F] = animated[0x10F] = 1;
        npc[0x84] = 0x81;
        animated[0x10C] = 1;
        Assert.Equal(1, PartyTools.QuickOff([pc, npc, animated]));
        Assert.Equal(0, pc[0x10F]);
        Assert.Equal(1, npc[0x10F]);
        Assert.Equal(1, animated[0x10F]);
    }

    [Fact]
    public void Inventory_copy_sorting_and_the_race_hack()
    {
        var a = new EclCharacter { Name = "A" };
        var b = new EclCharacter { Name = "B" };
        a.Items.AddRange([Item(1, readied: true), Item(2)]);
        for (int i = 0; i < 15; i++)
            b.Items.Add(Item(3));
        Assert.Equal(1, PartyTools.CopyInventory(a, b));          // up to 16 items
        Assert.Equal(16, b.Items.Count);
        Assert.Equal(0, b.Items[15][0x34]);                        // unreadied
        Assert.NotSame(a.Items[0], b.Items[15]);
        Assert.Equal(1, a.Items[0][0x34]);

        var table = new byte[16 * 128];
        table[16 * 7] = 2;                                          // type 7: body armour slot
        var types = new BaseItemTable(table);
        var c = new EclCharacter();
        c.Items.AddRange([Item(7), Item(4, plus: 1), Item(4, plus: 3), Item(9, readied: true)]);
        Assert.True(PartyTools.SortItems(c, types));
        Assert.Equal([9, 4, 4, 7], c.Items.Select(i => (int)i[0x2E]));
        Assert.Equal(3, (sbyte)c.Items[1][0x32]);
        Assert.False(PartyTools.SortItems(c, types));

        var elf = new EclCharacter();
        elf[0x2E] = 2;
        Assert.Equal((byte)2, PartyTools.RaceHack(elf));
        Assert.Equal(7, elf[0x2E]);
        Assert.Null(PartyTools.RaceHack(elf));
        PartyTools.RestoreRace(elf, 2);
        Assert.Equal(2, elf[0x2E]);
    }

    private static readonly Lazy<(TrainingTables Training, SpellTable Spells, int[] Xp)> Program = new(() =>
    {
        var t = PorTrainingTables.From(PorProgramData.Open(PorData.Open()))!;
        var p = PorProgram.Open(PorData.Open())!;
        return (t, PorSpellData.Spells(p)!, PorSpellData.ExperienceTable(p)!);
    });

    private static EclCharacter Member(int n)
    {
        var native = PorCharacterFiles.Read(Path.Combine(PorData.ReleaseDir, $"CHRDATA{n}.SAV"));
        var c = new EclCharacter(native.Record);
        foreach (var it in native.Items)
            c.Items.Add([.. it]);
        foreach (var e in native.Effects)
            c.Effects.Add([.. e]);
        return c;
    }

    private static void SetXp(EclCharacter c, int xp)
    {
        c[0xAC] = (byte)xp;
        c[0xAD] = (byte)(xp >> 8);
        c[0xAE] = (byte)(xp >> 16);
        c[0xAF] = (byte)(xp >> 24);
    }

    [PorFact]
    public void Level_up_is_the_halls_training_repeated_with_no_gold_and_no_experience_cap()
    {
        var t = Program.Value.Training;
        var c = Member(6);                                          // Phineas, halfling thief 1
        int xp = t.Threshold(6, 3) + 5;                             // enough for two levels
        SetXp(c, xp);
        var hall = new EclCharacter([.. c.Record]);
        var rngA = new TurboPascalRandom(1234);
        var rngB = new TurboPascalRandom(1234);
        int trained = PartyTools.LevelUp(c, t, rngA.Next, l => l[0]);
        Assert.Equal(2, trained);
        Assert.Equal(3, c[0x96 + 6]);
        Assert.Equal(xp, c[0xAC] | c[0xAD] << 8 | c[0xAE] << 16 | c[0xAF] << 24); // no cap, nothing lost

        // The same as the hall's Train (cheat path: no payment) twice on the classes Scan offers.
        for (int i = 0; i < 2; i++)
            TrainingHall.Train(hall, TrainingHall.Scan(hall, false, t).Ok, true, t, rngB.Next, l => l[0]);
        Assert.Equal(Convert.ToHexString(hall.Record), Convert.ToHexString(c.Record));
        Assert.Equal(0, PartyTools.LevelUp(c, t, rngA.Next, l => l[0]));
        Assert.Empty(PartyTools.CanRise(c, t));

        var elf = Member(3);                                        // Rhiannon, elf fighter/magic-user, Str 15
        SetXp(elf, 10_000_000);
        PartyTools.LevelUp(elf, t, rngA.Next, l => l[0]);
        Assert.Equal(5, elf[0x98]);                                 // the elf's fighter limit (START 0x3AF7)
        Assert.True(LevelStats.RaceLimitStops(elf, 2));
        var human = Member(3);
        SetXp(human, 10_000_000);
        PartyTools.RaceHack(human);
        PartyTools.LevelUp(human, t, rngA.Next, l => l[0]);
        Assert.Equal(8, human[0x98]);                               // PoR's fighter table ends at 8
    }

    [PorFact]
    public void Fix_stats_encamp_fix_and_fix_drain_use_the_programs_routines()
    {
        var (t, spells, xp) = Program.Value;
        var c = Member(4);                                          // Brother Sean, cleric 1
        var expected = new EclCharacter([.. c.Record]);
        c[0x2D] = 0;
        c[0x6D] = 1;
        PartyTools.FixStats(c, t.Levels);
        LevelStats.Apply(expected, t.Levels);
        Assert.Equal(Convert.ToHexString(expected.Record), Convert.ToHexString(c.Record));

        var fx = new EffectHandlers(_ => 0) { ExperienceTable = xp };
        FightKit.WireLevels(fx, t.Levels);
        c[0x11B] = 2;
        Assert.Equal(c[0x32] - 2, PartyTools.EncampFix(c, m => fx.RestoreHitPoints(m, 1, false)));
        Assert.Equal(c[0x32], c[0x11B]);
        c[0x10C] = 6;                                               // dead: the heal refuses
        c[0x11B] = 0;
        Assert.Equal(0, PartyTools.EncampFix(c, m => fx.RestoreHitPoints(m, 1, false)));
        c[0x10C] = 0;

        // Drain two levels of a fighter 5 (the program's 0x10D7D), then fix drain restores both (Restoration twice).
        var f = Member(1);
        f[0x98] = 5;
        SetXp(f, t.Threshold(2, 5));
        LevelStats.Apply(f, t.Levels);
        f[0x73] = 5;
        f[0x32] = f[0x11B] = 40;
        fx.LevelDrain(f, 2);
        Assert.Equal(2, f[0x74]);
        Assert.Equal(3, f[0x98]);
        var fs = new FightSpells(spells, fx, _ => 0);
        Assert.Equal(2, PartyTools.FixDrain(f, fs));
        Assert.Equal(0, f[0x74]);
        Assert.Equal(5, f[0x98]);
        Assert.Equal(0, PartyTools.FixDrain(f, fs));
    }

    [PorFact]
    public void Class_conversion_checks_the_programs_minimums_and_alignments()
    {
        var t = Program.Value.Training;
        var c = Member(1);                                          // Thrender, dwarf fighter 1, lawful good
        for (int s = 0x10; s <= 0x15; s++)
            c[s] = 18;
        Assert.Equal(PartyTools.ConvertRefusal.None, PartyTools.CanConvert(c, 2, 3, t.Data));
        PartyTools.ConvertClass(c, 2, 3, t.Levels);
        Assert.Equal(3, c[0x2F]);
        Assert.Equal(1, c[0x96 + 3]);
        Assert.Equal(0, c[0x96 + 2]);
        Assert.Equal(PartyTools.ConvertRefusal.NotSingleClass, PartyTools.CanConvert(c, 2, 4, t.Data));

        var weak = Member(1);
        for (int s = 0x10; s <= 0x15; s++)
            weak[s] = 3;
        Assert.Equal(PartyTools.ConvertRefusal.Abilities, PartyTools.CanConvert(weak, 2, 3, t.Data));
        var multi = Member(2);                                      // Bakshi, cleric/fighter/magic-user
        Assert.Equal(PartyTools.ConvertRefusal.NotSingleClass, PartyTools.CanConvert(multi, 2, 3, t.Data));
    }
}
