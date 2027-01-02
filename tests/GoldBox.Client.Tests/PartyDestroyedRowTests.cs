using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Client.Tests.Support;
using GoldBox.Client.Text;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>
/// The party-destroyed window keeps row 24 as the fight left it (read s39: from the defeat at 0x6AA5 through 0x5A47 and
/// 0x672A to the window 0x6B37–0x6BAA nothing writes the row before the key line 0709:0BF5; DOSBox-X s39: the vampire's
/// move line stays under "THE END!" while its text types). Skipped without GOLDBOX_POR_DIR.
/// </summary>
public class PartyDestroyedRowTests
{
    private sealed class Idle : IFightController
    {
        public void Act(Fight fight, EclCharacter creature, bool auto) { }
    }

    private const int Row24 = 24 * 8;

    private static bool RowHas(IndexedFrame f, byte colour) => f.Pixels.Skip(Row24 * f.Width).Take(8 * f.Width).Contains(colour);

    [PorFact]
    public void The_fights_last_move_line_stays_on_row_24_until_the_key_line()
    {
        var dir = TestRig.PorDir()!;
        var content = new PorGameDirectory(dir);
        using var runner = new ScriptRunner();
        PorGame? game = null;
        var player = TestRig.Player(runner, () => game!.Memory, typesText: true);
        // Two lines in the window, so that the second one goes on with the first one's sentence.
        player.Resources = new ClientResources
        {
            Texts = new GameText(new Dictionary<string, string> { ["Msg.MonstersRejoice"] = "THE WALK WAS LONG AND NOW THE PARTY HAS GONE TO REST." }),
        };
        game = PorGame.FromSave(content, PorViewArt.Load(content), content.Find("SAVGAMA.DAT")!,
            new PorPlayer(player, player, player, player), 7);
        game.Memory.TypesText = true;
        game.Memory.GameSpeed = 4;
        var screen = new ExploreScreen(game, player, runner, new TestRig.NoHost());
        var input = new ActionInput(InputBindings.Defaults());
        var frame = new IndexedFrame(320, 200) { Text = new TextLayer() };

        // The fight's last frame: an AI creature's move line on row 24 (green).
        var icon = new byte[64];
        Array.Fill(icon, (byte)0xFF);
        var map = new CombatMap(new CombatTables(new byte[64 * 4], icon, new byte[16], new byte[16], [7, 2, 3, 6],
            new byte[8], new byte[8], new byte[60]));
        player.FightView.Fight = new Fight(new EclMemory(), new EncounterState(),
            new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]), _ => 0, new Idle(), map);
        player.FightView.MovePrompt = "MOVE/ATTACK, MOVE LEFT = 11";
        screen.Draw(frame, input);
        Assert.True(RowHas(frame, Chrome.Green));
        // Its pixels under the area palette: the combat screen's 0/8 swap undone (the background black again).
        var fightRow = frame.Pixels.Skip(Row24 * frame.Width).Take(8 * frame.Width)
            .Select(v => v switch { 0 => (byte)8, 8 => (byte)0, _ => v }).ToArray();
        Assert.Contains((byte)0, fightRow);
        player.FightView.Clear();

        runner.Start(() => player.PartyDestroyed(null!));
        // The text types (a chained delay per character): the window is up, row 24 is the fight's.
        var typing = Assert.IsType<DelayRequest>(runner.Pending);
        Assert.True(typing.Chained);
        screen.Draw(frame, input);
        Assert.NotNull(player.Window);
        Assert.Equal(fightRow, frame.Pixels.Skip(Row24 * frame.Width).Take(8 * frame.Width).ToArray());
        // Its text is still text, which the clear letters show as type.
        Assert.Equal("MOVE/ATTACK,MOVELEFT=11", string.Concat(frame.Text!.Resolve(frame, out _).Where(c => c.Y == Row24).Select(c => c.Char)));

        // While it types, each frame shows the start of the finished text, in the same letters: no half word read as a whole one.
        var layout = new ClearLayout(ClearFont.Instance);
        string Type()
        {
            screen.Draw(frame, input);
            return string.Concat(layout.Place(frame.Text!.Resolve(frame, out _)).Where(g => g.Baseline < Row24)
                .OrderBy(g => g.Baseline).ThenBy(g => g.X).Select(g => g.Char));
        }
        var typed = new List<string>();
        for (int guard = 0; runner.Pending is DelayRequest && guard < 2000; guard++)
        {
            typed.Add(Type());
            Assert.Equal(typed[^1], Type()); // the next frame of the same state
            runner.Answer(null);
        }
        string whole = Type();
        var placed = layout.Place(frame.Text!.Resolve(frame, out _));
        Type();
        Assert.Equal(placed, layout.Place(frame.Text!.Resolve(frame, out _)));
        Assert.EndsWith("Thewalkwaslongandnowthepartyhasgonetorest.", whole);
        Assert.Contains(typed, t => t.Length > "Theend".Length && t.Length < whole.Length);
        Assert.All(typed, t => Assert.StartsWith(t, whole));
        // The key line (START 0x7C85 through 0709:0BF5) replaces the row.
        Assert.IsType<KeyRequest>(runner.Pending);
        screen.Draw(frame, input);
        Assert.False(RowHas(frame, Chrome.Green));
        runner.Answer(null);
        Assert.False(player.KeepsCombatRow24);
    }
    [PorFact]
    public void A_message_cleared_after_the_last_drawn_fight_frame_leaves_row_24_blank()
    {
        // DOSBox-X s68 (save D with the goblins made sure to win): the teammate-dying line at the round's end (START
        // 0x1693: row 24, the pause, the row cleared) is the fight's last; the window then types over a blank row 24.
        // The Client's last combat frame may still show the line (the fight ends before the next draw).
        var dir = TestRig.PorDir()!;
        var content = new PorGameDirectory(dir);
        using var runner = new ScriptRunner();
        PorGame? game = null;
        var player = TestRig.Player(runner, () => game!.Memory, typesText: true);
        game = PorGame.FromSave(content, PorViewArt.Load(content), content.Find("SAVGAMA.DAT")!,
            new PorPlayer(player, player, player, player), 7);
        game.Memory.TypesText = true;
        var screen = new ExploreScreen(game, player, runner, new TestRig.NoHost());
        var input = new ActionInput(InputBindings.Defaults());
        var frame = new IndexedFrame(320, 200);
        var icon = new byte[64];
        Array.Fill(icon, (byte)0xFF);
        var map = new CombatMap(new CombatTables(new byte[64 * 4], icon, new byte[16], new byte[16], [7, 2, 3, 6],
            new byte[8], new byte[8], new byte[60]));
        player.FightView.Fight = new Fight(new EclMemory(), new EncounterState(),
            new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]), _ => 0, new Idle(), map);
        runner.Start(() =>
        {
            player.FightView.PageMessage = "A PARTY MEMBER IS DYING";
            runner.Ask(new DelayRequest(TimeSpan.FromMilliseconds(500)));
            player.FightView.PageMessage = null;                  // its pause ends: cleared, no frame drawn
            player.FightView.Clear();
            player.PartyDestroyed(null!);
        });
        Assert.IsType<DelayRequest>(runner.Pending);
        screen.Draw(frame, input);
        Assert.True(RowHas(frame, Chrome.Green));                 // the last frame drawn shows the line
        runner.Answer(null);
        Assert.IsType<DelayRequest>(runner.Pending);
        screen.Draw(frame, input);
        Assert.NotNull(player.Window);
        Assert.All(frame.Pixels.Skip(Row24 * frame.Width).Take(8 * frame.Width), v => Assert.Equal(0, v));
        for (int guard = 0; runner.Pending is DelayRequest && guard < 2000; guard++)
            runner.Answer(null);
        runner.Answer(null);
    }

    [PorFact]
    public void With_no_fight_before_it_the_npc_share_window_keeps_the_area_command_line()
    {
        // A COMBAT with no monsters goes straight to the NPC share (0x6866 → 0x695E): nothing draws row 24 before the
        // share's key line, so the area's command line stays under the typed text (DOSBox-X s66, test save E).
        var dir = TestRig.PorDir()!;
        var content = new PorGameDirectory(dir);
        using var runner = new ScriptRunner();
        PorGame? game = null;
        var player = TestRig.Player(runner, () => game!.Memory, typesText: true);
        game = PorGame.FromSave(content, PorViewArt.Load(content), content.Find("SAVGAMA.DAT")!,
            new PorPlayer(player, player, player, player), 7);
        game.Memory.TypesText = true;
        game.Memory.GameSpeed = 4;
        var screen = new ExploreScreen(game, player, runner, new TestRig.NoHost());
        var input = new ActionInput(InputBindings.Defaults());
        var frame = new IndexedFrame(320, 200);

        screen.Draw(frame, input);
        var areaRow = frame.Pixels.Skip(Row24 * frame.Width).Take(8 * frame.Width).ToArray();
        Assert.Contains(areaRow, v => v != 0); // the command line

        var gnoll = new EclCharacter { Name = "GNOLL" };
        gnoll[0x10C] = 0;
        gnoll[0x10D] = 1;
        var trade = player.Trade(null)!;
        runner.Start(() => VenueScreens.Loot(trade, new AfterCombatOutcome(false, false, true, true, 90, 9), duel: false, [gnoll]));
        Assert.True(runner.Pending is DelayRequest { Chained: true });
        screen.Draw(frame, input);
        Assert.NotNull(player.Window);
        Assert.Equal(areaRow, frame.Pixels.Skip(Row24 * frame.Width).Take(8 * frame.Width).ToArray());

        for (int guard = 0; runner.Pending is DelayRequest && guard < 2000; guard++)
            runner.Answer(null);
        Assert.IsType<KeyRequest>(runner.Pending);
        screen.Draw(frame, input);
        Assert.NotEqual(areaRow, frame.Pixels.Skip(Row24 * frame.Width).Take(8 * frame.Width).ToArray());
    }
}
