using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// The Dark Queen of Krynn's hit point bounds (docs/re/dqk-party.md section 3), in place of Pools' where the record is hers.
// Confirmed under emulation: tools/scripts/dqk_party_oracle.py, DqkPartyRulesTests.
public sealed partial class PodModify
{
    /// <summary>True: 0x600FB counts a fighter's level at 8, as the program; false: at his die, 10 (original-bugs.md).</summary>
    public bool FaithfulFighterHp { get; init; }

    /// <summary>True: 0x3DF5E adds nothing for a knight of level 10 and more, as the program; false: <see cref="KnightLeast"/> (original-bugs.md).</summary>
    public bool FaithfulKnightHp { get; init; }

    /// <summary>
    /// The least hit points of a knight <paramref name="over"/> levels from the cap on. The program's jump table (0x3E00B) sends the knight past every sum. Its other
    /// numbers make his: a class' least is one a die below the cap (cleric, fighter and paladin 9, thief 10, ranger 11) and the points a level gives from there
    /// (0x604A8). The knight has a die more than levels, as the ranger (0x3DFB2), so 10 at level 9 (the ranger 11 at 10), and gains 2 a level; 0x600FB counts him so too
    /// (100 = 10 dice of 10, + 2 a level).
    /// </summary>
    private static int KnightLeast(int over) => 10 + 2 * over;

    /// <summary>
    /// 0x600FB, the most hit points: per class with C = <see cref="ConAdjust"/> and L = its level, below the cap DS:640A L (die + C), the cleric of a low deity
    /// and the knight one level more, the ranger one point more; from the cap on, with n levels over, the numbers of the nine or ten dice + n x 1, 2 or 3.
    /// The sum divided by the classes. Classes a human has not taken up again don't count; a former class counts by its present level, as the program does.
    /// </summary>
    private byte DqkMaxHp(PodRecordView r)
    {
        var d = r.Bytes;
        int sum = 0, count = 0;
        byte change = d[DqkRecord.LevelAtChange];
        for (int k = 0; k < 7; k++)
        {
            byte level = d[DqkRecord.Levels + k], old = d[DqkRecord.OldLevels + k];
            if (!(level != 0 && change < level) && old == 0)
                continue;
            int con = ConAdjust(r, k), cap = D(T.NameLevels + k);
            if (old == 0)
                count++;
            if ((old == 0 ? level : old) < cap)
                sum += k switch
                {
                    0 => (level + (DqkRecord.HighDeity(d) ? 0 : 1)) * (8 + con),
                    1 => (level + 1) * (10 + con),
                    2 => level * ((FaithfulFighterHp ? 8 : 10) + con),
                    3 => level * (10 + con),
                    4 => level * (8 + con) + 1,
                    5 => level * (4 + con),
                    _ => level * (6 + con),
                };
            else
            {
                int n = (byte)(level - cap + 1);
                sum += k switch
                {
                    0 => 72 + 9 * con + 2 * n,
                    1 => 100 + 10 * con + 2 * n,
                    2 or 3 => 90 + 9 * con + 3 * n,
                    4 => 88 + 11 * con + 2 * n,
                    5 => 44 + 11 * con + n,
                    _ => 60 + 10 * con + 2 * n,
                };
            }
        }
        return count == 0 ? change == 0 ? (byte)0 : (byte)sum : (byte)((short)sum / count);
    }
}
