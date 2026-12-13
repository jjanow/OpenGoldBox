using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>PoD's main program root:0002 and its introduction tpov_003d:00fc / the wait tpov_003d:0000 (PoD), as read
/// (docs/re/pod-explore.md section 8).</summary>
public class PodMainProgramTests
{
    private sealed class Host(bool resume, params int[] answers) : IPodMainHost
    {
        private readonly Queue<int> _answers = new(answers);
        public List<string> Log { get; } = [];
        public bool Resume => resume;
        public void LoadResume() => Log.Add("load");
        public void RedrawAll() => Log.Add("redraw");
        public void Introduction() => Log.Add("intro");
        public int TitleMenu(int timeout) { Log.Add($"title {timeout}"); return _answers.Dequeue(); }
        public void StartMenu() => Log.Add("start menu");
        public void DrawInterface(bool overland) => Log.Add(overland ? "overland" : "3d");
        public void AreaLoop() => Log.Add("area loop");
        public void SoundWord(ushort word) => Log.Add($"sound {word}");
        public void StopSong() { }
    }

    private static EclVm Vm() => new(new EclMemory(profile: EclProfiles.Pod110), new ScriptedEclHost());

    /// <summary>PoD root:0002: Play → start menu, interface, area loop, reset, every pass.</summary>
    [Fact]
    public void Play_runs_the_start_menu_each_pass()
    {
        var vm = Vm();
        var host = new Host(false, 0);
        var p = new PodMainProgram(vm, host);
        p.Start();
        p.Pass();
        p.Pass();
        Assert.Equal(["intro", "title 3000", "start menu", "3d", "area loop", "start menu", "3d", "area loop"], host.Log);
        Assert.Equal(2, vm.Memory.Position.Facing); // the reset tpov_0079:08a7
        Assert.Equal(4, vm.Memory.PodGlobals[0x11]);
    }

    /// <summary>PoD root:0002: Demo → speed 9, no start menu; after the run the introduction and the second menu.</summary>
    [Fact]
    public void Demo_reruns_the_introduction_and_asks_again()
    {
        var vm = Vm();
        var host = new Host(false, 1, 0);
        var p = new PodMainProgram(vm, host);
        p.Start();
        Assert.True(p.Demo);
        p.Pass();
        Assert.Equal(["intro", "title 3000", "area loop", "sound 255", "intro", "title 5000", "sound 0"], host.Log);
        Assert.False(p.Demo);
        host.Log.Clear();
        p.Pass();
        Assert.Equal(["start menu", "3d", "area loop"], host.Log);
    }

    /// <summary>PoD root:0002 with ParamStr(1) = "1": the loader, the previous mode, no menus in any pass.</summary>
    [Fact]
    public void Resume_skips_the_menus()
    {
        var vm = Vm();
        var host = new Host(true);
        var p = new PodMainProgram(vm, host);
        p.Start();
        p.Pass();
        Assert.Equal(["load", "redraw", "area loop"], host.Log);
    }

    /// <summary>PoD tpov_003d:00fc: a key on the first page goes to the title page; timed out, page 2 then the title.</summary>
    [Fact]
    public void Introduction_pages_and_waits()
    {
        var a = new PodIntro();
        a.Key(TimeSpan.FromSeconds(1));
        Assert.Equal(PodIntroStep.Title, a.Step);
        a.Advance(TimeSpan.FromSeconds(20.9));
        Assert.Equal(PodIntroStep.Title, a.Step);
        a.Advance(TimeSpan.FromSeconds(21));
        Assert.Equal(PodIntroStep.Done, a.Step);

        var b = new PodIntro();
        b.Advance(TimeSpan.Zero);
        b.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(PodIntroStep.Second, b.Step);
        Assert.Equal(2, PodIntro.Block(b.Step));
        b.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(PodIntroStep.Title, b.Step);
        b.Key(TimeSpan.FromSeconds(11));
        Assert.Equal(PodIntroStep.Done, b.Step);
    }
}
