using GoldBox.Client.Play;
using GoldBox.Core.Explore;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>The VGA 3D view of Pools of Darkness in the shell's window, its colours against DOSBox-X's (content, not layout).</summary>
[Collection("PodHostScreens")]
public class PodClientWiringTests
{
    [Fact]
    public void The_explore_view_after_the_welcome_equals_dosbox()
    {
        if (!PodData.Present || PodRig.Fixture("view", "welcome_after.png") is not { } png)
            return;
        var pod = PodRig.Open();
        using var runner = new ScriptRunner();
        GoldBox.Data.Pod.PodGame game = null!;
        var player = pod.NewPlayer(runner, () => game, new MenuHighlight());
        player.TypesText = false;
        game = pod.NewGame(player, 1, pod.SavePath("A", Path.Combine(Path.GetTempPath(), "goldbox-tests", "no-saves")));
        runner.Start(() => game.Begin());
        Assert.IsType<ChoiceRequest>(runner.Pending);
        runner.Answer(0); // Yes: the tour's first step
        // the logic thread walks on until its next request (the tour's first line waits for a key)
        var until = DateTime.UtcNow.AddSeconds(10);
        while (runner.Pending is null or DelayRequest && DateTime.UtcNow < until)
        {
            if (runner.Pending is DelayRequest)
                runner.Answer(null);
            Thread.Sleep(2);
        }
        Assert.True(runner.Pending is KeyRequest or ChoiceRequest, $"{runner.Pending}");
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
        // A fight's stills load their colours into the DAC (CombatArt.Pod: the ground, COMSPR, a CPIC keeping 144..255);
        // COMBAT's DS:D91E makes the next redraw put 32..179 back from DS:D21E.
        var module = (GameModule)pod.Content;
        foreach (var (name, id) in new[] { ("DUNGCOM", 1), ("COMSPR", 15), ("CPIC1", 1) })
            if (module.ArtData(name, id) is { } b && GoldBox.Data.Pod.PodStill.TryDecode(b) is { } still)
                view.LoadColours(still.Colours);
        Assert.NotEqual(0, Diff()); // the fight's colours in the DAC
        view.Draw(f, game);
        Assert.Equal(0, Diff());
    }

    /// <summary>The icon editor over the camp (s203): its icons' colours go to the DAC, and the camp picture that comes back
    /// is in its own colours again.</summary>
    [PodFact]
    public void The_camp_picture_gets_its_colours_back_after_the_icon_page()
    {
        var pod = PodRig.Open();
        var view = PodClientView.Open((GameModule)pod.Content, null)!;
        const int camp = 0x80;
        byte[] Colours(IndexedFrame f) => [.. Enumerable.Range(24, 88).SelectMany(y => Enumerable.Range(24, 88).SelectMany(x =>
        {
            var (r, g, b) = view.Screen.Palette.Colour(f[x, y]);
            return new[] { r, g, b };
        }))];
        var f = new IndexedFrame(320, 200);
        view.DrawPicture(f, camp);
        var before = Colours(f);
        view.LoadIconColours(new GoldBox.Data.Pod.PodColours(32, 224, new byte[224 * 3], [], []));
        Assert.NotEqual(before, Colours(f));
        view.DrawPicture(f, camp);
        Assert.Equal(before, Colours(f));
    }
}
