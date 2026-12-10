using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Secret of the Silver Blades v1.30's spell lists: <c>tpov_0113:0b3e</c>(mode) with its row builder <c>:05d3</c>
/// (modes 0, 1, 4, 5) and the heading pass after it (docs/re/sotsb-spells.md §4). The lists the camp (Cast, Memorize,
/// Scribe), training's new spell and the fight's Cast show. The scroll modes 2 (<c>:08dd</c>, the item DS:8A8A), 3 and 6
/// (<c>:0a62</c>) and mode 7 (<c>:09f5</c>) are <see cref="SotsbScrolls"/>.
/// </summary>
public static class SotsbSpellLists
{
    /// <summary>The spell book (one byte per id 1..117 at +0x70 + id), the mage slot bytes +0x146 + level (levels 1..7)
    /// mode 4 reads, the ids the lists hold at most (DS:60E9, 126).</summary>
    public const int Book = 0x70, MageSlots = 0x146, MaxRows = 126;

    /// <summary>The learn table DS:5851 + 11·level + k (levels 1..7, k 1..11, 0 ends a row): mode 4's ids.</summary>
    public const int LearnDsOffset = 0x5851, LearnRow = 11;

    /// <summary>
    /// Modes 0, 1, 4, 5 on the current character <paramref name="c"/> (DS:7D38): 0 the 75 memorised slots (+0x1E..)
    /// whose byte is 1..0x7F and castable (<paramref name="canCast"/> = <c>tpov_0113:0000</c>(c, byte AND 0x7F, 0)); 5
    /// those above 0x7F and castable (pending, shown " *"); 1 the ids 1..117 in the book (+0x70 + id ≠ 0) and castable;
    /// 4 for each spell level 1..7 whose mage slot byte +0x146 + level is ≠ 0, the ids of the learn table row
    /// (<paramref name="learn"/>, DS:5851 + 11·level + k, k = 1.. up to the first 0, at most 11) not in the book (no
    /// castable test). Each id goes in once (a repeat counts, DS:5D00), before the first listed id of a higher level
    /// (DS:449E + 16·id, signed). Then the heading pass (<see cref="FightSpells.CotabListHeadings(IReadOnlyList{int},
    /// Func{int, int})"/>: the same walk; the heading is the level's ordinal DS:09E1 + 4·level and the word DS:09DA).
    /// Another mode lists nothing. <paramref name="learn"/> null: mode 4 lists nothing.
    /// </summary>
    public static List<CampSpellRow> Build(int mode, EclCharacter c, SpellTable table, Func<int, bool> canCast,
        IReadOnlyList<byte>? learn = null)
    {
        var rows = new List<(int Id, int Count, bool Pending)>();
        int Level(int id) => (sbyte)table[id & 0x7F].Level;
        void Add(int b)
        {
            int id = b & 0x7F, level = Level(id);
            int at = rows.FindIndex(r => r.Id == id || level < Level(r.Id));
            if (at < 0)
            {
                if (rows.Count < MaxRows)
                    rows.Add((id, 1, b > 0x7F));
            }
            else if (rows[at].Id == id)
                rows[at] = (id, rows[at].Count + 1, rows[at].Pending);
            else
            {
                rows.Insert(at, (id, 1, b > 0x7F));
                if (rows.Count > MaxRows)
                    rows.RemoveAt(MaxRows);
            }
        }
        switch (mode)
        {
            case 0:
            case 5:
            {
                int n = c.Layout?.Slot(CreatureField.SpellsMemorised)?.Count ?? 75;
                for (int i = 0; i < n; i++)
                {
                    byte b = c[CreatureField.SpellsMemorised + i];
                    if (mode == 0 ? b != 0 && canCast(b & 0x7F) && b < 0x80 : b > 0x7F && canCast(b & 0x7F))
                        Add(b);
                }
                break;
            }
            case 1:
                for (int id = 1; id <= FightSpells.SotsbLastId; id++)
                    if (c[Book + id] != 0 && canCast(id))
                        Add(id);
                break;
            case 4:
                if (learn is null)
                    break;
                for (int level = 1; level <= 7; level++)
                {
                    if (c[MageSlots + level] == 0)
                        continue;
                    for (int k = 1; k < 12; k++)
                    {
                        int at = level * LearnRow + k;
                        byte id = at < learn.Count ? learn[at] : (byte)0;
                        if (id == 0)
                            break;
                        if (c[Book + id] == 0)
                            Add(id);
                    }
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

    /// <summary>The Cast list (mode 0) for <paramref name="c"/> outside a fight or in one (<paramref name="inFight"/>,
    /// DS:67E7 = 5): what the camp's and the command line's Cast show, and the fight's Cast.</summary>
    public static List<CampSpellRow> CastList(EclCharacter c, SpellTable table, bool inFight) =>
        Build(0, c, table, id => FightSpells.SotsbCanCast(table[id].CastClass, c, false, inFight));
}
