namespace GoldBox.Data.Module.Sotsb;

/// <summary>
/// The area names the SotSB importer writes into <c>areas/&lt;script&gt;.json</c> (docs/module-format.md section 6), by
/// Curse's rule (<see cref="Cotab.CotabAreaNames"/>, s87 / s119): the game files hold no area names, so these are our own
/// short names, after the area list of GameBanshee's SotSB walkthrough and the section titles of the game's Clue Book
/// (1990), each given only where the script's own text names or plainly shows the place, or (as Curse's 2 and 18) where
/// the script keeps a named script's map or is entered only from it and leaves only to it
/// (docs/re/sotsb-program-tables.md "Area names"). Every one of SotSB's 22 scripts has a name. At most 19 characters.
/// </summary>
public static class SotsbAreaNames
{
    public static readonly IReadOnlyDictionary<int, string> Scripts = new Dictionary<int, string>
    {
        [3] = "WELL OF KNOWLEDGE",   // the demo: loads map 33 and 33's pieces; its text names the Well
        [16] = "NEW VERDIGRIS",
        [17] = "NEW VERDIGRIS",      // the opening vision; loads no map, its one exit is 16 (a new game's row)
        [32] = "OLD VERDIGRIS RUINS", // Clue Book P; the mine shaft, the bier and the amulet, the gate to the Well
        [33] = "WELL OF KNOWLEDGE",
        [34] = "BLACK CIRCLE HQ",    // Clue Book C; its text names the Black Circle's inner sanctum
        [48] = "MINES",              // the wheel lift's level menu (loads maps 48, 49)
        [49] = "MINES",              // mine levels on the lift's maps (its text counts the levels)
        [50] = "MINES",
        [51] = "MINES",              // the lower levels and the temple level
        [52] = "TEMPLE OF TYR",      // Clue Book D; Derf Strongarm's temple in the mine
        [64] = "DUNGEON LEVELS 10-7", // Clue Book O; entered from the bottom of the mines (51)
        [65] = "DUNGEON LEVELS 6-3", // Clue Book Q; between 64 and 66
        [66] = "DUNGEON LEVELS 2-1", // Clue Book R; the top level, its door leads to the crevasses (80)
        [68] = "DRIDER BASE",        // Clue Book S; entered from and left to 64
        [80] = "WESTERN CREVASSES",  // Clue Book T; the kidnapped woman
        [81] = "FROST GIANT VILLAGE", // Clue Book U; its text names the village
        [82] = "EASTERN CREVASSES",  // Clue Book V; the castle gates are here
        [96] = "CASTLE ENTRANCE",    // Clue Book W
        [97] = "CASTLE MIDDLE LEVEL", // Clue Book X; between 96 and 98, the stairways up and down
        [98] = "DREADLORD'S SANCTUM", // Clue Book Y; its text names the sanctum
        [99] = "DREADLORD'S SANCTUM", // the end: keeps map 98, entered from and left to 98
    };

    /// <summary>The name of area script <paramref name="script"/>, or null.</summary>
    public static string? Area(int script) => Scripts.GetValueOrDefault(script);
}
