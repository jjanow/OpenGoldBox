using System.Text.Json.Serialization;
using GoldBox.Core.Game;

namespace GoldBox.Data.Module;

/// <summary>The manifest's <c>features.difficulty</c> (docs/module-format.md section 4).</summary>
public sealed record ModuleDifficulty
{
    /// <summary>False: no LEVEL in camp Alter; the module plays at <see cref="Default"/>.</summary>
    public bool Allowed { get; init; } = true;

    /// <summary><c>novice</c>, <c>squire</c>, <c>veteran</c>, <c>adept</c> or <c>champion</c>: the level of a new game
    /// (null: not set here; the chain's first one, else <c>veteran</c>).</summary>
    public string? Default { get; init; }
}

/// <summary>
/// The manifest's <c>features</c> block (docs/module-format.md section 4, s205; backlog step 18c): which of the 1992
/// shell's standard features the module allows. Every field defaults to allowed, so an absent block or field allows it
/// (an imported Gold Box game gets no block from the importer); unknown fields are ignored. Cheats and the player's
/// preferences are not here. <see cref="Resolve"/> applies the <c>dependsOn</c> chain rule.
/// </summary>
public sealed record ModuleFeatures
{
    /// <summary>Everything allowed, difficulty default VETERAN: a module without a block (or content that is no module).</summary>
    public static ModuleFeatures All { get; } = new() { Difficulty = new ModuleDifficulty { Default = "veteran" } };

    /// <summary>FIX on the camp menu.</summary>
    public bool CampFix { get; init; } = true;

    /// <summary>A rest memorises the spells cast since the last one again (a cast spell's slot stays pending).</summary>
    public bool RestMemorizes { get; init; } = true;

    /// <summary>The difficulty level (null: allowed, no default set here).</summary>
    public ModuleDifficulty? Difficulty { get; init; }

    /// <summary>SAVE on the adventure menu (and the command line's save key); false: save only in camp.</summary>
    public bool SaveAnywhere { get; init; } = true;

    /// <summary>The automap (recording and screen).</summary>
    public bool Automap { get; init; } = true;

    /// <summary>The automap everywhere; false: it obeys the scripts' "no area map here" cell ($49FB).</summary>
    public bool AutomapEverywhere { get; init; } = true;

    /// <summary>Weapon sets in fights (FIRE and the set swap).</summary>
    public bool WeaponSets { get; init; } = true;

    /// <summary>Characters from other games and modules (the character manager's transfers) in the party menu.</summary>
    public bool CharacterImport { get; init; } = true;

    /// <summary>Whether camp Alter offers LEVEL.</summary>
    [JsonIgnore]
    public bool DifficultyAllowed => Difficulty?.Allowed ?? true;

    /// <summary>The difficulty default as a level (an absent or unknown word reads as VETERAN).</summary>
    [JsonIgnore]
    public DifficultyLevel DefaultLevel => ParseLevel(Difficulty?.Default) ?? DifficultyLevel.Veteran;

    /// <summary>
    /// The level play uses: the player's <paramref name="chosen"/> one where the module allows a choice, else
    /// <see cref="DefaultLevel"/> (a save's or a setting's level outside what is allowed reads as the default).
    /// </summary>
    public DifficultyLevel? Level(DifficultyLevel? chosen) => DifficultyAllowed ? chosen : DefaultLevel;

    /// <summary>
    /// A game that keeps its level in its own memory (SotSB's $4CF4, PoD's global 0x26): where the module allows no
    /// choice, the level becomes <see cref="DefaultLevel"/> (a save's level outside what is allowed reads as the default).
    /// </summary>
    public void Enforce(DifficultyRule rule)
    {
        if (!DifficultyAllowed && rule.Get() != DefaultLevel)
            rule.Set(DefaultLevel);
    }

    /// <summary>A level from its word (null for null or an unknown word).</summary>
    public static DifficultyLevel? ParseLevel(string? word) =>
        Enum.GetValues<DifficultyLevel>().Cast<DifficultyLevel?>()
            .FirstOrDefault(l => string.Equals(l.ToString(), word, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The features of a module chain (<paramref name="chain"/>[0] the opened module, then its dependencies in lookup
    /// order): a feature is allowed only if no module in the chain forbids it (an add-on can tighten what its base allows,
    /// never loosen it); <c>difficulty.default</c> is the main module's, else the first dependency's that sets a known
    /// word, else VETERAN.
    /// </summary>
    public static ModuleFeatures Resolve(IEnumerable<ModuleManifest> chain)
    {
        var r = new Accumulator();
        foreach (var m in chain)
            if (m.Features is { } f)
                r.Add(f);
        return r.Result();
    }

    private sealed class Accumulator
    {
        private bool _fix = true, _rest = true, _level = true, _save = true, _map = true, _everywhere = true, _sets = true,
            _import = true;
        private DifficultyLevel? _default;

        public void Add(ModuleFeatures f)
        {
            _fix &= f.CampFix;
            _rest &= f.RestMemorizes;
            _level &= f.DifficultyAllowed;
            _save &= f.SaveAnywhere;
            _map &= f.Automap;
            _everywhere &= f.AutomapEverywhere;
            _sets &= f.WeaponSets;
            _import &= f.CharacterImport;
            _default ??= ParseLevel(f.Difficulty?.Default);
        }

        public ModuleFeatures Result() => new()
        {
            CampFix = _fix,
            RestMemorizes = _rest,
            Difficulty = new ModuleDifficulty
            {
                Allowed = _level,
                Default = (_default ?? DifficultyLevel.Veteran).ToString().ToLowerInvariant(),
            },
            SaveAnywhere = _save,
            Automap = _map,
            AutomapEverywhere = _everywhere,
            WeaponSets = _sets,
            CharacterImport = _import,
        };
    }

    /// <summary>The resolved features of <paramref name="content"/> when it is a module (<see cref="GameModule.Features"/>),
    /// else <see cref="All"/>.</summary>
    public static ModuleFeatures Of(Games.IGameContent? content) => (content as GameModule)?.Features ?? All;
}
