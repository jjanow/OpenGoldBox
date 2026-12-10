using GoldBox.Client.Input;
using GoldBox.Client.Screens;

namespace GoldBox.Client.Tests;

/// <summary>
/// The first start's setup screen (no game folder set): the game-folder check, the text wrap, the picker it opens (no
/// NEW FOLDER row, an import only reads), a refused folder's note and a game folder handed on; Cancel and QUIT quit.
/// </summary>
public class SetupScreenTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "goldbox-tests", "setup-" + Guid.NewGuid().ToString("N")[..8]);

    public SetupScreenTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "game"));
        Directory.CreateDirectory(Path.Combine(_root, "other"));
        File.WriteAllText(Path.Combine(_root, "game", "start.exe"), "");
        File.WriteAllText(Path.Combine(_root, "game", "GAME.OVR"), "");
        File.WriteAllText(Path.Combine(_root, "other", "START.EXE"), "");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private sealed class Host : IScreenHost
    {
        public int Pops, Quits;
        public List<IScreen> Pushed { get; } = [];
        public void Push(IScreen screen) => Pushed.Add(screen);
        public void Pop() => Pops++;
        public void Quit() => Quits++;
        public void SaveBindings() { }
    }

    private static void Press(IScreen s, ActionInput input, GameAction a)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        input.Inject(a);
        s.Update(input);
    }

    [Fact]
    public void A_game_folder_holds_start_exe_and_game_ovr_in_any_case()
    {
        Assert.True(SetupScreen.LooksLikeGame(Path.Combine(_root, "game")));
        Assert.False(SetupScreen.LooksLikeGame(Path.Combine(_root, "other")));
        Assert.False(SetupScreen.LooksLikeGame(Path.Combine(_root, "missing")));
    }

    [Fact]
    public void Text_wraps_at_spaces_and_cuts_long_words()
    {
        Assert.Equal(["AB CD", "EF"], SetupScreen.Wrap("ab cd ef", 5));
        Assert.Equal(["ABCDE", "FG H"], SetupScreen.Wrap("abcdefg h", 5));
    }

    [Fact]
    public void The_picker_refuses_a_folder_without_the_game_and_hands_on_one_with_it()
    {
        var host = new Host();
        string? used = null;
        var setup = new SetupScreen(host, "Pool of Radiance folder not set", _root, d => used = d);
        var input = new ActionInput(InputBindings.Defaults());
        Press(setup, input, GameAction.Confirm);
        var picker = Assert.IsType<FolderPickerScreen>(Assert.Single(host.Pushed));
        Assert.Equal("USE THIS FOLDER", picker.SelectedLabel);
        // No NEW FOLDER row: USE, "..", then the subfolders.
        Press(picker, input, GameAction.MenuDown);
        Assert.StartsWith("..", picker.SelectedLabel);

        Press(picker, input, GameAction.MenuUp);
        Press(picker, input, GameAction.Confirm); // the root: no game in it
        Assert.Null(used);
        Assert.Contains("NO START.EXE", setup.Note);

        host.Pushed.Clear();
        Press(setup, input, GameAction.Confirm);
        var second = Assert.IsType<FolderPickerScreen>(Assert.Single(host.Pushed));
        second.Browser.Open(Path.Combine(_root, "game"));
        Press(second, input, GameAction.Confirm);
        Assert.Equal(Path.Combine(_root, "game"), used);
        Assert.Equal("", setup.Note);
    }

    [Fact]
    public void A_curse_folder_is_taken()
    {
        var curse = Path.Combine(_root, "curse");
        Directory.CreateDirectory(curse);
        File.WriteAllText(Path.Combine(curse, "START.EXE"), "... curse.cfg ...");
        File.WriteAllText(Path.Combine(curse, "GAME.OVR"), "");
        File.WriteAllText(Path.Combine(curse, "ECL1.DAX"), "");
        var host = new Host();
        string? used = null;
        var setup = new SetupScreen(host, "x", _root, d => used = d);
        var input = new ActionInput(InputBindings.Defaults());
        Press(setup, input, GameAction.Confirm);
        var picker = Assert.IsType<FolderPickerScreen>(Assert.Single(host.Pushed));
        picker.Browser.Open(curse);
        Press(picker, input, GameAction.Confirm);
        Assert.Equal(curse, used);
        Assert.Equal("", setup.Note);
    }

    [Fact]
    public void Another_gold_box_games_folder_is_named_not_used()
    {
        var blades = Path.Combine(_root, "blades");
        Directory.CreateDirectory(blades);
        File.WriteAllText(Path.Combine(blades, "START.EXE"), "... blades.cfg ...");
        File.WriteAllText(Path.Combine(blades, "GAME.OVR"), "");
        File.WriteAllText(Path.Combine(blades, "ECL1.DAX"), "");
        var host = new Host();
        string? used = null;
        var setup = new SetupScreen(host, "x", _root, d => used = d);
        var input = new ActionInput(InputBindings.Defaults());
        Press(setup, input, GameAction.Confirm);
        var picker = Assert.IsType<FolderPickerScreen>(Assert.Single(host.Pushed));
        picker.Browser.Open(blades);
        Press(picker, input, GameAction.Confirm);
        Assert.Null(used);
        Assert.Equal("THAT IS SECRET OF THE SILVER BLADES, NOT PLAYABLE YET", setup.Note);
    }

    [Fact]
    public void Cancel_and_quit_close_the_window()
    {
        var host = new Host();
        var setup = new SetupScreen(host, "x", _root, _ => { });
        var input = new ActionInput(InputBindings.Defaults());
        Press(setup, input, GameAction.Cancel);
        Assert.Equal(1, host.Quits);
        Press(setup, input, GameAction.MenuDown);
        Press(setup, input, GameAction.Confirm);
        Assert.Equal(2, host.Quits);
        Assert.Empty(host.Pushed);
    }
}
