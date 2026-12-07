using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>
/// The screen's wrapper of the fight's moves passes Curse's step (<c>tpov_008d:0748</c>, terrain-priced) through, so the
/// AI and the turn menu do not fall back to PoR's step. s130, the demo fight: Rustle's steps onto cost-2 terrain took
/// one move point in the Client and two in DOSBox-X, and he went two squares further.
/// </summary>
public sealed class CotabShownMovesTests
{
    private sealed class Recorder : IFightMoves
    {
        public List<string> Calls { get; } = [];
        public StepResult Step(Fight fight, EclCharacter c, int direction)
        {
            Calls.Add($"Step {direction}");
            return StepResult.Moved;
        }
        public void StepCotab(Fight fight, EclCharacter c, int direction) => Calls.Add($"StepCotab {direction}");
    }

    [Fact]
    public void Curses_step_reaches_the_wrapped_moves()
    {
        var inner = new Recorder();
        var shown = new List<string>();
        IFightMoves moves = new CombatChooser.ShownMoves(inner, c => shown.Add(c.Name));
        moves.StepCotab(null!, new EclCharacter { Name = "RUSTLE" }, 2);
        Assert.Equal(["StepCotab 2"], inner.Calls);
        Assert.Equal(["RUSTLE"], shown);
    }
}
