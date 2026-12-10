using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por.Dosbox;
using Xunit.Abstractions;

namespace GoldBox.Core.Tests;

/// <summary>A theory that needs the SotSB files and the golden traces (tests/fixtures-private/sotsb/dosbox-v1.3).</summary>
public sealed class SotsbTraceTheoryAttribute : TheoryAttribute
{
    public SotsbTraceTheoryAttribute()
    {
        if (!SotsbData.Present || SotsbTraceReplayTests.Fixtures is null)
            Skip = SotsbData.SkipReason + " and tests/fixtures-private/sotsb/dosbox-v1.3";
    }
}

/// <summary>
/// The SotSB v1.3 golden traces (DOSBox-X, ECLTRACE.COM from tools/dosbox/ecltrace_sotsb.s; recipe in the fixtures'
/// README): the headless VM with <c>EclProfiles.Sotsb13</c>, started from each trace's own state dump, follows the
/// program instruction for instruction (PC, opcode, flags, script id, disk byte), every roll searched.
/// </summary>
public class SotsbTraceReplayTests(ITestOutputHelper output)
{
    internal static string? Fixtures { get; } = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "dosbox-v1.3");
            if (Directory.Exists(p))
                return p;
        }
        return null;
    }

    private static readonly SotsbStepAction Step = new();
    private static readonly SotsbTurnAction Turn = new();
    private static readonly SotsbStartAction Start = new();

    private static AnswersAction Returns(int n) => new(Enumerable.Repeat((ushort)0, n).ToArray());

    public static IReadOnlyList<SotsbTraceScenario> All { get; } =
    [
        // Boot 1: Load A (the shipped new game), Begin Adventuring: script 17 (disk 2) tells the intro, NEWECL 16 (disk
        // 1): the hall, 2,500 EP, the treasure (Exit, N), Returns until the 3D view at 3,3 S.
        new("start_intro", "Load A, B, Return × 13, E (treasure: exit), N, Return × 3",
            [Returns(11), Start],
            ["trace_start_intro/trace.txt"]),
        // Then Up (3,4), Up (3,5: through the door), Left (E), Up, Up (5,5), E (the menu bar), E (camp: vector 2),
        // S, B (save to B), N (no quit), E (exit camp), M (Move), Up (6,5), Up, Up (refused: the wall).
        new("start_walk", "then Up, Up, Left, Up, Up, E, E, S, B, N, E, (menu keys), M, Up, Up (refused), Up (refused)",
            [Returns(11), Start, Step, Step, Turn, Step, Step, new SotsbCampAction(false), Step, Step, Step],
            ["trace_start_intro/trace.txt", "trace_start_walk/trace.txt"]),
        // Boot 2: the title menu's D (demo): script 3 on disk 1 runs its party through the scene, the fight (program
        // code), then the credits.
        new("demo", "title: Return, D", [Start], ["trace_demo/trace.txt"]),
        // A save made in the game (camp at 5,5 E in script 16, slot B): M (Move), Up (6,5), Up, Up (refused), Down
        // (turn W), Up × 3 (3,5), Left (S), Up (3,6).
        new("save_b", "Load B, M, Up × 3, Down, Up × 3, Left, Up",
            [Start, Step, Step, Step, Turn, Step, Step, Step, Turn, Step], ["trace_save_b/trace.txt"]),
        // Test saves (sotsb_test_save.py from B: --script N --disk D --pos 7,7,0; README).
        new("m32", "Load C (script 32), M, Up (monsters attack: waits)", [Start, Step], ["trace_m32/trace.txt"]),
        new("m33", "Load D (script 33), M, Up × 3, then Up, Up, Left, Up (dragons attack: waits)",
            [Start, Step, Step, Step, Step, Step, Turn, Step], ["trace_m33/trace.txt"]),
        new("m64", "Load E (script 64, disk 2), M, Up × 3, Left, Up × 2",
            [Start, Step, Step, Step, Turn, Step, Step], ["trace_m64/trace.txt"]),
        new("m80", "Load F (script 80, disk 3), M, Up × 3, Left, Up × 2",
            [Start, Step, Step, Step, Turn, Step, Step], ["trace_m80/trace.txt"]),
        new("m96", "Load G (script 96, disk 3; $4BE9 = 0): M, Up (vector 0: the medusa), Return × 5 (NEWECL 64, disk 2: waits)",
            [Returns(5), Start, Step], ["trace_m96/trace.txt"]),
        new("m48", "Load H (script 48, disk 2; $4BE9 = 0): Return, M, Up, Up, Left, Up, Up",
            [Returns(1), Start, Step, Step, Turn, Step, Step], ["trace_m48/trace.txt"]),
    ];

    public static IEnumerable<object[]> Names => All.Select(s => new object[] { s.Name });

    [SotsbTraceTheory]
    [MemberData(nameof(Names))]
    public void Trace_matches(string name)
    {
        var s = All.First(x => x.Name == name);
        var r = new SotsbTraceReplay(Fixtures!, SotsbData.Open()).Compare(s);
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
