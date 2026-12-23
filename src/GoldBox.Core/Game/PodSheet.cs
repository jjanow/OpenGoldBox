using GoldBox.Core.Ecl;
using GoldBox.Core.Shell;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness's rule for the engine's character page (<see cref="ShellSheet"/>; backlog step 18b merge step 9): what
/// PoD <c>tpov_00aa:0041</c> reads of the record (docs/re/pod-town.md section 19; the program's own page, a port checked
/// under emulation by <c>pod_page_oracle.py</c>, retired with the merge): the name's colour (<c>tpov_00ec:1c22</c>), status
/// 0x1ED, gender 0x166, age word 0xB0, alignment 0x167, race 0xAD, the class 0xAE with a human's former class
/// (0x158..0x15E below the current level), the levels (0x151.. plus 0x158..; a dual class: the first current level and
/// the former one), experience 0x172, the abilities 0x10 + 2a (permanent) / 0x11 + 2a (current, exceptional 0x1C / 0x1D),
/// the coins 0x14B.. (platinum, gems, jewelry), and after the stat pass (<c>:0791</c>) HP 0x1FC / 0xB2, AC 60 − 0x1F2,
/// encumbrance 0x1E1, THAC0 60 − 0x1F1, movement 0x1FD (raw, <c>tpov_00ec:12e6</c> again), damage 0x1F6 d 0x1F8 + 0x1FA,
/// the readied weapon (slot 0) and armour (slot 2).
/// </summary>
public static class PodSheet
{
    /// <summary>DS: the status names (× 13), the genders (× 7), the alignments (× 17), the races (× 9), the class names
    /// (× 27), the coin names (× 11).</summary>
    public const int StatusNames = 0x1144, GenderNames = 0x1115, AlignmentNames = 0x107C, RaceNames = 0x103D,
        ClassNames = 0x0E57, CoinNames = 0x1123;

    /// <summary>PoD <c>tpov_00ec:1c22</c>'s name colour: 12 out of play (0x1EE = 0), 14 hostile in a fight (0x1EF = 1, mode
    /// 5), 13 when 0x1EC ≠ 0, else 11.</summary>
    public static byte NameColour(EclCharacter c, byte mode)
    {
        PodRecordView r = c.Record;
        return r[0x1EE] == 0 ? (byte)12 : r[0x1EF] == 1 && mode == 5 ? (byte)14 : r[0x1EC] != 0 ? (byte)13 : (byte)11;
    }

    /// <summary>
    /// The page of <paramref name="c"/>: <paramref name="ds"/> reads the data segment's Pascal strings (the names),
    /// <paramref name="stat"/> is the stat pass <c>tpov_00ec:0ebf</c> answering the equipment slots, <paramref name="movement"/>
    /// <c>tpov_00ec:12e6</c>, <paramref name="itemName"/> the item names; <paramref name="mode"/> DS:880C.
    /// </summary>
    public static ShellSheet Of(EclCharacter c, Func<int, string> ds, byte mode, Func<EclCharacter, byte[]?[]> stat,
        Action<EclCharacter> movement, Func<byte[], string> itemName)
    {
        PodRecordView r = c.Record;
        bool dual = false;
        string cls = ds(ClassNames + (sbyte)r[0xAE] * 27);
        if (r.IsHuman)
            for (int k = 0; k <= 6; k++)
            {
                if (r[0x158 + k] == 0)
                    continue;
                dual = true;
                if (r[0x158 + k] < PodClassChange.CurrentLevel(r))
                {
                    cls = cls + "/" + ds(ClassNames + k * 27);
                    break;
                }
            }
        var levels = new List<string>();
        if (dual)
        {
            for (int k = 0; k <= 6; k++)
                if (r[0x151 + k] > 0)
                {
                    levels.Add(r[0x151 + k].ToString(System.Globalization.CultureInfo.InvariantCulture));
                    break;
                }
            for (int k = 0; k <= 6; k++)
                if (r[0x158 + k] < PodClassChange.CurrentLevel(r) && r[0x158 + k] > 0)
                {
                    levels.Add(r[0x158 + k].ToString(System.Globalization.CultureInfo.InvariantCulture));
                    break;
                }
        }
        else
            for (int k = 0; k <= 6; k++)
                if (r[0x151 + k] != 0)
                    levels.Add((r[0x158 + k] + r[0x151 + k]).ToString(System.Globalization.CultureInfo.InvariantCulture));

        var abilities = new List<ShellAbility>();
        for (int a = 0; a <= 5; a++)
        {
            byte cur = r[0x11 + 2 * a];
            abilities.Add(new(cur, a == 0 && cur == 18 ? r[0x1C] : 0,
                cur != r[0x10 + 2 * a] || (a == 0 && r[0x1D] != r[0x1C])));
        }
        var money = new List<(string, long)>();
        for (int k = 0; k <= 2; k++)
            if (c.Pools.Word(0x14B + 2 * k) is var n and > 0)
                money.Add((ds(CoinNames + 11 * k), n));

        var eq = stat(c);
        movement(c);
        return new ShellSheet
        {
            Name = c.Name,
            NameColour = NameColour(c, mode),
            Gender = ds(GenderNames + (sbyte)r[0x166] * 7),
            Age = c.Pools.Word(0xB0),
            Alignment = ds(AlignmentNames + (sbyte)r[0x167] * 17),
            Race = ds(RaceNames + (sbyte)r[0xAD] * 9),
            Class = cls,
            Levels = string.Join("/", levels),
            Experience = unchecked((int)(c.Pools.Word(0x172) | (uint)c.Pools.Word(0x174) << 16)),
            Abilities = abilities,
            Money = money,
            Hp = c.Hp,
            HpMax = c.HpMax,
            ArmourClass = 60 - r[0x1F2],
            Encumbrance = c.Pools.Word(0x1E1),
            Thac0 = 60 - r[0x1F1],
            Movement = r[0x1FD],
            Damage = ShellSheetPage.DamageText(r[0x1F6], r[0x1F8], (sbyte)r[0x1FA]),
            Weapon = eq.Length > 0 && eq[0] is { } w ? itemName(w) : null,
            Armour = eq.Length > 2 && eq[2] is { } ar ? itemName(ar) : null,
            Status = ds(StatusNames + (sbyte)r[0x1ED] * 13),
        };
    }
}
