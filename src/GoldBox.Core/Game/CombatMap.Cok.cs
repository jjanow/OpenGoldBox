namespace GoldBox.Core.Game;

/// <summary>Champions of Krynn v1.2's rules on the combat map where they are not Curse's (<see cref="FightKit.Cok"/>).</summary>
public sealed partial class CombatMap
{
    /// <summary>CoK's map rules (<see cref="FightKit.Cok"/>).</summary>
    public bool Cok { get; init; }
}
