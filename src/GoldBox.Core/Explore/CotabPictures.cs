using GoldBox.Core.Ecl;

namespace GoldBox.Core.Explore;

/// <summary>
/// The big picture the Curse screen shows (<see cref="EclMemory.BigPictureShown"/>): BIGPIC <paramref name="Id"/> of
/// disk <paramref name="Disk"/>, drawn at pixel (8, 8) inside the full window with the divider at row 16. Id 0xFF: the
/// store was empty when it was drawn (the frame alone).
/// </summary>
/// <param name="ViewOver">The 3D view was drawn over it since (<c>tpov_0116:0820</c>: the 88 × 88 view alone at
/// pixel (24, 24)), with the position line the command read and CALL $2E10 draw after it (<c>tpov_00ed:2b66</c>);
/// the picture's other cells stay (DOSBox-X s117, a test save whose vector 0 is PICTURE 120 in script 1).</param>
/// <param name="PartyListOver">The party list was drawn over it since (<c>tpov_00ed:0798</c> at the script switch's
/// end <c>tpov_003c:3741</c>, in any mode but 3): the headings at row 2 and each member's row from row 4 with cells
/// 17–38 cleared, one cleared row after the last (DOSBox-X s127: 1620 pixels of an empty big-picture frame).</param>
/// <param name="Placed">Gateway's pictures drawn since at their own places, over whatever was there
/// (<see cref="CotabPictures.DrawPlaced"/>); null: none.</param>
public readonly record struct BigPictureDraw(byte Id, int Disk, bool ViewOver = false, bool PartyListOver = false,
    IReadOnlyList<(byte Id, int Disk)>? Placed = null);

/// <summary>
/// Curse's two picture stores and its big-picture routines (docs/re/cotab-ecl.md section 5b; <c>tpov_0110</c>, <c>tpov_010d</c>):
/// the PIC set's id DS:72A4 (<see cref="EclMemory.LoadedPicture"/>), the big picture's id DS:72AA
/// (<see cref="EclMemory.BigPicture"/>), the redraw request DS:759A (<see cref="EclMemory.BigPictureRedraw"/>). What is
/// on the screen is <see cref="EclMemory.BigPictureShown"/>, which the Client draws.
/// </summary>
public static class CotabPictures
{
    /// <summary>The overland map, BIGPIC 121 (LOADFILES, COMBAT outdoors, Load).</summary>
    public const byte Overland = 0x79;

    /// <summary>PIC 80 (<c>PIC1</c> block 80): while it is the loaded PIC the outdoor redraws leave the screen alone.</summary>
    public const byte KeepsScreen = 0x50;

    /// <summary>The first big-picture id (PICTURE v ≥ 0x78 goes to the big-picture routines).</summary>
    public const byte FirstBig = 0x78;

    /// <summary>True for Curse's memory (the profile these routines belong to).</summary>
    public static bool Applies(EclMemory m) => Ecl.Profiles.EclProfiles.IsCurse(m.Profile);

    /// <summary>
    /// The PIC loader <c>tpov_0110:0103</c>'s id store: a load of <paramref name="id"/> (not 0xFF, which loads nothing)
    /// frees the set first (<c>:0556</c>) and keeps the id in DS:72A4.
    /// </summary>
    public static void PicLoaded(EclMemory m, byte id, string name = PicFile)
    {
        // tpov_0110:0103: nothing when the name and id are the loaded ones, or for id 0xFF; else the set is freed
        // (:0556), DS:7292 := name, DS:72A4 := id (also when the block turns out missing).
        if (id == 0xFF || (id == m.LoadedPicture && name == m.LoadedPictureName))
            return;
        m.LoadedPictureName = name;
        m.LoadedPicture = id;
        m.LoadedPictureFirstFrameOnly = FirstFrameOnly(m, name);
    }

    /// <summary>The set name the loader keeps to one frame with animation off (<c>tpov_0110:01ab</c>, CS:00EA).</summary>
    public const string FinalFile = "FINAL";

    /// <summary>
    /// <c>tpov_0110:0103</c> with DS:4FD8 = 0 (<see cref="EclMemory.CotabAnimationOn"/>): a set named <c>PIC</c> or
    /// <c>FINAL</c> (CS:00E6, CS:00EA) is loaded with its count byte 1, so only its first frame is drawn. With animation
    /// on the loader also clears row 24 and shows its loading message there (CS:00D0) until the read is done, a
    /// disk-time message the Client does not copy (s126 (b)).
    /// </summary>
    public static bool FirstFrameOnly(EclMemory m, string name) => m.CotabAnimationOn == 0 && name is PicFile or FinalFile;

    /// <summary>The frame delays of a set as the loader leaves them: the first only when <paramref name="firstOnly"/>.</summary>
    public static IReadOnlyList<T> LoadedFrames<T>(IReadOnlyList<T> frames, bool firstOnly) =>
        firstOnly && frames.Count > 1 ? [frames[0]] : frames;

    /// <summary>The free <c>tpov_0110:0556</c> on any set: DS:7292 := "" and DS:72A4 := 0xFF.</summary>
    public static void Freed(EclMemory m)
    {
        m.LoadedPictureName = "";
        m.LoadedPicture = 0xFF;
        m.LoadedPictureFirstFrameOnly = false;
    }

    /// <summary>The PIC sets' file name <c>PIC</c> (PICTURE, the camp's and the loot's PICs).</summary>
    public const string PicFile = "PIC";

    /// <summary>The encounter sprites' file name <c>SPRIT</c> (<c>tpov_004c:0576</c>).</summary>
    public const string SpriteFile = "SPRIT";

    /// <summary>The camp's PIC (<c>tpov_00ed:2a29</c> mode 2) and the loot's (mode 6).</summary>
    public const byte CampPicture = 0x1D, LootPicture = 1;

    /// <summary>
    /// The camp menu <c>tpov_009d:242b</c>'s start: the loaded set's name DS:7292 kept in DS:729B and its id DS:72A4 in
    /// DS:72A5 (returned), DS:4FD3 := 2 and the redraw <c>tpov_00ed:2a29</c> (mode 2: PIC 29 loaded).
    /// </summary>
    public static (string Name, byte Id) CampEnter(EclMemory m)
    {
        var kept = (m.LoadedPictureName, m.LoadedPicture);
        PicLoaded(m, CampPicture);
        return kept;
    }

    /// <summary>
    /// The camp menu's end (<c>tpov_009d:25af</c>–<c>:25e4</c>): when the kept name's first three characters are
    /// <c>PIC</c> (constant <c>:2427</c>), that set is loaded back (<c>tpov_0110:0103</c> with DS:729B and DS:72A5);
    /// a kept id 0xFF loads nothing. Any other set (a sprite, the head / body, none) is not: DS:72A4 stays 29.
    /// </summary>
    public static void CampLeave(EclMemory m, (string Name, byte Id) kept)
    {
        if (kept.Name.Length >= 3 && kept.Name[..3] == PicFile)
            PicLoaded(m, kept.Id, kept.Name);
    }

    /// <summary>
    /// The big-picture load <c>tpov_0110:080c(n)</c>: the PIC set is freed (DS:72A4 := 0xFF), then BIGPIC n of the
    /// current disk is read only when DS:72AA ≠ n (DS:72AA := n). Nothing is drawn.
    /// </summary>
    public static void Load(EclMemory m, byte n)
    {
        Freed(m); // tpov_0110:0556
        if (m.BigPicture == n)
            return;
        m.BigPicture = n;
        m.BigPictureDisk = m.Disk; // BIGPIC<DS:5C08>
    }

    /// <summary>The fight's start <c>tpov_005d:1c3b</c> frees the big picture (DS:72AA := 0xFF, OVR <c>:1c6e</c>).</summary>
    public static void FreeForFight(EclMemory m) => m.BigPicture = 0xFF;

    /// <summary>
    /// The big-picture draw <c>tpov_0110:087a</c>: the full window with the divider at row 16 (<c>root:1582</c>) and
    /// the store's picture at cell (1, 1); an empty store draws the frame alone.
    /// </summary>
    public static void Draw(EclMemory m) =>
        m.BigPictureShown = new BigPictureDraw(m.BigPicture, m.BigPicture == 0xFF ? 0 : m.BigPictureDisk);

    /// <summary>Gateway's cell that makes the next big picture one at its own place (1; cleared by it).</summary>
    public const ushort GtsfPlacedCell = 0x4CF8;

    /// <summary>Gateway's cell that keeps the 3D view undrawn while it is not 0 (the maze of scripts 27 and 28).</summary>
    public const ushort GtsfNoViewCell = 0x4D01;

    /// <summary>
    /// True while Gateway's view is the overland's tiles (<c>tpov_0123:0ae6</c> with $4BE6 = 0): 11 x 11 squares of the map in
    /// memory, each the tile its plane 0 byte names. The scripts of Curse's outdoors have a big picture there; Gateway has none, so
    /// its redraws, layouts and game mode are the 3D view's.
    /// </summary>
    public static bool TileMap(EclMemory m) =>
        Ecl.Profiles.EclProfiles.IsGtsf(m.Profile) && m.Read(m.Profile.Cells.ViewFlag) == 0;

    /// <summary>
    /// Gateway's cell with the passage of the face ahead (0 closed, 1 open, 2 and 3 doors), stored with every new read of the wall
    /// ahead (<c>tpov_0123:0000</c>). Its overland script cancels a step while it is 0.
    /// </summary>
    public const ushort GtsfWayAheadCell = 0x4CF6;

    /// <summary>True while Gateway's view refresh draws no 3D view (<c>tpov_011b:00be</c>).</summary>
    public static bool GtsfViewOff(EclMemory m) =>
        Ecl.Profiles.EclProfiles.IsGtsf(m.Profile) && m.Cells4900[GtsfNoViewCell - 0x4B00] != 0;

    /// <summary>
    /// Gateway's big picture <c>tpov_011e:08fb</c> with <see cref="GtsfPlacedCell"/> = 1: picture <paramref name="n"/> at the
    /// place its header names, over whatever the screen holds and with no frame; the cell := 0. False: the cell is not 1, the
    /// picture goes into the frame as Curse's.
    /// </summary>
    public static bool DrawPlaced(EclMemory m, byte n)
    {
        if (!Ecl.Profiles.EclProfiles.IsGtsf(m.Profile) || m.Cells4900[GtsfPlacedCell - 0x4B00] != 1)
            return false;
        Freed(m); // tpov_0040:096c frees the PIC set first
        m.Cells4900[GtsfPlacedCell - 0x4B00] = 0;
        var under = m.BigPictureShown ?? new BigPictureDraw(0xFF, 0);
        m.BigPictureShown = under with { Placed = [.. under.Placed ?? [], (n, m.Disk)] };
        return true;
    }

    /// <summary>
    /// The party list draw <c>tpov_00ed:0798</c> at the script switch's end (<c>tpov_003c:3739</c>–<c>:3741</c>, on the
    /// restored current character): nothing in mode 3 (DS:4FD3), else the list over whatever the screen holds. Over
    /// the 3D layout it is the list drawn again; a big picture left up by a switch whose rule drew no view gets the
    /// list over its right half (<see cref="BigPictureDraw.PartyListOver"/>).
    /// </summary>
    public static void SwitchEndPartyList(EclMemory m)
    {
        if (m.GameMode != 3 && m.BigPictureShown is { PartyListOver: false } big)
            m.BigPictureShown = big with { PartyListOver = true };
    }

    /// <summary>
    /// The view redraw <c>tpov_010d:00ba</c>: with PIC 80 loaded DS:759A := 0; then, unless the party left the area
    /// (DS:4FE0), outdoors ($4BE6 = 0) the big-picture draw when DS:759A ≠ 0, in 3D the view
    /// (<paramref name="draw3D"/>, <c>tpov_0116:0820</c>); last DS:759A := 0.
    /// </summary>
    /// <returns>True when something was drawn (the big picture or the 3D view).</returns>
    public static bool ViewRedraw(EclMemory m, bool outdoors, bool leftArea, Action? draw3D)
    {
        outdoors &= !TileMap(m);
        if (m.LoadedPicture == KeepsScreen)
            m.BigPictureRedraw = false;
        bool drawn = false;
        if (!leftArea)
        {
            if (outdoors)
            {
                if (m.BigPictureRedraw)
                {
                    Draw(m);
                    drawn = true;
                }
            }
            else if (!GtsfViewOff(m))
            {
                // tpov_0116:0820 draws the view's 88 × 88 pixels and nothing else: a big picture stays around it.
                if (m.BigPictureShown is { } big)
                    m.BigPictureShown = big with { ViewOver = true };
                draw3D?.Invoke();
                drawn = true;
            }
        }
        m.BigPictureRedraw = false;
        return drawn;
    }

    /// <summary>
    /// The redraw's mode 1 (<c>tpov_00ed:2a29</c>, the shop and temple): with PIC 80 loaded (the towns of scripts 80 and 81)
    /// its first frame at (3, 3), else the last head + body. COMBAT's last redraw then leaves the screen alone in mode 3, so
    /// the town's picture stays up after the venue too.
    /// </summary>
    public static bool VenueShowsPicture(EclMemory m) => Applies(m) && m.LoadedPicture == KeepsScreen;

    /// <summary>
    /// The redraw <c>tpov_00ed:2a29</c>'s outdoor mode (DS:4FD3 = 3): DS:759A := 1, then the view redraw only while
    /// DS:72A4 ≠ 0x50. Other modes draw their own layout (the 3D one, the camp's): no big picture stays on the screen;
    /// mode 2 loads the camp's PIC 29 and mode 6 the loot's PIC 1 (DS:72A4).
    /// </summary>
    public static void InterfaceRedraw(EclMemory m, bool outdoors, bool leftArea)
    {
        m.BigPictureRedraw = true;
        if (m.GameMode == 3)
        {
            if (m.LoadedPicture != KeepsScreen)
                ViewRedraw(m, outdoors, leftArea, null);
            return;
        }
        m.BigPictureShown = null;
        if (m.GameMode == 4)
        {
            // Mode 4: the 3D layout root:1466, the view redraw tpov_010d:00ba (DS:759A := 0 unless DS:4FE0), the party
            // list and the position line, then DS:8B88 := 0 (tpov_00ed:2afa).
            if (!leftArea)
                m.BigPictureRedraw = false;
            m.EntryLayoutDue = false;
        }
        if (m.GameMode == 2)
            PicLoaded(m, CampPicture); // the camp's PIC 0x1D (tpov_0110:0103 into DS:7246, not drawn here)
        else if (m.GameMode == 6)
            PicLoaded(m, LootPicture); // the loot's PIC 1
    }

    /// <summary>
    /// CLEARBOX <c>tpov_003c:2d38</c> (Curse's own; PoR's blanks the picture window): the script PC + 1, the 3D layout
    /// <c>root:1466</c> (rows 1–22 cleared, the frame, column 16, divider row 16 and the gold view box), the party list
    /// <c>tpov_00ed:0798</c> and the position line <c>:2b66</c> (both skipped while DS:4FD3 = 3), the loaded set's first
    /// frame at cell (3, 3) (<c>tpov_0110:000a</c> on DS:7246; nothing when the set was freed: <c>:0556</c> zeroes it, so
    /// after a big picture none), the position line again, then DS:8B88 := 0 (the loop's "layout owed" byte, <see cref="EclMemory.EntryLayoutDue"/>) and DS:8B7A := 1 (four writes in the program, no read: nothing to port). So no
    /// big picture stays on the screen: <see cref="EclMemory.BigPictureShown"/> := null. Returns the loaded set whose
    /// first frame goes to (3, 3), a PIC or an encounter sprite set (<see cref="SpriteFile"/>): the frame draw takes
    /// whatever DS:7246 holds (<see cref="FrameDraw"/>, flag 1); null when none is loaded.
    /// </summary>
    public static (string File, byte Id)? ClearBox(EclMemory m)
    {
        m.BigPictureShown = null;
        m.EntryLayoutDue = false; // DS:8B88 := 0 (DS:8B7A := 1 has no reader in the program)
        return m.LoadedPicture != 0xFF && m.LoadedPictureName is PicFile or SpriteFile
            ? (m.LoadedPictureName, m.LoadedPicture)
            : null;
    }

    /// <summary>What the frame draw <c>tpov_0110:000a</c> calls, in order.</summary>
    public enum FrameDrawCall
    {
        /// <summary><c>root:3347(frame, row, column)</c>: the plain copy to the screen.</summary>
        Copy,
        /// <summary><c>root:3853(frame, 1, 0, DS:0AAA, DS:0A9A)</c>: the spirit's recolour, in place (<see cref="Game.CotabRecolour"/>).</summary>
        Recolour,
        /// <summary><c>root:2c23(DS:5002, frame, 0, 0, row, column)</c>: the unmasked draw into the screen buffer, in text cells.</summary>
        Picture,
        /// <summary><c>root:3548</c>: the buffer's changed rows to the screen.</summary>
        Blit,
    }

    /// <summary>One call of <see cref="FrameDraw"/>; <paramref name="Row"/> / <paramref name="Column"/> are the words pushed (0 where the call takes none).</summary>
    public readonly record struct FrameDrawStep(FrameDrawCall Call, ushort Row, ushort Column);

    /// <summary>
    /// The picture frame draw <c>tpov_0110:000a(column, row, flag, frame)</c>, whole: nothing for a nil frame pointer
    /// (<paramref name="frame"/> false); with $4CFF (<paramref name="cell4CFF"/>, area word 0x3FE) = 0 and
    /// <paramref name="flag"/> = 0 the plain copy at (row, column); else the recolour while $4CFF ≠ 0, the unmasked
    /// buffer draw at (row − 1, column − 1) (16-bit) and the blit. The frame is whatever the pointer holds (a PIC's or
    /// a sprite set's first frame), drawn at its own size with its top-left at that cell: the draw <c>root:47ba</c>
    /// reads the frame's height and width words only and clips at the buffer's edges. Equal to the program on 600
    /// emulated calls (<c>cotab_framedraw_oracle.py</c>).
    /// </summary>
    public static IReadOnlyList<FrameDrawStep> FrameDraw(bool frame, ushort cell4CFF, byte flag, ushort column, ushort row)
    {
        if (!frame)
            return [];
        if (cell4CFF == 0 && flag == 0)
            return [new(FrameDrawCall.Copy, row, column)];
        var calls = new List<FrameDrawStep>(3);
        if (cell4CFF != 0)
            calls.Add(new(FrameDrawCall.Recolour, 0, 0));
        calls.Add(new(FrameDrawCall.Picture, (ushort)(row - 1), (ushort)(column - 1)));
        calls.Add(new(FrameDrawCall.Blit, 0, 0));
        return calls;
    }

    /// <summary>
    /// The overland marker's state (<c>tpov_0104:03d8</c>): it blinks in the horizontal menu while DS:4FD3 = 3,
    /// DS:72AA = 0x79 and DS:72A4 ≠ 0x50.
    /// </summary>
    public static bool MarkerBlinks(EclMemory m) =>
        Applies(m) && m.GameMode == 3 && m.BigPicture == Overland && m.LoadedPicture != KeepsScreen;

    /// <summary>
    /// The marker's cell column and row (<c>tpov_0109:0005</c>): DS:0A4A[$4CA1] and DS:0A6A[$4CA1]
    /// (<paramref name="columns"/> / <paramref name="rows"/>, 32 entries each), or null when the index is past them.
    /// </summary>
    public static (int Column, int Row)? MarkerCell(EclMemory m, IReadOnlyList<int> columns, IReadOnlyList<int> rows)
    {
        int i = m.Read(MarkerIndexCell);
        return i < columns.Count && i < rows.Count ? (columns[i], rows[i]) : null;
    }

    /// <summary>$4CA1 (area word 0x342): the overland location the marker stands on (scripts 80 and 81 set it).</summary>
    public const ushort MarkerIndexCell = 0x4CA1;

    /// <summary>
    /// Whether the marker is drawn <paramref name="hundredths"/> after the menu's start (<c>tpov_0104:03d8</c>: drawn
    /// and erased at once before the loop, then drawn at 30 and erased at 80, every 80 hundredths: on 50, off 30).
    /// </summary>
    public static bool MarkerOn(long hundredths) => hundredths >= 30 && (hundredths - 30) % 80 < 50;
}
