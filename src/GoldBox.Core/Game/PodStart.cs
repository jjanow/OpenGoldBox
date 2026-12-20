using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>Which of PoD's two start-state routines (docs/re/pod-explore.md section 8).</summary>
public enum PodStartKind
{
    /// <summary><c>tpov_0079:01d1</c> (PoD): once, at start-up, before the title (facing 0).</summary>
    StartUp,
    /// <summary><c>tpov_0079:08a7</c> (PoD): after every area loop, before the start menu again (facing 2).</summary>
    Reset,
}

/// <summary>
/// Pools of Darkness's start values: the program's start-up <c>tpov_0079:01d1</c> and the new-game reset
/// <c>tpov_0079:08a7</c> (PoD; docs/re/pod-explore.md section 8). Both clear the global area DS:87F8 (then bytes 0x11 :=
/// 4, 0x15 := 0, 0x1F := 0, 0x21 := 1, 0x26 := 3, 0x38 := 10) and the script area DS:87FC, put the party at 7, 13
/// (facing 0 at start-up, 2 after a reset), empty the party list and set the program variables of <see cref="Writes"/>.
/// The start-up also allocates the heap blocks, loads <c>cursor</c> (the overland marker, DS:C5A1), <c>ITEMS</c>
/// (DS:94D6, 0x810 bytes), <c>ITEM0.DAX</c> (<c>tpov_0079:0024</c>, PoD) and <c>ZOUNDS.DAX</c> (<c>tpov_0079:0121</c>,
/// PoD), probes the mouse and sets the palette: those are the importer's and the host's (rule (b)).
/// Confirmed under emulation (<c>tools/scripts/pod_startup_oracle.py</c>, <c>PodStartOracleTests</c>).
/// </summary>
public static class PodStart
{
    // PoD tpov_0079:01d1 the start-up's start values (StartUp); PoD tpov_0079:08a7 the reset (Reset)
    // PoD tpov_0079:0a62 the unit's empty initialisation (nothing to port)

    /// <summary>The global-area bytes both routines set after clearing it (index, value).</summary>
    public static readonly (int Index, byte Value)[] Globals = [(0x26, 3), (0x21, 1), (0x15, 0), (0x38, 10), (0x11, 4), (0x1F, 0)];

    /// <summary>The party's square and facing after the routine (DS:A9F3–A9F5; DS:A9F6 / A9F7 cleared).</summary>
    public static (byte X, byte Y, byte Facing) Square(PodStartKind kind) => (7, 13, kind == PodStartKind.StartUp ? (byte)0 : (byte)2);

    /// <summary>
    /// The program variables the routine writes outside the global and script areas, as (DS offset, bytes), in DS
    /// order; the meanings known are in pod-explore.md section 8. <paramref name="mouse"/> is DS:C5C4 (a mouse was
    /// found), which makes the start-up set DS:C5C3 := 1 (the reset always does).
    /// </summary>
    public static IReadOnlyList<(ushort Address, byte[] Value)> Writes(PodStartKind kind, bool mouse = true)
    {
        bool start = kind == PodStartKind.StartUp;
        var w = new List<(ushort, byte[])>();
        void B(ushort a, byte v) => w.Add((a, [v]));
        void Z(ushort a, int n, byte v = 0) => w.Add((a, Enumerable.Repeat(v, n).ToArray()));
        // Both: the screen's row tables (root's dirty spans, rule (b)), cleared as by tpov_00ff:0000.
        Z(0x884E, 0xA8);
        Z(0x88F6, 0x150);
        Z(0x8A46, 0x150, 0xFF);
        Z(0x8B96, 0x150);
        w.Add((0x880A, [0x00, 0x80])); // the pending vector word := $8000
        B(0x880C, 4);  // game mode 4 (3D)
        B(0x880D, 0);  // previous game mode
        if (start)
            B(0x880E, 0); // the demo off
        B(0x880F, 0);
        if (start)
            B(0x8810, 1);
        B(0x8811, 0);  // a .PTY just loaded: no
        B(0x8812, 0);
        B(0x8814, 0);  // the party gone: no
        B(0x8815, 1);
        B(0x92A6, 1);
        if (start)
        {
            B(0x92AA, 1);
            B(0x92BF, 0);
            B(0x92C0, 0);
            B(0x92C1, 0);
            B(0x92CA, 0xFF);
        }
        B(0x94D4, 0);
        B(0x94D5, 0);
        if (start)
            Z(0x9CE6, 4);
        Z(0x9CEA, 4);
        Z(0x9CEE, 4);
        Z(0x9CF2, 4);  // the party list: empty
        B(0x9CFE, 0);  // a year carried: no
        if (start)
        {
            Z(0x9DA8, 12);
            Z(0x9DC0, 4);
            Z(0x9DC4, 0x130);
            Z(0xA7CA, 4); // the treasure pool's items: none
        }
        B(0xA9F2, 0);
        B(0xA9F3, 7);
        B(0xA9F4, 13);
        B(0xA9F5, Square(kind).Facing);
        B(0xA9F6, 0);
        B(0xA9F7, 0);
        Z(0xA9F8, 4);  // the wall set: none
        if (start)
        {
            Z(0xA9FC, 12);
            B(0xAA08, 0);
            Z(0xAA16, 0x1F);
            Z(0xAA35, 0x28);
            Z(0xAA5D, 0x24);
            Z(0xAA81, 0x42);
        }
        B(0xAAC3, 0);
        B(0xAACC, 0);
        B(0xAAD5, 0xFF);
        B(0xAAD6, 0xFF);
        if (start)
            Z(0xAAD7, 4);
        B(0xAADB, 0xFF);
        B(0xAADE, 0);
        B(0xAAE3, 1);
        B(0xAAE5, 1);
        if (start)
        {
            B(0xAB36, 10);
            B(0xAB37, 13);
            B(0xAB38, 15);
            B(0xAE64, 0); // FIX's flag
        }
        B(0xAE7D, 0);  // resting: no
        B(0xAE80, 0);
        B(0xAE86, 0);
        B(0xAE87, 0);
        B(0xAEE7, 0);
        B(0xAEE9, 0);
        B(0xAEF0, 1);
        B(0xB012, 0xDB);
        B(0xB013, 0xE8);
        B(0xC581, 0);
        B(0xC582, 0);
        B(0xC583, 0);
        B(0xC584, 0);
        B(0xC586, 0);
        B(0xC58A, 0);  // monsters present: no
        B(0xC58C, 0);
        B(0xC590, 0);
        B(0xC591, 0);  // the move mode: off
        if (!start)
            B(0xC593, 0);
        if (!start || mouse)
            B(0xC5C3, 1);
        B(0xC5C5, 0);
        if (start)
        {
            B(0xC612, 0);
            B(0xC613, 0);
            B(0xC614, 0);
            B(0xC615, 0);
            Z(0xC616, 8);
            Z(0xD92A, 0x21F6);
        }
        B(0xD924, 0);
        B(0xFB7A, 1);
        return w;
    }

    /// <summary>
    /// The routine's state on the game model: the global and script areas, the square, the modes, the wall set, the
    /// party list emptied and the VM flags the reset clears (DS:8811, 8814, C58A; the start-up also DS:880E, the demo,
    /// and the treasure items DS:A7CA). The reset's text-window clear (<c>tpov_0108:167d</c>, PoD) is the host's.
    /// </summary>
    public static void Apply(EclVm vm, PodStartKind kind)
    {
        var m = vm.Memory;
        var g = m.PodGlobals;
        g.Clear();
        foreach (var (i, v) in Globals)
            g[i] = v;
        m.LoadScriptBlock([]);
        var (x, y, f) = Square(kind);
        m.Position.X = x;
        m.Position.Y = y;
        m.Position.Facing = f;
        m.Position.WallAhead = 0;
        m.Position.EventByte = 0;
        m.PodWallSet = 0;
        m.PodA9F2 = 0;
        m.PodYearCarried = false; // DS:9CFE := 0 (tpov_0079:076c start-up, :0a4c reset)
        m.GameMode = 4;
        m.PreviousGameMode = 0;
        m.Party = new EclParty();
        vm.LoadingSave = false;
        vm.PodPartyGone = false;
        // DS:8814's other half: the wipe (DAMAGE, the after-combat step) also sets the run loop's stop, which PodAreaLoop.Ended
        // reads; left set, the next adventure's area loop ended at once and its Begin went back to an empty start menu (s211 G).
        vm.ExternalStop = false;
        vm.PodMonstersPresent = false;
        m.PodView.PictureShown = m.PodView.C586 = false; // DS:C584, C586
        m.PodView.OutdoorPictureUp = false;              // DS:880F
        if (kind == PodStartKind.StartUp)
        {
            vm.NewGameAlternate = false;
            vm.PodTreasureItems.Clear();
        }
    }
}
