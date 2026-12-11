using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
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
    /// helper <c>h0:11510</c> (at <c>h0:200f0</c> / <c>h0:20590</c>), whose flagged keys go to the pick <c>h0:24b6a</c>.
    /// Its keys are not read [?]: the Client keeps DOS's Up / Down there, as for HMENU.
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
            Key(r, Keys.Up);
            Wait(party.Members.Count - 1);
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
