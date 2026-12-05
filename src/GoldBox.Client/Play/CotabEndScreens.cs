using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;

namespace GoldBox.Client.Play;

/// <summary>
/// Curse's end game on the screen (<c>tpov_00ac:111c</c>, <see cref="CotabEndGame.Steps"/>): the pages flowed into the
/// text box in colour 10, the row-24 key lines, the PICs and the close-up at (3, 3), BIGPIC 122 in the big-picture
/// layout, then a key. The texts are the program's (<c>tpov_00ac</c> constants read from the <c>--cotab</c> GAME.OVR).
/// The PIC animations hold the sequence for their passes (<c>tpov_00ac:0b79</c>, <see cref="CotabEndGame.AnimationTime"/>);
/// [?] after them the view keeps animating where the program leaves the last frame up, and the closing bursts
/// <c>:09f4</c> are a plain key wait (<see cref="CotabEndBursts"/>).
/// </summary>
public static class CotabEndScreens
{
    /// <summary>The key line's constant <c>tpov_00ac:0d5b</c>.</summary>
    public const ushort KeyLine = 0x0D5B;

    public static void Run(ClientPlayer player, TextWindow text, Func<PlayerRequest, object?> ask, EclMemory memory,
        Func<ushort, string?> unitText, string fallbackKeyLine)
    {
        CotabEndGame.Begin(memory);
        try
        {
            foreach (var step in CotabEndGame.Steps(memory.GameSpeed))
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
                        player.ShowPicture(a.Pic, null);
                        // tpov_00ac:0b79 holds the program for its passes (no key read); the view animates meanwhile
                        if (CotabEndGame.AnimationTime(memory.GameSpeed, player.PictureDelays(a.Pic), a.Loops) is { Ticks: > 0 } hold)
                            ask(new DelayRequest(hold) { Animation = true });
                        break;
                    case CotabEndHeadBody hb:
                        player.ShowPicture(hb.Block, hb.Block); // HEAD and BODY block 0x41 (tpov_0110:05d8 / :06dc)
                        break;
                    case CotabEndBigPicture:
                        player.RestoreView(); // BIGPIC 122 in the full window (memory.BigPictureShown)
                        break;
                    case CotabEndBursts:
                        ask(new KeyRequest("")); // tpov_00ac:09f4 until a key, no prompt [?] the bursts not drawn
                        break;
                }
            }
        }
        finally
        {
            CotabEndGame.End(memory);
        }
    }
}
