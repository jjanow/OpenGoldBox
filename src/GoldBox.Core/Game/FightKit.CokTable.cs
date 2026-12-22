namespace GoldBox.Core.Game;

/// <summary>
/// The CoK v1.2 tables a CoK kit carries raw, for the lanes porting their readers (s219, lane K;
/// docs/re/cok-program-tables.md section 2). Core's own readers are Curse-shaped, so these stay out of them.
/// </summary>
public sealed partial class FightKit
{
    /// <summary>Bytes a row of CoK's turn-undead table (DS:0444; Curse's is 10).</summary>
    public const int CokTurnUndeadStride = 13;

    /// <summary>
    /// CoK's turn-undead table DS:0444, rows 0..12 × 13 bytes (signed; row = target record +0xDA, column = the
    /// cleric's level as <c>tpov_0088:1397</c> computes it). Row 0 is not indexed (its bytes are the wild class
    /// table's tail in the program). Null on a non-CoK kit or when the table was not found. <see cref="TurnUndead"/>
    /// stays null on a CoK kit: Core's <see cref="TurnUndeadTable"/> is 10 bytes a row.
    /// </summary>
    public byte[]? CokTurnUndead { get; init; }

    /// <summary>Bytes a row of CoK's experience table (DS:3C65), as Curse's.</summary>
    public const int CokExperienceStride = 0x63;

    /// <summary>
    /// CoK's experience rows DS:3C65, 10 rows × 0x63 bytes (rules/experience.json encoded, the slot gains in the
    /// rows' tails when rules/levelStats.json carries them). Curse's <see cref="CotabExperienceRows"/> (8 rows) stays
    /// null on a CoK kit (CoK's cures are the party tools' own matter, docs/party-tools.md).
    /// </summary>
    public byte[]? CokExperienceRows { get; init; }
}
