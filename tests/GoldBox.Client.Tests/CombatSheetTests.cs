using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Shell;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>
/// PoR's and Curse's rule for the engine's character page (<see cref="SheetRules.Por"/>, backlog step 18b merge step 9:
/// what GAME.OVR 0x21084 reads of the record), on hand-made records with our fallback words (no game files); the page's
/// layout is the shell's (<see cref="ShellSheetPage"/>). Before the merge the program's page (CombatSheet) was checked
/// pixel for pixel against DOSBox-X on the six members of save K (s18); its layout tests went with it.
/// </summary>
public class CombatSheetTests
{
    private static EclCharacter Fighter()
    {
        var c = new EclCharacter { Name = "Tester" };
        c[0x10D] = 1;           // in play
        c[0x10] = 18;
        c[0x16] = 5;            // 18/05
        c[0x11] = 9;
        c.SetWord(0x88 + 2 * 0, 7);   // copper
        c.SetWord(0x88 + 2 * 4, 300); // platinum
        c[0x96 + 2] = 3;        // fighter 3
        c[0x96 + 5] = 2;        // magic-user 2
        c[0x111] = 62;          // AC −2
        c[0x110] = 41;          // THAC0 19
        c[0x11B] = 4;
        c[0x32] = 9;            // hurt: yellow
        c[0x115] = 2;
        c[0x117] = 4;
        c[0x119] = 0xFF;        // −1
        c[0x11C] = 12;
        return c;
    }

    [Fact]
    public void The_sheet_reads_each_value_as_the_program_does()
    {
        var c = Fighter();
        var s = SheetRules.Por(new ClientResources(), c, null, null, _ => "X");
        Assert.Equal(("TESTER", (byte)11), (s.Name, s.NameColour));
        Assert.Equal(new ShellAbility(18, 5), s.Abilities[0]);
        Assert.Equal("18(05)", ShellSheetPage.AbilityText(s.Abilities[0]));
        Assert.Equal(9, s.Abilities[1].Value);
        // Money: kinds 6 down to 0.
        Assert.Equal([(SheetRules.CoinName(new ClientResources(), 4), 300L), (SheetRules.CoinName(new ClientResources(), 0), 7L)], s.Money);
        Assert.Equal("3/2", s.Levels);
        Assert.Equal(-2, s.ArmourClass);
        Assert.Equal((4, 9), (s.Hp, s.HpMax));
        Assert.Equal(19, s.Thac0);
        Assert.Equal("2d4-1", s.Damage);
        Assert.Equal(12, s.Movement);
        Assert.Null(s.Weapon);
        Assert.Null(s.Armour);
        // the page: HP yellow below the maximum
        Assert.Contains(ShellSheetPage.Cells(s), x => x is { Col: 4, Row: 18, Text: "4", Colour: ShellSheetPage.Yellow });
    }

    [Fact]
    public void Strength_100_shows_00_and_npcs_get_their_tag()
    {
        var c = Fighter();
        c[0x16] = 100;
        c[0x84] = 0x80;
        c[0x10E] = 1;
        c[0x11B] = 9;
        var s = SheetRules.Por(new ClientResources(), c, new byte[63], new byte[63], _ => "ITEM");
        Assert.Equal("18(00)", ShellSheetPage.AbilityText(s.Abilities[0]));
        Assert.Equal(14, s.NameColour); // hostile: yellow
        Assert.True(s.Npc);
        Assert.Equal(("ITEM", "ITEM"), (s.Weapon, s.Armour));
        Assert.Contains(ShellSheetPage.Cells(s), x => x is { Row: 1, Text: "NPC" });
        Assert.Contains(ShellSheetPage.Cells(s), x => x is { Col: 4, Row: 18, Colour: ShellSheetPage.Green }); // full HP
    }

    /// <summary>The same fighter written by field into a record of <paramref name="layout"/>.</summary>
    private static EclCharacter FighterIn(CreatureLayout layout)
    {
        var c = new EclCharacter(null, layout.RecordSize, layout) { Name = "Tester" };
        c[CreatureField.InPlay] = 1;
        c[CreatureField.Abilities] = 18;
        c[CreatureField.StrengthExceptional] = 5;
        c[CreatureField.Abilities + 1] = 9;
        c[CreatureField.Gender] = 1;
        c.SetWord(CreatureField.Age, 23);
        c.SetWord(CreatureField.Money, 7);
        c.SetWord(CreatureField.Money + 8, 300);
        c[CreatureField.Levels + 2] = 3;
        c[CreatureField.Levels + 5] = 2;
        c.SetDWord(CreatureField.Experience, 70000);
        c[CreatureField.Ac] = 62;
        c[CreatureField.Thac0] = 41;
        c[CreatureField.Hp] = 4;
        c[CreatureField.HpMax] = 9;
        c[CreatureField.Dice] = 2;
        c[CreatureField.Sides] = 4;
        c[CreatureField.DamageBonus] = 0xFF;
        c.SetWord(CreatureField.Encumbrance, 512);
        c[CreatureField.Movement] = 12;
        c[CreatureField.Status] = 2;
        return c;
    }

    [Fact]
    public void A_curse_record_shows_the_same_page_as_the_same_member_in_pool()
    {
        // G8: the page reads every field through the record layout (Curse's 422-byte record had shown AC 60 / HP 0).
        var por = ShellSheetPage.Cells(SheetRules.Por(new ClientResources(), FighterIn(CreatureLayout.Por), null, null, _ => ""));
        var curse = SheetRules.Por(new ClientResources(), FighterIn(CreatureLayout.Cotab), null, null, _ => "");
        Assert.Equal(por, ShellSheetPage.Cells(curse));
        Assert.Equal((-2, 4, "3/2"), (curse.ArmourClass, curse.Hp, curse.Levels));
    }

    /// <summary>Haste 0x27 doubles and Slow 0x2A halves the page's movement, as they do in a fight (the program has the two
    /// the wrong way round: docs/re/original-bugs.md).</summary>
    [Fact]
    public void Movement_doubles_with_haste_and_halves_with_slow()
    {
        int Movement(params byte[] effects)
        {
            var c = Fighter();
            foreach (byte e in effects)
                c.Effects.Add([e, 0, 0, 0, 0, 0, 0, 0, 0]);
            return SheetRules.Por(new ClientResources(), c, null, null, _ => "").Movement;
        }
        Assert.Equal((12, 24, 6, 12), (Movement(), Movement(0x27), Movement(0x2A), Movement(0x27, 0x2A)));
    }

    [Fact]
    public void The_shared_highlight_carries_over_and_resets_past_the_last_entry()
    {
        var h = new MenuHighlight();
        Assert.Equal(0, h.Start(7));
        h.Chosen(6);
        Assert.Equal(0, h.Start(4));  // Done after the main menu's Done: past the end → first
        h.Chosen(1);
        Assert.Equal(1, h.Start(7));
        Assert.Equal(1, h.Start(3));
        h.Chosen(-1);                 // a cancel leaves it
        Assert.Equal(1, h.Index);
    }

    [PorFact]
    public void The_load_menu_leaves_the_highlight_on_the_slots_place_among_the_saves()
    {
        var d = PorData.Dir!;
        // The shipped folder holds saves A, B and J (DOSBox-X: "A B J"; Load B → the area line on Cast).
        var letters = Directory.EnumerateFiles(d, "SAVGAM?.DAT").Select(f => char.ToUpperInvariant(Path.GetFileName(f)[6])).Order().ToList();
        foreach (var (ch, i) in letters.Select((ch, i) => (ch, i)))
            Assert.Equal(i, GoldBox.Client.Screens.ExploreScreen.LoadMenuIndex(d, ch));
        Assert.Equal(0, GoldBox.Client.Screens.ExploreScreen.LoadMenuIndex(d, 'Z'));
    }

    [PorFact]
    public void Gender_2_reads_past_the_gender_table_as_the_program_does()
    {
        var d = PorData.Dir!;
        // The program's Restoration at the race limit adds 1 to the gender byte (spells-effects.md; the engine fixes that,
        // original-bugs.md); DOSBox-X's View showed a female
        // elf after it as "COPPER ELF" (fixture restoration_limit): entry 2 of the 7-byte table at DS:0FEC is the
        // first coin name.
        var c = Fighter();
        c[0x9E] = 2;
        c[0x2E] = 2;
        var s = SheetRules.Por(ClientResources.Load(new GoldBox.Data.Por.PorGameDirectory(d)), c, null, null, _ => "");
        Assert.Equal(("COPPER", "ELF"), (s.Gender, s.Race));
    }

    [Fact]
    public void A_modules_engine_saves_count_as_the_load_menus_slots()
    {
        // A module keeps its shipped saves only as engine saves (saves/a.json, j.json; docs/module-format.md section 15).
        var tmp = Directory.CreateTempSubdirectory("goldbox-loadmenu-");
        try
        {
            foreach (var f in new[] { "a.json", "j.json", "SAVGAMB.DAT", "notes.txt" })
                File.WriteAllText(Path.Combine(tmp.FullName, f), "");
            Assert.Equal(0, GoldBox.Client.Screens.ExploreScreen.LoadMenuIndex(tmp.FullName, 'A'));
            Assert.Equal(1, GoldBox.Client.Screens.ExploreScreen.LoadMenuIndex(tmp.FullName, 'B'));
            Assert.Equal(2, GoldBox.Client.Screens.ExploreScreen.LoadMenuIndex(tmp.FullName, 'J'));
        }
        finally
        {
            tmp.Delete(recursive: true);
        }
    }
}
