using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// PoD's combat square routines (unit <c>tpov_0135</c>; docs/re/pod-combat-ai.md section 22) on a
/// <see cref="CombatMap"/> with PoD's rules, without their drawing (backlog step 18b merge step 10: the combat screen is
/// the shell's, drawn from this state by <c>CombatScreen</c> and <c>CombatArt</c>): the view origin (arena +2 / +3) the
/// steps, turns and panels move, the cursor bytes (+4 drawn, +5 its icon size), the slots' screen offsets DS:A014 /
/// DS:A05C (<see cref="ScreenX"/>, <see cref="ScreenY"/>), the body list DS:A6A0 + 7k (<see cref="CombatMap.Bodies"/>),
/// a creature downed (<see cref="Down"/>) and placed (<see cref="Place"/>). Confirmed by
/// <c>tools/scripts/pod_combat_view_oracle.py</c> (PodCombatViewProgramTests: the state each routine leaves; the
/// program's own draw calls are not compared).
/// </summary>
public sealed class PodCombatSquares(CombatMap map, Func<EclCharacter, CombatRecord> combat, Action? downedSound = null)
{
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

    /// <summary>
    /// PoD <c>tpov_0135:0a4d</c>(direction, margin, y, x): the cursor square moved one step in the direction (8: stays);
    /// the view scrolled with the margin (<see cref="PodCombatView.Scroll"/>, PoD <c>tpov_0135:08bf</c>: the origin and
    /// the screen offsets, <see cref="ScreenOffsets"/>). The program then draws the old and the new square and the cursor:
    /// the shell's screen draws them from the state.
    /// </summary>
    public void Step(int dir, int margin, int y, int x)
    {
        byte nx = (byte)(x + CombatTables.DirDx[(byte)dir]), ny = (byte)(y + CombatTables.DirDy[(byte)dir]);
        PodCombatView.Scroll(Arena, (byte)margin, ny, nx, null, ScreenOffsets);
    }

    /// <summary>
    /// PoD <c>tpov_0135:0baf</c>(all, mode, facing, creature), a creature turned: when its icon is not wholly in view
    /// (and the view is drawn) the view stepped to it with margin 3; the facing (combat +8) := facing. (The program
    /// redraws its squares and icon: the shell's screen draws them.)
    /// </summary>
    public void Turn(bool all, byte mode, byte facing, EclCharacter c)
    {
        int s = Map.Slot(c);
        if (!IconInView(true, c) && Drawing)
        {
            var (x, y) = Square(s);
            Step(8, 3, y, x);
        }
        combat(c)[CombatRecord.Facing] = facing;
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
    /// wholly in view; the sound (the program then shows nine frames over its cells: the shell's own); a party member
    /// (raw combat +0x12 = 0) whose status (+0x1ED) is not 8 leaves a body: a new entry with the ground under it
    /// (<see cref="CombatMap.GroundPod"/>), its square typed 0x1E (status 7) or 0x1F unless it holds a cloud 0x1C /
    /// 0x1D (the set at CS:0EF4); its icon size := 0, the slot map rebuilt, the view at its origin + 3 (margin 3); raw
    /// combat +3, +5, +6 := 0.
    /// </summary>
    public void Down(EclCharacter c)
    {
        if (GameMode != 5)
        {
            downedSound?.Invoke();
            return;
        }
        for (int k = 1; k <= 8; k++)
            if (k <= Map.Bodies.Count && Map.Bodies[k - 1] is { } b && ReferenceEquals(b.Creature, c))
                return;
        int s = Map.Slot(c);
        var (x, y) = Square(s);
        if (!IconInView(true, c))
            Step(8, 3, y, x);
        downedSound?.Invoke();
        var rec = combat(c);
        if (rec[CombatRecord.NotParty] == 0 && c.PoolsRecord[StatusField] != 8)
        {
            byte g = Map.GroundPod(x, y);
            sbyte sx = (sbyte)x, sy = (sbyte)y;
            byte cell = CombatArena.InArena(sx, sy) ? Arena[sx, sy] : (byte)0;
            if (cell is not (0x1C or 0x1D) && !(Map.Dqk && cell == CombatMap.DqkAcid) && CombatArena.InArena(sx, sy))
                Arena[sx, sy] = c.PoolsRecord[StatusField] == 7 ? (byte)0x1E : ArenaBuilder.Body;
            Map.Bodies.Add(new CombatMap.Body(c, x, y, g));
        }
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
        SetSizeOf(s, c.PoolsRecord[SizeField] & 0x7F);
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
