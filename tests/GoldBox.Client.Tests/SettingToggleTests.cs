using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>
/// The on/off rows of the OPTIONS page: KEY HINTS (<see cref="ClientSettings.KeyHints"/>, on by default since s207),
/// STRETCH 4:3 (<see cref="ClientSettings.Stretch43"/>) flipping with keys, pad and mouse, saved on each change, the rows
/// under them reachable; the switches removed in s207 (AFTER DEFEAT, ENDING PAGES, JOURNAL, the SAVES switches) are gone.
/// </summary>
public class SettingToggleTests
{
    private sealed class Host : IScreenHost
    {
        public int Pops, Quits;
        public void Push(IScreen screen) { }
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

    private static void Click(IScreen s, ActionInput input, int row)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        if (s.MapClick(new ScreenClick(20, row * 8 + 4, false)) is { } a)
            input.Inject(a);
        s.Update(input);
    }

    /// <summary>KEY HINTS (<see cref="ClientSettings.KeyHints"/>, s135; on by default since s207): the pad's and the
    /// mouse's hints are drawn either way; a settings file without the key reads as on.</summary>
    [Fact]
    public void Key_hints_are_on_by_default_and_always_on_for_pad_and_mouse()
    {
        var settings = new ClientSettings();
        Assert.True(settings.KeyHints);
        Assert.True(ClientSettings.FromJson("{}").KeyHints);
        Assert.True(KeyHints.Shown(InputDevice.Keyboard, settings));
        Assert.False(KeyHints.Shown(InputDevice.Keyboard, null));
        int saves = 0;
        var t = SettingToggle.KeyHints(settings, () => saves++);
        Assert.Equal("KEY HINTS: ON", t.Row);
        Assert.Contains("ON IS THE DEFAULT", t.Explanation);
        Assert.DoesNotContain("ORIGINAL", t.Explanation);
        t.Flip();
        Assert.False(settings.KeyHints);
        Assert.False(KeyHints.Shown(InputDevice.Keyboard, settings));
        Assert.True(KeyHints.Shown(InputDevice.Gamepad, settings));
        Assert.True(KeyHints.Shown(InputDevice.Mouse, settings));
        Assert.False(ClientSettings.FromJson(settings.ToJson()).KeyHints);
        Assert.Equal(1, saves);
        Assert.Contains(OptionGroups.Build(settings, new OptionHooks { Saved = () => { } }).Single(g => g.Name == "CONTROLLER").Toggles,
            o => o.Label == "KEY HINTS");
        Assert.True(ClientOptions.Parse(["--key-hints"]).KeyHints);
        Assert.False(ClientOptions.Parse(["--no-key-hints"]).KeyHints);
        Assert.Null(ClientOptions.Parse([]).KeyHints);
    }

    /// <summary>The flags of the removed switches are gone with them (s207).</summary>
    [Theory]
    [InlineData("--ending-wait")]
    [InlineData("--no-ending-wait")]
    [InlineData("--no-param")]
    public void Removed_switch_flags_are_unknown(string flag) =>
        Assert.Throws<ArgumentException>(() => ClientOptions.Parse([flag]));

    [Fact]
    public void The_options_page_flips_stretch_with_keys_pad_and_mouse()
    {
        var settings = new ClientSettings();
        int saves = 0;
        bool? applied = null;
        var toggle = SettingToggle.Stretch(settings, v => applied = v, () => saves++);
        var host = new Host();
        var screen = new OptionsScreen(new TextFont(new byte[177 * 8]), host,
            [new OptionGroup("DISPLAY", [toggle, SettingToggle.ShrinkToFit(settings, null, () => { })])]);
        var input = new ActionInput(InputBindings.Defaults());

        // The page opens on the group's first row, STRETCH 4:3; up wraps to SHRINK TO FIT and back.
        Assert.Equal("STRETCH 4:3: OFF", toggle.Row);
        Press(screen, input, GameAction.MenuUp);
        Press(screen, input, GameAction.MenuUp);
        Press(screen, input, GameAction.Confirm);                // keyboard Enter / pad A
        Assert.True(settings.Stretch43);
        Assert.True(applied);
        Press(screen, input, GameAction.MenuRight);              // arrow / d-pad
        Assert.False(settings.Stretch43);
        Press(screen, input, GameAction.MenuLeft);
        Assert.True(settings.Stretch43);
        Assert.True(settings.ShrinkToFit);                       // the row under it is untouched (on by default)
        // The rows: DISPLAY 3, STRETCH 4:3 4, SHRINK TO FIT 5. The mouse flips it back.
        Click(screen, input, 4);
        Assert.False(settings.Stretch43);
        Assert.Equal(4, saves);
        Click(screen, input, 5);
        Assert.False(settings.ShrinkToFit);
        Assert.False(settings.Stretch43);
        Assert.True(ClientSettings.FromJson(new ClientSettings { Stretch43 = true }.ToJson()).Stretch43);
        Assert.Equal(0, host.Pops);
        Press(screen, input, GameAction.Cancel);                 // back
        Assert.Equal(1, host.Pops);
    }

    /// <summary>The controls screen has no toggle rows (they are on the OPTIONS page's GENERAL group): with the art
    /// row, ART 17, KEY REMAP 18, RESET 19, BACK 20, QUIT 21.</summary>
    [Fact]
    public void The_controls_screen_keeps_its_rows_without_toggles()
    {
        var art = new ClientArt(null, null, new ScreenPalette(), PorArtChoice.Best);
        var host = new Host();
        var screen = new ControlsScreen(new TextFont(new byte[177 * 8]), host, art);
        var input = new ActionInput(InputBindings.Defaults());
        // Up from the first action wraps to QUIT, then BACK, RESET, KEY REMAP, ART.
        for (int i = 0; i < 5; i++)
            Press(screen, input, GameAction.MenuUp);
        Press(screen, input, GameAction.Confirm);
        Assert.Equal(PorArtChoice.Amiga, art.Choice);
        Click(screen, input, 17);
        Assert.Equal(PorArtChoice.Dos, art.Choice);
        Click(screen, input, 20);                                // BACK
        Assert.Equal(1, host.Pops);
        Click(screen, input, 21);                                // QUIT
        Assert.Equal(1, host.Quits);
    }

    /// <summary>ROSTER DELETES was removed (user s193): no row, no flag; an old settings file that has it still loads.</summary>
    [Fact]
    public void The_roster_delete_option_is_gone()
    {
        Assert.DoesNotContain("--roster-deletes", ClientOptions.Usage);
        Assert.NotNull(ClientSettings.FromJson("{\"RosterDeletes\": true}"));
    }

    /// <summary>An old client.json (before s207): the removed switches' keys are ignored and the older value words read
    /// as their new names, while every other setting in the file is kept (nothing resets to the defaults).</summary>
    [Fact]
    public void An_old_settings_file_with_removed_keys_and_original_words_keeps_its_other_settings()
    {
        const string old = """
            {
              "Art": "dos",
              "Sound": "adlib",
              "AnimationSpeed": "original",
              "Stretch43": true,
              "AfterDefeatMenu": true,
              "EndingPagesWait": false,
              "SkipPauses": true,
              "ProgramWord": "STING",
              "Scaling": "original",
              "ShrinkToFit": false,
              "ReadableFont": true,
              "Journal": true,
              "SaveList": true,
              "MoreSaveSlots": false,
              "SaveBackups": true,
              "SaveAnywhere": true,
              "Autosaves": 5,
              "KeyHints": false,
              "DebugTools": true
            }
            """;
        var s = ClientSettings.FromJson(old);
        Assert.Equal("dos", s.Art);
        Assert.Equal("adlib", s.Sound);
        Assert.Equal(AnimationSpeed.Normal, s.AnimationSpeedChoice);
        Assert.Equal(FrameScaling.Sharp, s.ScalingChoice);
        Assert.True(s.Stretch43);
        Assert.True(s.SkipPauses);
        Assert.False(s.ShrinkToFit);
        Assert.Equal(FontChoice.Readable, s.FontChoice);
        Assert.Equal(5, s.Autosaves);
        Assert.False(s.KeyHints);
        Assert.True(s.DebugTools);
        // Saved again: the new words, none of the removed keys.
        var json = s.ToJson();
        Assert.Contains("\"normal\"", json);
        Assert.Contains("\"sharp\"", json);
        foreach (var gone in new[] { "AfterDefeatMenu", "EndingPagesWait", "ProgramWord", "\"Journal\"", "SaveList", "MoreSaveSlots",
                     "SaveBackups", "SaveAnywhere", "ReadableFont", "\"AnimationSpeed\": \"original\"", "\"Scaling\": \"original\"" })
            Assert.DoesNotContain(gone, json);
        // A file without these keys: the s207 defaults.
        var d = ClientSettings.FromJson("{}");
        Assert.True(d.ShrinkToFit && d.KeyHints);
        Assert.Equal(3, d.Autosaves);
        Assert.Equal(AnimationSpeed.Normal, d.AnimationSpeedChoice);
        Assert.Equal(FrameScaling.Sharp, d.ScalingChoice);
        Assert.False(d.Stretch43);
    }
}
