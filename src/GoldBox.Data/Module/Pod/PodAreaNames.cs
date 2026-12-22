namespace GoldBox.Data.Module.Pod;

/// <summary>
/// The area names the PoD importer writes into <c>areas/&lt;script&gt;.json</c> (docs/module-format.md section 6), by
/// Curse's rule (<see cref="Cotab.CotabAreaNames"/>, s87 / s119): the game files hold no area names, so these are our own
/// short names, given only where the script's own text (or the text of the script that leads there) or the game's Clue
/// Book names the place (docs/re/pod-program-tables.md section 7). At most 19 characters.
/// </summary>
public static class PodAreaNames
{
    public static readonly IReadOnlyDictionary<int, string> Scripts = new Dictionary<int, string>
    {
        [16] = "PHLAN",                 // its text names Phlan (the gate guard; maps 16, 17)
        [17] = "WILDERNESS",            // the overland: its text names each place it leads to
        [18] = "ELMINSTER'S CAMP",      // its text names Elminster's camp in Limbo
        [19] = "ZHENTIL KEEP",          // its text names the gate to Zhentil Keep
        [21] = "HILL GIANT STEADING",   // its text names the hill giants' steading
        [22] = "TAYDOME'S KEEP",        // its text names Taydome's Keep
        [23] = "PHLAN",                 // its text names Phlan (the councillors' offices and friends; no map, from and to 16 and 24)
        [24] = "PHLAN",                 // its text names Phlan (the return; maps 16, 17)
        [25] = "WILDERNESS",            // the overland after the end: its text names each town
        [26] = "MULMASTER",             // Clue Book "Mulmaster": the arena, the temple of Bane; 17's text names the city
        [32] = "FIRE GIANT CAVE",       // Clue Book "Fire Giant Cave"; its text names the giants' cave, from 21
        [33] = "DRAGON AERIE",          // its text names the dragons' aerie
        [34] = "THORNE'S LAIR",         // its text names Thorne's lair (Thorne and his hoard are in it)
        [35] = "DROW STRONGHOLD",       // Clue Book "Descent to the Depths"; the Drow under Manshoon's Tower (48)
        [36] = "ARCAM'S CAVES",         // its text names the caves of Arcam the beholder
        [37] = "VALA'S CAVE",           // Clue Book "Vala vs. Vaasa"; its text names Vala and the cave
        [38] = "ARCAM'S CAVES",         // the caves' inner halls: keeps map 36, from 36 and back (or on to 18)
        [39] = "DAVE'S CHALLENGE",      // Clue Book "Dave's Challenge", from Phlan's docks (24)
        [40] = "DAVE'S CHALLENGE",      // its other rooms: no map, from and to 39
        [41] = "DROW STRONGHOLD",       // its wagon and coach: no map, from and to 35
        [42] = "ARCAM'S CAVES",         // its text names Arcam and his prison: no map, from and to 36
        [48] = "MANSHOON'S TOWER",      // Clue Book "Manshoon's Tower"; its text names the tower
        [49] = "MANSHOON'S TOWER",      // its gate questions and Manshoon's rooms: no map, from and to 48
        [50] = "TEMPLE OF TYR",         // its text names the temple of Tyr (the entrance hall)
        [51] = "MOANDER'S BODY",        // its text names Moander's flesh (a wound in his side)
        [52] = "MOANDER'S BODY",        // its text names Moander's mouth and brain
        [53] = "MOANDER'S BODY",        // its text names Moander's heart
        [54] = "TEMPLE OF TYR",         // its text names Tyr's temple: keeps map 50, from and to 50
        [55] = "MOANDER'S BODY",        // its text names Moander's tissues
        [64] = "DARK PHLAN",            // Clue Book "Dark Phlan"; its text names it
        [65] = "GOTHMENES' PALACE",     // its text names the palace of Gothmenes (the antechamber)
        [66] = "MYTH DRANNOR GLEN",     // its text names a glen outside Myth Drannor's walls
        [67] = "RED TOWER",             // Clue Book "Tower of Marcus", the upper levels; from 70
        [68] = "DROW SLAVE PITS",       // Clue Book "Silk and the Slaves of the Drow"; between 35 and 69
        [69] = "KALISTES' TEMPLE",      // Clue Book "Kalistes' Temple"; 83's text names it
        [70] = "RED TOWER",             // its text names the Red Tower's garden (maps 70, 71)
        [71] = "DROW SLAVE PITS",       // its prison: no map, from and to 68
        [72] = "KALISTES' TEMPLE",      // its courtyard, priests and portals: no map, from 69
        [73] = "GOTHMENES' PALACE",     // its text names Gothmenes and his palace
        [74] = "GOTHMENES' PALACE",     // its text names the palace of Gothmenes (map 65)
        [76] = "RED TOWER",             // the black hand's chamber: no map, from and to 70
        [77] = "RED TOWER",             // Marcus's rooms: no map, from and to 67
        [80] = "WEB DIMENSION",         // Clue Book "Web Dimension"; the way between its places
        [81] = "TESTING GROUNDS",       // its text names the testing ground
        [82] = "KALISTES' PARLOR",      // its text names Kalistes' parlor (maps 82, 84)
        [83] = "WEB DIMENSION",         // Clue Book "Web Dimension Minis"; the villages and ruins on map 83
        [84] = "KALISTES' PARLOR",      // the handservants and the larder: no map, from and to 82
        [85] = "WEB DIMENSION",         // its people: no map, from and to 83
        [86] = "TESTING GROUNDS",       // its rooms: no map, from and to 81
    };

    /// <summary>The scripts left without a name on purpose, with why. The importer calls them "Script n", which the shell
    /// shows as no place (<see cref="AreaDocument.PlaceName"/>).</summary>
    public static readonly IReadOnlyDictionary<int, string> Unnamed = new Dictionary<int, string>
    {
        [1] = "the developers' jumper",
        [2] = "a developers' test fight",
        [3] = "a developers' test fight",
        [4] = "the unattended demo",
        [20] = "several places on one map: a village, a farmhouse, a keep, an inn, a stockade (Clue Book \"Overland Minis\")",
        [27] = "the towns after the end: one script for all of them",
        [75] = "the end: the tower's fall and Gothmenes' last fight, in several places",
    };

    /// <summary>The name of area script <paramref name="script"/>, or null for one of <see cref="Unnamed"/>.</summary>
    public static string? Area(int script) => Scripts.GetValueOrDefault(script);
}
