namespace GoldBox.Core.Game;

/// <summary>The Death Knights of Krynn v1.10 tables a <see cref="Dkk"/> kit carries raw, beside CoK's
/// (docs/re/dkk-program-tables.md section 3): CoK's own two have other strides and stay null on such a kit.</summary>
public sealed partial class FightKit
{
    /// <summary>Bytes a row of DKoK's turn-undead table (CoK 13) and of its experience rows (CoK 0x63).</summary>
    public const int DkkTurnUndeadStride = 11, DkkExperienceStride = 0xCC;

    /// <summary>
    /// The turn-undead table from DS:05A5: 11 x row (1..13, the target's record byte 0x31) + column 0..10, signed. The column
    /// (<c>tpov_0089:119b</c>) is the greater of the cleric level and the paladin level - 2, + 2 for deity 2, above 8 folded
    /// to 9 (below 14) or 10, less the script cell $4CFF. Row 0 is not a row. Null on another kit.
    /// </summary>
    public byte[]? DkkTurnUndead { get; init; }

    /// <summary>The experience rows from DS:7638: eleven (CoK's ten, then the paladin's), 4 x level from level 2 to 18, the
    /// slot gains (8 x level + spell level from +0x3B) in their tails. Null on another kit.</summary>
    public byte[]? DkkExperienceRows { get; init; }

    /// <summary>A byte of the program's data segment (<see cref="FightSpells.DkkProgramByte"/>, Restoration's tables). Null on
    /// another kit and for a module without <c>rules/recalc.json</c>.</summary>
    public Func<int, byte>? DkkProgramByte { get; init; }
}
