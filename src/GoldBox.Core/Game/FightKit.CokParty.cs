namespace GoldBox.Core.Game;

public sealed partial class FightKit
{
    /// <summary>
    /// CoK's Train and K (<see cref="Game.CokTraining"/>) on the program's data segment; null on a non-CoK kit and on the
    /// kit of a module without <c>rules/recalc.json</c> (imported before s227).
    /// </summary>
    public CokTraining? CokTraining { get; init; }
}
