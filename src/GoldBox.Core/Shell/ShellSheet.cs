using System.Globalization;

namespace GoldBox.Core.Shell;

/// <summary>One ability on the character page: the value, exceptional strength (0: none) and whether the current value
/// differs from the permanent one (a spell or item changed it).</summary>
public readonly record struct ShellAbility(int Value, int Exceptional = 0, bool Changed = false);

/// <summary>One text cell of a shell page: (column, row) on the 40 × 24 text grid, the text and its EGA colour.</summary>
public readonly record struct ShellCell(int Col, int Row, string Text, byte Colour);

/// <summary>
/// The engine's character page (backlog step 18b, merge step 9; docs/plan/one-engine-survey.md section 2.8): what the page
/// shows of a member, as the 1992 shell's character summary has it (<c>docs/reference-experience.md</c> "View and items":
/// scores, HP, readied weapon and armour, wealth, encumbrance, combat movement, status). Each game's rule reads its own
/// record into it (the Client's <c>SheetRules</c> for PoR, Curse and SotSB; <see cref="Game.PodSheet"/> for Pools of
/// Darkness); the names are the game's content. The layout is one (<see cref="ShellSheetPage"/>), drawn by both front ends.
/// </summary>
public sealed record ShellSheet
{
    public required string Name { get; init; }

    /// <summary>The name's colour (the game's rule: out of play, hostile, ...; 11 cyan by default).</summary>
    public byte NameColour { get; init; } = ShellSheetPage.Cyan;

    /// <summary>An NPC: the NPC tag after the name.</summary>
    public bool Npc { get; init; }

    public string Gender { get; init; } = "";
    public string Race { get; init; } = "";
    public int Age { get; init; }
    public string Alignment { get; init; } = "";

    /// <summary>The class line (a dual-class human's former class after "/").</summary>
    public string Class { get; init; } = "";

    /// <summary>The class levels as the game shows them ("5/4").</summary>
    public string Levels { get; init; } = "";

    public long Experience { get; init; }

    /// <summary>STR INT WIS DEX CON CHA.</summary>
    public IReadOnlyList<ShellAbility> Abilities { get; init; } = [];

    /// <summary>The coins held (only kinds above 0), in the order the game lists them.</summary>
    public IReadOnlyList<(string Coin, long Amount)> Money { get; init; } = [];

    /// <summary>The armour class as played (10 down to −10 and below).</summary>
    public int ArmourClass { get; init; }

    public int Hp { get; init; }
    public int HpMax { get; init; }
    public int Thac0 { get; init; }

    /// <summary>The damage of the readied weapon ("1d8+2").</summary>
    public string Damage { get; init; } = "";

    public int Encumbrance { get; init; }

    /// <summary>The combat movement.</summary>
    public int Movement { get; init; }

    public string? Weapon { get; init; }
    public string? Armour { get; init; }

    /// <summary>Ours, option WEAPON SETS: the other set's weapon (its label, its name), shown grey above the readied one.</summary>
    public (string Label, string Item)? Spare { get; init; }

    public string Status { get; init; } = "";
}

/// <summary>
/// The one layout of the engine's character page (<see cref="ShellSheet"/>) on the 40 × 24 grid inside the outer frame
/// (rows 0 and 23 are the front end's frame): the name and NPC tag on row 1, gender, race and age on row 3, alignment row
/// 4, class row 5, the abilities rows 7–12 with the money beside them, levels and experience row 15, the fighting block
/// rows 17–18 (AC, THAC0, encumbrance; HP, damage, movement), the spare weapon row 19 (option), weapon row 20, armour row
/// 21, status row 22. Labels white, values green; HP yellow below the maximum.
/// </summary>
public static class ShellSheetPage
{
    public const byte White = 15, Green = 10, Yellow = 14, Cyan = 11, Grey = 7, Lit = 13;
    public const int MoneyFirstRow = 7, MoneyNameEnd = 19, MoneyValueCol = 21, SpareRow = 19;

    /// <summary>The fields a page can light (the Modify screen's cursor): the six abilities 0..5, then these.</summary>
    public const int HpField = 6, NameField = 7;

    /// <summary>The page's own words.</summary>
    public static readonly IReadOnlyList<string> AbilityLabels = ["STR", "INT", "WIS", "DEX", "CON", "CHA"];

    private static string N(long v) => v.ToString(CultureInfo.InvariantCulture);

    /// <summary>The text of an ability value: the number, "(nn)" exceptional strength after 18 (100 as "00").</summary>
    public static string AbilityText(ShellAbility a) =>
        N(a.Value) + (a.Exceptional > 0 && a.Value == 18 ? "(" + (a.Exceptional >= 100 ? "00" : N(a.Exceptional).PadLeft(2, '0')) + ")" : "");

    /// <summary>The cells of the page; <paramref name="field"/> lights one field (<see cref="HpField"/>,
    /// <see cref="NameField"/>, an ability 0..5) in <see cref="Lit"/>.</summary>
    public static List<ShellCell> Cells(ShellSheet s, int? field = null)
    {
        var l = new List<ShellCell>();
        void Put(int col, int row, string text, byte colour)
        {
            if (text.Length > 0 && col < 40)
                l.Add(new(col, row, text.Length + col > 40 ? text[..(40 - col)] : text, colour));
        }

        Put(1, 1, s.Name, field == NameField ? Lit : s.NameColour);
        if (s.Npc)
            Put(s.Name.Length + 3, 1, "NPC", Green);

        int col = 1;
        foreach (var t in new[] { s.Gender, s.Race })
            if (t.Length > 0)
            {
                Put(col, 3, t, White);
                col += t.Length + 1;
            }
        Put(col, 3, "AGE " + N(s.Age), White);
        Put(1, 4, s.Alignment, White);
        Put(1, 5, s.Class, White);

        for (int i = 0; i < s.Abilities.Count && i < 6; i++)
        {
            var a = s.Abilities[i];
            byte c = field == i ? Lit : Green;
            Put(1, 7 + i, AbilityLabels[i], Green);
            Put(a.Value < 10 ? 6 : 5, 7 + i, AbilityText(a), c);
            if (a.Changed)
                Put(11, 7 + i, "*", c);
        }

        int row = MoneyFirstRow;
        foreach (var (coin, amount) in s.Money)
        {
            if (row > 13)
                break;
            Put(Math.Max(12, MoneyNameEnd + 1 - coin.Length), row, coin, Green);
            Put(MoneyValueCol, row, N(amount), Green);
            row++;
        }

        Put(1, 15, "LEVEL", White);
        Put(7, 15, s.Levels, White);
        Put(17, 15, "EXP " + N(s.Experience), White);

        Put(1, 17, "AC", White);
        Put(4, 17, N(s.ArmourClass), Green);
        Put(12, 17, "THAC0", White);
        Put(19, 17, N(s.Thac0), Green);
        Put(22, 17, "ENCUMBRANCE", White);
        Put(34, 17, N(s.Encumbrance), Green);
        Put(1, 18, "HP", White);
        Put(4, 18, N(s.Hp), field == HpField ? Lit : s.Hp < s.HpMax ? Yellow : Green);
        Put(4 + N(s.Hp).Length, 18, "/" + N(s.HpMax), Green);
        Put(12, 18, "DAMAGE", White);
        Put(19, 18, s.Damage.Replace('+', Explore.TextFont.Plus), Green);
        Put(25, 18, "MOVEMENT", White);
        Put(34, 18, N(s.Movement), Green);

        if (s.Spare is { } spare)
        {
            Put(1, SpareRow, spare.Label, Grey);
            Put(8, SpareRow, spare.Item, Grey);
        }
        if (s.Weapon is { } w)
        {
            Put(1, 20, "WEAPON", White);
            Put(8, 20, w, Green);
        }
        if (s.Armour is { } ar)
        {
            Put(1, 21, "ARMOR", White);
            Put(8, 21, ar, Green);
        }
        Put(1, 22, "STATUS", White);
        Put(8, 22, s.Status, Green);
        return l;
    }

    /// <summary>The damage text: dice "d" sides and the bonus signed ("+2", "-1"; none at 0).</summary>
    public static string DamageText(int dice, int sides, int bonus) =>
        N(dice) + "d" + N(sides) + (bonus > 0 ? "+" + N(bonus) : bonus < 0 ? "-" + N(-bonus) : "");

    /// <summary>The page's money rows (<see cref="ShellSheet.Money"/>) as text: the coin right-aligned in the names' width,
    /// a space, the amount (the coin list of Drop and Trade).</summary>
    public static IReadOnlyList<string> MoneyRows(ShellSheet s)
    {
        int width = s.Money.Count == 0 ? 0 : s.Money.Max(m => m.Coin.Length);
        return [.. s.Money.Select(m => m.Coin.PadLeft(width) + " " + N(m.Amount))];
    }
}
