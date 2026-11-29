namespace GoldBox.Characters;

/// <summary>Default folders, shared by the Client and <c>goldbox-chars</c>; nothing from the game is written there.</summary>
public static class CharacterPaths
{
    private static string DataHome
    {
        get
        {
            var xdg = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
            return string.IsNullOrWhiteSpace(xdg)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share")
                : xdg;
        }
    }

    /// <summary>The roster library: <c>$XDG_DATA_HOME/goldbox/characters/</c> (default <c>~/.local/share/goldbox/characters/</c>).</summary>
    public static string Library => Path.Combine(DataHome, "goldbox", "characters");

    /// <summary>The Client's PoR saves (its camp Save, <c>ClientSettings.SavesFolder</c>).</summary>
    public static string PorSaves => Path.Combine(DataHome, "goldbox", "por-saves");

    /// <summary>The PoR party menu's roster (Add / Remove / Create), <c>por-saves/characters/</c>.</summary>
    public static string PorPartyRoster => Path.Combine(PorSaves, "characters");
}
