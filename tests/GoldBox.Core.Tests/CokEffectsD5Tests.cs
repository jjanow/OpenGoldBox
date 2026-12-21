using System.Linq;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>CoK's acid pool handlers 70 (tpov_0065:2037) and 80 (tpov_0065:2cad) against the program
/// (tools/scripts/cok_effects_d5_oracle.py; docs/re/cok-effects.md section 2).</summary>
public class CokEffectsD5Tests
{
    private static readonly string? File_ = CokOracleTests.Find("effects_d5.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/effects_d5.json";
        }
    }

    // our text keys -> the program's words, only to line the two call logs up
    private static readonly Dictionary<string, string> Words = new()
    {
        [CokD5Texts.Acid] = "dissolves into acid!",
        [CokD5Texts.AcidGone] = "The acid drains away..",
    };

    private static int B(object o) => o is bool b ? (b ? 1 : 0) : Convert.ToInt32(o);

    private static CombatMap NewMap() => new(new CombatTables(new byte[66 * CombatTables.TerrainEntrySize], new byte[64],
        new byte[16], new byte[16], new byte[4], new byte[8], new byte[8], new byte[60]));

    private static CotabCloud Node(EclCharacter[] recs, JsonElement n)
    {
        var k = new CotabCloud
        {
            Caster = recs[n.GetProperty("owner").GetInt32()], Index = n.GetProperty("index").GetInt32(),
            X = (sbyte)(byte)n.GetProperty("x").GetInt32(), Y = (sbyte)(byte)n.GetProperty("y").GetInt32(),
        };
        var under = n.GetProperty("under").EnumerateArray().Select(u => (byte)u.GetInt32()).ToArray();
        var used = n.GetProperty("used").EnumerateArray().Select(u => u.GetInt32() != 0).ToArray();
        for (int i = 1; i <= 4; i++)
        {
            k.Under[i] = under[i - 1];
            k.Used[i] = used[i - 1];
        }
        return k;
    }

    [OracleFact]
    public void Acid_pool_handlers_match_the_program()
    {
        var root = JsonDocument.Parse(File.ReadAllText(File_!)).RootElement;
        int n = 0, worked = 0;
        foreach (var t in root.GetProperty("trials").EnumerateArray())
        {
            int id = t.GetProperty("id").GetInt32();
            bool removed = t.GetProperty("removed").GetInt32() == 1;
            var recs = t.GetProperty("recs").EnumerateArray()
                .Select(r => new EclCharacter(Convert.FromHexString(r.GetString()!), 0x199, CreatureLayout.Cok)).ToArray();
            var c = recs[0];
            var outObj = t.GetProperty("out");
            var dice = new Queue<int>(t.GetProperty("dice").EnumerateArray().Select(x => x[2].GetInt32()));
            var map = NewMap();
            var arena = Convert.FromHexString(t.GetProperty("arena").GetString()!);
            arena.CopyTo(map.Arena.Bytes, 0);
            var pos = t.GetProperty("pos").EnumerateArray().Select(x => x.GetInt32()).ToArray();
            map.SlotCount = 2;
            map.SetSlotCreature(1, c);
            map.SetSlotPosition(1, pos[0], pos[1]);
            map.SetSlotSize(1, 1);
            foreach (var bd in t.GetProperty("bodies").EnumerateArray())
                map.Bodies.Add(bd.GetProperty("who").ValueKind == JsonValueKind.Null ? null
                    : new CombatMap.Body(recs[bd.GetProperty("who").GetInt32()], bd.GetProperty("x").GetInt32(),
                        bd.GetProperty("y").GetInt32(), (byte)bd.GetProperty("under").GetInt32()));
            var fx = new EffectHandlers(_ => (ushort)(dice.Dequeue() - 1))
            {
                Cotab = true,
                Cok = true,
                InCombat = true,
                CurrentCharacter = () => recs[1],
                List = () => recs,
                Geometry = map,
            };
            foreach (var k in t.GetProperty("clouds").EnumerateArray())
                fx.CotabClouds.Add(Node(recs, k));
            foreach (var k in t.GetProperty("pools").EnumerateArray())
            {
                var p = Node(recs, k);
                p.Used[1] = true;
                fx.CokPools.Add(p);
            }
            var got = new List<string>();
            fx.CokD4Trace = (name, who, a) =>
            {
                int w = who is null ? -1 : Array.IndexOf(recs, who);
                got.Add(name switch
                {
                    "add1285" => $"add1285 {w} {B(a[0])} {B(a[1])} {B(a[2])} {B(a[3])}",
                    "line" => $"line {w} {Words[(string)a[0]]} {B(a[1])} {B(a[2])}",
                    "message" => $"message {Words[(string)a[0]]}",
                    _ => name,
                });
            };
            byte[] node = Convert.FromHexString(t.GetProperty("node").GetString()!);

            fx.CallHandler((byte)id, c, node, removed);

            var want = outObj.GetProperty("calls").EnumerateArray().Select(x => x.EnumerateArray().ToArray())
                .Where(x => x[0].GetString() is not ("redraw" or "free"))
                .Select(x => string.Join(' ', x.Select(e => e.ValueKind == JsonValueKind.String ? e.GetString() : e.ToString())))
                .ToList();
            Assert.True(want.SequenceEqual(got),
                $"trial {n} id {id}: calls\n want {string.Join(" | ", want)}\n got  {string.Join(" | ", got)}");
            var exp = arena.ToArray();
            foreach (var cell in outObj.GetProperty("cells").EnumerateArray())
                exp[CombatArena.HeaderSize + cell[1].GetInt32() * CombatArena.Width + cell[0].GetInt32()] = (byte)cell[2].GetInt32();
            Assert.True(exp.AsSpan(CombatArena.HeaderSize).SequenceEqual(map.Arena.Bytes.AsSpan(CombatArena.HeaderSize)),
                $"trial {n} id {id}: arena " + string.Join(",", Enumerable.Range(CombatArena.HeaderSize, exp.Length - CombatArena.HeaderSize)
                    .Where(k => exp[k] != map.Arena.Bytes[k]).Select(k => $"{(k - 7) % 50},{(k - 7) / 50}:{exp[k]:X}/{map.Arena.Bytes[k]:X}")));
            var wantPools = outObj.GetProperty("pools").EnumerateArray()
                .Select(p => string.Join(' ', p.EnumerateArray().Select(e => e.GetInt32()))).ToList();
            var gotPools = fx.CokPools.Select(p => $"{Array.IndexOf(recs, p.Caster)} {p.Index} {(byte)p.X} {(byte)p.Y} {p.Under[1]}").ToList();
            Assert.True(wantPools.SequenceEqual(gotPools),
                $"trial {n} id {id}: pools\n want {string.Join(" | ", wantPools)}\n got  {string.Join(" | ", gotPools)}");
            if (got.Count > 0)
                worked++;
            n++;
        }
        Assert.Equal(300, n);
        Assert.True(worked > 100, $"only {worked} trials did anything");
    }

    [Fact]
    public void Pool_on_a_body_keeps_the_body_terrain()
    {
        // Original bug, fixed (docs/re/original-bugs.md "CoK acid pool on a body"): the program compares the bodies
        // with DS:710F / 7110 plus a direction indexed by a never-written local; here the pool's own square
        var c = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
        var other = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
        var map = NewMap();
        map.SlotCount = 2;
        map.SetSlotCreature(1, c);
        map.SetSlotPosition(1, 10, 6);
        map.Arena[10, 6] = 0x1F;
        map.Bodies.Add(new CombatMap.Body(other, 10, 6, 0x05));
        var fx = new EffectHandlers(_ => 2) { Cotab = true, Cok = true, InCombat = true, List = () => [c], Geometry = map };

        fx.CallHandler(70, c, null, false);

        Assert.Equal(EffectHandlers.CokPoolType, map.Arena[10, 6]);
        var pool = Assert.Single(fx.CokPools);
        Assert.Equal(0x05, pool.Under[1]);
        Assert.NotNull(EffectHandlers.FindEffect(c, EffectHandlers.CokPoolEffect));

        map.Bodies.Clear(); // the body gone, the pool going gives back the ground under it
        fx.CallHandler(80, c, [0, 0, 0, 0], true);
        Assert.Equal(0x05, map.Arena[10, 6]);
        Assert.Empty(fx.CokPools);
    }
}
