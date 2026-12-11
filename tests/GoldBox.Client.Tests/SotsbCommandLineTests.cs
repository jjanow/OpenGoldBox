using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Por;
using GoldBox.Data.Sotsb;
using Microsoft.Xna.Framework.Input;
using Xunit.Abstractions;
using static GoldBox.Client.Tests.CotabCommandLineTests;

namespace GoldBox.Client.Tests;

/// <summary>
/// Secret of the Silver Blades' exploring command line after save A's opening (docs/re/sotsb-party.md §4): the
/// opening's pages, the after-combat summary and the loot (<c>tpov_0072:17b8</c> sets DS:67E7 = 6), its Exit and the
/// No to "go back", the last pages; COMBAT's end <c>tpov_0050:1a60</c> puts DS:67E7 back to 4 ($4BE6 = 1), so the
/// command read <c>tpov_00d6:08c3</c> takes keys. Then the line's keys (decision s156, FRUA's): Up steps, Left / Right
/// turn, Down turns around, Home / End move the lit member; the pad's actions are the same actions.
/// In the <see cref="AmigaViewStatic"/> collection: one test sets <see cref="AmigaView.On"/>.
/// </summary>
[Collection(AmigaViewStatic.Name)]
public class SotsbCommandLineTests(ITestOutputHelper output)
{
    private sealed class NoHost : IScreenHost
    {
        public void Push(IScreen screen) { }
        public void Pop() { }
        public void Quit() { }
        public void SaveBindings() { }
    }

    private static Rig Start(ITestOutputHelper output)
    {
        var dir = Environment.GetEnvironmentVariable("GOLDBOX_SOTSB_DIR")!;
        var content = new SotsbGameDirectory(dir);
        var art = PorViewArt.Load(content);
        var runner = new ScriptRunner();
        PorGame? game = null;
        var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game, TypesText = false };
        var recalc = SotsbProgram.RecalcFor(content);
        var who = new PorPlayer(player, player, player, player, QuickFight: true, ConfigureVm: recalc is null ? null : vm => recalc.Attach(vm));
        runner.Start(() => game = PorGame.FromSotsbSave(content, art, Path.Combine(dir, "SAVGAMA.DAT"), who, 1, g => game = g));
        for (int guard = 0; game is null && runner.Fault is null && guard < 2000; guard++)
            Thread.Sleep(5);
        Assert.Null(runner.Fault);
        var input = new ActionInput(InputBindings.Defaults());
        var screen = new ExploreScreen(game!, player, runner, new NoHost(), highlight: new MenuHighlight());
        var r = new Rig(screen, game!, runner, input, player);
        bool lootLeft = false;
        for (int guard = 0; guard < 3000; guard++)
        {
            var p = runner.Pending;
            if (p is null or DelayRequest)
            {
                if (p is null && !runner.Busy && lootLeft)
                    break;
                Thread.Sleep(2);
                Idle(r);
                continue;
            }
            output.WriteLine($"{p.GetType().Name} {(p is ChoiceRequest c ? string.Join("/", c.Items) : "")} mode {game!.Memory.GameMode}");
            if (p is ChoiceRequest ch && ch.Items.Contains("TAKE") && ch.Items.Contains("EXIT"))
            {
                Press(r, GameAction.Cancel);              // the loot's Exit
                lootLeft = true;
            }
            else if (p is ChoiceRequest yn && yn.Items.Count == 2 && yn.Items[0] == "YES")
            {
                for (int i = 0; screen.MenuHighlight != 1 && i < 2; i++)
                    Press(r, GameAction.MenuRight);
                Press(r, GameAction.Confirm);             // No: don't go back to the treasure
            }
            else
                Press(r, GameAction.Confirm);
        }
        Idle(r);
        return r;
    }

    private static void Key(Rig r, Keys k)
    {
        r.Input.Update(new KeyboardState(k), default, default, TimeSpan.Zero, _ => null);
        r.Screen.Update(r.Input);
        r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
        for (int guard = 0; (r.Runner.Busy || r.Runner.Pending is DelayRequest) && guard < 2000; guard++)
        {
            Thread.Sleep(2);
            Idle(r);
        }
    }

    /// <summary>
    /// PARLEY <c>tpov_0050:2c0e</c> (and ENCMENU <c>:2511</c>) call the menu helper <c>tpov_007d:193e</c>, whose
    /// extended keys go to the member pick <c>tpov_0100:39ae</c>: Up the previous member (the head wraps to the last).
    /// </summary>
    [SotsbHallFlowTests.SotsbDataFact]
    public void Parleys_menu_picks_a_member_with_up()
    {
        var r = Start(output);
        try
        {
            var party = r.Game.Memory.Party!;
            Assert.True(party.Members.Count > 1);
            party.CurrentIndex = 0;
            int? attitude = null;
            r.Runner.Start(() => attitude = r.Player.ChooseParleyAttitude());
            for (int k = 0; k < 400 && r.Runner.Pending is not ChoiceRequest; k++)
                Thread.Sleep(5);
            var menu = Assert.IsType<ChoiceRequest>(r.Runner.Pending);
            Assert.True(menu.PartySelect);
            Assert.True(menu.SotsbMemberKeys);
            Key(r, Keys.Up);
            for (int k = 0; k < 400 && (party.CurrentIndex == 0 || r.Runner.Pending is not ChoiceRequest); k++)
                Thread.Sleep(5);
            Assert.Equal(party.Members.Count - 1, party.CurrentIndex);
            Assert.Null(attitude);
            Press(r, GameAction.Confirm);
            for (int k = 0; k < 400 && attitude is null; k++)
                Thread.Sleep(5);
            Assert.Equal(0, attitude);
        }
        finally
        {
            r.Runner.Dispose();
        }
    }

    /// <summary>
    /// The same under the Amiga art (s161): the Amiga's ENCMENU <c>h0:1fdf8</c> and PARLEY <c>h0:20532</c> call the menu
    /// helper <c>h0:11510</c> (at <c>h0:200f0</c> / <c>h0:20590</c>), whose flagged keys go to the pick <c>h0:24b6a</c>
    /// (read s162): Up / keypad 8 / 7 the previous member, Down / keypad 2 / 1 the next, both wrapping; no key the head
    /// and the digits' row picks no member.
    /// </summary>
    [SotsbHallFlowTests.SotsbDataFact]
    public void Encounter_and_parley_menus_pick_a_member_under_the_amiga_art()
    {
        bool was = AmigaView.On;
        var r = Start(output);
        try
        {
            AmigaView.On = true;
            var party = r.Game.Memory.Party!;
            Assert.True(party.Members.Count > 1);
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
            for (int k = 0; k < 400 && r.Runner.Pending is not ChoiceRequest; k++)
                Thread.Sleep(5);
            var menu = Assert.IsType<ChoiceRequest>(r.Runner.Pending);
            Assert.True(menu.PartySelect);
            Assert.True(menu.SotsbMemberKeys);
            int last = party.Members.Count - 1;
            Key(r, Keys.Up);
            Wait(last);
            Key(r, Keys.Down); // next from the last: the head (no stop at the last)
            Wait(0);
            Key(r, Keys.NumPad7);
            Wait(last);
            Key(r, Keys.NumPad2);
            Wait(0);
            Key(r, Keys.NumPad1);
            Wait(1);
            Key(r, Keys.D7); // DOS: the head (the keypad flag's code); the Amiga: the digits' row picks no member
            Thread.Sleep(50);
            Assert.Equal(1, party.CurrentIndex);
            Key(r, Keys.NumPad8);
            Wait(0);
            Key(r, Keys.Up);
            Wait(last);
            Assert.Null(action);
            Press(r, GameAction.Confirm);
            for (int k = 0; k < 400 && (action is null || r.Runner.Pending is not ChoiceRequest); k++)
                Thread.Sleep(5);
            Assert.Equal(0, action);
            Assert.True(Assert.IsType<ChoiceRequest>(r.Runner.Pending).PartySelect);
            Key(r, Keys.Up);
            Wait(party.Members.Count - 2);
            Assert.Null(attitude);
            Press(r, GameAction.Confirm);
            for (int k = 0; k < 400 && attitude is null; k++)
                Thread.Sleep(5);
            Assert.Equal(0, attitude);
        }
        finally
        {
            AmigaView.On = was;
            r.Runner.Dispose();
        }
    }

    /// <summary>
    /// The Amiga command line h0:2ea50 (s163): keypad 7 / 1 (0x87 / 0x85 at h0:2ed50) pick the previous / next member,
    /// wrapping; the digits' row and keypad 3 / 9 / 5 reach the pick with codes it ignores (h0:2ebcc, h0:2ed50): no
    /// head, unlike DOS's command read (every other extended key the head).
    /// </summary>
    [SotsbHallFlowTests.SotsbDataFact]
    public void The_amiga_command_line_picks_with_keypad_7_and_1_and_never_the_head()
    {
        bool was = AmigaView.On;
        var r = Start(output);
        try
        {
            AmigaView.On = true;
            var party = r.Game.Memory.Party!;
            Assert.True(party.Members.Count > 1);
            int last = party.Members.Count - 1;
            party.CurrentIndex = 1;
            Key(r, Keys.NumPad1);
            Assert.Equal(Math.Min(2, last + 1) % (last + 1), party.CurrentIndex);
            party.CurrentIndex = 1;
            Key(r, Keys.NumPad7);
            Assert.Equal(0, party.CurrentIndex);
            Key(r, Keys.NumPad7);                         // the previous from the head: the last
            Assert.Equal(last, party.CurrentIndex);
            Key(r, Keys.NumPad1);                         // the next from the last: the head
            Assert.Equal(0, party.CurrentIndex);
            party.CurrentIndex = 1;
            foreach (var k in new[] { Keys.D3, Keys.D7, Keys.NumPad3, Keys.NumPad9, Keys.NumPad5 })
            {
                Key(r, k);
                Assert.Equal(1, party.CurrentIndex);
            }
            Assert.Null(r.Runner.Pending);
        }
        finally
        {
            AmigaView.On = was;
            r.Runner.Dispose();
        }
    }

    /// <summary>
    /// The s53 rule (an extended key answers as the letter of its scan code: Delete's 0x53 is S) holds for DOS's SotSB
    /// menus; the Amiga ones (s163: temple h0:3ac58, shop h0:317b8, loot h0:306f0 / 3059e, vault h0:3d8aa) switch on the
    /// menu routine's byte, which for a flagged key is 0x80 + its low bits (h0:29e38), never a letter.
    /// </summary>
    [SotsbHallFlowTests.SotsbDataFact]
    public void Extended_keys_answer_as_letters_on_dos_menus_only()
    {
        bool was = AmigaView.On;
        var r = Start(output);
        try
        {
            var answers = new List<int>();
            void Run()
            {
                r.Runner.Start(() =>
                {
                    while (r.Runner.Ask(new ChoiceRequest(null, ["VIEW", "SHARE", "EXIT"], false, 2)
                           {
                               ExtendedKeys = scan => scan == 0x53 ? 1 : scan == 0x47 ? ChoiceRequest.PreviousMember : null,
                           }) is int a and not 2)
                        answers.Add(a);
                });
                for (int k = 0; k < 400 && r.Runner.Pending is not ChoiceRequest; k++)
                    Thread.Sleep(5);
            }
            AmigaView.On = false;
            Run();
            Key(r, Keys.Delete);
            Assert.Equal([1], answers);
            Key(r, Keys.E);
            Assert.Null(r.Runner.Pending);

            answers.Clear();
            AmigaView.On = true;
            Run();
            Key(r, Keys.Delete);
            Assert.Empty(answers);
            Key(r, Keys.S);                               // the letter itself still answers
            Assert.Equal([1], answers);
            Key(r, Keys.NumPad7);                         // a member answer stays (flagged keys go to the pick)
            Assert.Equal([1, ChoiceRequest.PreviousMember], answers);
            Key(r, Keys.E);
            Assert.Null(r.Runner.Pending);
        }
        finally
        {
            AmigaView.On = was;
            r.Runner.Dispose();
        }
    }

    /// <summary>
    /// Appraise (<c>Trading.Appraise</c>'s menu: 0x47 = G, Gems): DOS's keypad 7 appraises a gem (s53 rule); the Amiga's
    /// Appraise h0:2dae8 (menu h0:2a81a) switches on its byte with 0 / E leave, G a gem, J a jewel, nothing else
    /// (h0:2e0b0), and ignores the flag (no member pick there): a flagged key's byte 0x80 + its low bits is no G (s163).
    /// </summary>
    [SotsbHallFlowTests.SotsbDataFact]
    public void Appraise_takes_keypad_7_as_gems_on_dos_only()
    {
        bool was = AmigaView.On;
        var r = Start(output);
        try
        {
            var answers = new List<int>();
            void Run()
            {
                r.Runner.Start(() =>
                {
                    while (r.Runner.Ask(new ChoiceRequest(null, ["GEMS", "EXIT"], false, 1)
                           {
                               ExtendedKeys = scan => scan == 0x47 ? 0 : null,
                           }) is int a and not 1)
                        answers.Add(a);
                });
                for (int k = 0; k < 400 && r.Runner.Pending is not ChoiceRequest; k++)
                    Thread.Sleep(5);
            }
            AmigaView.On = false;
            Run();
            Key(r, Keys.NumPad7);
            Assert.Equal([0], answers);
            Key(r, Keys.E);
            Assert.Null(r.Runner.Pending);

            answers.Clear();
            AmigaView.On = true;
            Run();
            Key(r, Keys.NumPad7);
            Key(r, Keys.Home);
            Assert.Empty(answers);
            Key(r, Keys.G);                               // the letter itself still answers
            Assert.Equal([0], answers);
            Key(r, Keys.E);
            Assert.Null(r.Runner.Pending);
        }
        finally
        {
            AmigaView.On = was;
            r.Runner.Dispose();
        }
    }

    /// <summary>The camp menu <c>tpov_00e1:30df</c> runs with DS:67E7 = 2 (<c>:30ec</c>), so its save holds mode 2.</summary>
    [SotsbHallFlowTests.SotsbDataFact]
    public void A_camp_save_holds_the_camps_game_mode()
    {
        var r = Start(output);
        string folder = GoldBox.Core.Tests.Support.TestTemp.Track(Path.Combine(GoldBox.Core.Tests.Support.TestImportCache.Root,
            "sotsb-campmode-" + Guid.NewGuid().ToString("N")));
        try
        {
            Directory.CreateDirectory(folder);
            r.Player.SaveFolder = folder;
            Assert.Equal(4, r.Game.Memory.GameMode);
            Assert.Null(r.Player.SaveSotsb('C', r.Game, "camp"));
            Assert.Equal(4, r.Game.Memory.GameMode);
            Assert.Null(r.Player.SaveSotsb('D', r.Game, "menu"));
            byte Mode(string name)
            {
                var doc = GoldBox.Data.Module.Por.PorEngineSave.Read(Directory.GetFiles(folder, name + ".json", SearchOption.AllDirectories).Single());
                return new GoldBox.Data.Module.Sotsb.SotsbSaveGame(GoldBox.Data.Module.Sotsb.SotsbEngineSave.ToSavgam(doc)).Mode;
            }
            Assert.Equal(2, Mode("c"));
            Assert.Equal(4, Mode("d"));
        }
        finally
        {
            r.Runner.Dispose();
        }
    }

    [SotsbHallFlowTests.SotsbDataFact]
    public void After_save_a_s_opening_and_the_loot_the_command_line_takes_keys()
    {
        var r = Start(output);
        try
        {
            var m = r.Game.Memory;
            Assert.Equal(4, m.GameMode);                  // tpov_0050:1a60 with $4BE6 = 1
            Assert.False(r.Game.Loop.ReadsNoKey);
            Assert.Null(r.Runner.Pending);
            var (x, y, f) = (m.Position.X, m.Position.Y, m.Position.Facing);
            output.WriteLine($"at {x},{y} facing {f}");

            Key(r, Keys.Left);                            // turn left
            Assert.Equal((f + 6) % 8, m.Position.Facing);
            Key(r, Keys.Right);
            Assert.Equal(f, m.Position.Facing);
            Key(r, Keys.Down);                            // turn around (FRUA)
            Assert.Equal((f + 4) % 8, m.Position.Facing);
            Key(r, Keys.Down);
            Assert.Equal(f, m.Position.Facing);

            int member = r.Game.Memory.Party!.CurrentIndex;
            Key(r, Keys.End);                             // the next member
            Assert.Equal(member + 1, r.Game.Memory.Party!.CurrentIndex);
            Key(r, Keys.Home);
            Assert.Equal(member, r.Game.Memory.Party!.CurrentIndex);

            Key(r, Keys.Up);                              // a step (save A faces an open square south of 3,3)
            Assert.NotEqual((x, y), (m.Position.X, m.Position.Y));
            Assert.Equal(4, m.GameMode);
        }
        finally
        {
            r.Runner.Dispose();
        }
    }

    /// <summary>
    /// AREA after save A's opening (3,3 S: $4BFB = 0, $4CFD = 255): A shows the area map, Return on the lit AREA hides it
    /// and shows it again (tpov_016b:03c9 answers Return with the lit word's letter; DOSBox-X s157 the same, the map's
    /// pixels equal); the view redraw clears the map unless $4CFD = 255 (tpov_0174's redraw).
    /// </summary>
    [SotsbHallFlowTests.SotsbDataFact]
    public void Area_and_return_on_the_lit_area_show_the_map()
    {
        var r = Start(output);
        try
        {
            var m = r.Game.Memory;
            Assert.Equal(0, m.Read(0x4BFB));
            Assert.Equal(255, m.Read(0x4CFD));
            Key(r, Keys.A);
            Assert.True(r.Game.Loop.ShowAreaMap);
            Key(r, Keys.Enter);                           // AREA is lit: the map off
            Assert.False(r.Game.Loop.ShowAreaMap);
            Key(r, Keys.Enter);
            Assert.True(r.Game.Loop.ShowAreaMap);
            Press(r, GameAction.Confirm);                 // the pad's A: the same
            Idle(r);
            Assert.False(r.Game.Loop.ShowAreaMap);
            Press(r, GameAction.Confirm);
            Idle(r);
            Assert.True(r.Game.Loop.ShowAreaMap);
            r.Game.Loop.Redraw();                         // the view redraw keeps it at $4CFD = 255
            Assert.True(r.Game.Loop.ShowAreaMap);
            m.Write(0x4CFD, 0);
            r.Game.Loop.Redraw();                         // ... and clears it otherwise
            Assert.False(r.Game.Loop.ShowAreaMap);
        }
        finally
        {
            r.Runner.Dispose();
        }
    }

    /// <summary>
    /// The Take lists on the screen's shared cell (DS:8A61, G9 s162). SotSB's menu <c>tpov_016b:03c9</c> opens on the
    /// cell (back to word 1 when it is 0 or past the line, <c>:0426</c>) and moves it for a letter, Left / Right and the
    /// mouse, never for an extended key the caller acts on; the coin list <c>tpov_013c:0da4</c> → <c>tpov_016b:13ee</c>
    /// and the vault's / loot's "Take:" menu (<c>tpov_0072:0dee</c>) take the cell as it is. Shop: T (word 3) lights
    /// Select; Shift-F1 on word 2 (View) Exit, on word 1 (Buy) Select. Vault: T (word 2) opens "Take:" on Items, M the
    /// coin list on Select, its Exit "Take:" again on Items; with money only T opens the coin list on Exit.
    /// </summary>
    [SotsbHallFlowTests.SotsbDataFact]
    public void The_take_lists_light_the_shared_cell()
    {
        var r = Start(output);
        try
        {
            void Keys2(params Keys[] keys)
            {
                r.Input.Update(new KeyboardState(keys), default, default, TimeSpan.Zero, _ => null);
                r.Screen.Update(r.Input);
                r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
                for (int guard = 0; r.Runner.Pending is DelayRequest && guard < 2000; guard++)
                {
                    Thread.Sleep(2);
                    Idle(r);
                }
                Idle(r); // a frame on the new request: the screen opens it on the cell
            }
            string[] Words() => r.Runner.Pending switch
            {
                ChoiceRequest c => [.. c.Items],
                ListRequest l => [.. l.Actions],
                var p => [p?.GetType().Name ?? "none"],
            };
            var c = r.Game.Memory.Party!.Current!;
            var t = r.Player.Trade(null)!;
            Assert.True(t.Sotsb);

            // The shop: Pool (P, word 3 of the short line), then the long line lit on its word 3, Take.
            c.SetWord(CreatureField.Money + 6, 4);
            r.Runner.Start(() => VenueScreens.Shop(t));
            Keys2(Keys.P);
            Assert.Equal(["BUY", "VIEW", "TAKE", "POOL", "SHARE", "APPRAISE", "EXIT"], Words());
            Assert.Equal(2, r.Screen.MenuHighlight);
            Keys2(Keys.T);
            Assert.Equal(["SELECT", "EXIT"], Words());
            Assert.Equal(0, r.Screen.MenuHighlight);              // past the list's two words: Select
            Keys2(Keys.E);                                        // Exit (word 2): the cell on 2
            Assert.Equal(1, r.Screen.MenuHighlight);              // the shop's View
            Keys2(Keys.LeftShift, Keys.F1);                       // Take, the cell left on View
            Assert.Equal(["SELECT", "EXIT"], Words());
            Assert.Equal(1, r.Screen.MenuHighlight);              // Exit lit
            Keys2(Keys.Enter);                                    // Return takes Exit
            Assert.Equal(7, Words().Length);
            Press(r, GameAction.MenuLeft);                        // Buy
            Assert.Equal(0, r.Screen.MenuHighlight);
            Keys2(Keys.LeftShift, Keys.F1);
            Assert.Equal(["SELECT", "EXIT"], Words());
            Assert.Equal(0, r.Screen.MenuHighlight);              // Select lit
            Keys2(Keys.Escape);
            Keys2(Keys.S);                                        // Share: the pool back to the party, the short line
            Keys2(Keys.E);
            for (int guard = 0; r.Runner.Pending is ChoiceRequest q && guard < 5; guard++)
                Keys2(q.Items[0] == "YES" ? Keys.N : Keys.E);     // leave without the money question's Yes
            Assert.False(r.Runner.Busy);

            // The vault with money and an item: T, the "Take:" menu on Items; M, the coin list on Select; E, Items.
            t = r.Player.Trade(null)!;
            t.Pool[3] = 4;
            t.Treasure.Add(new byte[SotsbItems.RecordSize]);
            r.Runner.Start(() => VenueScreens.SotsbVault(t));
            Assert.Equal(["VIEW", "TAKE", "POOL", "EXIT"], Words());
            Keys2(Keys.T);
            Assert.Equal(["MONEY", "ITEMS", "EXIT"], Words());
            Assert.Equal(1, r.Screen.MenuHighlight);              // Items
            Keys2(Keys.M);
            Assert.Equal(["SELECT", "EXIT"], Words());
            Assert.Equal(0, r.Screen.MenuHighlight);              // Select
            Keys2(Keys.E);
            Assert.Equal(["MONEY", "ITEMS", "EXIT"], Words());
            Assert.Equal(1, r.Screen.MenuHighlight);              // Items again
            Keys2(Keys.E);
            Keys2(Keys.E);
            Assert.False(r.Runner.Busy);

            // The vault with money only: T opens the coin list on Exit (Take's word 2).
            t = r.Player.Trade(null)!;
            t.Pool[3] = 4;
            r.Runner.Start(() => VenueScreens.SotsbVault(t));
            Keys2(Keys.T);
            Assert.Equal(["SELECT", "EXIT"], Words());
            Assert.Equal(1, r.Screen.MenuHighlight);              // Exit
            Keys2(Keys.Enter);
            Keys2(Keys.E);
            Assert.False(r.Runner.Busy);
        }
        finally
        {
            r.Runner.Dispose();
        }
    }

    /// <summary>
    /// The demo through the screen: once script 3's entry has run (no command loop with DS:67E9 set, tpov_0050:3db9) the
    /// explore screen leaves for START's next screen (<see cref="ExploreScreen.CotabMenu"/>: the title, Program.SotsbMenuAfter).
    /// </summary>
    [SotsbHallFlowTests.SotsbDataFact]
    public void After_the_demo_the_screen_goes_back_to_start()
    {
        var dir = Environment.GetEnvironmentVariable("GOLDBOX_SOTSB_DIR")!;
        var content = new SotsbGameDirectory(dir);
        var art = PorViewArt.Load(content);
        using var runner = new ScriptRunner();
        PorGame? game = null;
        var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game, TypesText = false };
        var who = new PorPlayer(player, player, player, player, QuickFight: true);
        game = PorGame.SotsbNewGame(content, art, new GoldBox.Core.Ecl.EclParty(), who, 1, demo: true);
        runner.Start(() => game.RunSotsbBegin());
        for (int asked = 0; runner.Busy && asked < 20000; asked++)
        {
            if (runner.Pending is null)
            {
                Thread.Sleep(1);
                continue;
            }
            runner.Answer(null);
        }
        Assert.Null(runner.Fault);
        bool asked2 = false;
        var screen = new ExploreScreen(game, player, runner, new NoHost(), highlight: new MenuHighlight())
        {
            CotabMenu = () => { asked2 = true; return null; },
        };
        var r = new Rig(screen, game, runner, new ActionInput(InputBindings.Defaults()), player);
        Idle(r);
        Assert.True(asked2);
    }
}
