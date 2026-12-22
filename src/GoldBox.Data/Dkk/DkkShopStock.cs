using GoldBox.Data.Games;
using GoldBox.Data.Module;

namespace GoldBox.Data.Dkk;

/// <summary>
/// The stock lists ECL 0x3C fills a shop with (<c>tpov_002f:291a</c>; docs/re/dkk-program-tables.md section 3): list 1..8
/// is the DS:[0Fh + list] ids at DS:[17h + i] from i = DS:[7 + list] on, each a template of <c>ITEM0</c>.
/// </summary>
public static class DkkShopStock
{
    public const int Lists = 8, First = 0x07, Count = 0x0F, Ids = 0x17;

    /// <summary>The end of the lists' bytes (list 8's last id), where <c>rules/recalc.json</c>'s first window stops.</summary>
    public const int End = 0x5D;

    /// <summary>The ids of <paramref name="list"/> in table order from the program's segment; a number outside 1..8 is list 1,
    /// as the program has it.</summary>
    public static byte[] Of(ReadOnlySpan<byte> ds, int list)
    {
        if (list is < 1 or > Lists)
            list = 1;
        return ds.Slice(Ids + ds[First + list], ds[Count + list]).ToArray();
    }

    /// <summary>The same from a game folder's program or an imported module; empty when neither has the tables.</summary>
    public static byte[] Of(IGameContent content, int list) => DkkRecalcRules.SegmentOf(content) is { } ds ? Of(ds, list) : [];
}
