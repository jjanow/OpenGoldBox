using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>PoD's AI turn (docs/re/pod-combat-ai.md section 12).</summary>
public sealed partial class MonsterAi
{
    /// <summary>Pools of Darkness's AI unit (PoD <c>tpov_0062:000f</c>, <see cref="PodAi.Turn"/>), set by a PoD fight kit:
    /// when set, a PoD fight's automatic turn is PoD's.</summary>
    public PodAi? PodTurn { get; set; }

    /// <summary>PoD's automatic turn (PoD <c>tpov_0062:000f</c>): the current creature and the start hook as
    /// <see cref="Turn"/> sets them, then <see cref="PodAi.Turn"/>.</summary>
    private void ActPod(Fight fight, EclCharacter c)
    {
        fight.State.Current = c;
        Starting?.Invoke(c);
        PodTurn!.Turn(c);
    }
}
