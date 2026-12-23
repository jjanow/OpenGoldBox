namespace GoldBox.Client.Play;

public sealed partial class ClientPlayer
{
    /// <summary>Pool of Radiance's commissions the party was told of (docs/journal.md "Quests").</summary>
    public QuestLog Quests { get; } = new();
}
