using System.Diagnostics;
using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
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
    /// <summary>The adventure menu's rules on PoD (<see cref="ShellAdventure"/>).</summary>
    private readonly AdventureRules _adventure;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    /// <summary>The adventure menu's lit word.</summary>
    private AdventureCommand _lit = AdventureCommand.Area;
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
        // The shell's adventure menu (merge step 12); PoD's overland keeps ENCAMP only (tpov_0068:0214), no INV (no
        // special items in PoD), SAVE through the camp's save (PodHooks.Save).
        _adventure = new AdventureRules
        {
            Overland = () => !game.Loop.InView3D,
            OverlandCommands = ShellAdventure.PodOverland,
            Save = client.Hooks.Save is not null,
        };
        _combat = new PodCombatClient(game, runner, font);
        // The outside engine's handler lines (exploring, the camp, its rest): tpov_00ec:1b08's out-of-fight branch (s188).
        GoldBox.Client.Play.PodOutsideEffects.Attach(game, _combat.Chooser.Text);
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
        if (_combat.Showing)
            return _combat.Screen.MapClick(click);
        int col = click.X / 8, row = click.Y / 8;
        if (_runner.Pending is ChoiceRequest { Vertical: true } list && list.Items.Count > 0)
            return ListClick(list, col, row);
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
                foreach (var w in Line)
                {
                    int n = ShellAdventure.Word(w).Length;
                    if (col >= x && col < x + n)
                    {
                        _lit = w;
                        return GameAction.Confirm;
                    }
                    x += n + 1;
                }
            }
            return null;
        }
        // a member key menu (tpov_00aa:2f7b behind it): a click on a name is the mouse pick (DS:9CF6), handed back
        if (_runner.Pending is PodKeyMenuRequest { Members: true } && PartyRowAt(col, row) is { } member)
        {
            _keyMenu = null;
            _runner.Answer((PodMemberKeys.Click + member, true));
            return null;
        }
        // a key wait, the intro and the VACE pictures take any key: a click too (s185 lane H: a click did nothing)
        if (_runner.Pending is KeyRequest or PodIntroRequest or PodVaceRequest)
            return GameAction.Confirm;
        // the party list (tpov_00ec:07c0: names from row 4, column 1 in game mode 0, else 0x11): a click on a member makes
        // them current, as Home / End and the pad's triggers do (s185 lane H: the mouse had no member pick)
        if (Idle && M.Party is { } party && PartyRowAt(col, row) is { } named)
        {
            party.CurrentIndex = named;
            return null;
        }
        return Idle && _player.Picture is null ? ViewClick(click.X, click.Y) : null; // not over a picture in the view window
    }

    /// <summary>
    /// A click on the view (s185 lane J): the 88 × 88 window PoD draws its 3D view in (<see cref="PodClientView.X"/>,
    /// <see cref="PodClientView.Y"/>; <c>tpov_012a:0737</c>) split as the other games' explore screens split theirs
    /// (<see cref="ExploreScreen"/>): the left third turns left, the right third right, the middle steps forward, its
    /// bottom third turns around. The program's own mouse zones are not read [?] (the Client's, as decided s156).
    /// Before, the zones were the placeholder map's (8..104), so only the view's top ~14 px stepped.
    /// </summary>
    public static GameAction? ViewClick(int x, int y)
    {
        const int Size = 88;
        if (x < PodClientView.X || x >= PodClientView.X + Size || y < PodClientView.Y || y >= PodClientView.Y + Size)
            return null;
        int vx = x - PodClientView.X, vy = y - PodClientView.Y;
        if (vx < 29) return GameAction.TurnLeft;
        if (vx >= 59) return GameAction.TurnRight;
        return vy >= 59 ? GameAction.TurnAround : GameAction.Forward;
    }

    /// <summary>The party member whose name row holds (col, row): <c>tpov_00ec:07c0</c> lists from row 4, column 1 in game
    /// mode 0, else 0x11.</summary>
    private int? PartyRowAt(int col, int row) =>
        M.Party is { } party && row >= 4 && row < 4 + party.Members.Count && col >= (M.GameMode == 0 ? 1 : 0x11) && col <= 0x26
            ? row - 4 : null;

    public void Hover(int x, int y)
    {
        if (_combat.Showing)
            _combat.Screen.Hover(x, y);
    }

    public void Update(ActionInput input)
    {
        if (_combat.Showing && _runner.Fault is null)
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

    /// <summary>
    /// The adventure menu now (<see cref="ShellAdventure.Line"/>): in 3D every word; on the overland (mode 3 with $0024 ≠
    /// 0) PoD <c>tpov_0068:0214</c> clears the entries and adds only 0 (Move, the arrows here by s156) and 4 (Encamp), and
    /// calls no member keys (read s186; DOSBox-X shows "MOVE ENCAMP"), so ENCAMP and the shell's SAVE.
    /// </summary>
    private IReadOnlyList<AdventureCommand> Line => ShellAdventure.Line(_adventure);

    private void CommandLine(ActionInput input)
    {
        var line = Line;
        if (!line.Contains(_lit))
            _lit = AdventureCommand.Encamp;
        if (input.NewInput is (InputDevice.Keyboard, "OemComma" or "OemPeriod"))
        {
            int n = line.Count, step = input.NewInput is (InputDevice.Keyboard, "OemComma") ? n - 1 : 1;
            int at = Math.Max(0, IndexOf(line, _lit));
            _lit = line[(at + step) % n];
            return;
        }
        AdventureCommand? word = input.Pressed(GameAction.Confirm) ? _lit
            : input.Pressed(GameAction.AreaMap) ? AdventureCommand.Area
            : input.Pressed(GameAction.Cast) ? AdventureCommand.Cast
            : input.Pressed(GameAction.View) ? AdventureCommand.View
            : input.Pressed(GameAction.Encamp) ? AdventureCommand.Encamp
            : input.Pressed(GameAction.Search) ? AdventureCommand.Search
            : input.Pressed(GameAction.Look) ? AdventureCommand.Look
            : input.Pressed(GameAction.SaveAnywhere) ? AdventureCommand.Save
            : null;
        bool overland = !_game.Loop.InView3D;
        if (word is { } offered && !line.Contains(offered))
            word = null; // a word the line does not offer now (the overland's: ENCAMP and SAVE)
        if (word is { } w)
        {
            _lit = w;
            switch (w)
            {
                case AdventureCommand.Area: Run(PodCommand.Area); break;
                case AdventureCommand.Cast: Hook(_client.Hooks.Cast, "CAST"); break;
                case AdventureCommand.View: Hook(_client.Hooks.View, "VIEW"); break;
                case AdventureCommand.Encamp: Run(PodCommand.Encamp); break;
                case AdventureCommand.Search: Run(PodCommand.Search); break;
                case AdventureCommand.Look: Run(PodCommand.Look); break;
                case AdventureCommand.Save: Hook(_client.Hooks.Save, "SAVE"); break;
            }
            return;
        }
        // The words go first: the pad's shoulders are Look / Encamp here, its triggers pick the member (as ExploreScreen).
        if (!overland && (input.Pressed(GameAction.PreviousMember) || input.Pressed(GameAction.NextMember)))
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
            case DelayRequest { ReportInput: true }:
                // a key check (the rest's root:6977): true for a key, a click or the pad's Confirm / Cancel
                if (input.NewInput is not null || input.Clicks.Count > 0 || input.Pressed(GameAction.Confirm) || input.Pressed(GameAction.Cancel))
                    _runner.Answer(true);
                else if (_clock.Elapsed >= _delayEnd)
                    _runner.Answer(false);
                break;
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
                if (input.Pressed(GameAction.Cancel) && t.Maximum is not null)
                {
                    _runner.Answer(""); // the amount left: nothing typed
                    return;
                }
                if (t.Numeric && input.LastDevice == InputDevice.Gamepad && PadAmount(t, input))
                    break;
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
        if (_combat.Showing)
        {
            _combat.Screen.Draw(frame, input);
            return;
        }
        frame.Clear(0);
        if (DrawPicture(frame))
            return;
        if (DrawPage(frame)) // the View page, Modify (PodExploreScreen.Keys.cs)
        {
            // the Items page's list (tpov_00aa:1067) comes while the page is up: drawn in its window, else nothing showed
            // and no input could see it (s185 lane H); the page is then the Items page's heading and the window the
            // program's (1, 5)..(38, 22) (tpov_00aa:1320, s186)
            if (!DrawList(frame))
                DrawBottom(frame);
            return;
        }
        if (DrawScreenList(frame)) // the take list on its own screen (PodExploreScreen.Keys.cs)
            return;
        if (_player.ScriptPicture && !M.PodView.PictureShown)
            _player.ViewPicture(null); // DS:C584 cleared (the script init, EXIT, COMBAT, the area loop): the picture is gone
        if (_player.Outdoor is not null && !M.PodView.PictureShown)
            _player.OutdoorPicture(null); // the same for an outdoor picture
        if (M.GameMode == 0)
        {
            // The start menu tpov_0075:011f (game mode 0) and its commands' questions: the screen root:14f4(1) cleared and
            // framed, the party list tpov_00ec:07c0 with a current character; no view and no position line (s186 lane R2:
            // the explore layout was drawn, the view as the debug map's green box)
            PodClientWiring.View?.DrawOuterFrame(frame);
            if (M.Party?.Current is not null)
                DrawParty(frame);
        }
        else if (_player.Picture is { } picture && PodClientWiring.View is { } pv)
            pv.DrawPicture(frame, picture, _game); // a picture in the view window (the loot menu's treasure)
        else if (M.GameMode == 2 && PodClientWiring.View is { } cv)
            cv.DrawPicture(frame, CampPicture, _game); // the camp's redraw tpov_00ec:2ed1 (mode 2): root:153b, PIC 0x80
        else if (OutdoorPicture() is { } outdoor && PodClientWiring.View is { } ov)
            ov.DrawOutdoor(frame, outdoor, _game, OnOverland);
        else if (M.GameMode is 1 or 10 && PodClientWiring.View is { } fv)
            fv.DrawFrame(frame, _game); // tpov_00ec:2ed1 in modes 1 / 10 with no picture: the frame, the window empty (s187)
        else if (ViewDrawer is { } view && _game.Loop.InView3D)
        {
            PodClientWiring.View?.PictureDown();
            view(frame, _game);
        }
        else if (_game.Loop.InView3D)
            DrawMap(frame);
        else
            DrawOverland(frame);
        if (M.GameMode != 0 && !(OnOverland || M.PodView.OutdoorPictureUp)) // tpov_00ec:07c0's skip
            DrawParty(frame);
        // The position line PoD tpov_00ec:301c (the redraw :2ed1 draws it in modes 4, 10 and 1, not in the step after a
        // fight, mode 6; none in mode 3)
        // A script's position writes show at the next draw point only (EclMemory.PodLineHeld).
        // (none over an outdoor picture: tpov_0111:0baf's root:1557 cleared rows 1..22; PICTURE does not draw it [?] read
        // from PICTURE's path only)
        if (M.GameMode != 0 && (_player.Picture is null || _player.ScriptPicture) && _player.Outdoor is null
            && (M.PodLineHeld ?? (M.Position.X, M.Position.Y, M.Position.Facing)) is var (lx, ly, lf)
            && GoldBox.Core.Shell.Rules1992.StatusLine1992.Pod(M.PodGlobals, lx, ly, lf, M.GameMode) is { } fields
            && ShellStatus.Line(fields) is var line)
            DrawSteps(frame, [new(PodPositionLine.Column, PodPositionLine.Row, 0, null, PodPositionLine.Right, PodPositionLine.Row),
                new(PodPositionLine.Column, PodPositionLine.Row, PodPositionLine.Colour, line)]);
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
        if (_player.BottomLineShown is { } bottom)
        {
            // root:54b0: row 24 blanked, the line at column 0 (PodClientPlayer.BottomLine)
            DrawSteps(frame, [new(0, MenuRow, 0, null, 0x27, MenuRow), new(0, MenuRow, bottom.Ink, Cut(bottom.Text, 40))]);
            return;
        }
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
                foreach (var c in Line)
                {
                    if (x >= 40)
                        break;
                    string word = ShellAdventure.Word(c);
                    byte colour = c == _lit ? Chrome.White : Chrome.Green;
                    Chrome.Text(frame, _font, x, MenuRow, Cut(word, 40 - x), colour);
                    x += word.Length + 1;
                }
                return;
            }
        }
    }


    private static int IndexOf(IReadOnlyList<AdventureCommand> line, AdventureCommand c)
    {
        for (int i = 0; i < line.Count; i++)
            if (line[i] == c)
                return i;
        return -1;
    }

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

    /// <summary>The camp's picture: PIC block 0x80 (PoD <c>tpov_00ec:2f40</c>, the redraw <c>:2ed1</c> in game mode 2).</summary>
    private const int CampPicture = 0x80;

    /// <summary>The overland proper: game mode 3 with global byte 0x23 ($0024) = 1 (the party list is skipped there and
    /// the marker drawn on the map).</summary>
    private bool OnOverland => M.GameMode == 3 && M.PodGlobals[PodExplore.OverlandCommandsByte] == 1;

    /// <summary>
    /// The outdoor picture on the screen: ECL PICTURE's (0xF0..0xFE) while it is up, else on the overland the redraw
    /// <c>tpov_010e:0000</c>'s DS:7D08[$003A] (<see cref="PodViewRedraw.OutdoorPictures"/>; a $003A past the table is the
    /// program data after it [?]: nothing drawn). <c>tpov_00ec:2ed1</c> runs that redraw in mode 3 only when DS:AAD5 ≠ 9
    /// and +0x23 = 1 (DS:AAD5, the loaded picture, is not kept by the Client [?]); modes 1, 6 and 10 draw their own
    /// pictures, mode 4 the 3D view.
    /// </summary>
    private int? OutdoorPicture()
    {
        if (_player.Outdoor is { } v)
            return v;
        if (!OnOverland)
            return null;
        int k = M.PodGlobals[PodViewRedraw.OutdoorPictureByte];
        return k < PodViewRedraw.OutdoorPictures.Length ? PodViewRedraw.OutdoorPictures[k] : null;
    }

    /// <summary>The placeholder outside the 3D view and the overland (mode 3 off the overland; modes 1 and 10 without a
    /// picture draw the frame only since s187): the 38 × 15 grid with the party's overland square ($0025 / $0026).</summary>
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

    /// <summary>The party list PoD <c>tpov_00ec:07c0</c> (<see cref="PodPartyListDraw"/>) on the current member, in the
    /// game mode DS:880C. Its skip (mode 3 with the area byte +0x23 = 1, or DS:880F) is not read here [?].</summary>
    private void DrawParty(IndexedFrame f)
    {
        if (M.Party is not { } party)
            return;
        // the member pick lights its own member (PodClientPlayer.PickLit), else the current one
        var lit = _player.PickLit is { } k && k < party.Members.Count ? party.Members[k] : party.Current;
        DrawSteps(f, PodPartyListDraw.Draws(party.Members, lit, M.GameMode));
    }
}
