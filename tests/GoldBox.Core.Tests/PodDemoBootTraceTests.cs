using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's start under DOSBox-X with no key pressed (tests/fixtures-private/pod/dosbox-v1.10/trace_demo_boot, s176): the
/// main program root:0002, the introduction tpov_003d:00fc, the title menu's time-out (tpov_0108:1009, 3000
/// hundredths, answer DS:AAEC = 1 Demo), the start values tpov_0079:01d1 and the demo's speed. The dump before the
/// first instruction is <see cref="PodStart"/>'s state with the global byte 0x11 = 9, and the area loop runs script 4.
/// </summary>
public class PodDemoBootTraceTests
{
    private static readonly string? TracePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "dosbox-v1.10", "trace_demo_boot", "trace.txt");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class TraceFactAttribute : FactAttribute
    {
        public TraceFactAttribute()
        {
            if (TracePath is null)
                Skip = "needs the private trace pod/dosbox-v1.10/trace_demo_boot";
        }
    }

    /// <summary>PoD root:0002 with the title menu timed out (Demo): tpov_0079:01d1's globals and square, the demo's
    /// speed 9 (root:0002's loop), game mode 4, DS:880E = 1 and script 4 (the area loop tpov_0040:2a30).</summary>
    [TraceFact]
    public void Demo_boot_dump_is_the_start_values_with_the_demo_speed()
    {
        var lines = File.ReadAllLines(TracePath!);
        var b = Convert.FromHexString(lines.First(l => l.StartsWith("B:", StringComparison.Ordinal))[2..]);
        var g = lines.Where(l => l.StartsWith('G')).SelectMany(l => Convert.FromHexString(l.Split(':')[1])).ToArray();

        var vm = new EclVm(new EclMemory(profile: EclProfiles.Pod110), new ScriptedEclHost());
        PodStart.Apply(vm, PodStartKind.StartUp);
        var m = vm.Memory;
        m.PodGlobals[0x11] = 9; // the demo's speed (PodMainProgram's loop)
        Assert.Equal(m.PodGlobals.ToArray(), g);
        // B: 880D 880C A9F3–A9F7 A9F8 A9F9 A9FA A9FB C580 8800–8809 7DE6 8814 C594 880E
        Assert.Equal(4, b[1]);
        Assert.Equal(m.GameMode, b[1]);
        Assert.Equal((m.Position.X, m.Position.Y, m.Position.Facing), (b[2], b[3], b[4]));
        Assert.Equal(4, b[11]); // script 4, the demo
        Assert.Equal(1, b[25]); // DS:880E
        Assert.StartsWith("E 8014 ", lines.First(l => l.StartsWith("E ", StringComparison.Ordinal)), StringComparison.Ordinal);
        Assert.Equal(PodMainProgram.TimeoutAnswer, 1);
        Assert.Equal(TimeSpan.FromSeconds(30), PodMainProgram.Timeout(PodMainProgram.FirstTimeout));
    }
}
