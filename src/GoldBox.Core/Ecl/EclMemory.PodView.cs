using GoldBox.Core.Explore;

namespace GoldBox.Core.Ecl;

public sealed partial class EclMemory
{
    /// <summary>PoD's view flags (DS:AE7E, D91E, C584, C588 …; <see cref="PodViewFlags"/>, docs/re/pod-explore.md
    /// section 9); C589 is <see cref="PodMoved"/>.</summary>
    public PodViewFlags PodView { get; } = new();
}
