using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Explore;
using Xunit;
using static GoldBox.Client.Tests.CotabCommandLineTests;

namespace GoldBox.Client.Tests;

/// <summary>
/// What stays in Curse's view window between redraws, on the rig of the DOSBox-X walks (s122,
/// cotab-program-tables.md §4b "The other scripts"): save A after its opening (script 1 at 7,13 facing east), the step
/// vector pointed at <c>SAVE disk → $7F12; NEWECL N; EXIT</c> in free script space, then Up.
/// </summary>
public class CotabViewRedrawTests
{
    private const int ViewX = 24, ViewY = 24, Size = 88;

    /// <summary>The 88 × 88 view window of the frame the screen draws now.</summary>
    private static byte[] View(Rig r)
    {
        var f = new IndexedFrame(320, 200);
        r.Screen.Draw(f, r.Input);
        var v = new byte[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                v[y * Size + x] = f[ViewX + x, ViewY + y];
        return v;
    }

    private static int Apart(byte[] a, byte[] b)
    {
        int n = 0;
        for (int i = 0; i < a.Length; i++)
            if (a[i] != b[i])
                n++;
        return n;
    }

    /// <summary>Points script 1's vector 0 at the NEWECL and steps; returns when the new script waits for a key.</summary>
    private static void Enter(Rig r, byte script, byte disk)
    {
        var m = r.Game.Memory;
        byte[] code = [0x09, 0x00, disk, 0x01, 0x12, 0x7F, 0x20, 0x00, script, 0x00];
        for (int i = 0; i < code.Length; i++)
            m.Write((ushort)(0x9D00 + i), code[i]);
        r.Game.Vm.Vectors[0] = 0x9D00;
        Press(r, GameAction.Forward);
        Wait(r);
        Assert.Null(r.Runner.Fault);
        Assert.Equal(script, r.Game.Vm.CurrentScript);
    }

    /// <summary>Updates until a request other than a hold waits, or the run ended.</summary>
    private static void Wait(Rig r)
    {
        for (int guard = 0; guard < 4000 && r.Runner.Busy && r.Runner.Pending is null or DelayRequest; guard++)
        {
            Thread.Sleep(5);
            Idle(r);
        }
    }

    private static void Return(Rig r)
    {
        Press(r, GameAction.Confirm);
        Wait(r);
    }

    /// <summary>
    /// The sky colour is the one the last view redraw took (DS:7224, <c>tpov_010d:00ba</c>), not the cells' now. Script
    /// 67 entered from script 1's event square: the switch's redraw takes $4BFE = 9 (white), vector 0 prints a page,
    /// stores $4BFE = 13 and prints the next page: DOSBox-X (s122) still shows the white sky there; the walk's CALL
    /// $2E10 then redraws with 13 (black). The Client read the cells on every frame (1280 pixels on that page).
    /// </summary>
    [CotabStartMenuFlowTests.CotabDataFact]
    public void The_sky_is_taken_at_a_redraw_and_kept_until_the_next()
    {
        var r = Start();
        try
        {
            var m = r.Game.Memory;
            var sky = r.Game.Art.Program.SkyColours;
            Assert.Equal(9, m.Read(0x4BFE));
            Enter(r, 67, 6);
            Assert.Equal(9, m.Read(0x4BFE));
            Assert.Equal(sky[9], View(r)[0]);
            Return(r);                                     // vector 0 stored 13; no redraw yet
            Assert.Equal(13, m.Read(0x4BFE));
            Assert.Equal((byte)9, m.SkyLatched);
            Assert.Equal(sky[9], r.Game.Backdrop().Sky);
            var page = View(r);
            Assert.Equal(sky[9], page[0]);
            Assert.Equal(Size, page.Take(Size).Count(c => c == sky[9]));
            Return(r);                                     // the walk: CALL $2E10 redraws the view
            Assert.Equal((byte)13, m.SkyLatched);
            Assert.Equal(sky[13], r.Game.Backdrop().Sky);
            Assert.NotEqual(sky[9], sky[13]);
        }
        finally
        {
            r.Runner.Dispose();
        }
    }

    /// <summary>
    /// The script switch <c>tpov_003c:3677</c> runs the new script's vector 4 before its view redraw: script 1's
    /// corridor stays in the window under script 3's entry page (DOSBox-X s122; the Client drew the sewers at once,
    /// 4817 pixels in the box), and the redraw after the page's key shows the new map.
    /// </summary>
    [CotabStartMenuFlowTests.CotabDataFact]
    public void The_old_view_stays_under_a_new_scripts_entry_page()
    {
        var r = Start();
        try
        {
            var old = View(r);
            Enter(r, 3, 2);
            Assert.NotNull(r.Runner.Pending);              // the sewers' entry page waits
            Assert.True(r.Player.ViewHeld);
            Assert.Equal(0, Apart(old, View(r)));
            Assert.Equal(0, Apart(old, View(r)));          // and on every later frame
            Return(r);
            Assert.False(r.Player.ViewHeld);
            Assert.True(Apart(old, View(r)) > 1000);
        }
        finally
        {
            r.Runner.Dispose();
        }
    }

    /// <summary>
    /// A script's own $4CFF before a PICTURE (script 51 $8415: SAVE #1, [$4CFF]; PICTURE #55, the bonds fading): the
    /// frame draw recolours the picture again on every pass of the wait, so the box turns light red (DOSBox-X s122: all
    /// light red by the time the page stands), until the menu's key clears the cell and the picture stays as it is.
    /// </summary>
    [CotabStartMenuFlowTests.CotabDataFact]
    public void A_scripts_own_4CFF_recolours_its_picture_until_the_menu_key()
    {
        var r = Start();
        try
        {
            var m = r.Game.Memory;
            m.Write(0x4BC9, 3);                            // the hour of the DOSBox-X walk
            r.Runner.Answered = r.Player.MenuEnded;        // as the Client wires it (Program.cs)
            Enter(r, 51, 5);
            for (int page = 0; page < 12 && m.Read(0x4CFF) == 0; page++)
            {
                Assert.Null(r.Player.PictureRecolour);
                Return(r);
            }
            Assert.NotEqual(0, m.Read(0x4CFF));
            var recolour = r.Player.PictureRecolour;
            Assert.NotNull(recolour);
            Assert.False(recolour.Frozen);
            int first = View(r).Count(c => c == 12), last = first;
            for (int i = 0; i < 60; i++)
                last = View(r).Count(c => c == 12);
            Assert.True(last > first, $"{first} → {last}");
            Assert.True(last > Size * Size * 9 / 10, $"{last} light red pixels");
            Return(r);                                     // the key: the menu routine clears the cell
            Assert.True(recolour.Frozen);
            if (ReferenceEquals(recolour, r.Player.PictureRecolour))
            {
                var kept = View(r);
                Assert.Equal(0, Apart(kept, View(r)));     // no further recolour
            }
        }
        finally
        {
            r.Runner.Dispose();
        }
    }
}
