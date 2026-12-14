using GoldBox.Client.Play;
using GoldBox.Core.Explore;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Pod;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>
/// The Client's PoD wiring (s176, docs/re/pod-explore.md "Host wiring"): lane B's VGA view drawn as the explore screen's
/// view (<see cref="PodClientView"/>) on save A after Rolf's welcome, against DOSBox-X's frame welcome_after (PoD
/// tpov_010e:0000's redraw, tpov_012a:0737's view: map 16 at (11, 2) facing S).
/// </summary>
public class PodClientWiringTests
{
    [Fact]
    public void The_explore_view_after_the_welcome_equals_dosbox()
    {
        if (!PodData.Present || Fixture("welcome_after.png") is not { } png)
            return;
        var dir = TestImportCache.Import("pod-module", PodData.Dir!, importer: (g, o) => PodImporter.Import(g, o)).Dir;
        var pod = PodClient.Open(ClientOptions.Parse(["--module", dir, "--unplayable"]), null, Path.GetTempPath())!;
        using var runner = new ScriptRunner();
        var player = new PodClientPlayer(runner, pod.Content.ModuleTexts());
        var game = pod.NewGame(player, 1, pod.SavePath("A", Path.Combine(Path.GetTempPath(), "goldbox-tests", "no-saves")));
        runner.Start(() => game.Begin());
        Assert.IsType<PodKeyMenuRequest>(runner.Pending); // YESNO: tpov_0108:2254's key menu (s186)
        runner.Answer((0, false)); // Yes: the tour's first step
        // the logic thread walks on until its next request (the tour's first line waits for a key)
        var until = DateTime.UtcNow.AddSeconds(10);
        while (runner.Pending is not KeyRequest && DateTime.UtcNow < until)
        {
            if (runner.Pending is DelayRequest)
                runner.Answer(null);
            Thread.Sleep(10);
        }
        Assert.IsType<KeyRequest>(runner.Pending);
        var view = PodClientView.Open((GameModule)pod.Content, null)!;
        var f = new IndexedFrame(320, 200);
        view.Draw(f, game);
        var bytes = File.ReadAllBytes(png);
        var (_, _, px) = IndexedPng.Decode(bytes);
        var rgb = IndexedPng.Palette(bytes)!;
        int Diff()
        {
            int diff = 0;
            for (int y = PodClientView.Y; y < PodClientView.Y + 88; y++)
                for (int x = PodClientView.X; x < PodClientView.X + 88; x++)
                {
                    var c = view.Screen.Palette.Colour(f[x, y]);
                    int k = px[y * 320 + x];
                    if (c != (rgb[3 * k], rgb[3 * k + 1], rgb[3 * k + 2]))
                        diff++;
                }
            return diff;
        }
        Assert.Equal(0, Diff());
        // s184: a fight's stills load their colours into the DAC (PodCombatDrawer: the ground, COMSPR, a CPIC keeping
        // 144..255); COMBAT's DS:D91E makes the next redraw put 32..179 back from DS:D21E (s183: the view came back
        // garbled)
        var module = (GameModule)pod.Content;
        foreach (var (name, id) in new[] { ("DUNGCOM", 1), ("COMSPR", 15), ("CPIC1", 1) })
            if (module.ArtData(name, id) is { } b && GoldBox.Data.Pod.PodStill.TryDecode(b) is { } still)
                view.LoadColours(still.Colours);
        Assert.NotEqual(0, Diff()); // the fight's colours in the DAC
        view.Draw(f, game);
        Assert.Equal(0, Diff());
        runner.Dispose();
    }

    /// <summary>Lane W2: a new game (no save) asks for the VACE intro, then TITLE's pages (PoD root:0002, ctl:0038), then
    /// the title menu Play / Demo on the menu widget's request.</summary>
    [Fact]
    public void A_new_game_shows_the_intro_the_title_pages_and_the_title_menu()
    {
        if (!PodData.Present)
            return;
        var dir = TestImportCache.Import("pod-module", PodData.Dir!, importer: (g, o) => PodImporter.Import(g, o)).Dir;
        var pod = PodClient.Open(ClientOptions.Parse(["--module", dir, "--unplayable"]), null, Path.GetTempPath())!;
        using var runner = new ScriptRunner();
        var player = new PodClientPlayer(runner, pod.Content.ModuleTexts());
        var game = pod.NewGame(player, 1, null);
        var flow = new PodGameFlow(game, new PodStartFiles(new PodRosterFolder(Path.Combine(Path.GetTempPath(), "goldbox-tests", "podw2-none"), null)), null);
        runner.Start(() => flow.Enter());
        Assert.Equal(new Screens.PodVaceRequest("intro"), runner.Pending);
        runner.Answer(null);
        Wait(runner, r => r is Screens.PodIntroRequest);
        Assert.IsType<Screens.PodIntroRequest>(runner.Pending);
        runner.Answer(null);
        Wait(runner, r => r is ChoiceRequest);
        var c = Assert.IsType<ChoiceRequest>(runner.Pending);
        Assert.Equal(["Play", "Demo"], c.Items);
        runner.Dispose();
    }

    private static void Wait(ScriptRunner runner, Func<PlayerRequest?, bool> until)
    {
        var end = DateTime.UtcNow.AddSeconds(10);
        while (!until(runner.Pending) && DateTime.UtcNow < end)
            Thread.Sleep(10);
    }

    private static string? Fixture(string name)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "dosbox-v1.10", "view", name);
            if (File.Exists(p))
                return p;
        }
        return null;
    }
}
