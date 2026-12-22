namespace GoldBox.Core.Game;

/// <summary>Champions of Krynn v1.2's turn undead wired into a CoK fight (s220 lane T).</summary>
public sealed partial class FightKit
{
    /// <summary>
    /// A CoK kit's turning: the fight's table (<see cref="Fight.CokTurnTable"/>) and the AI gate's two seams,
    /// <see cref="MonsterAi.CokTurnTarget"/> (<c>tpov_0088:14a2</c>) and <see cref="MonsterAi.CokTurn"/>
    /// (<c>tpov_0088:12b7</c>). The gate <c>tpov_005b:024b</c> passes the search an uninitialised stack byte as the row
    /// limit ([BP-6]): fixed, the turning's own start 13 (docs/re/original-bugs.md, CoK).
    /// </summary>
    private void WireCokTurn(Fight fight, MonsterAi ai)
    {
        fight.CokTurnTable = Dkk ? DkkTurnUndead : CokTurnUndead;
        ai.CokTurnTarget = (f, c) =>
        {
            sbyte limit = Game.CokTurnUndead.RowLimit;
            return Game.CokTurnUndead.Target(f, f.CokTurn.Enemies(c), ref limit, out _);
        };
        ai.CokTurn = (f, c) => Game.CokTurnUndead.Run(f, c, f.CokTurn);
    }
}
