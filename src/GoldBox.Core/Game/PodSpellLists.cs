using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's spell lists: <c>tpov_00bb:09de</c>(mode) with its row builder
/// PoD tpov_00bb:0502 (modes 0, 1, 4,
/// 5) and the heading pass after it (docs/re/pod-spells.md section 4). PoD's record: 141 memorised slots from 0x1E, the
/// book 0xB2 + id (ids 1..126), the slot bytes 0x17D + 9·class + level − 1. The ids DS:83BF and counts DS:8332 hold 141
/// rows; the node list is DS:832E.
/// </summary>
public static class PodSpellLists
{
    /// <summary>PoD: the spell book (one byte per id 1..126 at 0xB2 + id), the slot bytes (0x17C + 9·class + level),
    /// the magic-user slot bytes mode 4 reads (0x18E + level), the memorised slots (141 from 0x1E), the rows the lists
    /// hold at most (DS:83BF, 141).</summary>
    public const int Book = 0xB2, Slots = 0x17C, MageSlots = 0x18E, Memorised = 0x1E, MemorisedCount = 141, MaxRows = 141;

    /// <summary>
    /// PoD tpov_00bb:09de(mode) on the current character <paramref name="c"/> (DS:9CEE): 0 the 141 memorised slots
    /// (0x1E + i) whose byte is 1..0x7F and castable (<paramref name="canCast"/> = <c>tpov_00bb:0000</c>(c, byte AND 0x7F,
    /// 0)); 5 those above 0x7F and castable (pending, shown " *"); 1 the ids 1..126 in the book (0xB2 + id ≠ 0) whose
    /// slot byte for the spell's class and level (0x17C + 9·class + level) is ≠ 0 and castable; 4 the ids 1..126 of
    /// casting class 2 (magic-user) not in the book whose magic-user slot byte 0x18E + level is ≠ 0 (no castable test;
    /// SotSB's learn table is gone). Each id goes in once (a repeat counts, DS:8332), before the first listed id of a
    /// higher level (DS:651B + 16·id). Then the heading pass (<see cref="FightSpells.CotabListHeadings(IReadOnlyList{int},
    /// Func{int, int})"/>). Another mode lists nothing.
    /// </summary>
    public static List<CampSpellRow> Build(int mode, EclCharacter c, SpellTable table, Func<int, bool> canCast)
    {
        var rows = new List<(int Id, int Count, bool Pending)>();
        bool dqk = c.PoolsRecord.IsDqk;
        int Level(int id) => table[id & 0x7F].Level;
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
                for (int i = 0; i < MemorisedCount; i++)
                {
                    byte b = c.Pools[Memorised + i];
                    if (mode == 0 ? b != 0 && canCast(b & 0x7F) && b < 0x80 : b > 0x7F && canCast(b & 0x7F))
                        Add(b);
                }
                break;
            case 1:
                for (int id = 1; id <= FightSpells.PodLastId; id++)
                {
                    var t = table[id];
                    // Dark Queen 0x5AE19: no slot test; a deity spell only while he does not have it yet (0x5C2EF)
                    bool offered = dqk ? t.CastClass != DqkCamp.DeityClass || !HasInMemory(c, id)
                        : c.Pools[Slots + t.Level + (sbyte)t.CastClass * 9] != 0;
                    if (c.Pools[Book + id] != 0 && offered && canCast(id))
                        Add(id);
                }
                break;
            case 4:
                for (int id = 1; id <= FightSpells.PodLastId; id++)
                {
                    var t = table[id];
                    if (c.Pools[MageSlots + t.Level] != 0 && t.CastClass == 2 && c.Pools[Book + id] == 0)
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

    private static bool HasInMemory(EclCharacter c, int id)
    {
        for (int i = 0; i < DqkCamp.MemorisedCount; i++)
            if ((c.PoolsRecord[Memorised + i] & 0x7F) == id)
                return true;
        return false;
    }

    /// <summary>PoD: the Cast list (mode 0) for <paramref name="c"/> outside a fight or in one (<paramref name="inFight"/>,
    /// DS:880C = 5).</summary>
    public static List<CampSpellRow> CastList(EclCharacter c, SpellTable table, bool inFight) =>
        Build(0, c, table, id => FightSpells.PodCanCast(table[id].CastClass, c, false, inFight));
}
