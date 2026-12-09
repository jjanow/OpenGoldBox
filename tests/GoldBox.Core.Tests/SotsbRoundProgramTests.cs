using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's round start (<c>tpov_00c9:0000</c>, docs/re/sotsb-party.md §4b) on SotSB's own 439-byte records through
/// <see cref="CreatureLayout.Sotsb"/>: the initiative (<see cref="FightRules.Initiative"/>, Curse's and PoR's step)
/// against the program run under emulation (<c>tools/scripts/sotsb_round_oracle.py</c>, private fixture
/// <c>sotsb/program-v1.30/round.json</c>), and on the game's pregenerated characters (<c>CHRDATA1–6.SAV</c>).
/// </summary>
public class SotsbRoundProgramTests
{
    private const int Rec = 0x1B7;
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "round.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture sotsb/program-v1.30/round.json";
        }
    }

    private static EclMemory Memory(ushort mask)
    {
        var m = new EclMemory(profile: EclProfiles.Sotsb13);
        EncounterHost.WriteCell(m, FightRules.SurpriseCell, mask); // [DS:67CA] + 0x596 = $7ECB
        return m;
    }

    [Fact]
    public void The_fight_fields_sit_where_the_round_start_damage_and_attacks_read_them()
    {
        var l = CreatureLayout.Sotsb;
        Assert.Equal(0x17, l.Offset(FightRules.Dex));
        Assert.Equal(0x1A7, l.Offset(FightRules.InPlay));
        Assert.Equal(0x1A8, l.Offset(FightRules.Hostile));
        Assert.Equal(0xE6, l.Offset(FightRules.SweepLevel));
        Assert.Equal(0xE7, l.Offset(FightRules.Size));
        Assert.Equal(0x122, l.Offset(FightRules.BaseAttacksSecondary));
        Assert.Equal(0x1AE, l.Offset(CreatureField.Attacks + 1));
        Assert.Equal(0x1AF, l.Offset(FightRules.DamageDice + 1));
        Assert.Equal(0x1B1, l.Offset(FightRules.DamageSides + 1));
        Assert.Equal(0x1B3, l.Offset(FightRules.DamageBonus + 1));
        Assert.Equal(0x1AC, l.Offset(FightRules.AcRear));
        Assert.Equal(0x117, l.Offset(FightRules.ThiefLevel));
        Assert.Equal(0x165, l.Offset(CreatureField.ReadiedPointers));
        Assert.Equal(0x19B, l.Offset(CreatureField.Encumbrance));
        Assert.Equal(0xED, l.Offset(CreatureField.MovementBase));
    }

    [OracleFact]
    public void Initiative_and_the_record_bytes_match_tpov_00c9_0000()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, surprised = 0, inPlay = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var c = new EclCharacter(Convert.FromHexString(k.GetProperty("record").GetString()!), Rec, CreatureLayout.Sotsb);
            var mask = (ushort)k.GetProperty("mask").GetInt32();
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var after = Convert.FromHexString(k.GetProperty("combat_after").GetString()!);
            byte round = (byte)k.GetProperty("round").GetInt32();
            sbyte init = FightRules.Initiative(c, Memory(mask), rng.Next);
            if (c[FightRules.InPlay] != 0)
                inPlay++;
            if (c[FightRules.InPlay] != 0 && (byte)(((sbyte)c[FightRules.Hostile] + 1) & mask) != 0)
                surprised++;
            if ((byte)init != after[CombatRecord.Initiative])
                fails.Add($"case {n}: initiative {init}, program {(sbyte)after[CombatRecord.Initiative]}");
            if (rng.Seed != k.GetProperty("seed_after").GetUInt32())
                fails.Add($"case {n}: seed");
            // The other bytes the round start takes from the record (no items, no effects; the trigger returns).
            if (after[CombatRecord.SweepBudget] != c[FightRules.SweepLevel])
                fails.Add($"case {n}: sweep budget");
            var changed = k.GetProperty("record_changed");
            byte Changed(int off) => changed.TryGetProperty(off.ToString("X"), out var v) ? (byte)v.GetInt32() : c[CreatureField.Attacks + (off - 0x1AD)];
            if (Changed(0x1AD) != FightRules.AttacksFromRate(c[FightRules.BaseAttacksPrimary], round))
                fails.Add($"case {n}: attacks left phase 1");
            if (Changed(0x1AE) != FightRules.AttacksFromRate(c[FightRules.BaseAttacksSecondary], round))
                fails.Add($"case {n}: attacks phase 2");
        }
        Assert.True(n >= 400 && surprised > 20 && inPlay > 200, $"{n} cases, {surprised} surprised, {inPlay} in play");
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(20)));
    }

    /// <summary>The six pregenerated characters (439 bytes each): in play, party side, Dex 17–18. Their initiative is
    /// 1d6 + 1 or + 2; with the party's surprise bit (mask 1) it is that − 6 (below 0 becomes 0); the monsters' bit (2)
    /// leaves them alone. As monsters (hostile 1) the monsters' bit takes them down instead. Out of play: 0, no draw.</summary>
    [SotsbFact]
    public void The_pregenerated_characters_roll_initiative_through_the_SotSB_layout()
    {
        var dir = SotsbData.Dir!;
        int n = 0;
        for (int i = 1; i <= 6; i++)
        {
            var path = Directory.EnumerateFiles(dir).FirstOrDefault(f =>
                Path.GetFileName(f).Equals($"CHRDATA{i}.SAV", StringComparison.OrdinalIgnoreCase));
            if (path is null)
                continue;
            var bytes = File.ReadAllBytes(path);
            Assert.Equal(Rec, bytes.Length);
            var c = new EclCharacter(bytes, Rec, CreatureLayout.ForSize(bytes.Length));
            Assert.Same(CreatureLayout.Sotsb, c.Layout);
            n++;
            Assert.NotEqual(0, c[FightRules.InPlay]);
            Assert.Equal(0, c[FightRules.Hostile]);
            byte dex = c[FightRules.Dex];
            Assert.InRange(dex, 17, 18);
            int adj = FightRules.DexAdjust(dex);
            for (uint seed = 1; seed <= 64; seed++)
            {
                var r = new TurboPascalRandom(seed);
                int d6 = FightRules.Dice(new TurboPascalRandom(seed).Next, 1, 6);
                int surprised = d6 + adj - 6 < 0 ? 0 : d6 + adj - 6;
                Assert.Equal(d6 + adj, FightRules.Initiative(c, Memory(0), r.Next));
                Assert.Equal(1, r.Draws);
                Assert.Equal(surprised, FightRules.Initiative(c, Memory(1), new TurboPascalRandom(seed).Next));
                Assert.Equal(d6 + adj, FightRules.Initiative(c, Memory(2), new TurboPascalRandom(seed).Next));
                c[FightRules.Hostile] = 1;
                Assert.Equal(d6 + adj, FightRules.Initiative(c, Memory(1), new TurboPascalRandom(seed).Next));
                Assert.Equal(surprised, FightRules.Initiative(c, Memory(2), new TurboPascalRandom(seed).Next));
                c[FightRules.Hostile] = 0;
            }
            c[FightRules.InPlay] = 0;
            var none = new TurboPascalRandom(1);
            Assert.Equal(0, FightRules.Initiative(c, Memory(0), none.Next));
            Assert.Equal(0, none.Draws);
        }
        Assert.Equal(6, n);
    }
}
