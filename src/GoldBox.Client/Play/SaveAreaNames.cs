namespace GoldBox.Client.Play;

/// <summary>
/// The area a save was made in, for the save list (docs/saves-qol.md "Area names"). The module's area name when it has
/// one (<c>areas/&lt;script&gt;.json</c> <c>name</c>, keyed by the save's current block $49F2); the PoR importer writes
/// none, since the game files hold no area names, so a PoR save is named from this table: short names of the maps by
/// GEO block (the save's $49C5), after the area list in docs/re/geo-format.md "Maps and areas" (Lee's chapter 6). Not
/// game text. On the overland (location type 2–4, the map cell is stale there) the wilderness by view mode.
/// </summary>
public static class SaveAreaNames
{
    private static readonly Dictionary<int, string> Maps = new()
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

    /// <summary>The longest name the list shows (the row's area column).</summary>
    public const int Width = 19;

    /// <summary>
    /// The name of a save's place: <paramref name="moduleName"/> (the module's name of block <paramref name="block"/>)
    /// when given, else the wilderness for location types 2–4, else the map's name, else <c>AREA n</c>.
    /// </summary>
    public static string Of(int locationType, int map, int block, Func<int, string?>? moduleName = null)
    {
        string name = moduleName?.Invoke(block) is { Length: > 0 } n ? n.ToUpperInvariant()
            : locationType switch
            {
                2 => "WEST WILDERNESS",
                3 => "CENTRAL WILDERNESS",
                4 => "EAST WILDERNESS",
                _ => Maps.TryGetValue(map, out var m) ? m : $"AREA {block}",
            };
        return name.Length > Width ? name[..Width] : name;
    }
}
