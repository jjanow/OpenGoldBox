using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The combat map (docs/re/combat-map.md): the arena (DS:6716), the creatures registered on it and the program's map
/// and line routines (unit 0x3E0 at GAME.OVR 0x3073A, the line unit 0x3DB at 0x2FB52, START helpers). A creature's
/// place is not in its record: it has a slot k (1-based, the order the fight start registered the list in;
/// DS:65B9 + 4k holds its pointer) and slot k's entry at DS:5F27 + 4k holds x, y, k and the icon size (record 0x6C
/// AND 7; 0 = not on the map). DS:5F2A (entry 0's size byte) is the slot count, one more than the creatures
/// registered. The cell → slot grid DS:60DB (25 × 50) is rebuilt from the entries by 0x30ADA.
/// </summary>
public sealed partial class CombatMap : IFightMap, IFightAuraRange, IFightTerrain, IFightTargetList
{
    public const int MaxSlots = 255;

    public CombatMap(CombatTables tables, CombatArena? arena = null)
    {
        Tables = tables;
        Arena = arena ?? new CombatArena();
    }

    public CombatTables Tables { get; }
    public CombatArena Arena { get; }

    // ---- Slots (DS:65B9, DS:5F27, DS:5F2A) ------------------------------------------------------------------------

    private readonly EclCharacter?[] _creature = new EclCharacter?[MaxSlots + 1];
    private readonly byte[] _x = new byte[MaxSlots + 1], _y = new byte[MaxSlots + 1], _size = new byte[MaxSlots + 1];
    private readonly byte[] _cells = new byte[CombatArena.Width * CombatArena.Height];

    /// <summary>DS:5F2A: the slot count (the fight start leaves it at the number of creatures registered + 1).</summary>
    public int SlotCount { get; set; }

    /// <summary>The creature in slot <paramref name="k"/> (DS:65B9 + 4k), or null.</summary>
    public EclCharacter? SlotCreature(int k) => _creature[k];
    public void SetSlotCreature(int k, EclCharacter? c) => _creature[k] = c;
    public (int X, int Y) SlotPosition(int k) => ((sbyte)_x[k], (sbyte)_y[k]);
    public void SetSlotPosition(int k, int x, int y) { _x[k] = (byte)x; _y[k] = (byte)y; }
    /// <summary>Icon size of slot k (0 = not on the map).</summary>
    public int SlotSize(int k) => _size[k];
    public void SetSlotSize(int k, int size) => _size[k] = (byte)size;

    /// <summary>
    /// 0x31399: the slot of a creature, 1..<see cref="SlotCount"/>, or 0 (a repeat loop: slot 1 is always looked at).
    /// With a slot count of 0 the byte counter runs on past 255 to 0, so slots 1..255 are all searched (s51, oracle
    /// `por_altx_oracle.py`; past the creatures' slots the entries are other DS data, no creature pointer), and slot 0's
    /// entry, looked at last, gives 0 anyway. In the program only Alt-X on a hostile creature without a slot writes that
    /// count (0x1638E), which the engine does not (<see cref="ClearIconSize"/>, decided s51); the wrap is kept as 0x31399's.
    /// </summary>
    public int Slot(EclCharacter? c)
    {
        int last = SlotCount == 0 ? MaxSlots : Math.Max(SlotCount, 1);
        for (int i = 1; i <= last && i <= MaxSlots; i++)
            if (ReferenceEquals(_creature[i], c))
                return i;
        return 0;
    }

    /// <summary>0x31321 / 0x31349: the creature's arena cell (slot 0's entry when it has no slot). A nil pointer is
    /// looked up as any other: the first slot holding nil (0x31399 compares pointers only).</summary>
    public (int X, int Y) Position(EclCharacter? c) => SlotPosition(Slot(c));
    /// <summary>0x31371: its icon size (0 once off the map).</summary>
    public int IconSize(EclCharacter c) => _size[Slot(c)];
    public bool OnMap(EclCharacter c) => Slot(c) is > 0 and var k && _size[k] > 0;

    /// <summary>
    /// 0x30ADA: the cell grid cleared, then for slots 1..count with a size, every footprint cell gets the slot (no bounds
    /// check in the program: a cell past the right edge lands on the next row; cells outside the grid are dropped here).
    /// The view coordinates it also computes (DS:604A / DS:6092) are not kept.
    /// </summary>
    public void Rebuild()
    {
        Array.Clear(_cells);
        for (int i = 1; i <= SlotCount && i <= MaxSlots; i++)
        {
            if (_size[i] == 0)
                continue;
            for (int j = 0; j < IconCells; j++) // PoD: 6 cells (tpov_0135:04f4)
                if (IconCell(_size[i], j, out int dx, out int dy))
                {
                    int idx = ((sbyte)_y[i] + dy) * CombatArena.Width + (sbyte)_x[i] + dx;
                    if (idx >= 0 && idx < _cells.Length)
                        _cells[idx] = (byte)i;
                }
        }
    }

    /// <summary>The slot standing on a cell (0 = none), from the grid.</summary>
    public int SlotAt(int x, int y) => CombatArena.InArena(x, y) ? _cells[y * CombatArena.Width + x] : 0;

    public EclCharacter? At(int x, int y) => SlotAt(x, y) is > 0 and var k ? _creature[k] : null;

    /// <summary>0x30BF8: slot and terrain of a cell; both 0 outside the arena.</summary>
    public (int Slot, int Terrain) Contents(int x, int y)
    {
        x = (sbyte)(byte)x;
        y = (sbyte)(byte)y;
        return CombatArena.InArena(x, y) ? (_cells[y * CombatArena.Width + x], Arena[x, y]) : (0, 0);
    }

    /// <summary>
    /// 0x313F3, what lies one step in direction <paramref name="dir"/> (8 = the creature's own cells) for each
    /// footprint cell: the slot of another creature there (the last one found), and one terrain for the step,
    /// starting from 23: any cell off the arena gives 0 (and stays 0); else any cloud (0x1E) gives 0x1E; else the
    /// terrain whose move cost is the highest so far (ties: the later cell; costs start at 1, so with every cost 0 the
    /// result stays 23).
    /// </summary>
    public (int Slot, int Terrain) Probe(EclCharacter c, int dir)
    {
        if (Pod)
            return ProbeOnPod(c, dir); // PoD tpov_0135:0d94 (CombatMap.Pod.cs)
        int crIdx = 0, terr = 23, best = 1;
        int slot = Slot(c);
        int x = (sbyte)_x[slot], y = (sbyte)_y[slot];
        for (int i = 0; i < IconCells; i++)
        {
            if (!IconCell(_size[slot], i, out int dx, out int dy))
                continue;
            var (s, t) = Contents(x + dx + CombatTables.DirDx[dir], y + dy + CombatTables.DirDy[dir]);
            if (s == slot)
                s = 0;
            if (s > 0)
                crIdx = s;
            if (t == 0 || terr == 0)
                terr = 0;
            else if (t == ArenaBuilder.Cloud || terr == ArenaBuilder.Cloud)
                terr = ArenaBuilder.Cloud;
            else if (Tables.Cost(t) >= best)
            {
                best = Tables.Cost(t);
                terr = t;
            }
        }
        return (crIdx, terr);
    }

    /// <summary>What Curse's probe <see cref="ProbeCotab"/> found one step away.</summary>
    /// <param name="Slot">Another creature's slot there (the last one found), else 0.</param>
    /// <param name="Terrain">0 when a cell is off the arena (and stays 0); else the terrain of highest move cost so
    /// far among the cells that are neither 0x1E nor 0x1C (ties: the later cell), starting from 23 with cost 1.</param>
    /// <param name="Has1E">A cell (met while the terrain was not yet 0) of terrain 0x1E.</param>
    /// <param name="Has1C">A cell (met while the terrain was not yet 0) of terrain 0x1C (CoK: 0x1D, <see cref="CokProbeSecond"/>).</param>
    public readonly record struct CotabProbe(int Slot, int Terrain, bool Has1E, bool Has1C);

    /// <summary>
    /// Curse's <c>tpov_0121:0d04</c> (PoR 0x313F3, <see cref="Probe"/>): the same walk over the footprint cells, but
    /// terrain 0x1E and 0x1C set a flag each (its two extra out-arguments) instead of entering the terrain test; PoR's
    /// 0x1E overrides the result instead. Confirmed under emulation (<c>cotab_ai_oracle.py</c>, "probe"). CoK's
    /// <c>tpov_0116:0c9d</c> is the same walk with its second flag on terrain 0x1D (<see cref="CokProbeSecond"/>), so
    /// 0x1C enters the cost test there (<c>cok_map_oracle.py</c>, CokMapProgramTests).
    /// </summary>
    public CotabProbe ProbeCotab(EclCharacter c, int dir)
    {
        if (Pod)
            return ProbeCotabOnPod(c, dir); // PoD tpov_0135:0d94 (CombatMap.Pod.cs)
        if (Sotsb)
            return ProbeSotsb(c, dir); // tpov_018b:0c80 with four out bytes
        if (Dkk)
            return ProbeDkk(c, dir); // tpov_0102:0e33 (CombatMap.Dkk.cs)
        int crIdx = 0, terr = 23, best = 1;
        bool has1E = false, has1C = false;
        int second = Cok ? CokProbeSecond : 0x1C;
        int slot = Slot(c);
        int x = (sbyte)_x[slot], y = (sbyte)_y[slot];
        for (int i = 0; i < IconCells; i++)
        {
            if (!IconCell(_size[slot], i, out int dx, out int dy))
                continue;
            var (s, t) = Contents(x + dx + CombatTables.DirDx[dir], y + dy + CombatTables.DirDy[dir]);
            if (s == slot)
                s = 0;
            if (s > 0)
                crIdx = s;
            if (t == 0 || terr == 0)
                terr = 0;
            else if (t == 0x1E)
                has1E = true;
            else if (t == second)
                has1C = true;
            else if (Tables.Cost(t) >= best)
            {
                best = Tables.Cost(t);
                terr = t;
            }
        }
        return new CotabProbe(crIdx, terr, has1E, has1C);
    }

    /// <summary>SotSB's square types the scan <see cref="ScanSotsb"/> flags (docs/re/sotsb-party.md section 4b): a Stinking
    /// Cloud square (Curse's 0x1E) and a Cloudkill square (Curse's 0x1C), read from how the program's callers use them.</summary>
    public const byte SotsbStinkingCloud = 0x1D, SotsbCloudkill = 0x1B;

    /// <summary>
    /// SotSB's square scan <c>tpov_018b:0c80</c>(creature, <paramref name="dir"/>, var slot, var terrain, var
    /// stinking, var cloudkill): Curse's probe <see cref="ProbeCotab"/> with SotSB's square types. The four out bytes
    /// are set first (slot 0, terrain 23, both flags 0; the best cost starts at 1); the creature's slot is looked up as
    /// <c>tpov_018b:0c28</c> does (0 when it has none: then slot 0's position, and as its size slot 0's size byte, which
    /// in the program is the slot count DS:7EE2); for each of the icon's four cells (<c>tpov_018b:0000</c>, DS:1B12)
    /// one step in direction <paramref name="dir"/> (DS:1A90 / DS:1A99; 8 = the creature's own cells), the cell's slot
    /// and terrain (<c>tpov_018b:0483</c>, both 0 off the arena): a slot other than the creature's own is stored in
    /// <paramref name="slot"/>; then terrain 0, or <paramref name="terrain"/> already 0, sets <paramref name="terrain"/>
    /// to 0; else 0x1D sets <paramref name="stinking"/>, 0x1B <paramref name="cloudkill"/>; else a cost (DS:1A9E + 4t)
    /// at least the best so far makes it the best and the terrain. Settled by rule (b): a creature with no slot while the count is above
    /// 7: its icon size is then the count, and the program reads the DS data past the icon cells, which
    /// <see cref="CombatTables.IconCell"/> does not hold (it gives no cell).
    /// The out bytes are <c>ref</c> so a caller may pass one variable twice, as the round start does
    /// (<see cref="CastBlockedSotsb"/>): then a slot stored reads back as the terrain in the next cell's test.
    /// </summary>
    public void ScanSotsb(EclCharacter c, int dir, ref byte slot, ref byte terrain, ref byte stinking, ref byte cloudkill)
    {
        if (Pod)
        {
            ScanSotsbOnPod(c, dir, ref slot, ref terrain, ref stinking, ref cloudkill); // PoD tpov_0135:0d94
            return;
        }
        slot = 0;
        terrain = ArenaBuilder.Floor;
        byte best = 1;
        stinking = 0;
        cloudkill = 0;
        int me = Slot(c);
        byte x = _x[me], y = _y[me], size = me == 0 ? (byte)SlotCount : _size[me];
        for (int i = 0; i < IconCells; i++)
        {
            if (!IconCell(size, i, out int dx, out int dy))
                continue;
            var (s, t) = Contents((byte)(x + dx + CombatTables.DirDx[dir]), (byte)(y + dy + CombatTables.DirDy[dir]));
            if (s == me)
                s = 0;
            if (s != 0)
                slot = (byte)s;
            if (t == 0 || terrain == 0)
                terrain = 0;
            else if (t == SotsbStinkingCloud)
                stinking = 1;
            else if (t == SotsbCloudkill)
                cloudkill = 1;
            else if (best <= Tables.Cost(t))
            {
                best = Tables.Cost(t);
                terrain = (byte)t;
            }
        }
    }

    /// <summary>
    /// The round start's call <c>tpov_00c9:0038</c>: <see cref="ScanSotsb"/>(creature, 8, …) with one byte for both the
    /// slot and the terrain (the program passes <c>[bp−2]</c> twice); true when a Stinking Cloud square (0x1D) is under
    /// the creature, which makes the round start clear cast allowed (+1).
    /// </summary>
    public bool CastBlockedSotsb(EclCharacter c)
    {
        byte shared = 0, stinking = 0, cloudkill = 0;
        ScanSotsb(c, CombatTables.Center, ref shared, ref shared, ref stinking, ref cloudkill);
        return stinking != 0;
    }

    /// <summary>Sets the slot grid's cell (<c>x</c>, <c>y</c>) directly (a test or a loader that has the grid as it is;
    /// <see cref="Rebuild"/> builds it from the slots).</summary>
    public void SetSlotAt(int x, int y, int k)
    {
        if (CombatArena.InArena(x, y))
            _cells[y * CombatArena.Width + x] = (byte)k;
    }

    // ---- Bodies (DS:66D6, count DS:6715)--------------------------------------------------------------------------

    /// <summary>A party member's body on the map: the creature, its cell and the terrain the body covers.</summary>
    public sealed record Body(EclCharacter Creature, int X, int Y, byte Terrain);

    /// <summary>
    /// DS:66DD + 7k (k = 1..DS:6715): 7-byte entries, 8 cleared at the fight start. A ninth body would write over
    /// DS:6715 and the arena pointer (rule (b): a memory overrun); here the list just grows. Entries emptied by a move back (0x317E1) stay as null.
    /// </summary>
    public List<Body?> Bodies { get; } = [];

    /// <summary>
    /// 0x3154B in a fight, the parts that change the map (the rest is drawing and sound): a party member (combat record
    /// +0x13 = 0) leaves a body: its cell's terrain is saved and becomes 0x1F unless it is a cloud (0x1E); then its icon
    /// leaves the map (size 0) and the grid is rebuilt; combat record initiative, movement, spell and guard = 0.
    /// The routine first tests body entry DS:70C7 (a drawing loop index) instead of each entry, and leaves when that one
    /// holds this creature; rule (b), residue of the drawing loop: not modelled, the body is always laid.
    /// </summary>
    public void Downed(EclCharacter c, FightState fight, bool sound = true)
    {
        // Sound (docs/re/sound.md section 2.4): resident bracket 0x31554 … 0x317D6 with the body cue at 0x31744 for every
        // creature; the program's drawing and message pause inside the bracket (its length) are the front end's. A
        // front end that draws the downed picture plays the bracket there (FightState.FrontEndPlaysDowned): DOSBox-X
        // s39 starts the body tune with the picture, not after its pause.
        if (sound)
        {
            fight.Sound.BeginResident();
            fight.Sound.Cue(Sound.SoundCue.Body, Sound.CokAmigaSound.DownedWord(IconSize(c), c));
            fight.Sound.EndResident();
        }
        if (Pod)
        {
            DownedPod(c, fight); // PoD tpov_0135:0f14 (CombatMap.PodSquares.cs)
            return;
        }
        int slot = Slot(c);
        var rec = fight.Record(c);
        if (rec[CombatRecord.NotParty] == 0)
        {
            var (x, y) = SlotPosition(slot);
            byte under = !CombatArena.InArena(x, y) ? (byte)0 : Dkk ? GroundDkk(x, y) : Arena[x, y];
            bool cloud = Dkk && CombatArena.InArena(x, y) && Arena[x, y] is DkkCloud or DkkSecondCloud; // tpov_0102:0fbd: the cloud stays
            Bodies.Add(new Body(c, x, y, under));
            // SotSB tpov_018b:0deb: not on a Stinking Cloud square (0x1D); the body type by the status (0x1C / 0x1E)
            if (CombatArena.InArena(x, y) && !cloud && (Dkk || under != (Sotsb ? SotsbStinkingCloud : ArenaBuilder.Cloud)))
                Arena[x, y] = Sotsb ? SotsbBodyType(c) : ArenaBuilder.Body;
        }
        _size[slot] = 0;
        Rebuild();
        rec.InitiativeValue = 0;
        rec[CombatRecord.Movement] = 0;
        rec[CombatRecord.SpellCast] = 0;
        rec[CombatRecord.Guarding] = 0;
    }

    /// <summary>
    /// 0x317E1 (in a fight): puts the creature at (x, y) with icon size record 0x6C AND 0x7F and checks the cells
    /// (<see cref="Probe"/> with the centre): another creature, terrain 0 or cost 255 → size 0 and false. Else true,
    /// and when <paramref name="moving"/> and the creature is a party member: its own body entries are emptied (the
    /// last one's terrain, unless it was 0x1F, is the terrain to put back) and the cell gets that terrain back unless
    /// another body lies there; the grid is rebuilt. The terrain put back defaults to the probe's terrain (read s173:
    /// the probe's terrain local is what the body loop overwrites). Curse's <c>tpov_0121:115a</c> and CoK's
    /// <c>tpov_0116:10f3</c> are the same routine but probe with <see cref="ProbeCotab"/> (<c>tpov_0121:0d04</c>,
    /// <c>tpov_0116:0c9d</c>): a cloud square does not count as the terrain (read s233).
    /// </summary>
    public bool TryPlace(EclCharacter c, int x, int y, bool moving, FightState fight)
    {
        if (Pod)
            return TryPlacePod(c, x, y, moving, fight); // PoD tpov_0135:122b (CombatMap.PodSquares.cs)
        if (Sotsb)
            return TryPlaceSotsb(c, x, y, moving, fight);
        int slot = Slot(c);
        _size[slot] = (byte)(c[FightRules.Size] & 0x7F);
        _x[slot] = (byte)x;
        _y[slot] = (byte)y;
        // Curse and CoK: the cloud squares set flags and stay out of the terrain test, unlike PoR's walk
        // (CokEnterFightProgramTests, s226)
        var (cr, t) = Cok || Cotab ? ProbeCentre(c) : Probe(c, CombatTables.Center);
        if (cr != 0 || t == 0 || Tables.Cost(t) == 255)
        {
            _size[slot] = 0;
            return false;
        }
        if (moving && fight.Record(c)[CombatRecord.NotParty] == 0)
        {
            for (int i = 0; i < Bodies.Count; i++)
                if (Bodies[i] is { } b && ReferenceEquals(b.Creature, c))
                {
                    if (b.Terrain != ArenaBuilder.Body)
                        t = b.Terrain;
                    Bodies[i] = null;
                }
            bool found = Bodies.Any(b => b is not null && b.X == (byte)x && b.Y == (byte)y);
            if (!found && CombatArena.InArena(x, y))
                Arena[x, y] = (byte)t;
        }
        Rebuild();
        return true;
    }

    /// <summary>Curse's map rules (<c>tpov_0121:115a</c>'s probe), set by <see cref="FightKit"/> for Curse's fights.</summary>
    public bool Cotab { get; init; }

    // ProbeCotab on the centre cell
    private (int Slot, int Terrain) ProbeCentre(EclCharacter c)
    {
        var p = ProbeCotab(c, CombatTables.Center);
        return (p.Slot, p.Terrain);
    }

    /// <summary>
    /// Curse's <c>tpov_0121:115a</c>(creature, x, y, 0) in a fight (DS:4FD3 = 5), as Dimension Door calls it: the
    /// creature's slot gets icon size +0xDE AND 0x7F and the square; Curse's probe <c>tpov_0121:0d04</c> on its own cells
    /// (<see cref="ProbeCotab"/>, the centre): no other creature, a terrain not 0 and a move cost not 0xFF → the grid is
    /// rebuilt (<c>:03e7</c>) and true; else the icon size is set to 0 (the grid not rebuilt) and false. With the last
    /// argument 0 the body entries are not touched.
    /// </summary>
    public bool PlaceCotab(EclCharacter c, int x, int y)
    {
        int slot = Slot(c);
        _size[slot] = (byte)(c[FightRules.Size] & 0x7F);
        _x[slot] = (byte)x;
        _y[slot] = (byte)y;
        var p = ProbeCotab(c, CombatTables.Center);
        if (p.Slot != 0 || p.Terrain == 0 || Tables.Cost(p.Terrain) == 0xFF)
        {
            _size[slot] = 0;
            return false;
        }
        Rebuild();
        return true;
    }

    /// <summary>
    /// 0x1638E's write: DS:5F2A + 4 × slot := 0, the grid not rebuilt (its cells keep the slot until the next 0x30ADA).
    /// <b>Original bug, fixed (user, s51; not an option):</b> for a creature with no slot (0x31399 gives 0) the program
    /// writes DS:5F2A + 0, which is the slot count itself, to 0; the engine skips such a creature and leaves the count.
    /// </summary>
    public void ClearIconSize(EclCharacter c)
    {
        int slot = Slot(c);
        if (slot != 0)
            _size[slot] = 0;
    }

    /// <summary>The map part of 0x2BDF0 (a creature put out of play): its icon leaves the map and the grid is rebuilt.</summary>
    public void TakeOff(EclCharacter c)
    {
        _size[Slot(c)] = 0;
        Rebuild();
    }

    // ---- Lines, directions, distances (unit 0x3DB) -------------------------------------------------------------------

    /// <summary>
    /// 0x300CD: is (tx, ty) in the 90° cone of direction <paramref name="dir"/> seen from (x, y)? False when either cell
    /// is outside the arena. 255 counts as 8 (the centre: always true). True when the cells are equal or (tx, ty) is
    /// the next cell in that direction. Else, with (nx, ny) that next cell, the cone of each direction is two half-planes
    /// (docs/re/combat-map.md). Directions 9–254 match no arm (stack residue in the program, rule (b): no caller passes them; false here).
    /// </summary>
    public static bool IsDirToward(int x, int y, int tx, int ty, int dir)
    {
        x = (sbyte)(byte)x; y = (sbyte)(byte)y; tx = (sbyte)(byte)tx; ty = (sbyte)(byte)ty;
        if (!CombatArena.InArena(x, y) || !CombatArena.InArena(tx, ty))
            return false;
        dir &= 0xFF;
        if (dir == 255)
            dir = 8;
        if (dir > 8)
            return false;
        int nx = (sbyte)(byte)(x + CombatTables.DirDx[dir]), ny = (sbyte)(byte)(y + CombatTables.DirDy[dir]);
        if ((x == tx && y == ty) || (nx == tx && ny == ty))
            return true;
        return dir switch
        {
            0 => (tx >= nx && ty <= nx - tx + ny) || (tx <= nx && ty <= tx - nx + ny),
            1 => (tx >= nx && ty <= nx - tx + ny) || (tx >= nx + ny - ty && ty <= ny),
            2 => (tx >= nx + ny - ty && ty <= ny) || (tx >= nx + ty - ny && ty >= ny),
            3 => (tx >= nx + ty - ny && ty >= ny) || (tx >= nx && ty >= tx - nx + ny),
            4 => (tx >= nx && ty >= tx - nx + ny) || (tx <= nx && ty >= nx - tx + ny),
            5 => (tx <= nx && ty >= nx - tx + ny) || (tx <= nx + ny - ty && ty >= ny),
            6 => (tx <= nx + ny - ty && ty >= ny) || (tx <= nx + ty - ny && ty <= ny),
            7 => (tx <= nx + ty - ny && ty <= ny) || (tx <= nx && ty <= tx - nx + ny),
            _ => true,
        };
    }

    /// <summary>The line state of 0x2FCF2 / 0x2FE1E (the request record, field offsets in the comments); also the
    /// bolt's line (Lightning Bolt 0x29973).</summary>
    public struct LineWalk
    {
        public int Sx, Sy, Ex, Ey, Err, Adx, Ady, IncD, IncS, StepX, StepY, Cx, Cy; // +0 … +0x16 (words; steps bytes)
        public byte Dist; // +0x18, a byte: 2 per straight step, 3 per diagonal

        /// <summary>0x2FCF2.</summary>
        public static LineWalk Start(int sx, int sy, int ex, int ey)
        {
            var l = new LineWalk { Sx = sx, Sy = sy, Ex = ex, Ey = ey, Dist = 0 };
            l.Adx = Math.Abs(ex - sx);
            l.Ady = Math.Abs(ey - sy);
            l.StepX = Math.Sign(ex - sx);
            l.StepY = Math.Sign(ey - sy);
            l.Cx = sx;
            l.Cy = sy;
            if (l.Adx > l.Ady)
            {
                l.Err = l.Ady * 2 - l.Adx;
                l.IncD = (l.Ady - l.Adx) * 2;
                l.IncS = l.Ady * 2;
            }
            else
            {
                l.Err = l.Adx * 2 - l.Ady;
                l.IncD = (l.Adx - l.Ady) * 2;
                l.IncS = l.Adx * 2;
            }
            return l;
        }

        /// <summary>0x2FE1E: one step along the major axis; false at the end.</summary>
        public bool Next()
        {
            if (Adx > Ady)
            {
                if (Cx == Ex)
                    return false;
                if (Err >= 0)
                {
                    Cy = (short)(Cy + StepY);
                    Err = (short)(Err + IncD);
                    Dist += 3;
                }
                else
                {
                    Err = (short)(Err + IncS);
                    Dist += 2;
                }
                Cx = (short)(Cx + StepX);
                return true;
            }
            if (Cy == Ey)
                return false;
            if (Err >= 0)
            {
                Cx = (short)(Cx + StepX);
                Err = (short)(Err + IncD);
                Dist += 3;
            }
            else
            {
                Err = (short)(Err + IncS);
                Dist += 2;
            }
            Cy = (short)(Cy + StepY);
            return true;
        }
    }

    /// <summary>
    /// 0x2FF74: walks the line from (x, y) to (tx, ty). The viewer's sight height is that of the terrain at (x, y). On
    /// each cell from the start to the end: when the line mode is 0 and the cell's blocking height is above the sight
    /// height, or the walked distance (half squares: 2 straight, 3 diagonal, a byte) exceeds 2 × <paramref name="range"/>
    /// + 1, the walk stops there: (tx, ty) and the distance become that cell's and the result is false. Else true with
    /// the full distance. Cells off the arena would read the heap past the block (rule (b)); the callers stay inside.
    /// </summary>
    public bool WalkLine(int x, int y, ref int tx, ref int ty, ref int dist)
    {
        int maxDist = (ushort)(dist * 2 + 1);
        var walk = LineWalk.Start((sbyte)(byte)x, (sbyte)(byte)y, (sbyte)(byte)tx, (sbyte)(byte)ty);
        int sight = Tables.SightHeight(CellOrZero(x, y));
        while (true)
        {
            if ((Arena.LineMode == 0 && Tables.Blocking(CellOrZero(walk.Cx, walk.Cy)) > sight) || walk.Dist > maxDist)
            {
                tx = walk.Cx;
                ty = walk.Cy;
                dist = walk.Dist;
                return false;
            }
            if (!walk.Next())
                break;
        }
        dist = walk.Dist;
        return true;
    }

    private byte CellOrZero(int x, int y) => CombatArena.InArena(x, y) ? Arena[x, y] : (byte)0;

    /// <summary>One entry of the target list DS:671B (3 bytes): the slot, the walked distance (half squares), a direction.</summary>
    public readonly record struct Target(int Slot, int Dist, int Dir);

    /// <summary>Entries of the target list, DS:6718 + 3i for i = 1..255 (index 0 unused).</summary>
    private readonly Target[] _targets = new Target[MaxSlots + 1];

    /// <summary>DS:671A: the number of valid entries in the target list.</summary>
    public int TargetCount { get; set; }

    /// <summary>Target list entry <paramref name="i"/> (1-based; entries past the count keep older values).</summary>
    public Target TargetAt(int i) => _targets[i];

    /// <summary>Tests: the entries 1.. of the target list and its count.</summary>
    internal void SetTargets(IReadOnlyList<Target> list)
    {
        for (int i = 0; i < list.Count; i++)
            _targets[i + 1] = list[i];
        TargetCount = list.Count;
    }

    /// <summary>The entries 1..<see cref="TargetCount"/> of the target list.</summary>
    public IReadOnlyList<Target> Targets => _targets.AsSpan(1, TargetCount).ToArray();

    /// <summary>
    /// 0x3045B: every slot with a size, seen from a creature of icon size <paramref name="size"/> at (x, y): over each
    /// pair (their cell j outer, our cell k inner) in the cone <paramref name="filter"/> (<see cref="IsDirToward"/>),
    /// a line (<see cref="WalkLine"/>) within <paramref name="range"/>; a slot with any clear line is listed with its
    /// shortest distance (the first pair reaching it) and a direction: <paramref name="filter"/> when below 8, else
    /// the first direction 0, 1, … whose cone holds that pair. The list includes the viewer's own slot (distance 0).
    /// Then sorted (0x2FB80).
    /// </summary>
    public void BuildTargetList(int x, int y, int range, int filter, int size)
    {
        if (Pod)
        {
            PodAreaSearch(x, y, range, filter, size); // PoD tpov_0130:08d7 (PoD's line and sight walk)
            return;
        }
        var my = Cells(x, y, size);
        TargetCount = 0;
        for (int i = 1; i <= SlotCount && i <= MaxSlots; i++)
        {
            if (_size[i] == 0)
                continue;
            var tg = Cells((sbyte)_x[i], (sbyte)_y[i], _size[i]);
            bool found = false;
            int bestDist = 255, bestK = 0, bestJ = 0;
            for (int j = 0; j < IconCells; j++)
            {
                if (tg[j] is not var (gx, gy))
                    continue;
                for (int k = 0; k < IconCells; k++)
                {
                    if (my[k] is not var (mx, myy))
                        continue;
                    if (!IsDirToward(mx, myy, gx, gy, filter))
                        continue;
                    int tx = gx, ty = gy, dist = (ushort)range;
                    if (!WalkLine(mx, myy, ref tx, ref ty, ref dist))
                        continue;
                    found = true;
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        bestK = k;
                        bestJ = j;
                    }
                }
            }
            if (!found)
                continue;
            int dir = 0;
            if ((byte)filter < 8)
                dir = (byte)filter;
            else
            {
                var (mx, myy) = my[bestK]!.Value;
                var (gx, gy) = tg[bestJ]!.Value;
                while (dir < 9 && !IsDirToward(mx, myy, gx, gy, dir))
                    dir++;
            }
            _targets[++TargetCount] = new Target(i, (byte)bestDist, dir);
        }
        SortTargets();
    }

    private (int X, int Y)?[] Cells(int x, int y, int size)
    {
        var r = new (int, int)?[IconCells];
        for (int k = 0; k < IconCells; k++)
            r[k] = IconCell(size, k, out int dx, out int dy) ? ((sbyte)(byte)(x + dx), (sbyte)(byte)(y + dy)) : null;
        return r;
    }

    /// <summary>
    /// 0x2FB80: an exchange sort, i = 1..n−1, j = i+1..n: entry j moves before entry i when it is nearer, or as near
    /// with a lower direction that is not diagonal while i's is straight.
    /// </summary>
    internal void SortTargets()
    {
        for (int i = 1; i <= TargetCount - 1; i++)
            for (int j = i + 1; j <= TargetCount; j++)
            {
                var a = _targets[i];
                var b = _targets[j];
                if (b.Dist < a.Dist || (b.Dist == a.Dist && b.Dir < a.Dir && b.Dir % 2 <= a.Dir % 2))
                {
                    _targets[i] = b;
                    _targets[j] = a;
                }
            }
    }

    /// <summary>
    /// START 0x2FD3: <see cref="BuildTargetList"/> from the creature's cell with <paramref name="range"/> and no cone,
    /// kept to the creatures of the other side (hostile byte = 1 when the creature's is 0, else 0; START 0x2F57); the
    /// list keeps them in order, and their slots go to DS:6DE4 + i (<see cref="PotentialTargets"/>). Returns the count.
    /// Range 1 = the adjacent enemies (distance 2 or 3) with a clear line; 255 = every enemy in sight.
    /// </summary>
    public int CountTargets(EclCharacter c, int range)
    {
        var (x, y) = Position(c);
        BuildTargetList(x, y, range, 255, IconSize(c));
        byte enemy = c[FightRules.Hostile] == 0 ? (byte)1 : (byte)0;
        int n = TargetCount;
        if (n > 0)
        {
            int cnt = 0;
            for (int i = 1; i <= n; i++)
                if (_creature[_targets[i].Slot]?[FightRules.Hostile] == enemy)
                    _targets[++cnt] = _targets[i];
            n = cnt;
            TargetCount = cnt;
        }
        PotentialTargets.Clear();
        for (int i = 1; i <= n; i++)
            PotentialTargets.Add(_targets[i].Slot);
        if (Cok)
            CokYellerFirst(c); // tpov_00e6:26e2's tail (CombatMap.CokC4.cs)
        return n;
    }

    /// <summary>DS:6DE4 + i: the slots <see cref="CountTargets"/> found.</summary>
    public List<int> PotentialTargets { get; } = [];

    /// <summary>
    /// 0x14E38: the direction from one creature to another, the first d = 0, 1, … with the other's cell in the cone of d
    /// (<see cref="IsDirToward"/>, from cell to cell); the same cell gives 0. Both cells come from the slot search
    /// (0x31399, pointers compared, nothing read through them): a nil <paramref name="to"/> (0xB3B2 with no target,
    /// s68 under emulation: no read of 0000:0000) aims at the first slot holding nil, else slot 0's entry. Rule (b): with a
    /// cell off the arena no cone holds and the program's loop (the cone test 0x300CD refuses every direction there, 8 included)
    /// never ends; 8 here.
    /// </summary>
    public int DirectionToward(EclCharacter from, EclCharacter? to)
    {
        var (x1, y1) = Position(from);
        var (x2, y2) = Position(to);
        return DirectionToward(x1, y1, x2, y2);
    }

    /// <summary>
    /// Curse's <c>tpov_008d:29bc</c> (new in Curse; the AI's step aims with it, <c>tpov_005a:09d1</c>): the direction from
    /// one creature's cell to another's by slope, from the slot cells (signed bytes; a nil target is looked up as any
    /// other pointer). With dx = |tx − x|, dy = |ty − y|, a = dx × 0x26A div 256 and b = dx × 0x6A div 256 (about tan
    /// 67.5° and tan 22.5°), the first d = 0..7 that holds: 0 ty ≤ y and dy ≥ a; 1 ty ≤ y, tx ≥ x, b ≤ dy ≤ a; 2 tx ≥ x
    /// and dy ≤ b; 3 ty ≥ y, tx ≥ x, b ≤ dy ≤ a; 4 ty ≥ y and dy ≥ a; 5 ty ≥ y, tx ≤ x, b ≤ dy ≤ a; 6 tx ≤ x and dy ≤
    /// b; 7 ty ≤ y, tx ≤ x, b ≤ dy ≤ a. One always holds (the same cell gives 0). PoR's 0x14E38 tests cones instead.
    /// </summary>
    public int DirectionTowardCotab(EclCharacter from, EclCharacter? to)
    {
        var (x1, y1) = Position(from);
        var (x2, y2) = Position(to);
        return Cok ? DirectionTowardCok(x1, y1, x2, y2) : DirectionTowardCotab(x1, y1, x2, y2);
    }

    /// <summary>
    /// CoK's <c>tpov_00e6:34e9</c> (Curse <c>tpov_008d:29bc</c>, <see cref="DirectionTowardCotab(int, int, int, int)"/>):
    /// the same slope tests, except that the four diagonals need strict sides (1: ty &lt; y and tx &gt; x; 3: ty &gt; y
    /// and tx &gt; x; 5: ty &gt; y and tx &lt; x; 7: ty &lt; y and tx &lt; x). So a creature one or two squares straight
    /// east or west (dy = 0, b = 0) gets 2 or 6 in CoK where Curse's ≤ tests give the diagonal 1 or 5 first.
    /// Oracle: CokCombatMapProgramTests (cok_c3_map_oracle.py).
    /// </summary>
    public static int DirectionTowardCok(int x, int y, int tx, int ty)
    {
        x = (sbyte)(byte)x; y = (sbyte)(byte)y; tx = (sbyte)(byte)tx; ty = (sbyte)(byte)ty;
        int dx = Math.Abs(tx - x), dy = Math.Abs(ty - y);
        int a = (short)(dx * 0x26A) / 0x100, b = (short)(dx * 0x6A) / 0x100;
        bool diag = b <= dy && dy <= a;
        for (int d = 0; d < 8; d++)
        {
            bool ok = d switch
            {
                0 => ty <= y && dy >= a,
                1 => ty < y && tx > x && diag,
                2 => tx >= x && dy <= b,
                3 => ty > y && tx > x && diag,
                4 => ty >= y && dy >= a,
                5 => ty > y && tx < x && diag,
                6 => tx <= x && dy <= b,
                _ => ty < y && tx < x && diag,
            };
            if (ok)
                return d;
        }
        return 0; // not reached: the eight tests cover every pair of cells
    }

    public static int DirectionTowardCotab(int x, int y, int tx, int ty)
    {
        x = (sbyte)(byte)x; y = (sbyte)(byte)y; tx = (sbyte)(byte)tx; ty = (sbyte)(byte)ty;
        int dx = Math.Abs(tx - x), dy = Math.Abs(ty - y);
        int a = (short)(dx * 0x26A) / 0x100, b = (short)(dx * 0x6A) / 0x100;
        bool diag = b <= dy && dy <= a;
        for (int d = 0; d < 8; d++)
        {
            bool ok = d switch
            {
                0 => ty <= y && dy >= a,
                1 => ty <= y && tx >= x && diag,
                2 => tx >= x && dy <= b,
                3 => ty >= y && tx >= x && diag,
                4 => ty >= y && dy >= a,
                5 => ty >= y && tx <= x && diag,
                6 => tx <= x && dy <= b,
                _ => ty <= y && tx <= x && diag,
            };
            if (ok)
                return d;
        }
        return 0; // not reached: the eight tests cover every pair of cells
    }

    public int DirectionTowardSotsb(EclCharacter from, EclCharacter? to)
    {
        var (x1, y1) = Position(from);
        var (x2, y2) = Position(to);
        return DirectionTowardSotsb(x1, y1, x2, y2);
    }

    /// <summary>
    /// SotSB's direction <c>tpov_0151:38c8(from, to)</c> (squares by <c>tpov_018b:0bb0</c> / <c>:0bd8</c>): Curse's
    /// tests (<see cref="DirectionTowardCotab(int, int, int, int)"/>) except that the four diagonals need both
    /// coordinates to differ (strict tests), so a target one square east or west (dx 1, dy 0, which passes the
    /// diagonal band) is 2 or 6, not Curse's 1 or 5 (sotsb_round_oracle.py --attack).
    /// </summary>
    public static int DirectionTowardSotsb(int x, int y, int tx, int ty)
    {
        x = (sbyte)(byte)x; y = (sbyte)(byte)y; tx = (sbyte)(byte)tx; ty = (sbyte)(byte)ty;
        int dx = Math.Abs(tx - x), dy = Math.Abs(ty - y);
        int a = (short)(dx * 0x26A) / 0x100, b = (short)(dx * 0x6A) / 0x100;
        bool diag = b <= dy && dy <= a;
        for (int d = 0; d < 8; d++)
        {
            bool ok = d switch
            {
                0 => ty <= y && dy >= a,
                1 => ty < y && tx > x && diag,
                2 => tx >= x && dy <= b,
                3 => ty > y && tx > x && diag,
                4 => ty >= y && dy >= a,
                5 => ty > y && tx < x && diag,
                6 => tx <= x && dy <= b,
                _ => ty < y && tx < x && diag,
            };
            if (ok)
                return d;
        }
        return 0; // not reached
    }

    public int DirectionToward(int fromX, int fromY, int toX, int toY)
    {
        int d = 0;
        while (d < 8 && !IsDirToward(fromX, fromY, toX, toY, d))
            d++;
        return d;
    }

    /// <summary>
    /// START 0x30FB: the distance in squares from <paramref name="a"/> to <paramref name="b"/>: the target list from
    /// a's cell with the line mode set to 1 (terrain ignored), range 255 and no cone, then b's entry's distance shr 1
    /// (so a diagonal step counts 1.5 squares, rounded down over the line). The target entries are put back afterwards
    /// but not their count (DS:671A keeps the new one). When b is not listed (off the map) the search stops at the last
    /// entry and that one's distance is used (read; an empty list reads the old first entry, residue, rule (b)).
    /// </summary>
    public int Distance(EclCharacter a, EclCharacter b)
    {
        var saved = _targets.AsSpan(1, 72).ToArray(); // 0xD8 bytes from DS:671B
        Arena.LineMode = 1;
        var (x, y) = Position(a);
        BuildTargetList(x, y, 0xFF, 0xFF, IconSize(a));
        Arena.LineMode = 0;
        int i = 1;
        while (!ReferenceEquals(_creature[_targets[i].Slot], b) && i < TargetCount)
            i++;
        int dist = _targets[i].Dist;
        saved.CopyTo(_targets.AsSpan(1));
        return dist >> 1;
    }

    /// <summary>Distance between two cells by the same walk (terrain ignored), in squares.</summary>
    public int Distance(int ax, int ay, int bx, int by)
    {
        byte mode = Arena.LineMode;
        Arena.LineMode = 1;
        int tx = bx, ty = by, dist = 0xFF;
        WalkLine(ax, ay, ref tx, ref ty, ref dist);
        Arena.LineMode = mode;
        return dist >> 1;
    }

    // ---- Seams for the menu, the effects and the spells ------------------------------------------------------------

    /// <summary>The fight's state, for the combat-record parts of <see cref="Remove"/> and <see cref="Place"/>
    /// (set by <see cref="FightPlacement.Start"/>).</summary>
    public FightState? State { get; set; }

    /// <summary>The creatures of a target list, in its order (slots past the creature table read as null are skipped).</summary>
    private IReadOnlyList<EclCharacter> ListedCreatures()
    {
        var r = new List<EclCharacter>();
        for (int i = 1; i <= TargetCount; i++)
            if (_creature[_targets[i].Slot] is { } c)
                r.Add(c);
        return r;
    }

    /// <summary>The area search 0x3045B from the creature's cell with its icon size, no cone and
    /// <paramref name="range"/> (in squares; a line of up to 2 × range + 1 half squares, stopped by blocking terrain):
    /// the creatures with a size, nearest first (the searcher itself first, at distance 0).</summary>
    public IReadOnlyList<EclCharacter> Search(Fight fight, EclCharacter from, int range)
    {
        var (x, y) = Position(from);
        BuildTargetList(x, y, range, 255, IconSize(from));
        return ListedCreatures();
    }

    /// <summary>The area search 0x3045B (CoK <c>tpov_0111:08d8</c>) from the creature's cell with the given range, cone
    /// filter and icon size (CoK's breath <c>tpov_00ba:4ab8</c> passes size 1 whatever the creature's): the listed
    /// creatures, the searcher first.</summary>
    public IReadOnlyList<EclCharacter> Search(EclCharacter from, int range, int filter, int size)
    {
        var (x, y) = Position(from);
        BuildTargetList(x, y, range, filter, size);
        return ListedCreatures();
    }

    /// <summary>Curse's berserk handler <c>tpov_0064:27e0</c>: the list <c>tpov_011c:08d8</c> around the creature (its
    /// cell and icon size, range and cone 0xFF, the arena's line mode as it is) and the creature of its second entry
    /// (DS:6EB4; the creature itself is first). With fewer than two listed the entry is the last list's (as the
    /// program reads it).</summary>
    public EclCharacter? SecondListed(EclCharacter c)
    {
        var (x, y) = Position(c);
        BuildTargetList(x, y, 0xFF, 0xFF, IconSize(c));
        return _creature[_targets[2].Slot];
    }

    /// <summary>0x313F3's terrain 0 for a cell: outside the arena.</summary>
    public bool IsOffMap(int x, int y) => Contents(x, y).Terrain == 0;

    /// <summary>0x317E1 with "not moving" (the menu's undo): see <see cref="TryPlace"/>.</summary>
    public bool Place(EclCharacter c, int x, int y) => TryPlace(c, x, y, false, State ?? new FightState());

    /// <summary>0x3154B: <see cref="Downed"/> (needs <see cref="State"/> for the body and the record; without it only
    /// the icon leaves the map).</summary>
    public void Remove(EclCharacter c) => Remove(c, false);

    /// <summary>As <see cref="Remove(EclCharacter)"/>; <paramref name="shown"/>: a path whose CreatureDowned display the
    /// front end draws (the effect engine's drops), so the body sound is the front end's when
    /// <see cref="FightState.FrontEndPlaysDowned"/>.</summary>
    public void Remove(EclCharacter c, bool shown)
    {
        if (State is { } s)
            Downed(c, s, sound: !(shown && s.FrontEndPlaysDowned));
        else
            TakeOff(c);
    }

    /// <summary>The aura test of 0x2B04A: the target list around the carrier (its cell and icon size, range
    /// <paramref name="range"/>, no cone) holds the creature's slot.</summary>
    public bool InAuraRange(EclCharacter carrier, EclCharacter creature, int range)
    {
        var (x, y) = Position(carrier);
        BuildTargetList(x, y, range, 255, IconSize(carrier));
        int slot = Slot(creature);
        for (int i = 1; i <= TargetCount; i++)
            if (_targets[i].Slot == slot)
                return true;
        return false;
    }

    /// <summary>0x313F3 with direction 8: the terrain under the creature.</summary>
    public int TerrainUnder(EclCharacter c) => Probe(c, CombatTables.Center).Terrain;

    /// <summary>The target list 0x3045B around cell (x, y) with icon size 1 and no cone.</summary>
    public IReadOnlyList<EclCharacter> Around(int x, int y, int radius)
    {
        BuildTargetList(x, y, radius, 255, 1);
        return ListedCreatures();
    }

    /// <summary>The target list 0x3045B around a creature's cell with its own icon size (0x31371).</summary>
    public IReadOnlyList<EclCharacter> AroundCreature(EclCharacter c, int radius)
    {
        var (x, y) = Position(c);
        BuildTargetList(x, y, radius, 255, IconSize(c));
        return ListedCreatures();
    }

    /// <summary>0x2FF74 (<see cref="WalkLine"/>) for the AI: true when the walk reached the target within 2 × range + 1
    /// half squares with no blocking terrain; <paramref name="length"/> = the walked distance (where it stopped).</summary>
    public bool Line(Fight fight, int fromX, int fromY, int toX, int toY, int range, out int length)
    {
        int tx = toX, ty = toY, dist = (ushort)range;
        bool ok = WalkLine(fromX, fromY, ref tx, ref ty, ref dist);
        length = dist;
        return ok;
    }

    /// <summary>0x313F3 (<see cref="Probe"/>): the terrain one step away and the creature there.</summary>
    public (byte Ground, EclCharacter? Occupant) Look(EclCharacter c, int direction)
    {
        // SotSB's Move (tpov_0089:1194) reads the scan's slot and terrain; its cloud flags play no part there
        var (slot, terr) = Sotsb ? (ProbeSotsb(c, direction) is var p ? (p.Slot, p.Terrain) : default) : Probe(c, direction);
        return ((byte)terr, slot > 0 ? _creature[slot] : null);
    }

    /// <summary>DS:2744 byte 0: the move cost of a terrain.</summary>
    public byte MoveCost(byte ground) => Tables.Cost(ground);
}
