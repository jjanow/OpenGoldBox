using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Dax;
using GoldBox.Data.Games;
using GoldBox.Data.Por;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>
/// Curse's CALL $6803 (<c>tpov_003c:2f23</c>: the loaded set's current frame drawn, the index one further, then
/// <c>root:57f9</c>, speed × 100 ms) and the end game's spirit page (a recoloured draw per pass of
/// <c>tpov_00ac:0b79</c>, 0.82 s each). The game-file cases need GOLDBOX_COTAB_DIR.
/// </summary>
public class CotabPictureFrameCallTests
{
    [Fact]
    public void The_call_shows_the_current_frame_and_moves_the_index_on()
    {
        var a = new PictureAnimation();
        a.Show("fire");
        Assert.Equal(0, a.Shown);
        a.CallStep(2);                      // DS:7247 = 1 drawn, then 2
        Assert.Equal((0, 1), (a.Shown, a.Frame));
        a.CallStep(2);                      // frame 2 drawn, 3 > count: back to 1
        Assert.Equal((1, 0), (a.Shown, a.Frame));
        a.CallStep(2);
        Assert.Equal((0, 1), (a.Shown, a.Frame));
        a.MenuOpened(TimeSpan.Zero);
        a.Tick(TimeSpan.Zero, [2, 2]);      // a menu's pass draws the current frame
        Assert.Equal((1, 1), (a.Shown, a.Frame));
        a.CallStep(1);                      // one frame: drawn again, the index stays 1
        Assert.Equal((0, 0), (a.Shown, a.Frame));
        a.CallStep(0);                      // no set
        Assert.Equal((0, 0), (a.Shown, a.Frame));
        a.CallStep(3);
        a.Show("other");                    // a new picture starts on its first frame
        Assert.Equal((0, 0), (a.Shown, a.Frame));
    }

    /// <summary>The demo's camp page (script 82: PICTURE 29, the text, eleven CALL $6803 at $81E2–$820A): each call steps the frame
    /// once and holds 0.9 s at the demo's speed 9, 9.9 s in all (DOSBox-X s122: the page stands 13.6 s, the Client's
    /// was 2.8 s without the calls).</summary>
    [CotabStartMenuFlowTests.CotabDataFact]
    public void The_demos_camp_page_holds_eleven_frames_of_the_fire()
    {
        var dir = Environment.GetEnvironmentVariable("GOLDBOX_COTAB_DIR")!;
        var content = new CotabGameDirectory(dir);
        var art = PorViewArt.Load(content);
        var temp = Directory.CreateTempSubdirectory("goldbox-cotab-6803-");
        using var runner = new ScriptRunner();
        try
        {
            PorGame? game = null;
            var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game };
            player.SaveFolder = temp.FullName;
            var who = new PorPlayer(player, player, player, player, QuickFight: true,
                ConfigureVm: vm => GoldBox.Characters.CotabVmHooks.Attach(vm, GoldBox.Characters.CotabProgram.Open(dir)));
            var flow = new PartyMenuFlow(runner.Ask, new PartyMenuTexts(null, player.Resources), null, null,
                new PorRoster(Path.Combine(temp.FullName, "por")), 1)
            {
                Cotab = new CotabMenuHooks
                {
                    NewGame = (party, st) => game = PorGame.CotabNewGame(content, art, party, who, 1, st),
                    Load = _ => throw new InvalidOperationException("no load here"),
                    Save = (_, _) => null,
                    RosterFolder = Path.Combine(temp.FullName, "characters"),
                    Texts = new Dictionary<string, string>
                    {
                        ["PartyMsg.TitlePrompt"] = "Curse of the Azure Bonds v1.3 ",
                        ["PartyMsg.TitleWords"] = "Play Demo",
                    },
                    TitleTimeOut = CotabTitle.StartTimeOut,
                },
                Resources = player.Resources,
            };
            runner.Start(flow.Run);
            runner.Answer(CotabTitle.Demo);
            var holds = new List<(TimeSpan Time, int Steps, int? Picture, bool Chained)>();
            var anim = new PictureAnimation();
            var shown = new List<int>();
            for (int asked = 0; runner.Busy && asked < 20000; asked++)
            {
                int steps = player.TakePictureFrameSteps();
                if (steps > 0 && runner.Pending is DelayRequest d)
                {
                    holds.Add((d.Duration, steps, player.ViewPicture?.Id, d.Chained));
                    anim.Show(player.ViewPicture);
                    anim.CallStep(player.PictureDelays(player.ViewPicture!.Id).Count);
                    shown.Add(anim.Shown);
                }
                else
                    Assert.Equal(0, steps); // a step always comes with its hold (speed 9)
                runner.Answer(null);
            }
            Assert.Null(runner.Fault);
            Assert.Equal(11, holds.Count);
            Assert.All(holds, h => Assert.Equal((TimeSpan.FromMilliseconds(900), 1, (int?)29, true), h));
            Assert.Equal(TimeSpan.FromSeconds(9.9), holds.Aggregate(TimeSpan.Zero, (t, h) => t + h.Time));
            Assert.Equal([0, 1, 2, 3, 0, 1, 2, 3, 0, 1, 2], shown); // the fire's four frames in turn
        }
        finally
        {
            runner.Dispose();
            temp.Delete(true);
        }
    }

    /// <summary>The spirit (PIC 0x4D: one frame, delay 0, $4CFF): 12 passes at speed 4, 0.82 s each (DOSBox-X s122 at
    /// 3000 cycles: a change every 0.82 s), one recoloured draw per pass; the other animations keep the clock's hold.</summary>
    [CotabStartMenuFlowTests.CotabDataFact]
    public void The_spirit_holds_each_recoloured_pass_for_the_draws_time()
    {
        var dir = Environment.GetEnvironmentVariable("GOLDBOX_COTAB_DIR")!;
        var content = new CotabGameDirectory(dir);
        using var runner = new ScriptRunner();
        PorGame? game = null;
        var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game, TypesText = false };
        var who = new PorPlayer(player, player, player, player, QuickFight: true,
            ConfigureVm: vm => GoldBox.Characters.CotabVmHooks.Attach(vm, GoldBox.Characters.CotabProgram.Open(dir)));
        // save A, parked on its opening page: the game's content gives the PIC's delays
        runner.Start(() => game = PorGame.FromCotabSave(content, PorViewArt.Load(content), Path.Combine(dir, "SAVGAMA.DAT"), who, 1, g => game = g));
        Assert.Null(runner.Fault);
        for (byte disk = 1; disk <= 8 && player.PictureDelays(0x4D).Count == 0; disk++)
            game!.Memory.Disk = disk; // the end game's disk
        Assert.Equal([0u], player.PictureDelays(0x4D));
        var asked = new List<DelayRequest>();
        var draws = new List<bool>();
        var frame = DaxPicture.Create(8, 8, 0, 0, [new byte[64]]);
        byte[]? last = null;
        object? Ask(PlayerRequest r)
        {
            asked.Add(Assert.IsType<DelayRequest>(r));
            var rc = player.PictureRecolour!;
            var now = rc.Draw(0, frame).Items[0].ToArray();   // the frame the Client draws during the hold
            Assert.Equal(now, rc.Draw(0, frame).Items[0]);    // a second Client frame: the same picture
            draws.Add(last is null || !now.AsSpan().SequenceEqual(last));
            last = now;
            return null;
        }
        var spirit = CotabEndGame.Steps(4).OfType<CotabEndAnimation>().Single(a => a.AreaFlag);
        Assert.Equal((0x4D, 12), (spirit.Pic, spirit.Loops));
        CotabEndScreens.Animate(player, Ask, 4, spirit, new TurboPascalRandom(1));
        Assert.Equal(12, asked.Count);
        Assert.All(asked, d => Assert.Equal((TimeSpan.FromMilliseconds(820), true, true), (d.Duration, d.Animation, d.Chained)));
        Assert.Equal(TimeSpan.FromSeconds(9.84), asked.Aggregate(TimeSpan.Zero, (t, d) => t + d.Duration));
        Assert.True(draws.Count(x => x) >= 10);               // 64 black pixels, 1 in 4 turns red on each draw
        Assert.True(player.PictureRecolour!.Frozen);
        Assert.Equal(last, player.PictureRecolour.Draw(0, frame).Items[0]); // the last frame stays as it was

        Assert.Equal(CotabEndGame.SpiritPassTime, CotabEndScreens.FrameHold(4, 0, recoloured: true));
        Assert.Equal(EndGame.FrameTime(4, 0), CotabEndScreens.FrameHold(4, 0, recoloured: false));
        Assert.Equal(EndGame.FrameTime(4, 2), CotabEndScreens.FrameHold(4, 2, recoloured: true));
    }
}
