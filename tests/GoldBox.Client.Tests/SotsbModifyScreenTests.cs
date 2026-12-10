using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Por;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client.Tests;

/// <summary>
/// Modify and the character gate on SotSB against DOSBox-X (s157): the gate's Up / Down pick the member (extended keys
/// 0x48 / 0x50 into <c>tpov_0100:39ae</c>), the name field is drawn lit (13) while it is asked, and once the name
/// field was visited, or a key went to Constitution (its hit-point redraw), the name stays green (10) on the sheet.
/// The hit points' field draws the current value in 13. The name field (<c>tpov_00ef:24e5</c>): the keyboard edits the
/// name in place, key by key as the BIOS gives them (<see cref="ModifyNameKey"/>), with the cursor the request carries;
/// the pad and the mouse get the text box (<see cref="ModifyNameEdit"/>). DOSBox-X s157 lane I (save A, Guy de Valois):
/// Up, Up, Shift-S, x, y, Backspace, Left, Return, Up, Escape drew the same ten pages as the Client.
/// </summary>
public class SotsbModifyScreenTests
{
    private static string? Dir()
    {
        var d = Environment.GetEnvironmentVariable("GOLDBOX_SOTSB_DIR");
        return string.IsNullOrWhiteSpace(d) || !Directory.Exists(d) ? null : d;
    }

    public sealed class SotsbDataFactAttribute : FactAttribute
    {
        public SotsbDataFactAttribute()
        {
            if (Dir() is null)
                Skip = "needs GOLDBOX_SOTSB_DIR";
        }
    }

    [SotsbDataFact]
    public void The_gate_takes_up_and_down_and_the_name_goes_green_after_a_constitution_key()
    {
        var content = new SotsbGameDirectory(Dir()!);
        var art = PorViewArt.Load(content);
        var temp = Directory.CreateTempSubdirectory("goldbox-sotsb-modscreen-");
        try
        {
            using var runner = new ScriptRunner();
            PorGame? game = null;
            var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game };
            player.SaveFolder = temp.FullName;
            var who = new PorPlayer(player, player, player, player, QuickFight: true);
            var answers = new Queue<object?>();
            var seen = new List<(string Type, bool NameField, bool Visited, bool Arrows)>();
            PartyMenuFlow? flow = null;
            object? Ask(PlayerRequest q)
            {
                seen.Add((q.GetType().Name, flow!.SotsbNameField, flow.SotsbNameVisited, q is ChoiceRequest { UpAnswer: ChoiceRequest.PreviousMember, DownAnswer: ChoiceRequest.NextMember }));
                return answers.Count > 0 ? answers.Dequeue() : throw new InvalidOperationException("no answer for " + q.GetType().Name);
            }
            var ds = GoldBox.Data.Sotsb.SotsbProgram.StartMenuSegment(content)!;
            var recalc = GoldBox.Data.Sotsb.SotsbProgram.RecalcFor(content)!;
            flow = new PartyMenuFlow(Ask, new PartyMenuTexts(null, player.Resources), null, null, new PorRoster(Path.Combine(temp.FullName, "por")), 1)
            {
                Sotsb = new SotsbMenuHooks
                {
                    NewGame = (party, demo) => game = PorGame.SotsbNewGame(content, art, party, who, 1, demo),
                    Load = l => game = PorGame.LoadSotsbSave(content, art, Path.Combine(Dir()!, $"SAVGAM{l}.DAT"), who, 1),
                    Save = (l, g) => player.SaveSotsb(l, g, "menu"),
                    RosterFolder = Path.Combine(temp.FullName, "characters"),
                    ProgramDs = ds,
                    Recalc = recalc,
                },
                SaveSlots = () => ['A'],
                SaveGame = (l, party, g) => player.SaveSotsb(l, g!, "menu"),
                Quit = () => { },
                Resources = player.Resources,
            };
            answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 2)); // Load
            answers.Enqueue(0); // slot A
            answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 2)); // Modify
            answers.Enqueue(0); // the gate: Select
            for (int i = 0; i < 4; i++)
                answers.Enqueue(ModifyKey.Down); // Strength .. Constitution
            answers.Enqueue(ModifyKey.Right); // a key on Constitution
            answers.Enqueue(ModifyKey.Down); // Charisma
            answers.Enqueue(ModifyKey.Down); // the name
            answers.Enqueue(new ModifyNameEdit()); // the pad's A: asked with the text box
            answers.Enqueue(""); // kept
            answers.Enqueue(ModifyKey.Exit);
            answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 8)); // Exit
            answers.Enqueue(0);
            answers.Enqueue(0);
            flow.Run();
            Assert.Contains(seen, s => s.Type == nameof(ChoiceRequest) && s.Arrows);
            var mods = seen.Where(s => s.Type == nameof(ModifyRequest)).ToList();
            Assert.False(mods[0].Visited); // the page as first drawn: the name in its own colour
            Assert.False(mods[4].Visited); // on Constitution, before its key
            Assert.True(mods[5].Visited); // after the key
            var name = Assert.Single(seen, s => s.Type == nameof(TextRequest));
            Assert.True(name.NameField);
        }
        finally
        {
            temp.Delete(true);
        }
    }

    [SotsbDataFact]
    public void The_sheet_lights_the_hit_points_and_the_name_fields_and_greens_a_visited_name()
    {
        var content = new SotsbGameDirectory(Dir()!);
        var r = ClientResources.Load(content);
        var rec = new byte[GoldBox.Core.Ecl.Profiles.EclProfiles.Sotsb13.RecordSize];
        rec[0] = 3;
        System.Text.Encoding.Latin1.GetBytes("Ann").CopyTo(rec, 1);
        rec[0x70] = 20;
        rec[0x1B5] = 20;
        rec[0x1A7] = 1;
        var c = new GoldBox.Core.Ecl.EclCharacter(rec, rec.Length);
        byte ColourOf(int field, bool redrawn, int row, int col)
        {
            var l = SotsbSheet.Build(r, c, 0, [], _ => "", field < 0 ? null : field, redrawn);
            return l.First(t => t.Row == row && t.Col == col).Colour;
        }
        Assert.Equal(11, ColourOf(-1, false, 1, 1)); // the name as the page draws it
        Assert.Equal(13, ColourOf(SotsbSheet.NameField, false, 1, 1));
        Assert.Equal(10, ColourOf(-1, true, 1, 1)); // once visited
        Assert.Equal(13, ColourOf(SotsbSheet.HpField, false, 3, 31));
        Assert.Equal(10, ColourOf(-1, false, 3, 31));
    }

    private static ModifyNameKey? KeyOf(params Keys[] keys)
    {
        var input = new ActionInput(InputBindings.Defaults());
        input.Update(new KeyboardState(keys), default, default, TimeSpan.Zero, _ => null);
        return input.NewInput is (InputDevice.Keyboard, var name) ? PartyMenuScreen.SotsbNameKey(name, input) : null;
    }

    [Fact]
    public void Keys_reach_the_name_routine_as_the_bios_gives_them()
    {
        Assert.Equal(new ModifyNameKey((byte)'x', 0), KeyOf(Keys.X));                 // lower case, as typed
        Assert.Equal(new ModifyNameKey((byte)'S', 0), KeyOf(Keys.LeftShift, Keys.S)); // Shift-S: the cursor left
        Assert.Equal(new ModifyNameKey((byte)'2', 0), KeyOf(Keys.D2));                // a keypad key (Down) by NameKey
        Assert.Equal(new ModifyNameKey(0x08, 0), KeyOf(Keys.Back));
        Assert.Equal(new ModifyNameKey(0x0D, 0), KeyOf(Keys.Enter));
        Assert.Equal(new ModifyNameKey(0x1B, 0), KeyOf(Keys.Escape));
        Assert.Equal(new ModifyNameKey(0, 0x4B), KeyOf(Keys.Left));
        Assert.Equal(new ModifyNameKey(0, 0x53), KeyOf(Keys.Delete));
    }

    /// <summary>
    /// Load save A, Modify Guy de Valois (Create's 200,000 experience): Up, Up to the name; the DOSBox-X keys (Shift-S
    /// wraps the cursor to the trailing space, x types over it and grows the name, y, Backspace, Left does nothing,
    /// Return the hit points, Up, Escape puts the name back); then Modify again: x on the name, the pad's A (the text
    /// box: "Zed") and Keep, which keeps the box's name without typing K.
    /// </summary>
    [SotsbDataFact]
    public void The_keyboard_edits_the_name_in_place_and_the_text_box_serves_the_pad()
    {
        var content = new SotsbGameDirectory(Dir()!);
        var art = PorViewArt.Load(content);
        var temp = Directory.CreateTempSubdirectory("goldbox-sotsb-modify-");
        try
        {
            using var runner = new ScriptRunner();
            PorGame? game = null;
            var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game };
            player.SaveFolder = temp.FullName;
            var who = new PorPlayer(player, player, player, player, QuickFight: true);
            var answers = new Queue<object?>();
            var asked = new List<PlayerRequest>();
            string? nameAtEscape = null;
            object? Ask(PlayerRequest q)
            {
                asked.Add(q);
                if (answers.Count == 0)
                    throw new InvalidOperationException("no answer for " + q.GetType().Name);
                var a = answers.Dequeue();
                if (a is ModifyNameKey { Ascii: 0x1B } && q is ModifyRequest md)
                    nameAtEscape = md.Character.Name;
                return a;
            }
            var flow = new PartyMenuFlow(Ask, new PartyMenuTexts(null, player.Resources), null, null, new PorRoster(Path.Combine(temp.FullName, "por")), 1)
            {
                Sotsb = new SotsbMenuHooks
                {
                    NewGame = (party, demo) => game = PorGame.SotsbNewGame(content, art, party, who, 1, demo),
                    Load = l => game = PorGame.LoadSotsbSave(content, art, Path.Combine(Dir()!, $"SAVGAM{l}.DAT"), who, 1),
                    Save = (l, g) => player.SaveSotsb(l, g, "menu"),
                    RosterFolder = Path.Combine(temp.FullName, "characters"),
                    ProgramDs = GoldBox.Data.Sotsb.SotsbProgram.StartMenuSegment(content),
                    Recalc = GoldBox.Data.Sotsb.SotsbProgram.RecalcFor(content),
                },
                SaveSlots = () => ['A'],
                Quit = () => { },
                SaveGame = (l, party, g) => null,
                Resources = player.Resources,
            };
            answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 2)); // Load (Create, Add, Load, Initialize, Exit)
            answers.Enqueue(0); // slot A
            answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 2)); // Modify (C D M V A R S B E)
            answers.Enqueue(0); // Pick Character: Select
            answers.Enqueue(ModifyKey.Up); // the hit points
            answers.Enqueue(ModifyKey.Up); // the name
            answers.Enqueue(new ModifyNameKey((byte)'S', 0));
            answers.Enqueue(new ModifyNameKey((byte)'x', 0));
            answers.Enqueue(new ModifyNameKey((byte)'y', 0));
            answers.Enqueue(new ModifyNameKey(0x08, 0));
            answers.Enqueue(new ModifyNameKey(0, 0x4B));
            answers.Enqueue(new ModifyNameKey(0x0D, 0)); // the hit points
            answers.Enqueue(ModifyKey.Up);
            answers.Enqueue(new ModifyNameKey(0x1B, 0)); // Escape: the old name back
            answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 2)); // Modify again
            answers.Enqueue(0);
            answers.Enqueue(ModifyKey.Up);
            answers.Enqueue(ModifyKey.Up);
            answers.Enqueue(new ModifyNameKey((byte)'x', 0));
            answers.Enqueue(new ModifyNameEdit());
            answers.Enqueue("Zed");
            answers.Enqueue(ModifyKey.Keep);
            answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 8)); // Exit
            answers.Enqueue(0); // Quit to DOS: yes
            answers.Enqueue(0); // Game NOT saved: quit anyway
            flow.Run();

            var pages = asked.OfType<ModifyRequest>().ToList();
            // the name field's cursor before each key: 1, Shift-S to 14 (the trailing space), x 15, y 15, Backspace 14,
            // Left 14; Return to the hit points, Up back to the name (the cursor kept)
            Assert.Equal([null, null, 1, 14, 15, 15, 14, 14, null, 14], pages.Take(10).Select(p => p.NameCursor));
            Assert.Equal("Guy de Valoisy", nameAtEscape);
            Assert.Equal(-1, pages[2].Field);
            Assert.Single(asked.OfType<TextRequest>());
            var guy = flow.Party.Members[0];
            Assert.Equal("ZED", guy.Name);
            Assert.Equal(1, guy.Record[0x100]); // Keep ran
        }
        finally
        {
            temp.Delete(true);
        }
    }

}
