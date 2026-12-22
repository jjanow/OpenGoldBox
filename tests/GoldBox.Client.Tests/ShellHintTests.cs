using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Module.Sotsb;
using GoldBox.Data.Por;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client.Tests;

/// <summary>What the shell shows on every game (s233): SAVE's own key, the device a hint names, the save list's row of a party
/// that has not begun, the side panels at the party's end.</summary>
public class ShellHintTests
{
    private static readonly GamePadState Pad = new(Vector2.Zero, Vector2.Zero, 0, 0, default(Buttons));

    [Fact]
    public void The_adventure_menus_letters_are_bound_and_save_keeps_F5()
    {
        var b = InputBindings.Defaults();
        var actions = new[] { GameAction.AreaMap, GameAction.Cast, GameAction.View, GameAction.Encamp, GameAction.Search, GameAction.Look };
        for (int i = 0; i < actions.Length; i++)
            Assert.Contains(ShellAdventure.Word(ShellAdventure.Order[i])[..1], b.Keys(actions[i]));
        Assert.Equal("SAVE", ShellAdventure.Word(AdventureCommand.Save));
        Assert.Equal(["F5"], b.Keys(GameAction.SaveAnywhere)); // S is Search's (decided s77)
        Assert.Equal([GameAction.Search], b.ActionsFor(InputDevice.Keyboard, "S"));
        Assert.Equal([GameAction.Search], BindingConflicts.With(b, GameAction.SaveAnywhere, InputDevice.Keyboard, "S"));
    }

    [Fact]
    public void The_hints_start_on_a_connected_pad_and_follow_the_device_used()
    {
        var input = new ActionInput(InputBindings.Defaults());
        void Frame(GamePadState pad, MouseState mouse = default, params Keys[] k) =>
            input.Update(new KeyboardState(k), pad, mouse, TimeSpan.Zero, p => p);
        var pointer = new MouseState(50, 60, 0, default, default, default, default, default);
        Frame(default, pointer);
        Assert.Equal(InputDevice.Keyboard, input.LastDevice); // the pointer was there already: no move
        Frame(Pad, pointer);
        Assert.Equal(InputDevice.Gamepad, input.LastDevice);  // found a few frames after the start
        Frame(Pad, pointer, Keys.Enter);
        Assert.Equal(InputDevice.Keyboard, input.LastDevice);
        Frame(Pad, pointer);
        Assert.Equal(InputDevice.Keyboard, input.LastDevice); // a key was used: the pad must be pressed
        Frame(new GamePadState(Vector2.Zero, Vector2.Zero, 0, 0, Buttons.A), pointer);
        Assert.Equal(InputDevice.Gamepad, input.LastDevice);
        Frame(Pad, new MouseState(51, 60, 0, default, default, default, default, default));
        Assert.Equal(InputDevice.Mouse, input.LastDevice);
    }

    [Fact]
    public void A_key_line_names_the_device_and_a_notice_stays()
    {
        var b = InputBindings.Defaults();
        const string line = "PRESS <ENTER>/<RETURN> TO CONTINUE";
        Assert.Equal(line, PromptLabels.Continue(line, b, InputDevice.Keyboard));
        Assert.Equal("PRESS A TO CONTINUE", PromptLabels.Continue(line, b, InputDevice.Gamepad));
        Assert.Equal("CLICK TO CONTINUE", PromptLabels.Continue(line, b, InputDevice.Mouse));
        Assert.Equal("PRESS A KEY", PromptLabels.Continue(null, b, InputDevice.Keyboard));
        Assert.Equal("TRADE: NOT IN THIS BUILD YET.", PromptLabels.Continue("TRADE: NOT IN THIS BUILD YET.", b, InputDevice.Gamepad));
    }

    [Fact]
    public void Only_the_programs_own_key_line_is_the_shells()
    {
        using var runner = new ScriptRunner();
        var memory = new EclMemory();
        var player = new ClientPlayer(runner, () => memory);
        Assert.False(player.IsKeyLine("PRESS BUTTON TO CONTINUE")); // no program text: a script's word
        Assert.False(player.IsKeyLine(""));
    }

    [Fact]
    public void The_side_panels_are_off_at_the_partys_end_until_the_next_command()
    {
        using var runner = new ScriptRunner();
        var memory = new EclMemory();
        var player = new ClientPlayer(runner, () => memory) { Resources = new ClientResources() };
        Assert.True(player.SidePanels);
        runner.Start(() => player.PartyDestroyed(null!));
        Assert.NotNull(player.Window);
        Assert.False(player.SidePanels);
        for (int guard = 0; runner.Busy && guard < 5000; guard++)
            runner.Answer(null);
        Assert.False(player.SidePanels); // the game is over: nothing flashes up before the menu
        player.CommandPrompt(null!);
        Assert.True(player.SidePanels);
    }

    private static SaveEntry Row(EngineSaveDocument save)
    {
        var folder = Directory.CreateTempSubdirectory("goldbox-row-");
        try
        {
            var path = Path.Combine(folder.FullName, "a.json");
            PorEngineSave.Write(path, save);
            return new SaveBook(new ClientSettings(), folder.FullName).Describe('A', path);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static EngineSaveDocument Blank(string game, int hour = 0)
    {
        byte[] Words(int size, int at) { var d = new byte[size]; d[at] = (byte)hour; return d; }
        var id = new SaveModuleRef { Id = game };
        var from = new SourceRef { Container = "SAVGAMA.DAT" };
        const int h = 2 * (0x4BC9 - 0x4B00);
        return game switch
        {
            "por" => PorEngineSave.FromOriginal(Words(PorSaveGame.Size, PorSaveGame.Off4900 + 2 * (0x49C9 - 0x4900)), readFile: null, id),
            "cotab" => CotabEngineSave.FromOriginal(Words(CotabSaveGame.Size, 1 + h), null, id, source: from),
            "sotsb" => SotsbEngineSave.FromOriginal(Words(SotsbSaveGame.Size, SotsbSaveGame.Off4B00 + h), null, id, from),
            "cok" => CokEngineSave.FromOriginal(Words(CokSaveGame.Size, CokSaveGame.Off4B00 + h), null, id, from),
            "dkk" => DkkEngineSave.FromOriginal(Words(DkkSaveGame.Size, DkkSaveGame.Off4B00 + h / 2), null, id, 'A'),
            _ => PodEngineSave.FromOriginal(Words(PodSaveGame.Size, 4 + 3), null, id, 'A'),
        };
    }

    [Theory]
    [InlineData("por")]
    [InlineData("cotab")]
    [InlineData("sotsb")]
    [InlineData("pod")]
    [InlineData("cok")]
    [InlineData("dkk")]
    public void A_party_that_has_not_begun_says_so_in_the_save_list(string game)
    {
        var row = Row(Blank(game));
        Assert.Equal((SaveBook.NotStarted, ""), (row.Area, row.Time));
        Assert.Equal("A  NOT STARTED", row.Row);
        Assert.NotEqual(SaveBook.NotStarted, Row(Blank(game, hour: 9)).Area);
    }

    [Fact]
    public void Phlans_own_script_0_with_its_bytes_is_a_game_begun()
    {
        var d = new byte[PorSaveGame.Size];
        d[PorSaveGame.OffScript] = 7;
        Assert.Equal("AREA 0", Row(PorEngineSave.FromOriginal(d, readFile: null, new SaveModuleRef { Id = "por" })).Area);
    }

    [Fact]
    public void A_name_that_ends_in_a_space_closes_up_in_a_sentence()
    {
        var c = new EclCharacter { Name = "GARIN " };
        Assert.Equal("GARIN ", c.Name); // the record as it is
        Assert.Equal("GARIN", c.NameInText);
    }
}
