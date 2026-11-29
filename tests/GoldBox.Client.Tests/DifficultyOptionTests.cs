using System.Text.Json.Nodes;
using GoldBox.Client.Input;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Module;

namespace GoldBox.Client.Tests;

/// <summary>
/// Option DIFFICULTY (docs/qol-plan.md lane G): the setting's words, the OPTIONS row (keys / pad and mouse step it,
/// ORIGINAL first), and the engine save's <c>qol</c> section <c>difficulty</c> it travels in.
/// </summary>
public class DifficultyOptionTests
{
    private sealed class Host : IScreenHost
    {
        public void Push(IScreen screen) { }
        public void Pop() { }
        public void Quit() { }
        public void SaveBindings() { }
    }

    [Fact]
    public void Words_round_trip_and_unknown_reads_as_original()
    {
        var s = new ClientSettings();
        Assert.Null(s.DifficultyChoice);
        Assert.Equal("original", s.Difficulty);
        foreach (var l in Enum.GetValues<DifficultyLevel>())
        {
            s.DifficultyChoice = l;
            Assert.Equal(l, ClientSettings.ParseDifficulty(s.Difficulty));
        }
        Assert.Equal("champion", s.Difficulty);
        foreach (var w in new[] { "original", "", "hard", "2", "Veteran2", null })
            Assert.Null(ClientSettings.ParseDifficulty(w));
        Assert.Equal(DifficultyLevel.Adept, ClientSettings.ParseDifficulty("ADEPT"));
    }

    [Fact]
    public void Options_row_steps_through_the_levels_by_keys_pad_and_mouse()
    {
        var s = new ClientSettings();
        int saves = 0;
        var toggle = SettingToggle.Difficulty(s, () => saves++);
        Assert.Equal("DIFFICULTY: ORIGINAL", toggle.Row);
        Assert.All(toggle.Help, h => Assert.True(h.Length <= 37, h));
        var screen = new OptionsScreen(new TextFont(new byte[177 * 8]), new Host(), [new OptionGroup("DIFFICULTY", [toggle])]);
        var input = new ActionInput(InputBindings.Defaults());
        void Press(GameAction a)
        {
            input.Update(default, default, default, TimeSpan.Zero, _ => null);
            input.Inject(a);
            screen.Update(input);
        }
        Press(GameAction.Confirm);
        Assert.Equal(DifficultyLevel.Novice, s.DifficultyChoice);
        Press(GameAction.MenuRight);
        Press(GameAction.MenuRight);
        Assert.Equal(DifficultyLevel.Veteran, s.DifficultyChoice);
        Press(GameAction.MenuLeft);
        Assert.Equal("DIFFICULTY: SQUIRE", toggle.Row);
        // A click on the row (row 4: under the heading on row 3) steps it on.
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        if (screen.MapClick(new ScreenClick(40, 4 * 8 + 4, false)) is { } a)
            input.Inject(a);
        screen.Update(input);
        Assert.Equal(DifficultyLevel.Veteran, s.DifficultyChoice);
        for (int i = 0; i < 3; i++)
            Press(GameAction.MenuRight); // ADEPT, CHAMPION, then wraps to ORIGINAL
        Assert.Null(s.DifficultyChoice);
        Assert.Equal(8, saves); // one per step
    }

    [Fact]
    public void The_level_travels_in_the_save_section_and_an_old_save_keeps_the_setting()
    {
        var s = new ClientSettings { DifficultyChoice = DifficultyLevel.Adept };
        int saves = 0;
        var qol = new QolSaveSections();
        qol.Register(ClientSettings.DifficultySection, s.WriteDifficulty, n => s.ReadDifficulty(n, () => saves++));
        // Attach / Restore touch only the qol sections.
        var empty = new EngineSaveDocument
        {
            FormatVersion = EngineSaveDocument.CurrentFormatVersion, Module = null!, Vm = "", Memory = [], Position = null!, Script = null!,
        };
        var saved = qol.Attach(empty);
        Assert.Equal("adept", (string?)saved.Qol![ClientSettings.DifficultySection]!["level"]);

        s.DifficultyChoice = DifficultyLevel.Novice;
        qol.Restore(saved);
        Assert.Equal(DifficultyLevel.Adept, s.DifficultyChoice);
        Assert.Equal(1, saves);

        // Off writes no section; a save without one (older, or converted from an original file) keeps the setting.
        s.DifficultyChoice = null;
        Assert.Null(qol.Attach(empty).Qol);
        s.DifficultyChoice = DifficultyLevel.Champion;
        qol.Restore(empty);
        Assert.Equal(DifficultyLevel.Champion, s.DifficultyChoice);
        Assert.Equal(1, saves);
        s.DifficultyChoice = null;
        qol.Restore(empty);
        Assert.Null(s.DifficultyChoice);

        // An unknown word keeps it too; "original" sets the option off.
        s.DifficultyChoice = DifficultyLevel.Squire;
        s.ReadDifficulty(new JsonObject { ["level"] = "legend" }, () => saves++);
        s.ReadDifficulty(new JsonObject { ["level"] = 3 }, () => saves++);
        s.ReadDifficulty(new JsonObject(), () => saves++);
        Assert.Equal(DifficultyLevel.Squire, s.DifficultyChoice);
        Assert.Equal(1, saves);
        s.ReadDifficulty(new JsonObject { ["level"] = "original" }, () => saves++);
        Assert.Null(s.DifficultyChoice);
        Assert.Equal(2, saves);
    }
}
