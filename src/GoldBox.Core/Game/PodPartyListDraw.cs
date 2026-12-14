using System.Globalization;
using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// PoD's party list <c>tpov_00ec:07c0</c>(current) as drawing steps (<see cref="PodCharacterPage.Draw"/>), read s185
/// (lane E) from the program's bytes and checked against DOSBox-X's loot-menu frame (save <c>sasha</c>):
/// <list type="bullet">
/// <item>nothing in game mode 3 with the area byte +0x23 = 1, or while DS:880F is set (the caller passes
/// <paramref name="drawn"/> false);</item>
/// <item>the column 1 in game mode 0, else 0x11; the window DS:AB08..AB0B = (column, 0x26, 4, 3), its last row
/// DS:AB0B counted up per member (not kept here);</item>
/// <item>row 2: CS:07B4 at the column and CS:07B9 at 0x21, both <c>root:4b44</c> in 15 on 0;</item>
/// <item>from row 4, each member (DS:9CF2's chain): the row cleared from the column to 0x26 (<c>root:1637</c>); the
/// current member's name in 15 (<c>root:4b44</c>), the others' by <c>tpov_00ec:1c22</c>(c, column, row, 0)
/// (<see cref="PodCharacterPage.Name"/>); AC <c>tpov_00ec:0b21</c>(c, 0x20 + k, row), k = 1 for +0x1F2 in 0..0x32,
/// 2 for 0x33..0x3C, 1 for 0x3D..0x45, else 0 (|0x1F2 − 60| with "-" CS:0B1F first above 60, in 10); hit points
/// <c>tpov_00ec:0baa</c>(c, 0x24 + k, row, 0, 0), k = 2 for +0x1FC in 0..9, 1 for 10..99, else 0 (14 below the
/// maximum +0xB2, else 10; no "/max");</item>
/// <item>then the row after the last cleared the same way.</item>
/// </list>
/// Routines (each PoD): PoD <c>tpov_00ec:07c0</c> the list; PoD <c>tpov_00ec:0b21</c> the AC; PoD <c>tpov_00ec:0baa</c>
/// the hit points.
/// </summary>
public static class PodPartyListDraw
{
    /// <summary>The header words CS:07B4 and CS:07B9 of <c>tpov_00ec</c> (v1.10).</summary>
    public const string NameWord = "Name", AcHpWords = "AC  HP";

    public static List<PodCharacterPage.Draw> Draws(IReadOnlyList<EclCharacter> members, EclCharacter? current, byte mode,
        string nameWord = NameWord, string acHpWords = AcHpWords)
    {
        var d = new List<PodCharacterPage.Draw>();
        int col = mode == 0 ? 1 : 0x11;
        int row = 2;
        d.Add(new(col, row, 15, nameWord));
        d.Add(new(0x21, row, 15, acHpWords));
        row += 2;
        foreach (var c in members)
        {
            var r = c.Record;
            d.Add(new(col, row, 0, null, 0x26, row));
            if (ReferenceEquals(c, current))
                d.Add(new(col, row, 15, System.Text.Encoding.Latin1.GetString(r, 1, r[0])));
            else
                PodCharacterPage.Name(d, c, col, row, false, mode, "");
            byte ac = r[0x1F2];
            int k = ac <= 0x32 ? 1 : ac <= 0x3C ? 2 : ac <= 0x45 ? 1 : 0;
            d.Add(new(0x20 + k, row, 10, Ac(ac)));
            byte hp = r[0x1FC];
            k = hp <= 9 ? 2 : hp <= 99 ? 1 : 0;
            d.Add(new(0x24 + k, row, hp < r[0xB2] ? 14 : 10, hp.ToString(CultureInfo.InvariantCulture)));
            row++;
        }
        d.Add(new(col, row, 0, null, 0x26, row));
        return d;
    }

    /// <summary>PoD <c>tpov_00ec:0b21</c>'s text: |+0x1F2 − 60|, "-" (CS:0B1F) first above 60.</summary>
    public static string Ac(byte ac) => (ac > 60 ? "-" : "") + Math.Abs(ac - 60).ToString(CultureInfo.InvariantCulture);
}
