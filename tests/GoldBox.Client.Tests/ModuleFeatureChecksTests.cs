using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Module;

namespace GoldBox.Client.Tests;

/// <summary>
/// The Client's checks of the manifest's <c>features</c> block (backlog step 18c, docs/plan/options-survey.md section
/// 3.3): a forbidden feature's menu entry is left out, or its behaviour is off.
/// </summary>
public class ModuleFeatureChecksTests
{
    private static readonly ModuleFeatures None = new()
    {
        CampFix = false, RestMemorizes = false, SaveAnywhere = false, Automap = false, AutomapEverywhere = false,
        WeaponSets = false, CharacterImport = false,
        Difficulty = new ModuleDifficulty { Allowed = false, Default = "squire" },
    };

    private static CampContext Camp(ModuleFeatures features)
    {
        var p = new EclParty();
        p.Members.Add(new EclCharacter { Name = "A" });
        p.CurrentIndex = 0;
        var t = new TradeContext
        {
            Dialog = new Dialog(_ => null, new TextWindow()),
            Text = new GameText(),
            Party = p,
            Pool = new uint[7],
            Treasure = [],
            Random = n => 0,
        };
        var c = CampScreenTests.Camp(t);
        return new CampContext
        {
            Trade = c.Trade, State = c.State, Spells = c.Spells, Rest = c.Rest, Memory = c.Memory, Cast = c.Cast,
            Fix = new CampFix(c.Rest, n => 0, (m, n) => false),
            Features = features,
        };
    }

    [Fact]
    public void Camp_fix_forbidden_leaves_fix_off_the_camp_line()
    {
        Assert.Contains("FIX", ShellCamp.WordsOf(CampScreens.CampRulesOf(Camp(ModuleFeatures.All))));
        Assert.DoesNotContain("FIX", ShellCamp.WordsOf(CampScreens.CampRulesOf(Camp(None))));
    }

    [Fact]
    public void Difficulty_forbidden_leaves_level_out_of_alter_and_plays_the_default()
    {
        Assert.Contains(ShellAlter.Entry.Level, ShellAlter.Offered(CampScreens.Rules(Camp(ModuleFeatures.All))));
        Assert.DoesNotContain(ShellAlter.Entry.Level, ShellAlter.Offered(CampScreens.Rules(Camp(None))));
        Assert.Equal(DifficultyLevel.Squire, None.Level(DifficultyLevel.Champion)); // a save's CHAMPION reads as the default
    }

    [Fact]
    public void Save_anywhere_forbidden_leaves_save_off_the_adventure_menu()
    {
        using var runner = new ScriptRunner();
        var memory = new EclMemory();
        var player = new ClientPlayer(runner, () => memory) { Saves = new SaveBook(new ClientSettings(), "/s") };
        Assert.True(player.CanSave);
        Assert.Contains(AdventureCommand.Save, ShellAdventure.Line(new AdventureRules { Save = player.CanSave }));
        player.Features = None;
        Assert.False(player.CanSave); // the adventure menu's SAVE and the save key both ask CanSave
        Assert.DoesNotContain(AdventureCommand.Save, ShellAdventure.Line(new AdventureRules { Save = player.CanSave }));
    }

    [Fact]
    public void Automap_forbidden_turns_the_automap_off_and_everywhere_forbidden_keeps_the_scripts_limit()
    {
        var settings = new ClientSettings { Automap = true, AutomapEverywhere = true };
        var qol = new QolSaveSections();
        var open = new AutomapSession(settings, qol, () => { });
        Assert.True(open.On);
        Assert.True(open.Everywhere);
        var shut = new AutomapSession(settings, new QolSaveSections(), () => { }, None);
        Assert.False(shut.On);
        Assert.False(shut.Everywhere);
        Assert.False(shut.Shows(7)); // no map of area 7 recorded where the program allows it
        var limited = new AutomapSession(settings, new QolSaveSections(), () => { }, new ModuleFeatures { AutomapEverywhere = false });
        Assert.True(limited.On);
        Assert.False(limited.Everywhere);
    }

    [Fact]
    public void Rest_memorizes_forbidden_empties_a_cast_spells_slot()
    {
        Assert.True(ShellStandards.KeepCast(null));
        Assert.True(ShellStandards.KeepCast(ModuleFeatures.All));
        Assert.False(ShellStandards.KeepCast(None));
    }
}
