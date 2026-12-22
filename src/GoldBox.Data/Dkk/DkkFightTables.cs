using GoldBox.Data.Por;

namespace GoldBox.Data.Dkk;

/// <summary>
/// Death Knights of Krynn v1.10's fight tables (docs/re/dkk-program-tables.md section 3): where the combat map's tables lie
/// and the turn-undead table's shape.
/// </summary>
public static class DkkFightTables
{
    /// <summary>
    /// v1.10's combat map tables. The placement, feature step and wilderness class bytes equal Champions'. The terrain
    /// table DS:4420 has 68 entries of its own (CoK 64) and other tile numbers and costs; as in Curse and CoK the count is
    /// two more, icon size 0's row read as terrain bytes. The icon cells follow at DS:4530.
    /// </summary>
    public static CombatMapOffsets CombatMap110 { get; } = new(0x4412, 0x4420, 0x4530, 0x0336, 0x0346, 0x0356, 0x035A,
        0x0362, 0x036A, null)
    {
        TerrainCount = 70, FeatureSteps = 0x03A6, WildClass = 0x03AE,
    };

    /// <summary>The turn-undead table: 11 x row (1..13) + column 0..10, signed, as PoD's; read by <c>tpov_0089:12a0</c>.</summary>
    public const int TurnUndeadStride = 11, TurnUndeadLastRow = 13, TurnUndeadColumns = 11;

    /// <summary>The bytes from the base to the end of row 13.</summary>
    public const int TurnUndeadLength = TurnUndeadStride * TurnUndeadLastRow + TurnUndeadColumns;

    /// <summary>GAME.OVR v1.10's offset of a reader of each table, with the offset it must name.</summary>
    private static readonly (int Ovr, Func<CombatMapOffsets, int> Want)[] Readers =
    [
        (0xC0E9, m => m.DirDx), (0xC0FE, m => m.DirDx + 9),              // tpov_0051:0375, :038a
        (0x9DBA, m => m.Terrain), (0x3B847, m => m.IconDelta),           // tpov_004b:12b1, tpov_0102:0028
        (0xD4BA, m => m.RingDir), (0xD576, m => m.RingDir),              // tpov_0051:1746, :1802
        (0xD206, m => m.RingStart), (0xCF92, m => m.QuadDir),            // :1492, :121e
        (0xD281, m => m.StartQuadX), (0xD2B3, m => m.StartQuadY),        // :150d, :153f
        (0xD759, m => m.RowBand), (0xC6ED, m => m.WildClass!.Value),     // :19e5, :0979
        (0xBF9E, m => m.FeatureSteps!.Value + 3),                        // :022a, the y half
    ];

    /// <summary><see cref="CombatMap110"/> when every reader names those offsets; else null (another release).</summary>
    public static CombatMapOffsets? CombatMap(PorProgram p) =>
        p.Overlay is { } o && Readers.All(r => DkkProgram.Imm(o, r.Ovr) == r.Want(CombatMap110)) ? CombatMap110 : null;
}
