using System.Linq;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>CoK handlers of group D4 (ids 4, 72, 77, 79, 82; docs/re/cok-effects.md section 2) and tpov_00ba:575d
/// against the program (tools/scripts/cok_effects_d4_oracle.py).</summary>
public class CokEffectsD4Tests
{
    private static readonly string? File_ = CokOracleTests.Find("effects_d4.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/effects_d4.json";
        }
    }

    // our text keys -> the program's words, only to line the two call logs up
    private static readonly Dictionary<string, string> Words = new()
    {
        [CokD4Texts.Terrified] = "is terrified",
        [CokD4Texts.Afraid] = "is afraid",
        [CokD4Texts.Stench] = "emits an evil stench",
        [CokD4Texts.EnergyBolt] = "Fires An Energy Bolt!",
        [EffectTexts.Affected] = "is affected",
        [EffectTexts.Blind] = "is blinded",
        [EffectTexts.CotabGoesBerzerk] = "goes berserk",
        [EffectTexts.CotabBreathes] = "Breathes!",
    };

    private static int B(object o) => o is bool b ? (b ? 1 : 0) : Convert.ToInt32(o);

    [OracleFact]
    public void D4_handlers_match_the_program()
    {
        var root = JsonDocument.Parse(File.ReadAllText(File_!)).RootElement;
        int n = 0;
        foreach (var t in root.GetProperty("trials").EnumerateArray())
        {
            int id = t.GetProperty("id").GetInt32();
            bool removed = t.GetProperty("removed").GetInt32() == 1;
            var recs = t.GetProperty("recs").EnumerateArray()
                .Select(r => new EclCharacter(Convert.FromHexString(r.GetString()!), 0x199, CreatureLayout.Cok)).ToArray();
            var before = recs.Select(r => r.Record.ToArray()).ToArray();
            var c = recs[0];
            var outObj = t.GetProperty("out");
            var calls = outObj.GetProperty("calls").EnumerateArray().Select(x => x.EnumerateArray().ToArray()).ToList();

            // the program's answers: saves (d20: 20 passes, 1 fails), then dice in order
            var saves = new Queue<int>(calls.Where(x => x[0].GetString() == "save").Select(x => x[4].GetInt32()));
            var dice = new Queue<int>(t.GetProperty("dice").EnumerateArray().Select(x => x[3].GetInt32()));
            var fx = new EffectHandlers(sides => sides == 20
                ? (ushort)(saves.Dequeue() == 1 ? 19 : 0)
                : (ushort)(dice.Dequeue() - 1))
            {
                Cotab = true,
                Cok = true,
                InCombat = t.GetProperty("fight").GetInt32() == 5,
                CurrentCharacter = () => recs[1],
                List = () => recs,
                CokFaithfulStenchOnCarrier = true,
            };
            var f = new FightState { RoundCounter = (byte)t.GetProperty("round").GetInt32() };
            fx.PodUseFightState(f);
            var combat = t.GetProperty("combat").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)).ToArray();
            for (int i = 0; i < recs.Length; i++)
            {
                f.Record(recs[i])[1] = combat[i][1];
                f.Record(recs[i])[0x10] = combat[i][0x10];
            }
            foreach (var h in t.GetProperty("has").EnumerateArray())
                EffectHandlers.AddEffect(recs[h[0].GetInt32()], (byte)h[1].GetInt32(), 0, 0, false);

            var listed = t.GetProperty("listed").EnumerateArray().Select(x => recs[x.GetInt32()]).ToList();
            fx.CokAround = _ => listed;
            fx.CokFar = _ => listed;
            fx.CokD4DamageTraced = true;
            var picks = t.GetProperty("picks").EnumerateArray().Select(p => p.EnumerateArray().ToArray()).ToArray();
            int pi = 0;
            fx.CokPick = _ =>
            {
                var p = picks[Math.Min(pi++, picks.Length - 1)];
                return (p[0].ValueKind == JsonValueKind.Null ? null : recs[p[0].GetInt32()], p[1].GetInt32() != 0);
            };
            var got = new List<string>();
            fx.CokD4Trace = (name, who, a) =>
            {
                int w = who is null ? -1 : Array.IndexOf(recs, who);
                got.Add(name switch
                {
                    "save" => $"save {w} {B(a[0])} {B(a[1])} {B(a[2])}",
                    "damage" => $"damage {w} {B(a[0])} {B(a[1])} {B(a[2])}",
                    "add" => $"add {w} {B(a[0])} {B(a[1])} {B(a[2])} {B(a[3])} {B(a[4])} {B(a[5])} {Words[(string)a[6]]}",
                    "add1285" => $"add1285 {w} {B(a[0])} {B(a[1])} {B(a[2])} {B(a[3])}",
                    "line" => $"line {w} {Words[(string)a[0]]} {B(a[1])} {B(a[2])}",
                    "message" => $"message {w} {Words[(string)a[0]]}",
                    "end" => $"end {w}",
                    "pick" => $"pick {B(a[0])} {B(a[1])}",
                    _ => name,
                });
            };
            byte[] node = Convert.FromHexString(t.GetProperty("node").GetString()!);

            fx.CallHandler((byte)id, c, node, removed);

            var want = calls.Where(x => x[0].GetString() is not ("search" or "drop")).Select(x =>
            {
                var s = x.Select(e => e.ValueKind == JsonValueKind.String ? e.GetString() : e.ToString()).ToArray();
                return s[0] switch
                {
                    "save" => string.Join(' ', s[..4]) + " " + s[4],
                    "pick" => string.Join(' ', s[..3]),
                    _ => string.Join(' ', s),
                };
            }).ToList();
            Assert.True(want.SequenceEqual(got),
                $"trial {n} id {id}: calls\n want {string.Join(" | ", want)}\n got  {string.Join(" | ", got)}");

            for (int i = 0; i < recs.Length; i++)
            {
                var exp = before[i].ToArray();
                foreach (var p in outObj.GetProperty("recs")[i].EnumerateArray())
                    exp[p[0].GetInt32()] = (byte)p[1].GetInt32();
                Assert.True(exp.AsSpan(0, 0x17F).SequenceEqual(recs[i].Record.AsSpan(0, 0x17F))
                            && exp.AsSpan(0x187).SequenceEqual(recs[i].Record.AsSpan(0x187, exp.Length - 0x187)),
                    $"trial {n} id {id} record {i}: " + string.Join(",", Enumerable.Range(0, exp.Length)
                        .Where(k => exp[k] != recs[i].Record[k]).Select(k => $"{k:X}:{exp[k]:X}/{recs[i].Record[k]:X}")));
                var oc = outObj.GetProperty("combat")[i];
                var r = f.Record(recs[i]);
                int? other = r.Other is null ? null : Array.IndexOf(recs, r.Other);
                int? wantOther = oc[0].ValueKind == JsonValueKind.Null ? null : oc[0].GetInt32();
                Assert.True(wantOther == other, $"trial {n} id {id} combat {i} Other {wantOther} vs {other}");
                Assert.True(oc[1].GetInt32() == r[1] && oc[2].GetInt32() == r[0x10], $"trial {n} id {id} combat {i} bytes");
            }
            Assert.Equal(outObj.GetProperty("node").GetString()!, Convert.ToHexString(node).ToLowerInvariant()[..32]);
            n++;
        }
        Assert.Equal(440, n);
    }

    [OracleFact]
    public void Scroll_spell_removal_matches_575d()
    {
        var root = JsonDocument.Parse(File.ReadAllText(File_!)).RootElement;
        int n = 0;
        foreach (var s in root.GetProperty("scrolls").EnumerateArray())
        {
            var user = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
            byte[] item = Convert.FromHexString(s.GetProperty("item").GetString()!);
            user.Items.Add(item);
            FightSpells.RemoveScrollSpell(user, item, s.GetProperty("spell").GetInt32());
            var o = s.GetProperty("out");
            Assert.Equal(o.GetProperty("item").GetString()!, Convert.ToHexString(item).ToLowerInvariant());
            Assert.Equal(o.GetProperty("calls").GetArrayLength() == 1, !user.Items.Contains(item));
            n++;
        }
        Assert.Equal(80, n);
    }

    [Fact]
    public void Stench_marks_the_victim_not_the_carrier()
    {
        // tpov_0065:2b5f gives the attack penalty (0x76) to the carrier although the save and the message are the
        // victim's (docs/re/original-bugs.md); ours gives it to the victim
        var c = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
        var v = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
        v.Record[0x18A] = 1;
        var fx = new EffectHandlers(_ => 0) { Cotab = true, Cok = true, InCombat = true, CurrentCharacter = () => c };
        fx.PodUseFightState(new FightState());
        fx.CokAround = _ => [c, v];
        fx.CallHandler(79, c, new byte[16], false);
        Assert.Contains(v.Effects, e => e[0] == 0x76);
        Assert.DoesNotContain(c.Effects, e => e[0] == 0x76);
    }
}
