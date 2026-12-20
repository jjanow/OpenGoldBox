using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>
/// Curse's program start in the Client (docs/re/cotab-start-menu.md §1): the title menu (Play / Demo) before the start
/// menu, its time-out, the demo's start (disk 1, speed 9, script 82 with nobody in the party) and its end (the area
/// loop ended with the demo flag still set: the introduction and the 10 s menu follow). Needs GOLDBOX_COTAB_DIR.
/// </summary>
public class CotabTitleFlowTests
{
    private sealed class Host : IScreenHost
    {
        public List<IScreen> Pushed { get; } = [];
        public void Push(IScreen screen) => Pushed.Add(screen);
        public void Pop() { }
        public void Quit() { }
        public void SaveBindings() { }
    }

    private sealed class Rig : IDisposable
    {
        public required PartyMenuFlow Flow { get; init; }
        public required ScriptRunner Runner { get; init; }
        public required ClientPlayer Player { get; init; }
        public required PorViewArt Art { get; init; }
        public required IGameContent Content { get; init; }
        public required DirectoryInfo Temp { get; init; }
        public PorGame? Game { get; set; }

        public void Dispose()
        {
            Runner.Dispose();
            Temp.Delete(true);
        }
    }

    private static Rig Start(TimeSpan timeOut)
    {
        var dir = Environment.GetEnvironmentVariable("GOLDBOX_COTAB_DIR")!;
        var content = new CotabGameDirectory(dir);
        var art = PorViewArt.Load(content);
        var temp = Directory.CreateTempSubdirectory("goldbox-cotab-title-");
        var runner = new ScriptRunner();
        Rig? rig = null;
        var player = new ClientPlayer(runner, () => rig!.Game!.Memory) { Resources = ClientResources.Load(content), Game = () => rig!.Game };
        player.SaveFolder = temp.FullName;
        var who = new PorPlayer(player, player, player, player, QuickFight: true,
            ConfigureVm: vm => GoldBox.Characters.CotabVmHooks.Attach(vm, GoldBox.Characters.CotabProgram.Open(dir)));
        var flow = new PartyMenuFlow(runner.Ask, new PartyMenuTexts(null, player.Resources), null, null,
            new PorRoster(Path.Combine(temp.FullName, "por")), 1)
        {
            Cotab = new CotabMenuHooks
            {
                NewGame = (party, st) => rig!.Game = PorGame.CotabNewGame(content, art, party, who, 1, st),
                Load = _ => throw new InvalidOperationException("no load here"),
                Save = (_, _) => null,
                RosterFolder = Path.Combine(temp.FullName, "characters"),
                // the two catalogue texts of the title menu (root:0006, root:0025)
                Texts = new Dictionary<string, string>
                {
                    ["PartyMsg.TitlePrompt"] = "Curse of the Azure Bonds v1.3 ",
                    ["PartyMsg.TitleWords"] = "Play Demo",
                },
                TitleTimeOut = timeOut,
            },
            Resources = player.Resources,
        };
        return rig = new Rig { Flow = flow, Runner = runner, Player = player, Art = art, Content = content, Temp = temp };
    }

    [CotabStartMenuFlowTests.CotabDataFact]
    public void The_title_menu_comes_first_with_its_time_out_and_play_opens_the_start_menu()
    {
        using var r = Start(CotabTitle.StartTimeOut);
        r.Runner.Start(r.Flow.Run);
        var title = Assert.IsType<ChoiceRequest>(r.Runner.Pending);
        Assert.Equal(["Play", "Demo"], title.Items);
        Assert.Equal((TimeSpan.FromSeconds(30), CotabTitle.Demo), title.TimeOut);
        Assert.True(title.BlankScreen);
        Assert.Equal((byte)13, title.MenuPromptColour);
        r.Runner.Answer(CotabTitle.Play);
        Assert.IsType<PartyMenuRequest>(r.Runner.Pending); // the start menu tpov_00a7:01cc
        Assert.Null(r.Flow.Started);
        Assert.Null(r.Game);
    }

    [CotabStartMenuFlowTests.CotabDataFact]
    public void Escape_at_the_title_menu_is_not_the_demo()
    {
        using var r = Start(CotabTitle.StartTimeOut);
        r.Runner.Start(r.Flow.Run);
        r.Runner.Answer(null); // Escape answers 0, which is not D
        Assert.IsType<PartyMenuRequest>(r.Runner.Pending);
        Assert.Null(r.Flow.Started);
    }

    [CotabStartMenuFlowTests.CotabDataFact]
    public void Demo_starts_script_82_with_nobody_and_ends_with_the_demo_flag_set()
    {
        using var r = Start(CotabTitle.StartTimeOut);
        r.Runner.Start(r.Flow.Run);
        r.Runner.Answer(CotabTitle.Demo);
        var g = Assert.IsType<PorGame>(r.Flow.Started);
        Assert.Same(g, r.Game);
        Assert.True(g.Vm.NewGameAlternate); // DS:4FD5
        Assert.Equal(1, g.Memory.Disk);
        Assert.Equal(82, g.Vm.CurrentScript);
        // The script's own pauses, texts and its fight: every request answered as a pause that ran out.
        int asked = 0, delays = 0;
        byte speed = 0;
        while (r.Runner.Busy && asked < 20000)
        {
            asked++;
            if (r.Runner.Pending is DelayRequest)
            {
                delays++;
                speed = Math.Max(speed, g.Memory.GameSpeed);
            }
            r.Runner.Answer(null);
        }
        Assert.Null(r.Runner.Fault);
        Assert.False(r.Runner.Busy);
        Assert.True(delays > 0);
        Assert.Equal(9, speed); // root:01f6–0236: the demo's game speed
        // The area loop ended (vector 4 only, then the party removed): START's loop goes on with the demo flag set,
        // so the introduction and the title menu with the shorter time-out follow (root:02c7–031f).
        Assert.True(g.Loop.Ended);
        Assert.True(g.Vm.NewGameAlternate);
        Assert.Empty(g.Memory.Party!.Members);
        Assert.Equal(TimeSpan.FromSeconds(10), CotabTitle.TimeOut(startUp: false, afterDemo: g.Vm.NewGameAlternate));
    }

    /// <summary>The screen: the menu stands on a cleared screen (rows 0–23 black, DOSBox-X s120), its line on row 24;
    /// when the time runs out the menu answers D and the demo's game takes the screen.</summary>
    [CotabStartMenuFlowTests.CotabDataFact]
    public void The_screen_shows_the_menu_on_black_and_the_time_out_starts_the_demo()
    {
        using var r = Start(TimeSpan.FromMilliseconds(150));
        var host = new Host();
        var screen = new PartyMenuScreen(r.Flow, r.Runner, host, r.Art.Font, r.Player.Resources,
            new ClientArt(r.Content, r.Art, new ScreenPalette(), PorArtChoice.Dos), g => new ExploreScreen(g, r.Player, r.Runner, host));
        r.Runner.Start(r.Flow.Run);
        var input = new ActionInput(InputBindings.Defaults());
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        screen.Update(input);
        var f = new IndexedFrame(320, 200);
        screen.Draw(f, input);
        // Rows 0-190 black; row 191 may carry the lit word's top paper edge (Chrome.InverseEntry, shell presentation s211:
        // Curse's capitals fill their top row too).
        Assert.All(f.Pixels.Take(320 * 191), p => Assert.Equal(0, p));
        Assert.Contains(f.Pixels.Skip(320 * 192), p => p == 13); // the prompt's colour
        Assert.Contains(f.Pixels.Skip(320 * 192), p => p == 10);
        Assert.Null(r.Flow.Started);
        var until = DateTime.UtcNow.AddSeconds(5);
        while (r.Flow.Started is null && DateTime.UtcNow < until)
        {
            Thread.Sleep(20);
            input.Update(default, default, default, TimeSpan.FromMilliseconds(20), _ => null);
            screen.Update(input);
        }
        Assert.NotNull(r.Flow.Started);
        Assert.True(r.Flow.Started!.Vm.NewGameAlternate);
        input.Update(default, default, default, TimeSpan.FromMilliseconds(20), _ => null);
        screen.Update(input);
        Assert.Contains(host.Pushed, s => s is ExploreScreen);
    }
}
