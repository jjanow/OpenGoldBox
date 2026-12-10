using GoldBox.Core.Game;
using GoldBox.Data.Games;

namespace GoldBox.Data.Por;

/// <summary>
/// DS offsets of the combat map's tables in one game's data segment (docs/re/combat-map.md "Tables"; Curse:
/// docs/re/cotab-program-tables.md §3). <see cref="Wild"/> is null for a game with no wilderness terrain map (Curse).
/// </summary>
public sealed record CombatMapOffsets(int DirDx, int Terrain, int IconDelta, int RingDir, int RingStart, int QuadDir,
    int StartQuadX, int StartQuadY, int RowBand, int? Wild)
{
    /// <summary>Terrain entries a rules file carries (PoR 64; Curse 66: its wilderness plots terrain 64 and 65).</summary>
    public int TerrainCount { get; init; } = 64;
    /// <summary>Curse DS:034C: the dungeon arena's feature steps (dx × 4, then dy × 4); null for PoR.</summary>
    public int? FeatureSteps { get; init; }
    /// <summary>Curse DS:0354: the wilderness feature class per area kind (<see cref="CombatTables.WildClassCount"/>
    /// bytes); null for PoR.</summary>
    public int? WildClass { get; init; }

    /// <summary>Pool of Radiance DOS v1.3 (fixed: the code reads these offsets).</summary>
    public static CombatMapOffsets Por13 { get; } = new(PorCombatTables.DirDx, PorCombatTables.Terrain,
        PorCombatTables.IconDelta, PorCombatTables.RingDir, PorCombatTables.RingStart, PorCombatTables.QuadDir,
        PorCombatTables.StartQuadX, PorCombatTables.StartQuadY, PorCombatTables.RowBand, PorCombatTables.WildMap);

    /// <summary>
    /// Curse of the Azure Bonds DOS v1.3, as <see cref="Cotab.CotabProgram.CombatMap"/> reads them from the code (the
    /// rules profile <c>cotab-1.3</c> names them, as <see cref="Por13"/> for <c>por-1.3</c>). No wilderness map: Curse's
    /// arena builder <c>tpov_005d:0fc8</c> reads none.
    /// </summary>
    public static CombatMapOffsets Cotab13 { get; } = new(0x2696, 0x26A4, 0x27A4, 0x02DC, 0x02EC, 0x02FC, 0x0300, 0x0308,
        0x0310, null)
    {
        TerrainCount = 66, FeatureSteps = 0x034C, WildClass = 0x0354,
    };

    /// <summary>
    /// Secret of the Silver Blades DOS v1.3, as <see cref="Sotsb.SotsbProgram.CombatMap"/> reads them from the code
    /// (docs/re/sotsb-party.md §4b): Curse's placement tables moved by 0x74 with the same bytes, its own direction,
    /// terrain and icon-cell tables. The terrain table holds 29 entries (0–0x1C: the icon cells follow at
    /// DS:1B12); the count is 31: entries 0x1D (Stinking Cloud) and 0x1E (a body) are icon size 0's row, which the
    /// program reads as their terrain bytes (as Curse's 64 and 65), and no other file carries size 0. No wilderness map and no wilderness
    /// classes (the outdoor arena builder <c>tpov_0097:0939</c> is empty).
    /// </summary>
    public static CombatMapOffsets Sotsb13 { get; } = new(0x1A90, 0x1A9E, 0x1B12, 0x0350, 0x0360, 0x0370, 0x0374, 0x037C,
        0x0384, null)
    {
        TerrainCount = 31, FeatureSteps = 0x03C0,
    };
}

/// <summary>
/// The combat map's tables (<see cref="CombatTables"/>, docs/re/combat-map.md "Tables") read from the player's
/// <c>START.EXE</c> data segment at the DS offsets the code uses (<see cref="CombatMapOffsets"/>). Nothing from the
/// program is copied into our code. The direction table is checked first, so another program version is refused rather
/// than misread.
/// </summary>
public static class PorCombatTables
{
    /// <summary>DS offsets (PoR v1.3).</summary>
    public const int DirDx = 0x2736, Terrain = 0x2744, IconDelta = 0x2844, RingDir = 0x02D2, RingStart = 0x02E2,
        QuadDir = 0x02F2, StartQuadX = 0x02F6, StartQuadY = 0x02FE, RowBand = 0x0306, WildMap = 0x3648;

    /// <summary>Terrain indices read: 0–65 (64 and 65 are the first bytes of the icon table, as the program reads them).</summary>
    public const int TerrainEntries = 66;
    /// <summary>Rows of the wilderness map (the data after row 35 is another table).</summary>
    public const int WildRows = 36;

    public static CombatTables Load(PorProgram program) => Load(program.Ds);

    /// <summary>
    /// The tables from the data segment (DS:0000 onwards) at <paramref name="at"/> (PoR v1.3's by default).
    /// <paramref name="wildMap"/>, when given, is the wilderness terrain (the overland's tiles, 44 × 36) in place of
    /// the data segment's; a game with no wilderness map (<see cref="CombatMapOffsets.Wild"/> null) gets none.
    /// <paramref name="checkDirections"/> = false for a data segment rebuilt from the rules files, which hold no
    /// direction table (it is Core's, <see cref="CombatTables.DirDx"/>).
    /// </summary>
    public static CombatTables Load(ReadOnlySpan<byte> data, byte[]? wildMap = null, CombatMapOffsets? at = null,
        bool checkDirections = true)
    {
        at ??= CombatMapOffsets.Por13;
        if (wildMap is not null && wildMap.Length != WildRows * CombatTables.WildMapStride)
            throw new ArgumentException($"wilderness map: {wildMap.Length} bytes, expected {WildRows * CombatTables.WildMapStride}", nameof(wildMap));
        var img = data.ToArray();
        byte[] Bytes(int off, int n)
        {
            if (off + n > img.Length)
                throw new FormatException($"START.EXE: DS:{off:X4} + {n} is past the image");
            return img.AsSpan(off, n).ToArray();
        }
        var dirs = Bytes(at.DirDx, 18);
        for (int i = 0; i < 9 && checkDirections; i++)
            if ((sbyte)dirs[i] != CombatTables.DirDx[i] || (sbyte)dirs[9 + i] != CombatTables.DirDy[i])
                throw new FormatException($"START.EXE: no direction table at DS:{at.DirDx:X4} (another program version?)");
        return new CombatTables(
            Bytes(at.Terrain, TerrainEntries * CombatTables.TerrainEntrySize),
            Bytes(at.IconDelta, 64),
            Bytes(at.RingDir, 16),
            Bytes(at.RingStart, 16),
            Bytes(at.QuadDir, 4),
            Bytes(at.StartQuadX, 8),
            Bytes(at.StartQuadY, 8),
            Bytes(at.RowBand, 60),
            wildMap ?? (at.Wild is { } w ? Bytes(w, WildRows * CombatTables.WildMapStride) : null),
            at.FeatureSteps is { } fs ? Bytes(fs, 8) : null,
            at.WildClass is { } wc ? Bytes(wc, CombatTables.WildClassCount) : null);
    }

    public static CombatTables? Open(IGameContent game) => game.Program()?.CombatTables();
}
