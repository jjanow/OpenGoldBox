using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;
using GoldBox.Data.Por.Dosbox;
using Xunit.Abstractions;

namespace GoldBox.Core.Tests;

/// <summary>
/// The Dark Queen v1.1 golden trace (DOSBox-X, ECLTRACE.COM from tools/dosbox/ecltrace_dqk.s; recipe in the fixtures'
/// README): the headless VM with <c>EclProfiles.Dqk11</c>, started from the trace's own dump, follows the program
/// instruction for instruction (PC, opcode, flags, script id, game mode), and the host's step gives its squares.
/// </summary>
public class DqkTraceReplayTests(ITestOutputHelper output)
{
    /// <summary>
    /// ecltrace_dqk.s' "B:" line: mode, previous mode (words' low bytes), C9F0-C9F4, wall set, CA05, script id, vectors 4, 0
    /// and 1, ACBE ACBF C2DC B7A7, demo AE59; rewritten in the Pools hook's order. The party's items and effects are linked
    /// lists of another node form in memory, so the members are the shipped save's, whose records the dump must equal.
    /// </summary>
    private sealed class Dump : PodTraceDump
    {
        private DqkFiles _files = null!;

        public static Dump Read(string file, DqkFiles files)
        {
            var d = new Dump { _files = files };
            d.Load(file, 21);
            var b = d.DsBytes;
            var scripts = files.LoadBlock(1, b[9])!;
            byte[] p = [b[1], b[0], .. b[2..7], b[7], 0, b[8], 0, b[9], .. new byte[10], b[16], b[17], b[18], b[20]];
            Assert.Equal([scripts[18], scripts[19], .. scripts[2..4], .. scripts[6..8]], b[10..16]);
            for (int k = 0; k < 5; k++) // the vectors the dump leaves out are the script's own
                (p[12 + 2 * k], p[13 + 2 * k]) = (scripts[4 * k + 2], scripts[4 * k + 3]);
            d.DsBytes = p;
            return d;
        }

        public override void ApplyTo(EclVm vm)
        {
            DqkData.ApplyShippedSave(vm.Memory, _files);
            ApplyState(vm);
            Assert.Equal(Records.Count, vm.Memory.Party!.Members.Count);
        }
    }

    private static string? Fixtures { get; } = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "dqk", "dosbox-v1.1");
            if (Directory.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class DqkTraceFactAttribute : FactAttribute
    {
        public DqkTraceFactAttribute()
        {
            if (DqkData.Dir is null || Fixtures is null)
                Skip = DqkData.SkipReason + " and tests/fixtures-private/dqk/dosbox-v1.1";
        }
    }

    private const string File = "trace_palanthas_caergoth/trace.txt";

    /// <summary>Palanthas' arrival, the bar (Drink, Talk, Leave), the palace, Leave to Caergoth, four steps east, a turn and two refused steps.</summary>
    [DqkTraceFact]
    public void Palanthas_to_caergoth_matches()
    {
        var files = DqkData.Open();
        var replay = new PodTraceReplay(Fixtures!, EclProfiles.Dqk11, files, f => Dump.Read(f, files), id => files.Map(id)?.ToAreaMap());
        var step = new PodStepAction();
        var r = replay.Compare(new PodTraceScenario("palanthas_caergoth", "B, D, T, L, P, L, Up x 4, Right, Up x 2",
            [new AnswersAction(5, 0, 1, 2, 0, 6), new PodStartAction(), step, step, step, step, new PodTurnAction(), step, step], File));
        output.WriteLine(r.ToString());
        Assert.True(r.Outcome == CaptureOutcome.Match, r.ToString());
        Assert.Equal(281, r.TraceMatched);
        Assert.Equal(281, r.VmSteps);
        Assert.DoesNotContain(r.Notes, n => n.StartsWith("start state differs", StringComparison.Ordinal));
        Assert.DoesNotContain(r.Notes, n => n.StartsWith("step differs", StringComparison.Ordinal));
    }

    private const string LongFile = "trace_town_dragons_cave/trace.txt";

    /// <summary>
    /// Palanthas' temple, shop, inn (a camp and a save there), palace, then Caergoth: 24 steps to the three dragons, their
    /// fight (won), Captain Daenor, the ship, the cave of script 10 and its trap. The start is the shipped save with $0027 = 1
    /// (monsters at half their hit points).
    /// </summary>
    [DqkTraceFact]
    public void Town_dragons_cave_matches()
    {
        var files = DqkData.Open();
        var replay = new PodTraceReplay(Fixtures!, EclProfiles.Dqk11, files, f => Dump.Read(f, files), id => files.Map(id)?.ToAreaMap())
        {
            NpcFactory = id => files.Monster(id),
        };
        List<CaptureAction> actions = [new AnswersAction(1, 3, 4, 0, 6, 1, 0, 0, 0), new PodStartAction()];
        void Walk(char facing, string path)
        {
            foreach (char c in path)
            {
                if (c != facing)
                    actions.Add(new PodTurnAction());
                facing = c;
                actions.Add(new PodStepAction());
            }
        }
        Walk('E', "EEEEEEEEEESSSWWSSSSWSWSSWSS");
        Walk('N', "NENNWWNN");
        var r = replay.Compare(new PodTraceScenario("town_dragons_cave", "README", actions, LongFile));
        output.WriteLine(r.ToString());
        Assert.True(r.Outcome == CaptureOutcome.Match, r.ToString());
        Assert.Equal(1320, r.TraceMatched);
        Assert.Equal(1320, r.VmSteps);
        Assert.DoesNotContain(r.Notes, n => n.StartsWith("start state differs", StringComparison.Ordinal));
        Assert.DoesNotContain(r.Notes, n => n.StartsWith("step differs", StringComparison.Ordinal));
    }

    /// <summary>The program's records of the shipped party in memory are the save's, but for the list pointers.</summary>
    [DqkTraceFact]
    public void Loaded_records_are_the_saves()
    {
        var files = DqkData.Open();
        var dump = Dump.Read(Path.Combine(Fixtures!, File), files);
        var save = DqkSave.Read(files.Read("SAVGAMA.QSV")!);
        Assert.Equal(6, dump.Records.Count);
        var diffs = new SortedSet<int>();
        foreach (var (n, rec) in dump.Records)
        {
            Assert.Equal(0x19E, rec.Count);
            for (int i = 0; i < rec.Count; i++)
                if (rec[i] != save.Members[n].Record[i])
                    diffs.Add(i);
            Assert.Equal(dump.Effects.GetValueOrDefault(n)?.Count ?? 0, save.Members[n].Effects.Count);
            Assert.Equal(dump.Items.GetValueOrDefault(n)?.Count ?? 0, save.Members[n].Items.Count);
        }
        output.WriteLine(string.Join(" ", diffs.Select(x => x.ToString("X"))));
        Assert.True(diffs.All(x => x < 0x48), string.Join(" ", diffs.Select(x => x.ToString("X"))));
    }
}
