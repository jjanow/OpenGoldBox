using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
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

    /// <summary>The game's scripts plus test script 98 (a whole block: the 2-byte prefix, five vectors, code).</summary>
    private sealed class WithTestScript(GoldBox.Core.Ecl.IEclScriptSource inner, byte[] script) : GoldBox.Core.Ecl.IEclScriptSource
    {
        public byte[]? LoadBlock(int disk, int id) => id == 98 ? [0, 0, .. script] : inner.LoadBlock(disk, id);
    }

    /// <summary>
    /// A switch whose rule draws no view (<c>tpov_003c:36d6</c>–<c>:3706</c>: from the 3D mode 4 to mode 3, here a
    /// vector 4 that stores $4BE6 = 0) leaves the old script's view in the window: through vector 0's page, and after
    /// the switch's end until something draws the window again. DOSBox-X s125 (test script 98 in the copy's ECL2.DAX:
    /// vector 4 = SAVE #0, [$4BE6]; vector 0 = PRINTCLR, a one-word HMENU; entered from script 1 at 7,13 E): 0 pixels
    /// of the whole screen change between the page's first stand and the next three keys (Return ×2: the command loop
    /// runs vector 0 again each pass; then Right). The Client showed an empty box from the store on.
    /// </summary>
    [CotabStartMenuFlowTests.CotabDataFact]
    public void The_old_view_stays_after_a_switch_that_draws_no_view()
    {
        var r = Start();
        try
        {
            byte[] script =
            [
                0x01, 0x01, 0x20, 0x80, 0x01, 0x01, 0x1F, 0x80, 0x01, 0x01, 0x1F, 0x80, 0x01, 0x01, 0x1F, 0x80,
                0x01, 0x01, 0x14, 0x80,
                0x09, 0x00, 0x00, 0x01, 0xE6, 0x4B, 0x00,                  // $8014 SAVE #0, [$4BE6]; EXIT
                0x00, 0x00, 0x00, 0x00, 0x00,                              // $801F EXIT (vectors 1–3)
                0x12, 0x80, 0x03, 0x40, 0x11, 0xC5,                        // $8020 PRINTCLR "PAGE"
                0x2B, 0x01, 0x79, 0x7F, 0x00, 0x01, 0x80, 0x03, 0x5C, 0x12, 0x54, // HMENU [$7F79], #1, "WAIT"
                0x00,
            ];
            r.Game.Vm.Scripts = new WithTestScript(r.Game.Vm.Scripts!, script);
            var old = View(r);
            Enter(r, 98, 2);
            Assert.NotNull(r.Runner.Pending);              // vector 0's menu waits; the switch drew no view
            Assert.Equal(0, r.Game.Memory.Read(0x4BE6));
            Assert.Equal(0, Apart(old, View(r)));
            Return(r);                                     // the switch ends; the next pass runs vector 0 again
            Assert.Null(r.Runner.Fault);
            Idle(r);                                       // no command line in mode 3: the read takes no key
            Wait(r);
            Assert.IsType<ChoiceRequest>(r.Runner.Pending); // vector 0's menu again
            Assert.True(r.Player.ViewHeld);
            Assert.Equal(0, Apart(old, View(r)));
            Return(r);
            Assert.Equal(0, Apart(old, View(r)));
        }
        finally
        {
            r.Runner.Dispose();
        }
    }

    /// <summary>The count of each colour index in the 88 × 88 view window.</summary>
    private static int[] Colours(byte[] view)
    {
        var n = new int[16];
        foreach (byte v in view)
            n[v & 15]++;
        return n;
    }

    /// <summary>
    /// CLEARBOX with a sprite set loaded (<c>tpov_003c:2d38</c> → the frame draw <c>tpov_0110:000a</c>): the set's
    /// first frame, unmasked, at the box's corner, its outline black. DOSBox-X s125 (test save: script 1 at 5,5
    /// facing south, the step vector = SETUPMON 2, 2, 2; a one-word HMENU; CLEARBOX; the HMENU again): the sprite at
    /// distance 2 in the corridor, then the blank box with the large frame at its left; the colour counts below are
    /// that screen's (the Client drew the outline in colour 13 before: 267 pixels).
    /// </summary>
    [CotabStartMenuFlowTests.CotabDataFact]
    public void Clearbox_with_a_sprite_up_draws_the_sets_first_frame_with_a_black_outline()
    {
        var r = Start();
        try
        {
            var m = r.Game.Memory;
            byte[] wait = [0x2B, 0x01, 0x79, 0x7F, 0x00, 0x01, 0x80, 0x03, 0x5C, 0x12, 0x54]; // HMENU [$7F79], #1, "WAIT"
            byte[] code = [0x0C, 0x00, 2, 0x00, 2, 0x00, 2, .. wait, 0x3D, .. wait, 0x00];
            for (int i = 0; i < code.Length; i++)
                m.Write((ushort)(0x9D00 + i), code[i]);
            r.Game.Vm.Vectors[0] = 0x9D00;
            m.Position.X = 5;
            m.Position.Y = 5;
            m.Position.Facing = 4;
            m.Write(0x4BC9, 0);                            // the hour of the DOSBox-X save (the day sky)
            m.Position.EventByte = 0x09;                   // the square's, as the save's load redraw read it,
            m.SkyLatched = 11;                             // with the sky of $4BFD
            Press(r, GameAction.Forward);
            Wait(r);
            Assert.Null(r.Runner.Fault);
            Assert.Equal([676, 0, 34, 1, 0, 17, 1359, 1596, 1262, 7, 0, 2717, 0, 0, 45, 30], Colours(View(r)));
            Return(r);                                     // CLEARBOX, the second menu waits
            Assert.Equal(ViewPictureKind.SpriteSetFrame, r.Player.ViewPicture?.Kind);
            Assert.Equal([7469, 73, 0, 10, 2, 0, 48, 3, 45, 90, 0, 2, 0, 0, 0, 2], Colours(View(r)));
        }
        finally
        {
            r.Runner.Dispose();
        }
    }

    /// <summary>
    /// A script's own $4CFF before a PICTURE (script 51 $8415: SAVE #1, [$4CFF]; PICTURE #55, the bonds fading):
    /// PICTURE's draw recolours once, then the menu wait once per pass of its loop, a pass every 0.82 s (DOSBox-X at
    /// 3000 cycles, s125: 5113 light red pixels of 7744 as first shown, a redder picture every 0.82–0.83 s, all of them
    /// after 30 passes), not once per frame the Client draws, until the menu's key clears the cell and the picture
    /// stays as it is.
    /// </summary>
    [CotabStartMenuFlowTests.CotabDataFact]
    public void A_scripts_own_4CFF_recolours_its_picture_once_per_pass_until_the_menu_key()
    {
        var r = Start();
        try
        {
            var m = r.Game.Memory;
            m.Write(0x4BC9, 3);                            // the hour of the DOSBox-X walk
            r.Runner.Answered = r.Player.MenuEnded;        // as the Client wires it (Program.cs)
            r.Runner.Asking = r.Player.MenuAsked;
            var now = TimeSpan.FromSeconds(100);
            r.Player.RecolourClock = () => now;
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
            Assert.True(recolour.Stepped);
            int Red() => View(r).Count(c => c == 12);
            int first = Red();
            Assert.InRange(first, 4281 + 700, 4281 + 1050); // PIC 55 as stored has 4281; a quarter of the other 3463 turn
            for (int i = 0; i < 60; i++)
                Assert.Equal(first, Red());                // the Client's frames within a pass: the same picture
            now += TimeSpan.FromMilliseconds(819);
            Assert.Equal(first, Red());
            now += TimeSpan.FromMilliseconds(2);           // 0.82 s after the menu opened: the first pass's draw
            int second = Red();
            Assert.InRange(second, first + 450, first + 850); // a quarter of the rest (DOSBox-X: 5113 → 5760)
            Assert.Equal(second, Red());
            now += CotabEndGame.SpiritPassTime * 2;        // two passes at once (a slow frame): both drawn
            int fourth = Red();
            Assert.InRange(fourth, second + 500, second + 1100);
            now += CotabEndGame.SpiritPassTime * 40;
            int last = Red();
            Assert.True(last > Size * Size * 99 / 100, $"{last} light red pixels");
            Return(r);                                     // the key: the menu routine clears the cell
            Assert.True(recolour.Frozen);
            now += CotabEndGame.SpiritPassTime * 3;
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
