using GoldBox.Core.Shell;
using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Por;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client.Tests;

/// <summary>The camp through the explore screen and the action layer, on save A (skipped without GOLDBOX_POR_DIR).
/// In the <see cref="AmigaViewStatic"/> collection: one test sets <see cref="AmigaView.On"/>.</summary>
[Collection(AmigaViewStatic.Name)]
public class CampPlayTests
{
    private static string? Dir()
    {
        var d = Environment.GetEnvironmentVariable("GOLDBOX_POR_DIR");
        return string.IsNullOrWhiteSpace(d) || !Directory.Exists(d) ? null : d;
    }

    private sealed class NoHost : IScreenHost
    {
        public void Push(IScreen screen) { }
        public void Pop() { }
        public void Quit() { }
        public void SaveBindings() { }
    }

    private sealed record Rig(ExploreScreen Screen, PorGame Game, ScriptRunner Runner, ActionInput Input, ClientPlayer Player)
    {
        /// <summary>The screen's shared cells (DS:6B2B, the list top DS:6B29), when the rig passed them.</summary>
        public MenuHighlight? Highlight { get; init; }
    }

    private static Rig Start(string? save = null, string? saveDir = null)
    {
        var dir = new PorGameDirectory(Dir()!);
        var art = PorViewArt.Load(dir);
        var runner = new ScriptRunner();
        PorGame? game = null;
        var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(dir), Game = () => game, TypesText = false };
        game = PorGame.FromSave(dir, art, save ?? dir.Find("SAVGAMA.DAT")!, new PorPlayer(player, player, player, player), 7);
        player.SaveFolder = saveDir;
        var input = new ActionInput(InputBindings.Defaults());
        var highlight = new MenuHighlight { Index = ExploreScreen.LoadMenuIndex(game.Content.SaveFolder, 'A') };
        return new Rig(new ExploreScreen(game, player, runner, new NoHost(), highlight: highlight), game, runner, input, player)
        {
            Highlight = highlight,
        };
    }

    private static void Press(Rig r, GameAction a)
    {
        r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
        r.Input.Inject(a);
        r.Screen.Update(r.Input);
    }

    private static void Key(Rig r, Keys k)
    {
        r.Input.Update(new KeyboardState(k), default, default, TimeSpan.Zero, _ => null);
        r.Screen.Update(r.Input);
        r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
    }

    /// <summary>Frames with no input until the rest's polls are answered and something else waits.</summary>
    private static void Idle(Rig r)
    {
        for (int guard = 0; r.Runner.Pending is DelayRequest && guard < 2000; guard++)
        {
            Thread.Sleep(5);
            r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
            r.Screen.Update(r.Input);
        }
    }

    /// <summary>
    /// The s53 venue keys through the screen (<c>ExploreScreen.MenuExtendedAnswer</c>): a keypad digit gives its
    /// cursor-pad code (keypad 9 = PgUp = I in Take:), Right keeps moving the lit word, Home stays the member key on a
    /// menu that picks members and gives 0x47 (G, Gems) on Appraise's, which does not.
    /// </summary>
    /// <summary>
    /// SotSB's member keys through the screen (<see cref="ChoiceRequest.SotsbMembers"/>, tpov_0100:39ae): Up / Down and
    /// keypad 8 / 2 give the previous / next member; keypad 7 / 1 (PoR's Home / End codes) and a free extended key (F6)
    /// give the head; the Client's Home / End still step.
    /// </summary>
    [PorFact]
    public void Sotsb_member_keys_reach_the_menu()
    {
        var r = Start();
        var answers = new List<int>();
        r.Runner.Start(() =>
        {
            while (r.Runner.Ask(new ChoiceRequest(null, ["VIEW", "POOL", "EXIT"], false, 2)
                   {
                       PartySelect = true,
                       ExtendedKeysPickFirst = true,
                   }.SotsbMembers(true)) is int a and not 2)
                answers.Add(a);
        });
        Key(r, Keys.Up);
        Key(r, Keys.Down);
        Key(r, Keys.NumPad8);
        Key(r, Keys.NumPad2);
        Key(r, Keys.NumPad7);
        Key(r, Keys.NumPad1);
        Key(r, Keys.F6);
        Key(r, Keys.Home);
        Key(r, Keys.End);
        Assert.Equal([ChoiceRequest.PreviousMember, ChoiceRequest.NextMember, ChoiceRequest.PreviousMember,
            ChoiceRequest.NextMember, ChoiceRequest.FirstMember, ChoiceRequest.FirstMember, ChoiceRequest.FirstMember,
            ChoiceRequest.PreviousMember, ChoiceRequest.NextMember], answers);
        Key(r, Keys.E);
        Assert.Null(r.Runner.Pending);
    }

    [PorFact]
    public void Venue_extended_keys_reach_the_menu()
    {
        var r = Start();
        var answers = new List<int>();
        void Run(bool partySelect)
        {
            r.Runner.Start(() =>
            {
                while (r.Runner.Ask(new ChoiceRequest(null, ["MONEY", "ITEMS", "EXIT"], false, 2)
                       {
                           PartySelect = partySelect,
                           ExtendedKeys = scan => scan is 0x49 or 0x47 or 0x4D ? scan : null,
                       }) is int a and not 2)
                    answers.Add(a);
            });
        }

        Run(partySelect: true);
        Key(r, Keys.NumPad9);
        Key(r, Keys.Right);                                // the Client's lit word, not M
        Key(r, Keys.Home);                                 // the member key
        Assert.Equal([0x49, ChoiceRequest.PreviousMember], answers);
        Key(r, Keys.E);
        Assert.Null(r.Runner.Pending);

        answers.Clear();
        Run(partySelect: false);
        Key(r, Keys.Home);
        Assert.Equal([0x47], answers);
        Key(r, Keys.E);
        Assert.Null(r.Runner.Pending);
    }

    [PorFact]
    public void Rest_with_actions_then_save_with_keys_and_load_it_again()
    {
        var tmp = Directory.CreateTempSubdirectory("goldbox-camp-");
        try
        {
            var r = Start(saveDir: tmp.FullName);
            long t0 = GameClock.TotalMinutes(r.Game.Memory);
            Press(r, GameAction.Encamp);
            Key(r, Keys.R);                                        // Rest (the prep time is 0)
            var rest = Assert.IsType<ChoiceRequest>(r.Runner.Pending);
            Assert.Equal(7, rest.Items.Count);
            Press(r, GameAction.MenuUp);                           // Inc: 5 minutes (minutes highlighted first)
            Press(r, GameAction.MenuUp);
            Key(r, Keys.R);                                        // REST (the menu opened on the camp's Rest place, 4th)
            Idle(r);
            Assert.Equal(t0 + 10, GameClock.TotalMinutes(r.Game.Memory));
            Assert.IsType<ChoiceRequest>(r.Runner.Pending);        // back at the camp menu
            Assert.Same(r.Game.Camp, r.Player.CampState);          // the session's program variables are the game's
            r.Game.Memory.GameSpeed = 5;                           // DS:49E2: the save copies it into $49FC
            Key(r, Keys.S);                                        // Save
            Key(r, Keys.C);                                        // slot C
            Key(r, Keys.N);                                        // Quit to DOS? No
            Press(r, GameAction.Cancel);                           // leave the camp
            Assert.Null(r.Runner.Pending);
            var file = Path.Combine(tmp.FullName, "c.json");          // an engine save (docs/module-format.md section 15)
            Assert.True(File.Exists(file));
            var names = r.Game.Memory.Party!.Members.Select(m => m.Name).ToList();
            r.Runner.Dispose();

            var back = Start(file, tmp.FullName);
            Assert.Equal(names, back.Game.Memory.Party!.Members.Select(m => m.Name));
            Assert.Equal(t0 + 10, GameClock.TotalMinutes(back.Game.Memory));
            var doc = System.Text.Json.JsonSerializer.Deserialize<GoldBox.Data.Module.EngineSaveDocument>(File.ReadAllText(file), GoldBox.Data.Module.ModuleSchemas.Strict)!;
            Assert.Equal(["c.json"], Directory.EnumerateFiles(tmp.FullName).Select(Path.GetFileName));
            Assert.Equal(names.Count, doc.Party!.Count);
            var written = GoldBox.Data.Module.Por.PorEngineSave.ToSaveGame(doc);
            Assert.Equal("C", doc.Por!.Slot);
            Assert.Equal(2, written.InterfaceState);
            Assert.Equal(r.Game.Memory.ViewMode, written.LocationType);   // DS:49FA
            Assert.Equal(5, back.Game.Memory.GameSpeed);
            back.Runner.Dispose();
        }
        finally
        {
            tmp.Delete(recursive: true);
        }
    }

    /// <summary>
    /// A camp Save sets $4AFF, so the quit question after it (yes/no 0x2D9A0, the menu routine) runs the camp picture's
    /// frames on every pass; it clears the cell, and the camp menu after it holds them for their delays again
    /// (DOSBox-X s43: the picture changed on every capture under the quit question, 0.22 s holds after No).
    /// </summary>
    [PorFact]
    public void The_quit_question_after_a_camp_save_runs_the_camp_picture_every_pass()
    {
        var tmp = Directory.CreateTempSubdirectory("goldbox-camp-");
        try
        {
            var r = Start(saveDir: tmp.FullName);
            r.Runner.Answered = r.Player.MenuEnded; // as Program.cs
            r.Runner.Asking = r.Player.MenuAsked;
            r.Game.Memory.MenuAnimates = false;
            Press(r, GameAction.Encamp);
            var camp = Assert.IsType<ChoiceRequest>(r.Runner.Pending);
            Assert.True(camp.Animates);
            Assert.False(camp.EveryPass);
            Key(r, Keys.S);
            Key(r, Keys.C);
            var quit = Assert.IsType<ChoiceRequest>(r.Runner.Pending);
            Assert.Equal(["YES", "NO"], quit.Items);
            Assert.True(quit.EveryPass);                           // the save wrote $4AFF
            Assert.True(quit.Animates);
            Key(r, Keys.N);
            var back = Assert.IsType<ChoiceRequest>(r.Runner.Pending);
            Assert.True(back.Animates);
            Assert.False(back.EveryPass);                          // the yes/no cleared it
            Assert.False(r.Game.Memory.MenuAnimates);
            r.Runner.Dispose();
        }
        finally
        {
            tmp.Delete(recursive: true);
        }
    }

    [PorFact]
    public void The_camp_uses_the_games_state_and_the_level_seams()
    {
        var r = Start();
        Assert.Same(r.Game.Camp, r.Player.CampState);
        var effects = r.Player.CampEffects(r.Game.Memory.Party!);
        Assert.NotNull(effects.LevelStats);                        // FightKit.WireLevels with the program's tables
        Assert.NotNull(effects.RaceLevelLimit);
        Assert.NotNull(effects.ExperienceTable);
        Assert.NotSame(r.Game.OutsideEffects, effects);            // its own engine: the camp's spells hook into it
        r.Runner.Dispose();
    }

    /// <summary>One left click at cell (col, row) through the same path as the window (MapClick, Inject, Update).</summary>
    private static void Click(Rig r, int col, int row)
    {
        var down = new MouseState(col * 8 + 3, row * 8 + 3, 0, ButtonState.Pressed, ButtonState.Released, ButtonState.Released,
            ButtonState.Released, ButtonState.Released);
        r.Input.Update(default, default, down, TimeSpan.Zero, p => p);
        foreach (var c in r.Input.Clicks.ToList())
            if (r.Screen.MapClick(c) is { } a)
                r.Input.Inject(a);
        r.Screen.Update(r.Input);
        r.Input.Update(default, default, default, TimeSpan.Zero, p => p);
    }

    [Fact]
    public void A_menu_line_keeps_the_programs_spacing()
    {
        // The menu routine draws its line as it is (D s33: the rest-time menu); one space everywhere gives no columns.
        Assert.Equal([0, 7, 12, 18, 25, 29, 35], CampScreens.MenuColumns("Rest   daYs Hours Mins   Inc Dec   Exit"));
        Assert.Null(CampScreens.MenuColumns("Save View Magic Rest Alter Exit"));
        Assert.Null(CampScreens.MenuColumns("Save Game View")); // a word with no capital joins the item before it
    }

    [PorFact]
    public void Resting_holds_the_position_line_and_the_minutes_stay_lit()
    {
        // D s33: the rest loop never draws the position line (the camp's Rest draws it after, 0x1804A); the rest-time
        // line keeps the field the menu left lit until the 5th tick shows it again.
        var r = Start();
        Press(r, GameAction.Encamp);
        Key(r, Keys.R);                                        // Rest: the rest-time menu
        Key(r, Keys.M);                                        // Mins
        Key(r, Keys.I);                                        // Inc: 5 minutes
        Assert.Equal((byte)15, r.Player.Text.Cell(17, 18).Colour);
        Key(r, Keys.R);                                        // Rest
        Assert.True(r.Player.PositionLineHeld || r.Runner.Pending is ChoiceRequest);
        Idle(r);
        Assert.False(r.Player.PositionLineHeld);               // released after the rest
        r.Runner.Dispose();
    }

    private static void Frame(Rig r)
    {
        r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
        r.Screen.Update(r.Input);
    }

    /// <summary>The colour of a text cell's lit pixels (the most common non-black one), 0 when the cell is empty.</summary>
    private static byte CellColour(IndexedFrame f, int col, int row)
    {
        var n = new int[16];
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
                n[f[col * 8 + x, row * 8 + y]]++;
        n[0] = 0;
        return (byte)Array.IndexOf(n, n.Max());
    }

    [PorFact]
    public void Rest_time_menu_left_right_move_the_field_and_an_entry_starts_at_its_capital()
    {
        // 0x244ED (D s38), the shell's menu since s196 (ShellRest): Left / Right move the time field on row 17 and leave
        // row 24's lit word; an entry's capital picks it (Y: days).
        var r = Start();
        long t0 = GameClock.TotalMinutes(r.Game.Memory);
        Press(r, GameAction.Encamp);
        Key(r, Keys.R);
        var f = new IndexedFrame(320, 200);
        r.Screen.Draw(f, r.Input);
        var menu = Row(f, 24);
        Press(r, GameAction.MenuRight);                        // minutes → days
        Assert.Equal((byte)15, r.Player.Text.Cell(17, 12).Colour);
        Assert.Equal((byte)10, r.Player.Text.Cell(17, 18).Colour);
        var g = new IndexedFrame(320, 200);
        r.Screen.Draw(g, r.Input);
        Assert.Equal(menu, Row(g, 24));                        // row 24 unchanged
        Press(r, GameAction.MenuLeft);                         // days → past days back to minutes
        Assert.Equal((byte)15, r.Player.Text.Cell(17, 18).Colour);
        Key(r, Keys.Y);                                        // daYs: the days field lit (the shell's line, s196)
        Frame(r);
        Assert.Equal((byte)15, r.Player.Text.Cell(17, 12).Colour);
        Assert.Equal((byte)10, r.Player.Text.Cell(17, 18).Colour);
        Key(r, Keys.M);
        Press(r, GameAction.MenuUp);                           // 5 minutes
        Press(r, GameAction.Confirm);                          // Enter = Rest
        Idle(r);
        Assert.Equal(t0 + 5, GameClock.TotalMinutes(r.Game.Memory));
        r.Runner.Dispose();
    }

    [Fact]
    public void Rest_lit_also_lights_the_D_of_days()
    {
        // D s38: with Rest lit the menu routine lights "Rest   d" (its entry runs to two cells before the Y).
        var font = new TextFont(Enumerable.Repeat((byte)0xFF, 177 * 8).ToArray());
        var line = "Rest   daYs Hours Mins   Inc Dec   Exit";
        var (items, keys) = CampScreens.ParseMenu(line);
        var f = new IndexedFrame(320, 200);
        ExploreScreen.DrawLine(f, font, items, 0, 0, i => keys[i], CampScreens.MenuColumns(line));
        Assert.Equal([15, 15, 15, 15, 15, 10, 15, 10, 15, 10], new[] { 0, 1, 2, 3, 7, 8, 9, 10, 12, 13 }.Select(c => CellColour(f, c, 24)));
    }

    [Fact]
    public void The_icon_editors_line_lights_from_its_digit_hotkeys()
    {
        // D s39: "Parts color-1 color-2 Size Exit" (hotkeys P 1 2 S E, 0x2C99A): Parts lit runs to two cells before the
        // 1, so COLOR of color-1 is white too; color-1 lit runs from its 1 to the C of Size − 2 (the next COLOR white).
        var font = new TextFont(Enumerable.Repeat((byte)0xFF, 177 * 8).ToArray());
        var (items, keys) = CampScreens.ParseMenu("Parts color-1 color-2 Size Exit");
        Assert.Equal("P12SE", keys);
        var f = new IndexedFrame(320, 200);
        ExploreScreen.DrawLine(f, font, items, 0, 0, i => keys[i]);
        Assert.Equal("fffff.fffffaf.aaaaaaf.faaa.faaa", Row(f));
        f = new IndexedFrame(320, 200);
        ExploreScreen.DrawLine(f, font, items, 1, 0, i => keys[i]);
        Assert.Equal("faaaa.aaaaaaf.fffffaf.faaa.faaa", Row(f));

        static string Row(IndexedFrame f) =>
            string.Concat(Enumerable.Range(0, 31).Select(c => CellColour(f, c, 24) is var k && k == 0 ? "." : k.ToString("x")));
    }

    [Fact]
    public void Every_dos_menu_line_cuts_a_word_at_the_screens_edge()
    {
        // DOSBox-X s165: Curse's WHO with a 36-character prompt (ECL4 block 33) then Select shows "SEL" in columns
        // 37-39. PoR's (0x2CAA9 → root:726f) and SotSB's (tpov_016b:01d0 → root:55e7) draw the line character by
        // character and skip a column past 39 (read s169): the same cut. Unlit, PoR's hotkey white, the rest green.
        var font = new TextFont(Enumerable.Repeat((byte)0xFF, 177 * 8).ToArray());
        bool was = Chrome.InverseLit;
        try
        {
            foreach (bool curse in new[] { true, false })
            {
                Chrome.InverseLit = curse;
                var f = new IndexedFrame(320, 200);
                ExploreScreen.DrawLine(f, font, ["SELECT"], -1, 37, _ => 'S');
                Assert.Equal([15, 10, 10], new[] { 37, 38, 39 }.Select(c => CellColour(f, c, 24)));
            }
            // A hotkey past the edge is not drawn (the word's start stays green); nothing past column 39.
            Chrome.InverseLit = false;
            var g = new IndexedFrame(320, 200);
            ExploreScreen.DrawLine(g, font, ["reaSELECT"], -1, 37, _ => 'S');
            Assert.Equal([10, 10, 10], new[] { 37, 38, 39 }.Select(c => CellColour(g, c, 24)));
        }
        finally
        {
            Chrome.InverseLit = was;
        }
    }

    [Fact]
    public void Amiga_menu_lines_cut_a_word_at_the_edge()
    {
        // All three Amiga programs skip a character at column 40 on: PoR's hunk 25 +0xA4E (read s171, its menu routine
        // hunk 19 +0x4DD6 draws each word's characters through it), Curse's h0:3ec64 and SotSB's h0:43568 (read s170).
        var font = new TextFont(Enumerable.Repeat((byte)0xFF, 177 * 8).ToArray());
        bool on = AmigaView.On;
        static int Lit(IndexedFrame f, int col)
        {
            int n = 0;
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                    n += f[col * 8 + x, 24 * 8 + y] != 0 ? 1 : 0;
            return n;
        }
        try
        {
            AmigaView.On = true;
            var f = new IndexedFrame(320, 200);
            ExploreScreen.DrawLine(f, font, ["SELECT", "EXIT"], -1, 37, _ => 'S');
            Assert.All(new[] { 37, 38, 39 }, c => Assert.True(Lit(f, c) > 0));
        }
        finally
        {
            AmigaView.On = on;
        }
    }

    [PorFact]
    public void A_held_name_stays_through_steps_and_turns_until_the_camp_draws_the_list()
    {
        // D s39 (revive then Exit, Left, Up, Right, Up, A, A, Encamp): the light red name stays through the steps, the
        // turns and the area map (nothing there calls 00BA:0767; here turns and the map, as a step in save A runs its
        // script); the camp's entry (START 0x27D9 case 2) draws it cyan.
        var r = Start();
        var party = r.Game.Memory.Party!;
        var who = party.Members[^1];
        var f = new IndexedFrame(320, 200);
        r.Screen.Draw(f, r.Input);                                 // the area's first list
        r.Player.HoldRosterName(who);
        foreach (var a in new[] { GameAction.TurnLeft, GameAction.TurnAround, GameAction.AreaMap, GameAction.AreaMap, GameAction.TurnRight })
        {
            Press(r, a);
            Idle(r);
            r.Screen.Draw(f, r.Input);
        }
        Assert.True(r.Player.RosterNameHeld(who));
        // LOADCHAR changes the current member without a redraw: the list keeps the player's pick, the name stays.
        int pick = party.CurrentIndex;
        party.Selected = party.Current;
        party.ChangedByScript = true;
        party.CurrentIndex = (pick + 1) % party.Members.Count;
        r.Screen.Draw(f, r.Input);
        Assert.True(r.Player.RosterNameHeld(who));
        party.CurrentIndex = pick;
        party.ChangedByScript = false;
        Press(r, GameAction.Encamp);
        Assert.False(r.Player.RosterNameHeld(who));
        Press(r, GameAction.Cancel);                               // leave the camp
        // A script switch draws the list again (0x402B).
        r.Player.HoldRosterName(who);
        r.Screen.Draw(f, r.Input);
        Assert.True(r.Player.RosterNameHeld(who));
        r.Game.Vm.SetCurrentScript(r.Game.Vm.CurrentScript + 1, r.Game.Vm.CurrentDisk);
        r.Screen.Draw(f, r.Input);
        Assert.False(r.Player.RosterNameHeld(who));
        r.Runner.Dispose();
    }

    [PorFact]
    public void Camp_by_mouse_rest_stop_and_place_order()
    {
        var r = Start();
        var party = r.Game.Memory.Party!;
        long t0 = GameClock.TotalMinutes(r.Game.Memory);
        Click(r, 16, 24);                                          // ENCAMP on the command line (AREA CAST VIEW ENCAMP)
        Assert.True(r.Player.Camping);
        Click(r, Column(Assert.IsType<ChoiceRequest>(r.Runner.Pending), "REST"), 24); // REST on the shell's camp line
        Assert.Equal(7, Assert.IsType<ChoiceRequest>(r.Runner.Pending).Items.Count);
        for (int i = 0; i < 6; i++)
            Click(r, 22, 24);                                      // INC ×6: 30 minutes (the shell's line, one space apart: INC at 21–23)
        Click(r, 1, 24);                                           // REST
        Assert.IsType<DelayRequest>(r.Runner.Pending);             // the first key poll, before the first tick (s55)
        Click(r, 10, 20);                                          // a click anywhere: stop resting?
        Click(r, 14, 24);                                          // YES ("STOP RESTING? " then YES)
        Assert.Equal(t0 + 25, GameClock.TotalMinutes(r.Game.Memory)); // stopped at the frame after the first rest-time line (five ticks)

        var first = party.Members[0];
        var campLine = Assert.IsType<ChoiceRequest>(r.Runner.Pending);
        Assert.Null(campLine.MenuPrompt);                          // the shell's camp line: no prompt
        Click(r, Column(campLine, "ALTER"), 24);                   // ALTER
        Assert.Null(Assert.IsType<ChoiceRequest>(r.Runner.Pending).MenuPrompt); // the shell's Alter line: no prompt
        Click(r, 2, 24);                                           // ORDER (the line's first word)
        Assert.Equal("SELECT", Assert.IsType<ChoiceRequest>(r.Runner.Pending).Items[0]);
        Click(r, 14, 24);                                          // SELECT → place ("PARTY ORDER: " SELECT)
        Assert.Equal("PLACE", Assert.IsType<ChoiceRequest>(r.Runner.Pending).Items[0]);
        Click(r, 20, 5);                                         // a name below the current one: down one place
        Assert.Same(first, party.Members[1]);
        Assert.Same(first, party.Current);
        Click(r, 20, 0);                                           // nothing there
        Press(r, GameAction.Cancel);
        Press(r, GameAction.Cancel);
        Press(r, GameAction.Cancel);
        Assert.Null(r.Runner.Pending);
        r.Runner.Dispose();
    }

    /// <summary>A word's first column on a menu line without a prompt (the words one space apart from column 0).</summary>
    private static int Column(ChoiceRequest c, string word)
    {
        int col = 0;
        foreach (var w in c.Items)
        {
            if (w == word)
                return col + 1;
            col += w.Length + 1;
        }
        throw new InvalidOperationException($"{word} not on the line");
    }

    [PorFact]
    public void Load_from_the_camp_saves_then_loads_through_the_screen()
    {
        // The 1992 camp LOAD (DQK; backlog step 18b merge step 6): SAVE A in the camp, then LOAD (no question once saved)
        // on the save list: the running game ends with the load request the screen takes (as the training hall's Load).
        var tmp = Directory.CreateTempSubdirectory("goldbox-camp-");
        try
        {
            var dir = new PorGameDirectory(Dir()!);
            var art = PorViewArt.Load(dir);
            var runner = new ScriptRunner();
            PorGame? game = null;
            var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(dir), Game = () => game, TypesText = false };
            game = PorGame.FromSave(dir, art, dir.Find("SAVGAMA.DAT")!, new PorPlayer(player, player, player, player), 7);
            player.SaveFolder = tmp.FullName;
            player.Saves = new SaveBook(new ClientSettings(), tmp.FullName);
            char? loaded = null;
            var screen = new ExploreScreen(game, player, runner, new NoHost())
            {
                LoadSave = slot =>
                {
                    loaded = slot;
                    return null;
                },
            };
            var r = new Rig(screen, game, runner, new ActionInput(InputBindings.Defaults()), player);
            Press(r, GameAction.Encamp);
            Sync(r);
            var line = Assert.IsType<ChoiceRequest>(runner.Pending);
            Assert.Equal(ShellCamp.Words, line.Items);                 // LOAD on the line: the save book is there
            runner.Answer(0);                                          // SAVE
            Sync(r);
            runner.Answer(0);                                          // slot A (the program's slot menu)
            Sync(r);
            Assert.Equal(["YES", "NO"], Assert.IsType<ChoiceRequest>(runner.Pending).Items);
            runner.Answer(1);                                          // quit? NO
            Sync(r);
            runner.Answer(1);                                          // LOAD: no question, the save was written here
            Sync(r);
            var page = Assert.IsType<ListRequest>(runner.Pending);
            runner.Answer(new ListAnswer(0, page.Lines.Count > 0 ? page.Selected : 0)); // LOAD the first save (A)
            // the game thread ends with the hall's load request; the screen's answer path reports it to LoadSave
            // (ExploreScreen.Report; the training hall's Load runs the same way, HallPlayTests)
            Assert.Equal('A', Assert.IsType<HallLoadException>(runner.Fault).Slot);
            Assert.Null(loaded);
            runner.Dispose();
        }
        finally
        {
            tmp.Delete(recursive: true);
        }
    }

    [PorFact]
    public void The_camp_line_comes_back_with_the_last_command_lit()
    {
        // The shell's camp (backlog step 18b merge step 6): after a command the line comes back
        // with that command lit (REST, ALTER, SAVE); Escape leaves the camp.
        var tmp = Directory.CreateTempSubdirectory("goldbox-camp-");
        try
        {
            var r = Start(saveDir: tmp.FullName);
            Press(r, GameAction.Encamp);
            Sync(r);
            var line = Assert.IsType<ChoiceRequest>(r.Runner.Pending);
            Key(r, Keys.R);
            Sync(r);
            Assert.Equal(7, Assert.IsType<ChoiceRequest>(r.Runner.Pending).Items.Count); // the rest-time line
            Key(r, Keys.E);
            Sync(r);
            Assert.Equal(line.Items.ToList().IndexOf("REST"), r.Screen.Selected);
            Key(r, Keys.A);
            Sync(r);
            Press(r, GameAction.Cancel);
            Sync(r);
            Assert.Equal(line.Items.ToList().IndexOf("ALTER"), r.Screen.Selected);
            Press(r, GameAction.Cancel);                           // Escape leaves the camp
            Assert.Null(r.Runner.Pending);
            r.Runner.Dispose();
        }
        finally
        {
            tmp.Delete(recursive: true);
        }
    }

    [PorFact]
    public void The_camp_picture_animates_while_a_camp_menu_waits()
    {
        // PIC 29 (two frames, delays 2 and 2: 200 ms each); DOSBox-X alternates them about every 0.22 s.
        var r = Start();
        Press(r, GameAction.Encamp);
        Sync(r);
        Assert.Equal(0, r.Screen.PictureFrame);
        var seen = new HashSet<int>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < 700)
        {
            Thread.Sleep(20);
            Sync(r);
            seen.Add(r.Screen.PictureFrame);
        }
        Assert.Equal([0, 1], seen.Order());
        Press(r, GameAction.Cancel);
        r.Runner.Dispose();
    }

    /// <summary>A frame with no input (the screen takes up the request on screen).</summary>
    private static void Sync(Rig r)
    {
        r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
        r.Screen.Update(r.Input);
    }

    [PorFact]
    public void Display_is_the_programs_list_an_empty_entry_then_names_as_labels()
    {
        // P s34 (0x187ED): one full-screen window with the title centred, 0x2D669's window (1, 4)-(38, 22) with colours
        // 11 / 10 / 15 and Exit alone; the list opens with an empty entry, each member's name a label, an empty entry after.
        var r = Start();
        Press(r, GameAction.Encamp);
        Key(r, Keys.M);                                        // Magic
        r.Highlight!.ListTop = MenuHighlight.DosListTop;
        Key(r, Keys.D);                                        // Display
        var page = Assert.IsType<ListRequest>(r.Runner.Pending);
        Key(r, Keys.None);
        Assert.Equal(0, r.Highlight.ListTop);                  // position 0: the list routine's global top to 0 (s45)
        // the shell's DISPLAY (merge step 9): its list page with the rows, the names as headings
        Assert.Equal(" ", page.Rows[0]);                        // CS:0EBE, one space
        Assert.DoesNotContain(0, page.Labels);
        Assert.Contains(1, page.Labels);
        Assert.Equal(r.Game.Memory.Party!.Members[0].Name.ToUpperInvariant(), page.Rows[1]);
        Assert.Equal(" ", page.Rows[^1]);
        Assert.Equal(["EXIT"], page.Actions);
        Assert.False(r.Player.Text.IsEmpty);                   // the camp's opening message is under the page
        Key(r, Keys.Enter);                                    // any key that ends the list leaves
        Assert.IsType<ChoiceRequest>(r.Runner.Pending);        // the Magic menu
        Assert.True(r.Player.Text.IsEmpty);                    // START 0x3379 at Display's end (DOSBox-X s66)
        Assert.False(r.Player.TextBoxFramed);
        r.Runner.Dispose();
    }

    [PorFact]
    public void The_no_spells_message_after_the_last_cast_stands_over_the_stale_list()
    {
        // DOSBox-X s66: once the last memorised spell is cast the list comes back empty and draws nothing (0x239D6), so
        // the no-spells message stands over the page the cast left, its menu line on row 24; then START 0x3379.
        var r = Start();
        var who = r.Game.Memory.Party!.Current!;
        for (int i = 0; i < 21; i++)
            who[0x17 + i] = 0;
        who[0x17] = 1; // one memorised spell (no target question)
        Press(r, GameAction.Encamp);
        Key(r, Keys.M);
        Key(r, Keys.C);
        var list = Assert.IsType<ListRequest>(r.Runner.Pending);
        Key(r, Keys.Enter);
        object? lastUnder = null;
        int delays = 0;
        for (int guard = 0; r.Runner.Pending is not ChoiceRequest && r.Runner.Pending is not null && guard < 4000; guard++)
        {
            if (r.Runner.Pending is DelayRequest)
            {
                lastUnder = r.Player.PageUnder; // one frame at a time: the last delay is the no-spells message's
                delays++;
                Thread.Sleep(5);
                r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
                r.Screen.Update(r.Input);
            }
            else
                Key(r, Keys.Enter);
        }
        Assert.True(delays > 0);
        Assert.True((who[0x17] & 0x80) != 0); // the shell keeps the cast spell pending for the next rest (s196)
        Assert.Same(list, lastUnder);                          // the message's pause: the old list still under it
        Assert.IsType<ChoiceRequest>(r.Runner.Pending);        // the Magic menu
        Assert.Null(r.Player.PageUnder);
        Assert.True(r.Player.Text.IsEmpty);
        r.Runner.Dispose();
    }

    /// <summary>
    /// ENCMENU's and PARLEY's menus under the Amiga art (s161): the Amiga program calls its menu helper there too (PoR
    /// hunk 16 +0x3DBA / +0x4318 -> hunk 4 +0x1910, the same as HMENU's), so the Amiga's member keys pick a member and
    /// the menu runs again: left Alt its '1' (the next member), left Shift its '7' (the previous).
    /// </summary>
    [PorFact]
    public void Encounter_and_parley_menus_take_the_amiga_member_keys()
    {
        bool was = AmigaView.On;
        try
        {
            AmigaView.On = true;
            var r = Start();
            r.Input.AmigaKeys = true;
            var party = r.Game.Memory.Party!;
            party.CurrentIndex = 0;
            int? action = null, attitude = null;
            r.Runner.Start(() =>
            {
                action = r.Player.ChooseEncounterAction(EncounterMenuKind.CombatWaitFleeAdvance, null, 1, EncounterMenuLook.Por);
                attitude = r.Player.ChooseParleyAttitude();
            });
            void Wait(int index)
            {
                for (int k = 0; k < 400 && (party.CurrentIndex != index || r.Runner.Pending is not ChoiceRequest); k++)
                    Thread.Sleep(5);
                Assert.Equal(index, party.CurrentIndex);
            }
            Assert.True(Assert.IsType<ChoiceRequest>(r.Runner.Pending).PartySelect);
            Key(r, Keys.LeftAlt);
            Wait(1);
            Assert.Null(action);
            Press(r, GameAction.Confirm);
            Wait(1);
            Assert.Equal(0, action);
            Assert.True(Assert.IsType<ChoiceRequest>(r.Runner.Pending).PartySelect);
            Key(r, Keys.LeftShift);
            Wait(0);
            Assert.Null(attitude);
            Press(r, GameAction.Confirm);
            for (int k = 0; k < 400 && attitude is null; k++)
                Thread.Sleep(5);
            Assert.Equal(0, attitude);
            r.Runner.Dispose();
        }
        finally
        {
            AmigaView.On = was;
        }
    }

    [PorTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Row_24_under_the_delays_after_a_camp_question_keeps_the_question_on_DOS_and_is_blank_on_the_Amiga(bool amiga)
    {
        // DOSBox-X s67: a combat-only spell's lose-it question answered Yes, then the no-spells message: row 24 keeps the
        // question's line. The Amiga menu routine blanks row 24 on its way out (FS-UAE s44; s68 the temple's cure message
        // after the pay question over a blank row): under the Amiga pages the row is blank under the delays.
        bool was = AmigaView.On;
        try
        {
            AmigaView.On = amiga;
            var r = Start();
            var who = r.Game.Memory.Party!.Current!;
            for (int i = 0; i < 21; i++)
                who[0x17 + i] = 0;
            who[0x17] = 21; // Sleep alone: combat-only, so the cast asks whether to lose it
            Press(r, GameAction.Encamp);
            Key(r, Keys.M);
            Key(r, Keys.C);
            Assert.IsType<ListRequest>(r.Runner.Pending);
            Key(r, Keys.Enter);
            Assert.IsType<ChoiceRequest>(r.Runner.Pending);    // the lose-it question
            var f = new IndexedFrame(320, 200);
            r.Screen.Draw(f, r.Input);
            Assert.Contains(Row(f, 24), p => p != 0);         // the question's line
            Key(r, Keys.Y);
            Assert.IsType<DelayRequest>(r.Runner.Pending);     // the no-spells message's pause
            var g = new IndexedFrame(320, 200);
            r.Screen.Draw(g, r.Input);
            if (amiga)
                Assert.All(Row(g, 24), p => Assert.Equal(0, p));
            else
                Assert.Contains(Row(g, 24), p => p != 0);
            r.Runner.Dispose();
        }
        finally
        {
            AmigaView.On = was;
        }
    }

    [PorFact]
    public void The_command_lines_cast_keeps_the_lose_it_line_under_the_no_spells_message()
    {
        // DOSBox-X s68: the command line's Cast (0x17CD2 with DS:49F3 = 4) of a last combat-only spell answered Yes: the
        // no-spells message stands over the stale list and row 24 keeps the question's line (as the camp's, s66), not the
        // list's menu line.
        var r = Start();
        var party = r.Game.Memory.Party!;
        var mage = party.Members[4];                           // Darkstar, the magic-user of save A
        while (!ReferenceEquals(party.Current, mage))
            Press(r, GameAction.NextMember);
        for (int i = 0; i < 21; i++)
            mage[0x17 + i] = 0;
        mage[0x17] = 21;                                       // Sleep: combat only
        Press(r, GameAction.Cast);
        Assert.IsType<ListRequest>(r.Runner.Pending);
        var f = new IndexedFrame(320, 200);
        r.Screen.Draw(f, r.Input);
        var listLine = Row(f, 24);
        Key(r, Keys.Enter);
        Assert.IsType<ChoiceRequest>(r.Runner.Pending);        // lose it?
        r.Screen.Draw(f, r.Input);
        var question = Row(f, 24);
        Key(r, Keys.Y);
        int seen = 0;
        for (int guard = 0; r.Runner.Pending is DelayRequest && guard < 4000; guard++)
        {
            if (r.Player.PageUnder is not null)
            {
                r.Screen.Draw(f, r.Input);
                var line = Row(f, 24);
                Assert.NotEqual(listLine, line);
                Assert.Equal(question.AsSpan(0, 8 * 8).ToArray(), line.AsSpan(0, 8 * 8).ToArray()); // the prompt's first columns, row 0 of the glyphs
                seen++;
            }
            Thread.Sleep(5);
            r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
            r.Screen.Update(r.Input);
        }
        Assert.True(seen > 0);
        Assert.True((mage[0x17] & 0x80) != 0); // the shell keeps the cast spell pending for the next rest (s196)
        r.Runner.Dispose();
    }

    [PorFact]
    public void Memorize_types_its_slot_lines_first_asks_over_the_page_and_redraws_at_the_end()
    {
        // D s33 (DOSBox-X, camp Memorize): 0x17DD5's message (name row 18, "can memorize:" from row 19, the class lines)
        // over the camp screen with the box's frame drawn again, then the book page with those lines in its text box; the
        // keep question over the pending list (prompt colour 14); START 0x27D9 at the end empties the text window.
        var r = Start();
        var bakshi = r.Game.Memory.Party!.Members[1];
        for (int i = 0; i < 21; i++)
            bakshi[0x17 + i] = 0; // every slot free
        Press(r, GameAction.Encamp);
        Key(r, Keys.M);                                        // Magic
        Press(r, GameAction.NextMember);                       // Bakshi
        Assert.Same(bakshi, r.Game.Memory.Party.Current);
        Key(r, Keys.M);                                        // Memorize
        var book = Assert.IsType<ListRequest>(r.Runner.Pending);
        Assert.True(book.Lines.Count > 1);                    // the slot lines under the list (the shell's notes)
        Assert.Equal('B', r.Player.Text.Cell(18, 1).Char);   // the slot message stays in the text box under the page
        Assert.True(r.Player.TextBoxFramed);
        Key(r, Keys.Enter);                                    // the highlighted spell goes pending
        Assert.IsType<ListRequest>(r.Runner.Pending);          // the book again (the position kept)
        Press(r, GameAction.Cancel);                           // nothing chosen: the pending list
        var pending = Assert.IsType<ListRequest>(r.Runner.Pending);
        Assert.NotSame(book, pending);
        Assert.Single(pending.Lines);                          // the title alone
        Key(r, Keys.Enter);                                    // its Exit
        var question = Assert.IsType<ChoiceRequest>(r.Runner.Pending);
        Assert.Equal((byte)14, question.MenuPromptColour);
        Assert.Same(pending, r.Player.PageUnder);              // asked over the page, no text box
        Assert.False(r.Player.PageUnderBox);
        Key(r, Keys.Y);
        Assert.IsType<ChoiceRequest>(r.Runner.Pending);        // the Magic menu
        Assert.Null(r.Player.PageUnder);
        Assert.True(r.Player.Text.IsEmpty);                    // the redraw
        Assert.False(r.Player.TextBoxFramed);
        r.Runner.Dispose();
    }

    [PorFact]
    public void A_camp_cast_keeps_the_spell_list_under_the_text_box()
    {
        // 0x17D15–0x17D39 (P, s30; DOSBox-X s29): the box's frame is drawn over the spell list and its inside blanked;
        // the list's title stays above it and row 24 keeps the list's menu line while the cast's messages show.
        var tmp = Directory.CreateTempSubdirectory("goldbox-camp-");
        try
        {
            var r = Start(saveDir: tmp.FullName);
            var who = r.Game.Memory.Party!.Current!;
            for (int i = 0; i < 21; i++)
                who[0x17 + i] = 0;
            who[0x17] = 1; // one memorised spell
            Press(r, GameAction.Encamp);
            Key(r, Keys.M);
            Key(r, Keys.C);
            var list = Assert.IsType<ListRequest>(r.Runner.Pending);
            Assert.NotNull(list.Paging);
            var f = new IndexedFrame(320, 200);
            r.Screen.Draw(f, r.Input);
            var title = Row(f, 0);
            var menuLine = Row(f, 24);
            Key(r, Keys.Enter);                                    // the highlighted spell (row 1 after its heading)
            for (int guard = 0; r.Runner.Pending is not DelayRequest && r.Runner.Pending is not null && guard < 10; guard++)
                Key(r, Keys.Enter);                                // a target question, if the spell asks one
            Assert.Same(list, r.Player.PageUnder);
            var g = new IndexedFrame(320, 200);
            r.Screen.Draw(g, r.Input);
            Assert.Equal(title, Row(g, 0));                         // the page's title row is still there
            if (r.Runner.Pending is DelayRequest { BottomLine: null })
                Assert.Equal(menuLine, Row(g, 24));                 // and its menu line on row 24
            Assert.NotEqual(Row(f, 16), Row(g, 16));                // the box's top frame row over the list
            r.Runner.Dispose();
        }
        finally
        {
            tmp.Delete(recursive: true);
        }
    }

    private static byte[] Row(IndexedFrame f, int row)
    {
        var px = new byte[320 * 8];
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 320; x++)
                px[y * 320 + x] = f[x, row * 8 + y];
        return px;
    }

    [PorFact]
    public void Alter_order_by_pad_actions_moves_the_member()
    {
        var r = Start();
        var party = r.Game.Memory.Party!;
        var first = party.Members[0];
        Press(r, GameAction.Encamp);
        Key(r, Keys.A);                                            // Alter
        Assert.Equal(4, r.Screen.MenuHighlight);                   // the Alter menu opens on the camp's Alter place
        Key(r, Keys.O);                                            // ORDER
        Press(r, GameAction.Confirm);                              // SELECT → place mode
        Press(r, GameAction.NextMember);                           // RB / End: one place down
        Assert.Same(first, party.Members[1]);
        Assert.Same(first, party.Current);
        Press(r, GameAction.Cancel);                               // leave order
        Press(r, GameAction.Cancel);                               // leave alter
        Press(r, GameAction.Cancel);                               // leave the camp
        Assert.Null(r.Runner.Pending);
        r.Runner.Dispose();
    }

    private sealed class Stack : IScreenHost
    {
        public List<IScreen> Pushed { get; } = [];
        public int Pops { get; private set; }
        public void Push(IScreen screen) => Pushed.Add(screen);
        public void Pop() => Pops++;
        public void Quit() { }
        public void SaveBindings() { }
    }

    private static void To(IScreen s, ActionInput input, Keys k)
    {
        input.Update(new KeyboardState(k), default, default, TimeSpan.Zero, _ => null);
        s.Update(input);
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
    }

    private static void To(IScreen s, ActionInput input, GameAction a)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        input.Inject(a);
        s.Update(input);
    }

    /// <summary>
    /// Alter Icon (0x1951F) runs the icon editor 0x1D1AC on the current member: the explore screen puts the party menu's
    /// icon page over the camp, which takes keys, the pad and the mouse, and closes when the Alter menu asks again.
    /// </summary>
    [PorFact]
    public void Alter_icon_edits_the_current_members_icon_over_the_camp()
    {
        var dir = new PorGameDirectory(Dir()!);
        var art = PorViewArt.Load(dir);
        var runner = new ScriptRunner();
        PorGame? game = null;
        var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(dir), Game = () => game, TypesText = false };
        game = PorGame.FromSave(dir, art, dir.Find("SAVGAMA.DAT")!, new PorPlayer(player, player, player, player), 7);
        var program = dir.Program()!;
        var folder = Directory.CreateTempSubdirectory("camp-icon-");
        try
        {
            var flow = new PartyMenuFlow(runner.Ask, new PartyMenuTexts(program, player.Resources), program.CreationTables()!,
                PorFight.Kit(dir)!.Items, new PorRoster(folder.FullName), 1);
            player.IconEditor = flow.EditIcon;
            var host = new Stack();
            var input = new ActionInput(InputBindings.Defaults());
            var screen = new ExploreScreen(game, player, runner, host)
            {
                PartyPages = () => new PartyMenuScreen(flow, runner, host, game.Art.Font, player.Resources,
                    new ClientArt(dir, art, new ScreenPalette(), PorArtChoice.Dos), _ => null!) { Program = program, Overlay = true },
            };
            var r = new Rig(screen, game, runner, input, player);
            var who = game.Memory.Party!.Current!;
            byte colours = who[IconEditor.Colours];
            Press(r, GameAction.Encamp);
            Key(r, Keys.A);                                        // Alter
            Key(r, Keys.I);                                        // Icon
            var main = Assert.IsType<IconRequest>(runner.Pending);
            Assert.Same(who, main.Character);
            Assert.Equal("P12SE", main.Hotkeys);                   // the editor's main menu (DS:07E8)
            input.Update(default, default, default, TimeSpan.Zero, _ => null);
            screen.Update(input);                                  // a frame: the icon page goes over the camp
            var page = Assert.IsType<PartyMenuScreen>(Assert.Single(host.Pushed));
            To(page, input, Keys.D1);                              // keys: color-1, Body, Next, Keep
            To(page, input, Keys.B);
            To(page, input, Keys.N);
            Assert.Equal((colours & 0xF0) | ((colours + 1) & 0x0F), who[IconEditor.Colours]);
            To(page, input, Keys.K);
            To(page, input, GameAction.Cancel);                    // the pad's B: Escape, back to the main menu
            Assert.Equal("P12SE", Assert.IsType<IconRequest>(runner.Pending).Hotkeys);
            // The mouse: a click on the main menu's last word (Exit) on the bottom line.
            var words = Assert.IsType<IconRequest>(runner.Pending).Actions;
            int col = words.Take(words.Count - 1).Sum(w => w.Length + 1);
            input.Update(default, default, default, TimeSpan.Zero, _ => null);
            if (page.MapClick(new ScreenClick(col * 8 + 2, 24 * 8 + 4, false)) is { } click)
                input.Inject(click);
            page.Update(input);
            var ok = Assert.IsType<IconRequest>(runner.Pending);   // the IconOk question, opening on No
            Assert.Equal(2, ok.Actions.Count);
            To(page, input, GameAction.MenuLeft);                  // the pad: to Yes, A
            To(page, input, GameAction.Confirm);
            Assert.IsType<ChoiceRequest>(runner.Pending);          // the Alter menu again
            page.Update(input);
            Assert.Equal(1, host.Pops);                            // the page closes over the camp's menu
            Assert.Equal((colours & 0xF0) | ((colours + 1) & 0x0F), who[IconEditor.Colours]);
            Key(r, Keys.E);                                        // Exit Alter
            Press(r, GameAction.Cancel);                           // leave the camp
            Assert.Null(runner.Pending);
        }
        finally
        {
            runner.Dispose();
            folder.Delete(recursive: true);
        }
    }
}
