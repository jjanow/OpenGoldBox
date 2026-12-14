using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Pod;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>
/// s185 lane E: the PoD explore screen through Sasha's treasure (save <c>sasha</c>: a step onto the gate, Yes, the story)
/// against DOSBox-X's VGA frames (<c>pod/dosbox-v1.10/view/sasha_*.png</c>): the summary <c>tpov_004f:0b99</c> on its
/// framed screen, the loot menu <c>:107c</c> with the treasure picture PIC 0x81 in the view (<c>tpov_00ec:2ed1</c> in mode
/// 6) and the party list <c>tpov_00ec:07c0</c>, the take list <c>:0d89</c> alone on the screen with "Take", and the
/// treasure-left question in 10 and 15. Every frame is drawn by the screen with PoD's own font.
/// </summary>
[Collection("PodHostScreens")] // PodClientWiring.Attach sets the host's static hooks
public class PodAfterCombatScreenTests
{
    private sealed class Host : IScreenHost
    {
        public void Push(IScreen screen) { }
        public void Pop() { }
        public void Quit() { }
        public void SaveBindings() { }
    }

    /// <summary>The explore screen on a test save (<c>pod/dosbox-v1.10/saves/</c>) as the Client wires it, driven by
    /// injected actions; frames compared with DOSBox-X's (<c>view/</c>) through the view's DAC.</summary>
    private sealed class Rig : IDisposable
    {
        public readonly ScriptRunner Runner = new();
        public readonly PodClientPlayer Player;
        public readonly PodGame Game;
        private readonly PodExploreScreen screen;
        private readonly PodClientView view;
        private readonly ActionInput input = new(InputBindings.Defaults());
        private readonly PodClient _pod;

        public Rig(string pty)
        {
            var dir = TestImportCache.Import("pod-module", PodData.Dir!, importer: (g, o) => PodImporter.Import(g, o)).Dir;
            var pod = PodClient.Open(ClientOptions.Parse(["--module", dir, "--unplayable"]), null, Path.GetTempPath())!;
            _pod = pod;
            PodClientWiring.Attach(pod, null, null, 'A', null, PodData.Dir);
            view = PodClientWiring.View!;
            var module = (GameModule)pod.Content;
            var glyphs = module.ArtData(PodFont.Container, PodFont.Block)!;
            Player = new PodClientPlayer(Runner, pod.Content.ModuleTexts());
            Player.UseText(glyphs); // the text window as Program.cs sets it up
            Game = pod.NewGame(Player, 1, null);
            var game = Game;
            Player.TextColour = () => game.Memory.PodGlobals[0x38];
            Game.LoadOriginal(File.ReadAllBytes(pty), n => File.Exists(Path.Combine(PodData.Dir!, n)) ? File.ReadAllBytes(Path.Combine(PodData.Dir!, n)) : null, 'A');
            screen = new PodExploreScreen(pod, Game, Player, Runner, new Host(), new TextFont(glyphs),
                Path.Combine(Path.GetTempPath(), "goldbox-tests", "no-saves"), 'A');
        }

        public void Step(GameAction? a = null)
        {
            input.Update(default, default, default, TimeSpan.Zero, _ => null);
            if (a is { } x)
                input.Inject(x);
            screen.Update(input);
            screen.Draw(new IndexedFrame(320, 200), input); // a frame drawn each pass, as the Client does (BORDERS loaded)
        }

        public void Until(Func<bool> done, string what)
        {
            var end = DateTime.UtcNow.AddSeconds(30);
            while (!done())
            {
                Assert.True(DateTime.UtcNow < end, "waiting for " + what + ", pending " + Runner.Pending);
                Step();
                Thread.Sleep(5);
            }
        }

        public int Diff(string fixture, int x0 = 0, int y0 = 0, int w = 320, int h = 200, Func<byte, bool>? skip = null)
        {
            var f = new IndexedFrame(320, 200);
            screen.Draw(f, input);
            var bytes = File.ReadAllBytes(Fixture("view", fixture)!);
            var (_, _, px) = IndexedPng.Decode(bytes);
            var rgb = IndexedPng.Palette(bytes)!;
            int diff = 0;
            for (int y = y0; y < y0 + h; y++)
                for (int x = x0; x < x0 + w; x++)
                {
                    int k = px[y * 320 + x];
                    if (skip?.Invoke(f[x, y]) == true)
                        continue;
                    if (view.Screen.Palette.Colour(f[x, y]) != (rgb[3 * k], rgb[3 * k + 1], rgb[3 * k + 2]))
                        diff++;
                }
            return diff;
        }

        public GameModule Module => (GameModule)_pod.Content;

        public void Dispose() => Runner.Dispose();
    }

    /// <summary>
    /// s186 lane O: the gate save (trace gate_newecl's keys: Return, the turn west twice, the step onto the gate, Yes) to
    /// the overland, script 17: the outdoor picture BIGPIC1 0xF0 (<c>tpov_0111:0b1c</c>) in the frame <c>root:1557</c>
    /// with the party marker at ($0025 + 1, $0026 + 1) and no party list (<c>tpov_00ec:07c0</c>'s skip), rows 0–22 equal to
    /// DOSBox-X's VGA frame (<c>view/overland_vga.png</c>); then Encamp: the camp's redraw <c>tpov_00ec:2ed1</c> in mode 2
    /// (PIC 0x80 in the view window, the party list, the position line) and "the party makes camp..." at (1, 18), the
    /// whole screen equal to <c>view/camp_vga.png</c>. The colours a picture's cycling turns
    /// (<c>tpov_0111:0000</c>) are left out: their phase is the clock's.
    /// </summary>
    [Fact]
    public void The_overland_and_camp_screens_equal_dosbox()
    {
        if (!PodData.Present || Fixture("saves", "gate", "SAVGAMA.PTY") is not { } pty
            || Fixture("view", "overland_vga.png") is null || Fixture("view", "camp_vga.png") is null)
            return;
        using var r = new Rig(pty);
        var runner = r.Runner;
        r.Until(() => runner.Pending is not null || (r.Game.Loop.ReadsKeys && !runner.Busy), "the gate's text");
        if (runner.Pending is not null)
            r.Step(GameAction.Confirm);
        r.Until(() => r.Game.Loop.ReadsKeys && !runner.Busy && runner.Pending is null, "the area loop");
        r.Step(GameAction.TurnLeft);
        r.Step(GameAction.TurnLeft);
        r.Step(GameAction.Forward); // onto the gate: "Are you leaving Phlan?"
        r.Until(() => runner.Pending is PodKeyMenuRequest, "the gate's question");
        r.Step(GameAction.Confirm); // Yes: NEWECL 17, the overland
        r.Until(() => r.Game.Memory.GameMode == 3 && r.Game.Loop.ReadsKeys && !runner.Busy, "the overland");
        Func<int, Func<byte, bool>> cycled = id =>
        {
            var ranges = PodViewImport.ColourCycles(r.Module, id);
            return c => ranges.Any(g => c >= g.First && c < g.First + g.Count);
        };
        Assert.Equal(0, r.Diff("overland_vga.png", 0, 0, 320, 23 * 8, cycled(0xF0)));
        r.Step(GameAction.Encamp);
        r.Until(() => r.Game.Memory.GameMode == 2 && runner.Pending is not null, "the camp menu");
        Assert.Equal(0, r.Diff("camp_vga.png", skip: cycled(0x80)));
    }

    [Fact]
    public void Sashas_treasure_screens_equal_dosbox()
    {
        if (!PodData.Present || Fixture("saves", "sasha", "SAVGAMA.PTY") is not { } pty
            || Fixture("view", "sasha_summary.png") is null)
            return;
        using var r = new Rig(pty);
        var (runner, player) = (r.Runner, r.Player);
        r.Until(() => r.Game.Loop.ReadsKeys && !runner.Busy, "the area loop");
        r.Step(GameAction.Forward); // onto the gate: Sasha
        r.Until(() => runner.Pending is PodKeyMenuRequest, "Sasha's question"); // YESNO: tpov_0108:2254 (s186)
        // ECL PICTURE: Sasha's portrait (PIC block) in the view window in its own colours, the frame, the party list
        Assert.Equal(0, r.Diff("sasha_portrait.png")); // the whole frame: the position line tpov_00ec:301c on row 15 too
        r.Step(GameAction.Confirm); // Yes
        r.Until(() => runner.Pending is PodKeyMenuRequest, "the story's first WAITKEY");
        // WAITKEY tpov_0040:1641: the text window and the one word DS:0E34 lit on row 24
        Assert.Equal(0, r.Diff("sasha_waitkey.png"));
        for (int keys = 0; !(player.PageDraws.Count > 0 && runner.Pending is PodKeyMenuRequest); keys++)
        {
            Assert.True(keys < 10, "the summary did not come");
            r.Until(() => runner.Pending is KeyRequest or PodKeyMenuRequest, "the story's key waits, then the summary");
            if (player.PageDraws.Count == 0)
                r.Step(GameAction.Confirm); // WAITKEY's one-word menu (or the player's key wait without the program)
        }
        // the rows above 23 and the key word: the frame's BORDERS pieces, the lines at rows 3 / 5 / 7, the lit word
        Assert.Equal(0, r.Diff("sasha_summary.png"));
        r.Step(GameAction.Confirm);
        r.Until(() => player.Picture is not null && runner.Pending is PodKeyMenuRequest, "the loot menu");
        // the view square (PIC 0x81 in its own colours), the party list, the menu row; row 15 blank in mode 6
        Assert.Equal(0, r.Diff("sasha_loot.png"));
        r.Step(GameAction.MenuRight); // Take
        r.Step(GameAction.Confirm);
        r.Until(() => runner.Pending is ChoiceRequest { Vertical: true }, "the take list");
        Assert.Equal(0, r.Diff("sasha_take.png"));
        r.Step(GameAction.Cancel);
        r.Until(() => runner.Pending is PodKeyMenuRequest, "the loot menu again");
        r.Step(GameAction.Cancel); // Exit: treasure left
        r.Until(() => runner.Pending is PodKeyMenuRequest { Items.Count: 2 }, "the treasure-left question"); // tpov_0108:2254, No lit
        Assert.Equal(0, r.Diff("sasha_claim.png", 0, 17 * 8, 320, 8 * 8)); // the text window and the Yes / No row
    }

    /// <summary>The bowyer's Buy list (save <c>shop</c>, trace shop_buy): <c>tpov_0052:02e9</c>'s
    /// <c>tpov_0108:1d45</c>(DS:2AC0 "items : ", DS:3058 "Buy", 1, 1, 0x26, 0x12, ...): rows 1..15 of its window and the
    /// menu row equal DOSBox-X's (<c>view/shop_list.png</c>). The shop's own screen (its frame, the funds lines at rows 20
    /// and 21) is not drawn by the host yet.</summary>
    [Fact]
    public void The_shop_list_is_in_its_callers_window()
    {
        if (!PodData.Present || Fixture("saves", "shop", "SAVGAMA.PTY") is not { } pty || Fixture("view", "shop_list.png") is null)
            return;
        using var r = new Rig(pty);
        var runner = r.Runner;
        r.Until(() => r.Game.Loop.ReadsKeys && !runner.Busy, "the area loop");
        r.Step(GameAction.Forward); // onto the bowyer's door
        r.Until(() => runner.Pending is PodKeyMenuRequest, "the bowyer's question"); // YESNO: tpov_0108:2254 (s186)
        r.Step(GameAction.Confirm); // Yes
        r.Until(() => runner.Pending is PodKeyMenuRequest or ChoiceRequest { Vertical: false }, "the shop menu");
        r.Step(GameAction.Confirm); // Buy
        r.Until(() => runner.Pending is ChoiceRequest { Vertical: true }, "the Buy list");
        Assert.Equal(0, r.Diff("shop_list.png", 8, 8, 304, 15 * 8));
        Assert.Equal(0, r.Diff("shop_list.png", 0, 24 * 8, 320, 8));
    }

    private static string? Fixture(params string[] rel)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine([d.FullName, "tests", "fixtures-private", "pod", "dosbox-v1.10", .. rel]);
            if (File.Exists(p))
                return p;
        }
        return null;
    }
}
