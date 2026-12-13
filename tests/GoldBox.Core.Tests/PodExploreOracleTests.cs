using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's exploring routines (<see cref="PodExplore"/>, docs/re/pod-explore.md) against the program under unicorn
/// (tools/scripts/pod_explore_oracle.py → tests/fixtures-private/pod/program-v1.10/explore.json, 1,000 cases): the clock
/// tpov_00b2:02e7 with its carry pass tpov_00b2:01e9 and the effect countdown tpov_00b2:0000, the overland move
/// tpov_0068:0153, the forward key tpov_0068:0000, the 3D move tpov_0068:00a4 and the step tpov_0068:0664 (PoD).
/// </summary>
public class PodExploreOracleTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "explore.json");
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
                Skip = "needs the private fixture tests/fixtures-private/pod/program-v1.10/explore.json";
        }
    }

    public sealed class OracleTheoryAttribute : TheoryAttribute
    {
        public OracleTheoryAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/pod/program-v1.10/explore.json";
        }
    }

    private static readonly int[] GlobalBytes = [2, 4, 5, 6, 7, 8, 9, 10, 0x16, 0x17, 0x20, 0x24, 0x25];

    /// <param name="throughCamp">The game host's route (s176 wiring): the party in memory and a camp state
    /// (<see cref="EclMemory.PodCamp"/>), so the clock runs as lane G's <see cref="Game.PodClock.Advance"/> on one DS:82E6 store.</param>
    [OracleTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Every_oracle_case_matches_the_program(bool throughCamp)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        var bases = doc.RootElement.GetProperty("bases").EnumerateArray().Select(e => Convert.FromHexString(e.GetString()!)).ToList();
        var maps = doc.RootElement.GetProperty("maps").EnumerateArray().Select(e => Convert.FromHexString(e.GetString()!)).ToList();
        var failures = new List<string>();
        var counts = new Dictionary<string, int>();
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            string routine = c.GetProperty("routine").GetString()!;
            counts[routine] = counts.GetValueOrDefault(routine) + 1;
            var m = new EclMemory(profile: EclProfiles.Pod110);
            bases[c.GetProperty("base").GetInt32()].CopyTo(m.PodGlobals);
            foreach (var g in c.GetProperty("g").EnumerateObject())
                m.PodGlobals[Convert.ToInt32(g.Name, 16)] = (byte)g.Value.GetInt32();
            var map = new AreaMap(maps[c.GetProperty("map").GetInt32()]);
            var p = m.Position;
            p.X = (byte)c.GetProperty("x").GetInt32();
            p.Y = (byte)c.GetProperty("y").GetInt32();
            p.Facing = (byte)c.GetProperty("facing").GetInt32();
            p.WallAhead = 0x77;
            p.EventByte = 0x77;
            m.GameMode = (byte)c.GetProperty("mode").GetInt32();
            int script = c.GetProperty("script").GetInt32();
            if (c.TryGetProperty("flags", out var fl))
            {
                m.PodEffectFlags = new bool[0x48];
                int k = 0;
                foreach (var f in fl.EnumerateArray())
                    m.PodEffectFlags[k++] = f.GetInt32() != 0;
            }
            else
                m.PodEffectFlags = new bool[0x48];
            var party = new List<EclCharacter>();
            var effects = new List<List<byte[]>>();
            foreach (var pm in c.GetProperty("party").EnumerateArray())
            {
                var who = new EclCharacter(new byte[0x1FE], 0x1FE);
                int age = pm.GetProperty("age").GetInt32();
                who.Record[0xB0] = (byte)age;
                who.Record[0xB1] = (byte)(age >> 8);
                var list = new List<byte[]>();
                foreach (var e in pm.GetProperty("effects").EnumerateArray())
                {
                    var rec = new byte[9];
                    rec[0] = (byte)e[0].GetInt32();
                    int d = e[1].GetInt32();
                    rec[1] = (byte)d;
                    rec[2] = (byte)(d >> 8);
                    list.Add(rec);
                    who.Effects.Add(rec);
                }
                effects.Add(list);
                party.Add(who);
            }
            var camp = new Game.CampState();
            IReadOnlyList<EclCharacter>? given = party;
            if (throughCamp)
            {
                for (int k = 0; k < 0x48; k++)
                    camp.EffectFlags[k] = (byte)(m.PodEffectFlags[k] ? 1 : 0);
                var ep = new EclParty();
                ep.Members.AddRange(party);
                m.Party = ep;
                m.PodCamp = camp;
                given = null;
            }
            var calls = new List<string>();
            void Expired(EclCharacter who, byte[] e)
            {
                int mi = party.IndexOf(who);
                calls.Add($"expire {mi} {effects[mi].IndexOf(e)}");
                who.Effects.Remove(e);
            }
            switch (routine)
            {
                case "clock":
                    PodExplore.AdvanceClock(m, c.GetProperty("unit").GetInt32(), c.GetProperty("count").GetInt32(), given, Expired);
                    break;
                case "overland":
                    PodExplore.OverlandMove(m, given, Expired);
                    break;
                case "forward":
                    PodExplore.ForwardKey(m, map, script);
                    break;
                case "move3d":
                    PodExplore.Move3D(m, map, script, given, Expired);
                    break;
                case "step":
                    PodExplore.Step(m, map, script, given, expired: Expired);
                    break;
            }
            var r = c.GetProperty("result");
            var diffs = new List<string>();
            foreach (int b in GlobalBytes)
            {
                int want = r.GetProperty("globals").GetProperty(b.ToString("x")).GetInt32();
                if (m.PodGlobals[b] != want)
                    diffs.Add($"g{b:x} {m.PodGlobals[b]} want {want}");
            }
            byte[] pos = [p.X, p.Y, p.Facing, p.WallAhead, p.EventByte];
            var wantPos = r.GetProperty("pos").EnumerateArray().Select(e => (byte)e.GetInt32()).ToArray();
            if (!pos.SequenceEqual(wantPos))
                diffs.Add($"pos {string.Join(",", pos)} want {string.Join(",", wantPos)}");
            var ages = party.Select(w => w.Record[0xB0] | w.Record[0xB1] << 8).ToArray();
            var wantAges = r.GetProperty("ages").EnumerateArray().Select(e => e.GetInt32()).ToArray();
            if (!ages.SequenceEqual(wantAges))
                diffs.Add($"ages {string.Join(",", ages)} want {string.Join(",", wantAges)}");
            var durs = string.Join("|", effects.Select(l => string.Join(",", l.Select(e => e[1] | e[2] << 8))));
            var wantDurs = string.Join("|", r.GetProperty("durations").EnumerateArray()
                .Select(l => string.Join(",", l.EnumerateArray().Select(e => e.GetInt32()))));
            if (durs != wantDurs)
                diffs.Add($"durations {durs} want {wantDurs}");
            var wantCalls = r.GetProperty("calls").EnumerateArray().Select(e => e.GetString()!).Where(s => s.StartsWith("expire", StringComparison.Ordinal)).ToList();
            if (!calls.SequenceEqual(wantCalls))
                diffs.Add($"expired {string.Join(";", calls)} want {string.Join(";", wantCalls)}");
            var wantFlags = r.GetProperty("flags").EnumerateArray().Select(e => e.GetInt32() != 0).ToArray();
            for (int k = 0; k < party.Count && k < wantFlags.Length; k++)
            {
                bool flag = throughCamp ? camp.EffectFlags[k] != 0 : m.PodEffectFlags[k];
                if (routine is "clock" or "overland" or "move3d" && flag != wantFlags[k])
                    diffs.Add($"flag {k} {flag} want {wantFlags[k]}");
            }
            if (diffs.Count > 0)
                failures.Add($"case {n} ({routine}, mode {m.GameMode}): {string.Join("; ", diffs)}");
        }
        Assert.Equal(1000, n);
        Assert.True(failures.Count == 0, $"{failures.Count} of {n} differ:\n" + string.Join("\n", failures.Take(15)));
    }

    /// <summary>The view redraw PoD tpov_010e:0000's choice (read from the program; drawing is the host's).</summary>
    [Theory]
    [InlineData(1, 0, 4, true, false, PodRedraw.View3D)]
    [InlineData(1, 0, 3, true, false, PodRedraw.None)]
    [InlineData(0, 0, 3, true, false, PodRedraw.Outdoors)]
    [InlineData(1, 1, 4, true, false, PodRedraw.Outdoors)]
    [InlineData(0, 1, 4, false, false, PodRedraw.View3D)]
    [InlineData(0, 1, 4, true, true, PodRedraw.None)]
    public void Redraw_picks_the_view_or_the_outdoor_picture(byte view, byte overland, byte mode, bool full, bool gone, PodRedraw want)
    {
        var m = new EclMemory(profile: EclProfiles.Pod110);
        m.PodGlobals[0x21] = view;
        m.PodGlobals[0x23] = overland;
        m.GameMode = mode;
        Assert.Equal(want, PodExplore.Redraw(m, gone, full));
    }
}
