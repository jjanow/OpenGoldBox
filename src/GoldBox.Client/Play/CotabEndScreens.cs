using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;

namespace GoldBox.Client.Play;

/// <summary>
/// Curse's end game on the screen (<c>tpov_00ac:111c</c>, <see cref="CotabEndGame.Steps"/>): the pages flowed into the
/// text box in colour 10, the row-24 key lines, the PICs and the close-up at (3, 3), BIGPIC 122 in the big-picture
/// layout, then the fireworks until a key. The texts are the program's (<c>tpov_00ac</c> constants read from the
/// <c>--cotab</c> GAME.OVR). Each PIC animation <c>tpov_00ac:0b79</c> steps its frames on its own clock
/// (<see cref="EndGame.FrameTime"/> per frame, its passes) and leaves the last frame up (<see
/// cref="ClientPlayer.HeldPictureFrame"/>); the spirit's (block 0x4D, $4CFF) frames turn red as they are drawn
/// (<see cref="CotabRecolouredPicture"/>). BIGPIC 122 covers the close-up. The fireworks <c>:09f4</c> run as the program
/// (<see cref="CotabFireworks"/>, on the game's generator) over the screen they read back (<see cref="CotabFireworksSurface"/>).
/// With <c>pagesWait</c> (QoL <see cref="ClientSettings.EndingPagesWait"/>) the one timed page, the spirit's page 4,
/// waits for a key under the program's key line once the spirit has turned red; the fireworks run until a key either way.
/// </summary>
public static class CotabEndScreens
{
    /// <summary>The key line's constant <c>tpov_00ac:0d5b</c>.</summary>
    public const ushort KeyLine = 0x0D5B;

    public static void Run(ClientPlayer player, TextWindow text, Func<PlayerRequest, object?> ask, EclMemory memory,
        Func<ushort, string?> unitText, string fallbackKeyLine, TurboPascalRandom? random = null, bool pagesWait = false)
    {
        random ??= new TurboPascalRandom((uint)Environment.TickCount);
        CotabEndGame.Begin(memory);
        try
        {
            foreach (var step in CotabEndGame.Steps(memory.GameSpeed, pagesWait))
            {
                CotabEndGame.Apply(memory, step);
                switch (step)
                {
                    case CotabEndText t:
                        text.Print(unitText(t.Offset) ?? "", t.ClearFirst, TextWindow.ScriptColour);
                        break;
                    case CotabEndKey:
                        ask(new KeyRequest(unitText(KeyLine) ?? fallbackKeyLine));
                        break;
                    case CotabEndAnimation a:
                        Animate(player, ask, memory.GameSpeed, a, random);
                        break;
                    case CotabEndHeadBody hb:
                        player.ShowPicture(hb.Block, hb.Block); // HEAD and BODY block 0x41 (tpov_0110:05d8 / :06dc)
                        break;
                    case CotabEndBigPicture:
                        player.RestoreView(); // BIGPIC 122 in the full window (memory.BigPictureShown)
                        player.PictureCovered(); // tpov_0110:087a draws over the close-up at (3, 3)
                        break;
                    case CotabEndBursts:
                        Fireworks(player, ask, memory, random);
                        break;
                }
            }
        }
        finally
        {
            player.Fireworks = null;
            CotabEndGame.End(memory);
        }
    }

    /// <summary>
    /// <c>tpov_00ac:0b79(loops, pic, 3, 3)</c>: frame 1 first, each frame held (speed + 3) × its delay (more than, whole
    /// ticks), <paramref name="a"/>.Loops passes; with 0 loops (speed 10's spirit) one draw and no wait. The last frame
    /// stays (the set is freed: the spirit's recolour stops where it was). The spirit (block 0x4D under $4CFF: one
    /// frame, delay 0) is drawn once per pass through the recolour, and the pass lasts that draw's machine time
    /// (<see cref="FrameHold"/>): 12 passes at speed 4, each a redder picture, about 10 s (DOSBox-X s122; user s123:
    /// the 3000-cycle pace, as the fireworks'). The picture as loaded shows first (<c>:0bd6</c>, drawn before the loop);
    /// each pass's redder one shows when its draw is done, the last as the loop ends.
    /// </summary>
    public static void Animate(ClientPlayer player, Func<PlayerRequest, object?> ask, int speed, CotabEndAnimation a,
        TurboPascalRandom random)
    {
        player.ShowPicture(a.Pic, null);
        // The Amiga port's picture routine h0:2ca1c under the same flag (game state +0x99FE, set by the end game
        // h0:134d2 around block 0x4D): song 1 (word 16) once as the spirit shows, then word 18 waits for its end
        // (docs/re/sound.md §8.1). Only on the Amiga device; the DOS recolour passes stay the picture's.
        if (a.AreaFlag)
            player.CotabAmigaCommand?.Invoke(16);
        var delays = player.PictureDelays(a.Pic);
        CotabRecolouredPicture? rc = null;
        if (a.AreaFlag) // $4CFF = 1: the PIC frame draw recolours (its own generator: see CotabRecolouredPicture)
            player.PictureRecolour = rc = new CotabRecolouredPicture(a.Pic, new TurboPascalRandom(random.Seed ^ 0x4CFF)) { Stepped = true };
        player.HeldPictureFrame = 0;
        if (rc is not null && delays.Count > 0 && delays.All(d => d == 0))
        {
            // The loop's own draw recolours and only then puts the frame on the screen (tpov_0110:000a: root:3853,
            // then root:2c23 / :3548), so the picture as loaded stands for the first pass and each redder one shows
            // at its pass's end; the last one is drawn as the loop ends. The pass counter is a byte tested after
            // the count, so 0 loops (speed 10, no menu gives it) is 256 passes here: the clock test of a delay-0
            // frame passes after the first draw.
            int passes = a.Loops == 0 ? 256 : a.Loops;
            for (int pass = 0; pass < passes; pass++)
            {
                ask(new DelayRequest(FrameHold(speed, 0, true)) { Animation = true, Chained = true });
                rc.NextDraw();
            }
            ask(new DelayRequest(TimeSpan.FromMilliseconds(20)) { Animation = true, Chained = true }); // the last draw on screen
        }
        else if (a.Loops == 0 || delays.Count == 0)
        {
            rc?.NextDraw();
            ask(new DelayRequest(TimeSpan.FromMilliseconds(20)) { Animation = true }); // one draw (on screen for a frame)
        }
        else
            for (int pass = 0; pass < a.Loops; pass++)
                for (int k = 0; k < delays.Count; k++)
                {
                    player.HeldPictureFrame = k;
                    rc?.NextDraw();
                    // The loop's clock is read before the set is loaded (:0b8c, then tpov_0110:0103), so the program's
                    // first frame loses the load's time from its hold (1.6 s and 1.1 s in DOSBox-X: gone after two
                    // draws). The Client loads in no time, so the frame keeps its whole hold (machine time: rule b).
                    var hold = FrameHold(speed, delays[k], rc is not null);
                    ask(new DelayRequest(hold) { Animation = true, Chained = true });
                }
        if (rc is not null)
            rc.Frozen = true;
        if (a.AreaFlag)
            player.CotabAmigaCommand?.Invoke(18);
    }

    /// <summary>
    /// How long <c>0b79</c> keeps a frame: <see cref="EndGame.FrameTime"/>, the clock's part, and for a delay-0 frame
    /// drawn through the $4CFF recolour the draw's own time <see cref="CotabEndGame.SpiritPassTime"/> (the clock test
    /// passes at once there, so the pass is as long as its work).
    /// </summary>
    public static TimeSpan FrameHold(int speed, uint delay, bool recoloured) =>
        recoloured && delay == 0 ? CotabEndGame.SpiritPassTime : EndGame.FrameTime(speed, delay);

    /// <summary>
    /// <c>tpov_00ac:09f4</c> on the screen as drawn: the bursts until a key (<see cref="CotabFireworks.Run"/>). The
    /// generator is the game's (the program's Random); the rocket's put-back of a pixel it never read (an original bug,
    /// original-bugs.md) is fixed.
    /// </summary>
    private static void Fireworks(ClientPlayer player, Func<PlayerRequest, object?> ask, EclMemory memory,
        TurboPascalRandom random)
    {
        var surface = new CotabFireworksSurface(ask);
        player.Fireworks = surface;
        surface.WaitForCapture();
        new CotabFireworks(1).Run(random, surface); // DS:5000 = 1: EGA, the art the Client draws
    }
}
