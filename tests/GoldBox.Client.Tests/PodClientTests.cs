using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Pod;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>Pools of Darkness opening as a module and its first steps on the shell's player.</summary>
[Collection("PodHostScreens")]
public class PodClientTests
{
    /// <summary>A damaged <c>module.json</c> is left to the common module check, whose message the main menu shows; it
    /// must not end the program at this first look (s227).</summary>
    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    public void A_damaged_module_is_not_opened_and_does_not_throw(string text)
    {
        var dir = Directory.CreateTempSubdirectory("gb-podbad-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(dir, "module.json"), text);
            Assert.Null(PodModule.Open(ClientOptions.Parse(["--module", dir]), null, Path.GetTempPath()));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void No_pod_run_opens_without_a_module_or_a_pod_folder()
    {
        // No module and no game folder is no PoD run; a module folder that is not there is none either (Program's own
        // module error path reports it).
        Assert.Null(PodModule.Open(ClientOptions.Parse([]), null, Path.GetTempPath()));
        Assert.Null(PodModule.Open(ClientOptions.Parse(["--module", "nowhere"]), null, Path.GetTempPath()));
    }

    [Fact]
    public void A_refusal_waits_for_a_key_with_the_not_read_line()
    {
        using var runner = new ScriptRunner();
        var p = new ClientPlayer(runner, () => new GoldBox.Core.Ecl.EclMemory());
        runner.Start(() => p.Refused("FIGHT"));
        var k = Assert.IsType<KeyRequest>(runner.Pending);
        Assert.Equal("FIGHT: NO PROGRAM DATA", k.Prompt);
        runner.Answer(null);
        Assert.False(runner.Busy);
        Assert.Equal(["FIGHT"], p.Refusals);
    }

    [Fact]
    public void The_module_opens_and_save_a_runs_to_rolfs_welcome()
    {
        if (!PodData.Present)
            return;
        var pod = PodRig.Open();
        var save = pod.SavePath("A", Path.Combine(Path.GetTempPath(), "goldbox-tests", "no-saves"));
        Assert.NotNull(save);
        using var runner = new ScriptRunner();
        PodGame game = null!;
        var player = pod.NewPlayer(runner, () => game, new MenuHighlight());
        player.TypesText = false;
        game = pod.NewGame(player, 1, save);
        Assert.Equal(6, game.Memory.Party!.Members.Count);
        // The area loop's entry on the logic thread: Rolf's welcome asks Yes / No (trace start_intro).
        runner.Start(() => game.Begin());
        var c = Assert.IsType<ChoiceRequest>(runner.Pending);
        Assert.Equal(2, c.Items.Count);
        Assert.NotEmpty(player.Text.Lines); // the welcome in the shell's text window
    }

    [Fact]
    public void A_new_game_shows_the_intro_the_title_pages_and_the_title_menu()
    {
        if (!PodData.Present)
            return;
        using var r = new PodRig(null, savesRoot: Path.Combine(Path.GetTempPath(), "goldbox-tests", "pod-no-saves"), rate: 50);
        Assert.Equal("intro", Assert.IsType<MovieRequest>(r.Runner.Pending).Name);
        r.Runner.Answer(null);
        r.Until(() => r.Runner.Pending is MovieRequest { Name: "titles" }, "the title pages");
        var f = r.Step();
        Assert.Contains(f.Pixels, p => p != 0); // a title picture on the screen
        r.Runner.Answer(null);
        Assert.Equal(["Play", "Demo"], r.NextLine(null, "the title menu").Items);
    }

    /// <summary>The start menu is the same training hall as the other games' (<see cref="HallMenuRequest"/>).</summary>
    [Fact]
    public void Play_opens_the_shells_training_hall()
    {
        if (!PodData.Present)
            return;
        using var r = new PodRig(null, savesRoot: Path.Combine(Path.GetTempPath(), "goldbox-tests", "pod-no-saves"), rate: 50);
        for (int films = 0; r.Runner.Pending is MovieRequest; films++)
        {
            Assert.True(films < 5);
            r.Runner.Answer(null);
            r.Until(() => r.Runner.Pending is MovieRequest or ChoiceRequest, "the next page");
        }
        r.Step(GameAction.Confirm); // Play
        r.Until(() => r.Runner.Pending is HallMenuRequest, "the hall");
        var hall = (HallMenuRequest)r.Runner.Pending!;
        Assert.StartsWith("CREATE", hall.Entries[0].Text);
        var f = r.Frame();
        Assert.Contains(Enumerable.Range(0, 37 * 8), x => f[16 + x, 12 * 8 + 3] != 0); // the list from row 12
    }
}
