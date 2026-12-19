using System.Text.Json.Nodes;
using GoldBox.Client.Input;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Module;

namespace GoldBox.Client.Tests;

/// <summary>
/// The difficulty LEVEL (docs/plan/options-survey.md section 2.3; always set since s207): the setting's words, the
/// OPTIONS row (keys / pad and mouse step it; fixed where the module forbids the choice), the engine save's <c>qol</c>
/// section <c>difficulty</c> it travels in, and the old ORIGINAL word in settings files and saves.
/// </summary>
public class DifficultyOptionTests
{
    private sealed class Host : IScreenHost
    {
        public void Push(IScreen screen) { }
        public void Pop() { }
        public void Quit() { }
        public void SaveBindings() { }
    }

    private static readonly ModuleFeatures Squire = new() { Difficulty = new ModuleDifficulty { Default = "squire" } };
    private static readonly ModuleFeatures Fixed = new() { Difficulty = new ModuleDifficulty { Allowed = false, Default = "adept" } };

    [Fact]
    public void Words_round_trip_and_unknown_reads_as_the_module_default()
    {
        var s = new ClientSettings();
        Assert.Null(s.DifficultyChoice);
        Assert.Null(s.Difficulty);
        Assert.Equal(DifficultyLevel.Veteran, s.DifficultyFor(ModuleFeatures.All));
        Assert.Equal(DifficultyLevel.Squire, s.DifficultyFor(Squire));
        foreach (var l in Enum.GetValues<DifficultyLevel>())
        {
            s.DifficultyChoice = l;
            Assert.Equal(l, ClientSettings.ParseDifficulty(s.Difficulty));
            Assert.Equal(l, s.DifficultyFor(Squire));
            Assert.Equal(DifficultyLevel.Adept, s.DifficultyFor(Fixed)); // not allowed: the module's level
        }
        Assert.Equal("champion", s.Difficulty);
        foreach (var w in new[] { "original", "", "hard", "2", "Veteran2", null })
            Assert.Null(ClientSettings.ParseDifficulty(w));
        Assert.Equal(DifficultyLevel.Adept, ClientSettings.ParseDifficulty("ADEPT"));
    }

    [Fact]
    public void An_old_settings_file_with_original_reads_as_the_module_default_and_keeps_the_other_settings()
    {
        // client.json before s207: ORIGINAL and the switches that went (weapon sets, automap, item details, SotSB's plus).
        var s = ClientSettings.FromJson("""
            { "Difficulty": "original", "WeaponSets": true, "Automap": false, "AutomapEverywhere": false,
              "ItemDetails": false, "AutoAmmoMaxPlusSotsb": 3, "AutoAmmoMaxPlus": 2, "PartyHud": false, "SortItems": false,
              "AutomapPanel": false, "CampSpellSets": true }
            """);
        Assert.Null(s.DifficultyChoice);
        Assert.Equal(DifficultyLevel.Veteran, s.DifficultyFor(ModuleFeatures.All));
        Assert.Equal(DifficultyLevel.Squire, s.DifficultyFor(Squire));
        Assert.Equal(DifficultyLevel.Adept, s.DifficultyFor(Fixed));
        // nothing reset: the file's other values stand, the defaults flipped in s207 included
        Assert.Equal((2, false, false, false, true), (s.AutoAmmoMaxPlus, s.PartyHud, s.SortItems, s.AutomapPanel, s.CampSpellSets));
        // and a new file's defaults: the preferences on
        var fresh = new ClientSettings();
        Assert.Equal((0, true, true, true), (fresh.AutoAmmoMaxPlus, fresh.PartyHud, fresh.SortItems, fresh.AutomapPanel));
        // written back, the file still reads the same: no level chosen
        var back = ClientSettings.FromJson(s.ToJson());
        Assert.Null(back.DifficultyChoice);
    }

    [Fact]
    public void Options_row_steps_through_the_five_levels_by_keys_pad_and_mouse()
    {
        var s = new ClientSettings();
        int saves = 0;
        var oldModule = SettingToggle.DifficultyModule;
        SettingToggle toggle;
        try
        {
            SettingToggle.DifficultyModule = () => null;
            toggle = SettingToggle.Difficulty(s, () => saves++);
        }
        finally
        {
            SettingToggle.DifficultyModule = oldModule;
        }
        Assert.Equal("DIFFICULTY: VETERAN", toggle.Row); // none chosen: the default
        Assert.All(toggle.Help, h => Assert.True(h.Length <= 37, h));
        var screen = new OptionsScreen(new TextFont(new byte[177 * 8]), new Host(), [new OptionGroup("DIFFICULTY", [toggle])]);
        var input = new ActionInput(InputBindings.Defaults());
        void Press(GameAction a)
        {
            input.Update(default, default, default, TimeSpan.Zero, _ => null);
            input.Inject(a);
            screen.Update(input);
        }
        Press(GameAction.Confirm);
        Assert.Equal(DifficultyLevel.Adept, s.DifficultyChoice);
        Press(GameAction.MenuRight);
        Press(GameAction.MenuRight);
        Assert.Equal(DifficultyLevel.Novice, s.DifficultyChoice); // CHAMPION, then wraps to NOVICE (no ORIGINAL)
        Press(GameAction.MenuLeft);
        Assert.Equal("DIFFICULTY: CHAMPION", toggle.Row);
        // A click on the row (row 4: under the heading on row 3) steps it on.
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        if (screen.MapClick(new ScreenClick(40, 4 * 8 + 4, false)) is { } a)
            input.Inject(a);
        screen.Update(input);
        Assert.Equal(DifficultyLevel.Novice, s.DifficultyChoice);
        Assert.Equal(5, saves); // one per step
    }

    [Fact]
    public void Options_row_shows_the_module_default_and_is_fixed_where_the_module_forbids_the_choice()
    {
        var s = new ClientSettings();
        var oldModule = SettingToggle.DifficultyModule;
        try
        {
            // The row is built before a game is loaded (OptionGroups.Build at start-up) and follows the module after.
            int saves = 0;
            SettingToggle.DifficultyModule = () => null;
            var row = SettingToggle.Difficulty(s, () => saves++);
            Assert.Equal("DIFFICULTY: VETERAN", row.Row);

            SettingToggle.DifficultyModule = () => Squire;
            Assert.Equal("DIFFICULTY: SQUIRE", row.Row);

            SettingToggle.DifficultyModule = () => Fixed;
            s.DifficultyChoice = DifficultyLevel.Novice;
            Assert.Equal("DIFFICULTY: ADEPT (FIXED)", row.Row);
            Assert.True(row.Row.Length <= SettingToggle.RowWidth, row.Row);
            Assert.All(row.Help, h => Assert.True(h.Length <= 37, h));
            row.Flip();
            row.Step(false);
            Assert.Equal("DIFFICULTY: ADEPT (FIXED)", row.Row);
            Assert.Equal(DifficultyLevel.Novice, s.DifficultyChoice); // untouched
            Assert.Equal(0, saves);

            // A module that allows the level again: the row shows the choice and steps.
            SettingToggle.DifficultyModule = () => Squire;
            Assert.Equal("DIFFICULTY: NOVICE", row.Row);
            row.Step(false);
            Assert.Equal(DifficultyLevel.Champion, s.DifficultyChoice);
            row.Flip();
            Assert.Equal(DifficultyLevel.Novice, s.DifficultyChoice);
            Assert.Equal(2, saves);
        }
        finally
        {
            SettingToggle.DifficultyModule = oldModule;
        }
    }

    [Fact]
    public void On_SotSB_and_PoD_the_row_reads_and_sets_the_games_own_level_the_camp_alter_level_one_value()
    {
        var s = new ClientSettings { DifficultyChoice = DifficultyLevel.Adept };
        var (oldModule, oldGame) = (SettingToggle.DifficultyModule, SettingToggle.DifficultyGame);
        try
        {
            int saves = 0;
            SettingToggle.DifficultyModule = () => Squire;
            var row = SettingToggle.Difficulty(s, () => saves++);
            // PoD: global 0x26 (1 Novice .. 5 Champion), what camp Alter > LEVEL reads and sets (DifficultyRule.Pod)
            var m = new GoldBox.Core.Ecl.EclMemory(profile: GoldBox.Core.Ecl.Profiles.EclProfiles.Pod110);
            var pod = DifficultyRule.Pod(m);
            pod.Set(DifficultyLevel.Squire);
            SettingToggle.DifficultyGame = () => pod;
            Assert.Equal("DIFFICULTY: SQUIRE", row.Row);
            row.Flip();
            Assert.Equal(DifficultyLevel.Veteran, pod.Get());
            Assert.Equal(3, m.PodGlobals[PodDifficulty.DifficultyGlobal]);
            pod.Set(DifficultyLevel.Champion); // camp Alter > LEVEL
            Assert.Equal("DIFFICULTY: CHAMPION", row.Row);
            // SotSB: the level word $4CF4 (a stand-in cell here)
            var word = DifficultyLevel.Novice;
            SettingToggle.DifficultyGame = () => new DifficultyRule(() => word, l => word = l);
            Assert.Equal("DIFFICULTY: NOVICE", row.Row);
            row.Step(false);
            Assert.Equal(DifficultyLevel.Champion, word);
            // the setting is not those games' level: untouched and not saved
            Assert.Equal(DifficultyLevel.Adept, s.DifficultyChoice);
            Assert.Equal(0, saves);
            // a module that fixes the level: fixed there too
            SettingToggle.DifficultyModule = () => Fixed;
            Assert.Equal("DIFFICULTY: ADEPT (FIXED)", row.Row);
            row.Flip();
            Assert.Equal(DifficultyLevel.Champion, word);
        }
        finally
        {
            (SettingToggle.DifficultyModule, SettingToggle.DifficultyGame) = (oldModule, oldGame);
        }
    }

    [Fact]
    public void The_level_travels_in_the_save_section_an_old_save_keeps_the_setting_and_a_new_game_takes_the_default()
    {
        var s = new ClientSettings { DifficultyChoice = DifficultyLevel.Adept };
        int saves = 0;
        var qol = new QolSaveSections();
        // As Program.cs wires it: no reset of its own (a load or an area jump keeps the level), a new game resets it.
        qol.Register(ClientSettings.DifficultySection, s.WriteDifficulty, n => s.ReadDifficulty(n, () => saves++), () => { });
        qol.NewGameStarted = () => s.ResetDifficulty(() => saves++);
        // Attach / Restore touch only the qol sections.
        var empty = new EngineSaveDocument
        {
            FormatVersion = EngineSaveDocument.CurrentFormatVersion, Module = null!, Vm = "", Memory = [], Position = null!, Script = null!,
        };
        var saved = qol.Attach(empty);
        Assert.Equal("adept", (string?)saved.Qol![ClientSettings.DifficultySection]!["level"]);

        s.DifficultyChoice = DifficultyLevel.Novice;
        qol.Restore(saved);
        Assert.Equal(DifficultyLevel.Adept, s.DifficultyChoice);
        Assert.Equal(1, saves);

        // None chosen writes no section; a save without one (older, or converted from an original file) keeps the setting.
        s.DifficultyChoice = null;
        Assert.Null(qol.Attach(empty).Qol);
        s.DifficultyChoice = DifficultyLevel.Champion;
        qol.Restore(empty);
        Assert.Equal(DifficultyLevel.Champion, s.DifficultyChoice);
        Assert.Equal(1, saves);

        // An unknown word keeps it too.
        s.DifficultyChoice = DifficultyLevel.Squire;
        s.ReadDifficulty(new JsonObject { ["level"] = "legend" }, () => saves++);
        s.ReadDifficulty(new JsonObject { ["level"] = 3 }, () => saves++);
        s.ReadDifficulty(new JsonObject(), () => saves++);
        Assert.Equal(DifficultyLevel.Squire, s.DifficultyChoice);
        Assert.Equal(1, saves);

        // An old save's "original" (before s207) reads as the module's default, without throwing.
        var old = empty with { Qol = new SortedDictionary<string, JsonNode?> { [ClientSettings.DifficultySection] = new JsonObject { ["level"] = "original" } } };
        qol.Restore(old);
        Assert.Null(s.DifficultyChoice);
        Assert.Equal(DifficultyLevel.Squire, s.DifficultyFor(Squire));
        Assert.Equal(DifficultyLevel.Adept, s.DifficultyFor(Fixed));
        Assert.Equal(2, saves);

        // A load of an original Curse / SotSB file or an --area jump (Reset: no save sections) keeps the chosen level.
        s.DifficultyChoice = DifficultyLevel.Champion;
        qol.Reset();
        Assert.Equal(DifficultyLevel.Champion, s.DifficultyChoice);
        Assert.Equal(2, saves);

        // A new game (no save behind it) starts at the module's difficulty.default.
        qol.NewGame();
        Assert.Null(s.DifficultyChoice);
        Assert.Equal(DifficultyLevel.Squire, s.DifficultyFor(Squire));
        Assert.Equal(3, saves);
        qol.NewGame();
        Assert.Equal(3, saves); // already the default: not saved again
    }
}
