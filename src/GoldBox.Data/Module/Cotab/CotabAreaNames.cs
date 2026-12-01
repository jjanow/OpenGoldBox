namespace GoldBox.Data.Module.Cotab;

/// <summary>
/// The area names the Curse importer writes into <c>areas/&lt;script&gt;.json</c> (docs/module-format.md §6), as PoR's
/// <see cref="Por.PorAreaNames"/>: the game files hold no area names, so these are our own short names, after the area
/// list of GameBanshee's Curse walkthrough, each given only where the script's own text names or plainly shows the place
/// (docs/re/cotab-program-tables.md §6). A script missing here has no name `[?]`. At most 19 characters.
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
        [32] = "ZHENTIL KEEP",
        [34] = "BEHOLDER CAVE",
        [49] = "HAP",
        [51] = "WIZARD'S TOWER",
        [64] = "MYTH DRANNOR",
        [67] = "GRAND RUINED TEMPLE",
        [80] = "WILDERNESS",
        [81] = "WILDERNESS",
    };

    /// <summary>The name of area script <paramref name="script"/>, or null `[?]`.</summary>
    public static string? Area(int script) => Scripts.GetValueOrDefault(script);
}
