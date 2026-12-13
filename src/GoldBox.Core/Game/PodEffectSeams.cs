using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The PoD host's answers to the calls out of the handler unit <c>tpov_007c</c> (<see cref="IPodEffectCalls"/>) that the
/// shared engine has no piece for (docs/re/pod-explore.md "Host wiring"): the game host (or a fight) sets the ones it
/// has; a null one is reported in <see cref="EffectHandlers.Diagnostics"/> as before. Lanes still porting those routines
/// plug in here: the heal <c>tpov_00e2:212c</c>, the recalculation <c>tpov_00ec:0ebf</c>, the item add
/// <c>tpov_00ec:19de</c>, the unready <c>tpov_00aa:1845</c>, DS:AB3E's pick, the experience table <c>tpov_0102:12d1</c>,
/// the drain's <c>tpov_00aa:36ba</c> and <c>tpov_0102:02f5</c>.
/// </summary>
public sealed class PodEffectSeams
{
    public Func<EclCharacter, byte, byte, bool>? Heal { get; set; }
    public Action<EclCharacter>? Recalc { get; set; }
    public Action<EclCharacter, byte[]>? AddItem { get; set; }
    public Action<byte[]>? ReadyItem { get; set; }
    public Func<byte, byte, bool, EclCharacter?>? Pick { get; set; }
    public Func<EclCharacter, byte, byte, int>? LevelXp { get; set; }
    public Action<EclCharacter, byte, byte, byte>? LevelLost { get; set; }
    public Action<EclCharacter>? ClassRecalc { get; set; }
}
