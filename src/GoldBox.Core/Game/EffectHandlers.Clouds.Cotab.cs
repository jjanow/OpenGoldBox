using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// One cloud of Curse's cloud lists (DS:7575, DS:7579; 0x1E-byte nodes from GetMem, docs/re/cotab-fight.md "The
/// clouds"): +0 caster, +4 next, +7 + i the terrain under cell i, +0x10 + i "cell i was clouded" (i = 1..9; the first
/// list uses 1..4), +0x1A / +0x1B the aimed square, +0x1C the caster's cloud number. Built by the spells Stinking Cloud
/// (<c>tpov_00c2:27eb</c>) and Cloud Kill (<c>:4f95</c>); ended by handlers 40 (<c>tpov_0064:0c1d</c>) and 91 (<c>tpov_0064:1ab9</c>).
/// </summary>
public sealed class CotabCloud
{
    public required EclCharacter Caster { get; init; }
    public int Index { get; init; }
    public int X { get; init; }
    public int Y { get; init; }
    /// <summary>+7 + i: the terrain the cloud covered (index 1..9).</summary>
    public byte[] Under { get; } = new byte[10];
    /// <summary>+0x10 + i: the cell was clouded (index 1..9).</summary>
    public bool[] Used { get; } = new bool[10];
    /// <summary>Not the program's: the arena cell as the screen showed it before the cloud's terrain was written (index
    /// 1..9); the Client keeps it on screen while the cloud's line types (the map is drawn again after it).</summary>
    public byte[] Shown { get; } = new byte[10];
    /// <summary>+0x1D: Dispel Magic failed against this cloud once (<c>tpov_00c2:31e4</c>); it is never tested again.</summary>
    public bool DispelTried { get; set; }
    /// <summary>PoD's node (DS:AE5D, 0x1F bytes) +0x1C: the rounds left, signed (PoD <c>tpov_00e2:237b</c>(0) counts it
    /// down and ends the cloud below 2); 0xFF = dispelled (PoD Dispel Magic <c>tpov_00bb:3012</c>; <c>:237b</c>(1) ends
    /// it).</summary>
    public byte PodRounds { get; set; }
    /// <summary>PoD's node +0x1D: the cloud's level, Dispel Magic's roll against the caster (PoD
    /// <c>tpov_00bb:2f81</c>).</summary>
    public byte PodLevel { get; set; }
    /// <summary>PoD's node +0x1E: the square type the cloud's cells get (0x1D Stinking Cloud, 0x1C Cloudkill, 0x1B Blade
    /// Barrier), laid by PoD <c>tpov_00bb:2860</c> and drawn again by <c>tpov_00e2:22b0</c>.</summary>
    public byte PodTerrain { get; set; }

    /// <summary>DS:27D9 + i (i = 1..4): the first list's cells, from the aimed square: centre, east, south-east, south
    /// (a 2 × 2 block, as PoR's DS:290D).</summary>
    public static readonly int[] Cells1 = [0, 8, 2, 3, 4];

    /// <summary>DS:27D9 + i (i = 1..9): the first list's table read on past its four cells (into the second's), as
    /// Dispel Magic (<c>tpov_00c2:31e4</c>) reads it for both lists.</summary>
    public static readonly int[] Cells1Extended = [0, 8, 2, 3, 4, 8, 0, 1, 2, 3];

    /// <summary>DS:27DD + i (i = 1..9): the second list's cells: centre, then the eight directions (a 3 × 3 block).</summary>
    public static readonly int[] Cells2 = [0, 8, 0, 1, 2, 3, 4, 5, 6, 7];

    /// <summary>DS:27DA + i (i = 1..4): the directions the cloud search <c>tpov_00e3:0d03</c> pairs with the flags
    /// +0x10 + i, one entry on from <see cref="Cells1"/> (an original bug, fixed: <see cref="EffectHandlers.CotabCloudCaster"/>).</summary>
    public static readonly int[] SearchCells = [0, 2, 3, 4, 8];

    public (int X, int Y) Cell(int[] cells, int i) =>
        (X + CombatTables.DirDx[cells[i]], Y + CombatTables.DirDy[cells[i]]);
}

/// <summary>
/// The calls out of Curse's terrain <c>tpov_00e3:0e47</c> (<see cref="EffectHandlers.TerrainCotab(EclCharacter, bool)"/>),
/// each its own routine; <see cref="EffectHandlers"/> implements them.
/// </summary>
public interface ICotabTerrainCalls
{
    /// <summary><c>tpov_00e3:12f1</c>(c, type, modifier): the saving throw, true when saved.</summary>
    bool Save(EclCharacter c, int type, int modifier);
    /// <summary><c>tpov_00e3:22e1</c>(c, id, minutes, param, on-remove, save negates, saved, text): the effect with its
    /// message (PoR's 0x2C540).</summary>
    void AddWithMessage(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove, byte saveNegates, bool saved,
        EffectEvent message, string text);
    /// <summary><c>tpov_00e3:00c7</c>: the handler of <paramref name="id"/> with the record (null = nil).</summary>
    void Handler(byte id, EclCharacter c, byte[]? node);
    /// <summary><c>tpov_00ed:1788</c>(c, text, row 10) and the pause <c>root:57f9</c>: "is poisoned".</summary>
    void Poisoned(EclCharacter c);
    /// <summary><c>tpov_00e3:13f0</c>(c, id, minutes, param, on-remove): the effect added, no message.</summary>
    void AddEffect(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove);
    /// <summary><c>tpov_00e3:0014</c>(c, status, text): the creature drops with that status ("is killed").</summary>
    void Dies(EclCharacter c, byte status);
}

public sealed partial class EffectHandlers : ICotabTerrainCalls
{
    /// <summary>DS:7575: Curse's first cloud list (the stinking cloud's, 2 × 2 cells, terrain 0x1E), oldest first.</summary>
    public List<CotabCloud> CotabClouds { get; } = [];
    /// <summary>DS:7579: Curse's second cloud list (3 × 3 cells, terrain 0x1C: the cloudkill's), oldest first.</summary>
    public List<CotabCloud> CotabClouds2 { get; } = [];

    /// <summary>The calls out of <see cref="TerrainCotab(EclCharacter, bool)"/>; null = this engine's own.</summary>
    public ICotabTerrainCalls? CotabTerrainCalls { get; set; }

    /// <summary>[Test seam] Run <see cref="CotabCloudCaster"/> with the program's cell pairing (the original bug).</summary>
    internal bool CotabCloudSearchAsOriginal { get; set; }

    /// <summary>
    /// Curse's terrain <c>tpov_00e3:0e47(moved, c)</c>, for a creature in play; the cells under it are read with Curse's
    /// probe in place (<see cref="CombatMap.ProbeCotab"/>, direction 8): one of 0x1E (stinking cloud) and one of 0x1C.
    /// <list type="number">
    /// <item>On 0x1E and <paramref name="moved"/> (after a step; the end of round passes 0), with none of the effects
    /// 0x1F, 0x20, 0x6F, 0x7D (PoR also tests 0x1E): a saving throw (type 0, modifier 0). Failed: the current creature
    /// (DS:6520) becomes the cloud's caster for the call (<see cref="CotabCloudCaster"/>), nausea 0x1F for 1d4 + 1
    /// minutes (param 0xFF, no removal call, save does not negate), then its handler with the record found by a search
    /// for 0x1F; the current creature is put back. Saved: the same with coughing 0x1E for 1 minute, and the handler
    /// of 0x1E with a nil record (the program passes the out pointer of its last 0x7D search, not found).</item>
    /// <item>Then, on 0x1C and still in play: by the level byte +0xE5 (signed): 0–4 die; 5 a saving throw (type 0,
    /// modifier −4), 6 (type 0, modifier 0): failed die; others nothing. To die: "is poisoned" (row 10, pause),
    /// effect 0x37 (0 minutes, param 0xFF, no removal call), status 6 ("is killed").</item>
    /// </list>
    /// </summary>
    public void TerrainCotab(EclCharacter c, bool moved)
    {
        if (Dkk && Map is { } dkk)
        {
            if (c[InPlay] != 0 && dkk.ProbeCotab(c, CombatTables.Center) is var on)
                TerrainDkk(c, moved, on.Has1E, on.Has1C); // tpov_00c5:0c65; the probe names DKoK's 0x1D and 0x1C so
            return;
        }
        if (Cok)
        {
            TerrainCok(c, moved); // tpov_00db:0dc3, EffectHandlers.Clouds.Cok.cs
            return;
        }
        if (c[InPlay] == 0)
            return;
        var calls = CotabTerrainCalls ?? this;
        if (Map is not { } map)
        {
            if (InCombat)
                Diag("(b) a host without that part (play wires it): Curse terrain check needs the combat map; skipped");
            return;
        }
        var probe = map.ProbeCotab(c, CombatTables.Center);
        if (probe.Has1E && moved && FindEffect(c, 0x1F) is null && FindEffect(c, 0x20) is null &&
            FindEffect(c, 0x6F) is null && FindEffect(c, 0x7D) is null)
        {
            bool saved = calls.Save(c, 0, 0);
            var current = F.Current;
            var (x, y) = map.Position(c);
            F.Current = CotabCloudCaster(x, y);
            if (!saved)
            {
                ushort minutes = (ushort)(Dice(1, 4) + 1);
                calls.AddWithMessage(c, 0x1F, minutes, 0xFF, false, 0, saved, EffectEvent.EffectGained, EffectTexts.Nausea);
                if (FindEffect(c, 0x1F) is { } node)
                    calls.Handler(0x1F, c, node);
            }
            else
            {
                calls.AddWithMessage(c, 0x1E, 1, 0xFF, false, 0, saved, EffectEvent.Coughing, EffectTexts.Coughs);
                if (FindEffect(c, 0x1E) is not null)
                    calls.Handler(0x1E, c, null);
            }
            F.Current = current;
        }
        if (probe.Has1C && c[InPlay] != 0)
        {
            sbyte level = (sbyte)c.Record[CotabLevelByte];
            bool dies = level switch
            {
                >= 0 and <= 4 => true,
                5 => !calls.Save(c, 0, -4),
                6 => !calls.Save(c, 0, 0),
                _ => false,
            };
            if (dies)
            {
                calls.Poisoned(c);
                calls.AddEffect(c, 0x37, 0, 0xFF, false);
                calls.Dies(c, 6);
            }
        }
    }

    /// <summary>The byte <c>tpov_00e3:0e47</c>'s cloudkill test reads: +0xE5 of the Curse record, the highest class level
    /// (monsters: hit dice; cotab-character-format.md `level_highest`, PoR's 0x73 converted, raised by <c>tpov_00fe:03c6</c>).</summary>
    public const int CotabLevelByte = 0xE5;

    /// <summary>
    /// <c>tpov_00e3:0d03</c>(DS:27DA, 4, list DS:7575, x, y): the caster of the first cloud of the first list with a
    /// clouded cell on the square, else the head of the creature list (DS:6524). Original bug, fixed (docs/re/original-bugs.md
    /// "Curse's cloud caster"): the program pairs the flag of cell i with the direction of cell i + 1 (DS:27DA + i
    /// against the clouds' own DS:27D9 + i), so a cloud whose cells are not all clouded can be missed or found on a
    /// square it does not cover. Here each flag goes with its own cell (<see cref="CotabCloud.Cells1"/>).
    /// </summary>
    public EclCharacter? CotabCloudCaster(int x, int y)
    {
        var dirs = CotabCloudSearchAsOriginal ? CotabCloud.SearchCells : CotabCloud.Cells1;
        foreach (var k in CotabClouds)
            for (int i = 1; i <= 4; i++)
                if (k.Used[i] && k.X + CombatTables.DirDx[dirs[i]] == x &&
                    k.Y + CombatTables.DirDy[dirs[i]] == y)
                    return k.Caster;
        var list = List();
        return list.Count > 0 ? list[0] : null;
    }

    /// <summary>
    /// Handlers 40 (<c>tpov_0064:0c1d</c>, list DS:7575, 4 cells) and 91 (<c>tpov_0064:1ab9</c>, list DS:7579, 9 cells):
    /// PoR's 0xF91E on Curse's nodes. The first cloud of the list cast by the creature with number param ÷ 16; none →
    /// nothing. Else the message (<c>tpov_00ed:172c</c>), each clouded cell gets back a body's terrain 0x1F when a
    /// body lies on it (DS:6E6C + 7k, k = 1..DS:6EAB), else the terrain it covered; the node leaves the list (FreeMem)
    /// and every remaining cloud of the same list is drawn again: 0x1E for the first list, <b>0x1C for the second</b>.
    /// Runs whether or not it is the removal call. Returns whether a cloud was found.
    /// </summary>
    private bool CotabCloudGone(List<CotabCloud> clouds, EclCharacter c, byte[]? node)
    {
        int n = (node is { Length: > 3 } ? node[3] : 0) >> 4;
        var cloud = clouds.FirstOrDefault(k => ReferenceEquals(k.Caster, c) && k.Index == n);
        if (cloud is null)
            return false;
        bool second = ReferenceEquals(clouds, CotabClouds2);
        var cells = second ? CotabCloud.Cells2 : CotabCloud.Cells1;
        int count = cells.Length - 1;
        if (Gtsf && _attached is { GtsfUnderWater: true })
            GtsfPlainLine(c, "Gtsf.006a.0dbe", EffectEvent.AirClears); // tpov_006a:0ddb: the water, not the air
        else
            Emit(c, EffectEvent.AirClears);
        var map = Map;
        if (map is null)
            Diag("(b) a host without that part (play wires it): Curse cloud cells need the combat map; skipped");
        for (int i = 1; i <= count && map is not null; i++)
        {
            if (!cloud.Used[i])
                continue;
            var (x, y) = cloud.Cell(cells, i);
            var body = map.Bodies.LastOrDefault(b => b is not null && b.X == x && b.Y == y);
            // SotSB (tpov_00a4:1225, :33d5): a body type goes back, 0x1C or 0x1E (SotsbCloudBody)
            SetCell(map, x, y, body is not null ? (Sotsb ? SotsbCloudBody(body, c) : (byte)0x1F) : cloud.Under[i]);
        }
        clouds.Remove(cloud);
        if (Sotsb)
        {
            if (map is not null)
                SotsbRedrawClouds(map);
            return true;
        }
        foreach (var k in clouds)
            for (int i = 1; i <= count && map is not null; i++)
                if (k.Used[i])
                {
                    var (x, y) = k.Cell(cells, i);
                    SetCell(map, x, y, second ? (byte)0x1C : (byte)0x1E);
                }
        return true;
    }

    /// <summary>SotSB's <c>tpov_00a4:00dd</c>: every cloud of every list drawn again: DS:8D95 as 0x1B, DS:8D91 as 0x1D,
    /// then the third list DS:8D8D (one cell, the aimed square) as 0x1A.</summary>
    private void SotsbRedrawClouds(CombatMap map)
    {
        foreach (var (list, cellsOf, t) in new[] { (CotabClouds2, CotabCloud.Cells2, CloudTerrains.Sotsb.Cloudkill),
                     (CotabClouds, CotabCloud.Cells1, CloudTerrains.Sotsb.Stinking),
                     (SotsbClouds3, SotsbCloud3Cells, SotsbCloud3Type) })
            foreach (var k in list)
                for (int i = 1; i < cellsOf.Length; i++)
                    if (k.Used[i])
                    {
                        var (x, y) = k.Cell(cellsOf, i);
                        SetCell(map, x, y, t);
                    }
    }

    /// <summary>The arena write <c>[DS:6EAC] + 7 + y × 50 + x</c>; outside the arena's bytes nothing (rule (b),
    /// unreachable: the program would write whatever lies there, but the spells cloud only cells on the arena).</summary>
    private static void SetCell(CombatMap map, int x, int y, byte t)
    {
        int i = CombatArena.HeaderSize + y * CombatArena.Width + x;
        if (i >= CombatArena.HeaderSize && i < CombatArena.Size)
            map.Arena.Bytes[i] = t;
    }

    // ---- ICotabTerrainCalls on this engine ----------------------------------------------------------------------

    bool ICotabTerrainCalls.Save(EclCharacter c, int type, int modifier) => SavingThrow(c, type, modifier);

    void ICotabTerrainCalls.AddWithMessage(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove,
        byte saveNegates, bool saved, EffectEvent message, string text) =>
        AddEffectWithMessage(c, id, minutes, param, onRemove, saveNegates, saved, message, text);

    void ICotabTerrainCalls.Handler(byte id, EclCharacter c, byte[]? node) => CallHandler(id, c, node, false);

    void ICotabTerrainCalls.Poisoned(EclCharacter c) => Emit(c, EffectEvent.Poisoned);

    void ICotabTerrainCalls.AddEffect(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove) =>
        AddEffect(c, id, minutes, param, onRemove);

    void ICotabTerrainCalls.Dies(EclCharacter c, byte status) => InflictStatus(c, status, EffectEvent.PoisonKilled);
}
