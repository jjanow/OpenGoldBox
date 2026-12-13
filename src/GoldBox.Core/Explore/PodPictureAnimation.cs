namespace GoldBox.Core.Explore;

/// <summary>
/// PoD's picture animation clock (docs/re/pod-art.md section 9), the part of the menu routine PoD
/// <c>tpov_0108:1009</c> that plays an encounter picture while the menu waits (<c>:10ef</c>, <c>:114b</c>–<c>:1211</c>):
/// <list type="bullet">
/// <item>The loader PoD <c>tpov_0111:01f1</c> clears DS:AA16..AA34 (<c>:029a</c>: 0x1F bytes) (the delays, the frame sizes, the current frame
/// DS:AA34 := 0), then reads the frame count − 1 (DS:AA33, at most 8), the base frame (DS:AA31), the loop frame
/// (DS:AA32) and each frame's delay byte (DS:AA16 + i).</item>
/// <item>At the menu's start: the time is taken (PoD <c>root:539d</c>: DOS GetTime in hundredths of a second since
/// midnight); a sprite (DS:AA15) never animates; with the menu's animate argument set and a current frame above 0 that
/// frame is drawn again (<c>tpov_0111:00a8</c>) and a picture of at most two frames (DS:AA33 &lt; 2) stops there. With
/// the current frame 0 that check is skipped, so a two-frame picture first shown at frame 0 animates (the program's).</item>
/// <item>Each pass of the key wait (<c>:1183</c>): when animating and DS:AA33 &gt; 0 and the time since the last step is at
/// least the current frame's delay × 10 hundredths (so a delay counts tenths of a second): the next frame (after the last
/// the loop frame) is drawn and the time taken again; a frame whose delay is 99 stops the animation until the next
/// menu.</item>
/// </list>
/// The clock has no × 5 while the music plays, unlike the colour cycling (<see cref="PodColourCycling.Due"/>).
/// </summary>
public sealed class PodPictureAnimation(IReadOnlyList<int> delays, int lastFrame, int loopFrame, bool sprite = false)
{
    /// <summary>The delay byte that stops the animation (PoD <c>tpov_0108:1200</c>).</summary>
    public const int Stop = 99;

    /// <summary>DS:AA34: the frame on screen (0 after a load).</summary>
    public int Frame { get; set; }

    /// <summary>Whether the current menu animates (its argument [bp+6], cleared as above).</summary>
    public bool Running { get; private set; }

    private long _last;

    /// <summary>The menu starts at <paramref name="now"/> (hundredths): the frame to draw again, or null.</summary>
    public int? Enter(long now, bool animate)
    {
        _last = now;
        Running = animate && !sprite;
        if (!Running || Frame <= 0)
            return null;
        if (lastFrame < 2)
            Running = false;
        return Frame;
    }

    /// <summary>
    /// ECL CALL's picture step (PoD <c>tpov_0040:1e4a</c>, when PoD <c>tpov_0055:0567</c> answers 3): the current frame
    /// is drawn (PoD <c>tpov_0111:00a8</c>), then DS:AA34 + 1, past DS:AA33 the loop frame; no clock. Returns the frame
    /// drawn.
    /// </summary>
    public int CallStep()
    {
        int drawn = Frame;
        Frame++;
        if (Frame > lastFrame)
            Frame = loopFrame;
        return drawn;
    }

    /// <summary>One pass of the key wait at <paramref name="now"/> (hundredths): the new frame to draw, or null.</summary>
    public int? Tick(long now)
    {
        if (!Running || lastFrame <= 0)
            return null;
        int delay = Frame < delays.Count ? delays[Frame] : 0;
        if (delay * 10L > now - _last)
            return null;
        Frame++;
        if (Frame > lastFrame)
            Frame = loopFrame;
        _last = now;
        Running = (Frame < delays.Count ? delays[Frame] : 0) != Stop;
        return Frame;
    }
}
