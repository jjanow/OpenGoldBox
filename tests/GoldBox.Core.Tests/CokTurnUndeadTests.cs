using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cok;

namespace GoldBox.Core.Tests;

/// <summary>CoK's turn undead (<see cref="CokTurnUndead"/>): the read <c>tpov_0088:1397</c> (the column as the routine
/// computes it and the byte at DS:0444 + 13 × row + column), and the turning <c>tpov_0088:12b7</c> with its target
/// search <c>:14a2</c> against the program run under emulation (<c>tools/scripts/cok_turn_oracle.py</c>, private
/// fixture <c>cok/program-v1.2/turn.json</c>).</summary>
public class CokTurnUndeadTests
{
    private static byte[] Cleric(byte level, byte old = 0, byte deity = 0, byte race = 0, byte d7 = 0)
    {
        var r = new byte[0x199];
        r[0xF9] = level;
        r[0x101] = old;
        r[0x5D] = deity;
        r[0x5A] = race;
        r[0xD7] = d7;
        return r;
    }

    [Theory]
    [InlineData(5, 0, 0, 0, 0, 5)]      // the level, unclamped
    [InlineData(15, 0, 0, 0, 0, 15)]    // no 9 / 10 bands
    [InlineData(5, 0, 2, 0, 0, 7)]      // deity 2: + 2
    [InlineData(3, 4, 0, 0, 0, 3)]      // old level ignored without the second class
    [InlineData(3, 4, 0, 6, 0, 7)]      // race 6 with 0xD7 below the first level: old level counts
    [InlineData(3, 4, 0, 6, 3, 3)]      // ... not once 0xD7 reaches it
    [InlineData(0x7F, 0, 2, 0, 0, -127)] // a signed byte: wraps
    public void Column_is_the_cleric_level_with_the_old_one_and_the_deity(int level, int old, int deity, int race,
        int d7, int want) =>
        Assert.Equal(want, CokTurnUndead.Column(Cleric((byte)level, (byte)old, (byte)deity, (byte)race, (byte)d7)));

    [Fact]
    public void Value_reads_13_byte_rows_and_nothing_outside()
    {
        var table = new byte[FightKit.CokTurnUndeadStride * 12 + 13];
        table[13 * 4 + 6] = 0xF6;
        var target = new byte[0x199];
        target[CokTurnUndead.RowOffset] = 4;
        Assert.Equal((sbyte)-10, CokTurnUndead.Value(table, Cleric(6), target));
        Assert.Null(CokTurnUndead.Value(table, 12, 13));
        Assert.Null(CokTurnUndead.Value(table, 1, -14));
    }

    /// <summary>The kit's table is the program's DS:0444 bytes, read through the same index.</summary>
    [CokFact]
    public void The_kit_table_reads_the_program_bytes()
    {
        var ds = CokProgram.Open(CokData.Open())!.Program.Ds;
        var kit = CokFight.Kit(CokData.Open())!;
        for (int row = 1; row <= 12; row++)
            for (int col = 0; col < 13; col++)
                Assert.Equal((sbyte)ds[0x444 + 13 * row + col], CokTurnUndead.Value(kit.CokTurnUndead!, row, col));
    }

    private static readonly string? Turn_ = CokOracleTests.Find("turn.json");

    public sealed class TurnFactAttribute : FactAttribute
    {
        public TurnFactAttribute()
        {
            if (Turn_ is null)
                Skip = "needs the private fixture cok/program-v1.2/turn.json";
        }
    }

    /// <summary>The trapped callees logged as the oracle logs them; the enemy list is the case's order, in play.</summary>
    private sealed class TurnLog(Fight fight, JsonElement k, List<string> log, List<EclCharacter> all, byte[] table)
        : CokTurnCalls(fight, i => (sbyte)table[i])
    {
        private int I(EclCharacter? c) => c is null ? -1 : all.IndexOf(c);
        public override IReadOnlyList<EclCharacter> Enemies(EclCharacter c)
        {
            log.Add("count");
            return k.GetProperty("order").EnumerateArray().Select(v => all[v.GetInt32()])
                .Where(e => e[FightRules.InPlay] != 0).ToList();
        }
        public override void Shown(EclCharacter t)
        {
            log.Add($"show {I(t)}");
            log.Add($"panel {I(t)}");
        }
        public override void Flees(EclCharacter t)
        {
            log.Add($"fled {I(t)} 3");
            if (t[FightRules.InPlay] == 0)
                return;
            t[FightRules.Status] = (byte)CreatureStatus.Fled;
            t[FightRules.InPlay] = 0;
        }
        public override void RemoveFromMap(EclCharacter t) => log.Add($"remove {I(t)}");
        public override void Line(EclCharacter? c, FightNotice notice) =>
            log.Add(notice == FightNotice.NothingHappens ? "nothing" : $"line {I(c)}");
        public override void CountTeams() => log.Add("teams");
        public override bool EndActions(EclCharacter c)
        {
            log.Add($"end {I(c)}");
            return true;
        }
    }

    /// <summary><see cref="CokTurnUndead.Run"/> with <see cref="CokTurnUndead.Target"/> on every case: the callees in
    /// order, each creature's status, in-play byte and combat +0x10 / +0x11, and the RandSeed after.</summary>
    [TurnFact]
    public void The_turning_matches_tpov_0088_12b7_with_its_search_14a2()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Turn_!));
        var fails = new List<string>();
        int n = 0, destroyed = 0, fled = 0, nothing = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var all = new List<EclCharacter>();
            var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
            foreach (var r in k.GetProperty("records").EnumerateArray())
            {
                var bytes = new byte[0x199];
                foreach (var p in r.EnumerateObject())
                    bytes[Convert.ToInt32(p.Name, 16)] = (byte)p.Value.GetInt32();
                var c = new EclCharacter(bytes, 0x199, CreatureLayout.Cok);
                all.Add(c);
                memory.Party.Members.Add(c);
            }
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), rng.Next,
                new EndActionsController(), new GridGeometry()) { Cok = true, Program = FightProgram.Cotab };
            var combats = k.GetProperty("combats").EnumerateArray().ToList();
            for (int i = 0; i < all.Count; i++)
            {
                fight.Record(all[i])[CombatRecord.Turned] = (byte)combats[i][0].GetInt32();
                fight.Record(all[i])[CombatRecord.TriedTurning] = (byte)combats[i][1].GetInt32();
            }
            var table = Convert.FromHexString(k.GetProperty("table").GetString()!);
            var log = new List<string>();
            CokTurnUndead.Run(fight, all[0], new TurnLog(fight, k, log, all, table));
            var o = k.GetProperty("out");
            var want = o.GetProperty("log").EnumerateArray().Select(v => v.GetString()!).ToList();
            if (!want.SequenceEqual(log))
                fails.Add($"case {n}: log [{string.Join(", ", log)}] != [{string.Join(", ", want)}]");
            if (rng.Seed != o.GetProperty("seed").GetUInt32())
                fails.Add($"case {n}: RandSeed");
            var cs = o.GetProperty("creatures").EnumerateArray().ToList();
            for (int i = 0; i < all.Count; i++)
            {
                var w = cs[i].EnumerateArray().Select(v => v.GetInt32()).ToArray();
                var rec = fight.Record(all[i]);
                if (all[i][FightRules.Status] != w[0] || all[i][FightRules.InPlay] != w[1]
                    || rec[CombatRecord.Turned] != w[2] || rec[CombatRecord.TriedTurning] != w[3])
                    fails.Add($"case {n}: creature {i}");
            }
            destroyed += want.Count(e => e.StartsWith("remove"));
            fled += want.Count(e => e.StartsWith("fled"));
            nothing += want.Contains("nothing") ? 1 : 0;
        }
        Assert.True(n >= 1000 && destroyed > 100 && fled > 100 && nothing > 100,
            $"{n} cases, {destroyed} destroyed, {fled} fled, {nothing} nothing");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}:\n" + string.Join("\n", fails.Take(10)));
    }
    /// <summary>The production glue (s220): on CoK's kit (<see cref="FightKit"/> wires <see cref="Fight.CokTurnTable"/>
    /// and the AI seams), the shipped cleric KAL (level 2) turns skeletons (row 1) with the real
    /// <see cref="CokTurnCalls"/>: the enemy search, the removal and <see cref="FightMoves.PutOutOfPlay"/>. Each
    /// affected skeleton ends out of play, destroyed (8) or fled (3).</summary>
    [CokFact]
    public void A_cok_cleric_turns_skeletons_through_the_kits_real_calls()
    {
        int affected = 0;
        for (uint seed = 1; seed <= 12; seed++)
        {
            var f = new CokFightFixture(monster: 26, count: 3, disk: 1, seed: seed);
            var fight = f.Create();
            Assert.NotNull(fight.CokTurnTable);
            var kal = f.Party[4];
            Assert.Equal(2, kal[0xF9]);
            CokTurnUndead.Run(fight, kal, fight.CokTurn);
            Assert.Equal(1, fight.Record(kal)[CombatRecord.TriedTurning]);
            foreach (var m in f.Monsters)
            {
                byte st = m[FightRules.Status];
                if (st == (byte)CreatureStatus.Gone || st == (byte)CreatureStatus.Fled)
                {
                    Assert.Equal(0, m[FightRules.InPlay]);
                    affected++;
                }
            }
        }
        Assert.True(affected > 0, "no skeleton was turned in 12 seeds");
    }
}
