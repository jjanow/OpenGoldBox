using System.Diagnostics;
using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Data.Pod;

namespace GoldBox.Client.Screens;

/// <summary>
/// Pools of Darkness's exploring screen (PLAN step 3 G6, docs/re/pod-explore.md section 4): the command loop
/// <c>tpov_0068:0214</c> (PoD) on <see cref="PodAreaLoop"/>, the text window, the party list and the bottom row (the
/// command line or what the logic waits for). The view is a placeholder until the VGA view lane's renderer
/// (<see cref="ViewDrawer"/>): the loaded map from above in 3D, the overland square outdoors. Keys as decided in s156 for
/// every module: Up steps, Left / Right / Down turn, Home / End pick the member, the words by their letters (A, C, V, E,
/// S, L) or ',' / '.' and Return; the overland's arrows and the keypad's corners travel. The pad and the mouse reach
/// everything (the pad's bindings are the explore screen's; a click on a word runs it, on the view steps or turns).
/// </summary>
public sealed partial class PodExploreScreen : IScreen
{
    private const int MapX = 8, MapY = 8, Cell = 6, ListCol = 19, StatusRow = 15, TextRow = 17, PromptRow = 23, MenuRow = 24;

    private readonly PodClient _client;
    private readonly PodGame _game;
    private readonly PodClientPlayer _player;
    private readonly ScriptRunner _runner;
    private readonly IScreenHost _host;
    private readonly TextFont _font;
    private readonly string[] _words;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly string _savesRoot;
    private readonly char _slot;
    private int _lit;
    private int _selected;
    private string _typed = "";
    private PlayerRequest? _shown;
    private TimeSpan _delayEnd;
    private string? _fault;
    private TimeSpan _nextPass;
    /// <summary>The fight's screen and menu (the host's fight hook runs its rounds here, <see cref="PodCombatClient"/>).</summary>
    private readonly PodCombatClient _combat;

    /// <summary>The fight part (smoke checks).</summary>
    public PodCombatClient Combat => _combat;
    private readonly PodGameFlow? _flow;
    private bool _over;

    /// <summary>The VGA view lane's renderer (lane B): draws the view of <see cref="PodGame"/> into the frame; null = the
    /// placeholder map.</summary>
    public static Action<IndexedFrame, PodGame>? ViewDrawer { get; set; }

    /// <summary>The GBC party tools on PoD (<see cref="PartyToolsScreen"/> with <see cref="PartyToolsContext.ForPod"/>),
    /// opened by Controls while the game waits for nothing; null (or a null screen: no tool on) = not offered.</summary>
    public Func<IScreenHost, IScreen?>? PartyTools { get; init; }

    public PodExploreScreen(PodClient client, PodGame game, PodClientPlayer player, ScriptRunner runner, IScreenHost host,
        TextFont font, string savesRoot, char slot)
    {
        _client = client;
        _game = game;
        _player = player;
        _runner = runner;
        _host = host;
        _font = font;
        _savesRoot = savesRoot;
        _slot = slot;
        // DS:2F3A (PoD): "Move Area Cast View Encamp Search Look"; the Move word is dropped (decision s156: one scheme,
        // the arrows walk), so the words are entries 1–6 of the program's menu.
        var line = client.Content.ModuleTexts()?.GetValueOrDefault("PodExplore.CommandLine");
        var all = line?.Split(' ', StringSplitOptions.RemoveEmptyEntries) ?? [];
        _words = all.Length == 7 ? all[1..] : ["AREA", "CAST", "VIEW", "ENCAMP", "SEARCH", "LOOK"];
        _combat = new PodCombatClient(game, runner, font);
        _flow = client.Flow?.Invoke(game); // the intro, title and start menu, the end game (lane W2); null: the area loop at once
        _runner.Start(() =>
        {
            if (_flow is { } f)
                f.Enter();
            else
                _game.Begin();
        });
    }

    private bool Idle => !_runner.Busy;
    private EclMemory M => _game.Memory;

    // ---- Input ---------------------------------------------------------------------------------------------------

    public GameAction? MapClick(ScreenClick click)
    {
        if (_combat.Screen.Active)
            return _combat.Screen.MapClick(click);
        int col = click.X / 8, row = click.Y / 8;
        if (row == MenuRow)
        {
            if (_runner.Pending is ChoiceRequest { Vertical: false } c)
            {
                int x = _menu?.PromptText.Length ?? 0;
                for (int i = 0; i < c.Items.Count; i++)
                {
                    if (col >= x && col < x + c.Items[i].Length)
                    {
                        _selected = i;
                        _menuState.Lit = (byte)(i + 1); // the widget's lit word (Return answers it)
                        return GameAction.Confirm;
                    }
                    x += c.Items[i].Length + 1;
                }
                return null;
            }
            if (_runner.Pending is PodKeyMenuRequest k)
            {
                // the key menu (tpov_0108:1009: the shop, the loot menu...): a click lights the word, Return answers it
                int x = k.Prompt?.Length ?? 0;
                for (int i = 0; i < k.Items.Count; i++)
                {
                    if (col >= x && col < x + k.Items[i].Length)
                    {
                        _menuState.Lit = (byte)(i + 1);
                        return GameAction.Confirm;
                    }
                    x += k.Items[i].Length + 1;
                }
                return null;
            }
            if (Idle)
            {
                int x = 0;
                for (int i = 0; i < _words.Length; i++)
                {
                    if (col >= x && col < x + _words[i].Length)
                    {
                        _lit = i;
                        return GameAction.Confirm;
                    }
                    x += _words[i].Length + 1;
                }
            }
            return null;
        }
        if (_runner.Pending is ChoiceRequest { Vertical: true } v && row >= TextRow && row < PromptRow
            && ListFirst(v.Items.Count) + row - TextRow < v.Items.Count)
        {
            _selected = ListFirst(v.Items.Count) + row - TextRow;
            return GameAction.Confirm;
        }
        if (_runner.Pending is KeyRequest)
            return GameAction.Confirm;
        if (Idle && click.X >= MapX && click.X < MapX + 16 * Cell && click.Y >= MapY && click.Y < MapY + 16 * Cell)
        {
            int vy = click.Y - MapY, vx = click.X - MapX;
            if (vy < 5 * Cell)
                return GameAction.Forward;
            if (vy >= 11 * Cell)
                return GameAction.TurnAround;
            return vx < 8 * Cell ? GameAction.TurnLeft : GameAction.TurnRight;
        }
        return null;
    }

    public void Hover(int x, int y)
    {
        if (_combat.Screen.Active)
            _combat.Screen.Hover(x, y);
    }

    public void Update(ActionInput input)
    {
        if (_combat.Screen.Active && _runner.Fault is null)
        {
            _combat.Screen.Update(input);
            return;
        }
        if (_runner.Fault is { } fault && _fault is null)
        {
            _fault = fault.GetType().Name + ": " + fault.Message;
            Console.Error.WriteLine("PoD logic: " + fault);
        }
        if (input.Pressed(GameAction.Controls) && Idle && _runner.Pending is null && PartyTools?.Invoke(_host) is { } tools)
        {
            _host.Push(tools);
            return;
        }
        if (_runner.Pending is { } pending)
        {
            if (!ReferenceEquals(pending, _shown))
            {
                _shown = pending;
                _selected = pending is ChoiceRequest ch ? Math.Clamp(ch.Selected, 0, Math.Max(0, ch.Items.Count - 1)) : 0;
                _typed = "";
                _delayEnd = _clock.Elapsed + (pending is DelayRequest d ? d.Duration : TimeSpan.Zero);
            }
            if (!UpdatePicture(pending, input) && !UpdateMenu(pending, input) && !UpdateKeys(pending, input))
                Answer(pending, input);
            return;
        }
        if (!Idle)
            return;
        _shown = null;
        if (_game.Loop.Ended || _game.Quit)
        {
            // The area loop left or the program ended: the flow's next pass, the ending and restart, or the end (lane W2).
            if (_over)
                return;
            if (_flow is null)
            {
                _over = true;
                return;
            }
            _runner.Start(() =>
            {
                if (!_flow.AreaLoopEnded())
                    _over = true;
            });
            return;
        }
        if (!_game.Loop.ReadsKeys)
        {
            // No key read (the overland with $0024 = 0, any other mode): the loop goes on by itself.
            if (_clock.Elapsed >= _nextPass)
            {
                _nextPass = _clock.Elapsed + TimeSpan.FromMilliseconds(250);
                Run(PodCommand.Pass);
            }
            return;
        }
        CommandLine(input);
    }

    private void Run(PodCommand command, byte facing = 0) => _runner.Start(() => _game.Loop.Execute(command, facing));

    private void Hook(Action<PodGame>? hook, string what) =>
        _runner.Start(() =>
        {
            if (hook is not null)
                hook(_game);
            else
                _player.Refused(what);
        });

    private void CommandLine(ActionInput input)
    {
        if (input.NewInput is (InputDevice.Keyboard, "OemComma" or "OemPeriod"))
        {
            int n = _words.Length;
            _lit = input.NewInput is (InputDevice.Keyboard, "OemComma") ? (_lit + n - 1) % n : (_lit + 1) % n;
            return;
        }
        if (input.Pressed(GameAction.SaveAnywhere))
        {
            var path = PodClient.WriteSave(_game, _slot, _savesRoot);
            Console.Error.WriteLine($"PoD save {_slot}: {path}");
            return;
        }
        int? word = input.Pressed(GameAction.Confirm) ? _lit
            : input.Pressed(GameAction.AreaMap) ? 0
            : input.Pressed(GameAction.Cast) ? 1
            : input.Pressed(GameAction.View) ? 2
            : input.Pressed(GameAction.Encamp) ? 3
            : input.Pressed(GameAction.Search) ? 4
            : input.Pressed(GameAction.Look) ? 5
            : null;
        bool overland = !_game.Loop.InView3D;
        if (word is { } w)
        {
            _lit = w;
            switch (w)
            {
                case 0: if (!overland) Run(PodCommand.Area); break;
                case 1: Hook(_client.Hooks.Cast, "CAST"); break;
                case 2: Hook(_client.Hooks.View, "VIEW"); break;
                case 3: Run(PodCommand.Encamp); break;
                case 4: if (!overland) Run(PodCommand.Search); break;
                case 5: if (!overland) Run(PodCommand.Look); break;
            }
            return;
        }
        // The words go first: the pad's shoulders are Look / Encamp here, its triggers pick the member (as ExploreScreen).
        if (input.Pressed(GameAction.PreviousMember) || input.Pressed(GameAction.NextMember))
        {
            // Home / End: the member pick (PoD tpov_00aa:2f7b from the command loop; PoR's rule until read [?]).
            if (M.Party is { } party)
                GoldBox.Core.Game.PartyMenu.Select(party, input.Pressed(GameAction.NextMember) ? 1 : -1);
            return;
        }
        if (overland)
        {
            byte? f = input.Pressed(GameAction.Forward) ? 0 : input.Pressed(GameAction.StepUpRight) ? 1
                : input.Pressed(GameAction.TurnRight) ? 2 : input.Pressed(GameAction.StepDownRight) ? 3
                : input.Pressed(GameAction.TurnAround) ? 4 : input.Pressed(GameAction.StepDownLeft) ? 5
                : input.Pressed(GameAction.TurnLeft) ? 6 : input.Pressed(GameAction.StepUpLeft) ? 7 : null;
            if (f is { } facing)
                Run(PodCommand.Travel, facing);
            return;
        }
        if (input.Pressed(GameAction.Forward)) Run(PodCommand.Forward);
        else if (input.Pressed(GameAction.TurnLeft)) Run(PodCommand.TurnLeft);
        else if (input.Pressed(GameAction.TurnRight)) Run(PodCommand.TurnRight);
        else if (input.Pressed(GameAction.TurnAround)) Run(PodCommand.TurnAround);
    }

    private void Answer(PlayerRequest pending, ActionInput input)
    {
        switch (pending)
        {
            case DelayRequest:
                if (_clock.Elapsed >= _delayEnd || input.SkipsPause)
                    _runner.Answer(null);
                break;
            case KeyRequest:
                if (input.NewInput is not null || input.Pressed(GameAction.Confirm) || input.Pressed(GameAction.Cancel))
                    _runner.Answer(null);
                break;
            case ChoiceRequest c:
            {
                int n = c.Items.Count;
                bool prev = c.Vertical ? input.Pressed(GameAction.MenuUp) : input.Pressed(GameAction.MenuLeft);
                bool next = c.Vertical ? input.Pressed(GameAction.MenuDown) : input.Pressed(GameAction.MenuRight);
                if (prev) _selected = (_selected + n - 1) % n;
                if (next) _selected = (_selected + 1) % n;
                if (input.Pressed(GameAction.Confirm))
                {
                    _runner.Answer(_selected);
                    return;
                }
                if (input.Pressed(GameAction.Cancel) && c.CancelIndex is { } ci)
                {
                    _runner.Answer(ci);
                    return;
                }
                if (input.NewInput is (InputDevice.Keyboard, var name) && name.Length == 1 && char.IsAsciiLetterOrDigit(name[0]))
                    for (int i = 0; i < n; i++)
                        if (c.HotkeyOf(i) == char.ToUpperInvariant(name[0]))
                        {
                            _runner.Answer(i);
                            return;
                        }
                break;
            }
            case TextRequest t:
                if (input.Pressed(GameAction.Confirm))
                {
                    _runner.Answer(_typed);
                    return;
                }
                if (input.NewInput is (InputDevice.Keyboard, "Back") && _typed.Length > 0)
                    _typed = _typed[..^1];
                else if (input.NewInput is (InputDevice.Keyboard, var key) && DosKeys.Printable(key, input.NewShifted) is { } ch
                         && _typed.Length < t.MaxLength && (!t.Numeric || char.IsAsciiDigit(ch)))
                    _typed += ch;
                break;
            default:
                _runner.Answer(null);
                break;
        }
    }

    // ---- Drawing -------------------------------------------------------------------------------------------------

    public void Draw(IndexedFrame frame, ActionInput input)
    {
        if (_combat.Screen.Active)
        {
            _combat.Screen.Draw(frame, input);
            return;
        }
        frame.Clear(0);
        if (DrawPicture(frame))
            return;
        if (DrawPage(frame)) // the View page, Modify (PodExploreScreen.Keys.cs)
        {
            DrawBottom(frame);
            return;
        }
        if (ViewDrawer is { } view && _game.Loop.InView3D)
            view(frame, _game);
        else if (_game.Loop.InView3D)
            DrawMap(frame);
        else
            DrawOverland(frame);
        DrawParty(frame);
        var p = M.Position;
        var g = M.PodGlobals;
        // The position line: the square and facing as the program keeps them, the clock counters $0005–$000B.
        string status = _game.Loop.InView3D
            ? $"{p.X},{p.Y} {FacingNames[p.Facing % 8]}  ECL {_game.Vm.CurrentScript}"
            : $"OVERLAND {g[PodExplore.OverlandXByte]},{g[PodExplore.OverlandYByte]}  ECL {_game.Vm.CurrentScript}";
        Chrome.Text(frame, _font, 1, StatusRow, status, Chrome.Cyan);
        Chrome.Text(frame, _font, 24, StatusRow, $"{g[10]:00}/{g[9] + 1:00} {g[7]:00}:{g[6]}{g[5]}", Chrome.Grey);
        var lines = _player.Lines;
        if (DrawList(frame))
        {
            // the vertical list through PodListWindow (PodExploreScreen.Keys.cs)
        }
        else if (_player.TextFrame is { } tf)
        {
            // Lane B2's text window (PoD root:4c88): rows 17–22, columns 1–38 of the player's text frame.
            for (int y = 8 * TextRow; y < 8 * PromptRow; y++)
                Array.Copy(tf.Pixels, y * 320 + 8, frame.Pixels, y * frame.Width + 8, 38 * 8);
        }
        else
            for (int i = 0; i < lines.Count; i++)
                Chrome.Text(frame, _font, 1, TextRow + i, Cut(lines[i], 38), Chrome.White);
        if (_fault is not null)
            Chrome.Text(frame, _font, 0, PromptRow, Cut(_fault, 40), Chrome.LightRed);
        DrawBottom(frame);
    }

    private void DrawBottom(IndexedFrame frame)
    {
        if (DrawMenu(frame) || DrawKeyMenu(frame))
            return;
        switch (_runner.Pending)
        {
            case ChoiceRequest { Vertical: false } c:
            {
                int x = 0;
                for (int i = 0; i < c.Items.Count && x < 40; i++)
                {
                    Chrome.Text(frame, _font, x, MenuRow, Cut(c.Items[i], 40 - x), i == _selected ? Chrome.White : Chrome.Green);
                    x += c.Items[i].Length + 1;
                }
                return;
            }
            case KeyRequest k:
                Chrome.Text(frame, _font, 0, MenuRow, Cut(k.Prompt ?? "", 40), k.Prompt?.EndsWith("NOT READ YET", StringComparison.Ordinal) == true ? Chrome.Yellow : Chrome.White);
                return;
            case TextRequest t:
                Chrome.Text(frame, _font, 0, MenuRow, Cut(t.Prompt + _typed + "_", 40), Chrome.White);
                return;
            case null when Idle && _game.Loop.ReadsKeys:
            {
                int x = 0;
                bool overland = !_game.Loop.InView3D;
                for (int i = 0; i < _words.Length && x < 40; i++)
                {
                    bool dim = overland && i != 1 && i != 2 && i != 3;
                    byte colour = dim ? Chrome.Grey : i == _lit ? Chrome.White : Chrome.Green;
                    Chrome.Text(frame, _font, x, MenuRow, Cut(_words[i], 40 - x), colour);
                    x += _words[i].Length + 1;
                }
                return;
            }
        }
    }

    /// <summary>The first row a vertical list shows: the window (rows TextRow..PromptRow − 1) follows the selection.</summary>
    private int ListFirst(int count)
    {
        int rows = PromptRow - TextRow;
        return Math.Clamp(_selected - rows + 1, 0, Math.Max(0, count - rows));
    }

    private static readonly string[] FacingNames = ["N", "NE", "E", "SE", "S", "SW", "W", "NW"];

    private static string Cut(string s, int n) => s.Length <= n ? s : s[..Math.Max(0, n)];

    /// <summary>The placeholder view: the loaded GEO block from above (walls as lines, the party's square and facing).</summary>
    private void DrawMap(IndexedFrame f)
    {
        f.FillRect(MapX - 1, MapY - 1, 16 * Cell + 2, 16 * Cell + 2, 8);
        f.FillRect(MapX, MapY, 16 * Cell, 16 * Cell, 0);
        if (_game.Map is not { } map)
            return;
        int script = _game.Vm.CurrentScript;
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                int px = MapX + x * Cell, py = MapY + y * Cell;
                if (PodExplore.Wall(map, script, x, y, Facing.North) != 0) f.FillRect(px, py, Cell, 1, 7);
                if (PodExplore.Wall(map, script, x, y, Facing.South) != 0) f.FillRect(px, py + Cell - 1, Cell, 1, 7);
                if (PodExplore.Wall(map, script, x, y, Facing.West) != 0) f.FillRect(px, py, 1, Cell, 7);
                if (PodExplore.Wall(map, script, x, y, Facing.East) != 0) f.FillRect(px + Cell - 1, py, 1, Cell, 7);
            }
        var p = M.Position;
        if (p.X < 16 && p.Y < 16)
        {
            int cx = MapX + p.X * Cell + 3, cy = MapY + p.Y * Cell + 3;
            f.FillRect(cx, cy, 2, 2, 14);
            int dx = PodExplore.Dx[p.Facing % 9], dy = PodExplore.Dy[p.Facing % 9];
            f.FillRect(cx + dx * 2, cy + dy * 2, 2, 2, 12);
        }
    }

    /// <summary>The placeholder overland: the 38 × 15 grid with the party's square ($0025 / $0026).</summary>
    private void DrawOverland(IndexedFrame f)
    {
        const int W = 4;
        f.FillRect(MapX - 1, MapY - 1, 38 * W + 2, 15 * W + 2, 8);
        f.FillRect(MapX, MapY, 38 * W, 15 * W, 2);
        var g = M.PodGlobals;
        int x = g[PodExplore.OverlandXByte], y = g[PodExplore.OverlandYByte];
        if (x < 38 && y < 15)
            f.FillRect(MapX + x * W, MapY + y * W, W, W, 14);
    }

    private void DrawParty(IndexedFrame f)
    {
        if (M.Party is not { } party)
            return;
        Chrome.Text(f, _font, ListCol + 1, 1, "NAME", Chrome.White);
        Chrome.Text(f, _font, 36, 1, "HP", Chrome.White);
        for (int i = 0; i < party.Members.Count && i < 8; i++)
        {
            var c = party.Members[i];
            byte colour = ReferenceEquals(c, party.Current) ? Chrome.White : Chrome.Green;
            Chrome.Text(f, _font, ListCol + 1, 3 + i, Cut(c.Name, 15), colour);
            int hp = c.Record.Length > 0x1FC ? c[CreatureField.Hp] : 0;
            Chrome.Text(f, _font, 36, 3 + i, hp.ToString(System.Globalization.CultureInfo.InvariantCulture), colour);
        }
    }
}
