using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Option DIFFICULTY (docs/qol-plan.md lane G, docs/re/sotsb-difficulty.md): SotSB's LOADMON scaling, against the
/// program itself (the private fixture <c>sotsb/program-v1.30/difficulty.json</c>, <c>tools/scripts/sotsb_difficulty_oracle.py</c>),
/// and its port onto PoR's LOADMON (<see cref="EncounterHost.Difficulty"/>).
/// </summary>
public class DifficultyTests
{
    private static readonly string? Fixture = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "difficulty.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (Fixture is null)
                Skip = "needs the private fixture sotsb/program-v1.30/difficulty.json";
        }
    }

    [OracleFact]
    public void Scaling_matches_SotSB_LOADMON_with_the_wrap_fixed()
    {
        var root = JsonDocument.Parse(File.ReadAllText(Fixture!)).RootElement;
        int compared = 0, wrapped = 0, copies = 0;
        var bad = new List<string>();
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            int level = k[0].GetInt32(), hostile = k[1].GetInt32(), max = k[2].GetInt32(), cur = k[3].GetInt32();
            var got = k[5].EnumerateArray().Select(p => (Max: p[0].GetInt32(), Cur: p[1].GetInt32())).ToList();
            if (got.Count != k[4].GetInt32())
                bad.Add($"L{level} h{hostile} {max}/{cur}: {got.Count} records");
            // Only the two HP bytes may change.
            if (k[6].EnumerateArray().Any(d => d[0].GetInt32() is not (0x70 or 0x1B5)))
                bad.Add($"L{level} h{hostile} {max}/{cur}: other bytes changed");
            var c = new EclCharacter(new byte[EclCharacter.SotsbRecordSize], EclCharacter.SotsbRecordSize);
            c[0x1A8] = (byte)hostile;
            c[0x70] = (byte)max;
            c[0x1B5] = (byte)cur;
            var lv = (DifficultyLevel)(level & 0xFFFF);
            bool wraps = hostile == 1 && level < 5 && Math.Max(max, cur) * (level + 2) / 4 > 255;
            DifficultyRules.ScaleMonster(c, lv, DifficultyRecord.Sotsb); // 5 and up: nothing, as the program
            (int Max, int Cur) want = (c.HpMax, c.Hp);
            if (wraps)
            {
                // The program keeps the low byte (then 0 → both 1); the port keeps the whole product (wide HP).
                wrapped++;
                int pm = DifficultyRules.ScaleAsProgram((byte)max, level), pc = DifficultyRules.ScaleAsProgram((byte)cur, level);
                if (pm == 0 || pc == 0)
                    pm = pc = 1;
                if (got[0] != (pm, pc))
                    bad.Add($"L{level} {max}/{cur}: the program's wrap {got[0]} vs {(pm, pc)}");
                int um = max * (level + 2) / 4, uc = cur * (level + 2) / 4;
                if (um == 0 || uc == 0)
                    um = uc = 1;
                if (want != (um, uc))
                    bad.Add($"L{level} {max}/{cur}: port {want}, not the unwrapped product {(um, uc)}");
                continue;
            }
            foreach (var g in got)
                if (g != want)
                    bad.Add($"L{level} h{hostile} {max}/{cur}: program {g} vs port {want}");
            copies += got.Count - 1;
            compared++;
        }
        Assert.Empty(bad);
        Assert.True(compared > 7000 && wrapped > 50 && copies > 900, $"{compared} compared, {wrapped} wrapped, {copies} copies");
    }

    [Fact]
    public void Levels_scale_by_level_plus_two_quarters_and_floor_at_one()
    {
        var at = DifficultyRecord.Por;
        int[] want100 = [50, 75, 100, 125, 150];
        for (int l = 0; l < 5; l++)
        {
            var c = Hostile(100, 100);
            DifficultyRules.ScaleMonster(c, (DifficultyLevel)l, at);
            Assert.Equal(want100[l], c[at.HpMax]);
            Assert.Equal(want100[l], c[at.HpCurrent]);
        }
        var one = Hostile(1, 1);
        DifficultyRules.ScaleMonster(one, DifficultyLevel.Novice, at);
        Assert.Equal((1, 1), (one[at.HpMax], one[at.HpCurrent]));
        // Current 0 (or a max that falls to 0) sets both to 1, so a low current lowers the maximum too.
        var hurt = Hostile(40, 0);
        DifficultyRules.ScaleMonster(hurt, DifficultyLevel.Veteran, at);
        Assert.Equal((1, 1), (hurt[at.HpMax], hurt[at.HpCurrent]));
        // The original wraps above 255; the port has no cap (wide HP): 300, with the record byte at 255.
        var big = Hostile(200, 200);
        DifficultyRules.ScaleMonster(big, DifficultyLevel.Champion, at);
        Assert.Equal((300, 300), (big.HpMax, big.Hp));
        Assert.Equal(255, big[at.HpMax]);
        Assert.Equal(44, DifficultyRules.ScaleAsProgram(200, 4));
        // Friendly (0) and any other side byte (2) are left as they are.
        foreach (byte side in new byte[] { 0, 2 })
        {
            var f = Hostile(100, 100);
            f[at.Hostile] = side;
            DifficultyRules.ScaleMonster(f, DifficultyLevel.Novice, at);
            Assert.Equal(100, f[at.HpMax]);
        }
    }

    private static EclCharacter Hostile(byte max, byte cur)
    {
        var c = new EclCharacter();
        c[0x10E] = 1;
        c[0x32] = max;
        c[0x11B] = cur;
        return c;
    }

    private sealed class Data(byte hp, byte hostile) : IEncounterData
    {
        public MonsterData? Monster(int disk, int id)
        {
            var r = new byte[EclCharacter.RecordSize];
            r[0x10E] = hostile;
            r[0x32] = hp;
            r[0x11B] = hp;
            r[0xB1] = hp; // hp.rolled, which the XP award reads, stays as loaded
            return new MonsterData(r, [], []);
        }

        public IReadOnlyList<byte[]>? ItemList(int disk, int id) => null;
    }

    private static EncounterHost Host(IEncounterData data, Func<DifficultyLevel>? difficulty)
    {
        var h = new EncounterHost(new EclMemory { Party = new EclParty() }, new ScriptedEclHost(), new ScriptedEncounterUi(),
            new RecordingCombatRunner(), data);
        if (difficulty is not null)
            h.Difficulty = difficulty;
        return h;
    }

    [Fact]
    public void Loadmon_scales_the_first_record_and_its_copies_by_the_level_veteran_by_default()
    {
        var off = Host(new Data(60, 1), null); // never null since s207: VETERAN, x1
        off.LoadMonster(1, 3, 0);
        Assert.All(off.State.Monsters, m => Assert.Equal((60, 60), (m[0x32], m[0x11B])));

        var level = DifficultyLevel.Squire;
        var on = Host(new Data(60, 1), () => level);
        on.LoadMonster(1, 3, 0);
        Assert.Equal(3, on.State.Monsters.Count);
        Assert.All(on.State.Monsters, m => Assert.Equal((45, 45, 60), (m[0x32], m[0x11B], m[0xB1])));
        // Read at each LOADMON: a change applies to the next load.
        level = DifficultyLevel.Veteran;
        on.LoadMonster(1, 1, 0);
        Assert.Equal((60, 60), (on.State.Monsters[^1][0x32], on.State.Monsters[^1][0x11B]));

        var friend = Host(new Data(60, 0), () => DifficultyLevel.Champion);
        friend.LoadMonster(1, 1, 0);
        Assert.Equal(60, friend.State.Monsters[0][0x32]);
    }

    [Fact]
    public void Addnpc_is_not_scaled()
    {
        var h = Host(new Data(60, 1), () => DifficultyLevel.Novice);
        var npc = h.CreateNpc(1);
        Assert.Equal(60, npc![0x32]);
    }

    [PorFact]
    public void Every_PoR_monster_scales_without_reaching_the_wrap()
    {
        var game = PorData.Open();
        int n = 0;
        for (int disk = 1; disk <= 8; disk++)
            for (int id = 0; id < 256; id++)
            {
                if (new PorEncounterData(game).Monster(disk, id) is not { } m)
                    continue;
                n++;
                var h = new EncounterHost(new EclMemory { Disk = (byte)disk, Party = new EclParty() }, new ScriptedEclHost(),
                    new ScriptedEncounterUi(), new RecordingCombatRunner(), new PorEncounterData(game))
                { Difficulty = () => DifficultyLevel.Champion };
                h.LoadMonster((ushort)id, 1, 0);
                var c = h.State.Monsters[^1];
                byte hp = m.Record[0x32];
                if (m.Record[0x10E] == 1)
                {
                    Assert.True(hp * 6 / 4 <= 255, $"MON{disk} {id}: {hp} HP would wrap in the original");
                    Assert.Equal(Math.Max(1, hp * 6 / 4), c[0x32]);
                }
                else
                    Assert.Equal(hp, c[0x32]);
            }
        Assert.True(n > 150, $"{n} monsters");
    }

    // ---- s207: the level is always set; VETERAN is PoR's and Curse's own fights ------------------------------------

    /// <summary>Before s207, a null level (the ORIGINAL word) skipped the scaling. VETERAN scales by (2 + 2) / 4 and then
    /// floors a 0 HP or maximum at 1: the same records only if no hostile monster has 0 there. Every shipped PoR
    /// monster (MON1-8 through the loader) comes out of VETERAN byte for byte as it went in.</summary>
    [PorFact]
    public void Veteran_is_PoR_without_a_level_for_every_monster()
    {
        var game = PorData.Open();
        int n = 0;
        for (int disk = 1; disk <= 8; disk++)
            for (int id = 0; id < 256; id++)
            {
                if (new PorEncounterData(game).Monster(disk, id) is not { } m)
                    continue;
                n++;
                AssertVeteranKeeps(new EclCharacter(m.Record), $"PoR MON{disk} {id}");
            }
        Assert.True(n > 150, $"{n} monsters");
    }

    /// <summary>As <see cref="Veteran_is_PoR_without_a_level_for_every_monster"/> for Curse: every record of
    /// MON1-6CHA.DAX through Curse's own loader (<c>tpov_00a1:329c</c>, Curse's record layout).</summary>
    [CotabFact]
    public void Veteran_is_Curse_without_a_level_for_every_monster()
    {
        int n = 0;
        for (int disk = 1; disk <= 6; disk++)
        {
            var cha = GoldBox.Data.Dax.DaxFile.Open(Path.Combine(CotabData.Dir!, $"MON{disk}CHA.DAX"));
            foreach (var e in cha.Entries)
            {
                var c = GoldBox.Data.Module.Cotab.CotabNpcLoader.Load(CotabFile, disk, e.Id);
                Assert.NotNull(c);
                Assert.NotNull(c.Layout);
                n++;
                AssertVeteranKeeps(c, $"Curse MON{disk} {e.Id}");
            }
        }
        Assert.Equal(81, n); // the MON CHA blocks of the six disks
    }

    /// <summary>The to-hit term: VETERAN's modifier is the old null path's (the party's or the monsters' byte, signed)
    /// for every pair of bytes and both sides.</summary>
    [Fact]
    public void Veteran_adds_no_to_hit_term_for_any_modifier()
    {
        for (int p = 0; p < 256; p++)
            for (int m = 0; m < 256; m++)
            {
                Assert.Equal((sbyte)(byte)p, GoldBox.Core.Shell.Rules1992.DifficultyToHit.Modifier(true, (byte)p, (byte)m, DifficultyLevel.Veteran));
                Assert.Equal((sbyte)(byte)m, GoldBox.Core.Shell.Rules1992.DifficultyToHit.Modifier(false, (byte)p, (byte)m, DifficultyLevel.Veteran));
            }
        Assert.Equal(DifficultyLevel.Veteran, new FightState().Difficulty);
    }

    private static byte[]? CotabFile(string name) =>
        File.Exists(Path.Combine(CotabData.Dir!, name)) ? File.ReadAllBytes(Path.Combine(CotabData.Dir!, name)) : null;

    private static void AssertVeteranKeeps(EclCharacter c, string what)
    {
        var before = (byte[])c.Record.Clone();
        DifficultyRules.ScaleMonster(c, DifficultyLevel.Veteran, DifficultyRecord.For(c));
        Assert.True(before.AsSpan().SequenceEqual(c.Record), $"{what}: VETERAN changed the record");
    }
}
