namespace GoldBox.Client;

/// <summary>
/// The SAVES settings (docs/saves-qol.md). The save list page, slots K–Z and backups are standard (s207: no switch); the
/// autosave count is the one preference left (<see cref="SettingToggle.SaveOptions"/>).
/// </summary>
public sealed partial class ClientSettings
{
    /// <summary>
    /// The number of rotating autosave files, written on an area change and before a fight
    /// (<see cref="Play.SaveBook.AutosaveCounts"/>: 0 = off, 3 (the default), 5 or 9).
    /// </summary>
    public int Autosaves { get; set; } = 3;
}
