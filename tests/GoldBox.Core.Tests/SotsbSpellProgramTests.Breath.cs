using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

// The monsters' breath, effect handlers 0x53 / 0x68 (tpov_0113:61ae) with the cone tpov_0113:1910, against
// sotsb_cast_oracle.py's kind "breath" (docs/re/sotsb-spells.md section 12).
public sealed partial class SotsbSpellProgramTests
{
    /// <summary>The engine's call-outs with the target pick answered from the case, as the oracle traps DS:8A8E.</summary>
    private sealed class PickFromCase(ISotsbEffectCalls x, FightSpells spells, bool found, EclCharacter target,
        (int X, int Y) aim) : ISotsbEffectCalls
    {
        public bool Pick(EclCharacter c, byte spell, out EclCharacter? t)
        {
            t = null;
            if (!found)
                return false;
            spells.Targets.Clear();
            spells.Targets.Add(target);
            spells.Aim = aim;
            t = target;
            return true;
        }

        public IReadOnlyList<EclCharacter> Cone(EclCharacter c, int length, int width) => x.Cone(c, length, width);
        public bool Save(EclCharacter c, int type, int modifier) => x.Save(c, type, modifier);
        public void Remove(EclCharacter c, byte id, byte[]? node) => x.Remove(c, id, node);
        public void Status(EclCharacter c, byte status, string text) => x.Status(c, status, text);
        public void Add(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove) => x.Add(c, id, minutes, param, onRemove);
        public void AddWithMessage(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove, bool saved, bool negates,
            string text) => x.AddWithMessage(c, id, minutes, param, onRemove, saved, negates, text);
        public void Damage(EclCharacter c, int damage, byte reduction, bool saved) => x.Damage(c, damage, reduction, saved);
        public void Line(EclCharacter c, string text, int row, bool pause) => x.Line(c, text, row, pause);
        public void Message(EclCharacter c, string text, bool flag) => x.Message(c, text, flag);
        public void ClearMessage() => x.ClearMessage();
        public int Distance(EclCharacter a, EclCharacter b) => x.Distance(a, b);
        public void Recalculate(EclCharacter c) => x.Recalculate(c);
        public void Redisplay(EclCharacter c) => x.Redisplay(c);
        public void Teams() => x.Teams();
        public void CallHandler(byte id, EclCharacter c, byte[]? node, bool removed) => x.CallHandler(id, c, node, removed);
        public byte Roll(int count, int sides) => x.Roll(count, sides);
        public EclCharacter? NearestFoe(EclCharacter c) => x.NearestFoe(c);
        public void Missile(EclCharacter from, EclCharacter to, int picture) => x.Missile(from, to, picture);
        public int Direction(EclCharacter from, EclCharacter to) => x.Direction(from, to);
        public void Face(EclCharacter c, int direction) => x.Face(c, direction);
        public void Panel(EclCharacter c, bool current) => x.Panel(c, current);
        public bool Heal(EclCharacter c, byte amount, bool onlyBelowMaximum) => x.Heal(c, amount, onlyBelowMaximum);
        public void Healed(EclCharacter c) => x.Healed(c);
        public void LoseSpell(EclCharacter c, byte spell) => x.LoseSpell(c, spell);
    }

    /// <summary>Handler 0x53 / 0x68 on the case's carrier and record, the pick answered as the oracle's: records,
    /// effects (the param counted down), RandSeed, arena and bodies match the program's.</summary>
    [OracleFact]
    public void The_breath_handlers_match_tpov_0113_61ae()
    {
        var fails = new List<string>();
        int n = 0, breaths = 0, stale = 0;
        foreach (var k in Of("breath"))
        {
            var r = Build(k);
            var map = FightOn(k, r);
            r.Spells.CotabAsProgram = true; // the cone's listing as the program does it (Curse's sticky flag)
            r.Memory.Party.CurrentIndex = k.GetProperty("current").GetInt32();
            map.State!.RoundCounter = (byte)k.GetProperty("round").GetInt32();
            var p = k.GetProperty("pick");
            var target = r.All[p[1].GetInt32()];
            r.Effects.SotsbCalls = new PickFromCase(r.Effects.SotsbCalls, r.Spells, p[0].GetInt32() != 0, target,
                (p[2].GetInt32(), p[3].GetInt32()));
            var arenaBefore = (byte[])map.Arena.Bytes.Clone();
            var before = r.All.Select(c => (byte[])c.Record.Clone()).ToList();
            var evs = new List<string>();
            r.Effects.Event += (c, e) => evs.Add($"{r.All.IndexOf(c)}:{e}");
            r.Rng.Drawn = (n2, v2) => evs.Add($"R{n2}={v2}");
            var h = r.All[k.GetProperty("carrier").GetInt32()];
            var node = h.Effects[k.GetProperty("node").GetInt32()];
            r.Effects.CallHandler(node[0], h, node, false);
            // No creature on the cone's main line: the program's sides go by a direction byte it never set (Curse's
            // original bug, fixed in CotabCone by the main line's last step); such cases are not compared.
            if (r.Spells.Diagnostics.Any(d => d.Contains("no creature on its main line", StringComparison.Ordinal)))
            {
                stale++;
                continue;
            }
            if (evs.Any(e => e.EndsWith(":NonWeaponDamage", StringComparison.Ordinal)))
                breaths++;
            var res = k.GetProperty("result");
            string what = $"case {n} ({node[0]:X2})";
            var cs = res.GetProperty("creatures");
            for (int i = 0; i < r.All.Count; i++)
            {
                var want = (byte[])before[i].Clone();
                foreach (var ch in cs[i].GetProperty("changed").EnumerateArray())
                    want[ch[0].GetInt32()] = (byte)ch[1].GetInt32();
                var have = r.All[i].Record;
                var diff = Enumerable.Range(0, Rec).Where(j => !Pointer(j) && have[j] != want[j]).ToList();
                if (diff.Count > 0)
                    fails.Add($"{what}: creature {i} bytes " + string.Join(" ", diff.Take(6).Select(j => $"{j:X}:{have[j]:X2}/{want[j]:X2}")));
                string effects = string.Join(" ", r.All[i].Effects.Select(e => Convert.ToHexString(e, 0, 5).ToLowerInvariant()));
                string wantEffects = string.Join(" ", cs[i].GetProperty("effects").EnumerateArray().Select(e => e.GetString()));
                if (effects != wantEffects)
                    fails.Add($"{what}: creature {i} effects {effects} vs {wantEffects}");
            }
            foreach (var f in FightDifferences(res, r, map, arenaBefore))
                fails.Add($"{what}: {f}");
            if (r.Rng.Seed != res.GetProperty("seedAfter").GetUInt32())
                fails.Add($"{what}: seed " + string.Join(" | ", r.Effects.Diagnostics.Concat(r.Spells.Diagnostics)) +
                          " ev=" + string.Join(",", evs));
            n++;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differ\n" + string.Join("\n", fails.Take(40)));
        Assert.True(n >= 70 && breaths >= 20, $"only {n} cases, {breaths} breaths ({stale} not compared)");
    }
}
