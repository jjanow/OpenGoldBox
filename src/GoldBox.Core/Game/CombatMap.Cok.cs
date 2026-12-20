namespace GoldBox.Core.Game;

/// <summary>Champions of Krynn v1.2's rules on the combat map where they are not Curse's (<see cref="FightKit.Cok"/>).</summary>
public sealed partial class CombatMap
{
    /// <summary>CoK's map rules (<see cref="FightKit.Cok"/>).</summary>
    public bool Cok { get; init; }

    /// <summary>The terrain CoK's probe <c>tpov_0116:0c9d</c> flags second (<see cref="CotabProbe.Has1C"/>) where
    /// Curse's <c>tpov_0121:0d04</c> flags 0x1C; 0x1C then counts by its move cost. Which CoK spell lays 0x1D is not
    /// read [?] (CoK's Stinking Cloud lays 0x1E with body 0x1F, <c>tpov_00ba:29de</c>; Curse's Cloudkill has no CoK
    /// partner).</summary>
    public const int CokProbeSecond = 0x1D;
}
