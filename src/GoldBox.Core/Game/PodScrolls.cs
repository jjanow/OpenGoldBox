using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's scrolls (docs/re/pod-spells.md section 4): the readable test PoD tpov_00bb:6c36, the
/// scroll lists of PoD tpov_00bb:09de (mode 2 <c>:0858</c>(0, 0) on one item DS:AB3A, modes 3 and 6 <c>:095a</c>(1, 0 / 1)
/// on every item of the list; mode 7, SotSB's bundle, lists nothing: PoD has no bundles) with their row builder
/// PoD tpov_00bb:0335 (with PoD tpov_00bb:0858 on one item and PoD tpov_00bb:095a over the list), and the spend after a scroll is read, PoD tpov_00bb:6c6b. Items are PoD's 63-byte records
/// (PoR's layout; type +0x2E, charges +0x2F, hidden bits +0x35, the spell bytes +0x3C..+0x3E). SotSB's port
/// (<see cref="SotsbScrolls"/>) is the model; PoD drops the bundles and the castable test that ended a record's rows,
/// and skips class-12 items in modes 3 and 6.
/// </summary>
public static partial class PodScrolls
{
    // The readable test PoD tpov_00bb:6c36 and the spend PoD tpov_00bb:6c6b are lane G2's (PodCampOrder.cs).
    public const int Type = 0x2E, Spells = 0x3C, Hidden = 0x35, Left = 0x2F;

    /// <summary>The name-code byte (= <see cref="Left"/>) and the two scroll item types (camp's Scribe, lane G2).</summary>
    public const int NameCode = 0x2F, MageScroll = 0x27, ClericScroll = 0x28;

    /// <summary>PoD tpov_00bb:6c36(item): a non-nil item of type 0x27 or 0x28 is a scroll.</summary>
    public static bool Readable(byte[]? item) => item is not null && item[Type] is 0x27 or 0x28;

    /// <summary>
    /// The rows of PoD tpov_00bb:09de(mode) for the scroll modes on <paramref name="c"/> (DS:9CEE): 2 <c>:0858</c>(0, 0) on
    /// <paramref name="item"/> (DS:AB3A; no readable test); 3 / 6 <c>:095a</c>(1, 0 / 1): each readable item of the list
    /// (0x1A7, link +0x2A) through <c>:0858</c>(1, 0 / 1). <c>:0858</c>(skip, pending) on one item: with skip, an item whose
    /// class byte (the item table DS:94D6 + 16·type, <paramref name="itemClass"/>) is 12 adds nothing; the item
    /// identifies itself (+0x35 AND 0xF8) when the reader carries effect 0x10 or has a cleric level
    /// (<c>tpov_0102:1276</c>(0)) and the item's class is 12; still hidden (+0x35 AND 7) it adds nothing; else the bytes
    /// +0x3C..+0x3E in order (pending: above 0x80; else not 0), each also remembered with its item (DS:844C + 4·k, count
    /// DS:8510). Mode 7 and others: none.
    /// </summary>
    public static List<SotsbScrolls.Row> Rows(int mode, EclCharacter c, byte[]? item, Func<byte, int> itemClass)
    {
        var rows = new List<SotsbScrolls.Row>();
        void Read(byte[] it, bool skip, bool pending)
        {
            if (skip && itemClass(it[Type]) == 12)
                return;
            if (c.HasEffect(0x10) || (FightSpells.PodClassLevel(c, 0) != 0 && itemClass(it[Type]) == 12))
                it[Hidden] &= 0xF8;
            if ((it[Hidden] & 7) != 0)
                return;
            for (int k = 0; k < 3; k++)
            {
                byte b = it[Spells + k];
                if (pending ? b > 0x80 : b != 0)
                    rows.Add(new SotsbScrolls.Row(b, it, 0));
            }
        }
        switch (mode)
        {
            case 2 when item is not null:
                Read(item, false, false);
                break;
            case 3:
            case 6:
                foreach (var it in c.Items.ToList())
                    if (Readable(it))
                        Read(it, true, mode == 6);
                break;
        }
        return rows;
    }

    /// <summary>
    /// <see cref="Rows"/> as the list shows them, through the row builder PoD tpov_00bb:0335: each row the id (byte AND
    /// 0x7F, DS:83BF), pending when the byte is above 0x7F (" *"), in the order read, a level heading before a row whose
    /// level differs from the row before (the first row: from level 0). The heading pass of <c>:09de</c> is skipped for
    /// these modes.
    /// </summary>
    public static List<CampSpellRow> List(int mode, EclCharacter c, SpellTable table, byte[]? item, Func<byte, int> itemClass)
    {
        var result = new List<CampSpellRow>();
        int last = 0;
        foreach (var r in Rows(mode, c, item, itemClass))
        {
            int id = r.Spell & 0x7F, level = table[id].Level;
            result.Add(new CampSpellRow(id, r.Spell >= 0x80, r.Item, level != last ? level : null));
            last = level;
        }
        return result;
    }
}
