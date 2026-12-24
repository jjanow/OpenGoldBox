using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dqk;
using GoldBox.Data.Module.Por;

namespace GoldBox.Client.Tests;

[Collection("PodHostScreens")] // Attach sets the host's static hooks
public sealed class DqkClientTests
{
    [DqkFact]
    public void The_module_opens_and_loads_the_shipped_save()
    {
        var dir = TestImportCache.Import("dqk-module", DqkData.Dir!, importer: (g, o) => DqkImporter.Import(g, o)).Dir;
        string[] args = ["--module", dir];
        Assert.Null(PodModule.Open(ClientOptions.Parse(args), null, Path.GetTempPath()));
        var module = DqkModule.Open(ClientOptions.Parse(args), null, Path.GetTempPath())!;
        Assert.Equal(GameProfiles.Dqk, module.Content.Game);
        // The fight's cast list reads the player's own resources: "Special" for the deity's spells, not "LEVEL 0"
        var words = module.NewPlayer(new ScriptRunner(), () => null, new MenuHighlight()).Chooser.Resources();
        Assert.Equal(["Special", "1st Level", "2nd Level", "3rd Level", "9th Level"], new[] { 0, 1, 2, 3, 9 }.Select(l => words.LevelName(l)));
        var none = Path.Combine(Path.GetTempPath(), "goldbox-tests", "no-saves");
        module.Attach(null);
        var save = module.SavePath("A", none);
        Assert.NotNull(save);
        using var runner = new ScriptRunner();
        GoldBox.Data.Pod.PodGame game = null!;
        game = module.NewGame(module.NewPlayer(runner, () => game, new MenuHighlight()), 1, save);
        Assert.Equal(6, game.Memory.Party!.Members.Count);
        Assert.NotNull(game.Kit);
        Assert.NotNull(game.Recalc);
    }

    [DqkFact]
    public void The_save_list_reads_her_save()
    {
        var file = DqkData.Open().Read("SAVGAMA.QSV")!;
        byte[] clock = [0, 5, 3, 14, 2, 1, 0]; // global bytes 4..10
        clock.CopyTo(file, 4);
        file[0x15] = 14;
        var folder = Path.Combine(Path.GetTempPath(), "goldbox-dqk-savebook-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "a.json");
            PorEngineSave.Write(path, DqkEngineSave.FromOriginal(file, null, new SaveModuleRef { Id = "dqk" }, 'A'));
            var plain = new SaveBook(new ClientSettings(), folder).Describe('A', path);
            Assert.Equal("AREA 14", plain.Area);
            Assert.Equal("0.01.02 14:35", plain.Time);
            var named = new SaveBook(new ClientSettings(), folder) { ModuleArea = id => id == 14 ? new AreaDocument { Id = 14, Name = "Caves" } : null };
            Assert.Equal("CAVES", named.Describe('A', path).Area);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>A range turns by one colour each Rate ticks of 1/72 second, down or up, whatever the frame rate.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Her_colour_cycles_turn_at_their_own_pace(bool down)
    {
        const double tick = 1000.0 / 72;
        VgaPalette Fresh()
        {
            var p = new VgaPalette();
            p.Load(40, [1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 4]);
            return p;
        }
        int[] Reds(VgaPalette p) => [.. Enumerable.Range(39, 6).Select(i => (int)p.Rgb6[3 * i])];
        var cycles = new DqkColourCycles();
        var colours = Fresh();
        cycles.Start([new ArtCycle { From = 40, To = 43, Rate = 6, Down = down }], 1000);
        cycles.Turn(colours, 1000 + 5.9 * tick);
        Assert.Equal([0, 1, 2, 3, 4, 0], Reds(colours));
        cycles.Turn(colours, 1000 + 6.1 * tick);
        Assert.Equal(down ? [0, 2, 3, 4, 1, 0] : [0, 4, 1, 2, 3, 0], Reds(colours));
        cycles.Turn(colours, 1000 + 11.9 * tick);
        Assert.Equal(down ? [0, 2, 3, 4, 1, 0] : [0, 4, 1, 2, 3, 0], Reds(colours));
        cycles.Turn(colours, 1000 + 24.1 * tick); // three more at once: back at the start
        Assert.Equal([0, 1, 2, 3, 4, 0], Reds(colours));
        cycles.Start(null, 0);
        cycles.Turn(colours, 99999);
        Assert.Equal([0, 1, 2, 3, 4, 0], Reds(colours));
    }
}
