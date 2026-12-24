using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Curse of the Azure Bonds v1.3's spell lists: <c>tpov_00c2:0a74</c>(mode) with its row builders <c>:05b9</c> (modes
/// 0, 1, 4, 5) and <c>:03ed</c> (the scroll modes 2, 3, 6 through <c>:0912</c> / <c>:09f4</c>), as the list page
/// <c>tpov_00af:347c</c>(kind) calls it (docs/re/cotab-spells.md §4). The kinds and their callers: 0 "in Memory" (the
/// fight's Cast <c>tpov_008d:27ac</c>, the camp's <c>tpov_009d:04d5</c>), 1 "in Grimoire" and 5 "to Memorize" (Memorize
/// <c>tpov_009d:0955</c> / <c>:09db</c>), 3 "on Scrolls" and 6 "to Scribe" (Scribe <c>:0bab</c>, <c>:0e24</c>), 4 "to
/// Choose" (training's new spell <c>tpov_00a7:4d07</c>), 2 "on Scroll" (the scroll in use DS:72B6: the item use
/// <c>tpov_00af:2478</c> at <c>:24b9</c>, a near call Ghidra misses), and 0 also View's S (<c>tpov_00af:0b70</c> at <c>:0df8</c>).
/// </summary>
public static class CotabSpellLists
{
    /// <summary>The spell book (one byte per id 1..100 at +0x78 + id) and the "to choose" slot bytes (+300 + 5·class + level).</summary>
    public const int Book = 0x78, ChooseSlots = 300, LastId = 100;

    /// <summary>
    /// Modes 0, 1, 4, 5 (<c>:0a74</c> → <c>:05b9</c>): 0 the 84 memorised slots whose byte is 1..0x7F, 5 those above
    /// 0x7F (pending, the row prefixed " *"), each when the castable test takes the id (byte AND 0x7F); 1 the ids
    /// 1..100 in the book (+0x78 + id ≠ 0) that are castable; 4 the ids 1..100 whose slot byte +300 + 5·class + level
    /// (table bytes 0 and 1, signed) is non-zero, castable and not in the book. Each id goes in once (a repeat counts,
    /// DS:4B60), before the first listed id of a higher level (so by level, each level in scan order); then the
    /// heading pass (<see cref="FightSpells.CotabListHeadings(IReadOnlyList{int}, Func{int, int})"/>: a heading at the
    /// head and before each row of a higher level). An unknown mode lists nothing. <paramref name="canCast"/> is
    /// <c>tpov_00c2:001e</c>(id, current character).
    /// </summary>
    public static List<CampSpellRow> Build(int mode, EclCharacter c, SpellTable table, Func<int, bool> canCast)
    {
        var rows = new List<(int Id, int Count, bool Pending)>();
        int Level(int id) => (sbyte)table[id & 0x7F].Level;
        void Add(int b)
        {
            int id = b & 0x7F, level = Level(id);
            int at = rows.FindIndex(r => r.Id == id || level < Level(r.Id));
            if (at < 0)
                rows.Add((id, 1, b > 0x7F));
            else if (rows[at].Id == id)
                rows[at] = (id, rows[at].Count + 1, rows[at].Pending);
            else
                rows.Insert(at, (id, 1, b > 0x7F));
        }
        switch (mode)
        {
            case 0:
            case 5:
            {
                int n = c.Layout?.Slot(CreatureField.SpellsMemorised)?.Count ?? 84;
                for (int i = 0; i < n; i++)
                {
                    byte b = c[CreatureField.SpellsMemorised + i];
                    if (mode == 0 ? b != 0 && canCast(b & 0x7F) && b < 0x80 : b > 0x7F && canCast(b & 0x7F))
                        Add(b);
                }
                break;
            }
            case 1:
                for (int id = 1; id <= LastId; id++)
                    if (c[Book + id] != 0 && canCast(id))
                        Add(id);
                break;
            case 4:
                for (int id = 1; id <= LastId; id++)
                {
                    var s = table[id];
                    if (c[ChooseSlots + (sbyte)s.CastClass * 5 + (sbyte)s.Level] != 0 && canCast(id) && c[Book + id] == 0)
                        Add(id);
                }
                break;
            default:
                return [];
        }
        var headings = FightSpells.CotabListHeadings([.. rows.Select(r => r.Id)], Level);
        var result = new List<CampSpellRow>(rows.Count);
        int h = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            int? heading = null;
            for (; h < headings.Count && headings[h].Before == i; h++)
                heading = headings[h].Level;
            result.Add(new CampSpellRow(rows[i].Id, rows[i].Pending, null, heading) { Count = rows[i].Count });
        }
        return result;
    }

    /// <summary>
    /// <c>:0912</c>'s identification on Curse: the scroll shows its spells (+0x35 := 0) when the reader carries effect
    /// 0x10, or with a cleric scroll (item class DS:5D10 + 16·type = 12) when the reader has a cleric level (+0x109 &gt;
    /// 0, signed) or is a dual-class whose level at the change (+0xE6) is below the old cleric level (+0x111), signed.
    /// PoR's 0x27466 has no dual-class test.
    /// </summary>
    /// <param name="gtsf">Gateway (<c>tpov_00d3:08b2</c>): the cleric level, or the old one once it counts again.</param>
    public static bool Identifies(EclCharacter c, int itemClass, bool gtsf = false) =>
        c.HasEffect(0x10)
        || (gtsf && TurnUndead.LevelGtsf(c, 0) > 0 && itemClass == 12)
        || (!gtsf && ((sbyte)c[CreatureField.Levels] > 0 || (sbyte)c[CreatureField.LevelAtChange] < (sbyte)c[CreatureField.LevelsOld])
            && itemClass == 12);
}
