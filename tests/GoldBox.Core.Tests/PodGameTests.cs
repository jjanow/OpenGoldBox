using GoldBox.Core.Explore;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD on the game host (<see cref="PodGame"/>, <see cref="PodAreaLoop"/>; docs/re/pod-explore.md): the shipped save
/// A from the imported module, the area loop's entry, and the walk of the DOSBox-X trace walk_a (PoD tpov_0040:2a30,
/// tpov_0068:0214, tpov_0068:0664) ending on the trace's last square.
/// </summary>
public class PodGameTests
{
    /// <summary>A player that answers menus from a queue and logs the rest.</summary>
    internal sealed class QueuePlayer : IPodPlayer
    {
        public Queue<ushort> Answers { get; } = new();
        public List<string> Log { get; } = [];
        public void Print(string text, bool clearFirst) => Log.Add("print " + text);
        public void PrintReturn() { }
        public void ClearText() => Log.Add("clear");
        public List<int> Pauses { get; } = [];
        public void Pause(int milliseconds) => Pauses.Add(milliseconds);
        public ushort Menu(string? prompt, IReadOnlyList<string> items, bool vertical)
        {
            Log.Add("menu " + string.Join("/", items));
            if (Answers.Count > 0)
                return Answers.Dequeue();
            // Past the script every menu answers 0; a flow still asking long after loops (s198): fail the test instead.
            if (++_dry > 500)
                throw new InvalidOperationException("the answers ran out 500 menus ago and the flow still asks: " + string.Join("/", items));
            return 0;
        }
        private int _dry;
        public int InputNumber() => 0;
        public string InputString() => " ";
        public void WaitKey() => Log.Add("key");
        /// <summary>The rest's key polls (<see cref="IPodPlayer.KeyWaiting"/>): each poll takes one; out of them, no key.</summary>
        public Queue<bool> KeysWaiting { get; } = new();
        public bool KeyWaiting() => KeysWaiting.Count > 0 && KeysWaiting.Dequeue();
        public void BottomLine(string text, byte ink, int milliseconds) => Log.Add($"bottom {text} {ink} {milliseconds}");
        public int? PickMember(string prompt) => 0;
        public void Refused(string what) => Log.Add("refused " + what);
        /// <summary>Key menu answers (word, false) / (key, true) taken before <see cref="Answers"/>.</summary>
        public Queue<(int, bool)> Keys { get; } = new();
        public (int Answer, bool Extended) MemberKeyMenu(string? prompt, IReadOnlyList<string> words)
        {
            if (Keys.Count == 0)
                return (Menu(prompt, words, false), false);
            Log.Add($"keys {prompt}|{string.Join("/", words)}");
            return Keys.Dequeue();
        }
        /// <summary>The lists with a word table (<see cref="IPodPlayer.ListKeys"/>) and their answers; out of answers, Exit.</summary>
        public List<PodListWindowSpec> Lists { get; } = [];
        public Queue<(byte, int?)> ListAnswers { get; } = new();
        public (byte Key, int? Row) ListKeys(string? prompt, IReadOnlyList<string> rows, PodListWindowSpec spec)
        {
            Lists.Add(spec);
            Log.Add("list " + string.Join("/", rows));
            return ListAnswers.Count > 0 ? ListAnswers.Dequeue() : ((byte)0x1B, null);
        }
        /// <summary>The last page shown.</summary>
        public IReadOnlyList<GoldBox.Core.Game.PodPageDraw> PageShown { get; private set; } = [];
        public void Page(IReadOnlyList<GoldBox.Core.Game.PodPageDraw> draws) => PageShown = [.. draws];
    }

    internal static string Module() =>
        TestImportCache.Import("pod-module", PodData.Dir!, importer: (g, o) => PodImporter.Import(g, o)).Dir;

    internal static PodGame ShippedA(QueuePlayer player)
    {
        var content = GameModule.OpenContent(Module());
        var game = new PodGame(content, player, 1);
        game.LoadSave(Path.Combine(Module(), "saves", "a.json"));
        return game;
    }

    [PodFact]
    public void Save_a_loads_the_party_and_enters_script_16()
    {
        var player = new QueuePlayer();
        var game = ShippedA(player);
        Assert.True(game.Memory.Party!.Members.Count > 0);
        Assert.Equal(0, game.Memory.PodGlobals[0x15]); // a new game: $0016 = 0, the entry picks script 16
        player.Answers.Enqueue(1); // No to the tour (trace walk_a)
        game.Begin();
        Assert.Equal(16, game.Vm.CurrentScript);
        Assert.NotNull(game.Map);
        Assert.Equal(4, game.Memory.GameMode);
    }

    /// <summary>PoD tpov_0055:16b9 CALL 1 reads the wall ahead again only after its redraw (PodViewFlags.LastRefresh);
    /// PoD tpov_0055:1285 CALL 2 always reads it (s176 lane A3: the encounter draw's C584 / C586 are tracked).</summary>
    [PodFact]
    public void Call_1_reads_the_wall_only_after_its_redraw()
    {
        var player = new QueuePlayer();
        var game = ShippedA(player);
        player.Answers.Enqueue(1);
        game.Begin();
        var p = game.Memory.Position;
        byte wall = GoldBox.Core.Explore.PodExplore.Wall(game.Map!, game.Vm.CurrentScript, (sbyte)p.X, (sbyte)p.Y, p.Facing);
        p.WallAhead = (byte)(wall ^ 0x5A);
        game.Memory.PodView.LastRefresh = null;
        game.Vm.Host.Call(1);
        Assert.Equal((byte)(wall ^ 0x5A), p.WallAhead); // no flag: the wall stays
        game.Memory.PodView.LastRefresh = new(GoldBox.Core.Explore.PodRedraw.View3D, false, 0);
        game.Vm.Host.Call(1);
        Assert.Equal(wall, p.WallAhead);
        p.WallAhead = (byte)(wall ^ 0x5A);
        game.Memory.PodView.LastRefresh = null;
        game.Vm.Host.Call(2);
        Assert.Equal(wall, p.WallAhead);
    }

    [PodFact]
    public void Walk_a_ends_on_the_traces_last_square()
    {
        var player = new QueuePlayer();
        var game = ShippedA(player);
        player.Answers.Enqueue(1);
        game.Begin();
        var kinds = new List<PodStepKind?>();
        void Do(PodCommand c)
        {
            if (game.Loop.Execute(c))
                kinds.Add(game.Loop.LastStep);
        }
        // walk_a: M, Up, Up, Left, Up, Up, Right, Up (M is the move mode, not a command here: decision s156).
        Do(PodCommand.Forward);
        Do(PodCommand.Forward);
        Do(PodCommand.TurnLeft);
        Do(PodCommand.Forward);
        Do(PodCommand.Forward);
        Do(PodCommand.TurnRight);
        Do(PodCommand.Forward);
        Assert.Equal([PodStepKind.Moved3D, PodStepKind.Moved3D, PodStepKind.Blocked, PodStepKind.Blocked, PodStepKind.Moved3D], kinds);
        if (PodTraceReplayTests.Fixtures is { } fx)
        {
            var dump = PodTraceDump.Read(Path.Combine(fx, "trace_walk_a", "trace.txt"));
            var p = game.Memory.Position;
            Assert.Equal(dump.Positions[^1].Pos, new byte[] { p.X, p.Y, p.Facing, p.WallAhead, p.EventByte });
        }
    }

    [PodFact]
    public void A_save_written_by_the_host_loads_back_equal()
    {
        var player = new QueuePlayer();
        var game = ShippedA(player);
        player.Answers.Enqueue(1);
        game.Begin();
        game.Loop.Execute(PodCommand.Forward);
        var doc = game.Save('B');
        var again = new PodGame(game.Content, new QueuePlayer(), 1);
        again.LoadEngineSave(doc);
        Assert.Equal(game.Memory.PodGlobals.ToArray(), again.Memory.PodGlobals.ToArray());
        Assert.Equal(game.Memory.Position.X, again.Memory.Position.X);
        Assert.Equal(game.Memory.Party!.Members.Count, again.Memory.Party!.Members.Count);
        Assert.Equal(game.Memory.Party.Members[0].Record, again.Memory.Party.Members[0].Record);
        Assert.Equal(game.Memory.Party.Members[0].Items.Count, again.Memory.Party.Members[0].Items.Count);
    }

    /// <summary>The DOSBox-X gate save (tests/fixtures-private/pod/dosbox-v1.10/saves/gate) with the game folder's members.</summary>
    private static PodGame? Gate(QueuePlayer player)
    {
        if (PodTraceReplayTests.Fixtures is not { } fx)
            return null;
        var pty = File.ReadAllBytes(Path.Combine(fx, "saves", "gate", "SAVGAMA.PTY"));
        byte[]? Read(string name) => Directory.EnumerateFiles(PodData.Dir!)
            .FirstOrDefault(f => string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase)) is { } f ? File.ReadAllBytes(f) : null;
        var game = new PodGame(GameModule.OpenContent(Module()), player, 1);
        game.LoadOriginal(pty, Read, 'A');
        return game;
    }

    /// <summary>
    /// trace_gate_newecl's keys on the host: the init's message, Left, Left (CALL 1 read the gate square's event byte
    /// 44, PoD tpov_0055:16b9), Up: "leaving Phlan?" Yes, NEWECL 17 into the overland (mode 3); then one overland move
    /// east (PoD tpov_0068:0153: $0025 + 1, $0017 / $0018 := the old square, twelve hours on the clock).
    /// </summary>
    [PodFact]
    public void Gate_walk_leaves_phlan_and_moves_on_the_overland()
    {
        var player = new QueuePlayer();
        if (Gate(player) is not { } game)
            return;
        game.Begin();
        Assert.Equal(0x2C, game.Memory.Position.EventByte); // as the trace's P: line before the turns
        game.Loop.Execute(PodCommand.TurnLeft);
        game.Loop.Execute(PodCommand.TurnLeft);
        player.Answers.Enqueue(0); // Yes
        game.Loop.Execute(PodCommand.Forward);
        Assert.Equal(17, game.Vm.CurrentScript);
        Assert.Equal(3, game.Memory.GameMode);
        var g = game.Memory.PodGlobals;
        byte x = g[0x24], y = g[0x25], hours = g[7];
        while (!game.Loop.ReadsKeys && !game.Loop.Ended)
            game.Loop.Execute(PodCommand.Pass);
        player.Answers.Clear();
        game.Loop.Execute(PodCommand.Travel, facing: 2);
        Assert.Equal(PodStepKind.MovedOverland, game.Loop.LastStep);
        Assert.Equal(Math.Min(x + 1, 37), g[0x24]);
        Assert.Equal(y, g[0x25]);
        Assert.Equal(x, g[0x16]);
        Assert.NotEqual(hours, g[7]);
    }
}
