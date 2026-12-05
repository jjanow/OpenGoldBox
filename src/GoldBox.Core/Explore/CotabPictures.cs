using GoldBox.Core.Ecl;

namespace GoldBox.Core.Explore;

/// <summary>
/// The big picture the Curse screen shows (<see cref="EclMemory.BigPictureShown"/>): BIGPIC <paramref name="Id"/> of
/// disk <paramref name="Disk"/>, drawn at pixel (8, 8) inside the full window with the divider at row 16. Id 0xFF: the
/// store was empty when it was drawn (the frame alone).
/// </summary>
public readonly record struct BigPictureDraw(byte Id, int Disk);

/// <summary>
/// Curse's two picture stores and its big-picture routines (docs/re/cotab-ecl.md §5b; <c>tpov_0110</c>, <c>tpov_010d</c>):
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
    public static bool Applies(EclMemory m) => m.Profile.Name == Ecl.Profiles.EclProfiles.Cotab13Name;

    /// <summary>
    /// The PIC loader <c>tpov_0110:0103</c>'s id store: a load of <paramref name="id"/> (not 0xFF, which loads nothing)
    /// frees the set first (<c>:0556</c>) and keeps the id in DS:72A4.
    /// </summary>
    public static void PicLoaded(EclMemory m, byte id)
    {
        if (id != 0xFF)
            m.LoadedPicture = id;
    }

    /// <summary>
    /// The big-picture load <c>tpov_0110:080c(n)</c>: the PIC set is freed (DS:72A4 := 0xFF), then BIGPIC n of the
    /// current disk is read only when DS:72AA ≠ n (DS:72AA := n). Nothing is drawn.
    /// </summary>
    public static void Load(EclMemory m, byte n)
    {
        m.LoadedPicture = 0xFF; // tpov_0110:0556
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

    /// <summary>
    /// The view redraw <c>tpov_010d:00ba</c>: with PIC 80 loaded DS:759A := 0; then, unless the party left the area
    /// (DS:4FE0), outdoors ($4BE6 = 0) the big-picture draw when DS:759A ≠ 0, in 3D the view
    /// (<paramref name="draw3D"/>, <c>tpov_0116:0820</c>); last DS:759A := 0.
    /// </summary>
    /// <returns>True when something was drawn (the big picture or the 3D view).</returns>
    public static bool ViewRedraw(EclMemory m, bool outdoors, bool leftArea, Action? draw3D)
    {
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
            else
            {
                m.BigPictureShown = null; // the 3D view drawn (the layout's other cells: see cotab-ecl.md §5b [?])
                draw3D?.Invoke();
                drawn = true;
            }
        }
        m.BigPictureRedraw = false;
        return drawn;
    }

    /// <summary>
    /// The redraw <c>tpov_00ed:2a29</c>'s outdoor mode (DS:4FD3 = 3): DS:759A := 1, then the view redraw only while
    /// DS:72A4 ≠ 0x50. Other modes draw their own layout (the 3D one, the camp's): no big picture stays on the screen.
    /// </summary>
    public static void InterfaceRedraw(EclMemory m, bool outdoors, bool leftArea)
    {
        m.BigPictureRedraw = true;
        if (m.GameMode == 3)
        {
            if (m.LoadedPicture != KeepsScreen)
                ViewRedraw(m, outdoors, leftArea, null);
        }
        else
            m.BigPictureShown = null;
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
