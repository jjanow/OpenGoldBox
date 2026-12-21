namespace GoldBox.Core.Game;

public sealed partial class FightKit
{
    /// <summary>
    /// CoK's Train and K (<see cref="Game.CokTraining"/>) on the program's data segment; null on a non-CoK kit and on a
    /// module's kit (its rules files do not carry the dice, the knight minimums or the learn rows, <c>[?]</c>).
    /// </summary>
    public CokTraining? CokTraining { get; init; }
}
