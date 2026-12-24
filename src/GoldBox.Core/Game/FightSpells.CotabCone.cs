using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Curse of the Azure Bonds v1.3: the cone tpov_00c2:17cf (Fear 84, Cone of Cold 92, item power 98) with Curse's line
// walk tpov_011c:01a5 / :024c and its sight walk :03f1 (docs/re/cotab-spells.md section 14), confirmed under emulation on
// made-up combat maps (cotab_spell_oracle.py, kind "highcone").
public sealed partial class FightSpells
{
    /// <summary>
    /// Curse's line (<c>tpov_011c:01a5</c> starts it, <c>:024c</c> steps it): +0 / +2 start, +4 / +6 end, +8 error
    /// (0 at the start), +0x0A / +0x0C |dx| / |dy|, +0x0E / +0x10 the current cell, +0x12 / +0x14 the steps (signs),
    /// +0x16 the distance (a byte: 2 per step, 3 for a diagonal), +0x17 the direction of the last step (DS:255A by the
    /// step's dy + 1, dx + 1). Unlike PoR's 0x2FCF2 the error starts at 0, the major axis is x when |dx| ≥ |dy|, and
    /// the minor axis steps when 2 × the minor sum reaches the major length.
    /// </summary>
    public sealed class CotabLine
    {
        public short Sx, Sy, Ex, Ey, Err, Adx, Ady, Cx, Cy, StepX, StepY;
        public byte Dist, Dir;

        /// <summary>DS:255A: the direction of a step by (dy + 1) × 3 + (dx + 1).</summary>
        private static readonly byte[] Dirs = [7, 0, 1, 6, 8, 2, 5, 4, 3];

        public CotabLine(int sx, int sy, int ex, int ey)
        {
            Sx = (short)sx; Sy = (short)sy; Ex = (short)ex; Ey = (short)ey;
            Cx = Sx; Cy = Sy;
            Adx = (short)Math.Abs(Ex - Sx);
            Ady = (short)Math.Abs(Ey - Sy);
            StepX = (short)Math.Sign(Ex - Sx);
            StepY = (short)Math.Sign(Ey - Sy);
        }

        /// <summary><c>tpov_011c:024c</c>: one step; false (nothing moved) at the end.</summary>
        public bool Step()
        {
            int dx = 1, dy = 1;
            bool moved = false;
            if (Adx < Ady)
            {
                if (Cy != Ey)
                {
                    Cy += StepY;
                    dy = StepY + 1;
                    Err = (short)(Err + 2 * Adx);
                    Dist += 2;
                    if (Ady <= Err)
                    {
                        Err = (short)(Err - 2 * Ady);
                        Cx += StepX;
                        dx = StepX + 1;
                        Dist++;
                    }
                    moved = true;
                }
            }
            else if (Cx != Ex)
            {
                Cx += StepX;
                dx = StepX + 1;
                Err = (short)(Err + 2 * Ady);
                Dist += 2;
                if (Adx <= Err)
                {
                    Err = (short)(Err - 2 * Adx);
                    Cy += StepY;
                    dy = StepY + 1;
                    Dist++;
                }
                moved = true;
            }
            Dir = Dirs[dy * 3 + dx];
            return moved;
        }
    }

    /// <summary>DS:0A12 / 0A1A and DS:0A22 / 0A2A: the two side points of the cone's far end by the direction (dx, dy).</summary>
    private static readonly sbyte[] ConeSide1X = [-1, 0, 0, 1, 1, 0, 0, -1], ConeSide1Y = [0, -1, -1, 0, 0, 1, 1, 0],
        ConeSide2X = [1, 1, 0, 0, -1, -1, 0, 0], ConeSide2Y = [0, 0, 1, 1, 0, 0, -1, -1];

    /// <summary>
    /// <c>tpov_00c2:17cf</c>(caster x, caster y, aim x, aim y, width, length): the cone from the current character's
    /// square (the spells; the breaths 0x5A / 0x80 pass the breather's, <paramref name="origin"/>) towards the aimed square (<see cref="Aim"/>, DS:7573 / 7574), on the combat map. Rebuilds the targets.
    /// <list type="number">
    /// <item>The line from the caster to the aim is walked and each step's direction kept (the path).</item>
    /// <item>The aim moves on along the path, over and over, while the distance (from the walk, + 2 per straight and
    /// + 3 per diagonal path step) is below 2 × length (a byte) and the aim lies strictly inside the arena (x 1..48,
    /// y 1..23); then it is clamped to x 0..49, y 0..24.</item>
    /// <item>The sight walk <c>tpov_011c:03f1</c> from the caster cuts the aim back to the first cell that blocks the
    /// caster's sight (unless the arena's line mode +6 is set). Its range is a word the program never sets (stack
    /// residue, <see cref="CotabConeResidue"/>, passed as <paramref name="range"/> only by the program's way): an
    /// original bug, fixed: Core walks with no range limit.</item>
    /// <item>The main line from the caster to that end: each cell's creature slot (the grid DS:6871,
    /// <c>tpov_0121:0505</c>) is listed once; the direction of the last step that found a slot is kept. <b>Original
    /// bug, fixed:</b> the program's "already listed" flag is never cleared on this line, so after the first slot met
    /// twice (a big creature) no later creature on it is listed; Core tests each cell afresh.</item>
    /// <item>Width above 1: a line from the caster to the end + DS:0A22 / 0A2A[direction] (clamped) lists its slots
    /// (<c>:1702</c>, once each); width above 2 also one to the end + DS:0A12 / 0A1A[direction]. With no slot on the
    /// main line the direction is a byte the program never set (its local BP − 0x76, the byte after the range word):
    /// an original bug, fixed: Core uses the main line's last step. The program's way
    /// (<see cref="CotabConeSideResidue"/>, <paramref name="sideDir"/>) reads the four tables past their 8 entries
    /// with it (<see cref="CotabConeSideData"/>).</item>
    /// <item>The targets DS:744E / 744F: the listed slots' creatures (DS:6D4F), the current character left out.</item>
    /// </list>
    /// False when there is no map (nothing changed).
    /// </summary>
    internal bool CotabCone(int length, int width, (int X, int Y)? origin = null, ushort? range = null, byte? sideDir = null,
        Action<int, int, List<int>>? podEndArea = null)
    {
        if (_fight?.Geometry is not CombatMap map || Current is not { } cur || (origin is null && !map.OnMap(cur)))
        {
            Diag("(b) a host without that part (play wires it): Curse's cone (tpov_00c2:17cf) needs the combat map; skipped");
            return false;
        }
        if (Dkk)
            range ??= (byte)(length << 1); // tpov_00a3:1886 sets the word Curse's and CoK's cones leave unset
        var (cxp, cyp) = origin ?? map.Position(cur);
        sbyte cx = (sbyte)cxp, cy = (sbyte)cyp, ax = (sbyte)Aim.X, ay = (sbyte)Aim.Y;
        // 1. the path (each line's set-up: Curse tpov_00c2:1676, PoD tpov_00bb:15dd, the same code: the four bytes
        // sign-extended into the line record and its start, Curse tpov_011c:01a5 / PoD tpov_0130:01a0)
        var line = new CotabLine(cx, cy, ax, ay);
        var path = new List<byte>();
        while (line.Step())
            path.Add(line.Dir);
        // 2. the aim moves on
        byte d = line.Dist, len2 = (byte)(length * 2);
        int i = 0;
        while (d < len2)
        {
            if (!(ax < 0x31 && ax > 0 && ay < 0x18 && ay > 0))
                break;
            if (path.Count == 0)
            {
                // Aimed at the caster's own square: no path. An original bug, fixed: the aim stays (the program
                // walks on with the bytes of its frame, CotabConeOwnSquare).
                if (CotabAsProgram)
                    CotabConeOwnSquare(cx, cy, ref ax, ref ay, d, len2);
                break;
            }
            byte dir = path[i];
            d += (byte)(dir % 2 == 0 ? 2 : 3);
            ax = (sbyte)(ax + CombatTables.DirDx[dir]);
            ay = (sbyte)(ay + CombatTables.DirDy[dir]);
            i = i == path.Count - 1 ? 0 : i + 1;
        }
        Clamp(ref ax, ref ay);
        // 3. the sight walk tpov_011c:03f1: no range limit (the fix); the program's residue word under CotabAsProgram
        SightWalk(map, cx, cy, ref ax, ref ay, range);
        // 4. the main line
        var listed = new List<int>();
        byte lastDir = 0;
        bool found = false, sticky = false;
        line = new CotabLine(cx, cy, ax, ay); // the set-up Curse tpov_00c2:1676 / PoD tpov_00bb:15dd
        byte mainDir = 0;
        while (line.Step())
        {
            mainDir = line.Dir;
            int slot = SlotAt(map, line.Cx, line.Cy);
            if (slot == 0)
                continue;
            bool dup = listed.Contains(slot);
            if (CotabAsProgram)
            {
                if (listed.Count == 0)
                    sticky = false;
                else if (dup)
                    sticky = true;
                dup = sticky;
            }
            if (!dup)
                listed.Add(slot);
            lastDir = line.Dir;
            found = true;
        }
        // 5. the sides (PoD: width 0xFF is the area search at the end square instead, FightSpells.PodCone)
        if (podEndArea is not null && width == 0xFF)
            podEndArea(ax, ay, listed);
        else if (width > 1)
        {
            sbyte s1x, s1y, s2x, s2y;
            if (!found && sideDir is { } stale && CotabConeSideData is { Length: >= 0x118 } ds)
            {
                // the program's way: the byte the cast's flight left, as an index from each table's start
                s1x = (sbyte)(ax + (sbyte)ds[stale]);
                s1y = (sbyte)(ay + (sbyte)ds[8 + stale]);
                s2x = (sbyte)(ax + (sbyte)ds[0x10 + stale]);
                s2y = (sbyte)(ay + (sbyte)ds[0x18 + stale]);
            }
            else
            {
                if (!found)
                {
                    if (CotabAsProgram)
                        Diag("(b) stack residue: Curse's cone with no creature on its main line: the program's direction is a stack byte not modelled here; Core takes the main line's direction (the fix)");
                    lastDir = mainDir; // the fix
                }
                s1x = (sbyte)(ax + ConeSide1X[lastDir]);
                s1y = (sbyte)(ay + ConeSide1Y[lastDir]);
                s2x = (sbyte)(ax + ConeSide2X[lastDir]);
                s2y = (sbyte)(ay + ConeSide2Y[lastDir]);
            }
            Clamp(ref s1x, ref s1y);
            Clamp(ref s2x, ref s2y);
            Side(map, listed, cx, cy, s2x, s2y);
            if (width > 2)
                Side(map, listed, cx, cy, s1x, s1y);
        }
        // 6. the targets
        Targets.Clear();
        foreach (int slot in listed)
        {
            var c = map.SlotCreature(slot);
            if (!ReferenceEquals(c, cur))
                Targets.Add(c);
        }
        return true;

        // Curse tpov_00c2:16b7, PoD tpov_00bb:161e (the same code): a square clamped to x 0..49, y 0..24, signed
        static void Clamp(ref sbyte x, ref sbyte y)
        {
            if (x > 0x31)
                x = 0x31;
            else if (x < 0)
                x = 0;
            if (y > 0x18)
                y = 0x18;
            else if (y < 0)
                y = 0;
        }
    }

    /// <summary>
    /// DS:2696 and the 0x110 bytes from there (the step tables DS:2696 / 269F by direction 0..8 and what follows them
    /// in the program's data), for the program's way with a cone aimed at the caster's own square
    /// (<see cref="CotabConeOwnSquare"/>): set by tests that replay the program (the oracle's fixture carries them).
    /// </summary>
    internal byte[]? CotabConeDirData { get; set; }

    /// <summary>
    /// The program's way with a cone aimed at the caster's own square (docs/re/cotab-spells.md section 15 step 2; oracle kind
    /// "selfcone"): the path holds no step, so its last index (the count − 1, a byte) is 255 and the walk reads 256
    /// bytes from the path's start BP − 0x55 in turn, whatever they are: + 2 for 0, 2, 4, 6, + 3 for 1, 3, 5, 7,
    /// nothing for any other value, and the aim moves by DS:2696[byte] / DS:269F[byte], read unchecked. Those bytes
    /// are, on a cast that made its flight: the 50 of the path (BP − 0x53), left by the flight's direction list (8,
    /// no step); BP − 0x21 the last index 0xFF; − 0x20 the index itself (51); − 0x1F the distance so far (0: the
    /// distance grows by 2, and the step is then read again from the same byte, now 2: east); − 0x1E a byte not yet
    /// set (8 from the flight); − 0x1D the stop flag (0); from − 0x1C the cone's line (words: start, end, error, |dx|,
    /// |dy|, cell, signs; the distance 0 and the direction 8), a line of no length on the caster's square: its zeros
    /// step the aim north, and the caster's x and y, read as directions, move it by whatever the tables hold there.
    /// Past the line (BP − 4 and up: four unset bytes, the saved BP, the return address; reached with a length of 19
    /// squares and more) the frame is not modelled; neither is a cone with no flight before it (the breaths): rule (b) stack residue,
    /// Core reports it and stops the walk.
    /// </summary>
    private void CotabConeOwnSquare(sbyte cx, sbyte cy, ref sbyte ax, ref sbyte ay, byte d, byte len2)
    {
        if (CotabConeDirData is not { Length: >= 0x110 } data || !_cotabCastFlight || !CotabConeFlightResidue)
        {
            Diag("(b) stack residue: Curse's cone aimed at the caster's own square: the program walks on with stack bytes not modelled here; Core stops there");
            return;
        }
        byte ux = (byte)cx, uy = (byte)cy;
        byte[] own = [ux, 0, uy, 0, ux, 0, uy, 0, 0, 0, 0, 0, 0, 0, ux, 0, uy, 0, 0, 0, 0, 0, 0, 8];
        for (int i = 0; d < len2 && ax < 0x31 && ax > 0 && ay < 0x18 && ay > 0; i++)
        {
            if (i >= 55 + own.Length)
            {
                Diag("(b) stack residue: Curse's cone aimed at the caster's own square: the walk reads past the cone's line; Core stops there");
                return;
            }
            byte v = i switch { < 50 => 8, 50 => 0xFF, 51 => 51, 52 => d, 53 => 8, 54 => 0, _ => own[i - 55] };
            if (v is 0 or 2 or 4 or 6)
                d += 2;
            else if (v is 1 or 3 or 5 or 7)
                d += 3;
            if (i == 52)
                v = d; // the byte is the distance itself, read again after the add
            ax = (sbyte)(ax + (sbyte)data[v]);
            ay = (sbyte)(ay + (sbyte)data[9 + v]);
        }
    }

    /// <summary><c>tpov_0121:0505</c>: the slot on a cell of the grid DS:6871; 0 off the arena (x 0..49, y 0..24).</summary>
    private static int SlotAt(CombatMap map, int x, int y) => x is >= 0 and <= 0x31 && y is >= 0 and <= 0x18 ? map.SlotAt(x, y) : 0;

    /// <summary><c>tpov_00c2:1702</c> (PoD <c>tpov_00bb:1669</c>, the same code with PoD's cell read
    /// <c>tpov_0135:060f</c>): a line from the caster to (<paramref name="ex"/>, <paramref name="ey"/>); each cell's
    /// slot is listed once (the list's first entry equal to it, or its first empty entry, takes it).</summary>
    private static void Side(CombatMap map, List<int> listed, int cx, int cy, int ex, int ey)
    {
        var line = new CotabLine(cx, cy, ex, ey);
        while (line.Step())
        {
            int slot = SlotAt(map, line.Cx, line.Cy);
            if (slot != 0 && !listed.Contains(slot))
                listed.Add(slot);
        }
    }

    /// <summary>
    /// The cone's range word (its local BP − 0x78, which <c>tpov_00c2:17cf</c> passes to the sight walk and never
    /// writes; docs/re/cotab-spells.md section 15 step 3) as the program leaves it on a cast through <c>tpov_00c2:12e1</c> in a
    /// fight: the last routine to use that stack is the cast's flight <c>tpov_00ed:1aa4</c>(caster's square, the aim,
    /// 4 frames, 30 ms), run between the pick and the spell's routine. Its frame holds a line from the caster × 3 to the
    /// aim × 3 (BP − 0xAC, Curse's line <see cref="CotabLine"/>) and the list of that line's step directions (BP − 0x94,
    /// 0x94 bytes filled with 8, then each step's direction, and 8 for the step that ended it). Each routine's frame puts
    /// the cone's word elsewhere in it: Fear (84) on the line's y step (+0x14: 1, −1 or 0), Cone of Cold (92) on the
    /// directions of steps 14 and 15, item power 98 on steps 10 and 11. The walk stops after 2 × word + 1 (a word)
    /// half squares: Fear's cone ends two squares out when the aim lies south of the caster, one square out on the
    /// caster's row, and has no limit northwards; the other two only with a long enough path whose second step there
    /// goes north (direction 0). Null (no limit, the fix) unless <see cref="CotabAsProgram"/>, and for the breaths
    /// (no cast, no flight). Confirmed under emulation on the whole cast (kind "playercone": the player's Aim with keys
    /// and the computer's, the flight run).
    /// </summary>
    internal ushort? CotabConeResidue(int spell) => CotabConeResidueAt(spell);

    /// <summary>Set by <see cref="CastNow"/> while the routine of a cast that made its flight in a fight runs.</summary>
    private bool _cotabCastFlight;

    /// <summary>Off for replays of oracles that trap the cast's flight and force the cone's word (the handler oracle).</summary>
    internal bool CotabConeFlightResidue { get; set; } = true;

    /// <summary>For tests: the word as if the cast's flight had just run.</summary>
    internal ushort? CotabConeResidueAfterFlight(int spell)
    {
        _cotabCastFlight = true;
        try { return CotabConeResidueAt(spell); } finally { _cotabCastFlight = false; }
    }

    /// <summary>For tests: the side direction's byte as if the cast's flight had just run.</summary>
    internal byte? CotabConeSideResidueAfterFlight(int spell)
    {
        _cotabCastFlight = true;
        try { return CotabConeSideResidue(spell); } finally { _cotabCastFlight = false; }
    }

    /// <summary>For tests: the spell's routine as <see cref="CastNow"/> runs it after the cast's flight in a fight.</summary>
    internal void RoutineAfterFlight(int spell, EclCharacter caster)
    {
        _cotabCastFlight = true;
        try { Routine(spell, caster); } finally { _cotabCastFlight = false; }
    }

    private ushort? CotabConeResidueAt(int spell) => CotabConeFrame(spell) is { } f ? (ushort)(f[0] | f[1] << 8) : null;

    /// <summary>
    /// The cone's side direction (its local BP − 0x76, the byte after the range word) as the cast's flight left it,
    /// which the program reads when no creature stands on the cone's middle line (docs/re/cotab-spells.md section 15 step 5):
    /// Fear (84) finds the flight line's distance byte there (+0x16: 2 per step, 3 per diagonal step on the line
    /// from the caster × 3 to the aim × 3, so 6 and up), Cone of Cold (92) the direction of the flight's step 16 (8
    /// past the line's end). The program indexes its four 8-entry tables DS:0A12.. with it unchecked
    /// (<see cref="CotabConeSideData"/>). Null as <see cref="CotabConeResidue"/> is.
    /// </summary>
    internal byte? CotabConeSideResidue(int spell) => CotabConeFrame(spell) is { } f ? f[2] : null;

    /// <summary>
    /// DS:0A12 and the 0x118 bytes from there (the four side tables and what follows them in the program's data), for
    /// the program's way with the side direction unset: set by tests that replay the program (the oracle's fixture
    /// carries the bytes). Null: Core's fix (the middle line's last step) is used.
    /// </summary>
    internal byte[]? CotabConeSideData { get; set; }

    /// <summary>The three bytes of the flight's dead frame under the cone's BP − 0x78..− 0x76 (the range word, the side
    /// direction).</summary>
    private byte[]? CotabConeFrame(int spell)
    {
        if (!CotabAsProgram || !_cotabCastFlight || !CotabConeFlightResidue || _fight?.Geometry is not CombatMap map || Current is not { } cur || !map.OnMap(cur))
            return null;
        int at = spell switch { 84 => 0, 92 => 14, 98 => 10, _ => -1 };
        if (at < 0)
            return null;
        var (cx, cy) = map.Position(cur);
        var flight = new CotabLine((sbyte)cx * 3, (sbyte)cy * 3, (sbyte)Aim.X * 3, (sbyte)Aim.Y * 3);
        var dirs = new byte[0x94];
        Array.Fill(dirs, (byte)8);
        for (int i = 0; i < dirs.Length; i++)
        {
            bool moved = flight.Step();
            dirs[i] = flight.Dir;
            if (!moved)
                break;
        }
        return spell == 84
            ? [(byte)flight.StepY, (byte)(flight.StepY >> 8), flight.Dist]
            : [dirs[at], dirs[at + 1], dirs[at + 2]];
    }

    /// <summary>
    /// <c>tpov_011c:03f1</c> as the cone calls it: from the caster's cell, while the arena's line mode +6 is set or the
    /// current cell's blocking height (terrain byte 2) is at most the sight height of the caster's cell (byte 1), and
    /// the line's distance (a byte) is at most 2 × <paramref name="range"/> + 1 (a word; none when null), the line
    /// steps; at its end the aim stays. Else the aim becomes the current cell.
    /// </summary>
    private static void SightWalk(CombatMap map, int cx, int cy, ref sbyte ax, ref sbyte ay, ushort? range = null)
    {
        var line = new CotabLine(cx, cy, ax, ay);
        int sight = map.Tables.SightHeight(Cell(map, cx, cy));
        int limit = range is { } r ? (ushort)(r * 2 + 1) : int.MaxValue;
        while ((map.Arena.LineMode != 0 || map.Tables.Blocking(Cell(map, line.Cx, line.Cy)) <= sight) && line.Dist <= limit)
            if (!line.Step())
                return;
        ax = (sbyte)line.Cx;
        ay = (sbyte)line.Cy;
    }

    private static byte Cell(CombatMap map, int x, int y) => CombatArena.InArena(x, y) ? map.Arena[x, y] : (byte)0;

    /// <summary>tpov_00c2:5550 Cone of Cold: n = (casting level + 1) div 2, at least 1; the cone (n, width 2); then level
    /// d4 (count to DS:6FB2) + level, element 10, the plain resolution.</summary>
    private void CotabConeOfCold(int spell, EclCharacter caster)
    {
        byte level = CasterLevel(spell);
        byte n = (byte)((level + 1) >> 1);
        if (n == 0)
            n = 1;
        if (!CotabCone(n, 2, range: CotabConeResidue(92), sideDir: CotabConeSideResidue(92)))
            return;
        F.DamageDice = level;
        byte d = (byte)(level + Dice(level, 4));
        Resolve(spell, 0, false, d, 10, caster);
    }

    /// <summary>
    /// tpov_00c2:4ae2 Fear: the cone (6, width 3); each target (no nil test) saves (type 4); failed: 0x8E for the duration
    /// of 84 (<c>22e1</c>: param 0, removal call, a save negates), then whether it took or not its combat record's
    /// turned +0x10 = 1, +0x198 = 1, an NPC byte +0xF7 under 0x80 becomes 0xB3 and its last target +0x0A is nil; saved:
    /// its message.
    /// </summary>
    private void CotabFear(int spell)
    {
        if (!CotabCone(6, 3, range: CotabConeResidue(84), sideDir: CotabConeSideResidue(84)))
            return;
        FearTargets(spell, 0x8E);
    }

    /// <summary>
    /// <c>tpov_00ba:44ed</c> (id 84) Fear, CoK: Curse's <c>tpov_00c2:4ae2</c> instruction for instruction (decompiles
    /// compared, s222 S1) on CoK's cone <c>tpov_00ba:1903</c>(6, 3, the aim DS:710F, the caster's square)
    /// (<see cref="CokCone"/>, no stack residue: the fix as in Curse) and CoK's effect 0x6F (Curse 0x8E); the
    /// combat record +0x10, auto byte +0x18B, NPC byte +0xE7 and last target +0x0A are the layout's fields. Program
    /// oracle: <c>cok_effects_d7_oracle.py</c>'s fear trials (s226; CokEffectsD7Tests.Fear_44ed_matches_the_program).
    /// </summary>
    private void CokFear(int spell)
    {
        if (!CokCone(6, 3))
            return;
        FearTargets(spell, 0x6F);
    }

    private void FearTargets(int spell, byte effect)
    {
        foreach (var t in Targets.ToList())
        {
            if (t is null)
                continue;
            bool saved = Effects.SavingThrow(t, 4, 0);
            if (saved || (Gtsf && EffectHandlers.FindEffect(t, 0x85) is not null)) // tpov_00d3:500e: 0x85 fears nothing
            {
                Event?.Invoke(t, spell, EffectEvent.Unaffected);
                continue;
            }
            Effects.AddEffectWithMessage(t, effect, Duration(0x54), 0, true, 1, saved, EffectEvent.EffectGained,
                SpellText(spell));
            var rec = F.Record(t);
            rec[CombatRecord.Turned] = 1;
            t[CreatureField.AutoCombat] = 1;
            if (t[CreatureField.Npc] < 0x80)
                t[CreatureField.Npc] = 0xB3;
            rec.Other = null;
            if (Gtsf)
                Effects.GtsfRelease(t); // tpov_00f4:1971: nobody is held by who runs
        }
    }

    /// <summary>DS:3E04 (1 in v1.3, read only by tpov_00c2:5727): the save reduction of item power 98's damage.</summary>
    public const byte Cotab98Reduction = 1;

    /// <summary>tpov_00c2:5727 (item power 98): the cone (3, width 1); each target 6d6 (count to DS:6FB2) through
    /// <c>tpov_00e3:1fba</c> with the reduction DS:3E04 and "saved" for a creature type +0x11A other than 0x12 (so with
    /// reduction 1 only type 0x12 is hurt).</summary>
    private void Cotab98(int spell)
    {
        if (!CotabCone(3, 1, range: CotabConeResidue(98)))
            return;
        foreach (var t in Targets.ToList())
        {
            if (t is null)
                continue;
            bool saved = t[CreatureField.CreatureType] != 0x12;
            F.DamageDice = 6;
            Effects.NonWeaponDamage(t, Dice(6, 6), Cotab98Reduction, saved);
        }
    }
}
