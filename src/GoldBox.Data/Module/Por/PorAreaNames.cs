namespace GoldBox.Data.Module.Por;

/// <summary>
/// The area names the PoR importer writes into <c>areas/&lt;script&gt;.json</c> (docs/module-format.md §6). The game
/// files hold no area names, so these are our own short names, after the area list in docs/re/geo-format.md "Maps and
/// areas" (Lee's chapter 6); not game text. Kept to 19 characters, the save list's area column.
/// </summary>
public static class PorAreaNames
{
    /// <summary>Short names of the maps by GEO block (map id).</summary>
    public static readonly IReadOnlyDictionary<int, string> Maps = new Dictionary<int, string>
    {
        [0] = "NEW PHLAN",
        [1] = "BUCCANEER BASE",
        [2] = "TEXTILE HOUSE",
        [3] = "VALJEVO CASTLE",
        [4] = "VALJEVO CASTLE",
        [5] = "VALJEVO CASTLE",
        [6] = "VALJEVO CASTLE",
        [7] = "VALJEVO TOWER",
        [9] = "STOJANOW GATE",
        [10] = "VALHINGEN GRAVEYARD",
        [13] = "KOBOLD CAVES",
        [14] = "KOVEL MANSION",
        [15] = "MENDOR'S LIBRARY",
        [16] = "LIZARDMAN KEEP",
        [17] = "NOMAD CAMP",
        [18] = "PODAL PLAZA",
        [20] = "SLUMS",
        [21] = "SOKAL KEEP",
        [22] = "YARASH'S PYRAMID",
        [23] = "YARASH'S PYRAMID",
        [24] = "TEMPLE OF BANE",
        [25] = "WILDERNESS LAIR",
        [26] = "WILDERNESS LAIR",
        [27] = "WILDERNESS LAIR",
        [28] = "ZHENTIL OUTPOST",
        [29] = "KUTO'S WELL",
        [30] = "LIZARDMAN CATACOMB",
        [31] = "WEALTHY AREA",
        [32] = "KUTO'S CATACOMBS",
    };

    /// <summary>The wilderness the overland view of scripts 25–27 shows (view modes 2–4).</summary>
    public static readonly IReadOnlyDictionary<int, string> Wilderness = new Dictionary<int, string>
    {
        [25] = "WEST WILDERNESS",
        [26] = "CENTRAL WILDERNESS",
        [27] = "EAST WILDERNESS",
    };

    /// <summary>The script with no map of its own and no map name to borrow: 19, the silver dragon lair.</summary>
    private static readonly Dictionary<int, string> Scripts = new()
    {
        [19] = "SILVER DRAGON LAIR",
    };

    /// <summary>
    /// The name of area script <paramref name="script"/>: its own, else the name of the map with the same id (most
    /// areas use one number for both), else the name of the first map it loads (8 and 11 load map 0); null if none.
    /// </summary>
    public static string? Area(int script, IReadOnlyList<int> maps) =>
        Scripts.TryGetValue(script, out var s) ? s
        : Maps.TryGetValue(script, out var m) ? m
        : maps.Select(i => Maps.GetValueOrDefault(i)).FirstOrDefault(n => n is not null);

    /// <summary>The names of the maps the area loads that differ from the area's own name (ordered by map id), or null.</summary>
    public static Dictionary<int, string>? MapsOf(string? area, IEnumerable<int> maps)
    {
        var d = maps.Order().Where(Maps.ContainsKey).Where(i => Maps[i] != area).ToDictionary(i => i, i => Maps[i]);
        return d.Count > 0 ? d : null;
    }
}
