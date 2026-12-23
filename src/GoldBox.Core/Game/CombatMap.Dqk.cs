namespace GoldBox.Core.Game;

public sealed partial class CombatMap
{
    /// <summary>The Dark Queen of Krynn's fight on Pools' map: square 0x46 is a fourth cloud (0x2AEF1, 0x2B69A, 0x2B075).</summary>
    public bool Dqk { get; set; }

    /// <summary>The square of the acid cloud.</summary>
    public const int DqkAcid = 0x46;

    /// <summary>A square where someone may lie: 0x1F, and in Dark Queen 0x1E, those turned to stone.</summary>
    internal bool IsPodBody(int terrain) => terrain == ArenaBuilder.Body || Dqk && terrain == 0x1E;
}
