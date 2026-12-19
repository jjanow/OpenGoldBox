using GoldBox.Client.Input;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client.Tests;

/// <summary>
/// The GENERAL group's SKIP PAUSES row (<see cref="ClientSettings.SkipPauses"/>, on by default since s208): it steps by
/// keys, pad and mouse, saves each change, and the value handed on lets Confirm (the pad's A) end a pause.
/// </summary>
public class SkipPausesOptionTests
{
    private sealed class Host : IScreenHost
    {
        public void Push(IScreen screen) { }
        public void Pop() { }
        public void Quit() { }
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
        if (s.MapClick(new ScreenClick(40, row * 8 + 4, false)) is { } a)
            input.Inject(a);
        s.Update(input);
    }

    private static readonly TimeSpan T0 = TimeSpan.Zero;

    private static void PadFrame(ActionInput i, Buttons b) =>
        i.Update(default, new GamePadState(default, default, new GamePadButtons(b), default),
            default, T0, _ => null);

    [Fact]
    public void Row_starts_on_and_steps_with_keys_pad_and_mouse()
    {
        var settings = new ClientSettings();
        var applied = new List<bool>();
        int saves = 0;
        var row = SettingToggle.SkipPauses(settings, applied.Add, () => saves++);
        Assert.Equal("SKIP PAUSES: ON", row.Row);
        Assert.All(row.Help, h => Assert.True(h.Length <= 37, h));
        var screen = new OptionsScreen(
            new TextFont(new byte[177 * 8]),
            new Host(),
            [new OptionGroup("GENERAL", [row])]);
        var input = new ActionInput(InputBindings.Defaults());
        Press(screen, input, GameAction.Confirm);
        Press(screen, input, GameAction.MenuLeft);
        Click(screen, input, 4);
        Assert.Equal([false, true, false], applied);
        Assert.False(settings.SkipPauses);
        Assert.Equal(3, saves);
    }

    [Fact]
    public void Applied_value_lets_pad_A_end_a_pause()
    {
        var input = new ActionInput(InputBindings.Defaults());
        var row = SettingToggle.SkipPauses(
            new ClientSettings { SkipPauses = false },
            v => input.SkipPauses = v,
            () => { });
        row.Step(true);
        PadFrame(input, Buttons.A);
        input.ReadingKeys(false);
        Assert.True(input.SkipsPause);
        row.Step(true);
        PadFrame(input, default);
        PadFrame(input, Buttons.A);
        input.ReadingKeys(false);
        Assert.False(input.SkipsPause);
        Assert.True(input.HasBuffered);
    }

    [Fact]
    public void The_row_is_in_the_general_group_after_animation()
    {
        var g = OptionGroups.Build(
                new ClientSettings(),
                new OptionHooks { Saved = () => { } })
            .Single(x => x.Name == "GENERAL");
        Assert.Equal(
            ["ANIMATION", "SKIP PAUSES"],
            g.Toggles.Take(2).Select(t => t.Label).ToArray());
    }
}
