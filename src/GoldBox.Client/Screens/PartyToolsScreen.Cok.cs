using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Screens;

// Champions of Krynn's party tools (docs/party-tools.md section 6d): each tool repeats CoK's own routine through
// CokPartyTools. The kit has Curse's shape (FightProgram.Cotab), so CoK is told apart by its game, never by the kit's program.
public sealed partial class PartyToolsContext
{
    /// <summary>A Champions of Krynn game: the tools run CoK's routines (<see cref="CokPartyTools"/>).</summary>
    public bool Cok { get; init; }
    /// <summary>CoK's recalculations (the folder's program, or a module's <c>rules/recalc.json</c>, imported since
    /// s227); null: FIX STATS and LEVEL UP off, the record kept after a tool.</summary>
    public CokRecalc? CokRecalcs { get; init; }
    /// <summary>CoK's training <c>tpov_00a4:4d9e</c> on the same segment: LEVEL UP. Null = off.</summary>
    public CokTraining? CokHall { get; init; }
}

public sealed partial class PartyToolsScreen
{
    private bool CokLevelUpOn => _x is { Cok: true, CokRecalcs: not null, CokHall: not null };

    /// <summary>The after-tool recalculation on CoK (<see cref="CokPartyTools.Recalculate"/>); true when this is a CoK
    /// game (with no tables the record is kept as it is).</summary>
    private bool CokRecalculate(EclCharacter c)
    {
        if (!_x.Cok)
            return false;
        if (_x.CokRecalcs is { } r)
            CokPartyTools.Recalculate(c, r);
        return true;
    }

    private int CokLevelUp(EclCharacter c, Func<IReadOnlyList<int>, int> learn) =>
        _x is { CokHall: { } tr, CokRecalcs: { } r } ? CokPartyTools.LevelUp(c, tr, r, m => _x.Random((ushort)m), learn) : 0;

    /// <summary>After RACE HACK and RESTORE RACES on CoK: the race is part of its recalculation (thief skills, a
    /// deity's THAC0), which its next load would run; so it runs now. Other games: the race byte alone, as before.</summary>
    private void RacesChanged(EclParty party)
    {
        if (_x.Cok)
            foreach (var c in party.Members)
                CokRecalculate(c);
    }
}
