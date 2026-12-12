using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Secret of the Silver Blades v1.30's scrolls (docs/re/sotsb-spells.md section 4): the readable test <c>tpov_0113:6440</c>,
/// the scroll lists of <c>tpov_0113:0b3e</c> (mode 2 <c>:08dd</c> on one item DS:8A8A, mode 7 <c>:09f5</c> on the
/// pieces of a bundle, modes 3 and 6 <c>:0a62</c>(0 / 1) on every item) with their row builder <c>:03ff</c>, and the
/// spend after a scroll is read, <c>tpov_0113:647f</c>. Items are the engine's byte arrays: a bundle (type 0x49) carries
/// its pieces appended, 0x43 bytes each, in the order the program chains them at +0x3F (<see cref="SotsbItems"/>,
/// the save's <c>.STF</c> reader).
/// </summary>
public static class SotsbScrolls
{
    public const int Rec = SotsbItems.RecordSize, Type = 0x2E, Spells = 0x3C, Hidden = 0x35, Left = 0x2F, Count = 0x39;

    /// <summary><c>tpov_0113:6440</c>(item): an item of type 0x27, 0x28 or 0x49 (the bundle) is a scroll.</summary>
    public static bool Readable(byte[]? item) => item is not null && item[Type] is 0x27 or 0x28 or SotsbItems.BundleType;

    /// <summary>The pieces a bundle carries (its +0x3F chain): the whole records appended after its own.</summary>
    public static int Pieces(byte[] item) => Math.Max(0, item.Length / Rec - 1);

    /// <summary>A blank record of type <paramref name="type"/>, for lookups that go by the type byte alone (the item
    /// table's class byte DS:7524 + 16·type).</summary>
    public static byte[] OfType(byte type)
    {
        var b = new byte[Rec];
        b[Type] = type;
        return b;
    }

    /// <summary>One row of a scroll list: the spell byte (bit 7 pending), the item the list was asked for (or the
    /// character's item) and the piece the byte is on (0 the item itself, k the k-th piece of a bundle).</summary>
    public readonly record struct Row(byte Spell, byte[] Item, int Piece);

    /// <summary>
    /// The rows of <c>tpov_0113:0b3e</c>(mode) for the scroll modes on <paramref name="c"/> (DS:7D38): 2 <c>:08dd</c>(0)
    /// on <paramref name="item"/> (DS:8A8A; no readable test); 7 <c>:09f5</c>(0), <c>:08dd</c> on each piece of
    /// <paramref name="item"/> (not the item itself); 3 / 6 <c>:0a62</c>(0 / 1): each readable item in the list, a
    /// bundle's pieces in its place (the bundle itself not read), else the item. <c>:08dd</c>(p) on one record: the
    /// record identifies itself (+0x35 AND 0xF8) when the reader carries effect 0x10 or, with an item whose class byte
    /// (the item table DS:7524 + 16·type, <paramref name="itemClass"/>) is 12, has a cleric level or an old cleric level
    /// above its level at the change (<see cref="CotabSpellLists.Identifies"/>); still hidden (+0x35 AND 7) it adds
    /// nothing; else the bytes +0x3C..+0x3E in order (p = 1: above 0x80; p = 0: not 0), and the first whose spell the
    /// reader cannot cast from a scroll (<paramref name="canCast"/>, <c>tpov_0113:0000</c>(c, byte, 1)) ends that
    /// record's rows. Another mode: none.
    /// </summary>
    public static List<Row> Rows(int mode, EclCharacter c, byte[]? item, Func<byte, bool> canCast, Func<byte, int> itemClass)
    {
        var rows = new List<Row>();
        void Read(byte[] top, int piece, int param)
        {
            int at = piece * Rec;
            if (CotabSpellLists.Identifies(c, itemClass(top[at + Type])))
                top[at + Hidden] &= 0xF8;
            if ((top[at + Hidden] & 7) != 0)
                return;
            for (int k = 0; k < 3; k++)
            {
                byte b = top[at + Spells + k];
                if (param != 0 ? b <= 0x80 : b == 0)
                    continue;
                if (!canCast(b))
                    return;
                rows.Add(new Row(b, top, piece));
            }
        }
        void Chain(byte[] top, int param)
        {
            for (int p = 1; p <= Pieces(top); p++)
                Read(top, p, param);
        }
        switch (mode)
        {
            case 2 when item is not null:
                Read(item, 0, 0);
                break;
            case 7 when item is not null:
                Chain(item, 0);
                break;
            case 3:
            case 6:
                foreach (var it in c.Items.ToList())
                {
                    if (!Readable(it))
                        continue;
                    if (it[Type] == SotsbItems.BundleType)
                        Chain(it, mode == 6 ? 1 : 0);
                    else
                        Read(it, 0, mode == 6 ? 1 : 0);
                }
                break;
        }
        return rows;
    }

    /// <summary>
    /// <see cref="Rows"/> as the list shows them, through the row builder <c>:03ff</c>: each row the id (byte AND 0x7F),
    /// pending when the byte is 0x80 or above (" *"), in the order read (no merging, no sorting), a level heading
    /// before a row whose level differs from the row before (the first row: from level 0). The modes' own heading pass
    /// in <c>:0b3e</c> is skipped for them.
    /// </summary>
    public static List<CampSpellRow> List(int mode, EclCharacter c, SpellTable table, byte[]? item, Func<byte, bool> canCast,
        Func<byte, int> itemClass)
    {
        var result = new List<CampSpellRow>();
        int last = 0;
        foreach (var r in Rows(mode, c, item, canCast, itemClass))
        {
            int id = r.Spell & 0x7F, level = (sbyte)table[id].Level;
            result.Add(new CampSpellRow(id, r.Spell >= 0x80, r.Item, level != last ? level : null));
            last = level;
        }
        return result;
    }

    /// <summary>
    /// <c>tpov_0113:647f</c>(c, item, spell), the spend after a scroll is read. A bundle (type 0x49): its pieces in order
    /// until one holds the spell (bytes +0x3C..+0x3E AND 0x7F; the last such byte of that piece) — that byte := 0, the
    /// piece's +0x2F drops by one and below 100 the piece leaves the chain and the bundle's count +0x39 drops by one; at
    /// a count of 1 the bundle becomes a copy of its first piece (+0x3F cleared, the list link kept; pieces past the
    /// first, if the count was out of step with the chain, are dropped with it). A count of 1 with no piece left would
    /// copy from a nil pointer (rule (b) degenerate): the bundle is left as it is. Another item: the last byte holding the spell := 0,
    /// +0x2F drops by one and below 100 the item leaves the list (<c>tpov_0151:151b</c>).
    /// </summary>
    public static void Spend(EclCharacter c, byte[] item, int spell)
    {
        if (item[Type] != SotsbItems.BundleType)
        {
            int found = Find(item, 0, spell);
            if (found < 0)
                return;
            item[Spells + found] = 0;
            if (--item[Left] < 100)
                c.Items.Remove(item);
            return;
        }
        int n = Pieces(item);
        for (int p = 1; p <= n; p++)
        {
            int k = Find(item, p, spell);
            if (k < 0)
                continue;
            int at = p * Rec;
            item[at + Spells + k] = 0;
            if (--item[at + Left] >= 100)
                return;
            var pieces = Enumerable.Range(1, n).Where(i => i != p).Select(i => item.AsSpan(i * Rec, Rec).ToArray()).ToList();
            byte[] top = item.AsSpan(0, Rec).ToArray();
            top[Count]--;
            byte[] next;
            if (top[Count] == 1 && pieces.Count > 0)
            {
                next = pieces[0];
                next.AsSpan(0x3F, 4).Clear();
            }
            else // a count of 1 with no piece left: the program's copy from nil (rule (b) degenerate), the bundle kept as it is
                next = [.. top, .. pieces.SelectMany(x => x)];
            int i2 = c.Items.IndexOf(item);
            if (i2 >= 0)
                c.Items[i2] = next;
            return;
        }
    }

    private static int Find(byte[] item, int piece, int spell)
    {
        int found = -1;
        for (int k = 0; k < 3; k++)
            if ((item[piece * Rec + Spells + k] & 0x7F) == spell)
                found = k;
        return found;
    }
}
