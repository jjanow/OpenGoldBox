using GoldBox.Client.Input;
using GoldBox.Client.Updates;
using GoldBox.Core.Explore;

namespace GoldBox.Client.Screens;

/// <summary>
/// The update screen (ours, no original has one; docs/updates.md). Opened from OPTIONS → GENERAL → UPDATE NOW (it checks
/// at once) or by the start-up check when it found a newer release (CHECK UPDATES AT START). It shows the running
/// version, the release found and its notes, and on UPDATE NOW downloads the archive for this machine, puts it over the
/// install (<see cref="UpdateInstaller"/>) and starts the Client again. Nothing changes unless the player picks UPDATE
/// NOW. Up / down choose UPDATE NOW or LATER, Confirm or a click does it; PgUp / PgDn (LB / RB), the wheel or a click
/// on the MORE line page the notes; Cancel, Controls or a right click close it (not while it downloads or installs).
/// </summary>
public sealed class UpdateScreen : IScreen
{
    public enum State { Checking, UpToDate, Available, NoBuild, DevBuild, Installing, Installed, Failed }

    private const int Width = 36, MessageRow = 4, NotesRow = 6, NoteLines = 10, MoreRow = NotesRow + NoteLines,
        FirstChoiceRow = 18, NoteRow = 21, HelpRow = 23;

    private static readonly string[] Choices = ["UPDATE NOW", "LATER"];

    private readonly TextFont _font;
    private readonly IScreenHost _host;
    private readonly Func<CancellationToken, Task<UpdateCheckResult>> _check;
    private readonly Func<UpdateRelease, IProgress<double>, Task> _install;
    private readonly Action _restart;
    private Task<UpdateCheckResult>? _checking;
    private Task? _installing;
    private volatile int _percent = -1;
    private List<string> _notes = [];
    private int _scroll;
    private string _error = "";

    /// <param name="check">Ask for the latest release.</param>
    /// <param name="install">Download and place a release (throws on failure; the install is all or nothing).</param>
    /// <param name="isRelease">The running build is a release build (a local build never updates itself).</param>
    /// <param name="restart">Start the updated Client (the screen then quits this one).</param>
    /// <param name="found">The start-up check's result: shown without asking again. Null: check now.</param>
    public UpdateScreen(TextFont font, IScreenHost host, Func<CancellationToken, Task<UpdateCheckResult>> check,
        Func<UpdateRelease, IProgress<double>, Task> install, bool isRelease, Action restart, UpdateCheckResult? found = null)
    {
        _font = font;
        _host = host;
        _check = check;
        _install = install;
        _restart = restart;
        if (found is not null)
            Show(found);
        else if (!isRelease)
            Current = State.DevBuild;
        else
        {
            Current = State.Checking;
            _checking = _check(CancellationToken.None);
        }
    }

    public State Current { get; private set; }
    public UpdateRelease? Release { get; private set; }
    /// <summary>The newest release seen (also when it has no build for this machine).</summary>
    public Version? Latest { get; private set; }
    /// <summary>On the Available screen: 0 = UPDATE NOW, 1 = LATER.</summary>
    public int Cursor { get; private set; }
    /// <summary>The wrapped release notes (tests).</summary>
    internal IReadOnlyList<string> NoteText => _notes;
    /// <summary>The first note line shown (tests).</summary>
    internal int Scroll => _scroll;

    private void Show(UpdateCheckResult result)
    {
        Latest = result.Latest;
        Release = result.Release;
        Current = result.Outcome switch
        {
            UpdateCheckOutcome.Available => State.Available,
            UpdateCheckOutcome.NoBuildForPlatform => State.NoBuild,
            _ => State.UpToDate,
        };
        if (Release is not null)
            _notes = Notes(Release.Notes);
    }

    /// <summary>
    /// Release notes (GitHub Markdown) as upper-case lines of at most <paramref name="width"/> characters: heading marks,
    /// emphasis, code marks and links' targets dropped, list items as "- ", nothing cut; the "Full Changelog" line left out.
    /// </summary>
    public static List<string> Notes(string markdown, int width = Width)
    {
        var lines = new List<string>();
        foreach (var raw in markdown.Replace("\r", "").Split('\n'))
        {
            var line = raw.TrimEnd().TrimStart('#').Trim().Replace("**", "").Replace("`", "");
            line = System.Text.RegularExpressions.Regex.Replace(line, @"\[([^\]]*)\]\([^)]*\)", "$1");
            if (line.Contains("Full Changelog", StringComparison.OrdinalIgnoreCase))
                continue;
            if (line.StartsWith("* ") || line.StartsWith("- "))
                line = "- " + line[2..];
            if (line.Length == 0)
            {
                if (lines.Count > 0 && lines[^1].Length > 0)
                    lines.Add("");
                continue;
            }
            lines.AddRange(SetupScreen.Wrap(line, width));
        }
        while (lines.Count > 0 && lines[^1].Length == 0)
            lines.RemoveAt(lines.Count - 1);
        return lines;
    }

    /// <summary>Poll the background check / install (also called by <see cref="Update"/>).</summary>
    public void Poll()
    {
        if (_checking is { IsCompleted: true } check)
        {
            _checking = null;
            if (check.IsCompletedSuccessfully)
                Show(check.Result);
            else
                Fail(check.Exception?.GetBaseException().Message ?? "?");
        }
        if (_installing is { IsCompleted: true } install)
        {
            _installing = null;
            if (install.IsCompletedSuccessfully)
                Current = State.Installed;
            else
                Fail(install.Exception?.GetBaseException().Message ?? "?");
        }
    }

    private void Fail(string message)
    {
        _error = message;
        Current = State.Failed;
    }

    private void StartInstall()
    {
        if (Release is not { } release)
            return;
        Current = State.Installing;
        _percent = 0;
        var progress = new SyncProgress(f => _percent = (int)(f * 100));
        _installing = Task.Run(() => _install(release, progress));
    }

    private bool Busy => Current is State.Checking or State.Installing;

    private int MaxScroll => Math.Max(0, _notes.Count - NoteLines);

    private void Page(bool down) => _scroll = Math.Clamp(_scroll + (down ? NoteLines : -NoteLines), 0, MaxScroll);

    public GameAction? MapClick(ScreenClick click)
    {
        if (click.Right)
            return GameAction.Cancel;
        int row = click.Y / 8;
        if (Current == State.Available)
        {
            if (row == MoreRow && _notes.Count > NoteLines)
            {
                _scroll = _scroll >= MaxScroll ? 0 : Math.Min(MaxScroll, _scroll + NoteLines);
                return null;
            }
            int i = row - FirstChoiceRow;
            if (i >= 0 && i < Choices.Length)
            {
                Cursor = i;
                return GameAction.Confirm;
            }
            return null;
        }
        return GameAction.Confirm;
    }

    public void Hover(int x, int y)
    {
        int i = y / 8 - FirstChoiceRow;
        if (Current == State.Available && i >= 0 && i < Choices.Length)
            Cursor = i;
    }

    public void Update(ActionInput input)
    {
        Poll();
        if (Busy)
            return; // runs to its end (the install puts every file back on a failure)
        bool back = input.Pressed(GameAction.Cancel) || input.Pressed(GameAction.Controls);
        switch (Current)
        {
            case State.Installed:
                if (input.Pressed(GameAction.Confirm) || back)
                {
                    _restart();
                    _host.Quit();
                }
                return;
            case State.Available:
                if (back)
                {
                    _host.Pop();
                    return;
                }
                if (input.Pressed(GameAction.MenuUp) || input.Pressed(GameAction.MenuDown))
                    Cursor = 1 - Cursor;
                if (input.Pressed(GameAction.PreviousMember) || input.Pressed(GameAction.StepUpRight))
                    Page(false);
                if (input.Pressed(GameAction.NextMember) || input.Pressed(GameAction.StepDownRight))
                    Page(true);
                if (input.WheelSteps != 0)
                    _scroll = Math.Clamp(_scroll - input.WheelSteps * 3, 0, MaxScroll);
                if (input.Pressed(GameAction.Confirm))
                {
                    if (Cursor == 0)
                        StartInstall();
                    else
                        _host.Pop();
                }
                return;
            default:
                if (back || input.Pressed(GameAction.Confirm))
                    _host.Pop();
                return;
        }
    }

    private int Message(IndexedFrame f, int row, string text, byte colour, int maxLines = 12)
    {
        foreach (var l in SetupScreen.Wrap(text, Width).Take(maxLines))
            Chrome.Text(f, _font, 2, row++, l, colour);
        return row;
    }

    public void Draw(IndexedFrame f, ActionInput input)
    {
        Poll();
        f.Clear(0);
        Chrome.Box(f, 0, 0, 39, 24);
        Chrome.Text(f, _font, 2, 1, "UPDATES", Chrome.White);
        Chrome.Text(f, _font, 2, 2, "THIS VERSION: " + AppVersion.Text.ToUpperInvariant(), Chrome.Grey);
        string page = AppVersion.ReleasesPage;
        switch (Current)
        {
            case State.Checking:
                Message(f, MessageRow, "Asking GitHub for the latest release...", Chrome.Green);
                break;
            case State.DevBuild:
                Message(f, MessageRow, $"This is a build of your own: it does not update itself. Releases: {page}", Chrome.Green);
                break;
            case State.UpToDate:
                Message(f, MessageRow, "You have the latest version.", Chrome.Green);
                break;
            case State.NoBuild:
                Message(f, MessageRow, $"Version {Latest?.ToString(3) ?? "?"} is out, but not for this system. "
                    + $"Download it from {page}", Chrome.Green);
                break;
            case State.Available:
                Message(f, MessageRow, $"Version {Release!.Version.ToString(3)} is out:", Chrome.White, 1);
                for (int i = 0; i < NoteLines && _scroll + i < _notes.Count; i++)
                    Chrome.Text(f, _font, 2, NotesRow + i, _notes[_scroll + i], Chrome.Cyan);
                if (_notes.Count > NoteLines)
                    Chrome.Text(f, _font, 2, MoreRow,
                        $"MORE ({_scroll + 1}-{Math.Min(_scroll + NoteLines, _notes.Count)} OF {_notes.Count})", Chrome.Grey);
                for (int i = 0; i < Choices.Length; i++)
                {
                    Chrome.Text(f, _font, 3, FirstChoiceRow + i, Choices[i], i == Cursor ? Chrome.White : Chrome.Green);
                    if (i == Cursor)
                        Chrome.Text(f, _font, 1, FirstChoiceRow + i, ">", Chrome.Yellow);
                }
                Message(f, NoteRow, "The game restarts after the update: save first if you are playing.", Chrome.Yellow, 2);
                break;
            case State.Installing:
                Message(f, MessageRow, _percent < 100
                    ? $"Downloading version {Release?.Version.ToString(3) ?? "?"}: {Math.Max(0, _percent)}%"
                    : "Putting the new version in place...", Chrome.Green);
                break;
            case State.Installed:
                Message(f, MessageRow, $"Version {Release?.Version.ToString(3) ?? "?"} is in place.", Chrome.White);
                break;
            case State.Failed:
                Message(f, MessageRow, $"The update failed: {_error}. Nothing was changed. You can download it from {page}",
                    Chrome.LightRed);
                break;
        }
        if (Busy)
            return;
        var b = input.Bindings;
        var device = input.LastDevice == InputDevice.Gamepad ? InputDevice.Gamepad : InputDevice.Keyboard;
        string confirm = input.LastDevice == InputDevice.Mouse ? "CLICK" : PromptLabels.For(b, GameAction.Confirm, device);
        string help = Current == State.Installed ? $"{confirm}: START THE NEW VERSION"
            : input.LastDevice == InputDevice.Mouse ? "CLICK TO CHOOSE  RIGHT CLICK: BACK"
            : $"{confirm} CHOOSE  {PromptLabels.For(b, GameAction.Cancel, device)} BACK";
        Chrome.Text(f, _font, 2, HelpRow, help.Length > 37 ? help[..37] : help, Chrome.Grey);
    }

    private sealed class SyncProgress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }
}
