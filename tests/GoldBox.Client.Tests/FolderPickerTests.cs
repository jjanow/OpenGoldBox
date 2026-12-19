using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client.Tests;

/// <summary>
/// The automap's export folder picker (docs/automap.md "Export"): the folder model (<see cref="FolderBrowser"/>:
/// listing, parent, start folder, shortening, a new folder, an unreadable folder) and the screen by keys, pad and
/// mouse (wheel included), opened from the OPTIONS page's EXPORT FOLDER row.
/// </summary>
public class FolderPickerTests : IDisposable
{
    private readonly string _root = GoldBox.Core.Tests.Support.TestTemp.Track(Path.Combine(Path.GetTempPath(), "goldbox-tests", "picker-" + Guid.NewGuid().ToString("N")[..8]));

    public FolderPickerTests()
    {
        Directory.CreateDirectory(_root);
        foreach (var d in new[] { "beta", "Alpha", "gamma", ".hidden", Path.Combine("beta", "inner") })
            Directory.CreateDirectory(Path.Combine(_root, d));
        File.WriteAllText(Path.Combine(_root, "file.txt"), "not a folder");
    }

    public void Dispose()
    {
        foreach (var d in Directory.EnumerateDirectories(_root, "*", SearchOption.AllDirectories))
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(d, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Directory.Delete(_root, recursive: true);
    }

    private sealed class Host : IScreenHost
    {
        public int Pops;
        public List<IScreen> Pushed { get; } = [];
        public void Push(IScreen screen) => Pushed.Add(screen);
        public void Pop() => Pops++;
        public void Quit() { }
        public void SaveBindings() { }
    }

    private static TextFont Font() => new(new byte[177 * 8]);

    private static void Press(IScreen s, ActionInput input, GameAction a)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        input.Inject(a);
        s.Update(input);
    }

    private static void Click(IScreen s, ActionInput input, int row, bool right = false)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        if (s.MapClick(new ScreenClick(40, row * 8 + 4, right)) is { } a)
            input.Inject(a);
        s.Update(input);
    }

    [Fact]
    public void The_model_lists_sorted_subfolders_without_files_or_hidden_ones_and_goes_up_and_in()
    {
        var b = new FolderBrowser(_root);
        Assert.Equal(_root, b.Current);
        Assert.False(b.Unreadable);
        Assert.Equal(["Alpha", "beta", "gamma"], b.Folders);
        Assert.Equal(Path.GetDirectoryName(_root), b.Parent);
        b.Enter("beta");
        Assert.Equal(Path.Combine(_root, "beta"), b.Current);
        Assert.Equal(["inner"], b.Folders);
        Assert.True(b.Up());
        Assert.Equal(_root, b.Current);
        var top = new FolderBrowser(Path.GetPathRoot(_root)!);
        Assert.Null(top.Parent);
        Assert.False(top.Up());
    }

    [Fact]
    public void The_start_folder_is_the_nearest_existing_one_and_the_default_is_the_saves_automap_folder()
    {
        Assert.Equal(_root, FolderBrowser.StartFolder(Path.Combine(_root, "missing", "deeper")));
        Assert.Equal(Path.Combine(_root, "beta"), FolderBrowser.StartFolder(Path.Combine(_root, "beta") + Path.DirectorySeparatorChar));
        Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), FolderBrowser.StartFolder(null));
        Assert.Equal(Path.Combine(ClientSettings.SavesFolder, "automap"), AutomapSession.DefaultExportFolder);
        var session = new AutomapSession(new ClientSettings(), new GoldBox.Data.Module.QolSaveSections(), () => { });
        Assert.Equal(AutomapSession.DefaultExportFolder, session.ExportFolder);
    }

    [Fact]
    public void Shortening_keeps_the_end_at_a_separator_in_upper_case_and_replaces_undrawable_characters()
    {
        Assert.Equal("/HOME/ME/MAPS", FolderBrowser.Shorten("/home/me/maps", 20));
        Assert.Equal(".../POR-SAVES/AUTOMAP", FolderBrowser.Shorten("/home/me/.local/share/goldbox/por-saves/automap", 21));
        Assert.Equal(".../AUTOMAP", FolderBrowser.Shorten("/home/me/por-saves/automap", 16)); // cut at a separator
        Assert.Equal("...LONGFOLDERNAME", FolderBrowser.Shorten("/a/averylongfoldername", 17)); // none fits
        Assert.Equal("/HOME/?/CAF?", FolderBrowser.Shorten("/home/~/café", 20));
        Assert.Equal(20, FolderBrowser.Shorten(new string('x', 50), 20).Length);
    }

    [Fact]
    public void A_new_folder_takes_the_next_free_name_and_a_folder_that_cannot_be_listed_says_so()
    {
        var b = new FolderBrowser(_root);
        Assert.Equal("maps", b.MakeFolder());
        Assert.Equal("maps-2", b.MakeFolder());
        Assert.Contains("maps-2", b.Folders);
        Assert.True(b.Writable());
        if (OperatingSystem.IsWindows() || Environment.UserName == "root")
            return;
        var locked = Path.Combine(_root, "gamma");
        File.SetUnixFileMode(locked, UnixFileMode.None);
        b.Enter("gamma");
        Assert.True(b.Unreadable);
        Assert.Empty(b.Folders);
        Assert.False(b.Writable());
        Assert.Null(b.MakeFolder());
    }

    [Fact]
    public void Keys_and_pad_browse_and_use_a_folder_and_cancel_changes_nothing()
    {
        var host = new Host();
        var picked = new List<string?>();
        var screen = new FolderPickerScreen(Font(), host, _root, picked.Add);
        var input = new ActionInput(InputBindings.Defaults());
        // Rows: USE 0, DEFAULT 1, NEW 2, .. 3, Alpha 4, beta 5, gamma 6.
        for (int i = 0; i < 5; i++)
            Press(screen, input, GameAction.MenuDown);
        Press(screen, input, GameAction.MenuRight);            // into beta
        Assert.Equal(Path.Combine(_root, "beta"), screen.Browser.Current);
        Press(screen, input, GameAction.MenuLeft);             // back up: beta stays chosen
        Press(screen, input, GameAction.Confirm);              // into beta again
        Assert.Equal(Path.Combine(_root, "beta"), screen.Browser.Current);
        Press(screen, input, GameAction.PreviousMember);       // page up: USE THIS FOLDER
        Press(screen, input, GameAction.Confirm);
        Assert.Equal([Path.Combine(_root, "beta")], picked);
        Assert.Equal(1, host.Pops);

        var other = new FolderPickerScreen(Font(), host, _root, picked.Add);
        Press(other, input, GameAction.MenuDown);
        Press(other, input, GameAction.MenuRight);             // DEFAULT is no folder: Right does nothing
        Press(other, input, GameAction.Cancel);
        Assert.Single(picked);
        Assert.Equal(2, host.Pops);
    }

    [Fact]
    public void The_mouse_clicks_rows_scrolls_with_the_wheel_and_right_click_backs_out()
    {
        for (int i = 0; i < 30; i++)
            Directory.CreateDirectory(Path.Combine(_root, $"z{i:D2}"));
        var host = new Host();
        var picked = new List<string?>();
        var screen = new FolderPickerScreen(Font(), host, _root, picked.Add);
        var input = new ActionInput(InputBindings.Defaults());
        var frame = new IndexedFrame(320, 200);
        screen.Draw(frame, input);
        // 37 rows; the wheel turned down one notch moves the page by three: row 4 shows row 3 (..).
        input.Update(default, default, new MouseState(10, 10, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
            TimeSpan.Zero, p => new(p.X, p.Y));
        input.Update(default, default, new MouseState(10, 10, -120, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
            TimeSpan.Zero, p => new(p.X, p.Y));
        Assert.Equal(-1, input.WheelSteps);
        screen.Update(input);
        Click(screen, input, 4);                               // ..: up one folder
        Assert.Equal(Path.GetDirectoryName(_root), screen.Browser.Current);
        screen = new FolderPickerScreen(Font(), host, _root, picked.Add);
        Click(screen, input, 8);                               // row 4: Alpha
        Assert.Equal(Path.Combine(_root, "Alpha"), screen.Browser.Current);
        Click(screen, input, 5);                               // DEFAULT
        Assert.Equal([null], picked);
        Assert.Equal(1, host.Pops);
        screen = new FolderPickerScreen(Font(), host, _root, picked.Add);
        Click(screen, input, 6);                               // NEW FOLDER: made and opened
        Assert.Equal(Path.Combine(_root, "maps"), screen.Browser.Current);
        Click(screen, input, 10, right: true);
        Assert.Equal(2, host.Pops);
        Assert.Single(picked);
    }

    [Fact]
    public void A_folder_that_cannot_be_read_is_refused()
    {
        if (OperatingSystem.IsWindows() || Environment.UserName == "root")
            return;
        File.SetUnixFileMode(Path.Combine(_root, "gamma"), UnixFileMode.None);
        var host = new Host();
        var picked = new List<string?>();
        var screen = new FolderPickerScreen(Font(), host, Path.Combine(_root, "gamma"), picked.Add);
        var input = new ActionInput(InputBindings.Defaults());
        screen.Draw(new IndexedFrame(320, 200), input);
        Assert.True(screen.Browser.Unreadable);
        Press(screen, input, GameAction.Confirm);              // USE THIS FOLDER
        Assert.Empty(picked);
        Assert.Equal(0, host.Pops);
    }

    [Fact]
    public void The_options_row_shows_the_folder_and_opens_the_picker_which_saves_the_choice()
    {
        var settings = new ClientSettings();
        int saves = 0;
        var row = SettingToggle.AutomapExportFolder(settings, () => saves++);
        Assert.Equal("EXPORT FOLDER: DEFAULT", row.Row);
        settings.AutomapExportFolder = "/home/someone/.local/share/goldbox/por-saves/automap-pictures";
        Assert.Equal("EXPORT FOLDER: .../AUTOMAP-PICTURES", row.Row);
        Assert.True(row.Row.Length <= SettingToggle.RowWidth);
        settings.AutomapExportFolder = _root;
        var host = new Host();
        var options = new OptionsScreen(Font(), host, [new OptionGroup("AUTOMAP", [row])]);
        var input = new ActionInput(InputBindings.Defaults());
        Press(options, input, GameAction.Confirm);
        var picker = Assert.IsType<FolderPickerScreen>(Assert.Single(host.Pushed));
        Assert.Equal(_root, picker.Browser.Current);
        Press(picker, input, GameAction.MenuDown);             // DEFAULT
        Press(picker, input, GameAction.Confirm);
        Assert.Null(settings.AutomapExportFolder);
        Assert.Equal(1, saves);
        Press(options, input, GameAction.MenuLeft);            // Left on the row does nothing
        Assert.Single(host.Pushed);
    }

    [Fact]
    public void The_help_follows_the_device()
    {
        var b = InputBindings.Defaults();
        Assert.Equal(("ENTER CHOOSE  ESC BACK  HOME/END PAGE", "LEFT PARENT  RIGHT OPEN"), FolderPickerScreen.Help(b, InputDevice.Keyboard));
        Assert.Equal(("A CHOOSE  B BACK  LB/RB PAGE", "DPAD LEFT PARENT  DPAD RIGHT OPEN"), FolderPickerScreen.Help(b, InputDevice.Gamepad));
        Assert.StartsWith("CLICK", FolderPickerScreen.Help(b, InputDevice.Mouse).Item1);
    }
}
