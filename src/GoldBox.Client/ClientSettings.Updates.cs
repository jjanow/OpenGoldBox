namespace GoldBox.Client;

/// <summary>The self-updater's setting (OPTIONS → GENERAL; docs/updates.md).</summary>
public sealed partial class ClientSettings
{
    /// <summary>
    /// Ask GitHub for a newer release at each start (release builds only); a newer one opens the update screen, which
    /// changes nothing unless the player picks UPDATE NOW. On by default; OPTIONS → GENERAL → CHECK UPDATES AT START.
    /// </summary>
    public bool CheckUpdatesAtStart { get; set; } = true;
}
