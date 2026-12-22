using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por.Dosbox;
using Xunit.Abstractions;

namespace GoldBox.Core.Tests;

/// <summary>A theory that needs the CoK files and the golden traces (tests/fixtures-private/cok/dosbox-v1.2).</summary>
public sealed class CokTraceTheoryAttribute : TheoryAttribute
{
    public CokTraceTheoryAttribute()
    {
        if (!CokData.Present || CokTraceReplayTests.Fixtures is null)
            Skip = CokData.SkipReason + " and tests/fixtures-private/cok/dosbox-v1.2";
    }
}

/// <summary>
/// The CoK v1.2 golden traces (DOSBox-X, ECLTRACE.COM from tools/dosbox/ecltrace_cok.s; recipe in the fixtures'
/// README): the headless VM with <c>EclProfiles.Cok12</c>, started from each trace's own state dump, follows the
/// program instruction for instruction (PC, opcode, flags, script id, disk byte), every roll searched. A scenario with
/// <c>ExpectedMatch</c> pins the matched prefix; its first difference is listed in docs/re/cok-ecl.md.
/// </summary>
public class CokTraceReplayTests(ITestOutputHelper output)
{
    internal static string? Fixtures { get; } = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "dosbox-v1.2");
            if (Directory.Exists(p))
                return p;
        }
        return null;
    }

    private static readonly CokStartAction Start = new();
    private static readonly CokStepAction Step = new();

    private static AnswersAction Returns(int n) => new(Enumerable.Repeat((ushort)0, n).ToArray());

    public static IReadOnlyList<CokTraceScenario> All { get; } =
    [
        // Load A (the shipped party, SAVE folder from cok_dosbox_game.py): script 36 tells the intro, NEWECL 16, NEWECL
        // 17 (the outpost), ending at its HMENU 9D78.
        new("start_intro", "Load A, Return × 3", [Returns(3), Start], ["trace_start_intro/trace.txt"]),
        // Load A, Return × 7 (the outpost menu 86BF), ARMOURY (3: shop flags, TREASURE, COMBAT 87A6: the shop), EXIT,
        // NEXT (4; menu 8704), TEMPLE (1: COMBAT 87B2, the temple), EXIT; ends back at 86BF.
        new("outpost_shop_temple", "Load A, Return × 7, A, E, N, T, E", [Returns(7), new AnswersAction([3, 4, 1]), Start],
            ["trace_outpost_shop_temple/trace.txt"]),
        // Load A, Return × 7, LEAVE (5: NEWECL 16, the overland), N (don't enter), M, Right × 3 (the caravan: COMBAT 8612,
        // won on Auto), the treasure left, Returns through ADDEP 8798 and NEWECL 17 (87B7) to HMENU 9D78.
        // The overland step is CokOverland (cok-explore.md section 4); ROB 9CFC (script 17) draws one d100 per item.
        new("walk_fight_addep", "Load A, Return × 7, L, N, M, Right × 3, the fight on Auto, Returns",
            [Returns(7), new AnswersAction([5, 1]), Start, Returns(5), Step], ["trace_walk_fight_addep/trace.txt"]),
        // s221 (hook with O: lines, $4BC3–$4BCC): Load A, Return × 7, LEAVE, N, M, Down (south from (1, 3): the caravan,
        // won on Auto), Return, treasure EXIT, N (leave it), Return × 2, N (don't escort the survivors: they walk to the
        // outpost), Return, EXIT, M, Down, EXIT, M, Right × 2, Left × 4: eight overland steps to (0, 5), the last one
        // clamped at the west edge (x stays 0, 12 hours still pass); every step's square and clock checked by the O: lines.
        new("overland_walk", "Load A, Return × 7, L, N, M, Down, the fight on Auto, N, M, Down, Right × 2, Left × 4",
            [Returns(7), new AnswersAction([5, 1]), Start, new AnswersAction([0, 0, 0, 1, 0]), Step, Step, Step, Step, Step, Step, Step, Step],
            ["trace_overland_walk/trace.txt"],
            // $4BC7 (clock cell 1) gains 3 after the fight (before E 233), in program code, not an ECL instruction: the
            // fight's clock time, which the scripted host's COMBAT does not add (the live fight does: tpov_0058:0b6d a round, Fight.MinutePassed; the
            // later traces with a real fight check the cell).
            OverlandUnchecked: [0x4BC7]),
    ];

    public static IEnumerable<object[]> Names => All.Select(s => new object[] { s.Name });

    [CokTraceTheory]
    [MemberData(nameof(Names))]
    public void Trace_matches(string name)
    {
        var s = All.First(x => x.Name == name);
        var r = new CokTraceReplay(Fixtures!, CokData.Open()).Compare(s);
        output.WriteLine(r.ToString());
        if (s.ExpectedMatch is { } expected)
        {
            Assert.Equal(expected, r.TraceMatched);
            return;
        }
        Assert.True(r.Outcome == CaptureOutcome.Match, r.ToString());
        Assert.Equal(r.TraceTotal, r.TraceMatched);
        Assert.True(r.TraceTotal > 0);
        // The VM waits where the recording stopped (the scenario's menu answers are exact, no spare ones run on).
        Assert.Equal(r.TraceTotal, r.VmSteps);
        Assert.DoesNotContain(r.Notes, n => n.StartsWith("start state differs", StringComparison.Ordinal));
        Assert.DoesNotContain(r.Notes, n => n.StartsWith("overland cells differ", StringComparison.Ordinal));
    }
}
