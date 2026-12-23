namespace GoldBox.Core.Shell.Rules1992;

/// <summary>
/// The temple's REPAIR (docs/re/rules-1992.md section 1): every healing and restoring spell the party needs, at once,
/// <b>free</b> in every game that has it (TotSF <c>tpov_004f:0971</c>, DQK file 0x4D1AA and PoD <c>tpov_004c:0921</c>
/// read whole: no price, no question, no money touched). The steps are PoD's (<see cref="Game.PodTemple.Repair"/>,
/// which takes this rule); the games differ only in whose HP the last step restores.
/// </summary>
/// <param name="DeadKeepsHp">True (TotSF, DQK): a member still dead (status 6) after the Resurrection step keeps its HP;
/// false (PoD): only status 8 keeps it.</param>
public sealed record RepairRule(bool DeadKeepsHp)
{
    /// <summary>Pools of Darkness: HP := max HP unless status 8.</summary>
    public static RepairRule Pod { get; } = new(false);

    /// <summary>Treasures of the Savage Frontier (and DQK): HP := max HP unless status 6 or 8.</summary>
    public static RepairRule Totsf { get; } = new(true);

    /// <summary>The rule of the games on Pools' engine: the Dark Queen's is Treasures' (0x4D1AA).</summary>
    public static RepairRule For(bool dqk) => dqk ? Totsf : Pod;

    /// <summary>REPAIR costs nothing in every 1992 program (and in PoD).</summary>
    public const long Price = 0;

    /// <summary>Whether the HP step restores a member with this status (6 dead, 8 gone).</summary>
    public bool RestoresHp(byte status) => status != 8 && !(DeadKeepsHp && status == 6);
}
