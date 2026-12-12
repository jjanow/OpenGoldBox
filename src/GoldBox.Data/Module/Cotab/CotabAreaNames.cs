namespace GoldBox.Data.Module.Cotab;

/// <summary>
/// The area names the Curse importer writes into <c>areas/&lt;script&gt;.json</c> (docs/module-format.md section 6), as PoR's
/// <see cref="Por.PorAreaNames"/>: the game files hold no area names, so these are our own short names, after the area
/// list of GameBanshee's Curse walkthrough, each given only where the script's own text names or plainly shows the place
/// (docs/re/cotab-program-tables.md section 6); since s117 also after the section titles of the game's own Clue Book (1989),
/// matched to a script by the script's text and by the scripts it comes from and leaves to. A script missing here has
/// no name in any source (21, 48, 82). At most 19 characters.
/// </summary>
public static class CotabAreaNames
{
    public static readonly IReadOnlyDictionary<int, string> Scripts = new Dictionary<int, string>
    {
        [1] = "TILVERTON",
        [2] = "TILVERTON",          // loads map 1 (the guild half of Tilverton)
        [3] = "TILVERTON SEWERS",
        [4] = "FIRE KNIVES HIDEOUT",
        [16] = "YULASH",
        [17] = "PIT OF MOANDER",
        [18] = "PIT OF MOANDER",     // keeps map 17 and returns to 17 (the pit's events)
        [32] = "ZHENTIL KEEP",
        [33] = "SHRINE OF BANE",     // Clue Book K; the priests of Bane's temple, leads to 34
        [34] = "BEHOLDER CAVE",
        [35] = "ZHENTIL KEEP",       // the keep's court: keeps map 32 and returns to 32
        [37] = "OXAM'S TOWER",       // Clue Book R; the manor and the tower its text names
        [49] = "HAP",
        [50] = "DRACOLICH CAVE",     // Clue Book F; the caverns between Hap and the tower
        [51] = "WIZARD'S TOWER",
        [53] = "CAVERNS",            // Clue Book T; "a dank cavern", "a twisting cavern"
        [64] = "BURIAL GLEN",        // Clue Book M; the glen and its crypts (the overland's Myth Drannor leads here)
        [66] = "MYTH DRANNOR RUINS", // Clue Book N; between the glen (64) and the temple (67)
        [67] = "GRAND RUINED TEMPLE",
        [69] = "RUINS",              // its own text; the Clue Book's ruins near several northern towns
        [80] = "WILDERNESS",
        [81] = "WILDERNESS",
    };

    /// <summary>The name of area script <paramref name="script"/>, or null for a script no source names (21, 48, 82;
    /// names only, rule (b): the program shows none).</summary>
    public static string? Area(int script) => Scripts.GetValueOrDefault(script);
}
