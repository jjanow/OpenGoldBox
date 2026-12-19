using System.Text.Json.Nodes;
using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Client.Tests.Support;
using GoldBox.Core.Explore;
using GoldBox.Core.Qol;
using GoldBox.Data.Module;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>
/// The automap (phase 6 lane B, docs/automap.md) in the Client, headless: the binding, the command line's hook with
/// the option off and on, recording while exploring, the screen by keys, pad and mouse, notes, the program's limit, the
/// export, and the save section through a camp Save and a Load. Real-data tests skip without GOLDBOX_POR_DIR.
/// </summary>
public class AutomapScreenTests : IDisposable
{
    /// <summary>Each rig's small save and export folder, removed after the test.</summary>
    private readonly List<string> _folders = [];

    public void Dispose()
    {
        foreach (var f in _folders)
            if (Directory.Exists(f))
                Directory.Delete(f, recursive: true);
    }

    private sealed class Host : IScreenHost
    {
        public List<IScreen> Pushed { get; } = [];
        public int Pops;
        public void Push(IScreen screen) => Pushed.Add(screen);
        public void Pop() => Pops++;
        public void Quit() { }
        public void SaveBindings() { }
    }

    [Fact]
    public void The_automap_action_is_m_and_the_left_stick_click_and_m_is_no_member_key()
    {
        var b = InputBindings.Defaults();
        Assert.Equal(["M"], b.Keys(GameAction.Automap));
        Assert.Equal(["LeftStick"], b.Buttons(GameAction.Automap));
        Assert.Null(DosKeys.MemberPick("M"));
        // No command-line action shares M; the left stick's other actions are the hall's J and the fight's Alt-X.
        Assert.Equal([GameAction.Automap], b.ActionsFor(InputDevice.Keyboard, "M"));
        Assert.Equal([GameAction.HallJ, GameAction.FightAltX, GameAction.Automap],
            b.ActionsFor(InputDevice.Gamepad, "LeftStick").Order());
    }

    [Fact]
    public void The_options_group_has_reveal_off_and_the_panel_on_by_default_and_the_export_folder()
    {
        var settings = new ClientSettings();
        int saves = 0;
        var rows = SettingToggle.AutomapGroup(settings, () => saves++);
        // The automap and MAP EVERYWHERE are no switches since s207 (the module's features.automap / automapEverywhere).
        Assert.Equal(["REVEAL MAP: OFF", "AUTOMAP PANEL: ON", "EXPORT FOLDER: DEFAULT"], rows.Select(r => r.Row));
        rows[0].Flip();
        rows[1].Flip();
        Assert.True(settings.AutomapReveal && !settings.AutomapPanel);
        Assert.Equal(2, saves);
        Assert.All(rows, r => Assert.All(r.Help, h => Assert.True(h.Length <= 37, h)));
    }

    [Fact]
    public void The_export_frame_uses_ega_colours_only()
    {
        var planes = new byte[AreaMap.PlanesLength];
        planes[17] = 0x11;
        var map = new AreaMap(planes, 20);
        var s = new AutomapState();
        s.Record(map, 1, 1, Facing.East, true);
        s.SetNote(20, 1, 1, "INN", new string('A', 45));
        var f = AutomapSession.ExportFrame(20, map, s.Map(20), false, (1, 1, Facing.East), AutomapOverlay.Notes);
        Assert.All(f.Pixels, p => Assert.True(p < 16));
        Assert.Contains(f.Pixels, p => p == AutomapRender.LightMagenta);
    }

    // -----------------------------------------------------------------------------------------------------------------
    // Real data
    // -----------------------------------------------------------------------------------------------------------------

    private sealed record Rig(ExploreScreen Screen, PorGame Game, ScriptRunner Runner, ClientPlayer Player, AutomapSession Session,
        ClientSettings Settings, Host Host, ActionInput Input, string Folder);

    /// <summary>Save A (the Slums, 15,4 W) loaded the way the Client loads, the session attached at the start.</summary>
    private Rig Start(bool on, string? savePath = null, params (ushort Cell, ushort Value)[] cells)
    {
        var dir = new PorGameDirectory(TestRig.PorDir()!);
        var folder = GoldBox.Core.Tests.Support.TestTemp.Track(Path.Combine(Path.GetTempPath(), "goldbox-tests", "automap-" + Guid.NewGuid().ToString("N")[..8]));
        Directory.CreateDirectory(folder);
        _folders.Add(folder);
        var settings = new ClientSettings { AutomapExportFolder = Path.Combine(folder, "png") };
        var runner = new ScriptRunner();
        PorGame? game = null;
        var player = TestRig.Player(runner, () => game!.Memory);
        player.Resources = ClientResources.Load(dir);
        player.Game = () => game;
        player.SaveFolder = folder;
        // The automap is standard (s207); "off" is a module that forbids it, and the scripts' limit is kept unless a test
        // lifts it (features.automapEverywhere).
        var session = new AutomapSession(settings, player.Qol, () => { },
            new ModuleFeatures { Automap = on, AutomapEverywhere = false });
        var who = new PorPlayer(player, player, player, player, Qol: player.Qol);
        var art = PorViewArt.Load(dir);
        void Started(PorGame g)
        {
            game = g;
            session.Attach(g);
        }
        if (savePath is not null)
            game = PorGame.FromSave(dir, art, savePath, who, 7, started: Started);
        else
        {
            var a = dir.Find("SAVGAMA.DAT")!;
            var bytes = File.ReadAllBytes(a);
            foreach (var (cell, value) in cells)
            {
                int o = PorSaveGame.Off4900 + 2 * (cell - 0x4900);
                bytes[o] = (byte)value;
                bytes[o + 1] = (byte)(value >> 8);
            }
            game = PorGame.FromSave(dir, art, bytes, Path.GetDirectoryName(a)!, who, 7, started: Started);
        }
        session.Attach(game);
        var host = new Host();
        var clientArt = new ClientArt(dir, game.Art, new ScreenPalette(), PorArtChoice.Dos);
        var screen = new ExploreScreen(game, player, runner, host, 'A', clientArt)
        {
            Automap = () => session.On ? new AutomapScreen(session, game, game.Art.Font, host) : null,
            AutomapOn = () => session.On,
        };
        return new Rig(screen, game, runner, player, session, settings, host, new ActionInput(InputBindings.Defaults()), folder);
    }

    private static void Press(IScreen s, ActionInput input, GameAction a)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        input.Inject(a);
        s.Update(input);
    }

    private static void Click(IScreen s, ActionInput input, int x, int y, bool right = false)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        s.Hover(x, y);
        if (s.MapClick(new ScreenClick(x, y, right)) is { } a)
            input.Inject(a);
        s.Update(input);
    }

    /// <summary>Steps forward until a step moves the party (turning right when blocked), answering what the way asks.</summary>
    private static void Walk(Rig r, int steps)
    {
        for (int i = 0, guard = 0; i < steps && guard < 40; guard++)
        {
            var before = (r.Game.Memory.Position.X, r.Game.Memory.Position.Y);
            Press(r.Screen, r.Input, GameAction.Forward);
            for (int k = 0; r.Runner.Pending is { } p && k < 100; k++)
                Press(r.Screen, r.Input, p is ChoiceRequest { CancelIndex: not null } ? GameAction.Cancel : GameAction.Confirm);
            if ((r.Game.Memory.Position.X, r.Game.Memory.Position.Y) != before)
                i++;
            else
                Press(r.Screen, r.Input, GameAction.TurnRight);
        }
    }

    [PorFact]
    public void Off_the_key_and_the_right_click_do_nothing_nothing_is_recorded_and_a_save_has_no_section()
    {
        var r = Start(on: false);
        var pos = r.Game.Memory.Position;
        var before = (pos.X, pos.Y, pos.Facing, GameClock.TotalMinutes(r.Game.Memory));
        Press(r.Screen, r.Input, GameAction.Automap);
        Assert.Null(r.Screen.MapClick(new ScreenClick(60, 60, true)));
        Assert.Empty(r.Host.Pushed);
        Assert.Equal(before, (pos.X, pos.Y, pos.Facing, GameClock.TotalMinutes(r.Game.Memory)));
        Walk(r, 2);
        Assert.True(r.Session.State.IsEmpty);
        Assert.Null(r.Player.SaveGame('B'));
        var json = JsonNode.Parse(File.ReadAllText(Path.Combine(r.Folder, "b.json")))!;
        Assert.Null(json["qol"]);
    }

    [PorFact]
    public void On_steps_are_recorded_and_m_opens_the_screen_which_keys_pad_and_mouse_drive()
    {
        var r = Start(on: true);
        int id = r.Game.Loop.Map!.Id;
        Walk(r, 2);
        var p = r.Game.Memory.Position;
        Assert.True(r.Session.State.Map(id)!.Visited(p.X, p.Y));
        Press(r.Screen, r.Input, GameAction.Automap);
        var screen = Assert.IsType<AutomapScreen>(Assert.Single(r.Host.Pushed));
        Assert.Equal(id, screen.Shown);
        Assert.Equal((p.X & 15, p.Y & 15), screen.Cursor);
        // Keys: the cursor, a note by typing (ID, then text), the overlay.
        var input = r.Input;
        Press(screen, input, GameAction.MenuUp);
        var c = screen.Cursor;
        Press(screen, input, GameAction.Confirm);
        Assert.True(screen.Editing);
        foreach (var a in new[] { GameAction.MenuRight, GameAction.Confirm })    // the grid's B
            Press(screen, input, a);
        GridOk(screen, input);
        Press(screen, input, GameAction.Confirm);                               // the text grid's A
        GridOk(screen, input);
        Assert.False(screen.Editing);
        Assert.Equal(new AutomapNote("B", "A"), r.Session.State.Map(id)!.Note(c.X, c.Y));
        Press(screen, input, GameAction.Search);
        Assert.Equal(AutomapOverlay.None, r.Session.Overlay);
        Press(screen, input, GameAction.Search);
        Assert.Equal(AutomapOverlay.Notes, r.Session.Overlay);
        // Export (V / Start): a PNG in the export folder.
        Press(screen, input, GameAction.View);
        Assert.True(File.Exists(screen.LastExport));
        Assert.StartsWith(r.Settings.AutomapExportFolder!, screen.LastExport);
        // Mouse: a click on a square edits its note; a right click with nothing typed gives up; the BACK row pops.
        int sx = AutomapScreen.MapX + 3 * AutomapScreen.Cell + 5, sy = AutomapScreen.MapY + 2 * AutomapScreen.Cell + 5;
        Click(screen, input, sx, sy);
        Assert.Equal((3, 2), screen.Cursor);
        Assert.True(screen.Editing);
        Click(screen, input, 10, 10, right: true);
        Assert.False(screen.Editing);
        Assert.Null(r.Session.State.Map(id)!.Note(3, 2));
        Click(screen, input, AutomapScreen.PanelCol * 8 + 4, 16 * 8 + 4);
        Assert.Equal(1, r.Host.Pops);
        // Pad: the left stick's click is the action itself (the explore screen's binding reads it as Automap).
        Assert.Contains("LeftStick", input.Bindings.Buttons(GameAction.Automap));
        // Draws without throwing, in every device's help.
        var frame = new IndexedFrame(320, 200);
        screen.Draw(frame, input);
        Assert.Contains(frame.Pixels, px => px == AutomapRender.LightRed); // the party's arrow
    }

    /// <summary>Moves the grid's selection to OK (the last cell) and confirms.</summary>
    private static void GridOk(AutomapScreen screen, ActionInput input)
    {
        for (int i = 0; i < 4; i++)
            Press(screen, input, GameAction.MenuDown); // a row down each, the last row's OK at the end
        Press(screen, input, GameAction.Confirm);
    }

    [PorFact]
    public void Where_the_program_refuses_its_area_map_none_is_shown_unless_map_everywhere()
    {
        var r = Start(on: true);
        r.Game.Memory.Write(AreaLoop.NoAreaMap, 1); // as an area script that refuses the Area map
        var screen = new AutomapScreen(r.Session, r.Game, r.Game.Art.Font, r.Host);
        Assert.Null(screen.Shown);
        Assert.Equal("NO MAP HERE", screen.Notice);
        r.Session.Features = ModuleFeatures.All;
        screen = new AutomapScreen(r.Session, r.Game, r.Game.Art.Font, r.Host);
        Assert.Equal(r.Game.Loop.Map!.Id, screen.Shown);
    }

    [PorFact]
    public void A_camp_save_keeps_squares_and_notes_and_a_load_brings_them_back_and_a_new_game_starts_empty()
    {
        var r = Start(on: true);
        int id = r.Game.Loop.Map!.Id;
        Walk(r, 2);
        r.Session.State.SetNote(id, 1, 2, "INN", "ROOMS");
        var saved = r.Session.State.ToJson()!.ToJsonString();
        Assert.Null(r.Player.SaveGame('C'));
        var path = Path.Combine(r.Folder, "c.json");
        var json = JsonNode.Parse(File.ReadAllText(path))!;
        Assert.Equal(saved, json["qol"]!["automap"]!.ToJsonString());
        // Off, a save still keeps what was loaded (turning the option off for a while loses nothing).
        r.Session.Features = new ModuleFeatures { Automap = false };
        Assert.Null(r.Player.SaveGame('D'));
        Assert.Equal(saved, JsonNode.Parse(File.ReadAllText(Path.Combine(r.Folder, "d.json")))!["qol"]!["automap"]!.ToJsonString());
        // A Load into a new session brings the state back.
        var l = Start(on: true, path);
        Assert.Equal(saved, l.Session.State.ToJson()!.ToJsonString());
        // A new game (no section restored before it) starts empty.
        l.Session.Attach(r.Game);
        Assert.True(l.Session.State.IsEmpty);
    }
}
