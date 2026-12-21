using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cok;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's rest loop against the program (tools/scripts/cok_camprest_oracle.py, fixture cok/program-v1.2/camprest.json,
/// lane s221 K1): <c>tpov_00af:0e3e</c> with its display flag 0 (as FIX calls it), with the rest-time step
/// <c>:05ee</c>/<c>:0517</c>, the clock <c>:0549</c> and the moons, the heal tick <c>:09f0</c>, the preparation ticks
/// <c>:0c9c</c>/<c>:0d52</c> and the memorise finish <c>:0aaf</c>, on random CoK parties, against
/// <see cref="CampRest.Run(ICampRestUi, bool)"/> on <see cref="CreatureLayout.Cok"/> with the CoK kit's spell levels and
/// CoK's heal.
/// </summary>
public class CokCampRestProgramTests
{
    private static readonly string? File_ = CokOracleTests.Find("camprest.json");
    private const ushort ClockCell = 0x4BC6;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/camprest.json";
            else if (CokData.Open() is null)
                Skip = "needs the CoK game data (GOLDBOX_COK_DIR)";
        }
    }

    private sealed class Ui(EclCharacter[] members, List<string> log) : ICampRestUi
    {
        public bool ChooseRestTime(RestTimeMenu menu) => true;
        public bool StopAsked() => false;
        public void ShowRestTime() { }
        public void PartyHealed(bool anyone)
        {
            log.Add("healed");
            if (anyone)
                log.Add("list");
        }
        public void Interrupted() => log.Add("interrupted");
        public void Memorised(EclCharacter c, int spell) => log.Add($"mem {Array.IndexOf(members, c)} {spell}");
        public void Scribed(EclCharacter c, int spell) => log.Add($"scribe {Array.IndexOf(members, c)} {spell}");
    }

    private static int[] Ints(JsonElement t, string name) => [.. t.GetProperty(name).EnumerateArray().Select(x => x.GetInt32())];

    [OracleFact]
    public void Rest_loop_matches_the_program()
    {
        var kit = CokFight.Kit(CokData.Open()) ?? throw new InvalidOperationException("no CoK fight kit");
        int n = 0, healed = 0, interrupted = 0, memorised = 0;
        var bad = new List<string>();
        foreach (var t in JsonDocument.Parse(File.ReadAllText(File_!)).RootElement.GetProperty("trials").EnumerateArray())
        {
            n++;
            Assert.False(t.TryGetProperty("error", out _));
            var o = t.GetProperty("out");
            EclCharacter[] members = [.. t.GetProperty("recs").EnumerateArray()
                .Select(r => new EclCharacter(Convert.FromHexString(r.GetString()!), 0x199, CreatureLayout.Cok))];
            var draws = new Queue<int>();
            var expected = new List<string>();
            foreach (var call in o.GetProperty("log").EnumerateArray())
            {
                var a = call.EnumerateArray().ToArray();
                switch (a[0].GetString())
                {
                    case "dice":
                        foreach (var d in a[3].EnumerateArray())
                            draws.Enqueue(d.GetInt32());
                        break;
                    case "mem":
                        expected.Add($"mem {a[1].GetInt32()} {a[2].GetInt32()}");
                        break;
                    default:
                        expected.Add(a[0].GetString()!);
                        break;
                }
            }

            var m = new EclMemory(profile: EclProfiles.Cok12);
            var p = new EclParty();
            p.Members.AddRange(members);
            p.CurrentIndex = 0;
            m.Party = p;
            var clock = Ints(t, "clock");
            for (int i = 0; i < 7; i++)
                m.Write((ushort)(ClockCell + i), (ushort)clock[i]);
            var ph = Ints(t, "phases");
            var co = Ints(t, "counters");
            for (int i = 0; i < 3; i++)
            {
                m.Write((ushort)(CokMoons.PhaseCellBase + 1 + i), (ushort)ph[i]);
                m.Write((ushort)(CokMoons.CounterCellBase + 1 + i), (ushort)co[i]);
            }
            m.Write(CampRest.CotabSafeTicksCell, (ushort)t.GetProperty("safe").GetInt32());
            m.Write(CampRest.CotabInterruptPercentCell, (ushort)t.GetProperty("percent").GetInt32());
            Func<ushort, ushort> random = _ => (ushort)(draws.Dequeue() - 1);
            var fx = new EffectHandlers(random) { Cok = true, Cotab = true, List = () => members, InCombat = false };
            var state = new CampState
            {
                HealTicks = (ushort)t.GetProperty("heal").GetInt32(),
                IntervalTicks = (ushort)t.GetProperty("interval").GetInt32(),
            };
            var rt = Ints(t, "restTime");
            for (int i = 0; i < 7; i++)
                state.RestTime[i] = (ushort)rt[i];
            var spells = new CampSpells(kit.Spells, _ => false);
            var rest = new CampRest(m, state, spells, random, (_, _) => { }, c => fx.RestoreHitPoints(c, 1, false));
            var log = new List<string>();
            bool got = rest.Run(new Ui(members, log), quiet: true);

            string why = "";
            if (got != (o.GetProperty("ax").GetInt32() != 0))
                why += " flag";
            if (!log.SequenceEqual(expected))
                why += $" log [{string.Join("; ", log.Take(6))}] vs [{string.Join("; ", expected.Take(6))}]";
            if (draws.Count != 0)
                why += $" {draws.Count} draws left";
            if (!state.RestTime.Select(v => (int)v).SequenceEqual(Ints(o, "restTime")))
                why += $" rest time {string.Join(",", state.RestTime)}";
            var clockAfter = Enumerable.Range(0, 7).Select(i => (int)m.Read((ushort)(ClockCell + i)));
            if (!clockAfter.SequenceEqual(Ints(o, "clock")))
                why += $" clock {string.Join(",", clockAfter)} vs {string.Join(",", Ints(o, "clock"))}";
            for (int i = 0; i < 3; i++)
                if (CokMoons.Phase(m, i + 1) != Ints(o, "phases")[i] || CokMoons.Counter(m, i + 1) != Ints(o, "counters")[i])
                    why += $" moon {i + 1}";
            if (state.HealTicks != o.GetProperty("heal").GetInt32())
                why += $" heal count {state.HealTicks}";
            if (state.IntervalTicks != o.GetProperty("interval").GetInt32())
                why += $" interval {state.IntervalTicks}";
            var timers = Ints(o, "timers");
            for (int i = 0; i < members.Length; i++)
                if (state.PrepTimers[i] != timers[i])
                    why += $" timer {i} {state.PrepTimers[i]} vs {timers[i]}";
            var outs = o.GetProperty("recs").EnumerateArray().Select(r => Convert.FromHexString(r.GetString()!)).ToArray();
            for (int i = 0; i < members.Length; i++)
                for (int k = 0; k < 0x199; k++)
                    if (k is < 0x17F or > 0x182 && members[i].Record[k] != outs[i][k])
                    {
                        why += $" member {i} +0x{k:X} {members[i].Record[k]} vs {outs[i][k]}";
                        break;
                    }
            if (expected.Contains("healed"))
                healed++;
            if (expected.Contains("interrupted"))
                interrupted++;
            if (expected.Any(e => e.StartsWith("mem")))
                memorised++;
            if (why.Length > 0)
                bad.Add($"trial {n}:{why}");
        }
        Assert.True(bad.Count == 0, $"{bad.Count} of {n}\n" + string.Join("\n", bad.Take(8)));
        Assert.True(n >= 250 && healed >= 30 && interrupted >= 30 && memorised >= 100,
            $"{n} trials, {healed} healed, {interrupted} interrupted, {memorised} memorised");
    }
}
