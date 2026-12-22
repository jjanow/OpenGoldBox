using System.Buffers.Binary;
using GoldBox.Data.Por;

namespace GoldBox.Data.Cok;

/// <summary>
/// Champions of Krynn v1.2's fight tables that G5 left open (docs/re/cok-program-tables.md section 2): the combat map's
/// placement tables and the turn-undead table, each found through the GAME.OVR instruction that reads it.
/// </summary>
public static class CokFightTables
{
    /// <summary>
    /// CoK v1.2's combat map tables (<see cref="CombatMapOffsets"/>), as <see cref="CombatMap"/> reads them from the code:
    /// directions DS:1ED6, terrain DS:1EE4, icon cells DS:1FE4 (SotSB's readers, <c>CokProgramOffsets.CombatMapTables</c>);
    /// placement in the fight start's unit <c>tpov_005e</c> (Curse's <c>tpov_005d</c>, every reader 5 bytes earlier):
    /// ring direction DS:03BA (<c>:167d</c>, <c>:1739</c>), ring start DS:03CA (<c>:13c9</c>), arena direction DS:03DA
    /// (<c>:115d</c>), start x / y DS:03DE / 03E6 (<c>:1444</c> / <c>:1476</c>), row bands DS:03EE (<c>:193c</c>; also
    /// <c>tpov_0092:0cf3</c>); the dungeon arena's feature steps DS:042A (<c>:0272</c> reads the y half DS:042D + index)
    /// and the wilderness feature class per area kind DS:0432 (<c>:09a0</c>, Curse's <c>tpov_005d:0991</c>: CoK keeps
    /// Curse's outdoor arena). The 0x70 placement bytes, the 8 feature-step bytes and the 32 wilderness-class bytes equal
    /// Curse's. The terrain table holds 64 entries (the icon cells follow); the count is 66 as Curse's (entries 64 and 65
    /// are icon size 0's row, read as their terrain bytes): the arena oracle, CokArenaProgramTests, covers what CoK plots). No
    /// wilderness map.
    /// </summary>
    public static CombatMapOffsets CombatMap12 { get; } = new(0x1ED6, 0x1EE4, 0x1FE4, 0x03BA, 0x03CA, 0x03DA, 0x03DE,
        0x03E6, 0x03EE, null)
    {
        TerrainCount = 66, FeatureSteps = 0x042A, WildClass = 0x0432,
    };

    /// <summary>
    /// CoK v1.2's turn-undead table DS:0444, read by the turning <c>tpov_0088:1397</c> (OVR 0x16101): the signed byte at
    /// base + 13 × row + column, row = the target's byte 0xDA (<see cref="Core.Ecl.CreatureField.UndeadTurnIndex"/>),
    /// column = cleric level 0xF9 + old cleric level 0x101 × <c>tpov_00f7:0efb</c> (second class active), + 2 when the
    /// deity byte 0x5D is 2; the column is not clamped (Curse's 9 / 10 steps are gone). Rows 1..12, columns 0..12
    /// (column 0 is the row before's last byte; row 0 is the wilderness class table's tail, never a target's row).
    /// </summary>
    public const int TurnUndead12 = 0x0444;
    public const int TurnUndeadStride = 13, TurnUndeadLastRow = 12, TurnUndeadColumns = 13;

    /// <summary>The bytes from the base the table spans: row 12's column 12.</summary>
    public const int TurnUndeadLength = TurnUndeadStride * TurnUndeadLastRow + TurnUndeadColumns;

    /// <summary>GAME.OVR v1.2's offset of each reader (the <c>mov al,[di+imm]</c>), with the table byte it reads.</summary>
    private static readonly (int Ovr, Func<CombatMapOffsets, int> Want)[] Readers =
    [
        (0xF815, m => m.RingDir), (0xF8D1, m => m.RingDir), (0xF561, m => m.RingStart), (0xF2F5, m => m.QuadDir),
        (0xF5DC, m => m.StartQuadX), (0xF60E, m => m.StartQuadY), (0xFAD4, m => m.RowBand),
        (0xEB38, m => m.WildClass!.Value), (0xE40A, m => m.FeatureSteps!.Value + 3),
    ];

    private static int? Imm(byte[] o, int at) =>
        at + 4 <= o.Length && o[at] == 0x8A && o[at + 1] == 0x85 ? BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(at + 2)) : null;

    /// <summary>
    /// <see cref="CombatMap12"/> when every reader of v1.2's GAME.OVR (<see cref="Readers"/>, opcode checked) reads its
    /// table at those offsets and SotSB's locator (<see cref="Sotsb.SotsbProgram.CombatMapTables"/>) finds the same
    /// directions, terrain, icon cells and feature steps; else null (another release).
    /// </summary>
    public static CombatMapOffsets? CombatMap(PorProgram p)
    {
        var at = CombatMap12;
        if (p.Overlay is not { } o || Readers.Any(r => Imm(o, r.Ovr) != r.Want(at)))
            return null;
        return Sotsb.SotsbProgram.CombatMapTables(p) is { } t && t.Directions == at.DirDx && t.Terrain == at.Terrain
            && t.IconCells == at.IconDelta && t.FeatureSteps == at.FeatureSteps ? at : null;
    }

    /// <summary>
    /// The turn-undead table's base: the immediate of <c>mov al,es:[di+0DAh] / cbw / mov dx,0Dh / mul dx / mov di,ax /
    /// add di,cx / mov al,[di+imm]</c> (row × 13 + column; OVR 0x160F7 in <c>tpov_0088:1397</c>), the one reader; null
    /// when it is not found once.
    /// </summary>
    public static int? TurnUndeadBase(PorProgram p)
    {
        if (p.Overlay is not { } o)
            return null;
        byte[] pat = [0x26, 0x8A, 0x85, 0xDA, 0x00, 0x98, 0xBA, 0x0D, 0x00, 0xF7, 0xE2, 0x8B, 0xF8, 0x03, 0xF9, 0x8A, 0x85];
        int i = o.AsSpan().IndexOf(pat);
        if (i < 0 || o.AsSpan(i + 1).IndexOf(pat) >= 0 || i + pat.Length + 2 > o.Length)
            return null;
        return BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(i + pat.Length));
    }
}
