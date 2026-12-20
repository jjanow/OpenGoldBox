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
/// <c>ExpectedMatch</c> pins the matched prefix; its first difference is a <c>[?]</c> in docs/re/cok-ecl.md.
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
        new("walk_fight_addep", "Load A, Return × 7, L, N, M, Right × 3, the fight on Auto, Returns",
            [Returns(7), new AnswersAction([5, 1]), Start, Returns(20), Step], ["trace_walk_fight_addep/trace.txt"],
            ExpectedMatch: 291,
            Why: "the overland step is CokOverland (cok-explore.md section 4); the replay stops at ROB 9CFC (script 17), whose "
                + "roll search (range 100 per roll) runs out of its 20,000 replays [?]"),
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
        Assert.DoesNotContain(r.Notes, n => n.StartsWith("start state differs", StringComparison.Ordinal));
    }
}
