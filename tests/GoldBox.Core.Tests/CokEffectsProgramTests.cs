using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK v1.2's effect dispatcher <c>tpov_00db:057c</c> (<see cref="EffectHandlers.CokClasses"/>), its magic resistance
/// <c>tpov_00db:04f3</c> and the ability recount <c>tpov_00db:1743</c> (<see cref="CokAbilities"/>) against the program
/// under unicorn (tools/scripts/cok_effects_oracle.py; private fixture tests/fixtures-private/cok/program-v1.2/effects.json,
/// 400 dispatcher cases, 800 ability cases).
/// </summary>
public class CokEffectsProgramTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "effects.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/cok/program-v1.2/effects.json";
        }
    }

    [OracleFact]
    public void Cok_dispatcher_lists_match_tpov_00db_057c()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0;
        foreach (var caseEl in doc.RootElement.GetProperty("classes").EnumerateArray())
        {
            int cls = caseEl.GetProperty("class").GetInt32();
            var ids = new List<int>();
            foreach (var entry in caseEl.GetProperty("log").EnumerateArray())
            {
                var arr = entry.EnumerateArray().ToArray();
                if (arr.Length >= 2 && arr[0].GetString() == "id")
                    ids.Add(arr[1].GetInt32());
            }
            var expected = EffectHandlers.CokClasses.TryGetValue(cls, out var l)
                ? l.Select(x => (int)x).ToArray()
                : Array.Empty<int>();
            bool eq = ids.Count == expected.Length && ids.SequenceEqual(expected);
            Assert.True(eq, $"case {n} class {cls}: want {string.Join(",", expected)} got {string.Join(",", ids)}");
            n++;
        }
        Assert.Equal(400, n);
    }

    [OracleFact]
    public void Cok_magic_resistance_matches_tpov_00db_04f3()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0;
        int resisted = 0;
        foreach (var caseEl in doc.RootElement.GetProperty("classes").EnumerateArray())
        {
            int cls = caseEl.GetProperty("class").GetInt32();
            if (cls != 6 && cls != 9) continue;
            string record = caseEl.GetProperty("record").GetString()!;
            byte level = (byte)caseEl.GetProperty("level").GetInt32();
            int dice = caseEl.GetProperty("dice").GetInt32();
            int rolls = 0;
            var fx = new EffectHandlers(_ => { rolls++; return (ushort)(dice - 1); })
            {
                Cok = true,
                Cotab = true,
                CasterLevel = _ => level
            };
            var c = new EclCharacter(Convert.FromHexString(record), 0x199, CreatureLayout.Cok);
            var f = new FightState();
            fx.Trigger(0, c, f);
            fx.Cells.PendingEffect = (byte)caseEl.GetProperty("effect").GetInt32();
            f.PendingDamage = (byte)caseEl.GetProperty("damage").GetInt32();
            f.DamageFlags = (byte)caseEl.GetProperty("flags").GetInt32();
            fx.Cells.Spell = (byte)caseEl.GetProperty("spell").GetInt32();
            fx.Trigger(cls, c, f);
            var afterArr = caseEl.GetProperty("after").EnumerateArray().ToArray();
            int after0 = afterArr[0].GetInt32();
            int after1 = afterArr[1].GetInt32();
            Assert.True(fx.Cells.PendingEffect == after0 && f.PendingDamage == after1,
                $"case {n} after mismatch");
            int diceLog = 0;
            foreach (var e in caseEl.GetProperty("log").EnumerateArray())
            {
                var arr = e.EnumerateArray().ToArray();
                if (arr.Length > 0 && arr[0].GetString() == "dice")
                    diceLog++;
            }
            Assert.Equal(diceLog, rolls);
            int effect = caseEl.GetProperty("effect").GetInt32();
            int damage = caseEl.GetProperty("damage").GetInt32();
            if (after0 != effect || after1 != damage) resisted++;
            n++;
        }
        Assert.True(n >= 150 && resisted >= 20, $"{n} cases {resisted} resisted");
    }

    [OracleFact]
    public void Cok_abilities_match_tpov_00db_1743()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        var classLevels = doc.RootElement.GetProperty("classLevels")
            .EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
        int n = 0, added = 0, removed = 0, fixedStored = 0, wideHp = 0;
        foreach (var caseEl in doc.RootElement.GetProperty("abilities").EnumerateArray())
        {
            string record = caseEl.GetProperty("record").GetString()!;
            string recordAfter = caseEl.GetProperty("record_after").GetString()!;
            int ability = caseEl.GetProperty("ability").GetInt32();
            var c = new EclCharacter(Convert.FromHexString(record), 0x199, CreatureLayout.Cok);
            foreach (var it in caseEl.GetProperty("items").EnumerateArray())
                c.Items.Add(Convert.FromHexString(it.GetString()!));
            foreach (var eff in caseEl.GetProperty("effects").EnumerateArray())
            {
                var arr = eff.EnumerateArray().ToArray();
                byte id = (byte)arr[0].GetInt32();
                byte val = (byte)arr[1].GetInt32();
                if (EffectHandlers.FindEffect(c, id) != null) continue;
                EffectHandlers.AddEffect(c, id, 0, val, false);
            }
            var want = c.Effects.Select(e => (byte[])e.Clone()).ToList();
            foreach (var entry in caseEl.GetProperty("log").EnumerateArray())
            {
                var arr = entry.EnumerateArray().ToArray();
                string cmd = arr[0].GetString()!;
                if (cmd == "remove")
                {
                    byte id = (byte)arr[1].GetInt32();
                    want.RemoveAll(w => w[0] == id);
                    removed++;
                }
                else if (cmd == "add")
                {
                    byte id = (byte)arr[1].GetInt32();
                    int minutes = arr[2].GetInt32();
                    byte value = (byte)arr[3].GetInt32();
                    int flag = arr[4].GetInt32();
                    var e = new byte[EclCharacter.EffectRecordSize];
                    e[0] = id;
                    e[1] = (byte)minutes;
                    e[2] = (byte)(minutes >> 8);
                    e[3] = value;
                    e[4] = (byte)(flag != 0 ? 1 : 0);
                    want.Add(e);
                    added++;
                }
            }
            var fixedRun = new EclCharacter((byte[])c.Record.Clone(), 0x199, CreatureLayout.Cok);
            foreach (var it in c.Items)
                fixedRun.Items.Add((byte[])it.Clone());
            foreach (var e in c.Effects)
                fixedRun.Effects.Add((byte[])e.Clone());
            var fx = new EffectHandlers(_ => 0) { Cok = true, Cotab = true };
            CokAbilities.Recalculate(ability, c, classLevels, fx, asProgram: true);
            CokAbilities.Recalculate(ability, fixedRun, classLevels, new EffectHandlers(_ => 0) { Cok = true, Cotab = true });
            var after = Convert.FromHexString(recordAfter);
            // The fixed path (original bug: Int / Wis never stored) differs only in the recounted ability's byte, and
            // only for Int and Wis; everything else is the program's (HP sums here stay under 256).
            Array.Copy(after, 0x143, fixedRun.Record, 0x143, 4);
            int abilityAt = ability is 1 or 2 ? c.OffsetOf(CreatureField.Abilities + ability) : -1;
            // Constitution: the fixed path moves the maximum HP by the difference (original bug, s235).
            // Max HP or the Constitution sum past 255: the program's bytes wrap, the fixed path keeps ints (no cap,
            // decision s220).
            byte conNow = fixedRun[CreatureField.Abilities + 4];
            bool wide = fixedRun.HpMax > 255 || fixedRun.Hp > 255 || (ability == 4
                && CokAbilities.ConstitutionHitPoints(fixedRun, conNow, classLevels)
                    != CokAbilities.ConstitutionHitPoints(fixedRun, conNow, classLevels, asProgram: true));
            if (wide)
                wideHp++;
            int hpAt = c.OffsetOf(CreatureField.Hp), hpMaxAt = c.OffsetOf(CreatureField.HpMax);
            for (int i = 0; i < after.Length; i++)
                if (i != abilityAt && !((wide || ability == 4) && (i == hpAt || i == hpMaxAt)))
                    Assert.True(fixedRun.Record[i] == after[i], $"case {n} ability {ability} (fixed path): diff at 0x{i:X2}");
            if (ability is 1 or 2 && fixedRun.Record[abilityAt] != after[abilityAt])
                fixedStored++;
            Array.Copy(after, 0x143, c.Record, 0x143, 4);
            bool equal = true;
            int diff = -1;
            for (int i = 0; i < c.Record.Length; i++)
            {
                if (c.Record[i] != after[i]) { equal = false; diff = i; break; }
            }
            if (!equal)
            {
                string msg = $"case {n} ability {ability}: first diff at 0x{diff:X2} want {after[diff]:X2} got {c.Record[diff]:X2}";
                Assert.True(false, msg);
            }
            Assert.True(c.Record.AsSpan().SequenceEqual(after));
            var afterEffects = c.Effects;
            Assert.Equal(want.Count, afterEffects.Count);
            for (int i = 0; i < want.Count; i++)
            {
                for (int j = 0; j < 5; j++)
                {
                    if (want[i][j] != afterEffects[i][j])
                    {
                        Assert.True(false, $"case {n} effect mismatch at {i} byte {j}");
                    }
                }
            }
            n++;
        }
        Assert.Equal(800, n);
        Assert.True(fixedStored >= 10 && wideHp >= 1, $"{fixedStored} Int / Wis recounts stored, {wideHp} wide HP cases");
        Assert.True(added >= 20 && removed >= 80, $"{added} adds, {removed} removals of effect 0x3E");
    }
}
