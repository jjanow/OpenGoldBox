using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cok;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK v1.2's fight start records <c>tpov_005e:10d9</c> and the placement's off-grid test <c>tpov_005e:11fb</c>
/// against the program itself: the private fixture <c>cok/program-v1.2/start.json</c> (tools/scripts/cok_start_oracle.py,
/// 400 'start' cases on 1..8 random records, 200 'bounds' cases). Our split of :10d9 is Curse's: the morale clause in
/// <see cref="EncounterHost"/>'s fight start, the combat records (recalculation, not-party flag, facing from the CoK
/// kit's quadrant table DS:03DA) in <see cref="FightPlacement.InitRecords"/>; :11fb is
/// <see cref="FightPlacement.FullyOff"/>. Needs the fixture and <c>GOLDBOX_COK_DIR</c> (the kit's tables).
/// </summary>
public class CokStartProgramTests
{
    private static readonly string? File_ = Find();
    private static readonly Lazy<FightKit> Kit = new(() => CokFight.Kit(CokData.Open())!);

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "start.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/start.json";
            else if (new CokFactAttribute().Skip is { } s)
                Skip = s;
        }
    }

    private sealed class NoGeometry : IFightGeometry
    {
        public int DirectionToward(EclCharacter from, EclCharacter to) => 0;
        public int Distance(EclCharacter a, EclCharacter b) => 1;
    }

    [OracleFact]
    public void Fight_start_records_match_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var bad = new List<string>();
        int n = 0, starts = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            if (c.GetProperty("kind").GetString() != "start")
                continue;
            starts++;
            var recs = c.GetProperty("recs").EnumerateArray()
                .Select(r => new EclCharacter(Convert.FromHexString(r.GetString()!), 0x199, CreatureLayout.Cok)).ToList();
            var memory = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty { CurrentIndex = 0 } };
            memory.Party.Members.AddRange(recs);
            EncounterHost.WriteCell(memory, FightPlacement.PartySizeCell, (ushort)c.GetProperty("party").GetInt32());
            EncounterHost.WriteCell(memory, EncounterHost.MoraleThreshold, (ushort)c.GetProperty("morale").GetInt32());
            var log = new List<int>();
            var state = new EncounterState();
            var fight = new Fight(memory, state, new BaseItemTable(new byte[16 * 256]), _ => 0,
                new EndActionsController(), new NoGeometry())
            { Program = FightProgram.Cotab, Cok = true, Recalculate = x => log.Add(recs.FindIndex(r => ReferenceEquals(r, x))) };
            EncounterHost.StartFight(memory, state);
            FightPlacement.InitRecords(fight, Kit.Value.Tables, c.GetProperty("facing").GetInt32());

            var fails = new List<string>();
            var want = c.GetProperty("log").EnumerateArray().Select(x => x.GetInt32()).ToList();
            if (!want.SequenceEqual(log))
                fails.Add($"recalc order [{string.Join(",", log)}] want [{string.Join(",", want)}]");
            var after = c.GetProperty("recsAfter").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)).ToList();
            var combat = c.GetProperty("combat").EnumerateArray()
                .Select(x => x.EnumerateArray().Select(b => (byte)b.GetInt32()).ToArray()).ToList();
            for (int i = 0; i < recs.Count; i++)
            {
                // 0x17F..0x186: the list link and the combat pointer, which the oracle's place() writes
                for (int k = 0; k < 0x199; k++)
                    if (k is < 0x17F or > 0x186 && recs[i].Record[k] != after[i][k])
                        fails.Add($"record {i} +0x{k:X}: {recs[i].Record[k]:X2} want {after[i][k]:X2}");
                var got = fight.Record(recs[i]).Bytes.AsSpan(0, 0x16).ToArray();
                if (!got.SequenceEqual(combat[i]))
                    fails.Add($"combat {i}: {Convert.ToHexString(got)} want {Convert.ToHexString(combat[i])}");
            }
            if (fails.Count > 0)
                bad.Add($"case {n}: {string.Join("; ", fails)}");
        }
        Assert.True(starts >= 400, $"{starts} start cases");
        Assert.True(bad.Count == 0, $"{bad.Count} of {starts} differ:\n{string.Join("\n", bad.Take(12))}");
    }

    [OracleFact]
    public void Off_grid_test_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var bad = new List<string>();
        int bounds = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            if (c.GetProperty("kind").GetString() != "bounds")
                continue;
            bounds++;
            // :11fb(p1, p2) in push order (Pascal: p1 is Ghidra's param_2): p1 the column (0..10), p2 the row (0..5),
            // signed bytes; 1 only when both are off
            sbyte p1 = (sbyte)(byte)c.GetProperty("p1").GetInt32(), p2 = (sbyte)(byte)c.GetProperty("p2").GetInt32();
            int got = FightPlacement.FullyOff(p1, p2) ? 1 : 0;
            if (got != c.GetProperty("al").GetInt32())
                bad.Add($"p1 {p1} p2 {p2}: {got}");
        }
        Assert.True(bounds >= 200, $"{bounds} bounds cases");
        Assert.True(bad.Count == 0, $"{bad.Count} of {bounds} differ:\n{string.Join("\n", bad.Take(12))}");
    }
}
