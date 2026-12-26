using System.Text.Json;
using GoldBox.Characters;
using GoldBox.Core.Ecl;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Gtsf;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Gtsf;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>Gateway's characters where its routines differ from Curse's (docs/re/gtsf-party.md).</summary>
public class GtsfPartyTests
{
    private static readonly Lazy<CotabProgram> Ds = new(() => CotabProgram.FromContent(GtsfData.Open())!);

    private static Func<ushort, ushort> Dice(int seed)
    {
        var r = new Random(seed);
        return n => (ushort)(n == 0 ? 0 : r.Next(n));
    }

    private static CotabCharacterCreation Made(int race, int cls, int seed = 1)
    {
        var cc = new CotabCharacterCreation(Ds.Value, Dice(seed), CotabTraining.Fixes.Fixed);
        cc.PickRace(race);
        cc.PickGender(0);
        cc.PickClass(cls);
        cc.PickAlignment(cc.AlignmentChoices()[0]);
        cc.Roll();
        cc.Keep("TEST");
        return cc;
    }

    [GtsfTheory]
    [InlineData(7, 2, 3000)]   // fighter
    [InlineData(4, 8, 1500)]   // cleric/fighter
    [InlineData(4, 9, 1000)]   // cleric/fighter/magic-user
    [InlineData(2, 16, 1500)]  // magic-user/thief: a half here, a third in Curse
    public void Create_Starts_With_3000_Experience_And_35_Platinum(int race, int cls, int xp)
    {
        var r = Made(race, cls).Record;
        Assert.Equal(xp, CotabTraining.Xp(r));
        Assert.Equal(35, r[0x103] | r[0x104] << 8);
        Assert.True(CotabModify.Allowed(r, Ds.Value));
        Assert.InRange(r[0x78], 1, 60);
    }

    [GtsfFact]
    public void A_New_Fighter_Is_Second_Level_And_A_New_Thief_Third()
    {
        Assert.Equal(2, Made(7, 2).Record[0x10B]);
        Assert.Equal(3, Made(7, 6).Record[0x10F]);
    }

    [GtsfFact]
    public void Modify_Refuses_Curses_Starting_Experience()
    {
        var r = Made(7, 2).Record;
        (r[0x127], r[0x128]) = (25000 & 0xFF, 25000 >> 8);
        Assert.False(CotabModify.Allowed(r, Ds.Value));
    }

    [GtsfTheory]
    [InlineData(0, 6)]
    [InlineData(2, 8)]
    [InlineData(3, 8)]
    [InlineData(4, 7)]
    [InlineData(5, 6)]
    [InlineData(6, 8)]
    public void Training_Stops_At_The_Class_Limit(int cls, int limit)
    {
        var r = Made(7, cls).Record;
        (r[0x127], r[0x128], r[0x129], r[0x12A]) = (0xFF, 0xFF, 0x7F, 0);
        while (CotabTraining.TrainOnce(r, Ds.Value, Dice(2), 0xFF, false, CotabTraining.Fixes.Fixed))
        {
        }
        Assert.Equal(limit, r[0x109 + cls]);
        Assert.Equal(CotabTraining.Refusal.NotEnoughXp, CotabTraining.Check(r, Ds.Value, 0xFF, free: true).Refusal);
    }

    [GtsfFact]
    public void An_Active_Earlier_Class_Counts_For_The_Saving_Throws()
    {
        // fighter 7 changed to a magic-user, now 8 in it
        var r = Made(7, 2).Record;
        r[0x10B] = 0;
        r[0x113] = 7;
        r[0x10E] = 8;
        r[0xE5] = 8;
        r[0xE6] = 7;
        CotabPorImport.RecalcClassStats(r, Ds.Value, 0);
        for (int s = 0; s < 5; s++)
        {
            int fighter = Ds.Value.At(CotabProgram.Saves + 2 * 60 + 7 * 5 + s), mage = Ds.Value.At(CotabProgram.Saves + 5 * 60 + 8 * 5 + s);
            Assert.Equal(Math.Min(fighter, mage), r[0xDF + s]);
        }
    }

    private sealed record PartyCase(int Job, byte Level, byte Wisdom, int? Old, byte Previous,
        byte Attack, int[] Saves, byte Highest, byte Attacks, byte Mask, int[] Slots);

    /// <summary>tools/scripts/gtsf_party_oracle.py runs both original class passes on the same records.</summary>
    [Gtsf10Fact]
    public void Both_Dos_Releases_Match_The_Party_Recalculation()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !Directory.Exists(Path.Combine(root.FullName, "tests", "fixtures-private")))
            root = root.Parent;
        string path = Path.Combine(root!.FullName, "tests", "fixtures-private", "gtsf", "party-oracle.json");
        var cases = JsonSerializer.Deserialize<List<PartyCase>>(File.ReadAllText(path), JsonSerializerOptions.Web)!;
        Assert.Equal(110, cases.Count);
        foreach (var program in new[] { Ds.Value, CotabProgram.FromContent(new GtsfGameDirectory(GtsfData.Dir10!))! })
        {
            foreach (var c in cases)
            {
                var r = new byte[0x1A6];
                r[0x74] = 7;
                r[0x15] = c.Wisdom;
                r[0x109 + c.Job] = c.Level;
                r[0xE6] = c.Previous;
                if (c.Old is int old)
                    r[0x111 + old] = c.Previous;
                CotabPorImport.RecalcClassStats(r, program, 0);
                Assert.Equal(c.Attack, r[0x73]);
                Assert.Equal(c.Saves, r[0xDF..0xE4].Select(b => (int)b));
                Assert.Equal(c.Highest, r[0xE5]);
                Assert.Equal(c.Attacks, r[0x11C]);
                Assert.Equal(c.Mask, r[0x12B]);
                Assert.Equal(c.Slots, r[0x12D..0x13C].Select(b => (int)b));
            }
        }
    }

    [GtsfFact]
    public void The_Shipped_Characters_Keep_Their_Records_Through_The_Loaders_Recalculation()
    {
        var (g, _) = GtsfGame.New();
        foreach (var c in g.Memory.Party!.Members)
        {
            var before = c.Record.ToArray();
            CotabPorImport.RecalcLoad(c.Record, c.Items, Ds.Value, CotabPorImport.LoadFixes.Fixed);
            var changed = Enumerable.Range(0, before.Length).Where(i => before[i] != c.Record[i] && i is < 0x14D or > 0x18E).Select(i => $"{i:X}: {before[i]:X2} {c.Record[i]:X2}");
            Assert.True(!changed.Any(), $"{c.Name}: {string.Join(", ", changed)}");
        }
    }

    [GtsfFact]
    public void A_Module_Carries_The_Same_Tables_As_The_Program()
    {
        string dir = TestImportCache.Import("gtsf-module", GtsfData.Open().Root, importer: (g, o) => GtsfImporter.Import(g, o)).Dir;
        var m = CotabProgram.FromContent(GameModule.OpenContent(dir))!;
        Assert.True(m.IsGateway && m.HasCreationTables);
        Assert.Equal(Ds.Value.TrainingLimits, m.TrainingLimits);
        foreach (var (at, _, length) in GtsfProgram.CharacterTables)
            for (int i = 0; i < length; i++)
                Assert.True(Ds.Value.At(at + i) == m.At(at + i), $"DS:{at + i:X4}");
        for (int t = 0; t < 129; t++)
            for (int k = 0; k < 16; k++)
                Assert.Equal(Ds.Value.Item(t, k), m.Item(t, k));
    }
}
