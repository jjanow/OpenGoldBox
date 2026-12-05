using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>
/// Curse's Cast list in a fight (<c>tpov_008d:276d</c> → <c>tpov_00af:347c</c>(kind 0) → <c>tpov_00c2:0a74</c>(0) with
/// the row routine <c>:05b9</c>; docs/re/cotab-spells.md §4): castable memorised spells over the 84 slots, by level, each
/// once with its count; a heading at the head for the first level and before each higher level. Our wordings for the
/// headings and names (no game files); a Curse module gives the program's by key.
/// </summary>
public class CotabCastListTests
{
    private sealed class Idle : IFightController
    {
        public void Act(Fight fight, EclCharacter creature, bool auto) { }
    }

    private static SpellInfo Mu(byte level) => new(2, level, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0);

    [Fact]
    public void The_list_runs_by_level_with_a_heading_per_level_and_counts()
    {
        ListRequest? shown = null;
        var view = new CombatView();
        var chooser = new CombatChooser(q =>
        {
            if (q is ListRequest l)
                shown = l;
            return null;
        }, view)
        {
            SpellName = id => id switch { 5 => "Magic Missile", 20 => "Web", 30 => "Fireball", 70 => "Cone of Cold", _ => null },
        };
        var map = new CombatMap(new CombatTables(new byte[64 * 4], new byte[64], new byte[16], new byte[16],
            [7, 2, 3, 6], new byte[8], new byte[8], new byte[60]));
        var fight = new Fight(new EclMemory(), new EncounterState(),
            new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]), _ => 0, new Idle(), map);
        var table = new SpellTable(new Dictionary<int, SpellInfo> { [5] = Mu(1), [20] = Mu(2), [30] = Mu(3), [70] = Mu(5) }, size: 100);
        fight.Spells = new FightSpells(table, new EffectHandlers(_ => 0) { Cotab = true }, _ => 0) { Cotab = true };
        view.Fight = fight;
        var mage = new EclCharacter(null, 0x1A6, CreatureLayout.Cotab) { Name = "MAGE" };
        mage[CreatureField.Abilities + 1] = 17; // Int
        mage[CreatureField.Levels + 5] = 9;     // magic-user 9
        // slot order: Fireball, Magic Missile, Web, Magic Missile, (a pending Web), …, Cone of Cold past PoR's 21 slots
        byte[] mem = [30, 5, 20, 5, 20 | 0x80];
        for (int i = 0; i < mem.Length; i++)
            mage[CreatureField.SpellsMemorised + i] = mem[i];
        mage[CreatureField.SpellsMemorised + 60] = 70;

        var menu = new FightMenu(fight, mage, chooser);
        Assert.Null(chooser.ChooseSpell(menu, []));
        Assert.NotNull(shown);
        Assert.Equal(
            ["LEVEL 1", "  MAGIC MISSILE (2)", "LEVEL 2", "  WEB", "LEVEL 3", "  FIREBALL", "LEVEL 5", "  CONE OF COLD"],
            shown!.Rows);
        Assert.Equal(new HashSet<int> { 0, 2, 4, 6 }, shown.Labels);
    }

    [Fact]
    public void Headings_follow_the_program_walk()
    {
        // the first id's level at the head; then a heading only where a level rises (a level-0 id keeps the walk's level)
        static int Level(int id) => id / 10;
        Assert.Equal([(0, 1), (2, 2), (3, 4)], FightSpells.CotabListHeadings([10, 11, 20, 40], Level));
        Assert.Equal([(0, 3)], FightSpells.CotabListHeadings([30, 31], Level));
        Assert.Empty(FightSpells.CotabListHeadings([], Level));
    }

    [Fact]
    public void A_curse_module_gives_the_list_page_texts_by_key()
    {
        // a Curse module has no PoR program: GameText reads the Msg keys from text/en.json (title and prompt)
        var t = new GameText(new Dictionary<string, string> { ["Msg.InMemory"] = "in Memory", ["Msg.ChooseSpell"] = "Choose Spell: " });
        Assert.Equal("in Memory", t.FromFiles(Msg.InMemory));
        Assert.Equal("Choose Spell: ", t.FromFiles(Msg.ChooseSpell));
        Assert.Null(t.FromFiles(Msg.OnScroll)); // absent: our words
        Assert.Equal(2, t.FromGame);
    }
}
