using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Por;
using Microsoft.Xna.Framework.Input;
using Xunit;
using static GoldBox.Client.Tests.CotabCommandLineTests;

namespace GoldBox.Client.Tests;

/// <summary>
/// A save made in the camp that script 35's vector 4 holds (the cell of Zhentil Keep's court, <c>PROGRAM 9</c> at
/// $812D): the fixture <c>tests/fixtures-private/cotab/court-save</c> is the program's own save from that camp
/// (DOSBox-X s127; made and checked as <c>docs/re/cotab-program-tables.md</c> "A real save from 35's camp" says).
/// Loaded, the script's vector 4 runs as the game's init with $4C0E = 255: the trial, the arena fight, the loot menu,
/// the walk out and NEWECL 32, a script switch inside the loaded game's entry; the end matches DOSBox-X s129.
/// </summary>
public class CotabCourtSaveTests
{
    private sealed class NoHost : IScreenHost
    {
        public void Push(IScreen screen) { }
        public void Pop() { }
        public void Quit() { }
        public void SaveBindings() { }
    }

    private static string? Fixture(bool strong)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cotab", "court-save", strong ? "strong" : "", "SAVGAMD.DAT");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    [CotabStartMenuFlowTests.CotabFixtureFact("cotab", "court-save", "strong")]
    public void The_trial_of_a_game_saved_in_the_courts_cell_runs_from_the_load_to_the_street()
    {
        var save = Fixture(strong: true)!;
        var dir = Environment.GetEnvironmentVariable("GOLDBOX_COTAB_DIR")!;
        var content = new CotabGameDirectory(dir);
        var art = PorViewArt.Load(content);
        var runner = new ScriptRunner { Clock = new RunClock { Rate = 40 } }; // about 150 s of delays
        PorGame? game = null;
        var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game, TypesText = false };
        var who = new PorPlayer(player, player, player, player, QuickFight: true,
            ConfigureVm: vm => GoldBox.Characters.CotabVmHooks.Attach(vm, GoldBox.Characters.CotabProgram.Open(dir)));
        try
        {
            runner.Start(() => game = PorGame.FromCotabSave(content, art, save, who, 1, g => game = g));
            for (int guard = 0; game is null && runner.Fault is null && guard < 2000; guard++)
                Thread.Sleep(5);
            Assert.Null(runner.Fault);
            var input = new ActionInput(InputBindings.Defaults());
            var screen = new ExploreScreen(game!, player, runner, new NoHost(), highlight: new MenuHighlight());
            var r = new Rig(screen, game!, runner, input, player);
            Assert.Equal(35, game!.Vm.CurrentScript);
            Assert.Equal(255, game.Memory.Read(0x4C0E)); // the cell's rest is behind: the trial starts
            var seen = new List<string>();
            // Return at every page and menu (the plea's first word is NOT GUILTY: the arena), the fight on Quick.
            var clock = System.Diagnostics.Stopwatch.StartNew();
            int updates = 0;
            var frame = new IndexedFrame(320, 200);
            bool lootLeft = false;
            int questions = 0, lootMenus = 0;
            while ((runner.Pending is not null || runner.Busy) && clock.Elapsed < TimeSpan.FromMinutes(8))
            {
                updates++;
                if (runner.Pending is null)
                {
                    Thread.Sleep(1);
                    Idle(r);
                }
                else if (runner.Pending is DelayRequest)
                {
                    screen.Draw(frame, input); // a line of the fight stays until it has had a frame
                    Idle(r);
                }
                else
                {
                    if (runner.Pending is ChoiceRequest c && c.Items.Count > 0 && (seen.Count == 0 || seen[^1] != c.Items[0]))
                        seen.Add(c.Items[0]);
                    // The loot menu after the fight: Exit (DOSBox-X s129: VIEW POOL EXIT, then the magistrate). With
                    // treasure left (the monsters are RANDOM #4's pick) Exit asks whether to go back for it: NO.
                    var ch = runner.Pending as ChoiceRequest;
                    if (ch is { Items: [ "VIEW", .., "EXIT" ] })
                    {
                        Press(r, GameAction.Cancel);
                        lootLeft = true;
                        lootMenus++;
                    }
                    else if (lootLeft && ch is { Items: [ "YES", "NO" ] })
                    {
                        // DOSBox-X s130 (ogres planted at 1 hit point, loot left): YES goes back to the loot menu; the second
                        // time NO goes on to the magistrate. The shell's question (merge step 7) opens on NO.
                        if (++questions == 1)
                            Press(r, GameAction.MenuLeft);
                        Press(r, GameAction.Confirm);
                        lootLeft = questions == 1;
                    }
                    else
                        Press(r, GameAction.Confirm);
                }
            }
            Assert.Null(runner.Fault);
            Assert.True(seen.Count > 0 && seen[0] == "NOT GUILTY", string.Join(" | ", seen));
            Assert.True(game.Vm.CurrentScript == 32, $"script {game.Vm.CurrentScript} mode {game.Memory.GameMode} updates {updates} in {clock.Elapsed.TotalSeconds:0} s pending {runner.Pending?.GetType().Name} busy {runner.Busy} pos {game.Memory.Position.X},{game.Memory.Position.Y} fight {game.Encounter.State.Monsters.Count} seen {string.Join(" | ", seen)}");
            Assert.True(questions == 2 && lootMenus == 2, $"loot menus {lootMenus}, questions {questions}");
            Assert.Equal(4, game.Memory.GameMode);
            // DOSBox-X s129 (the same save, AC boosted to survive): script 32 at 10,2 facing south, modes 4 / 4, DS:8B88 = 0.
            Assert.Equal((10, 2, 4), ((int)game.Memory.Position.X, (int)game.Memory.Position.Y, (int)game.Memory.Position.Facing));
            Assert.False(game.Memory.EntryLayoutDue);      // DS:8B88: the fight's redraw and script 32's files drew the layout
            Assert.Null(game.Memory.BigPictureShown);
        }
        finally
        {
            runner.Dispose();
        }
    }
}
