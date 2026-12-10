using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

public sealed partial class Fight
{
    /// <summary>The pages of SotSB's ageing test at the fight's end (<see cref="SotsbAging.AfterFight"/>): each page's
    /// parts in order (a catalogue key, or a creature for its name). Null: not shown.</summary>
    public Action<IReadOnlyList<object>>? SotsbAgingPage { get; set; }

    /// <summary>
    /// <c>tpov_0089:011d</c> after its last round: DS:7D44 set → <c>tpov_0089:0387</c> (<see cref="SotsbAging"/>), which
    /// clears it. The rest of the fight's end (<c>tpov_0089:0000</c>, DS:67F8 = 1) is the host's.
    /// </summary>
    private void EndSotsb()
    {
        if (Effects is not EffectHandlers { SotsbCell7D44: not 0 } fx)
            return;
        SotsbAging.AfterFight(List, fx.SotsbCalls, SotsbAgingPage);
        fx.SotsbCell7D44 = 0;
    }
}
