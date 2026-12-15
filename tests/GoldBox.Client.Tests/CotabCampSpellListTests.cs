using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>
/// Curse's camp spell lists (<c>tpov_00af:347c</c> → <c>tpov_00c2:0a74</c>, docs/re/cotab-spells.md §4) on the camp's
/// list page: with <see cref="CampSpells.CotabCastable"/> set the lists are Curse's (84 slots, by level, each spell once
/// with " (n)", a heading per higher level; the book over ids 1..100), without it PoR's. Our wordings (no game files).
/// </summary>
public class CotabCampSpellListTests
{
    private static SpellInfo Mu(byte level) => new(2, level, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0);

    private static readonly SpellTable Table =
        new(new Dictionary<int, SpellInfo> { [5] = Mu(1), [20] = Mu(2), [30] = Mu(3), [70] = Mu(5), [90] = Mu(7) }, size: 100);

    private static readonly ClientResources Res = new()
    {
        SpellName = id => id switch { 5 => "Magic Missile", 20 => "Web", 30 => "Fireball", 70 => "Cone of Cold", 90 => "Delayed Blast", _ => null },
    };

    private static EclCharacter Mage()
    {
        var mage = new EclCharacter(null, 0x1A6, CreatureLayout.Cotab) { Name = "MAGE" };
        mage[CreatureField.Abilities + 1] = 17; // Int
        mage[CreatureField.Levels + 5] = 14;    // magic-user 14
        byte[] mem = [30, 5, 20, 5, 20 | 0x80, 30 | 0x80];
        for (int i = 0; i < mem.Length; i++)
            mage[CreatureField.SpellsMemorised + i] = mem[i];
        mage[CreatureField.SpellsMemorised + 60] = 70; // past PoR's 21 slots
        mage[CotabSpellLists.Book + 90] = 1;            // an id past PoR's 55
        mage[CotabSpellLists.Book + 20] = 1;
        return mage;
    }

    private static CampSpells Curse() => new(Table, _ => false)
    {
        CotabCastable = (c, id) => FightSpells.CotabCanCast(Table[id & 0x7F].CastClass, c, false),
    };

    private static List<string> Rows(CampSpells spells, CampSpells.ListKind kind) =>
        SpellLists.Rows(Res, spells, Mage(), kind).Rows.SelectMany(r => (r.HeadingLevel is { } l
            ? new[] { Res.LevelName(l) ?? $"LEVEL {l}" } : []).Append(GoldBox.Core.Shell.ShellMagic.RowText(r, id => SpellLists.SpellName(Res, id)))).ToList();

    [Fact]
    public void Memory_runs_by_level_with_counts_over_84_slots()
    {
        Assert.Equal(
            ["LEVEL 1", "MAGIC MISSILE (2)", "LEVEL 2", "WEB", "LEVEL 3", "FIREBALL", "LEVEL 5", "CONE OF COLD"],
            Rows(Curse(), CampSpells.ListKind.InMemory));
    }

    [Fact]
    public void Pending_and_book_lists_are_curses()
    {
        Assert.Equal(["LEVEL 2", "WEB *", "LEVEL 3", "FIREBALL *"], Rows(Curse(), CampSpells.ListKind.ToMemorise));
        Assert.Equal(["LEVEL 2", "WEB", "LEVEL 7", "DELAYED BLAST"], Rows(Curse(), CampSpells.ListKind.SpellBook));
    }

    [Fact]
    public void Without_the_hook_the_lists_stay_pors()
    {
        // PoR's builder: slot order, no counts, 21 slots only
        var rows = Rows(new CampSpells(Table, _ => false), CampSpells.ListKind.InMemory);
        Assert.DoesNotContain("MAGIC MISSILE (2)", rows);
        Assert.DoesNotContain("CONE OF COLD", rows);
    }

    [Fact]
    public void To_choose_lists_unknown_spells_with_a_slot_for_their_class_and_level()
    {
        var mage = Mage();
        mage[CotabSpellLists.ChooseSlots + 2 * 5 + 5] = 1; // magic-user level 5
        mage[CotabSpellLists.ChooseSlots + 2 * 5 + 2] = 1; // level 2: Web is known, so not listed
        var rows = CotabSpellLists.Build(4, mage, Table, id => FightSpells.CotabCanCast(Table[id].CastClass, mage, false));
        Assert.Equal([70], rows.Select(r => r.Spell));
        Assert.Equal(5, rows[0].HeadingLevel);
    }
}
