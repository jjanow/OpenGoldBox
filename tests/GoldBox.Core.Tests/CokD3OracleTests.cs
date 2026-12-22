using System.Reflection;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// Lane s221-D3's routines against the program under emulation (private fixture <c>cok/program-v1.2/d3.json</c>,
/// <c>tools/scripts/cok_d3_oracle.py</c>): the heal <c>tpov_00db:21ea</c> (<see cref="EffectHandlers.CokRestoreHitPoints"/>)
/// and the spell routines <c>tpov_00ba:20f8</c>, <c>:2877</c>, <c>:418e</c>, <c>:42f3</c> and <c>:2616</c> with CoK's
/// hold loop <c>:1cbd</c> (<see cref="FightSpells"/> through <see cref="FightSpells.Routine"/>): the resolution's
/// arguments, the handler calls, the unaffected line, the saves drawn and the effects added.
/// </summary>
public class CokD3OracleTests
{
    private static readonly string? File_ = CokOracleTests.Find("d3.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/d3.json";
        }
    }

    public sealed class OracleTheoryAttribute : TheoryAttribute
    {
        public OracleTheoryAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/d3.json";
        }
    }

    private const int Rec = 0x199, Status = 0x188, InPlay = 0x189, Hostile = 0x18A, Race = 0x5A;

    private static IEnumerable<JsonElement> Trials(string part) =>
        JsonDocument.Parse(File.ReadAllText(File_!)).RootElement.GetProperty("trials").EnumerateArray()
            .Where(t => t.GetProperty("part").GetString() == part);

    private static int I(JsonElement e, string name) => e.GetProperty(name).GetInt32();

    private static EclCharacter Cok() => new(new byte[Rec], Rec, CreatureLayout.Cok);

    /// <summary>tpov_00db:21ea: the answer, status and in play as the program; HP as the program unless the byte sum
    /// passes 255 (the program wraps, the port does not: docs/re/original-bugs.md "CoK heal byte wrap").</summary>
    [OracleFact]
    public void Heal_matches_the_program()
    {
        int n = 0, healed = 0, wrapped = 0;
        foreach (var t in Trials("heal"))
        {
            var c = Cok();
            c[Status] = (byte)I(t, "status");
            c[InPlay] = (byte)I(t, "inplay");
            c.HpMax = I(t, "hpmax");
            c.Hp = I(t, "hp");
            var fx = new EffectHandlers(_ => 0) { Cotab = true, Cok = true, InCombat = I(t, "fight") == 5 };
            bool got = fx.CokRestoreHitPoints(c, I(t, "amount"), I(t, "flag") != 0);
            var ch = t.GetProperty("rec").EnumerateArray().ToDictionary(p => p[0].GetInt32(), p => p[1].GetInt32());
            string what = $"heal {t}";
            Assert.True((I(t, "al") != 0) == got, what);
            Assert.True(ch.GetValueOrDefault(Status, I(t, "status")) == c[Status], what);
            Assert.True(ch.GetValueOrDefault(InPlay, I(t, "inplay")) == c[InPlay], what);
            int programHp = ch.GetValueOrDefault(0x197, I(t, "hp"));
            int sum = I(t, "hp") + I(t, "amount");
            if (got && sum > 0xFF)
            {
                Assert.True(programHp == Math.Min(sum & 0xFF, I(t, "hpmax")), what); // the wrap, as read
                Assert.True(Math.Min(sum, I(t, "hpmax")) == c.Hp, what);              // the fix
                wrapped++;
            }
            else
                Assert.True(programHp == c.Hp, what);
            n++;
            healed += got ? 1 : 0;
        }
        Assert.True(n >= 150 && healed >= 50 && wrapped >= 1, $"{n} trials, {healed} healed, {wrapped} wrapped");
    }

    private sealed record Seen(List<int[]> Resolves, List<int[]> Handlers, List<int> Unaffected, int Drawn, int Saves,
        List<EclCharacter> Recs, FightSpells Spells);

    private static Seen Run(JsonElement t)
    {
        string routine = t.GetProperty("routine").GetString()!;
        int spell = I(t, "spell"), n = I(t, "n");
        var recs = t.GetProperty("recs").EnumerateArray().Select(j =>
        {
            var r = Cok();
            r[0x13F] = (byte)I(j, "type");
            r[0xCF] = (byte)I(j, "size");
            r[Race] = (byte)I(j, "race");
            r[Hostile] = (byte)I(j, "hostile");
            r[InPlay] = 1;
            r.HpMax = 40;
            r.Hp = 40;
            return r;
        }).ToList();
        var caster = recs[0];
        var log = t.GetProperty("log").EnumerateArray().ToList();
        // the saves the program drew, in order: saved → a 20, failed → a 1 (the scripted answers of tpov_00db:113a)
        var saves = new Queue<int>(log.Where(l => l[0].GetString() == "save").Select(l => l[4].GetInt32() != 0 ? 19 : 0));
        int savesWanted = saves.Count, drawn = 0;
        ushort Next(ushort sides)
        {
            if (sides != 20)
                return 0;
            drawn++;
            return (ushort)(saves.Count > 0 ? saves.Dequeue() : 0);
        }
        var table = SpellInfo.From(Convert.FromHexString(t.GetProperty("table").GetString()!));
        if (routine is "20f8" or "2877" or "418e")
            table = table with { Save = 0, Effect = 0 }; // the resolution is trapped in the oracle: its arguments only
        var fx = new EffectHandlers(Next) { Cotab = true, Cok = true, CurrentCharacter = () => caster, List = () => recs };
        var spells = new FightSpells(new SpellTable(new Dictionary<int, SpellInfo> { [spell] = table }, 108), fx, Next)
        {
            Cotab = true, Cok = true, CotabAsProgram = true,
        };
        var scratch = (FightState)typeof(FightSpells).GetField("_scratch", BindingFlags.NonPublic | BindingFlags.Instance)!
            .GetValue(spells)!;
        scratch.Record(caster).Other = recs[^1];
        for (int k = 1; k <= n; k++)
            spells.Targets.Add(recs[k]);
        if (routine == "20f8")
            foreach (var k in t.GetProperty("charmed").EnumerateArray())
                EffectHandlers.AddEffect(recs[k.GetInt32()], 0x0B, 0, 0, false);
        var resolves = new List<int[]>();
        var handlers = new List<int[]>();
        var unaffected = new List<int>();
        spells.ResolveObserver = (sp, str, rem, dmg, el) =>
            resolves.Add([el, dmg, rem ? 1 : 0, (byte)(str - (routine == "20f8" ? spells.CasterLevel(sp) : 0)), sp]);
        fx.HandlerObserver = (id, c, _, rem) =>
        {
            if (id is 0x0B or 0x17 or 0x40)
                handlers.Add([id, recs.IndexOf(c), rem ? 1 : 0]);
        };
        spells.Event += (c, _, ev) =>
        {
            if (ev == EffectEvent.Unaffected)
                unaffected.Add(recs.IndexOf(c));
        };
        spells.Routine(spell, caster);
        return new Seen(resolves, handlers, unaffected, drawn, savesWanted, recs, spells);
    }

    /// <summary>A handler's creature as a record index; nil (no target picked: the program reads an empty list's
    /// first slot) as -1.</summary>
    private static int Who(JsonElement e) => e.ValueKind == JsonValueKind.Null ? -1 : e.GetInt32();

    private static List<JsonElement> Log(JsonElement t, string name) =>
        t.GetProperty("log").EnumerateArray().Where(l => l[0].GetString() == name).ToList();

    /// <summary>The resolution's arguments (for 20f8 the strength less the casting level, as both read their own
    /// level), the handler calls and the unaffected line of 20f8, 2877 and 418e.</summary>
    [OracleTheory]
    [InlineData("20f8")]
    [InlineData("2877")]
    [InlineData("418e")]
    public void Resolution_routines_match_the_program(string routine)
    {
        int n = 0, resolved = 0, handled = 0;
        foreach (var t in Trials("spell").Where(t => t.GetProperty("routine").GetString() == routine))
        {
            if (File_ is null)
                return;
            var s = Run(t);
            string what = $"{routine} {t}";
            int level = I(t, "level");
            var want = Log(t, "resolve").Select(l => Enumerable.Range(1, 5).Select(k => l[k].GetInt32()).ToArray())
                .Select(a => routine == "20f8" ? [a[0], a[1], a[2], (byte)(a[3] - level), a[4]] : a).ToList();
            Assert.True(want.Count == s.Resolves.Count, what);
            for (int k = 0; k < want.Count; k++)
                Assert.True(want[k].SequenceEqual(s.Resolves[k]), $"{what}: resolve {string.Join(",", s.Resolves[k])}");
            // 2877 with no target: the program calls handler 0x17 on the list's first slot whatever it holds (nil in
            // the oracle, a stale pointer in play); the port affects nobody (docs/re/original-bugs.md "Single-target
            // spells with no target"). Not compared.
            var wantH = Log(t, "handler").Select(l => new[] { l[1].GetInt32(), Who(l[2]), l[3].GetInt32() })
                .Where(h => !(routine == "2877" && I(t, "n") == 0)).ToList();
            Assert.True(wantH.Count == s.Handlers.Count, $"{what}: handlers {s.Handlers.Count}");
            for (int k = 0; k < wantH.Count; k++)
                Assert.True(wantH[k].SequenceEqual(s.Handlers[k]), $"{what}: handler {string.Join(",", s.Handlers[k])}");
            Assert.Equal(Log(t, "line").Select(l => l[3].GetInt32()), s.Unaffected);
            n++;
            resolved += want.Count;
            handled += wantH.Count;
        }
        Assert.True(n >= 30 && resolved >= 5 && (routine == "20f8" || handled >= 20), $"{n} trials, {resolved} resolved, {handled} handlers");
    }

    /// <summary>:42f3 (Charm Monsters) and :2616 (Hold Person) on CoK's hold loop :1cbd: the same saves drawn (the 0x51
    /// last target takes none), each target holding the effect exactly when the program's add would leave it (not
    /// saved with a negating save byte; race 7 saved against 0x17 / 0x31), and the charm handlers on those holding it.</summary>
    [OracleTheory]
    [InlineData("42f3")]
    [InlineData("2616")]
    public void Hold_routines_match_the_program(string routine)
    {
        int n = 0, held = 0, race7 = 0;
        foreach (var t in Trials("spell").Where(t => t.GetProperty("routine").GetString() == routine))
        {
            if (File_ is null)
                return;
            var s = Run(t);
            string what = $"{routine} {t}";
            Assert.True(s.Saves == s.Drawn, $"{what}: {s.Drawn} saves drawn");
            var adds = Log(t, "add");
            Assert.True(adds.Count == I(t, "n"), what);
            byte effect = SpellInfo.From(Convert.FromHexString(t.GetProperty("table").GetString()!)).Effect;
            foreach (var a in adds)
            {
                int who = a[7].GetInt32();
                bool holds = !(a[1].GetInt32() != 0 && a[2].GetInt32() != 0);
                Assert.True(holds == (EffectHandlers.FindEffect(s.Recs[who], effect) is not null), $"{what}: target {who}");
                held += holds ? 1 : 0;
                race7 += s.Recs[who][Race] == 7 && I(t, "spell") is 0x17 or 0x31 ? 1 : 0;
            }
            var wantH = Log(t, "handler").Select(l => new[] { l[1].GetInt32(), Who(l[2]), l[3].GetInt32() }).ToList();
            Assert.True(wantH.Count == s.Handlers.Count, $"{what}: handlers {s.Handlers.Count}");
            for (int k = 0; k < wantH.Count; k++)
                Assert.True(wantH[k].SequenceEqual(s.Handlers[k]), $"{what}: handler {string.Join(",", s.Handlers[k])}");
            n++;
        }
        Assert.True(n >= 30 && held >= 10 && (routine == "42f3" || race7 >= 5), $"{n} trials, {held} held, {race7} race 7");
    }

    /// <summary>tpov_00db:0c95, CoK's cloud search (Curse's tpov_00e3:0d03 on CoK's tables: directions DS:2092 + i,
    /// steps DS:1ED6 / DS:1EDF, default the list head DS:609A): <see cref="EffectHandlers.CotabCloudCaster"/> with the
    /// program's cell pairing (<c>CotabCloudSearchAsOriginal</c>) answers as the program; the port's own pairing (the
    /// original bug fixed, docs/re/original-bugs.md) differs on some.</summary>
    [OracleFact]
    public void Cloud_search_matches_the_program()
    {
        int n = 0, hits = 0, fixedDiffers = 0;
        foreach (var t in Trials("cloud"))
        {
            var recs = Enumerable.Range(0, 3).Select(_ => Cok()).ToList();
            var fx = new EffectHandlers(_ => 0) { Cotab = true, Cok = true, List = () => recs, CotabCloudSearchAsOriginal = true };
            foreach (var nd in t.GetProperty("nodes").EnumerateArray())
            {
                var k = new CotabCloud { Caster = recs[I(nd, "caster")], X = I(nd, "x"), Y = I(nd, "y") };
                int i = 1;
                foreach (var u in nd.GetProperty("used").EnumerateArray())
                    k.Used[i++] = u.GetInt32() != 0;
                fx.CotabClouds.Add(k);
            }
            var got = fx.CotabCloudCaster(I(t, "x"), I(t, "y"));
            Assert.True(recs.IndexOf(got!) == I(t, "who"), $"cloud {t}");
            fx.CotabCloudSearchAsOriginal = false;
            fixedDiffers += recs.IndexOf(fx.CotabCloudCaster(I(t, "x"), I(t, "y"))!) != I(t, "who") ? 1 : 0;
            hits += I(t, "who") != 0 ? 1 : 0;
            n++;
        }
        Assert.True(n >= 100 && hits >= 15 && fixedDiffers >= 1, $"{n} trials, {hits} hits, {fixedDiffers} differ when fixed");
    }
}
