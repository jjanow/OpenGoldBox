using System.Globalization;
using GoldBox.Client.Input;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using GoldBox.Core.Qol;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>
/// The debug tools for a Client session (phase 6 lane J, docs/debug-tools.md; GBC features 4, 5 and 10, which no
/// original has): the switch (<see cref="ClientSettings.DebugTools"/>), the hotkeys over every screen (the ECL monitor,
/// enemies to 1 HP), and the automap's teleport and set event. Every tool works only while the game logic waits for
/// the player (the logic thread runs only inside the screen's call to the runner), so no state changes under it.
/// </summary>
public sealed class DebugSession
{
    private readonly ClientSettings _settings;
    private readonly ScriptRunner _runner;
    private readonly Func<PorGame?> _game;
    private readonly Func<CombatView?> _fight;
    private readonly Action _saved;

    /// <param name="game">The game running now (null at the party menu).</param>
    /// <param name="fight">The fight view (its <see cref="CombatView.Fight"/> is set while a fight runs).</param>
    /// <param name="saved">Saves the settings after the monitor changes the watch list; default <see cref="ClientSettings.Save"/>.</param>
    public DebugSession(ClientSettings settings, ScriptRunner runner, Func<PorGame?> game, Func<CombatView?> fight, Action? saved = null)
    {
        _settings = settings;
        _runner = runner;
        _game = game;
        _fight = fight;
        _saved = saved ?? settings.Save;
    }

    /// <summary>DEBUG TOOLS is on.</summary>
    public bool On => _settings.DebugTools;

    public PorGame? Game => _game();

    public ScriptRunner Runner => _runner;

    /// <summary>
    /// At the start and whenever the switch changes: the automap's EVENTS overlay comes with it
    /// (<see cref="AutomapRender.EventOverlay"/>, a process-wide hook, so only the Client's Program calls this).
    /// </summary>
    public void Apply(bool on) => AutomapRender.EventOverlay = on ? DebugTools.EventLabel : null;

    /// <summary>The game waits for the player at a point where the tools may change it (no logic running).</summary>
    public bool Idle => !_runner.Busy || _runner.Pending is not null;

    // ---------------------------------------------------------------------------------------------------------------
    // Hotkeys over every screen (GoldBoxGame.Hotkeys)
    // ---------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// The debug hotkeys, before the top screen sees the frame: <see cref="GameAction.DebugMonitor"/> (Ctrl+D, Guide)
    /// or a middle click opens the ECL monitor; <see cref="GameAction.DebugEnemiesOneHp"/> (Ctrl+W, Y) in a fight drops
    /// the enemies to 1 HP. True when it took the frame. Off: nothing, ever.
    /// </summary>
    public bool Hotkey(IScreen top, ActionInput input, IScreenHost host, TextFont? font)
    {
        if (!On || top is EclMonitorScreen || font is null)
            return false;
        if (input.Pressed(GameAction.DebugMonitor) || input.MiddleClicked)
        {
            host.Push(new EclMonitorScreen(this, font, host));
            return true;
        }
        // The pad's Y in a fight is also COMBAT INFO's page (docs/info-panels.md): with that option on, Y stays the page's
        // and the pad drops the enemies through the monitor's 1 HP command instead.
        if (input.Pressed(GameAction.DebugEnemiesOneHp) && InFight
            && !(input.LastDevice == InputDevice.Gamepad && _settings.CombatInfo))
        {
            LastNotice = EnemiesToOneHp();
            return true;
        }
        return false;
    }

    /// <summary>The last tool's result as a short line (the monitor shows it).</summary>
    public string? LastNotice { get; private set; }

    /// <summary>The last tool's result, once (the monitor shows it when it opens).</summary>
    public string? TakeNotice()
    {
        var n = LastNotice;
        LastNotice = null;
        return n;
    }

    /// <summary>A fight runs and waits for the player.</summary>
    public bool InFight => _fight()?.Fight is not null && Idle;

    /// <summary>Every enemy in the fight to 1 HP (<see cref="DebugTools.EnemiesToOneHp"/>); the notice.</summary>
    public string EnemiesToOneHp()
    {
        if (_fight()?.Fight is not { } f || !Idle)
            return "NO FIGHT";
        int n = DebugTools.EnemiesToOneHp(f.List);
        return n == 1 ? "1 ENEMY TO 1 HP" : $"{n} ENEMIES TO 1 HP";
    }

    // ---------------------------------------------------------------------------------------------------------------
    // The automap's tools
    // ---------------------------------------------------------------------------------------------------------------

    /// <summary>The party can be teleported now: on the command line (nothing running or asked), in the 3D view.</summary>
    public static bool CanTeleport(PorGame g, ScriptRunner runner) =>
        !runner.Busy && runner.Pending is null && !g.Loop.Defeated && g.Loop.InView3D && !OverlandUi.Shown(g);

    /// <summary>
    /// The party to (<paramref name="x"/>, <paramref name="y"/>) facing <paramref name="facing"/> on the current map
    /// (<see cref="DebugTools.Teleport"/>), run on the logic thread as a command; the notice.
    /// </summary>
    public string Teleport(PorGame g, int x, int y, int facing)
    {
        if (!On)
            return "";
        if (!CanTeleport(g, _runner))
            return "NO TELEPORT HERE";
        DebugTools.Refusal? refused = null;
        _runner.Start(() => refused = DebugTools.Teleport(g.Loop, x, y, facing));
        if (_runner.Fault is { } e)
        {
            Console.Error.WriteLine("teleport: " + e);
            return "TELEPORT FAILED";
        }
        return refused is null ? $"AT {x},{y} {Facing.Letter(facing)}" : "NO TELEPORT HERE";
    }

    /// <summary>The square's event byte can be set: the map in memory is the one shown, nothing runs.</summary>
    public static bool CanSetEvent(PorGame g, ScriptRunner runner, int mapId) =>
        !runner.Busy && runner.Pending is null && g.Loop.Map is { } m && m.Id == mapId;

    /// <summary>Sets the square's event byte on the map in memory (<see cref="DebugTools.SetEvent"/>); the notice.</summary>
    public string SetEvent(PorGame g, int mapId, int x, int y, byte value)
    {
        if (!On || !CanSetEvent(g, _runner, mapId))
            return "NOT THIS MAP";
        return DebugTools.SetEvent(g.Loop, x, y, value)
            ? $"EVENT {x},{y} = {value.ToString("X2", CultureInfo.InvariantCulture)}"
            : "NOT THIS MAP";
    }

    // ---------------------------------------------------------------------------------------------------------------
    // The monitor's watch list
    // ---------------------------------------------------------------------------------------------------------------

    /// <summary>The watched cells (<see cref="ClientSettings.DebugWatch"/>, else <see cref="EclMonitor.DefaultWatch"/>).</summary>
    public IReadOnlyList<ushort> Watch =>
        _settings.DebugWatch is { } list
            ? [.. list.Select(s => ushort.TryParse(s, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var a) ? (ushort?)a : null)
                .Where(a => a is not null).Select(a => a!.Value)]
            : EclMonitor.DefaultWatchFor(_game()?.Memory.Profile);

    /// <summary>Watches <paramref name="address"/>, or stops watching it when it is watched already; saved.</summary>
    public void ToggleWatch(ushort address)
    {
        var list = Watch.ToList();
        if (!list.Remove(address))
            list.Add(address);
        _settings.DebugWatch = [.. list.Select(a => a.ToString("X4", CultureInfo.InvariantCulture))];
        _saved();
    }
}
