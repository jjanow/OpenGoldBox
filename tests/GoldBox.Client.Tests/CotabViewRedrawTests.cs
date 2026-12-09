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
    public void Clearbox_draws_the_party_list_and_position_line_from_memory_unless_the_mode_is_3()
    {
        // tpov_003c:2d38 → tpov_00ed:0798 / :2b66, which return at once while DS:4FD3 = 3 (DOSBox-X s132: the demo's
        // page after its fight shows the dead member's 0 HP, drawn by the CLEARBOX after SAVE 1 → $4BE6).
        var r = Start();
        try
        {
            var m = r.Game.Memory;
            var member = m.Party!.Members[0];
            r.Player.ReleaseRosterNames();
            r.Player.PositionLineNow();
            byte hp = member[GoldBox.Core.Ecl.CreatureField.Hp];
            string? line = r.Player.DrawnPositionLine;
            member[GoldBox.Core.Ecl.CreatureField.Hp] = 0;
            m.Position.Facing = (byte)((m.Position.Facing + 2) & 7);
            m.GameMode = 3;
            r.Player.ClearBox();
            Assert.Equal(hp, r.Player.RosterAsDrawn(member)[GoldBox.Core.Ecl.CreatureField.Hp]);
            Assert.Equal(line, r.Player.DrawnPositionLine);
            m.GameMode = 4;
            r.Player.ClearBox();
            Assert.Equal(0, r.Player.RosterAsDrawn(member)[GoldBox.Core.Ecl.CreatureField.Hp]);
            Assert.NotEqual(line, r.Player.DrawnPositionLine);
        }
        finally
        {
            r.Runner.Dispose();
        }
    }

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

    /// <summary>The game's scripts plus whole test blocks of our own by id.</summary>
    private sealed class WithTestScripts(GoldBox.Core.Ecl.IEclScriptSource inner, Dictionary<int, byte[]> scripts)
        : GoldBox.Core.Ecl.IEclScriptSource
    {
        public byte[]? LoadBlock(int disk, int id) =>
            scripts.TryGetValue(id, out var script) ? [0, 0, .. script] : inner.LoadBlock(disk, id);
    }

    /// <summary>Rows 1–15 of the whole screen (the window a big picture fills) of the frame the screen draws now.</summary>
    private static byte[] Window(Rig r)
    {
        var f = new IndexedFrame(320, 200);
        r.Screen.Draw(f, r.Input);
        var v = new byte[320 * 120];
        for (int y = 0; y < 120; y++)
            for (int x = 0; x < 320; x++)
                v[y * 320 + x] = f[x, 8 + y];
        return v;
    }

    /// <summary>
    /// An outdoor test script 98 (vector 4 = SAVE #0, [$4BE6]; vector 0 = <paramref name="draw"/>, a one-word HMENU,
    /// SAVE #1, [$4BE6], NEWECL 97) and a 3D one that loads no files (97: vector 0 = PRINTCLR, the HMENU; its init
    /// stores $4BE6 = 1 raw, so the mode 4 comes from 98's store).
    /// </summary>
    private static void OutdoorAndIndoor(Rig r, params byte[] draw)
    {
        byte[] outdoor =
        [
            0x01, 0x01, 0x20, 0x80, 0x01, 0x01, 0x1F, 0x80, 0x01, 0x01, 0x1F, 0x80, 0x01, 0x01, 0x1F, 0x80,
            0x01, 0x01, 0x14, 0x80,
            0x09, 0x00, 0x00, 0x01, 0xE6, 0x4B, 0x00,                  // $8014 SAVE #0, [$4BE6]; EXIT
            0x00, 0x00, 0x00, 0x00, 0x00,                              // $801F EXIT (vectors 1–3)
            .. draw,                                                   // $8020
            0x2B, 0x01, 0x79, 0x7F, 0x00, 0x01, 0x80, 0x03, 0x5C, 0x12, 0x54, // HMENU [$7F79], #1, "WAIT"
            0x09, 0x00, 0x01, 0x01, 0xE6, 0x4B,                        // SAVE #1, [$4BE6]
            0x20, 0x00, 0x61,                                          // NEWECL 97
            0x00,
        ];
        byte[] indoor =
        [
            0x01, 0x01, 0x20, 0x80, 0x01, 0x01, 0x1F, 0x80, 0x01, 0x01, 0x1F, 0x80, 0x01, 0x01, 0x1F, 0x80,
            0x01, 0x01, 0x1F, 0x80,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, // $8014–$801F EXIT (vectors 1–4)
            0x12, 0x80, 0x03, 0x40, 0x11, 0xC5,                        // $8020 PRINTCLR "PAGE"
            0x2B, 0x01, 0x79, 0x7F, 0x00, 0x01, 0x80, 0x03, 0x5C, 0x12, 0x54, // HMENU [$7F79], #1, "WAIT"
            0x00,
        ];
        r.Game.Vm.Scripts = new WithTestScripts(r.Game.Vm.Scripts!, new() { [98] = outdoor, [97] = indoor });
        r.Game.Memory.Write(0x7EE1, 255);                  // a whole picture, not a head and body
    }

    /// <summary>
    /// The switch's rule draws no view from the outdoor mode to the 3D one either while DS:47FB is 0
    /// (<c>tpov_003c:36d6</c>–<c>:3706</c>: no LOADFILES since the area loop started), so what the window held
    /// stays: the outdoor script's big picture (PICTURE 121), its CLEARBOX blank or its PIC, under the 3D script's
    /// entry page and on the command line after it. The 3D view comes at the next routine that draws it (a turn:
    /// the view's 88 × 88 pixels and the position line's cells 17–38, alone over a big picture).
    /// </summary>
    [CotabStartMenuFlowTests.CotabDataFact]
    public void A_big_picture_stays_after_a_switch_to_a_3D_script_that_draws_no_view() => WindowStays(0);

    [CotabStartMenuFlowTests.CotabDataFact]
    public void A_clearbox_blank_stays_after_a_switch_to_a_3D_script_that_draws_no_view() => WindowStays(1);

    [CotabStartMenuFlowTests.CotabDataFact]
    public void A_picture_stays_after_a_switch_to_a_3D_script_that_draws_no_view() => WindowStays(2);

    /// <summary>The box of the outdoor mode with nothing in it (no big picture, CLEARBOX blank or PIC up: the state
    /// forced here, the kept 3D view dropped as a routine that draws the window does) stays too: the Client drew
    /// the new script's 3D view at once.</summary>
    [CotabStartMenuFlowTests.CotabDataFact]
    public void An_empty_box_stays_after_a_switch_to_a_3D_script_that_draws_no_view() => WindowStays(3);

    /// <summary>
    /// The same from an empty big-picture frame, against DOSBox-X (s127; `cotab_test_save.py GAME GAME/SAVE B --script 1
    /// --pos 7,13,2 --cell 0x4BF2=0 --cell 0x4BE6=0` with block 1 replaced by the outdoor script and block 97 the 3D
    /// one: Load, Begin, shot, Return, shot, Return, shot, Right, shot): the page alone (110 pixels, 0 in the
    /// window), then the party list over the frame's right half (1620 pixels in rows 1–15), then the view's box
    /// (3784) and the position line (196).
    /// </summary>
    [CotabStartMenuFlowTests.CotabDataFact]
    public void An_empty_big_picture_frame_gets_the_party_list_at_the_switchs_end_and_the_view_at_a_turn() => WindowStays(4);

    private static void WindowStays(int content)
    {
        var r = Start();
        try
        {
            var first = View(r);
            byte[] draw = content switch
            {
                0 => [0x0E, 0x00, 0x79],                   // PICTURE 121: the big picture
                1 => [0x3D],                               // CLEARBOX: the 3D layout, its box blank
                2 => [0x3D, 0x0E, 0x00, 0x01],             // CLEARBOX; PICTURE 1: a PIC in the box
                _ => [],
            };
            OutdoorAndIndoor(r, draw);
            Enter(r, 98, 2);
            Assert.IsType<ChoiceRequest>(r.Runner.Pending); // the outdoor script's menu
            if (content == 0)
                Assert.Equal((byte)121, r.Game.Memory.BigPictureShown?.Id);
            if (content == 3)
                r.Player.ViewDrawn();                      // the kept 3D view is gone from the window
            if (content == 4)
            {
                // The outdoor redraw with an empty store (tpov_0110:087a: the frame alone), as the program shows a
                // test save that starts outdoors in a script with no files (DOSBox-X s127).
                r.Game.Memory.BigPicture = 0xFF;
                CotabPictures.Draw(r.Game.Memory);
            }
            var old = Window(r);
            var oldView = View(r);
            Assert.True(Apart(first, oldView) > 1000);     // not script 1's view any more
            r.Game.Memory.FilesLoadedSinceSwitch = false;  // DS:47FB = 0: no LOADFILES since the loop's start
            Return(r);
            Assert.Null(r.Runner.Fault);
            Assert.Equal(97, r.Game.Vm.CurrentScript);
            Assert.Equal(4, r.Game.Memory.GameMode);
            Assert.IsType<ChoiceRequest>(r.Runner.Pending); // the 3D script's page; the switch drew no view
            Assert.Equal(0, Apart(oldView, View(r)));
            if (content == 0)
                Assert.Equal(0, Apart(old, Window(r)));
            Return(r);                                     // the switch ends: the command line, the window as it was
            Assert.Null(r.Runner.Fault);
            Assert.Equal(0, Apart(oldView, View(r)));
            if (content is 0 or 4)
            {
                // ... but for the party list the switch's end draws in mode 4 (tpov_00ed:0798), over the picture:
                // the headings at row 2, the six rows from row 4 and the cleared row after them, cells 17–38.
                var listed = Window(r);
                int inList = 0, elsewhere = 0;
                for (int y = 0; y < 120; y++)
                    for (int x = 0; x < 320; x++)
                        if (old[y * 320 + x] != listed[y * 320 + x])
                        {
                            if (x >= 17 * 8 && x < 39 * 8 && y + 8 >= 2 * 8 && y + 8 < 11 * 8)
                                inList++;
                            else
                                elsewhere++;
                        }
                Assert.Equal(0, elsewhere);
                Assert.True(inList > 1000, $"{inList}");
                if (content == 4)
                    Assert.Equal(1620, inList);            // DOSBox-X s127: the list over an empty big-picture frame
                old = listed;
            }
            Press(r, GameAction.TurnRight);                // a turn draws the view
            Wait(r);
            var turned = Window(r);
            int inBox = 0, outside = 0;
            for (int y = 0; y < 120; y++)
                for (int x = 0; x < 320; x++)
                    if (old[y * 320 + x] != turned[y * 320 + x])
                    {
                        if (x >= ViewX && x < ViewX + Size && y + 8 >= ViewY && y + 8 < ViewY + Size)
                            inBox++;
                        else if (y + 8 < 15 * 8 || x < 17 * 8 || x >= 39 * 8) // not the position line
                            outside++;
                    }
            Assert.True(inBox > 1000, $"{inBox}");
            if (content is 0 or 4)
                Assert.Equal(0, outside);
            // (DOSBox-X s127: 3784 pixels in the box and the line's 196; its test save loads no map or wall set, so
            // the view itself is not this rig's.)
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

    /// <summary>
    /// A set of several frames under a script's own $4CFF (s127; no shipped script has one): the menu wait's pass draws
    /// frame DS:7247 through the recolour and steps it on every pass (<c>tpov_0104:0522</c>–<c>:05ac</c>), so each
    /// frame is recoloured on its own passes only. DOSBox-X (3000 cycles; a test script SAVE #1, [$4CFF]; PICTURE
    /// #10; a press-Return HMENU; PIC 10 has three frames): light red pixels 3268 at PICTURE (frame 1), then 0.82 s
    /// apart 4168 (frame 1 again), 3241 (2), 3257 (3), 4885 (1), 4210 (2), 4231 (3), 5480 (1) …
    /// </summary>
    [Fact]
    public void A_set_of_several_frames_under_4CFF_shows_a_frame_a_pass_each_recoloured_on_its_own_passes()
    {
        var now = TimeSpan.FromSeconds(5);
        var rc = new CotabRecolouredPicture(10, new GoldBox.Core.Ecl.TurboPascalRandom(7)) { Stepped = true, Now = () => now };
        var frames = Enumerable.Range(0, 3).Select(k => GoldBox.Data.Dax.DaxPicture.Create(88, 88, 0, 0, [Enumerable.Repeat((byte)(k + 1), 88 * 88).ToArray()])).ToArray();
        int Red(int f) => rc.Draw(f, frames[f]).Items[0].Count(c => c == 12);
        Assert.Null(rc.PassFrame(3));                       // no menu yet: the caller's own frame
        rc.NextDraw();                                      // PICTURE's own draw: frame 1 once
        int first = Red(0);
        Assert.InRange(first, 1700, 2200);                  // a quarter of 7744
        rc.StartPasses(CotabEndGame.SpiritPassTime);
        Assert.Equal(0, rc.PassFrame(3));
        Assert.Equal(first, Red(0));
        var red = new int[3];
        red[0] = first;
        foreach (int f in new[] { 0, 1, 2, 0, 1, 2, 0 })    // pass 1 draws frame 1 again, then 2, 3, 1 …
        {
            now += CotabEndGame.SpiritPassTime;
            Assert.Equal(f, rc.PassFrame(3));
            for (int other = 0; other < 3; other++)
                if (other != f)
                    Assert.Equal(red[other], Red(other));   // the frames not drawn this pass stay as they were
            int grown = Red(f);
            Assert.True(grown > red[f] + 500, $"frame {f}: {red[f]} -> {grown}");
            Assert.Equal(grown, Red(f));
            red[f] = grown;
        }
        rc.Frozen = true;                                   // the menu's key
        now += CotabEndGame.SpiritPassTime * 5;
        Assert.Null(rc.PassFrame(3));                       // no more passes: the delays' frame from here
        Assert.Equal((0, 1), rc.TakeHandoff());             // frame 1 drawn last, the index on frame 2
        Assert.Null(rc.TakeHandoff());
        for (int f = 0; f < 3; f++)
            Assert.Equal(red[f], Red(f));                   // each frame keeps its own red, none grows
    }

    /// <summary>
    /// A later menu after the $4CFF menu's key (s137, DOSBox-X at 3000 cycles; save H = save B's code with script 51's
    /// press-Return HMENU twice: SAVE #1, [$4CFF]; PICTURE #10; HMENU; HMENU): the program keeps one index DS:7247, so
    /// the second menu's first pass draws the frame after the last pass's (0.04 s after the key's pass) and then steps
    /// by the delays (PIC 10: 0.20–0.24 s), the frames as the passes left them (5926, 5958, 6455 light red, unchanged
    /// for 25 s). The Client froze the last pass's frame and animated nothing.
    /// </summary>
    [Fact]
    public void A_later_menu_animates_the_recoloured_set_by_its_delays_from_the_passes_index()
    {
        var now = TimeSpan.FromSeconds(5);
        var rc = new CotabRecolouredPicture(10, new GoldBox.Core.Ecl.TurboPascalRandom(7)) { Stepped = true, Now = () => now };
        var frames = Enumerable.Range(0, 3).Select(k => GoldBox.Data.Dax.DaxPicture.Create(88, 88, 0, 0, [Enumerable.Repeat((byte)(k + 1), 88 * 88).ToArray()])).ToArray();
        int Red(int f) => rc.Draw(f, frames[f]).Items[0].Count(c => c == 12);
        rc.NextDraw();
        Red(0);
        rc.StartPasses(CotabEndGame.SpiritPassTime);
        for (int pass = 0; pass < 6; pass++)                // after PICTURE's draw: frame 1, 2, 3, 1, 2, 3
        {
            now += CotabEndGame.SpiritPassTime;
            Red(rc.PassFrame(3)!.Value);
        }
        Assert.Null(rc.TakeHandoff());                      // the passes still run
        rc.Frozen = true;
        var red = Enumerable.Range(0, 3).Select(Red).ToArray();
        Assert.Equal((2, 0), rc.TakeHandoff());             // frame 3 drawn last, the index back on frame 1

        var anim = new PictureAnimation();
        anim.Show("PIC 10");
        anim.Resume(2, 0);
        Assert.Equal(2, anim.Shown);                        // the last pass's frame stays between the menus
        var clock = TimeSpan.FromSeconds(100);
        anim.MenuOpened(clock);
        uint[] delays = [2, 2, 2];
        var seen = new List<int>();
        for (int tick = 0; tick < 60; tick++, clock += TimeSpan.FromMilliseconds(1000.0 / 60))
        {
            anim.Tick(clock, delays);
            if (seen.Count == 0 || seen[^1] != anim.Shown)
                seen.Add(anim.Shown);
        }
        Assert.Equal([0, 1, 2, 0, 1], seen);                // frame 1 at once, then on by the delays (0.22 s each)
        for (int f = 0; f < 3; f++)
            Assert.Equal(red[f], Red(f));                   // drawn as the passes left them
    }

    /// <summary>
    /// CALL $C01E moves the party and draws nothing: the window shows the old square until the script's CALL $2E10
    /// (s127, DOSBox-X at 3000 cycles against the Client on script 33's walk $8113, which runs CALL $C01E, DELAY,
    /// CALL $2E10, DELAY per square: the program's view changes 0.49–0.52 s after a turn and 0.91–0.92 s after a
    /// step's redraw, the Client's changed at the CALL $C01E, one DELAY early).
    /// </summary>
    [CotabStartMenuFlowTests.CotabDataFact]
    public void The_view_stays_after_a_scripts_step_until_its_redraw()
    {
        var r = Start();
        try
        {
            var m = r.Game.Memory;
            byte[] wait = [0x2B, 0x01, 0x79, 0x7F, 0x00, 0x01, 0x80, 0x03, 0x5C, 0x12, 0x54]; // HMENU [$7F79], #1, "WAIT"
            byte[] code = [.. wait, 0x2D, 0x01, 0x1E, 0xC0, .. wait, 0x2D, 0x01, 0x10, 0x2E, .. wait, 0x00];
            for (int i = 0; i < code.Length; i++)
                m.Write((ushort)(0x9D00 + i), code[i]);
            r.Game.Vm.Vectors[0] = 0x9D00;
            Press(r, GameAction.Forward);
            Wait(r);
            Assert.Null(r.Runner.Fault);
            var before = View(r);
            var (x, y) = (m.Position.X, m.Position.Y);
            Return(r);                                     // CALL $C01E, the second menu
            Assert.NotEqual((x, y), (m.Position.X, m.Position.Y));
            Assert.True(r.Player.ViewHeld);
            Assert.Equal(0, Apart(before, View(r)));       // the old square's view
            Return(r);                                     // CALL $2E10, the third menu
            Assert.False(r.Player.ViewHeld);
            Assert.True(Apart(before, View(r)) > 0);
        }
        finally
        {
            r.Runner.Dispose();
        }
    }
}
