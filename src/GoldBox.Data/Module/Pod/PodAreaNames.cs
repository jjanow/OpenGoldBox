namespace GoldBox.Data.Module.Pod;

/// <summary>
/// The area names the PoD importer writes into <c>areas/&lt;script&gt;.json</c> (docs/module-format.md section 6), by
/// Curse's rule (<see cref="Cotab.CotabAreaNames"/>, s87 / s119) held strictly (s207): the game files hold no area names,
/// so these are our own short names, given only where the script's own text names the place (docs/re/pod-program-tables.md
/// "Area names"). A script missing here keeps the importer's "Script n", which
/// the shell shows as no place (<c>PodGame.PlaceName</c>): its text names no one place. At most 19 characters.
/// </summary>
public static class PodAreaNames
{
    public static readonly IReadOnlyDictionary<int, string> Scripts = new Dictionary<int, string>
    {
        [16] = "PHLAN",               // its text names Phlan (the gate guard; maps 16, 17)
        [18] = "ELMINSTER'S CAMP",    // its text names Elminster's camp in Limbo
        [19] = "ZHENTIL KEEP",        // its text names the gate to Zhentil Keep
        [21] = "HILL GIANT STEADING", // its text names the hill giants' steading
        [22] = "TAYDOME'S KEEP",      // its text names Taydome's Keep
        [24] = "PHLAN",               // its text names Phlan (the return; maps 16, 17)
        [33] = "DRAGON AERIE",        // its text names the dragons' aerie
        [34] = "THORNE'S LAIR",       // its text names Thorne's lair (Thorne and his hoard are in it)
        [36] = "ARCAM'S CAVES",       // its text names the caves of Arcam the beholder
        [50] = "TEMPLE OF TYR",       // its text names the temple of Tyr (the entrance hall)
        [51] = "MOANDER'S BODY",      // its text names Moander's flesh (a wound in his side)
        [52] = "MOANDER'S BODY",      // its text names Moander's mouth and brain
        [53] = "MOANDER'S BODY",      // its text names Moander's heart
        [55] = "MOANDER'S BODY",      // its text names Moander's tissues
        [65] = "GOTHMENES' PALACE",   // its text names the palace of Gothmenes (the antechamber)
        [66] = "MYTH DRANNOR GLEN",   // its text names a glen outside Myth Drannor's walls
        [70] = "RED TOWER",           // its text names the Red Tower's garden (maps 70, 71)
        [73] = "GOTHMENES' PALACE",   // its text names Gothmenes and his palace
        [74] = "GOTHMENES' PALACE",   // its text names the palace of Gothmenes (map 65)
        [81] = "TESTING GROUNDS",     // its text names the testing ground
        [82] = "KALISTES' PARLOR",    // its text names Kalistes' parlor (maps 82, 84)
    };

    /// <summary>The name of area script <paramref name="script"/>, or null where its text names no one place.</summary>
    public static string? Area(int script) => Scripts.GetValueOrDefault(script);
}
