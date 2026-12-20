namespace GoldBox.Core.Game;

/// <summary>Champions of Krynn v1.2's spells where they are not Curse's (<see cref="FightKit.Cok"/>).</summary>
public sealed partial class FightSpells
{
    /// <summary>CoK's spells (set by the CoK kit and the CoK camp).</summary>
    public bool Cok { get; init; }
}
