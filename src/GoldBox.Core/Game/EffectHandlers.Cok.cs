namespace GoldBox.Core.Game;

/// <summary>Champions of Krynn v1.2's effect handlers where they are not Curse's (<see cref="FightKit.Cok"/>;
/// <see cref="Cotab"/> is set too).</summary>
public sealed partial class EffectHandlers
{
    /// <summary>CoK's effect engine (set with <see cref="Cotab"/>).</summary>
    public bool Cok { get; init; }
}
