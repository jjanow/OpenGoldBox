using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's camp FIX against the program (tools/scripts/cok_campfix_oracle.py, fixture cok/program-v1.2/campfix.json,
/// lane s221 K1): the okay test <c>tpov_009a:270e</c>, the missing HP <c>:289b</c>, and FIX <c>:2b44</c> as a whole
/// (memorised cures <c>:272e</c>, rest time <c>:28f9</c>, slot cures <c>:27e9</c>, hand-out <c>:2a8c</c> with the
/// heal <c>tpov_00db:21ea</c>) on random CoK parties, against Curse's port <see cref="CampFix"/> on
/// <see cref="CreatureLayout.Cok"/> with CoK's heal <see cref="EffectHandlers.CokRestoreHitPoints"/>. The program's
/// trapped rest loop <c>tpov_00af:0e3e</c> is stood in for by <see cref="CampFix.QuietRest"/>, answering the trial's
/// flag and checking the rest time it is given.
/// </summary>
public class CokCampFixProgramTests
{
    private static readonly string? File_ = CokOracleTests.Find("campfix.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/campfix.json";
        }
    }

    private static IEnumerable<JsonElement> Trials(string kind) =>
        JsonDocument.Parse(File.ReadAllText(File_!)).RootElement.GetProperty("trials").EnumerateArray()
            .Where(t => t.GetProperty("kind").GetString() == kind);

    private static EclCharacter[] Records(JsonElement t) =>
        [.. t.GetProperty("recs").EnumerateArray()
            .Select(r => new EclCharacter(Convert.FromHexString(r.GetString()!), 0x199, CreatureLayout.Cok))];

    private static (CampFix Fix, CampState State, List<string> Log) Make(EclCharacter[] members, Queue<int> draws,
        int restAnswer, ushort[] restTime, List<string> log)
    {
        var m = new EclMemory(profile: EclProfiles.Cok12);
        var p = new EclParty();
        p.Members.AddRange(members);
        p.CurrentIndex = 0;
        m.Party = p;
        Func<ushort, ushort> random = n => (ushort)(draws.Dequeue() - 1);
        var fx = new EffectHandlers(random) { Cok = true, Cotab = true, List = () => members, InCombat = false };
        var state = new CampState { Camping = true };
        restTime.CopyTo(state.RestTime, 0);
        var spells = new CampSpells(new SpellTable(new Dictionary<int, SpellInfo>()), _ => false);
        var rest = new CampRest(m, state, spells, random, (_, _) => { }, _ => false);
        var fix = new CampFix(rest, random, (c, n) => fx.RestoreHitPoints(c, n, false))
        {
            AsProgram = true,
            QuietRest = _ =>
            {
                log.Add("rest " + string.Join(",", state.RestTime));
                return restAnswer != 0;
            },
        };
        return (fix, state, log);
    }

    [OracleFact]
    public void Okay_test_matches_the_program()
    {
        int n = 0;
        foreach (var t in Trials("okay"))
        {
            var c = Records(t)[0];
            Assert.Equal(t.GetProperty("ax").GetInt32() != 0, CampFix.CanCast(c));
            n++;
        }
        Assert.True(n >= 50);
    }

    [OracleFact]
    public void Missing_hit_points_match_the_program()
    {
        int n = 0;
        foreach (var t in Trials("missing"))
        {
            var recs = Records(t);
            var (fix, _, _) = Make(recs, new Queue<int>(), 0, new ushort[7], []);
            Assert.Equal(t.GetProperty("ax").GetInt32(), fix.Missing());
            n++;
        }
        Assert.True(n >= 90);
    }

    [OracleFact]
    public void Fix_matches_the_program()
    {
        int n = 0, rested = 0, healed = 0;
        var bad = new List<string>();
        foreach (var t in Trials("fix"))
        {
            n++;
            Assert.False(t.TryGetProperty("error", out _));
            var o = t.GetProperty("out");
            var recs = Records(t);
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
                    case "rest":
                        expected.Add("rest " + string.Join(",", a[2].EnumerateArray().Select(x => x.GetInt32())));
                        break;
                    case "list":
                        expected.Add("healed");
                        break;
                }
            }
            var log = new List<string>();
            var restTime = t.GetProperty("restTime").EnumerateArray().Select(x => (ushort)x.GetInt32()).ToArray();
            var (fix, state, _) = Make(recs, draws, t.GetProperty("rest").GetInt32(), restTime, log);
            bool interrupted = fix.Run(null!, () => log.Add("healed"));
            string why = "";
            if (interrupted != (o.GetProperty("flag").GetInt32() != 0))
                why += " flag";
            if (!log.SequenceEqual(expected))
                why += $" log [{string.Join("; ", log)}] vs [{string.Join("; ", expected)}]";
            if (draws.Count != 0)
                why += $" {draws.Count} draws left";
            var rt = o.GetProperty("restTime").EnumerateArray().Select(x => (ushort)x.GetInt32()).ToArray();
            if (!rt.SequenceEqual(state.RestTime))
                why += $" rest time {string.Join(",", state.RestTime)} vs {string.Join(",", rt)}";
            var outs = o.GetProperty("recs").EnumerateArray().Select(r => Convert.FromHexString(r.GetString()!)).ToArray();
            for (int i = 0; i < recs.Length; i++)
                for (int k = 0; k < 0x199; k++)
                    if (k is < 0x17F or > 0x182 && recs[i].Record[k] != outs[i][k])
                    {
                        why += $" member {i} +0x{k:X} {recs[i].Record[k]} vs {outs[i][k]}";
                        break;
                    }
            if (expected.Any(e => e.StartsWith("rest")))
                rested++;
            if (expected.Contains("healed"))
                healed++;
            if (why.Length > 0)
                bad.Add($"trial {n}:{why}");
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(8)));
        Assert.True(n >= 250 && rested >= 100 && healed >= 50, $"{n} trials, {rested} rested, {healed} healed");
    }
}
