using System.Globalization;
using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's character page PoD <c>tpov_00aa:0041</c> (the View page and Create's page; docs/re/pod-town.md
/// section 19) as a draw list, with its parts PoD <c>tpov_00aa:0ae5</c> (an ability), <c>:063d</c> (money), <c>:070c</c>
/// (left padding), <c>:0791</c> (hit points, AC, encumbrance, THAC0, movement, damage) and the drawing helpers PoD
/// <c>tpov_00ec:1c22</c> (the name), <c>:0baa</c> (hit points), <c>:0b21</c> (AC). Confirmed under emulation
/// (<c>tools/scripts/pod_page_oracle.py</c>, PodCharacterPageProgramTests) and against DOSBox-X text cells
/// (PodTownScreenTests: <c>town/shop_view</c>).
/// </summary>
public static class PodCharacterPage
{
    /// <summary>One drawing step: a text at (column, row) in a colour, or a cleared rectangle (Text null, the
    /// rectangle's corners in Col / Row / Col2 / Row2), or the whole-screen clear root 0142:01C7 (Clear), or PoD
    /// <c>root:14f4</c> (Frame: CLEARBOX (0, 0)..(38, 22) by <c>root:1637</c>, then the outer frame <c>root:14e6</c>).</summary>
    public readonly record struct Draw(int Col, int Row, int Colour, string? Text, int Col2 = 0, int Row2 = 0, bool Clear = false,
        bool Frame = false)
    {
        /// <summary>PoD <c>root:14f4</c>: the screen above row 23 cleared and the outer frame drawn.</summary>
        public static Draw OuterFrame => new(0, 0, 0, null, Frame: true);

        public override string ToString() => Clear ? "cls" : Frame ? "frame" : Text is null ? $"clear,{Col},{Row},{Col2},{Row2}" : $"draw,{Col},{Row},{Colour},{Text}";
    }

    /// <summary>DS: the status names (× 13), the genders (× 7), the alignments (× 17), the races (× 9), the class names
    /// (× 27), the coin names (× 11).</summary>
    public const int StatusNames = 0x1144, GenderNames = 0x1115, AlignmentNames = 0x107C, RaceNames = 0x103D,
        ClassNames = 0x0E57, CoinNames = 0x1123;

    /// <summary>The unit's code-segment strings the page draws (offsets into <c>tpov_00aa</c>; <c>tpov_00ec</c>'s
    /// two are passed apart).</summary>
    public const int CsStatus = 0x0000, CsYears = 0x0008, CsSlash = 0x000F, CsLevel = 0x0011, CsExperience = 0x0017,
        CsAbilities = 0x0023, CsZero = 0x0ADA, CsZeros = 0x0ADC, CsOpen = 0x0ADF, CsClose = 0x0AE1, CsChanged = 0x0AE3,
        CsSpace = 0x070A, CsHitPoints = 0x074E, CsArmorClass = 0x075A, CsEncumbrance = 0x0766, CsThac0 = 0x0772,
        CsMovement = 0x077B, CsD = 0x0784, CsPlus = 0x0786, CsMinus = 0x0788, CsDamage = 0x078A;

    private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// PoD <c>tpov_00aa:0041</c> on <paramref name="c"/> (DS:9CEE = DS:82DE). <paramref name="ds"/> reads Pascal
    /// strings of the data segment; <paramref name="cs"/> those of <c>tpov_00aa</c>'s code segment;
    /// <paramref name="ecSlash"/> / <paramref name="ecMinus"/> / <paramref name="ecSuffix"/> are <c>tpov_00ec</c>'s
    /// CS:0BA8, CS:0B1F, CS:1C1F. <paramref name="stat"/> is the stat recalculation PoD <c>tpov_00ec:0ebf</c> that
    /// <c>:0791</c> runs first, answering the equipment slots it built; <paramref name="itemName"/> names a readied
    /// item (PoD <c>tpov_00ec:0484</c>, no column). <paramref name="movement"/> is PoD <c>tpov_00ec:12e6</c>, which
    /// <c>:0791</c> runs again after the stat pass: the drawn movement 0x1FD is its raw value (the stat pass's party
    /// modifier and floor of 1 are gone). <paramref name="mode"/> is DS:880C.
    /// </summary>
    public static List<Draw> Page(EclCharacter c, Func<int, string> ds, Func<int, string> cs, string ecSlash, string ecMinus,
        string ecSuffix, byte mode, Func<EclCharacter, byte[]?[]> stat, Action<EclCharacter> movement,
        Func<byte[], string> itemName)
    {
        var r = c.Record;
        var d = new List<Draw> { new(0, 0, 0, null, Clear: true) };
        Name(d, c, 1, 1, false, mode, ecSuffix);
        d.Add(new(20, 1, 15, cs(CsStatus)));
        d.Add(new(27, 1, 10, ds(StatusNames + (sbyte)r[0x1ED] * 13)));
        d.Add(new(1, 3, 15, ds(GenderNames + (sbyte)r[0x166] * 7)));
        d.Add(new(8, 3, 15, N(c.Word(0xB0)) + cs(CsYears)));
        d.Add(new(1, 4, 15, ds(AlignmentNames + (sbyte)r[0x167] * 17)));
        d.Add(new(20, 4, 15, ds(RaceNames + (sbyte)r[0xAD] * 9)));
        // the class line: a human with an old class below the current level adds "/" and that class's name
        bool dual = false;
        string cls = ds(ClassNames + (sbyte)r[0xAE] * 27);
        if (r[0xAD] == PodClassChange.Human)
            for (int k = 0; k <= 6; k++)
            {
                if (r[0x158 + k] == 0)
                    continue;
                dual = true;
                if (r[0x158 + k] < PodClassChange.CurrentLevel(r))
                {
                    cls = cls + cs(CsSlash) + ds(ClassNames + k * 27);
                    break;
                }
            }
        d.Add(new(1, 5, 15, cls));
        d.Add(new(1, 7, 15, cs(CsLevel)));
        string level = "";
        if (dual)
        {
            for (int k = 0; k <= 6; k++)
                if (r[0x151 + k] > 0)
                {
                    level += N(r[0x151 + k]);
                    break;
                }
            for (int k = 0; k <= 6; k++)
                if (r[0x158 + k] < PodClassChange.CurrentLevel(r) && r[0x158 + k] > 0)
                {
                    level = level + cs(CsSlash) + N(r[0x158 + k]);
                    break;
                }
        }
        else
        {
            bool first = true;
            for (int k = 0; k <= 6; k++)
            {
                if (r[0x151 + k] == 0)
                    continue;
                if (!first)
                    level += cs(CsSlash);
                level += N(r[0x158 + k] + r[0x151 + k]);
                first = false;
            }
        }
        d.Add(new(7, 7, 15, level));
        d.Add(new(24, 6, 15, cs(CsExperience)));
        string xp = N(unchecked((int)(c.Word(0x172) | (uint)c.Word(0x174) << 16)));
        d.Add(new((byte)((unchecked((ushort)(20 - xp.Length)) >> 1) + 20), 7, 10, xp));
        for (int a = 0; a <= 5; a++)
        {
            d.Add(new(1, 9 + a, 10, cs(CsAbilities + 5 * a)));
            Ability(d, r, a, false, cs);
        }
        Money(d, c, ds);
        Stats(d, c, cs, ecSlash, ecMinus, stat, movement, itemName);
        return d;
    }

    /// <summary>PoD <c>tpov_00ec:1c22</c>(record, col, row, suffix): the name in 12 (0x1EE = 0), 14 (0x1EF = 1 in a
    /// fight), 13 (0x1EC ≠ 0) or 11; with the flag CS:1C1F after it.</summary>
    public static void Name(List<Draw> d, EclCharacter c, int col, int row, bool suffix, byte mode, string ecSuffix)
    {
        var r = c.Record;
        int colour = r[0x1EE] == 0 ? 12 : r[0x1EF] == 1 && mode == 5 ? 14 : r[0x1EC] != 0 ? 13 : 11;
        string name = System.Text.Encoding.Latin1.GetString(r, 1, r[0]);
        d.Add(new(col, row, colour, name));
        if (suffix)
            d.Add(new((byte)(col + r[0]), row, colour, ecSuffix));
    }

    /// <summary>PoD <c>tpov_00aa:0ae5</c>(ability, lit): the value cleared (5..11) and drawn at column 5 (6 below 10)
    /// in 10 (13 lit); Strength 18 with exceptional 0x1C above 0 adds "(nn)" (a leading 0 below 10, "00" at 100) at 7;
    /// a current value 0x11 + 2a unlike the permanent 0x10 + 2a (or 0x1D unlike 0x1C for Strength) adds CS:0AE3 at 12.
    /// It reads the current character DS:9CEE.</summary>
    public static void Ability(List<Draw> d, byte[] r, int a, bool lit, Func<int, string> cs)
    {
        int colour = lit ? 13 : 10, row = 9 + a;
        byte cur = r[0x11 + 2 * a];
        d.Add(new(5, row, 0, null, 11, row));
        d.Add(new(cur < 10 ? 6 : 5, row, colour, N(cur)));
        if (a == 0 && cur == 18 && r[0x1C] > 0)
        {
            string e = N(r[0x1C]);
            if (r[0x1C] < 10)
                e = cs(CsZero) + e;
            if (r[0x1C] == 100)
                e = cs(CsZeros);
            d.Add(new(7, 9, colour, cs(CsOpen) + e + cs(CsClose)));
        }
        if (cur != r[0x10 + 2 * a] || (a == 0 && r[0x1D] != r[0x1C]))
            d.Add(new(12, row, colour, cs(CsChanged)));
    }

    /// <summary>PoD <c>tpov_00aa:063d</c>: the money box cleared (20..38, 9..15); a row from 9 per coin word 0x14B + 2k
    /// above 0: the coin's name at 20 and the amount ending at column 37, colour 10.</summary>
    public static void Money(List<Draw> d, EclCharacter c, Func<int, string> ds)
    {
        d.Add(new(20, 9, 0, null, 38, 15));
        int row = 9;
        for (int k = 0; k <= 2; k++)
        {
            ushort n = c.Word(0x14B + 2 * k);
            if (n == 0)
                continue;
            d.Add(new(20, row, 10, ds(CoinNames + 11 * k)));
            string s = N(n);
            d.Add(new(0x26 - s.Length, row, 10, s));
            row++;
        }
    }

    /// <summary>PoD <c>tpov_00aa:070c</c>(var s, width): spaces in front up to the width.</summary>
    public static string Pad(string s, int width, string space)
    {
        while (s.Length < width)
            s = space + s;
        return s.Length > 40 ? s[..40] : s;
    }

    /// <summary>
    /// PoD <c>tpov_00aa:0791</c>: the stat recalculation first, then hit points (<c>tpov_00ec:0baa</c>: the current
    /// 0x1FC in 14 below the maximum 0xB2, else 10, then "/" and the maximum), AC (<c>tpov_00ec:0b21</c>: 60 − 0x1F2,
    /// "-" in front above 60, its column 16 for 1..50 and 61..69, 17 for 51..60, else 15), encumbrance 0x1E1 (5
    /// columns), THAC0 60 − 0x1F1 (2), movement 0x1FD (3), damage 0x1F6 "d" 0x1F8 and the bonus 0x1FA signed (7); the
    /// readied weapon (slot 0) at row 21 and armour (slot 2) at row 22.
    /// </summary>
    public static void Stats(List<Draw> d, EclCharacter c, Func<int, string> cs, string ecSlash, string ecMinus,
        Func<EclCharacter, byte[]?[]> stat, Action<EclCharacter> movement, Func<byte[], string> itemName)
    {
        var eq = stat(c);
        var r = c.Record;
        string sp = cs(CsSpace);
        d.Add(new(20, 3, 15, cs(CsHitPoints)));
        d.Add(new(31, 3, 0, null, 37, 3));
        string hp = N(r[0x1FC]);
        d.Add(new(31, 3, r[0x1FC] < r[0xB2] ? 14 : 10, hp));
        d.Add(new((byte)(31 + hp.Length), 3, 10, ecSlash + N(r[0xB2])));
        d.Add(new(1, 17, 15, cs(CsArmorClass)));
        byte acb = r[0x1F2];
        int x = acb is >= 1 and <= 50 ? 16 : acb is >= 51 and <= 60 ? 17 : acb is >= 61 and <= 69 ? 16 : 15;
        d.Add(new(15, 17, 0, null, 17, 17));
        string ac = N(Math.Abs(acb - 60));
        if (acb > 60)
            ac = ecMinus + ac;
        d.Add(new(x, 17, 10, ac));
        d.Add(new(20, 17, 15, cs(CsEncumbrance)));
        d.Add(new(33, 17, 10, Pad(N(c.Word(0x1E1)), 5, sp)));
        d.Add(new(1, 18, 15, cs(CsThac0)));
        d.Add(new(16, 18, 10, Pad(N(60 - r[0x1F1]), 2, sp)));
        d.Add(new(20, 18, 15, cs(CsMovement)));
        movement(c); // PoD tpov_00ec:12e6 again: 0x1FD the raw movement (no party modifier, no floor of 1)
        d.Add(new(35, 18, 10, Pad(N(r[0x1FD]), 3, sp)));
        string dmg = N(r[0x1F6]) + cs(CsD) + N(r[0x1F8]);
        sbyte bonus = (sbyte)r[0x1FA];
        if (bonus > 0)
            dmg = dmg + cs(CsPlus) + N(bonus);
        if (bonus < 0)
            dmg = dmg + cs(CsMinus) + N(-bonus);
        d.Add(new(1, 19, 15, cs(CsDamage)));
        d.Add(new(11, 19, 10, Pad(dmg, 7, sp)));
        if (eq[0] is { } w)
            d.Add(new(1, 21, 10, itemName(w)));
        if (eq[2] is { } a)
            d.Add(new(1, 22, 10, itemName(a)));
    }
}
