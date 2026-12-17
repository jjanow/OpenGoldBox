using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Pod;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client.Tests;

/// <summary>Pools of Darkness on the shell as the Client wires it (<see cref="PodModule"/>, <see cref="ClientPlayer"/>,
/// <see cref="ExploreScreen"/>), from a test save or a new game, driven by actions, keys and clicks.</summary>
internal sealed class PodRig : IDisposable
{
    public sealed class Host : IScreenHost
    {
        public void Push(IScreen screen) { }
        public void Pop() { }
        public void Quit() { }
        public void SaveBindings() { }
    }

    public readonly ScriptRunner Runner;
    public readonly PodModule Module;
    public readonly ClientPlayer Player;
    public readonly PodGame Game;
    public readonly ExploreScreen Screen;
    public readonly MenuHighlight Highlight = new();

    /// <summary>The automap, when the rig was given settings.</summary>
    public readonly AutomapSession Automap = null!;
    private readonly ActionInput input = new(InputBindings.Defaults());

    /// <summary>The module of the test data's PoD folder.</summary>
    public static PodModule Open() => PodModule.Open(
        ClientOptions.Parse(["--module", TestImportCache.Import("pod-module", PodData.Dir!, importer: (g, o) => PodImporter.Import(g, o)).Dir,
            "--unplayable"]), null, Path.GetTempPath())!;

    /// <param name="pty">A save (<c>SAVGAMA.PTY</c>), or null: a new game through the introduction.</param>
    /// <param name="rate">The delays' clock (<see cref="RunClock.Rate"/>).</param>
    /// <param name="savesRoot">A saves folder, or null: no saving.</param>
    /// <param name="settings">The player's settings: the engine's features on the player as the Client wires them (with
    /// <paramref name="savesRoot"/>); null: none.</param>
    /// <param name="before">Run on the module once attached, before its screen starts.</param>
    public PodRig(string? pty, double rate = 1, string? savesRoot = null, Action<PodModule>? before = null,
        ClientSettings? settings = null)
    {
        Runner = new ScriptRunner { Clock = new RunClock { Rate = rate } };
        Module = Open();
        Module.Attach(null, savesRoot, null, PodData.Dir);
        PodGame? game = null;
        Player = Module.NewPlayer(Runner, () => game, Highlight);
        Player.TypesText = false;
        if (settings is not null)
        {
            Module.Features(Player, () => game, settings, savesRoot!);
            Automap = new AutomapSession(settings, Player.Qol, () => { });
        }
        Game = game = Module.NewGame(Player, 1, null);
        Automap?.Attach(Game);
        if (pty is not null)
            Game.LoadOriginal(File.ReadAllBytes(pty), Beside, 'A');
        before?.Invoke(Module);
        Screen = Module.NewScreen(Game, Player, Runner, new Host(), Font(Module), Highlight);
    }

    private static byte[]? Beside(string name) =>
        Path.Combine(PodData.Dir!, name) is var p && File.Exists(p) ? File.ReadAllBytes(p) : null;

    public static TextFont Font(PodModule module) => new(((GameModule)module.Content).ArtData(PodFont.Container, PodFont.Block)!);

    /// <summary>A private fixture under <c>pod/dosbox-v1.10</c>, or null.</summary>
    public static string? Fixture(params string[] rel)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine([d.FullName, "tests", "fixtures-private", "pod", "dosbox-v1.10", .. rel]);
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    /// <summary>The rig on the test save <paramref name="name"/> at its first command read, or null without the data.</summary>
    public static PodRig? OnSave(string name, double rate = 1, string? savesRoot = null, ClientSettings? settings = null)
    {
        if (!PodData.Present || Fixture("saves", name, "SAVGAMA.PTY") is not { } pty)
            return null;
        var r = new PodRig(pty, rate, savesRoot, settings: settings);
        r.Until(() => r.AtCommands || r.Runner.Pending is ChoiceRequest or KeyRequest, "the save's first prompt");
        return r;
    }

    public bool AtCommands => Game.Loop.ReadsKeys && !Runner.Busy && Runner.Pending is null;

    /// <summary>A word line is asked (a menu, a yes / no).</summary>
    public ChoiceRequest? Line => Runner.Pending is ChoiceRequest { Vertical: false } c ? c : null;

    public IndexedFrame Step(GameAction? a = null, Keys? key = null)
    {
        input.Update(key is { } k ? new KeyboardState(k) : default, default, default, TimeSpan.Zero, _ => null);
        if (a is { } x)
            input.Inject(x);
        Screen.Update(input);
        return Frame();
    }

    public IndexedFrame Frame()
    {
        var f = new IndexedFrame(320, 200);
        Screen.Draw(f, input);
        return f;
    }

    public void Click(int x, int y) => Step(Screen.MapClick(new ScreenClick(x, y, false)));

    public void Until(Func<bool> done, string what)
    {
        var end = DateTime.UtcNow.AddSeconds(30);
        while (!done())
        {
            if (DateTime.UtcNow >= end || Runner.Fault is not null)
                throw new InvalidOperationException($"waiting for {what}, pending {Runner.Pending}, fault {Runner.Fault}");
            Step();
            Thread.Sleep(2);
        }
    }

    /// <summary>The line asked after the one now pending has been answered.</summary>
    public ChoiceRequest NextLine(PlayerRequest? after, string what)
    {
        Until(() => Line is { } c && !ReferenceEquals(c, after), what);
        return Line!;
    }

    public void Dispose() => Runner.Dispose();
}
