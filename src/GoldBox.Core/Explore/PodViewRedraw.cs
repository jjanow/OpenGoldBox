using GoldBox.Core.Ecl;

namespace GoldBox.Core.Explore;

/// <summary>
/// The program's view flags (PoD; docs/re/pod-explore.md section 9): what the view redraw <c>tpov_010e:0000</c>,
/// PICTURE <c>tpov_0040:07db</c> and CALL 1 <c>tpov_0055:16b9</c> read and write. DS:C589 (moved) is
/// <see cref="EclMemory.PodMoved"/>.
/// </summary>
public sealed class PodViewFlags
{
    /// <summary>DS:AE7E: a full redraw asked (the step, the fights, the screens set it); the redraw clears it.</summary>
    public bool Full { get; set; }
    /// <summary>DS:D91E: copy the frame after the 3D view (COMBAT and PICTURE set it; the 3D redraw clears it).</summary>
    public bool FrameCopy { get; set; }
    /// <summary>DS:C584: a picture is up (PICTURE and the encounter draw <c>tpov_0055:046d</c> set it; the script init,
    /// EXIT, COMBAT, the area loop and the closing PICTURE clear it).</summary>
    public bool PictureShown { get; set; }
    /// <summary>DS:AA35 / AA5D slot 0: the PIC block loaded last, null once freed (<c>tpov_0111:096e</c>: a script's start, a
    /// fight, an outdoor picture). A closing PICTURE and COMBAT's end only take it off the screen: the shop, temple and vault
    /// (game modes 1 and 10, <c>tpov_00ec:2ed1</c> → <c>tpov_0111:00a8</c>(0, 1, 3, 3)) draw it again.</summary>
    public int? LoadedPicture { get; set; }
    /// <summary>DS:C586: tested with C584 and cleared, never set by the program (a dead flag).</summary>
    public bool C586 { get; set; }
    /// <summary>DS:C588: a script was initialised (<c>tpov_0055:01c1</c> sets it; CALL 1 clears it).</summary>
    public bool ScriptInit { get; set; }
    /// <summary>DS:C58B: tested by CALL 1 and cleared, never set (a dead flag).</summary>
    public bool C58B { get; set; }
    /// <summary>DS:C56E (presentation, not chased: s193) and DS:C56F (a picture is on), cleared together (FillChar 2).</summary>
    public bool C56E { get; set; }
    public bool PictureOn { get; set; }
    /// <summary>DS:AA08 (presentation, not chased: s193): the closing PICTURE clears it before its redraw.</summary>
    public byte Aa08 { get; set; }
    /// <summary>DS:880F: an outdoor picture was put up outside game mode 3 (COMBAT clears it).</summary>
    public bool OutdoorPictureUp { get; set; }

    /// <summary>The last PICTURE's result and the last CALL 1's redraw (null: no flag was set), for the host.</summary>
    public PodPictureResult? LastPicture { get; set; }
    public PodRedrawPass? LastRefresh { get; set; }

    /// <summary>DS:AA32 / AA33 / AA34: the loaded picture's first and last loop frame and the next frame CALL 3 draws
    /// (the picture loader sets them).</summary>
    public byte LoopFirst { get; set; }
    public byte LoopLast { get; set; }
    public byte NextFrame { get; set; }

    /// <summary>The frame the last CALL 3 drew (null: none yet).</summary>
    public byte? LastAnimationFrame { get; set; }

    /// <summary>The script init's writes (<c>tpov_0055:01c1</c>, PoD): C584 := 0, C588 := 1, C56E / C56F := 0.</summary>
    public void ScriptInitialised()
    {
        PictureShown = false;
        LoadedPicture = null; // tpov_0040:2960 frees the set before each new script's first vector
        ScriptInit = true;
        C56E = PictureOn = false;
    }

    /// <summary>EXIT <c>tpov_0040:0000</c> and COMBAT <c>tpov_0040:11fd</c>'s ends (PoD): C56E / C56F := 0, C584 := 0.</summary>
    public void PictureDropped()
    {
        C56E = PictureOn = false;
        PictureShown = false;
    }
}

/// <summary>What ECL PICTURE <c>tpov_0040:07db</c> (PoD) put up.</summary>
public enum PodPictureKind
{
    /// <summary>v = 0xFF: the picture taken down (with a view redraw when one was up).</summary>
    Closed,
    /// <summary>v &lt; 0xF0: PIC block v loaded (<c>tpov_0111:01f1</c>("pic", v, 0)) and its frame 0 drawn at (3, 3)
    /// (<c>tpov_0111:00a8</c>).</summary>
    Head,
    /// <summary>0xF0 ≤ v &lt; 0xFF: the outdoor picture v (<c>tpov_0111:0b1c</c>(v), <c>tpov_0111:0baf</c>).</summary>
    Outdoor,
}

/// <summary>One PICTURE's result: the kind, the redraw a close ran (or null), whether the overland's art was freed
/// first (DS:C61A / C616) and whether the party marker was drawn after an outdoor picture (game mode 3).</summary>
public readonly record struct PodPictureResult(PodPictureKind Kind, byte Picture, PodRedrawPass? Redraw, bool OverlandArtFreed, bool MarkerDrawn);

/// <summary>What one view redraw <c>tpov_010e:0000</c> (PoD) did.</summary>
/// <param name="Kind">The drawing chosen.</param>
/// <param name="FrameCopied">The 3D view was followed by the frame copy <c>root:3b54</c>(DS:D21E, 0x94, 0x20).</param>
/// <param name="Picture">For <see cref="PodRedraw.Outdoors"/>: the picture byte pushed, DS:7D08[$003A].</param>
public readonly record struct PodRedrawPass(PodRedraw Kind, bool FrameCopied, byte Picture);

/// <summary>
/// The view redraw <c>tpov_010e:0000</c> (PoD; docs/re/pod-explore.md section 9) whole, with its flags: nothing while
/// the party is gone (DS:8814); with $0022 = 1 and $0024 = 0, or no full redraw asked, the 3D view
/// <c>tpov_012a:0737</c>(x, y, facing) in game mode 4 only (any other mode returns at once and leaves DS:AE7E set),
/// then the frame copy when DS:D91E is set (D91E := 0); otherwise the outdoor picture <c>tpov_0111:0b1c</c>(DS:7D08[$003A])
/// and <c>tpov_0111:0baf</c>. DS:AE7E := 0 on both drawing paths. Confirmed under emulation
/// (<c>tools/scripts/pod_startup_oracle.py</c> "redraw", <c>PodStartOracleTests</c>).
/// </summary>
public static class PodViewRedraw
{
    // PoD tpov_010e:0000 the view redraw (Run); PoD tpov_010e:0090 the unit's empty initialisation (nothing to port)

    /// <summary>DS:7D08 (PoD v1.10): the outdoor pictures of $003A = 0–4. A larger $003A reads the program data after
    /// the table (machine artifact, s193) (no script was seen to set one).</summary>
    public static readonly byte[] OutdoorPictures = [0xF0, 0xF1, 0xF2, 0xF2, 0xF5];

    /// <summary>The global byte the outdoor picture is chosen by ($003A).</summary>
    public const int OutdoorPictureByte = 0x39;

    // PoD tpov_0040:07db ECL PICTURE (Picture); PoD tpov_0055:16b9 CALL 1, the view refresh (Refresh)

    /// <summary>
    /// ECL PICTURE <c>tpov_0040:07db</c>(v) (PoD; reached through <c>tpov_0040:08e8</c>): v = 0xFF: when a picture is up
    /// (C584 or C586) and not (the previous mode 4 and the mode not 4), AA08 := 0, D91E := 1, AE7E := 1, the view
    /// redrawn (<see cref="Run"/>), C584 := C586 := 0; then C56E / C56F := 0. Any other v: D91E := 1, C56F := 1, C584 :=
    /// 1; below 0xF0 the head picture; else, with $0024 = 1 and $0022 = 0, the overland's art freed (DS:C615 := 0), the
    /// outdoor picture v, D91E := 1, in game mode 3 the party marker drawn (<c>tpov_00ff:0000</c>), else DS:880F := 1;
    /// AE7E := 0. Confirmed under emulation (<c>pod_startup_oracle.py</c> "picture").
    /// </summary>
    public static PodPictureResult Picture(EclMemory m, bool partyGone, PodViewFlags f, byte v)
    {
        var g = m.PodGlobals;
        if (v == 0xFF)
        {
            PodRedrawPass? redraw = null;
            if ((m.PreviousGameMode != 4 || m.GameMode == 4) && (f.PictureShown || f.C586))
            {
                f.Aa08 = 0;
                f.FrameCopy = true;
                f.Full = true;
                redraw = Run(m, partyGone, f);
                f.PictureShown = f.C586 = false;
            }
            f.C56E = f.PictureOn = false;
            return new(PodPictureKind.Closed, v, redraw, false, false);
        }
        f.FrameCopy = true;
        f.PictureOn = true;
        f.PictureShown = true;
        f.LoadedPicture = v < 0xF0 ? v : null; // tpov_0111:01f1, or :0b1c's :096e
        if (v < 0xF0)
            return new(PodPictureKind.Head, v, null, false, false);
        bool freed = g[PodExplore.OverlandCommandsByte] == 1 && g[0x21] == 0;
        bool marker = m.GameMode == 3;
        if (!marker)
            f.OutdoorPictureUp = true;
        f.Full = false;
        return new(PodPictureKind.Outdoor, v, null, freed, marker);
    }

    /// <summary>
    /// CALL 1 <c>tpov_0055:16b9</c> (PoD): the event byte read again (the caller's map read); when any of C584, C586,
    /// C588, C589 (<see cref="EclMemory.PodMoved"/>), C58B is set: C56E / C56F := 0, AE7E := 1, the view redrawn
    /// (<see cref="Run"/>), the status line (<c>tpov_00ec:301c</c>), the five flags cleared and the wall ahead read again
    /// (the caller's). Returns the redraw, or null when no flag was set. Confirmed under emulation ("refresh").
    /// </summary>
    public static PodRedrawPass? Refresh(EclMemory m, bool partyGone, PodViewFlags f)
    {
        if (!(f.PictureShown || f.C586 || f.ScriptInit || m.PodMoved != 0 || f.C58B))
            return null;
        f.C56E = f.PictureOn = false;
        f.Full = true;
        var r = Run(m, partyGone, f);
        f.C58B = f.ScriptInit = f.PictureShown = f.C586 = false;
        m.PodMoved = 0;
        return r;
    }

    /// <summary>
    /// CALL 3 (<c>tpov_0040:1e4a</c>, PoD): the mouse cursor hidden, frame DS:AA34 of the loaded picture drawn at (3, 3)
    /// (<c>tpov_0111:00a8</c>(frame, 1, 3, 3)), the cursor shown, AA34 + 1 and past AA33 back to AA32, then the delay
    /// factor $0012 × 100 ms (<c>root:550a</c>, the host's). Returns the frame drawn.
    /// </summary>
    public static byte AnimationStep(PodViewFlags f)
    {
        byte drawn = f.NextFrame;
        f.NextFrame++;
        if (f.LoopLast < f.NextFrame)
            f.NextFrame = f.LoopFirst;
        f.LastAnimationFrame = drawn;
        return drawn;
    }

    public static PodRedrawPass Run(EclMemory m, bool partyGone, PodViewFlags flags)
    {
        if (partyGone)
            return new(PodRedraw.None, false, 0);
        var g = m.PodGlobals;
        if ((g[0x21] == 1 && g[PodExplore.OverlandCommandsByte] == 0) || !flags.Full)
        {
            if (m.GameMode != 4)
                return new(PodRedraw.None, false, 0); // returns before DS:AE7E := 0
            bool copy = flags.FrameCopy;
            flags.FrameCopy = false;
            flags.Full = false;
            return new(PodRedraw.View3D, copy, 0);
        }
        int k = g[OutdoorPictureByte];
        flags.Full = false;
        return new(PodRedraw.Outdoors, false, k < OutdoorPictures.Length ? OutdoorPictures[k] : (byte)0);
    }
}
