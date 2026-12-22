using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Module;

namespace GoldBox.Core.Tests;

/// <summary>The manifest's <c>features</c> block (docs/module-format.md section 4, backlog step 18c): reading, the
/// <c>dependsOn</c> chain rule, the difficulty clamp and Add's sources.</summary>
public class ModuleFeaturesTests
{
    private static string Module(string parent, string id, string? features, params string[] deps)
    {
        var root = Path.Combine(parent, id);
        Directory.CreateDirectory(root);
        var depends = string.Join(", ", deps.Select(d => $"{{ \"id\": \"{d}\" }}"));
        var block = features is null ? "" : $", \"features\": {features}";
        File.WriteAllText(Path.Combine(root, ModuleManifest.FileName),
            $"{{ \"formatVersion\": \"0.2\", \"id\": \"{id}\", \"dependsOn\": [{depends}]{block} }}");
        return root;
    }

    private static ModuleFeatures Resolved(string root) =>
        ModuleFeatures.Resolve(ModuleResolver.Open(root).Chain.Select(m => m.Manifest));

    /// <summary>The main menu shows this message: it names the file, not the reader's position or a class (s228).</summary>
    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    public void A_damaged_manifest_names_its_file(string text)
    {
        var root = new TempFolder().Path;
        File.WriteAllText(Path.Combine(root, ModuleManifest.FileName), text);
        var e = Assert.Throws<FormatException>(() => ModuleManifest.Load(root));
        Assert.Contains(ModuleManifest.FileName, e.Message);
        Assert.DoesNotContain("GoldBox.Data", e.Message);
        Assert.DoesNotContain("BytePosition", e.Message);
    }

    [Fact]
    public void An_absent_block_allows_everything()
    {
        var dir = new TempFolder().Path;
        var root = Module(dir, "plain", null);
        Assert.Null(ModuleManifest.Load(root).Features);
        var f = Resolved(root);
        Assert.True(f.CampFix && f.RestMemorizes && f.DifficultyAllowed && f.SaveAnywhere && f.Automap
            && f.AutomapEverywhere && f.WeaponSets && f.CharacterImport);
        Assert.Equal(DifficultyLevel.Veteran, f.DefaultLevel);
        Assert.Equal(ModuleFeatures.All.DefaultLevel, f.DefaultLevel);
    }

    [Fact]
    public void A_partial_block_forbids_only_what_it_names_and_unknown_fields_are_ignored()
    {
        var dir = new TempFolder().Path;
        var root = Module(dir, "strict",
            "{ \"saveAnywhere\": false, \"difficulty\": { \"allowed\": false, \"default\": \"adept\" }, \"cheats\": false, \"future\": { \"x\": 1 } }");
        var m = ModuleManifest.Load(root);
        Assert.False(m.Features!.SaveAnywhere);
        Assert.True(m.Features.CampFix);
        var f = Resolved(root);
        Assert.False(f.SaveAnywhere);
        Assert.False(f.DifficultyAllowed);
        Assert.Equal(DifficultyLevel.Adept, f.DefaultLevel);
        Assert.True(f.CampFix && f.Automap && f.WeaponSets && f.CharacterImport && f.RestMemorizes);
    }

    [Fact]
    public void The_chain_only_tightens_and_the_default_comes_from_the_main_module_first()
    {
        var dir = new TempFolder().Path;
        Module(dir, "base", "{ \"campFix\": false, \"difficulty\": { \"default\": \"squire\" } }");
        Module(dir, "mid", "{ \"automap\": false, \"difficulty\": { \"default\": \"champion\" } }", "base");
        // the add-on tries to allow FIX again: the base's false stands
        var addon = Module(dir, "addon", "{ \"campFix\": true, \"weaponSets\": false }", "mid");
        var f = Resolved(addon);
        Assert.False(f.CampFix);
        Assert.False(f.Automap);
        Assert.False(f.WeaponSets);
        Assert.True(f.SaveAnywhere);
        Assert.Equal(DifficultyLevel.Champion, f.DefaultLevel); // the first dependency that sets one
        var own = Module(dir, "own", "{ \"difficulty\": { \"default\": \"novice\" } }", "mid");
        Assert.Equal(DifficultyLevel.Novice, Resolved(own).DefaultLevel); // the main module's own
    }

    [Fact]
    public void A_level_the_module_does_not_allow_reads_as_its_default()
    {
        var locked = new ModuleFeatures { Difficulty = new ModuleDifficulty { Allowed = false, Default = "squire" } };
        Assert.Equal(DifficultyLevel.Squire, locked.Level(DifficultyLevel.Champion));
        Assert.Equal(DifficultyLevel.Champion, ModuleFeatures.All.Level(DifficultyLevel.Champion));
        Assert.Null(ModuleFeatures.ParseLevel("novice,squire")); // one of the five words, nothing else
        Assert.Null(ModuleFeatures.ParseLevel("2"));
        Assert.Equal(DifficultyLevel.Adept, ModuleFeatures.ParseLevel("ADEPT"));
        var m = new EclMemory(profile: GoldBox.Core.Ecl.Profiles.EclProfiles.Pod110);
        m.PodGlobals[PodDifficulty.DifficultyGlobal] = 5; // a save at CHAMPION
        locked.Enforce(DifficultyRule.Pod(m));
        Assert.Equal(2, m.PodGlobals[PodDifficulty.DifficultyGlobal]); // SQUIRE (1 Novice .. 5 Champion)
    }

    [Fact]
    public void A_manifest_written_with_features_reads_back()
    {
        var dir = new TempFolder().Path;
        var m = new ModuleManifest
        {
            FormatVersion = ModuleManifest.CurrentFormatVersion, Id = "x",
            Features = new ModuleFeatures { CharacterImport = false },
        };
        m.Save(dir);
        Assert.Equal("0.2", ModuleManifest.Load(dir).FormatVersion);
        Assert.False(ModuleManifest.Load(dir).Features!.CharacterImport);
    }

    [Fact]
    public void Add_offers_the_own_roster_and_same_game_manager_characters_where_character_import_is_forbidden()
    {
        List<AddSource> sources =
        [
            new(ShellAdd.Curse, () => []), new(ShellAdd.Pool, () => []),
            new(ShellAdd.Manager, () => [new("OWN", "", () => null), new("OLD", "from Pool", () => null, Imported: true)]),
        ];
        Assert.Equal(3, ShellAdd.Allowed(sources, true).Count);
        Assert.Equal(2, ShellAdd.Allowed(sources, true)[2].Rows().Count);
        var allowed = ShellAdd.Allowed(sources, false);
        Assert.Equal([ShellAdd.Curse, ShellAdd.Manager], allowed.Select(s => s.Name));
        Assert.Equal(["OWN"], allowed[1].Rows().Select(r => r.Name));
        Assert.Equal([ShellAdd.Curse], ShellAdd.Allowed(sources[..2], false).Select(s => s.Name));
    }
}
