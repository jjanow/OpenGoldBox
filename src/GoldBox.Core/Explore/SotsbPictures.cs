using GoldBox.Core.Ecl;

namespace GoldBox.Core.Explore;

/// <summary>
/// SotSB's picture stores and big-picture routines (docs/re/survey-sotsb.md section 11b; read s156): Curse's
/// (<see cref="CotabPictures"/>) on SotSB's DS bytes, with its own ids and tests. The state is the same
/// <see cref="EclMemory"/> fields: the PIC set's id DS:8A52 (<see cref="EclMemory.LoadedPicture"/>), the big picture's
/// id DS:8A58 (<see cref="EclMemory.BigPicture"/>), the redraw request DS:8DB6 (<see cref="EclMemory.BigPictureRedraw"/>),
/// plus SotSB's own DS:67EC (<see cref="EclMemory.BigPictureCovers"/>). Differences from Curse:
/// <list type="bullet">
/// <item>PICTURE <c>tpov_0050:08a8</c> sends ids from 0x70 (<see cref="FirstBig"/>; Curse 0x78) to the big-picture
/// routines; after the draw, 0x79 calls <c>tpov_00dd:0000</c> (an empty routine: no overland marker) and any other id
/// sets DS:67EC.</item>
/// <item>The view redraw <c>tpov_0174:0034</c> keeps the screen for PIC 9 (<see cref="KeepsScreen"/>; Curse 80) and
/// draws the big picture only while both $4BE6 and $4C38 are 0 (<see cref="Outdoors"/>).</item>
/// <item>The interface redraw <c>tpov_0151:3031</c> loads the camp's PIC 0x3B and the loot's PIC 0x3C (Curse 29 and 1);
/// mode 4 runs the view redraw (only while $4C38 = 0) after its layout, so outdoors the big picture is drawn again.</item>
/// <item>CLEARBOX <c>tpov_0050:318c</c> clears DS:67EC and draws the loaded set's first frame only outside the demo
/// (DS:67E9 = 0).</item>
/// </list>
/// </summary>
public static class SotsbPictures
{
    /// <summary>The first big-picture id (PICTURE v ≥ 0x70 goes to the big-picture routines, <c>tpov_0050:08f8</c>).</summary>
    public const byte FirstBig = 0x70;

    /// <summary>BIGPIC 121: after its draw PICTURE calls the empty <c>tpov_00dd:0000</c> and leaves DS:67EC alone.</summary>
    public const byte Overland = 0x79;

    /// <summary>PIC 9: while it is the loaded PIC the view redraw clears DS:8DB6 and mode 3's redraw is skipped.</summary>
    public const byte KeepsScreen = 9;

    /// <summary>The camp's PIC (<c>tpov_0151:3031</c> mode 2) and the loot's (mode 6).</summary>
    public const byte CampPicture = 0x3B, LootPicture = 0x3C;

    /// <summary>$4C38 (globals offset 0x270): with it set the view redraw takes the 3D branch and mode 3 / 4's redraw
    /// call is skipped; the same cell guards PROGRAM 9's EXIT.</summary>
    public const ushort GuardCell = 0x4C38;

    /// <summary>
    /// The PIC file's number for PIC <paramref name="id"/> (the loader <c>tpov_0178:00ec</c>, read s156): the disk byte
    /// DS:7420, except <c>PIC4</c> for ids 6, 0x3B, 0x3C, 0x42, 0x45, 0x47, 0x59 and <c>PIC5</c> for 1, 0x11, 0x1B, 0x4D
    /// (CS:00D5 "4", CS:00D7 "5"); <c>SPRIT</c> is always 1. DOSBox-X s156: the treasure page's PIC 0x3C from PIC4 on disk 1.
    /// </summary>
    public static int PicDisk(int id, int disk) => id switch
    {
        6 or 0x3B or 0x3C or 0x42 or 0x45 or 0x47 or 0x59 => 4,
        1 or 0x11 or 0x1B or 0x4D => 5,
        _ => disk,
    };

    /// <summary>True for SotSB's memory (the profile these routines belong to).</summary>
    public static bool Applies(EclMemory m) => m.Profile.Name == Ecl.Profiles.EclProfiles.Sotsb13Name;

    /// <summary>
    /// True for the memories whose picture rules are SotSB's: SotSB and Champions of Krynn v1.2 (read s221, cok12).
    /// CoK's PICTURE <c>tpov_003e:0914</c> sends ids from 0x70 to the big-picture load <c>tpov_0105:07ed</c> and draw
    /// <c>:085b</c>, then 0x79 calls the overland marker <c>tpov_0096:0005</c> and any other id sets DS:4B4E (SotSB's
    /// DS:67EC); its view redraw <c>tpov_0102:00ba</c> keeps the screen for PIC 9 (DS:6E00), draws the big picture while
    /// $4BE6 and $4C38 are 0 and else latches the sky (area 0x1FA / 0x1FC + 0xDC4); its interface redraw
    /// <c>tpov_00e6:2c17</c> loads the camp's PIC 0x3B (mode 2) and the loot's PIC 0x3C (mode 6) and skips mode 3's
    /// view redraw while PIC 9 is loaded or $4C38 ≠ 0. CoK's PIC files follow the disk byte (no fixed PIC4 / PIC5
    /// as <see cref="PicDisk"/>) and it has no Amiga port (<see cref="AmigaWord"/>). The overland marker is
    /// <see cref="CokOverland.MarkerCell"/>.
    /// </summary>
    public static bool Rules(EclMemory m) => Applies(m) || IsCok(m);

    /// <summary>True for Champions of Krynn's memory.</summary>
    /// <remarks>And Death Knights', whose picture handlers are Champions' but for <see cref="OverlandId"/> and the
    /// $4CF7 tests (<see cref="IsDkk"/>).</remarks>
    public static bool IsCok(EclMemory m) => Ecl.Profiles.EclProfiles.IsKrynn(m.Profile);

    /// <summary>True for Death Knights of Krynn's memory.</summary>
    public static bool IsDkk(EclMemory m) => m.Profile.Handlers == Ecl.Profiles.EclHandlerSet.Dkk;

    /// <summary>The overland's big picture: 0x79; Death Knights 0x70 (<c>tpov_00ef:00a6</c>).</summary>
    public static byte OverlandId(EclMemory m) => IsDkk(m) ? (byte)0x70 : Overland;

    /// <summary>Death Knights' $4CF7 (area offset 0x1F7): 1 on the overland map. It replaces <see cref="GuardCell"/> there:
    /// the view redraw takes the big picture only while it is 1 and $4BE6 is 0, mode 3 redraws the view only while it is 1
    /// (<c>tpov_00cf:2db0</c>) and leaves out the party list then (<c>:07a5</c>).</summary>
    public const ushort DkkOverlandCell = 0x4CF7;

    /// <summary>The game mode 3 screen is the bare overland map (no party list on it).</summary>
    private static bool MapScreen(EclMemory m) => IsDkk(m) ? m.Read(DkkOverlandCell) == 1 : m.Read(GuardCell) == 0;

    /// <summary>
    /// The view redraw <c>tpov_0174:0034</c>'s sky store (read s173, sotsb13): with the 3D view up (not
    /// <see cref="Outdoors"/>), DS:89D2 := the sky list at $4BFD, or $4BFE on an event byte ≥ 0x80, on every redraw;
    /// the backdrop <c>tpov_017e:017b</c> fills from DS:89D2, so a store into the cells between two redraws shows only
    /// at the second, as Curse's latch (<see cref="CotabBackdrop.LatchSky"/>; the index is kept in
    /// <see cref="EclMemory.SkyLatched"/>).
    /// </summary>
    public static void LatchSky(EclMemory m)
    {
        if (Rules(m) && !Outdoors(m))
            m.SkyLatched = (byte)m.Read((ushort)(m.SkyCell + (m.Position.EventByte >= 0x80 ? 1 : 0)));
    }

    /// <summary>The view redraw's outdoor test (<c>tpov_0174:005c</c>): $4BE6 (globals 0x1CC) and $4C38 (0x270) both 0.</summary>
    public static bool Outdoors(EclMemory m) => m.Read(m.Profile.Cells.ViewFlag) == 0 && MapScreen(m);

    /// <summary>
    /// The view redraw <c>tpov_0174:0034</c>: with PIC 9 loaded DS:8DB6 := 0; then, unless the party left the area
    /// (DS:67F5), outdoors (<see cref="Outdoors"/>) the big-picture draw <c>tpov_0178:0910</c> when DS:8DB6 ≠ 0, else
    /// the 3D view (<paramref name="draw3D"/>); last DS:8DB6 := 0.
    /// </summary>
    /// <returns>True when something was drawn (the big picture or the 3D view).</returns>
    /// <param name="bigDrawn">Called after the big picture is drawn (the Amiga port's track words, <see cref="AmigaWord"/>).</param>
    public static bool ViewRedraw(EclMemory m, bool leftArea, Action? draw3D, Action? bigDrawn = null)
    {
        if (m.LoadedPicture == KeepsScreen)
            m.BigPictureRedraw = false;
        if (leftArea)
            return false; // DS:67F5 ≠ 0: nothing, DS:8DB6 kept
        bool drawn = false;
        if (Outdoors(m))
        {
            if (m.BigPictureRedraw)
            {
                if (IsDkk(m))
                    CotabPictures.Load(m, OverlandId(m)); // tpov_00ef:00a6: BIGPIC 0x70 loaded unless it is the one up
                CotabPictures.Draw(m);
                bigDrawn?.Invoke();
                drawn = true;
            }
        }
        else
        {
            if (m.BigPictureShown is { } big)
                m.BigPictureShown = big with { ViewOver = true };
            LatchSky(m);
            draw3D?.Invoke();
            drawn = true;
        }
        m.BigPictureRedraw = false;
        return drawn;
    }

    /// <summary>
    /// Whether the interface redraw in <paramref name="mode"/> 3 or 4 goes on to the view redraw: not while $4C38 is set, nor in
    /// mode 3 with PIC 9 loaded (SotSB <c>tpov_0151:3031</c>, CoK <c>tpov_00e6:2c17</c>). Nothing is drawn in the box then: the
    /// script draws its picture again itself (docs/re/cok-ecl.md section 3.2). True for every other game.
    /// </summary>
    public static bool RedrawsView(EclMemory m, int mode) =>
        !Rules(m) || ((IsDkk(m) && mode != 3 || MapScreen(m)) && (mode != 3 || m.LoadedPicture != KeepsScreen));

    /// <summary>
    /// The interface redraw <c>tpov_0151:3031</c>: DS:8DB6 := 1, then by the mode DS:67E7: 3, the view redraw while PIC 9
    /// is not loaded and $4C38 = 0; 4, the 3D layout <c>root:1c69</c>, the view redraw while $4C38 = 0 (outdoors the big
    /// picture again), the party list and position line, DS:A4D2 := 0; 2 and 6 the layout and the camp's / loot's PIC;
    /// 8 and 1 the layout only while DS:A4B8 ≠ 0, the loaded set's first frame, the party list and the position line; 0
    /// <c>root:19d0</c>(1), the full-screen frame (read s173, sotsb13). DS:A4B8 is cleared by the shop
    /// <c>tpov_0079:0804</c> (mode 1) before its first redraw and set after it, and set by <c>tpov_0066:0060</c> (mode 8)
    /// and <c>tpov_006c:0c89</c>: only a venue's later redraws draw the layout again. The Client draws those screens
    /// (the venue's layout and picture, the full-screen frame, <c>Chrome.LineFrame</c>) from their state on every frame,
    /// so this redraw has nothing to add for them (rule (b) display).
    /// </summary>
    public static void InterfaceRedraw(EclMemory m, bool leftArea)
    {
        m.BigPictureRedraw = true;
        switch (m.GameMode)
        {
            case 3:
                if (RedrawsView(m, 3))
                    ViewRedraw(m, leftArea, null);
                return;
            case 4:
                m.BigPictureShown = null; // the layout root:1c69
                if (RedrawsView(m, 4))
                    ViewRedraw(m, leftArea, null);
                m.EntryLayoutDue = false; // DS:A4D2
                return;
            case 2:
                m.BigPictureShown = null;
                CotabPictures.PicLoaded(m, CampPicture);
                return;
            case 6:
                m.BigPictureShown = null;
                CotabPictures.PicLoaded(m, LootPicture);
                return;
            default:
                // 8 and 1: root:1c69 only while DS:A4B8 ≠ 0 (the venues' later redraws), the picture, the party list and
                // the position line; 0: root:19d0's frame (read s173). The Client's venue and frame screens draw these
                // from their state every frame: nothing to change here.
                return;
        }
    }

    /// <summary>
    /// The Amiga port's big-picture draw <c>h0:2fbba</c> sends word 19 when the loaded BIGPIC is 117 (0x75) and 20 when
    /// it is 118 (0x76): tracks 5 and 6 of <c>SECRET.MX</c> (docs/re/sound.md section 10.1); null for any other.
    /// </summary>
    public static int? AmigaWord(EclMemory m) => !Applies(m) ? null : m.BigPicture switch { 0x75 => 19, 0x76 => 20, _ => null };

    /// <summary>
    /// The big-picture part of PICTURE <c>tpov_0050:08a8</c> for v ≥ 0x70 with no head: the load <c>tpov_0178:08a2</c>
    /// (the PIC set freed, BIGPIC v read when DS:8A58 ≠ v), the draw <c>tpov_0178:0910</c>, then 0x79 calls the empty
    /// <c>tpov_00dd:0000</c> and any other id sets DS:67EC; DS:8DB6 := 0.
    /// </summary>
    public static void ShowBig(EclMemory m, byte v)
    {
        CotabPictures.Load(m, v);
        CotabPictures.Draw(m);
        if (v != OverlandId(m))
            m.BigPictureCovers = true;
        m.BigPictureRedraw = false;
    }

    /// <summary>
    /// CLEARBOX <c>tpov_0050:318c</c>: the PC + 1, DS:67EC := 0, the 3D layout <c>root:1c69</c> (the divider column 16
    /// and the gold view box), the party list <c>tpov_0151:07c4</c> (skipped in mode 3 with $4C38 = 0; DS:67EC is now
    /// clear), the position line <c>tpov_0151:316a</c> (skipped in mode 3), the loaded set's first frame at (3, 3)
    /// with flag 1 only while the demo flag DS:67E9 is clear (<c>tpov_0178:0000</c>: no recolour on SotSB), the
    /// position line again, then DS:A4D2 := 0 and DS:A4C4 := 1 (read s173: DS:A4D2 is the area
    /// loop's "redraw the interface" request, tested at <c>tpov_0050:3f05</c> / <c>:0e79</c> and cleared after it; DS:A4C4
    /// has no reader in the program, so nothing to model). Returns the loaded set whose first
    /// frame is drawn, or null.
    /// </summary>
    public static (string File, byte Id)? ClearBox(EclMemory m, bool demo)
    {
        m.BigPictureCovers = false;
        var pic = CotabPictures.ClearBox(m); // BigPictureShown := null, DS:A4D2 := 0, the loaded set
        return demo ? null : pic;
    }

    /// <summary>The party list draws <c>tpov_0151:07c4</c> / <c>:0987</c>: skipped in mode 3 with $4C38 = 0 and while
    /// DS:67EC is set.</summary>
    public static bool PartyListDrawn(EclMemory m) =>
        (m.GameMode != 3 || !MapScreen(m)) && !m.BigPictureCovers;

    /// <summary>The position line <c>tpov_0151:316a</c>: skipped in mode 3.</summary>
    public static bool PositionLineDrawn(EclMemory m) => m.GameMode != 3;
}
