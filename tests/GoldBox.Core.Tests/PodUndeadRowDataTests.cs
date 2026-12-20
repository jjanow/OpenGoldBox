using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's shipped data against two settled readings (s214): byte 0x13A of MON1CHA's records is the undead type row of
/// the turning table (<see cref="PodTurnUndead"/>; readers <c>tpov_0040:0474</c>, <c>tpov_00a1:11e0</c> /
/// <c>:13a2</c>, <c>tpov_00e2:0d4b</c>), and every COMSPR pose the flight picture composes (<c>root:3d50</c> /
/// <c>:3ba2</c>, slots 0x0D + i filled at <c>tpov_0065:1c64</c>) is 24 rows × 3 groups, one item, the size of
/// DS:AEE0's items, so the compose never reads past a pose.
/// </summary>
public sealed class PodUndeadRowDataTests
{
    private static readonly Dictionary<int, int> UndeadRows = new()
    {
        [58] = 1, [86] = 2, [61] = 4, [55] = 5, [56] = 5, [57] = 6, [54] = 7, [53] = 9, [107] = 9, [62] = 10,
        [63] = 11, [64] = 11, [65] = 11, [66] = 12, [95] = 13,
    };

    [PodFact]
    public void Mon1cha_byte_0x13A_is_set_only_on_the_undead_rows()
    {
        var dax = new PodGameDirectory(PodData.Dir!).Dax("MON1CHA.DAX")!;
        int count = 0;
        foreach (var e in dax.Entries)
        {
            int row = (sbyte)dax.Decode(e)[PodRecord.Undead];
            Assert.Equal(UndeadRows.TryGetValue(e.Id, out var r) ? r : 0, row);
            Assert.InRange(row, 0, PodTurnUndead.RowLimit);
            count++;
        }
        Assert.Equal(122, count);
        Assert.Equal(PodTurnUndead.RowByte, PodRecord.Undead);
    }

    [PodFact]
    public void Every_comspr_pose_is_one_24_by_24_item()
    {
        var dax = new PodGameDirectory(PodData.Dir!).Dax("COMSPR.DAX")!;
        for (int i = 0; i <= 0x15; i++)
            foreach (int id in new[] { i, i + 0x80 })
            {
                var b = dax.Block(id);
                Assert.NotNull(b);
                // VGA still header: rows, width / 8, x, y, item count.
                Assert.Equal((24, 3, 1), ((int)b[0], (int)b[1], b[6] | b[7] << 8));
            }
        Assert.Equal(44, dax.Entries.Count);
    }
}
