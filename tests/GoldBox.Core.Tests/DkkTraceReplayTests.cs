using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por.Dosbox;
using Xunit.Abstractions;

namespace GoldBox.Core.Tests;

/// <summary>A theory that needs the Death Knights files and the golden traces (tests/fixtures-private/dkk/dosbox-v1.10).</summary>
public sealed class DkkTraceTheoryAttribute : TheoryAttribute
{
    public DkkTraceTheoryAttribute()
    {
        if (!DkkData.Present || DkkTraceReplayTests.Fixtures is null)
            Skip = DkkData.SkipReason + " and tests/fixtures-private/dkk/dosbox-v1.10";
    }
}

/// <summary>
/// The Death Knights v1.10 golden traces (DOSBox-X, ECLTRACE.COM from tools/dosbox/ecltrace_dkk.s; recipe in the fixtures'
/// README), replayed as Champions' (<see cref="CokTraceReplay"/>): the headless VM with <c>EclProfiles.Dkk110</c> from each trace's
/// own dump, compared instruction for instruction.
/// </summary>
public class DkkTraceReplayTests(ITestOutputHelper output)
{
    internal static string? Fixtures { get; } = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "dkk", "dosbox-v1.10");
            if (Directory.Exists(p))
                return p;
        }
        return null;
    }

    private static readonly CokStartAction Start = new();
    private static readonly CaptureAction[] Key = [new CokTurnAction(), new CokStepAction()];

    private static AnswersAction Answers(params ushort[] n) => new(n);
    private static CaptureAction[] Steps(int n) => [.. Enumerable.Repeat(Key, n).SelectMany(k => k)];

    public static IReadOnlyList<CokTraceScenario> All { get; } =
    [
        // Rest YES (PROGRAM 9: the camp), COMBAT 8636, NEWECL 36, the temple: healing YES YES NO, TREASURE, COMBAT 89C0; the camp.
        new("start_fight_treasure", "New game: script 16 to the outpost", [Answers(0, 0, 0, 1), Start, new CokCampAction(false)],
            ["trace_start_fight_treasure/trace.txt"]),
        // Temple YES, shop YES, bank YES (NEWECL 35: the vault, back), bank NO; the camp.
        new("outpost_temple_shop_vault", "Load B, temple, shop, vault", [Answers(0, 0, 0, 1), Start, .. Steps(9), new CokCampAction(false)],
            ["trace_outpost_temple_shop_vault/trace.txt"]),
        // Leave YES (NEWECL 17), enter NO, ATTACK; the rest interrupted (vector 3), the camp.
        new("overland_fight_rest", "Load the gate save, overland",
            [Answers(0, 1, 0), Start, .. Steps(10), new CokCampAction(true), new CokCampAction(false)], ["trace_overland_fight_rest/trace.txt"]),
    ];

    public static IEnumerable<object[]> Names => All.Select(s => new object[] { s.Name });

    [DkkTraceTheory]
    [MemberData(nameof(Names))]
    public void Trace_matches(string name)
    {
        var s = All.First(x => x.Name == name);
        var replay = new CokTraceReplay(Fixtures!, DkkData.Open());
        var r = replay.Compare(s);
        output.WriteLine(r.ToString());
        Assert.True(r.Outcome == CaptureOutcome.Match, r.ToString());
        Assert.Equal(r.TraceTotal, r.TraceMatched);
        Assert.Equal(r.TraceTotal, r.VmSteps);
        Assert.DoesNotContain(r.Notes, n => n.StartsWith("start state differs", StringComparison.Ordinal));
        // Each run ended in a camp save: its byte 0xA06 is the previous mode the program held (DS:8C4F, which the camp leaves alone).
        var (folder, letter) = name switch
        {
            "start_fight_treasure" => ("save_outpost", 'B'), "outpost_temple_shop_vault" => ("save_vault", 'C'), _ => ("save_overland", 'D'),
        };
        var save = File.ReadAllBytes(Directory.EnumerateFiles(Path.Combine(Fixtures!, folder), $"SAVGAM{letter}.*").Single());
        Assert.Equal((save[GoldBox.Data.Module.Dkk.DkkSaveGame.OffPreviousMode], (byte)2),
            (replay.FinalPreviousMode, save[GoldBox.Data.Module.Dkk.DkkSaveGame.OffMode]));
        // The replay spends no time in a fight (a minute a round) or a rest: the minutes differ after the first fight,
        // the hours after the first rest. Everything before, the overland square included, agrees.
        var (fight, rest) = name switch { "start_fight_treasure" => (56, 319), "overland_fight_rest" => (448, 549), _ => (int.MaxValue, int.MaxValue) };
        Assert.DoesNotContain(r.Notes, n => System.Text.RegularExpressions.Regex.Match(n, @"before E (\d+): \$(\w+)") is { Success: true } m
            && int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) is var at
            && !(at > fight && m.Groups[2].Value is ("4BC7" or "4BC8")) && !(at > rest && m.Groups[2].Value == "4BCA"));
    }
}
