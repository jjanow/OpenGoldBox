using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;


/// <summary>
/// Pools of Darkness's rules on the combat map (docs/re/pod-combat.md section 2) where they are not SotSB's
/// (<see cref="Sotsb"/>, which a PoD kit sets too). Taken when <see cref="Pod"/> is set.
/// </summary>
public sealed partial class CombatMap
{
    /// <summary>PoD's map rules (<see cref="FightKit.Pod"/>); also on when <see cref="PodIconCells"/> is given.</summary>
    public bool Pod { get => _pod || PodIconCells is not null; init => _pod = value; }
    private readonly bool _pod;
}

public sealed partial class CombatMap
{
    /// <summary>PoD's special square types the scan reports (<c>tpov_0135:0d94</c>: the set {0x1B, 0x1C, 0x1D} at
    /// <c>tpov_0135:0d74</c>): 0x1D Stinking Cloud (spell 34), 0x1C Cloudkill (91), 0x1B Blade Barrier (101), as PoD's
    /// terrain check <c>tpov_00e2:0caf</c> reads them (pod-combat.md section 5).</summary>
    public const int PodStinkingCloud = 0x1D, PodCloudkill = 0x1C, PodBladeBarrier = 0x1B;

    /// <summary>One of the three special squares.</summary>
    public static bool IsPodSpecial(int t) => t is 0x1B or 0x1C or 0x1D;

    /// <summary>The scan's result: the other creature's slot, the terrain, and the last special square type (0: none).</summary>
    public readonly record struct PodProbe(int Slot, int Terrain, int Special, bool Acid = false);

    /// <summary>
    /// PoD's square scan <c>tpov_0135:0d94</c>(creature, dir, var slot, var terrain, var special): slot 0, terrain 0x17,
    /// special 0, the best cost 1; the creature's slot (<c>tpov_0135:0d1a</c>, 0 when it has none: then slot 0's position
    /// and as its size the slot count); for each of the icon's six cells (<c>tpov_0135:0000</c>, 12 bytes a size) one step
    /// in direction <paramref name="dir"/> (8 = its own cells), the cell's slot and terrain (<c>tpov_0135:060f</c>): a slot
    /// other than its own is the slot; a special type (<see cref="IsPodSpecial"/>) is the special; then terrain 0, or the
    /// terrain already 0, makes it 0, else a cost at least the best makes it the best and the terrain. Unlike SotSB's
    /// (<see cref="ScanSotsb"/>) a cloud square still counts for the cost.
    /// </summary>
    public PodProbe ProbePod(EclCharacter c, int dir)
    {
        int slot = 0, special = 0;
        bool acid = false;
        byte terrain = ArenaBuilder.Floor, best = 1;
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
                slot = s;
            if (IsPodSpecial(t) && !(Dkk && t == PodBladeBarrier)) // DKoK: 0x1C and 0x1D only
                special = t;
            else if (Dqk && t == DqkAcid)
                acid = true;
            if (t == 0 || terrain == 0)
                terrain = 0;
            else if (best <= Tables.Cost(t))
            {
                best = Tables.Cost(t);
                terrain = (byte)t;
            }
        }
        return new PodProbe(slot, terrain, special, acid);
    }

    // ---- the older games' probes on a PoD map: PoD's scan tpov_0135:0d94 -----------------------------------------
    // PoD has one scan for all callers (Curse's tpov_0121:0d04 and SotSB's tpov_018b:0c80 split the clouds out of the
    // cost test; PoD counts them and reports the last special square). On a PoD map the older probes answer with it.

    /// <summary><see cref="Probe"/> on a PoD map: PoD <c>tpov_0135:0d94</c>'s slot and terrain.</summary>
    private (int Slot, int Terrain) ProbeOnPod(EclCharacter c, int dir)
    {
        var p = ProbePod(c, dir);
        return (p.Slot, p.Terrain);
    }

    /// <summary><see cref="ProbeCotab"/> on a PoD map: PoD <c>tpov_0135:0d94</c>'s slot and terrain; the two cloud flags by
    /// what the scan's last special square is (Curse's 0x1E stinking flag: PoD's Stinking Cloud 0x1D; Curse's 0x1C
    /// Cloudkill flag: PoD's Cloudkill 0x1C).</summary>
    private CotabProbe ProbeCotabOnPod(EclCharacter c, int dir)
    {
        var p = ProbePod(c, dir);
        return new CotabProbe(p.Slot, p.Terrain, p.Special == PodStinkingCloud, p.Special == PodCloudkill);
    }

    /// <summary><see cref="ScanSotsb"/> on a PoD map: PoD <c>tpov_0135:0d94</c>'s slot and terrain; the stinking and
    /// cloudkill flags by the scan's last special square (PoD's Stinking Cloud 0x1D, Cloudkill 0x1C).</summary>
    private void ScanSotsbOnPod(EclCharacter c, int dir, ref byte slot, ref byte terrain, ref byte stinking, ref byte cloudkill)
    {
        var p = ProbePod(c, dir);
        slot = (byte)p.Slot;
        terrain = (byte)p.Terrain;
        stinking = (byte)(p.Special == PodStinkingCloud ? 1 : 0);
        cloudkill = (byte)(p.Special == PodCloudkill ? 1 : 0);
    }

    /// <summary>PoD's cloud list DS:AE5D in list order (0x1E-byte nodes as Curse's, <see cref="CotabCloud"/>: +7 + i the
    /// ground under cell i, +0x10 + i the cell used, +0x1A / +0x1B the cloud's square; i = 1..9). Read by PoD
    /// <c>tpov_0135:14a9</c>; the spells that lay and end the clouds fill it.</summary>
    public List<CotabCloud> PodClouds { get; } = [];

    /// <summary>DS:53E5 + i (i = 1..9): the direction of PoD cloud cell i from the cloud's square (8: the square itself),
    /// read by PoD <c>tpov_0135:14a9</c>.</summary>
    public static readonly int[] PodCloudCells = [0, 8, 2, 3, 4, 5, 6, 7, 0, 1];

    /// <summary>
    /// PoD <c>tpov_0135:14a9</c>(y, x), the ground under a cell: the cell's byte (y · 50 + x, no bounds); for a cloud
    /// square (the set {0x1B, 0x1C, 0x1D} at <c>tpov_0135:1489</c>) the ground kept by the last cloud cell lying there
    /// (<see cref="PodClouds"/> in order, cells 1..9 that are used, the square + the direction of
    /// <see cref="PodCloudCells"/>, compared as signed bytes); for a body (0x1F) the ground of the last body in the body
    /// list lying on that cell (an emptied entry lies on (0, 0) with ground 0). The fight start calls it after counting the
    /// new body in (DS:A6DF + 1) and before writing that entry, so the program also compares the entry's stale square from
    /// an earlier fight (machine residue, rule (b)): only the bodies already laid are read here. Confirmed by
    /// <c>tools/scripts/pod_combat_view_oracle.py</c> ground (PodCombatViewProgramTests).
    /// </summary>
    public byte GroundPod(int x, int y)
    {
        sbyte sx = (sbyte)(byte)x, sy = (sbyte)(byte)y;
        // no bounds: y · 50 + x from the squares (+7); x −1 reads the row above's last square, a square just before the
        // first row the arena's header; further off 0 here
        int at = CombatArena.HeaderSize + sy * CombatArena.Width + sx;
        byte t = at >= 0 && at < Arena.Bytes.Length ? Arena.Bytes[at] : (byte)0;
        if (IsPodSpecial(t) || Dqk && t == DqkAcid)
        {
            foreach (var cl in PodClouds)
                for (int i = 1; i <= 9; i++)
                {
                    int d = PodCloudCells[i];
                    if (cl.Used[i] && (sbyte)(byte)cl.X + CombatTables.DirDx[d] == sx &&
                        (sbyte)(byte)cl.Y + CombatTables.DirDy[d] == sy)
                        t = cl.Under[i];
                }
        }
        else if (t == ArenaBuilder.Body)
            foreach (var b in Bodies)
                if ((byte)(b?.X ?? 0) == (byte)x && (byte)(b?.Y ?? 0) == (byte)y)
                    t = b?.Terrain ?? 0;
        return t;
    }

    /// <summary>Entry <paramref name="i"/> (1..) of the target list DS:A6E2 + 3i, set directly (a fight restored, tests).</summary>
    public void SetTargetAt(int i, Target t) => _targets[i] = t;

    /// <summary>
    /// PoD <c>tpov_00ec:2c22</c>(from, to), the distance in squares (Curse's <c>tpov_00ed:2708</c>,
    /// <see cref="Distance(EclCharacter, EclCharacter)"/>, on PoD's search): the list's 72 entries (0xD8 bytes from
    /// DS:A6E5) saved; line mode (+6) := 1; PoD's area search <see cref="PodAreaSearch"/> from <paramref name="from"/>'s
    /// square with its icon size (PoD <c>tpov_0135:0ca2</c> / <c>:0cca</c> / <c>:0cf2</c>; slot 0's when it has none),
    /// range 0xFF, no cone; line mode := 0; the first entry whose slot holds <paramref name="to"/> — or the last entry
    /// when none does — gives its distance shr 1; the entries put back, not the count (DS:A6E4 keeps the new one).
    /// </summary>
    public int DistancePod(EclCharacter from, EclCharacter to)
    {
        var saved = _targets.AsSpan(1, 72).ToArray();
        Arena.LineMode = 1;
        int s = Slot(from);
        PodAreaSearch((sbyte)_x[s], (sbyte)_y[s], 0xFF, 0xFF, s == 0 ? SlotCount : _size[s]);
        Arena.LineMode = 0;
        int i = 1;
        while (!ReferenceEquals(_creature[_targets[i].Slot], to) && i < TargetCount)
            i++;
        int dist = (byte)_targets[i].Dist >> 1;
        saved.CopyTo(_targets.AsSpan(1));
        return dist;
    }

    /// <summary>PoD <c>tpov_00ec:36c5</c>(from, to) and PoD <c>tpov_0135:1602</c> on squares: SotSB's direction
    /// (<see cref="DirectionTowardSotsb(int, int, int, int)"/>, strict diagonals, the eight tests asked 0..7).</summary>
    public static int DirectionTowardPod(int x, int y, int tx, int ty) => DirectionTowardSotsb(x, y, tx, ty);

    /// <summary><see cref="DirectionTowardPod(int, int, int, int)"/> from one creature's slot square to the other's.</summary>
    public int DirectionTowardPod(EclCharacter from, EclCharacter to)
    {
        var (x, y) = SlotPosition(Slot(from));
        var (tx, ty) = SlotPosition(Slot(to));
        return DirectionTowardPod(x, y, tx, ty);
    }
}


/// <summary>
/// Pools of Darkness v1.10 on the combat map (docs/re/pod-combat-ai.md sections 9 and 10): icons of up to six squares
/// (the table DS:3FC6, PoD <c>tpov_0135:0000</c>) and PoD's unit <c>tpov_0130</c>: the cone test PoD
/// <c>tpov_0130:0549</c>, the line PoD <c>tpov_0130:01a0</c> / PoD <c>tpov_0130:0247</c> (with the sign PoD <c>tpov_0130:0000</c>), the sight walk PoD <c>tpov_0130:03ec</c>,
/// the area search PoD <c>tpov_0130:08d7</c> and its sort PoD <c>tpov_0130:002e</c>. Taken when
/// <see cref="PodIconCells"/> is set (a PoD fight kit sets it); PoR, Curse and SotSB keep four cells.
/// Confirmed by <c>tools/scripts/pod_combat_map_oracle.py</c> (PodCombatMapProgramTests).
/// </summary>
public sealed partial class CombatMap
{
    /// <summary>PoD's icon cell table DS:3FC6 (72 bytes: per icon size 0..5 six (dx, dy) pairs, a dx below 0 ending
    /// the icon); null = the four-cell table of <see cref="CombatTables.IconDeltaBytes"/> (PoR, Curse, SotSB).</summary>
    public byte[]? PodIconCells { get; init; }

    /// <summary>The cells an icon may take: six on PoD (DS:3FC6, <see cref="PodCombatGeometry.MaxCells"/>), else the
    /// combat tables' count (four on PoR, Curse and SotSB).</summary>
    public int IconCells => PodIconCells is not null ? PodCombatGeometry.MaxCells : Tables.IconCellCount;

    /// <summary>Cell <paramref name="k"/> of an icon of <paramref name="size"/>: PoD <c>tpov_0135:0000</c> on a PoD map
    /// (a size past 5 reads past DS:3FC6 in the program: no cell here, rule (b)), else
    /// <see cref="CombatTables.IconCell"/>.</summary>
    public bool IconCell(int size, int k, out int dx, out int dy)
    {
        if (PodIconCells is { } t)
        {
            dx = dy = 0;
            if ((byte)size * 12 + k * 2 + 1 >= t.Length)
                // past DS:3FC6's six sizes the program reads on into the data segment: the kit's tables carry those
                // bytes (sizes 6 and 7, PoD's 96-byte IconDeltaBytes); without them no cell (rule (b))
                return Tables.IconCellCount == PodCombatGeometry.MaxCells && Tables.IconCell(size, k, out dx, out dy);
            return PodCombatGeometry.IconCell(t, (byte)size, k, out dx, out dy);
        }
        return Tables.IconCell(size, k, out dx, out dy);
    }

    /// <summary>
    /// PoD <c>tpov_0130:03ec</c>(x, y, var tx, var ty, var range): the sight walk from (x, y) to (tx, ty) on PoD's line
    /// (PoD <c>tpov_0130:01a0</c> / PoD <c>tpov_0130:0247</c> = Curse's <see cref="FightSpells.CotabLine"/>). The viewer's height is
    /// the sight height (terrain byte 1) of the start square; a second line from (0, height) to (the longer side,
    /// height) is stepped along with it, so the height stays the same. On each square from the start: when the arena's
    /// line mode (+6) is 0 and the square's blocking height (byte 2) is above the height, or the walked distance (a
    /// byte: 2 per step, 3 for a diagonal) is above 2 × range + 1 (16 bits, unsigned), the walk stops: (tx, ty) become
    /// that square, range the distance, false. Else at the line's end: range = the distance, true. Squares are read
    /// as y · 50 + x with no bounds (every caller stays on the map; off it, the terrain 0 here).
    /// </summary>
    public bool PodSightWalk(int x, int y, ref int tx, ref int ty, ref int range)
    {
        int limit = (ushort)(range * 2 + 1);
        var line = new FightSpells.CotabLine((sbyte)(byte)x, (sbyte)(byte)y, (sbyte)(byte)tx, (sbyte)(byte)ty);
        int height = Tables.SightHeight(CellOrZero((sbyte)(byte)x, (sbyte)(byte)y));
        while (true)
        {
            if ((Arena.LineMode == 0 && Tables.Blocking(CellOrZero(line.Cx, line.Cy)) > height) || line.Dist > limit)
            {
                tx = (sbyte)(byte)line.Cx;
                ty = (sbyte)(byte)line.Cy;
                range = line.Dist;
                return false;
            }
            if (!line.Step())
            {
                range = line.Dist;
                return true;
            }
        }
    }

    /// <summary>
    /// PoD <c>tpov_0130:08d7</c>(x, y, range, filter, size): the area search, Curse's <see cref="BuildTargetList"/> on
    /// six-cell icons: for every slot 1..count with a size, over each pair (its cell j outer, the viewer's cell k
    /// inner; cells with x below 0 skipped) in the cone <paramref name="filter"/> (PoD <c>tpov_0130:0549</c> =
    /// <see cref="IsDirToward"/>), the sight walk <see cref="PodSightWalk"/> from the viewer's cell toward the slot's with
    /// <paramref name="range"/>; a slot with any open line is listed (DS:A6E2 + 3i: slot, the shortest distance, a
    /// direction: <paramref name="filter"/> when below 8, else the first d = 0, 1, … whose cone holds the shortest pair).
    /// The viewer's own slot is listed too (distance 0). Then sorted (PoD <c>tpov_0130:002e</c>, Curse's sort).
    /// </summary>
    public void PodAreaSearch(int x, int y, int range, int filter, int size)
    {
        var my = Cells(x, y, size);
        TargetCount = 0;
        for (int i = 1; i <= SlotCount && i <= MaxSlots; i++)
        {
            if (_size[i] == 0)
                continue;
            var tg = Cells((sbyte)_x[i], (sbyte)_y[i], _size[i]);
            bool found = false;
            int best = 0xFF, bestK = 0, bestJ = 0;
            for (int j = 0; j < IconCells; j++)
            {
                if (tg[j] is not var (gx, gy) || gx < 0)
                    continue;
                for (int k = 0; k < IconCells; k++)
                {
                    if (my[k] is not var (mx, myy) || mx < 0)
                        continue;
                    if (!IsDirToward(mx, myy, gx, gy, filter))
                        continue;
                    int tx = gx, ty = gy, dist = (ushort)range;
                    if (!PodSightWalk(mx, myy, ref tx, ref ty, ref dist))
                        continue;
                    found = true;
                    if (dist < best)
                    {
                        best = dist;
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
                    dir++; // rule (b): the program's loop has no end; direction 8 always holds on the map
            }
            _targets[++TargetCount] = new Target(i, (byte)best, dir);
        }
        SortTargets();
    }

    /// <summary>The creatures of <see cref="Targets"/> in order (PoD's list DS:A6E2 + 3i read through the slot
    /// pointers DS:A583 + 4·slot).</summary>
    public IReadOnlyList<EclCharacter> TargetCreatures() =>
        Targets.Select(t => _creature[t.Slot]).OfType<EclCharacter>().ToList();
}
