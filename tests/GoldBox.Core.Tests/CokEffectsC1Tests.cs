using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

// CoK effect handlers 73, 74, 75 (tpov_0065:2665, 26a5, 26bf; docs/re/cok-effects.md section 2) against
// tools/scripts/cok_effects_c1_oracle.py.
public class CokEffectsC1Tests
{
    private static readonly string? File_ = CokOracleTests.Find("effects_c1.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/effects_c1.json";
        }
    }

    [OracleFact]
    public void C1_handlers_match_the_program()
    {
        var root = JsonDocument.Parse(File.ReadAllText(File_!)).RootElement;
        int n = 0, bonus = 0;
        foreach (var t in root.GetProperty("trials").EnumerateArray())
        {
            int id = t.GetProperty("id").GetInt32();
            int removed = t.GetProperty("removed").GetInt32();
            int fight = t.GetProperty("fight").GetInt32();
            int roll = t.GetProperty("roll").GetInt32();
            var recs = t.GetProperty("recs").EnumerateArray()
                .Select(r => new EclCharacter(Convert.FromHexString(r.GetString()!), 0x199, CreatureLayout.Cok)).ToArray();
            var (c, cur, other) = (recs[0], recs[1], recs[2]);

            var dice = new List<int>();
            var fx = new EffectHandlers(sides => { dice.Add(sides); return (ushort)(roll - 1); })
            {
                Cotab = true,
                Cok = true,
                InCombat = fight == 5,
                CurrentCharacter = () => cur,
            };
            var lines = new List<(string? Text, int Row, bool Pause)>();
            fx.Event += (who, e) =>
            {
                if (e == EffectEvent.HandlerLine)
                {
                    Assert.Same(c, who);
                    lines.Add((fx.EffectText, fx.EffectRow, fx.EffectPause));
                }
            };
            var f = new FightState();
            fx.PodUseFightState(f);
            f.Record(c).Other = other;

            byte[] cells = Convert.FromHexString(t.GetProperty("cells").GetString()!);
            fx.Cells.SaveRoll = cells[0];
            fx.Cells.PendingEffect = cells[1];
            f.PendingDamage = cells[2];
            f.DamageFlags = cells[3];
            f.AttackRoll = unchecked((sbyte)cells[0x0D]);
            byte[] node = Convert.FromHexString(t.GetProperty("node").GetString()!);
            var before = recs.Select(r => r.Record.ToArray()).ToArray();

            fx.CallHandler((byte)id, c, node, removed == 1);

            var o = t.GetProperty("out");
            byte[] want = (byte[])cells.Clone();
            foreach (var p in o.GetProperty("ds").EnumerateArray())
            {
                int k = p[0].GetInt32() - 0x6B2E;
                // only the cells Core models here: SaveRoll, PendingEffect, PendingDamage, DamageFlags, AttackRoll, Other
                Assert.True(k is 0 or 1 or 2 or 3 or 0x0D or (>= 0x11 and <= 0x14), $"trial {n} id {id} DS:{p[0].GetInt32():X4}");
                want[k] = (byte)p[1].GetInt32();
            }
            string at = $"trial {n} id {id}";
            Assert.True(want[0] == fx.Cells.SaveRoll, $"{at} SaveRoll");
            Assert.True(want[1] == fx.Cells.PendingEffect, $"{at} PendingEffect");
            Assert.True(want[2] == f.PendingDamage, $"{at} PendingDamage");
            Assert.True(want[3] == f.DamageFlags, $"{at} DamageFlags");
            Assert.True(want[0x0D] == (byte)f.AttackRoll, $"{at} AttackRoll");
            if (id == 75)
                Assert.True(ReferenceEquals(fx.Cells.Other, other), $"{at} Cells.Other");

            // the records: only the combat pointer c+0x183 (written after placing) may differ
            var recsOut = o.GetProperty("recs").EnumerateArray().ToArray();
            for (int i = 0; i < 3; i++)
            {
                byte[] exp = (byte[])before[i].Clone();
                foreach (var pair in recsOut[i].EnumerateArray())
                    exp[pair[0].GetInt32()] = (byte)pair[1].GetInt32();
                for (int k = 0; k < exp.Length; k++)
                    if (!(i == 0 && k >= 0x183 && k <= 0x186) && exp[k] != recs[i].Record[k])
                        Assert.Fail($"{at} rec {i} +0x{k:X}");
            }

            var calls = o.GetProperty("calls").EnumerateArray().Select(x => x.EnumerateArray().ToArray()).ToList();
            var progDice = calls.Where(x => x[0].GetString() == "dice").Select(x => x[1].GetInt32()).ToList();
            Assert.True(progDice.SequenceEqual(dice), $"{at} dice");
            Assert.True(calls.All(x => x[0].GetString() == "dice" && x[2].GetInt32() == 1 || x[0].GetString() != "dice"), $"{at} dice count");
            var progLines = calls.Where(x => x[0].GetString() == "line").ToList();
            Assert.True(progLines.Count == lines.Count, $"{at} lines");
            for (int k = 0; k < lines.Count; k++)
            {
                Assert.Equal(progLines[k][2].GetInt32(), lines[k].Row);
                Assert.Equal(progLines[k][1].GetInt32() != 0, lines[k].Pause);
                Assert.Equal(EffectTexts.CotabUnaffected, lines[k].Text);
            }
            Assert.DoesNotContain(calls, x => x[0].GetString() is "status" or "message");
            // id 74: the program calls the spell routine table entry 41 on a 1; Core's call needs the fight's
            // spells, which this host has not (diagnosed and skipped)
            bool entry41 = calls.Any(x => x[0].GetString() == "table41");
            Assert.True(entry41 == (id == 74 && roll == 1), $"{at} table41");
            if (id == 74)
                Assert.True(entry41 == fx.Diagnostics.Any(d => d.Contains("handler 74")), $"{at} 74 diagnosed");
            if (id == 75 && dice.Count == 1 && f.PendingDamage != (byte)(roll * 3 + 4))
                bonus++;
            n++;
        }
        Assert.Equal(120, n);
        Assert.True(bonus > 0, "no trial had a Strength damage bonus");
    }
}
