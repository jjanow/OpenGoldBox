using System.Linq;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

public class CokEffectsD2Tests
{
    private static readonly string? File_ = CokOracleTests.Find("effects_d2.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/effects_d2.json";
        }
    }

    [OracleFact]
    public void D2_handlers_match_the_program()
    {
        var root = JsonDocument.Parse(File.ReadAllText(File_!)).RootElement;
        int n = 0;
        foreach (var t in root.GetProperty("trials").EnumerateArray())
        {
            int id = t.GetProperty("id").GetInt32();
            int removed = t.GetProperty("removed").GetInt32();
            int fight = t.GetProperty("fight").GetInt32();
            int save = t.GetProperty("save").GetInt32();

            var recsHex = t.GetProperty("recs").EnumerateArray().Select(r => r.GetString()!).ToArray();
            var recs = recsHex.Select(h => new EclCharacter(Convert.FromHexString(h), 0x199, CreatureLayout.Cok)).ToArray();
            var c = recs[0];
            var cur = recs[1];
            var other = recs[2];

            var fx = new EffectHandlers(_ => save == 1 ? (ushort)19 : (ushort)0)
            {
                Cotab = true,
                Cok = true,
                InCombat = fight == 5,
                CurrentCharacter = () => cur,
                CokFaithfulConResidue = 0xEE, // the oracle's stack residue (original bug, the program's way)
                CokFaithfulLevelDivide = true,
            };
            var f = new FightState();
            fx.PodUseFightState(f);
            f.Record(c).Other = other;

            byte[] combat = Convert.FromHexString(t.GetProperty("combat").GetString()!);
            f.Record(c)[0x10] = combat[0x10];

            byte[] cells = Convert.FromHexString(t.GetProperty("cells").GetString()!);
            fx.Cells.SaveRoll = cells[0];
            f.PendingDamage = cells[2];
            f.DamageFlags = cells[3];
            f.AttackRoll = unchecked((sbyte)cells[0x0D]);
            fx.Cells.SaveType = cells[0x15];

            byte[] node = Convert.FromHexString(t.GetProperty("node").GetString()!);
            if (id == 120 && removed == 1)
            {
                c.Effects.Add(new byte[] { node[0x3D], 0, 0, 0, 0, 0, 0, 0, 0 });
            }

            var before = recs.Select(r => r.Record.ToArray()).ToArray();
            int effBeforeC = c.Effects.Count;
            int effBeforeOther = other.Effects.Count;

            fx.CallHandler((byte)id, c, node, removed == 1);

            var outObj = t.GetProperty("out");
            var dsPairs = outObj.GetProperty("ds").EnumerateArray()
                .Select(p => new { offset = p[0].GetInt32(), val = (byte)p[1].GetInt32() }).ToArray();
            byte[] expectedCells = (byte[])cells.Clone();
            foreach (var p in dsPairs)
            {
                int idx = p.offset - 0x6B2E;
                if (idx >= 0 && idx < expectedCells.Length)
                    expectedCells[idx] = p.val;
            }
            Assert.True(expectedCells[2] == f.PendingDamage, $"trial {n} id {id} PendingDamage");
            Assert.True((byte)expectedCells[0x0D] == (byte)f.AttackRoll, $"trial {n} id {id} AttackRoll");

            var callsEnum = outObj.GetProperty("calls").EnumerateArray();
            var calls = callsEnum.Select(call => call.EnumerateArray().ToArray()).ToList();
            bool hasSave = calls.Any(call => call.Length > 0 && call[0].GetString() == "save");
            if (!hasSave)
            {
                Assert.True(expectedCells[0] == fx.Cells.SaveRoll, $"trial {n} id {id} SaveRoll");
            }
            bool touchesOtherRange = dsPairs.Any(p => p.offset >= 0x6B3F && p.offset <= 0x6B42);
            if (touchesOtherRange)
            {
                Assert.True(ReferenceEquals(fx.Cells.Other, other), $"trial {n} id {id} Cells.Other");
            }

            var recsOut = outObj.GetProperty("recs").EnumerateArray().ToArray();
            foreach (int i in new[] { 0, 2 })
            {
                byte[] expectedRec = (byte[])before[i].Clone();
                foreach (var pair in recsOut[i].EnumerateArray())
                {
                    int offset = pair[0].GetInt32();
                    byte val = (byte)pair[1].GetInt32();
                    if (offset >= 0x183 && offset <= 0x186) continue;
                    if (offset >= 0 && offset < expectedRec.Length)
                        expectedRec[offset] = val;
                }
                bool skipRecord = i == 2 && calls.Any(call => call.Length > 0 && call[0].GetString() == "status");
                if (skipRecord) continue;
                for (int k = 0; k < expectedRec.Length; k++)
                {
                    if (k >= 0x183 && k <= 0x186) continue;
                    if (expectedRec[k] != recs[i].Record[k])
                        Assert.Fail($"trial {n} id {id} rec {i} +0x{k:X}");
                }
            }

            int addsFor0 = 0, addsFor2 = 0;
            foreach (var call in calls)
            {
                string name = call[0].GetString()!;
                if (name == "add")
                {
                    int who = call[1].GetInt32();
                    int effId = call[2].GetInt32();
                    int minutes = call[3].GetInt32();
                    int param = call[4].GetInt32();
                    int onRemove = call[5].GetInt32();
                    if (who == 0) addsFor0++;
                    else if (who == 2) addsFor2++;
                    var target = who == 0 ? c : who == 2 ? other : null;
                    if (target != null)
                    {
                        bool found = target.Effects.Any(e => e.Length > 0 && e[0] == effId
                            && ((e[1] | (e[2] << 8)) == minutes)
                            && e[3] == param && e[4] == onRemove);
                        Assert.True(found, $"trial {n} id {id} add not found who {who}");
                    }
                }
                else if (name == "remove")
                {
                    Assert.True(!c.Effects.Any(e => e.Length > 0 && e[0] == node[0x3D]), $"trial {n} id {id} remove");
                }
                else if (name == "status")
                {
                    int status = call[3].GetInt32();
                    Assert.True(other.Record[0x188] == status, $"trial {n} id {id} status");
                }
            }
            int removes = calls.Count(call => call[0].GetString() == "remove");
            Assert.True(c.Effects.Count == effBeforeC + addsFor0 - removes, $"trial {n} id {id} c effects count");
            Assert.True(other.Effects.Count == effBeforeOther + addsFor2, $"trial {n} id {id} other effects count");

            if (id == 111)
            {
                byte[] outCombat = Convert.FromHexString(outObj.GetProperty("combat").GetString()!);
                Assert.True(outCombat[0x10] == f.Record(c)[0x10], $"trial {n} id {id} combat 0x10");
            }

            n++;
        }
        Assert.True(n >= 200);
    }

    // Original bugs, fixed (docs/re/original-bugs.md, CoK effect handlers D2): id 94's Constitution outside 4..20 and
    // id 110's negative level sum.
    [Theory]
    [InlineData(2, 0, 0)]
    [InlineData(22, 0, 5)]
    [InlineData(22, 0xEE, 0xEE)]
    public void Con_bonus_outside_the_table_is_fixed(byte con, byte residue, byte add)
    {
        var c = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
        c[0x19] = con;
        var fx = new EffectHandlers(_ => 0)
        {
            Cotab = true, Cok = true, CokFaithfulConResidue = residue == 0 ? null : residue,
        };
        fx.Cells.SaveRoll = 10;
        fx.Cells.SaveType = 2;
        fx.CallHandler(94, c, new byte[0x40], false);
        Assert.Equal((byte)(10 + add), fx.Cells.SaveRoll);
    }

    [Fact]
    public void Negative_level_sum_divides_signed()
    {
        var c = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
        c[0x100] = 0xF0; // -16
        new EffectHandlers(_ => 0) { Cotab = true, Cok = true }.CallHandler(110, c, new byte[0x40], true);
        Assert.Equal(unchecked((byte)(-17 / 5 + 1)), c[0x5F]);
        Assert.Throws<DivideByZeroException>(() => new EffectHandlers(_ => 0)
        {
            Cotab = true, Cok = true, CokFaithfulLevelDivide = true,
        }.CallHandler(110, c, new byte[0x40], true));
    }
}
