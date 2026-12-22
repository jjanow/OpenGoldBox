using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Champions of Krynn v1.2's spell lists: <c>tpov_00ba:0b21</c>(mode) with its castable test <c>:0083</c>, the
/// special spells' "already memorised" test <c>:001e</c> and the row add <c>:0628</c>, as the list page <c>tpov_00a8:34ec</c>
/// calls it (the fight's Cast <c>tpov_0088:28bd</c>, camp <c>tpov_009a:0a0d</c> / <c>:1098</c> Memorize / <c>:132b</c>,
/// training <c>tpov_00a4:4d9e</c>). Modes 0 (in memory), 1 (in the book) and 5 (to memorise) are here; mode 4 (to
/// choose) is <see cref="CokTraining.Learnable"/>; the scroll modes 2, 3, 6 (<c>:0981</c>, <c>:0a6f</c>) are
/// <see cref="Scrolls"/>. Checked against the program by tools/scripts/cok_spelllist_oracle.py.
/// </summary>
public static partial class CokSpellLists
{
    /// <summary>The last spell id of the book bytes (CoK +0x62 + id, ids 1..0x6B).</summary>
    public static int LastId(CreatureLayout layout) => layout.Count(CreatureField.SpellsKnown) - 1;

    /// <summary>The memorised slots (CoK +0x1E, 0x3A bytes).</summary>
    public static int Slots(CreatureLayout layout) => layout.Count(CreatureField.SpellsMemorised);

    /// <summary>The fight flag DS:4B49 is 5 in a fight.</summary>
    public const int FightMode = 5;

    private static sbyte S(byte b) => (sbyte)b;

    /// <summary>
    /// <c>tpov_00ba:0083</c>(id, record): the spell class (table field 0) decides. 0 and 2 (cleric, a cleric's special spells): WIS +0x15
    /// at least 9 and a level +0xF9 above 0, or the second class (<see cref="CokRecalc.SecondClassActive"/>) with
    /// +0x101 above 0, or +0x100 at least 6, or +0x108 at least 6 with the second class. 1 (druid): WIS at least 9 and
    /// +0xFD at least 7, or +0x105 at least 7 with the second class. 3 (magic-user): INT +0x13 at least 9, unless the
    /// race +0x5A is 6 with armour (+0x14F/+0x151 non-zero) in a fight with +0xFD below 9 and (no second class, or
    /// +0x105 below 9, or +0xFE below 1 with no second class or +0x106 below 1). Any other class: false. Levels signed.
    /// </summary>
    public static bool CanCast(byte castClass, EclCharacter c, bool inFight)
    {
        KrynnRecord r = c.Record;
        if (r.Layout == CreatureLayout.Dkk)
            return DkkCanCast(castClass, r, inFight);
        bool A() => CokRecalc.SecondClassActive(r);
        switch (castClass)
        {
            case 0:
            case 2:
                if (r[CreatureField.Abilities + 2] < 9)
                    return false;
                return !(S(r[CreatureField.Levels]) < 1 && (!A() || S(r[CreatureField.LevelsOld]) < 1) && S(r[CreatureField.Levels + 7]) < 6 && (S(r[CreatureField.LevelsOld + 7]) < 6 || !A()));
            case 1:
                if (r[CreatureField.Abilities + 2] < 9)
                    return false;
                return !(S(r[CreatureField.Levels + 4]) < 7 && (!A() || S(r[CreatureField.LevelsOld + 4]) < 7));
            case 3:
                if (r[CreatureField.Abilities + 1] < 9)
                    return false;
                bool armour = (r[CreatureField.ReadiedPointers + 8] | r[CreatureField.ReadiedPointers + 9] | r[CreatureField.ReadiedPointers + 10] | r[CreatureField.ReadiedPointers + 11]) != 0;
                return !(r[CreatureField.Race] == 6 && armour && inFight && S(r[CreatureField.Levels + 4]) < 9
                         && ((!A() || S(r[CreatureField.LevelsOld + 4]) < 9) || (S(r[CreatureField.Levels + 5]) < 1 && (!A() || S(r[CreatureField.LevelsOld + 5]) < 1))));
            default:
                return false;
        }
    }

    /// <summary>
    /// <c>tpov_00ba:001e</c>(id, record): a cleric's special spell (class 2) whose id is in a memorised slot 1..0x39 (the
    /// first slot +0x1E is not looked at, as in the program).
    /// </summary>
    public static bool SpecialMemorised(int id, EclCharacter c, SpellTable table)
    {
        if (table[id & 0x7F].CastClass != 2)
            return false;
        int slots = Slots(KrynnRecord.LayoutOf(c));
        for (int i = 1; i < slots; i++)
            if ((c[CreatureField.SpellsMemorised + i] & 0x7F) == (id & 0x7F))
                return true;
        return false;
    }

    /// <summary>
    /// <c>tpov_00ba:0b21</c>(mode) for modes 0, 1, 5: 0 the 0x3A memorised slots whose byte is 1..0x7F, 5 those above
    /// 0x7F (pending, starred), each when <see cref="CanCast"/> takes the id; 1 the ids 1..0x6B in the book that are
    /// castable and not a memorised special spell (<see cref="SpecialMemorised"/>). The add <c>:0628</c>: a repeat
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
                int slots = Slots(KrynnRecord.LayoutOf(c));
                for (int i = 0; i < slots; i++)
                {
                    byte b = c[CreatureField.SpellsMemorised + i];
                    if (mode == 0 ? b != 0 && Can(b) && b < 0x80 : b > 0x7F && Can(b))
                        Add(b);
                }
                break;
            case 1:
                int last = LastId(KrynnRecord.LayoutOf(c));
                for (int id = 1; id <= last; id++)
                    if (c[CreatureField.SpellsKnown + id] != 0 && Can(id) && !SpecialMemorised(id, c, table))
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

    /// <summary>The item bytes the scroll lists read: type +0x2E, the hidden bits +0x35 (low 3), the spells +0x3C..+0x3E.</summary>
    public const int ItemType = 0x2E, Hidden = 0x35, ScrollBytes = 0x3C;

    /// <summary><c>tpov_00ba:5728</c> alone, the test of the camp's scribe routines (<c>tpov_009a:132b</c>, <c>:0640</c>,
    /// <c>tpov_00af:0b71</c>): an item of type 0x27 or 0x28, whoever reads. CoK's ITEMS gives both slot 10, so the
    /// other games' slot test (11..13) finds none.</summary>
    public static bool IsScroll(byte[] item) => item[ItemType] is 0x27 or 0x28;

    /// <summary>
    /// <c>tpov_00ba:5728</c> with <c>:0a6f</c>'s own test: an item of type 0x27 or 0x28 that the reader's +0x5E lets
    /// them read: +0x5E 1 with the item's +0x35 bit 0x20, or +0x5E 2 with bit 0x10.
    /// </summary>
    public static bool Readable(EclCharacter c, byte[] item) =>
        IsScroll(item)
        && ((c[CreatureField.Robe] == 1 && (item[Hidden] & 0x20) != 0) || (c[CreatureField.Robe] == 2 && (item[Hidden] & 0x10) != 0));

    /// <summary>
    /// <c>tpov_00ba:0b21</c>(mode) for the scroll modes: 2 <c>:0981</c>(0) on <paramref name="item"/> (DS:6E36, no
    /// readable test); 3 / 6 <c>:0a6f</c>(0 / 1) on each item of the reader that is <see cref="Readable"/>, in list order.
    /// <c>:0981</c>(p) on one item: it identifies itself (+0x35 AND 0xF8, the hidden bits only) when the reader carries
    /// effect 0x10 or, with an item whose class byte (ITEMS byte 0, DS:5886 + 16·type, <paramref name="itemClass"/>) is
    /// 12, has a cleric level above 0 or a level at the change below the old cleric level
    /// (<see cref="CotabSpellLists.Identifies"/>, signed); still hidden (+0x35 AND 7) it adds nothing; else each byte
    /// +0x3C..+0x3E in order (p = 1: above 0x80; p = 0: not 0) is a row through <c>:045c</c>: the spell is the byte AND
    /// 0x7F, pending above 0x7F, no count and no castable test, a heading before it when its level differs from the
    /// row before's (0 before the first). Each row carries its item (DS:4774).
    /// </summary>
    public static List<CampSpellRow> Scrolls(int mode, EclCharacter c, SpellTable table, byte[]? item,
        Func<byte[], int> itemClass)
    {
        var result = new List<CampSpellRow>();
        int last = 0;
        void Read(byte[] it, bool above)
        {
            if (KrynnRecord.LayoutOf(c) == CreatureLayout.Dkk ? DkkIdentifies(c, itemClass(it)) : CotabSpellLists.Identifies(c, itemClass(it)))
                it[Hidden] &= 0xF8;
            if ((it[Hidden] & 7) != 0)
                return;
            for (int k = 0; k < 3; k++)
            {
                byte b = it[ScrollBytes + k];
                if (above ? b <= 0x80 : b == 0)
                    continue;
                int level = (sbyte)table[b & 0x7F].Level;
                result.Add(new CampSpellRow(b & 0x7F, b > 0x7F, it, level != last ? level : null));
                last = level;
            }
        }
        switch (mode)
        {
            case 2 when item is not null:
                Read(item, false);
                break;
            case 3:
            case 6:
                foreach (var it in c.Items)
                    if (Readable(c, it))
                        Read(it, mode == 6);
                break;
        }
        return result;
    }
}
