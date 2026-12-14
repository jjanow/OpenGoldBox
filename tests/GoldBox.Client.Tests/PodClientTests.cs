using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Pod;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>
/// The Client's PoD path (PLAN step 3 G6, docs/re/pod-explore.md section 6): the game discriminator, its saves folder,
/// the refusals, the developer switch (<see cref="PodClient.Open"/>) and the player side on the logic thread
/// (<see cref="PodClientPlayer"/>).
/// </summary>
public class PodClientTests
{
    [Fact]
    public void Pod_has_its_own_path_and_saves_folder()
    {
        Assert.Equal(ClientGameKind.Pod, ClientGame.Of(GameProfiles.Pod));
        Assert.Equal(ClientGameKind.Pod, ClientGame.Of(new EclMemory(profile: EclProfiles.Pod110)));
        Assert.False(ClientGame.CurseProgram(ClientGameKind.Pod));
        string root = Path.Combine("x", "saves");
        Assert.Equal(Path.Combine(root, "pod"), ClientGame.SavesFolder(ClientGameKind.Pod, root));
        Assert.Equal(GameProfiles.Pod.Title, ClientGame.Title(ClientGameKind.Pod));
        Assert.StartsWith(GameProfiles.Pod.Title + ": shop", ClientGame.NotRead(ClientGameKind.Pod, "shop"));
        Assert.StartsWith("Secret of the Silver Blades", ClientGame.NotRead("x"));
        Assert.Equal("SHOP: NOT READ YET", ClientGame.RefusalLine("SHOP"));
    }

    [Fact]
    public void No_pod_run_opens_without_a_module_or_a_pod_folder()
    {
        // Playable since s185: no developer switch; no module and no game folder is no PoD run, and a module folder that
        // is not there is no PoD run either (PodClient.Open's catch, 540741d1: Program's own module error path reports it).
        Assert.Null(PodClient.Open(ClientOptions.Parse([]), null, Path.GetTempPath()));
        Assert.Null(PodClient.Open(ClientOptions.Parse(["--module", "nowhere"]), null, Path.GetTempPath()));
    }

    [Fact]
    public void The_text_window_wraps_at_38_columns_and_keeps_six_rows()
    {
        using var runner = new ScriptRunner();
        var p = new PodClientPlayer(runner, null);
        p.Print(string.Join(' ', Enumerable.Repeat("WORDS", 60)), false);
        var lines = p.Lines;
        Assert.Equal(PodClientPlayer.Rows, lines.Count);
        Assert.All(lines, l => Assert.True(l.Length <= PodClientPlayer.Columns));
        p.ClearText();
        Assert.Empty(p.Lines);
    }

    [Fact]
    public void A_refusal_waits_for_a_key_with_the_not_read_line()
    {
        using var runner = new ScriptRunner();
        var p = new PodClientPlayer(runner, null);
        runner.Start(() => p.Refused("FIGHT"));
        var k = Assert.IsType<KeyRequest>(runner.Pending);
        Assert.Equal("FIGHT: NOT READ YET", k.Prompt);
        runner.Answer(null);
        Assert.False(runner.Busy);
        Assert.Equal(["FIGHT"], p.Refusals);
    }

    [Fact]
    public void Pod_module_opens_under_the_switch_and_save_a_is_found()
    {
        if (!PodData.Present)
            return;
        var dir = TestImportCache.Import("pod-module", PodData.Dir!, importer: (g, o) => PodImporter.Import(g, o)).Dir;
        var pod = PodClient.Open(ClientOptions.Parse(["--module", dir, "--unplayable"]), null, Path.GetTempPath());
        Assert.NotNull(pod);
        var save = pod.SavePath("A", Path.Combine(Path.GetTempPath(), "goldbox-tests", "no-saves"));
        Assert.NotNull(save);
        using var runner = new ScriptRunner();
        var player = new PodClientPlayer(runner, pod.Content.ModuleTexts());
        var game = pod.NewGame(player, 1, save);
        Assert.Equal(6, game.Memory.Party!.Members.Count);
        // The area loop's entry on the logic thread: Rolf's welcome asks Yes / No (trace start_intro).
        runner.Start(() => game.Begin());
        var c = Assert.IsType<PodKeyMenuRequest>(runner.Pending); // YESNO: tpov_0108:2254's key menu (s186)
        Assert.Equal(2, c.Items.Count);
        runner.Dispose();
    }
}
