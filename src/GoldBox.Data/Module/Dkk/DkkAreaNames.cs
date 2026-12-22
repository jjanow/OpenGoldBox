namespace GoldBox.Data.Module.Dkk;

/// <summary>
/// The area names the Death Knights importer writes into <c>areas/&lt;script&gt;.json</c> (docs/module-format.md section 6), by
/// Curse's rule (<see cref="Cotab.CotabAreaNames"/>, s87 / s119): the game files hold no area names, so these are our own
/// short names, given only where the script's own text (or the text of the script that leads there) or the game's Clue
/// Book names the place (docs/re/dkk-ecl.md "Area names"). At most 19 characters.
/// </summary>
public static class DkkAreaNames
{
    public static readonly IReadOnlyDictionary<int, string> Scripts = new Dictionary<int, string>
    {
        [16] = "GARGATH OUTPOST",       // the opening: its text names the outpost (a new game's save row)
        [17] = "WILDERNESS",            // the overland: its text names each place it leads to
        [32] = "KALAMAN",               // Clue Book C; its text names Kalaman
        [33] = "VINGAARD KEEP",         // Clue Book D; its text names Vingaard's main street
        [34] = "CEKOS",                 // Clue Book F; its text names Cekos
        [35] = "GARGATH OUTPOST",       // the outpost's vault: no map, from and to 36 only
        [36] = "GARGATH OUTPOST",       // Clue Book B; 17's text names it
        [48] = "CLERIST'S TOWER",       // Clue Book J; its text names the High Clerist's Tower (20 characters, one too long)
        [49] = "TOWER TUNNELS",         // Clue Book K; the tunnels dug under the tower, from and to 48
        [50] = "DRAGON PIT",            // Clue Book L; 33's text names the Dragon Pit
        [51] = "THROTL KEEP",           // Clue Book E; 17's text names it
        [64] = "CERBERUS GRAVEYARD",    // Clue Book N; 17's text names it
        [65] = "KUO-TOA SLAVE SHIP",    // Clue Book I; its text names the kuo-toa, the slaves and the ship
        [66] = "QUAZLE",                // Clue Book H; its text names Quazle
        [67] = "TUREF",                 // Clue Book G; its text names Turef
        [80] = "CERBERUS",              // Clue Book M; its text names Cerberus
        [81] = "DULCIMER",              // Clue Book O; its text names Dulcimer
        [82] = "VOICE WOOD",            // Clue Book P; its text names Voice Wood
        [84] = "CERBERUS",              // its text names Cerberus (loads map 80)
        [96] = "DARGAARD KEEP",         // Clue Book Q; its text names the keep
        [97] = "DARGAARD KEEP",         // Clue Book R; the second floor, between 96 and 98
        [98] = "DARGAARD KEEP",         // Clue Book S; its text names the keep's top floor
        [99] = "DAVE'S CHALLENGE",      // Clue Book X; 17's text names it at the entrance
    };

    /// <summary>The scripts left without a name on purpose, with why. The importer calls them "Script n", which the shell
    /// shows as no place (<see cref="AreaDocument.PlaceName"/>).</summary>
    public static readonly IReadOnlyDictionary<int, string> Unnamed = new Dictionary<int, string>
    {
        [2] = "the unattended demo",
        [83] = "four places on one map: a farming village, a pirate ship, the fun house, the Father of Trees (Clue Book T to W)",
    };

    /// <summary>The name of area script <paramref name="script"/>, or null for one of <see cref="Unnamed"/>.</summary>
    public static string? Area(int script) => Scripts.GetValueOrDefault(script);
}
