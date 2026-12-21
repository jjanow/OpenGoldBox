using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Champions of Krynn v1.2's spell lists: <c>tpov_00ba:0b21</c>(mode) with its castable test <c>:0083</c>, the
/// knight's "already memorised" test <c>:001e</c> and the row add <c>:0628</c>, as the list page <c>tpov_00a8:34ec</c>
/// calls it (the fight's Cast <c>tpov_0088:28bd</c>, camp <c>tpov_009a:0a0d</c> / <c>:1098</c> Memorize / <c>:132b</c>,
/// training <c>tpov_00a4:4d9e</c>). Modes 0 (in memory), 1 (in the book) and 5 (to memorise) are here; mode 4 (to
/// choose) is <see cref="CokTraining.Learnable"/>; the scroll modes 2, 3, 6 (<c>:0981</c>, <c>:0a6f</c>) are not
/// ported <c>[?]</c>. Checked against the program by tools/scripts/cok_spelllist_oracle.py.
/// </summary>
public static class CokSpellLists
{
    /// <summary>The book bytes (+0x62 + id, ids 1..0x6B) and the memorised slots (+0x1E, 0x3A bytes).</summary>
    public const int Book = 0x62, LastId = 0x6B, Memorised = 0x1E, Slots = 0x3A;

    /// <summary>The fight flag DS:4B49 is 5 in a fight.</summary>
    public const int FightMode = 5;

    private static sbyte S(byte b) => (sbyte)b;

    /// <summary>
    /// <c>tpov_00ba:0083</c>(id, record): the spell class (table field 0) decides. 0 and 2 (cleric, knight): WIS +0x15
    /// at least 9 and a level +0xF9 above 0, or the second class (<see cref="CokRecalc.SecondClassActive"/>) with
    /// +0x101 above 0, or +0x100 at least 6, or +0x108 at least 6 with the second class. 1 (druid): WIS at least 9 and
    /// +0xFD at least 7, or +0x105 at least 7 with the second class. 3 (magic-user): INT +0x13 at least 9, unless the
    /// race +0x5A is 6 with armour (+0x14F/+0x151 non-zero) in a fight with +0xFD below 9 and (no second class, or
    /// +0x105 below 9, or +0xFE below 1 with no second class or +0x106 below 1). Any other class: false. Levels signed.
    /// </summary>
    public static bool CanCast(byte castClass, EclCharacter c, bool inFight)
    {
        byte[] r = c.Record;
        bool A() => CokRecalc.SecondClassActive(r);
        switch (castClass)
        {
            case 0:
            case 2:
                if (r[0x15] < 9)
                    return false;
                return !(S(r[0xF9]) < 1 && (!A() || S(r[0x101]) < 1) && S(r[0x100]) < 6 && (S(r[0x108]) < 6 || !A()));
            case 1:
                if (r[0x15] < 9)
                    return false;
                return !(S(r[0xFD]) < 7 && (!A() || S(r[0x105]) < 7));
            case 3:
                if (r[0x13] < 9)
                    return false;
                bool armour = (r[0x14F] | r[0x150] | r[0x151] | r[0x152]) != 0;
                return !(r[0x5A] == 6 && armour && inFight && S(r[0xFD]) < 9
                         && ((!A() || S(r[0x105]) < 9) || (S(r[0xFE]) < 1 && (!A() || S(r[0x106]) < 1))));
            default:
                return false;
        }
    }

    /// <summary>
    /// <c>tpov_00ba:001e</c>(id, record): a knight's spell (class 2) whose id is in a memorised slot 1..0x39 (the
    /// first slot +0x1E is not looked at, as in the program).
    /// </summary>
    public static bool KnightMemorised(int id, EclCharacter c, SpellTable table)
    {
        if (table[id & 0x7F].CastClass != 2)
            return false;
        for (int i = 1; i < Slots; i++)
            if ((c.Record[Memorised + i] & 0x7F) == (id & 0x7F))
                return true;
        return false;
    }

    /// <summary>
    /// <c>tpov_00ba:0b21</c>(mode) for modes 0, 1, 5: 0 the 0x3A memorised slots whose byte is 1..0x7F, 5 those above
    /// 0x7F (pending, starred), each when <see cref="CanCast"/> takes the id; 1 the ids 1..0x6B in the book that are
    /// castable and not a memorised knight's spell (<see cref="KnightMemorised"/>). The add <c>:0628</c>: a repeat
    /// counts, a new id goes before the first listed id of a higher level; then the headings (a heading at the head and
    /// before each row of a higher level). Other modes list nothing here.
    /// </summary>
    public static List<CampSpellRow> Build(int mode, EclCharacter c, SpellTable table, bool inFight)
    {
        var rows = new List<(int Id, int Count, bool Pending)>();
        int Level(int id) => (sbyte)table[id & 0x7F].Level;
        bool Can(int id) => CanCast(table[id & 0x7F].CastClass, c, inFight);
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
                for (int i = 0; i < Slots; i++)
                {
                    byte b = c.Record[Memorised + i];
                    if (mode == 0 ? b != 0 && Can(b) && b < 0x80 : b > 0x7F && Can(b))
                        Add(b);
                }
                break;
            case 1:
                for (int id = 1; id <= LastId; id++)
                    if (c.Record[Book + id] != 0 && Can(id) && !KnightMemorised(id, c, table))
                        Add(id);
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
}
