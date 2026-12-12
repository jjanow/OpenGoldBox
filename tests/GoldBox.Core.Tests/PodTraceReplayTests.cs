using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por.Dosbox;
using Xunit.Abstractions;

namespace GoldBox.Core.Tests;

/// <summary>A theory that needs the PoD files and the golden traces (tests/fixtures-private/pod/dosbox-v1.10).</summary>
public sealed class PodTraceTheoryAttribute : TheoryAttribute
{
    public PodTraceTheoryAttribute()
    {
        if (!PodData.Present || PodTraceReplayTests.Fixtures is null)
            Skip = PodData.SkipReason + " and tests/fixtures-private/pod/dosbox-v1.10";
    }
}

/// <summary>
/// The PoD v1.10 golden traces (DOSBox-X, ECLTRACE.COM from tools/dosbox/ecltrace_pod.s; recipe and keys in the
/// fixtures' README): the headless VM with <c>EclProfiles.Pod110</c>, started from each trace's own state dump, follows
/// the program instruction for instruction (PC, opcode, flags, script id DS:C580, game mode DS:880C), every roll
/// searched. Menu answers are the trace's own: the flags after a YESNO show which was taken (= Yes, ≠ No).
/// </summary>
public class PodTraceReplayTests(ITestOutputHelper output)
{
    internal static string? Fixtures { get; } = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "dosbox-v1.10");
            if (Directory.Exists(p))
                return p;
        }
        return null;
    }

    private static readonly PodStepAction Step = new();
    private static readonly PodTurnAction Turn = new();
    private static readonly PodStartAction Start = new();
    private static readonly AnswersAction Yes = new(0);
    private static readonly AnswersAction No = new(1);

    public static IReadOnlyList<PodTraceScenario> All { get; } =
    [
        // Shipped slot A (a new game: $0016 = 0, script 16): Rolf's welcome, Yes to the tour, the tour to its "continue?"
        // YESNO, where the run waits.
        new("start_intro", "Load A, Return (Yes), Return, Return", [Yes, Start], "trace_start_intro/trace.txt"),
        // No to the tour: the escort out, CLRTEXT_EXIT; then M, Up, Up, Left (turn), Up, Up (both refused), Right, Up.
        new("walk_a", "Load A, N, Return, Return, M, Up, Up, Left, Up, Up, Right, Up",
            [No, Start, Step, Step, Turn, Step, Step, Turn, Step], "trace_walk_a/trace.txt"),
        // temple save: M, Up onto (4,13), event 21 "Do you wish healing?" Yes, COMBAT = the temple, E leaves it.
        new("temple_heal", "temple: M, Up, Return (Yes), E", [Yes, Start, Step], "trace_temple_heal/trace.txt"),
        // dragons save: the init's fight at Kuto's gate; the recording ends inside the fight (COMBAT).
        new("fight_gate_dragons", "dragons: Return, then the fight", [Start], "trace_fight_gate_dragons/trace.txt",
            EndsInProgram: true),
        // family save: M, Up onto (0,9), event 45, Yes, LOADMON × 2, COMBAT (lost; the recording ends in the fight).
        new("fight_family_hostage", "family: M, Up, Return (Yes), then the fight",
            [Yes, Start, Step], "trace_fight_family_hostage/trace.txt", EndsInProgram: true),
        // gate save: the init (through Kuto's gate), M, Left, Left (turns), Up: "Are you leaving Phlan?" Yes, NEWECL 17,
        // the switch: script 17's vector 4, 0 and 1 (overland, mode 3).
        new("gate_newecl", "gate: Return, M, Left, Left, Up, Return (Yes), Return",
            [Yes, Start, Turn, Turn, Step], "trace_gate_newecl/trace.txt"),
        // sasha save: M, Up onto the gate, Sasha, Yes, TREASURE, COMBAT (the treasure menu), JOURNAL, NEWECL 17.
        new("sasha_treasure_newecl", "sasha: M, Up, Return (Yes), Returns, E, Returns",
            [Yes, Start, Step], "trace_sasha_treasure_newecl/trace.txt"),
        // gate_newecl, then overland moves in script 17 (vectors 0 and 1 per move) to a random encounter's HMENUWIN.
        new("overland_encounter_hmenu", "gate_newecl's keys, then overland moves to an encounter",
            [Yes, Start, Turn, Turn, Step, Step, Step, Step, Step, Step], "trace_overland_encounter_hmenu/trace.txt"),
    ];

    public static IEnumerable<object[]> Names => All.Select(s => new object[] { s.Name });

    [PodTraceTheory]
    [MemberData(nameof(Names))]
    public void Trace_matches(string name)
    {
        var s = All.First(x => x.Name == name);
        var r = new PodTraceReplay(Fixtures!, PodData.Open()).Compare(s);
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
