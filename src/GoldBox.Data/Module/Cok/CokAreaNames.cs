namespace GoldBox.Data.Module.Cok;

/// <summary>
/// The area names the Champions importer writes into <c>areas/&lt;script&gt;.json</c> (docs/module-format.md section 6), by
/// Curse's rule (<see cref="Cotab.CotabAreaNames"/>, s87 / s119): the game files hold no area names, so these are our own
/// short names, given only where the script's own text (or the text of the script that leads there) or the game's Clue
/// Book names the place (docs/re/cok-ecl.md section 8). At most 19 characters.
/// </summary>
public static class CokAreaNames
{
    public static readonly IReadOnlyDictionary<int, string> Scripts = new Dictionary<int, string>
    {
        [16] = "WILDERNESS",            // the overland: its text asks at each place near by
        [17] = "CENTRAL OUTPOST",       // its text names the outpost; the Clue Book's central outpost (Sir Karl's)
        [32] = "THROTL",                // Clue Book A; its text names Throtl
        [33] = "THROTL TEMPLE",         // Clue Book B; the temple of the evil goddess, between 32 and 34
        [34] = "THROTL CATACOMBS",      // Clue Book C; its text names the catacombs
        [36] = "SOLACE",                // the opening: its text names Solace (a new game's save row)
        [48] = "GARGATH",               // Clue Book D; its text names the gates of Gargath
        [49] = "GARGATH KEEP",          // Clue Book E; its text names the keep
        [50] = "JELEK",                 // Clue Book F; its text names Jelek's armoury
        [64] = "NERAKA",                // Clue Book J; its text names the ruins of Neraka
        [66] = "NERAKA PRISON",         // Clue Book K; its text names the prison; from and to 64
        [67] = "SIR DARGAARD'S TOMB",   // Clue Book G; its text names the tomb and Sir Dargaard
        [68] = "SOUTHERN OUTPOST",      // Clue Book I; its text names the inn of the Southern Outpost
        [80] = "SANCTION",              // Clue Book L; its text names the city
        [81] = "TEMPLE OF HUERZYD",     // Clue Book M (and N, the shadow people's tunnel, on the same map); its text names the temple
        [82] = "TEMPLE OF DUERGHAST",   // Clue Book O; its text names the temple and its dungeons
        [96] = "FLYING CITADEL",        // Clue Book P and Q; its text names the citadels over Kernen
        [97] = "KERNEN",                // Clue Book R; its text names the heart of Kernen
        [98] = "MYRTANI'S BASE",        // Clue Book S; 97's text names Myrtani's base, whose doors lead here
        [99] = "OGRE BASE",             // Clue Book H; 16's text names the ogre base
    };

    /// <summary>The scripts left without a name on purpose, with why. The importer calls them "Script n", which the shell
    /// shows as no place (<see cref="AreaDocument.PlaceName"/>).</summary>
    public static readonly IReadOnlyDictionary<int, string> Unnamed = new Dictionary<int, string>
    {
        [18] = "a switch between areas: no text, no map, it starts 68, 80 or 97 at once",
        [57] = "the unattended demo",
    };

    /// <summary>The name of area script <paramref name="script"/>, or null for one of <see cref="Unnamed"/>.</summary>
    public static string? Area(int script) => Scripts.GetValueOrDefault(script);
}
