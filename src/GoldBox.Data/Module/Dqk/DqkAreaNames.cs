namespace GoldBox.Data.Module.Dqk;

/// <summary>
/// The area names the Dark Queen importer writes into <c>areas/&lt;script&gt;.json</c> (docs/module-format.md section 6), by
/// Curse's rule (<see cref="Cotab.CotabAreaNames"/>, s87 / s119): the game files hold no area names, so these are our own
/// short names, given only where the script's own text, or the overland script (5) that leads there, names the place. No
/// Clue Book of this game is at hand. At most 19 characters.
/// </summary>
public static class DqkAreaNames
{
    public static readonly IReadOnlyDictionary<int, string> Scripts = new Dictionary<int, string>
    {
        [5] = "TALADAS",             // the overland: its text names the land and each place it leads to
        [14] = "NAULIDIS",           // its text names the city and its palace; the old city of Celanost is on the same map
        [15] = "NAULIDIS",           // the same map; its text names the city's people
        [16] = "NAULIDIS",           // no map of its own, from and to 14 and 15; its text sends the party from here to Celanost
        [18] = "HIZDEN",             // 5's text names it
        [22] = "LUMINARI",           // its text names the lighthouse
        [23] = "LUMINARI",           // the lighthouse's inside, from and to 22
        [26] = "HULDERFOLK CLEFT",   // 5's text has the cleft, its own the Hulderfolk who live there
        [27] = "HULDERFOLK CLEFT",   // from and to 26
        [28] = "HULDERFOLK CLEFT",   // from 27, back to the overland
        [30] = "NEW AURIM",          // 5's text names it
        [31] = "NEW AURIM",
        [32] = "NEW AURIM",
        [34] = "THENOL PALACE",      // 35's text names the palace; from New Aurim
        [35] = "THENOL PALACE",
        [36] = "THENOL PALACE",      // from and to 34 only
        [38] = "KRISTOPHAN",         // 5's text names it
        [39] = "KRISTOPHAN",
        [40] = "KRISTOPHAN",
        [41] = "KRISTOPHAN",         // from 40, no map; the way down to the tombs
        [42] = "KING'S TOMBS",       // its text names them
        [43] = "KING'S TOMBS",       // the same map
        [46] = "HAWKBLUFF",          // 5's text names it
        [47] = "HAWKBLUFF",
        [48] = "HAWKBLUFF",
        [49] = "HAWKBLUFF",
        [50] = "BLACKWATER GLADE",   // 5's text names it
        [51] = "BLACKWATER GLADE",
        [52] = "BLACKWATER GLADE",
        [54] = "BAI'OR",             // 5's text names it
        [55] = "BAI'OR",
        [58] = "ALDINANACHRU",       // 5's text names the gnomes' citadel
        [59] = "ALDINANACHRU",
        [60] = "ALDINANACHRU",
        [61] = "ALDINANACHRU",
        [62] = "TOWER OF FLAME",     // 5's text names it
        [63] = "TOWER OF FLAME",
        [65] = "TOWER OF FLAME",     // its text names the tower as the party comes back
        [66] = "THE ABYSS",          // its text names it
        [67] = "THE ABYSS",          // from and to 66
    };

    /// <summary>The scripts left without a name on purpose, with why. The importer calls them "Script n", which the shell
    /// shows as no place (<see cref="AreaDocument.PlaceName"/>).</summary>
    public static readonly IReadOnlyDictionary<int, string> Unnamed = new Dictionary<int, string>
    {
        [1] = "the makers' test menu",
        [2] = "the makers' test fights",
        [3] = "the makers' test fights",
        [4] = "several places: Palanthas, burnt Caergoth and the voyage after",
        [7] = "a scene without a place",
        [10] = "a sea cave the text gives no name",
        [64] = "two places: the Tower of Flame's sanctum and the Abyss",
    };

    /// <summary>The name of area script <paramref name="script"/>, or null for one of <see cref="Unnamed"/>.</summary>
    public static string? Area(int script) => Scripts.GetValueOrDefault(script);
}
