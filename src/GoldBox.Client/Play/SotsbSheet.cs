using System.Globalization;
using GoldBox.Core.Ecl;

namespace GoldBox.Client.Play;

/// <summary>
/// Secret of the Silver Blades' character page <c>tpov_0100:0041</c> (View from the start menu, the camp, the loot, the
/// shop and the vault; docs/re/sotsb-town.md §10), drawn inside its frame <c>root:1e40</c>
/// (<see cref="GoldBox.Client.Screens.SotsbFrame.CharacterPage"/>). What it writes where, in the program's order, on
/// SotSB's record (offsets into <see cref="EclCharacter.Record"/>):
/// <list type="bullet">
/// <item>row 1: the name at column 1 (<c>tpov_0151:185c</c>: 0x1A7 = 0 light red, 0x1A8 = 1 in game mode 5 yellow, else
/// cyan); "Status:" at column 20 (white), the status name DS:0EAD + 13 · 0x1A6 at column 27 (green);</item>
/// <item>row 3: the gender DS:0E52 + 7 · 0x11F at column 1, the age word 0x6E and " years" at column 8; "Hit Points "
/// at column 20, the hit points 0x1B5 at column 31 (yellow below the maximum 0x70, else green) and "/" + 0x70 after
/// them (green; <c>tpov_0151:0ba6</c>), all white labels;</item>
/// <item>row 4: the alignment DS:0DB9 + 17 · 0x120 at column 1, the race DS:0D71 + 9 · 0x6B at column 20; row 5: the
/// class DS:0B8B + 27 · 0x6C at column 1, for a human (race 6) with a former class (a level 0x118 + k above 0 and
/// below the current level <c>tpov_0164:0cf9</c>) "/" and that class too;</item>
/// <item>row 6: "Experience:" at column 24; row 7: "Level" at column 1, the levels at column 7 (the class levels
/// 0x111 + k above 0, each plus 0x118 + k (its low byte), joined by "/"; the human with a former class: the current level, "/", the former), the experience
/// dword 0x12C with commas every three digits (<c>tpov_0151:0f32</c>), green, centred in columns 20–39;</item>
/// <item>rows 9–14: the ability labels at column 1 (green), the value 0x11 + 2k at column 5 (6 below 10; colour 13
/// under Modify's cursor, <c>tpov_0100:0ae2</c>), Strength 18 with 0x1C ≠ 0: "(" nn ")" at column 7 ("0" before a
/// value below 10, "00" for 100), "*" at column 12 while 0x11 + 2k ≠ 0x10 + 2k (Strength: or 0x1D ≠ 0x1C);</item>
/// <item>rows 9..: the money (<c>tpov_0100:063a</c>): kinds 0..6 with a word 0x103 + 2k above 0, the coin name
/// DS:0E60 + 11k at column 20 and the amount ending at column 37, green;</item>
/// <item>rows 17–19 (<c>tpov_0100:078e</c>, after the stat recalculation): "Armor Class" (1, 17) and |0x1AB − 60| with
/// "-" before it above 60 at column 15/16/17 by 0x1AB's band (<c>tpov_0151:0b1c</c>); "Encumbrance" (20, 17) and the
/// word 0x19B right-aligned in 5 at column 33; "THAC0" (1, 18) and 60 − 0x1AA in 2 at column 16; "Movement" (20, 18)
/// and 0x1B6 in 3 at column 35; "Damage" (1, 19) and 0x1AF "d" 0x1B1 with 0x1B3 as "+n" / "-n" in 7 at column 11;
/// labels white, values green;</item>
/// <item>rows 21, 22: the readied weapon (pointer 0x165) and body armour (0x16D) by the item-name routine
/// <c>tpov_0151:0438</c>(draw, no Yes/No column) at column 1, green.</item>
/// </list>
/// </summary>
public static class SotsbSheet
{
    public const byte White = 15, Green = 10, Yellow = 14, Cursor = 13;

    private static string N(long v) => v.ToString(CultureInfo.InvariantCulture);

    /// <summary><c>tpov_0100:0709</c>: spaces before <paramref name="s"/> up to <paramref name="width"/>.</summary>
    private static string Pad(string s, int width) => s.Length >= width ? s : new string(' ', width - s.Length) + s;

    /// <summary>
    /// <c>tpov_0151:0f32</c>: the number's digits with "," (CS:0F30) every three from the right. <b>Original bug,
    /// fixed:</b> the program reads the dword as a signed longint and builds at most three groups, so from
    /// 1,000,000,000 on it drops the leading digits (2,041,747,655 shows ",041,747,655") and above 0x7FFFFFFF it shows
    /// a negative number's last nine characters; here every digit of the unsigned dword is grouped
    /// (docs/re/original-bugs.md). Below 1,000,000,000 both agree (the oracle's cases).
    /// </summary>
    public static string Grouped(uint v)
    {
        string s = N(v);
        for (int i = s.Length - 3; i > 0; i -= 3)
            s = s[..i] + "," + s[i..];
        return s;
    }

    /// <summary>
    /// The page's texts (column, row, text, colour). <paramref name="equipment"/>: the equipment pointers 0x165 + 4k as
    /// the stat recalculation left them; <paramref name="field"/>: Modify's cursor on an ability (0–5), the hit points
    /// (<see cref="HpField"/>: the current value in colour 13), the name (<see cref="NameField"/>), or null.
    /// </summary>
    public const int HpField = 6, NameField = 7;

    public static List<(int Col, int Row, string Text, byte Colour)> Build(ClientResources r, EclCharacter c,
        byte gameMode, byte[]?[] equipment, Func<byte[], string> itemName, int? field = null, bool nameRedrawn = false)
    {
        var t = r.Texts;
        var rec = c.Record;
        var l = new List<(int, int, string, byte)>();
        void Put(int col, int row, string text, byte colour) => l.Add((col, row, AmigaView.Case(text), colour));
        string Or(string? s) => (s ?? "?").ToUpperInvariant();

        byte nameColour = rec[0x1A7] == 0 ? (byte)12 : rec[0x1A8] == 1 && gameMode == 5 ? Yellow : (byte)11;
        // Modify's name field draws the name in 13 lit and 10 unlit (DOSBox-X): once visited it stays green until the page is drawn again
        Put(1, 1, c.Name, field == NameField ? Cursor : nameRedrawn ? Green : nameColour);
        Put(20, 1, t[Msg.SotsbSheetStatus], White);
        Put(27, 1, Or(r.StatusName(rec[0x1A6])), Green);
        Put(1, 3, Or(r.Gender(rec[0x11F])), White);
        Put(8, 3, N(c.Word(0x6E)) + t[Msg.SotsbSheetYears], White);
        Put(1, 4, Or(r.Alignment(rec[0x120])), White);
        Put(20, 4, Or(r.Race(rec[0x6B])), White);

        // Row 5: the class; a human's former class after "/" (tpov_0164:0cf9: the first class level above 0).
        bool human = rec[0x6B] == 6;
        int current = 0;
        if (human)
            for (int k = 0; k < 7; k++)
                if (rec[0x111 + k] != 0 || k == 6)
                {
                    current = rec[0x111 + k];
                    break;
                }
        string cls = Or(r.ClassName(rec[0x6C]));
        bool dual = false;
        if (human)
            for (int k = 0; k <= 6; k++)
                if ((sbyte)rec[0x118 + k] > 0)
                {
                    dual = true;
                    if ((sbyte)rec[0x118 + k] < (sbyte)current)
                    {
                        cls = cls + "/" + Or(r.ClassName(k)); // CS:000F
                        break;
                    }
                }
        Put(1, 5, cls, White);
        Put(1, 7, t[Msg.SotsbSheetLevel], White);
        string levels = "";
        if (!dual)
        {
            // tpov_0100:03b5: each class level above 0 plus the former level 0x118 + k (signed, the sum's low byte).
            for (int k = 0; k <= 6; k++)
                if ((sbyte)rec[0x111 + k] > 0)
                    levels = (levels.Length > 0 ? levels + "/" : "") + N((byte)(rec[0x111 + k] + rec[0x118 + k]));
        }
        else
        {
            for (int k = 0; k <= 6; k++)
                if ((sbyte)rec[0x111 + k] > 0)
                {
                    levels += N(rec[0x111 + k]);
                    break;
                }
            for (int k = 0; k <= 6; k++)
                if ((sbyte)rec[0x118 + k] < (sbyte)current && (sbyte)rec[0x118 + k] > 0)
                {
                    levels += "/" + N(rec[0x118 + k]);
                    break;
                }
        }
        Put(7, 7, levels, White);
        Put(24, 6, t[Msg.SotsbSheetExperience], White);
        string xp = Grouped((uint)(c.Word(0x12C) | c.Word(0x12E) << 16));
        Put((20 - xp.Length) / 2 + 20, 7, xp, Green);

        // Rows 9–14: the abilities (labels by tpov_0100:0041, values by tpov_0100:0ae2).
        Msg[] labels = [Msg.SotsbSheetStr, Msg.SotsbSheetInt, Msg.SotsbSheetWis, Msg.SotsbSheetDex, Msg.SotsbSheetCon,
            Msg.SotsbSheetCha];
        for (int k = 0; k < 6; k++)
        {
            Put(1, 9 + k, t[labels[k]], Green);
            byte colour = field == k ? Cursor : Green;
            byte v = rec[0x11 + 2 * k];
            Put(v < 10 ? 6 : 5, 9 + k, N(v), colour);
            if (k == 0 && v == 18 && rec[0x1C] != 0)
            {
                byte e = rec[0x1C];
                string ex = e == 100 ? "00" : e < 10 ? "0" + N(e) : N(e); // CS:0AD9, CS:0AD7
                Put(7, 9, "(" + ex + ")", colour);
            }
            if (rec[0x11 + 2 * k] != rec[0x10 + 2 * k] || (k == 0 && rec[0x1D] != rec[0x1C]))
                Put(12, 9 + k, "*", colour); // CS:0AE0
        }

        // Money: tpov_0100:063a.
        int row = 9;
        for (int k = 0; k <= 6; k++)
        {
            ushort amount = c.Word(0x103 + 2 * k);
            if (amount == 0)
                continue;
            Put(20, row, Or(r.SheetCoin(k)), Green);
            string a = N(amount);
            Put(38 - a.Length, row, a, Green);
            row++;
        }

        // tpov_0100:078e.
        Put(20, 3, t[Msg.SotsbSheetHitPoints], White);
        Put(31, 3, N(rec[0x1B5]), field == HpField ? Cursor : rec[0x1B5] < rec[0x70] ? Yellow : Green);
        Put(31 + N(rec[0x1B5]).Length, 3, "/" + N(rec[0x70]), Green); // CS:0BA4 of tpov_0151
        Put(1, 17, t[Msg.SotsbSheetArmorClass], White);
        byte ac = rec[0x1AB];
        int acCol = ac is >= 1 and <= 0x32 ? 16 : ac is >= 0x33 and <= 0x3C ? 17 : ac is >= 0x3D and <= 0x45 ? 16 : 15;
        Put(acCol, 17, (ac > 0x3C ? "-" : "") + N(Math.Abs(ac - 0x3C)), Green); // CS:0B1A
        Put(20, 17, t[Msg.SotsbSheetEncumbrance], White);
        Put(33, 17, Pad(N(c.Word(0x19B)), 5), Green);
        Put(1, 18, t[Msg.SotsbSheetThac0], White);
        Put(16, 18, Pad(N(0x3C - rec[0x1AA]), 2), Green);
        Put(20, 18, t[Msg.SotsbSheetMovement], White);
        Put(35, 18, Pad(N(rec[0x1B6]), 3), Green);
        string dmg = N(rec[0x1AF]) + "d" + N(rec[0x1B1]); // CS:0781
        sbyte bonus = (sbyte)rec[0x1B3];
        if (bonus > 0)
            dmg += "+" + N(bonus); // CS:0783
        else if (bonus < 0)
            dmg += "-" + N(-bonus); // CS:0785
        Put(1, 19, t[Msg.SotsbSheetDamage], White);
        Put(11, 19, Pad(dmg, 7), Green);

        if (equipment.Length > 0 && equipment[0] is { } weapon)
            Put(1, 21, itemName(weapon), Green);
        if (equipment.Length > 2 && equipment[2] is { } armour)
            Put(1, 22, itemName(armour), Green);
        return l;
    }
}
