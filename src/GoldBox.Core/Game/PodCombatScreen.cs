using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The drawing calls of PoD's combat view (unit <c>tpov_0135</c>, docs/re/pod-combat-ai.md section 22), in the order
/// the program makes them. Pictures are named by the data-segment offset of their far pointer: the tile sheet DS:9DC0,
/// the square pictures DS:9DC4 + 8·i, the downed frames DS:9E74 / DS:9E78.
/// </summary>
public interface IPodScreenHost
{
    /// <summary>Root 0000:23f4(screen DS:8836, picture, mode, index, row · 3, column · 3): a picture drawn on the view.</summary>
    void Blit(int picture, byte mode, byte index, int row3, int col3);
    /// <summary>Root 0000:24f0, the same arguments: a picture drawn over the view (the downed frames).</summary>
    void BlitOver(int picture, byte mode, byte index, int row3, int col3);
    /// <summary>PoD <c>tpov_013e:04b3</c>(icon, mode, facing, screen row, screen column): a creature's icon (0x1C: the
    /// cursor).</summary>
    void Icon(byte icon, byte mode, byte facing, byte row, byte col);
    /// <summary>Root 0000:2d2d: the drawn view shown.</summary>
    void Flush();
    /// <summary>Root 0000:76ac(n): a pause.</summary>
    void Delay(int n);
    /// <summary>Root 0000:5a00(the word at DS:3DF4): the downed sound starts.</summary>
    void DownedSound();
    /// <summary>Root 0000:550a: the sound ends.</summary>
    void SoundEnd();
}

/// <summary>
/// PoD's combat view and square routines (unit <c>tpov_0135</c>; docs/re/pod-combat-ai.md section 22) on a
/// <see cref="CombatMap"/> with PoD's rules: the 7 × 7 view from the arena's origin (+2 / +3), the cursor (+4 drawn,
/// +5 its icon size), the slots' screen offsets DS:A014 / DS:A05C (<see cref="ScreenX"/>, <see cref="ScreenY"/>), the
/// body list DS:A6A0 + 7k (<see cref="CombatMap.Bodies"/>) and the cloud list DS:AE5D (<see cref="CombatMap.PodClouds"/>).
/// Confirmed by <c>tools/scripts/pod_combat_view_oracle.py</c> (PodCombatViewProgramTests).
/// </summary>
public sealed class PodCombatScreen(CombatMap map, Func<EclCharacter, CombatRecord> combat, IPodScreenHost host)
{
    /// <summary>The DS offset of the tile sheet's far pointer.</summary>
    public const int Tiles = 0x9DC0;
    /// <summary>The DS offset of square picture <c>i</c>'s far pointer: DS:9DC4 + 8·i.</summary>
    public static int SquarePicture(int i) => (ushort)(0x9DC4 + 8 * i);
    /// <summary>The DS offsets of the two downed frames' far pointers.</summary>
    public const int DownedFrame0 = 0x9E74, DownedFrame1 = 0x9E78;
    /// <summary>The cursor's icon.</summary>
    public const byte CursorIcon = 0x1C;
    /// <summary>Record +0x19C: the creature's combat icon; +0x131: its icon size (AND 0x7F); +0x1ED: its status; +0x1EE: in play.</summary>
    public const int IconField = 0x19C, SizeField = 0x131, StatusField = 0x1ED, InPlayField = 0x1EE;

    public CombatMap Map { get; } = map;
    /// <summary>DS:A014 + slot: the slot's screen column (its x − the view's x).</summary>
    public byte[] ScreenX { get; } = new byte[CombatMap.MaxSlots + 1];
    /// <summary>DS:A05C + slot: the slot's screen row (its y − the view's y).</summary>
    public byte[] ScreenY { get; } = new byte[CombatMap.MaxSlots + 1];
    /// <summary>DS:880C: the game mode (5 in a fight).</summary>
    public byte GameMode { get; set; } = 5;
    /// <summary>DS:AEF0: the view is drawn.</summary>
    public bool Drawing { get; set; } = true;

    private CombatArena Arena => Map.Arena;
    private sbyte OriginX => (sbyte)Arena.Bytes[2];
    private sbyte OriginY => (sbyte)Arena.Bytes[3];

    // ---- slots (PoD tpov_0135:0d1a, :0ca2, :0cca, :0cf2) ----------------------------------------------------------

    /// <summary>The size byte of slot <paramref name="s"/> (DS:9EF4 + 4s; slot 0's is the slot count).</summary>
    private int SizeOf(int s) => s == 0 ? Map.SlotCount : Map.SlotSize(s);

    private void SetSizeOf(int s, int v)
    {
        if (s == 0)
            Map.SlotCount = (byte)v;
        else
            Map.SetSlotSize(s, (byte)v);
    }

    private (byte X, byte Y) Square(int s)
    {
        var (x, y) = Map.SlotPosition(s);
        return ((byte)x, (byte)y);
    }

    private byte Facing(EclCharacter c) => combat(c)[CombatRecord.Facing];

    // ---- the view ----------------------------------------------------------------------------------------------

    /// <summary>PoD <c>tpov_0135:04f4</c>: the slot map rebuilt (<see cref="CombatMap.Rebuild"/>) and every sized slot's
    /// screen offsets (its square − the view origin).</summary>
    public void RebuildSlotMap()
    {
        Map.Rebuild();
        for (int s = 1; s <= Map.SlotCount; s++)
            if (Map.SlotSize(s) != 0)
                Offsets(s);
    }

    /// <summary>PoD <c>tpov_0135:006a</c>: every slot's screen offsets, sized or not.</summary>
    public void ScreenOffsets()
    {
        for (int s = 1; s <= Map.SlotCount; s++)
            Offsets(s);
    }

    private void Offsets(int s)
    {
        var (x, y) = Square(s);
        ScreenX[s] = (byte)(x - Arena.Bytes[2]);
        ScreenY[s] = (byte)(y - Arena.Bytes[3]);
    }

    /// <summary>PoD <c>tpov_0135:0805</c>(all, creature): its icon in view (<see cref="PodCombatView.IconInView"/>, the
    /// cells by <see cref="CombatMap.IconCell"/>).</summary>
    public bool IconInView(bool all, EclCharacter c)
    {
        int s = Map.Slot(c);
        int size = SizeOf(s);
        if (size == 0)
            return false;
        bool r = true;
        for (int k = 0; k < Map.IconCells; k++)
        {
            if (!Map.IconCell(size, k, out int dx, out int dy))
                continue;
            if (!PodCombatView.InView((sbyte)ScreenY[s] + dy, (sbyte)ScreenX[s] + dx))
            {
                r = false;
                if (all)
                    return false;
            }
            else
            {
                r = true;
                if (!all)
                    return true;
            }
        }
        return r;
    }

    private void DrawIcon(int s, EclCharacter c, byte mode, byte facing) =>
        host.Icon(c.Record[IconField], mode, facing, ScreenY[s], ScreenX[s]);

    /// <summary>
    /// PoD <c>tpov_0135:010a</c>(y, x, row, column), one square's tile: the terrain (0 or above 0x45: 0x15) and its tile
    /// byte (terrain byte 3). A terrain outside the cloud and body set {0x1B..0x1F} (CS:00EA) is its tile alone; else the
    /// ground under it (<see cref="CombatMap.GroundPod"/>; for 0x1E / 0x1F the last body of the list lying there, when
    /// there are bodies), clamped the same, drawn with the square picture (tile + 0x0D) over it (mode 1).
    /// </summary>
    public void Tile(int y, int x, int row, int col)
    {
        int r3 = (sbyte)(byte)row * 3, c3 = (sbyte)(byte)col * 3;
        sbyte sx = (sbyte)(byte)x, sy = (sbyte)(byte)y;
        byte t = CombatArena.InArena(sx, sy) ? Arena[sx, sy] : (byte)0;
        if (t > 0x45 || t == 0)
            t = 0x15;
        byte tile = Map.Tables.Tile(t);
        if (t is < 0x1B or > 0x1F)
        {
            host.Blit(Tiles, 0, tile, r3, c3);
            return;
        }
        byte g = Map.GroundPod(x, y);
        if ((g == 0x1F || g == 0x1E) && Map.Bodies.Count != 0)
            foreach (var b in Map.Bodies)
                if ((byte)(b?.Y ?? 0) == (byte)y && (byte)(b?.X ?? 0) == (byte)x)
                    g = b?.Terrain ?? 0;
        if (g > 0x45 || g == 0)
            g = 0x15;
        host.Blit(Tiles, 0, Map.Tables.Tile(g), r3, c3);
        host.Blit(SquarePicture(tile + 0x0D), 1, 0, r3, c3);
    }

    /// <summary>
    /// PoD <c>tpov_0135:067c</c>(slot, row, column): with slot 0 the view square (row, column): the slot standing there
    /// (PoD <c>tpov_0135:060f</c>), and with none its tile (<see cref="Tile"/>) when in view; with a slot (given or
    /// found) every cell of its icon in view redrawn as tiles, from its screen offsets.
    /// </summary>
    public void Redraw(int slot, int row, int col)
    {
        byte s = (byte)slot;
        byte x = 0, y = 0;
        if (s == 0)
        {
            x = (byte)(col + Arena.Bytes[2]);
            y = (byte)(row + Arena.Bytes[3]);
            s = (byte)Map.Contents(x, y).Slot;
            if (s == 0)
            {
                if (PodCombatView.InView(row, col))
                    Tile(y, x, row, col);
                return;
            }
        }
        col = ScreenX[s];
        row = ScreenY[s];
        x = (byte)(col + Arena.Bytes[2]);
        y = (byte)(row + Arena.Bytes[3]);
        int size = SizeOf(s);
        for (int k = 0; k < Map.IconCells; k++)
            if (Map.IconCell(size, k, out int dx, out int dy) && PodCombatView.InView((byte)(row + dy), (byte)(col + dx)))
                Tile((byte)(y + dy), (byte)(x + dx), (byte)(row + dy), (byte)(col + dx));
    }

    /// <summary>
    /// PoD <c>tpov_0135:0429</c>(y, x): one square redrawn: its tile (<see cref="Redraw"/> with slot 0 at the square's
    /// view row and column), then the icon of a creature standing there when its icon is in view.
    /// </summary>
    public void DrawSquare(int y, int x)
    {
        Redraw(0, (byte)(y - Arena.Bytes[3]), (byte)(x - Arena.Bytes[2]));
        IconAt(y, x);
    }

    private void IconAt(int y, int x)
    {
        int s = Map.Contents((byte)x, (byte)y).Slot;
        if (s == 0 || Map.SlotCreature(s) is not { } c || !IconInView(false, c))
            return;
        DrawIcon(s, c, 0, Facing(c));
    }

    /// <summary>
    /// PoD <c>tpov_0135:02ac</c>(y, x), the cursor: each cell of an icon of the cursor's size (arena +5) at (x, y) in
    /// view gets its tile, and the cursor icon 0x1C over it when the cursor is drawn (arena +4); then the icon of a
    /// creature standing on (x, y) when in view.
    /// </summary>
    public void DrawCursor(int y, int x)
    {
        byte col = (byte)(x - Arena.Bytes[2]), row = (byte)(y - Arena.Bytes[3]);
        for (int k = 0; k < Map.IconCells; k++)
        {
            if (!Map.IconCell(Arena.Bytes[5], k, out int dx, out int dy) ||
                !PodCombatView.InView((byte)(row + dy), (byte)(col + dx)))
                continue;
            Tile((byte)(y + dy), (byte)(x + dx), (byte)(row + dy), (byte)(col + dx));
            if (Arena.Bytes[4] != 0)
                host.Icon(CursorIcon, 0, 0, (byte)(row + dy), (byte)(col + dx));
        }
        IconAt(y, x);
    }

    /// <summary>
    /// PoD <c>tpov_0135:0a4d</c>(direction, margin, y, x): the cursor square moved one step in the direction (8: stays);
    /// the view scrolled with the margin (<see cref="PodCombatView.Scroll"/>, PoD <c>tpov_0135:08bf</c>: tiles by
    /// <see cref="Tile"/>, offsets by <see cref="ScreenOffsets"/>); when it scrolled, every creature in play with an icon
    /// size and its icon in view drawn; the old square redrawn (<see cref="DrawSquare"/>); a new square out of view
    /// kept to the map (x 0..0x31, y 0..0x18); the cursor drawn there (<see cref="DrawCursor"/>); the view shown.
    /// </summary>
    public void Step(int dir, int margin, int y, int x)
    {
        byte nx = (byte)(x + CombatTables.DirDx[(byte)dir]), ny = (byte)(y + CombatTables.DirDy[(byte)dir]);
        bool scrolled = PodCombatView.Scroll(Arena, (byte)margin, ny, nx, (ty, tx, r, c) => Tile(ty, tx, r, c), ScreenOffsets);
        int count = Map.SlotCount;
        if (scrolled && count != 0)
            for (int s = 1; s <= count; s++)
                if (Map.SlotCreature(s) is { } c && c.Record[InPlayField] != 0 && Map.SlotSize(s) != 0 &&
                    IconInView(false, c))
                    DrawIcon(s, c, 0, Facing(c));
        DrawSquare(y, x);
        if (!PodCombatView.InView((byte)(ny - Arena.Bytes[3]), (byte)(nx - Arena.Bytes[2])))
        {
            if ((sbyte)nx > 0x31) nx = 0x31;
            if ((sbyte)nx < 0) nx = 0;
            if ((sbyte)ny > 0x18) ny = 0x18;
            if ((sbyte)ny < 0) ny = 0;
        }
        DrawCursor(ny, nx);
        host.Flush();
    }

    /// <summary>
    /// PoD <c>tpov_0135:0baf</c>(all, mode, facing, creature), a creature turned: when its icon is not wholly in view
    /// (and the view is drawn) the view stepped to it with margin 3; when the facing changes its quarter (facing shr 2),
    /// or mode or all is set, its squares redrawn (<see cref="Redraw"/>); the facing (combat +8) := facing; with all 0
    /// its icon drawn in the mode when in view, and shown.
    /// </summary>
    public void Turn(bool all, byte mode, byte facing, EclCharacter c)
    {
        int s = Map.Slot(c);
        if (!IconInView(true, c) && Drawing)
        {
            var (x, y) = Square(s);
            Step(8, 3, y, x);
        }
        if ((Facing(c) >> 2 != facing >> 2 || mode != 0 || all) && Drawing)
            Redraw(s, 0, 0);
        combat(c)[CombatRecord.Facing] = facing;
        if (!all && IconInView(false, c) && Drawing)
        {
            DrawIcon(s, c, mode, facing);
            host.Flush();
        }
    }

    /// <summary>
    /// PoD <c>tpov_0135:141f</c>(cursor, margin, creature): the cursor drawn or not (arena +4) with the creature's icon
    /// size (arena +5), the view stepped to the creature with the margin (when drawn), then the cursor off and size 1.
    /// </summary>
    public void Panel(byte cursor, byte margin, EclCharacter c)
    {
        Arena.Bytes[4] = cursor;
        int s = Map.Slot(c);
        Arena.Bytes[5] = (byte)SizeOf(s);
        if (Drawing)
        {
            var (x, y) = Square(s);
            Step(8, margin, y, x);
        }
        Arena.Bytes[4] = 0;
        Arena.Bytes[5] = 1;
    }

    /// <summary>
    /// PoD <c>tpov_0135:0f14</c>(creature), a creature downed. Outside a fight (DS:880C not 5) only the downed sound.
    /// In a fight, unless it already lies in the body list (entries 1..8): the view stepped to it when its icon is not
    /// wholly in view; its squares redrawn; the sound; nine frames over each of its cells in view (DS:9E74 / 9E78 in
    /// turn, mode 5), each shown, then a pause of 10; a party member (raw combat +0x12 = 0) whose status (+0x1ED) is
    /// not 8 leaves a body: a new entry with the ground under it (<see cref="CombatMap.GroundPod"/>), its square typed
    /// 0x1E (status 7) or 0x1F unless it holds a cloud 0x1C / 0x1D (the set at CS:0EF4); the sound ends; its squares
    /// redrawn, its icon size := 0, the slot map rebuilt, the view redrawn at its origin + 3 (margin 3); raw combat +3,
    /// +5, +6 := 0.
    /// </summary>
    public void Down(EclCharacter c)
    {
        if (GameMode != 5)
        {
            host.DownedSound();
            host.SoundEnd();
            return;
        }
        for (int k = 1; k <= 8; k++)
            if (k <= Map.Bodies.Count && Map.Bodies[k - 1] is { } b && ReferenceEquals(b.Creature, c))
                return;
        int s = Map.Slot(c);
        var (x, y) = Square(s);
        if (!IconInView(true, c))
            Step(8, 3, y, x);
        Redraw(s, 0, 0);
        host.DownedSound();
        for (int frame = 0; frame <= 8; frame++)
        {
            int size = SizeOf(s);
            for (int k = 0; k < Map.IconCells; k++)
                if (Map.IconCell(size, k, out int dx, out int dy) &&
                    PodCombatView.InView((byte)(ScreenY[s] + dy), (byte)(ScreenX[s] + dx)))
                    host.BlitOver(frame % 2 == 0 ? DownedFrame0 : DownedFrame1, 5, 0, ((sbyte)ScreenY[s] + dy) * 3,
                        ((sbyte)ScreenX[s] + dx) * 3);
            host.Flush();
            host.Delay(10);
        }
        var rec = combat(c);
        if (rec[CombatRecord.NotParty] == 0 && c.Record[StatusField] != 8)
        {
            byte g = Map.GroundPod(x, y);
            sbyte sx = (sbyte)x, sy = (sbyte)y;
            byte cell = CombatArena.InArena(sx, sy) ? Arena[sx, sy] : (byte)0;
            if (cell is not (0x1C or 0x1D) && CombatArena.InArena(sx, sy))
                Arena[sx, sy] = c.Record[StatusField] == 7 ? (byte)0x1E : ArenaBuilder.Body;
            Map.Bodies.Add(new CombatMap.Body(c, x, y, g));
        }
        host.SoundEnd();
        Redraw(s, 0, 0);
        SetSizeOf(Map.Slot(c), 0);
        RebuildSlotMap();
        Step(8, 3, (byte)(Arena.Bytes[3] + 3), (byte)(Arena.Bytes[2] + 3));
        rec[PodCombatRecord.ToModel(3)] = 0;
        rec[PodCombatRecord.ToModel(5)] = 0;
        rec[PodCombatRecord.ToModel(6)] = 0;
    }

    /// <summary>
    /// PoD <c>tpov_0135:122b</c>(lay, y, x, creature), a creature put on (x, y). Outside a fight true. Its slot's size
    /// := record +0x131 AND 0x7F and square := (x, y); PoD's scan of its own cells (<see cref="CombatMap.ProbePod"/>,
    /// direction 8): another creature, terrain 0 or a cost of 0xFF → its size := 0 and false (the slot map not rebuilt).
    /// Else true; with <paramref name="lay"/> and a party member (raw combat +0x12 = 0) its own body entries are emptied
    /// (the last one's ground, unless 0x1F, is the terrain to put back; default the scan's terrain) and the square gets
    /// that terrain unless a body (an entry with a creature) still lies there; the slot map rebuilt.
    /// </summary>
    public bool Place(bool lay, byte y, byte x, EclCharacter c)
    {
        if (GameMode != 5)
            return true;
        int s = Map.Slot(c);
        SetSizeOf(s, c.Record[SizeField] & 0x7F);
        Map.SetSlotPosition(s, x, y);
        var probe = Map.ProbePod(c, 8);
        int terrain = probe.Terrain;
        if (probe.Slot != 0 || terrain == 0 || Map.Tables.Cost(terrain) == 0xFF)
        {
            SetSizeOf(s, 0);
            return false;
        }
        if (lay && combat(c)[CombatRecord.NotParty] == 0)
        {
            int count = Map.Bodies.Count;
            for (int k = 1; k <= count; k++)
                if (Map.Bodies[k - 1] is { } b && ReferenceEquals(b.Creature, c))
                {
                    if (b.Terrain != 0x1F)
                        terrain = b.Terrain;
                    Map.Bodies[k - 1] = null; // root 0000:6b6e(7, entry): the entry zeroed
                }
            bool lies = false;
            for (int k = 1; k <= Map.Bodies.Count; k++)
                if (Map.Bodies[k - 1] is { } b && (sbyte)(byte)b.X == x && (sbyte)(byte)b.Y == y)
                    lies = true;
            if (!lies && CombatArena.InArena(x, y))
                Arena[x, y] = (byte)terrain;
        }
        RebuildSlotMap();
        return true;
    }

    /// <summary>PoD <c>tpov_0135:1602</c>(y, x, ty, tx) in Ghidra's order, Pascal's (x, y, tx, ty): SotSB's direction
    /// (<see cref="CombatMap.DirectionTowardSotsb(int, int, int, int)"/>).</summary>
    public static int Direction(int x, int y, int tx, int ty) => CombatMap.DirectionTowardSotsb(x, y, tx, ty);

    /// <summary>PoD <c>tpov_0135:17f9</c>(from, to): <see cref="Direction"/> from one creature's square to the other's
    /// (PoD <c>tpov_0135:0ca2</c> / <c>:0cca</c>, slot 0's square when it has none).</summary>
    public int Direction(EclCharacter from, EclCharacter to)
    {
        var (x, y) = Square(Map.Slot(from));
        var (tx, ty) = Square(Map.Slot(to));
        return Direction(x, y, tx, ty);
    }
}
