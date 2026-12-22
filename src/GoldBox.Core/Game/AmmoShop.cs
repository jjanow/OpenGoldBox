using GoldBox.Core.Ecl;
using GoldBox.Core.Shell.Rules1992;

namespace GoldBox.Core.Game;

/// <summary>
/// The shop's AMMO on the AD&amp;D games' records (backlog step 18b merge step 8; the 1992 feature standard, s193): MC's
/// rule (<see cref="AmmoRule"/>, <c>tpov_0067:08b6</c>) on the member's ammunition stacks (arrows, bolts, darts:
/// <see cref="PartyTools.AmmoTypesOf"/>, a count at +0x39). <b>Ours, not read from a program</b> (only MC has AMMO): a
/// stack is taken as MC's big magazine (at most <see cref="Maximum"/> = 250, a clip of 10, priced per 10 rounds) and the
/// unit price is the item's own value word +0x3A (at least 1), in the game's money (PoR / Curse / SotSB gold, CoK
/// steel, PoD platinum), paid by the game's rule (the member, the pool making up the rest).
/// </summary>
public static class AmmoShop
{
    /// <summary>MC's big-magazine class (the set {7, 9}): the class an ammunition stack is priced and filled as.</summary>
    public const byte StackClass = 7;

    public static int Maximum => AmmoRule.Maximum(StackClass);

    private const int Count = PartyTools.ItemCount, Type = PartyTools.ItemType, Value = 0x3A;

    /// <summary>The member's ammunition stacks (count 1 or more), in item order.</summary>
    public static IReadOnlyList<byte[]> Listed(EclCharacter c) =>
        [.. c.Items.Where(it => it.Length > Count && PartyTools.AmmoTypesOf(c).Contains(it[Type]) && it[Count] >= 1)];

    /// <summary>The unit price: the item's value word, at least 1.</summary>
    public static int UnitPrice(byte[] item) => Math.Max(1, item[Value] | item[Value + 1] << 8);

    /// <summary>The price of the choice now (0 when the stack is full).</summary>
    public static int Price(byte[] item, AmmoRule.Choice choice) =>
        AmmoRule.Price(StackClass, AmmoRule.Amount(StackClass, item[Count], choice), UnitPrice(item));

    /// <summary>
    /// The purchase (<see cref="AmmoRule.Buy"/>'s order): a full stack nothing; else the price paid by
    /// <paramref name="pay"/> (false: not enough money, nothing changed) and the count raised by the amount, at most
    /// <see cref="Maximum"/>.
    /// </summary>
    public static AmmoRule.Outcome Buy(byte[] item, AmmoRule.Choice choice, Func<int, bool> pay)
    {
        int rounds = item[Count];
        if (rounds >= Maximum)
            return AmmoRule.Outcome.AlreadyFull;
        int amount = AmmoRule.Amount(StackClass, rounds, choice);
        if (!pay(AmmoRule.Price(StackClass, amount, UnitPrice(item))))
            return AmmoRule.Outcome.NotEnoughMoney;
        item[Count] = (byte)Math.Min(rounds + amount, Maximum);
        return AmmoRule.Outcome.Bought;
    }

    /// <summary>A row: the name, then "CLIP n FILL m" (the prices now).</summary>
    public static string Row(string name, byte[] item) =>
        $"{name.TrimEnd()} CLIP {Price(item, AmmoRule.Choice.Clip)} FILL {Price(item, AmmoRule.Choice.Fill)}";

    /// <summary>The purchase's line (MC's texts): "NAME PURCHASES A CLIP", "NAME'S WEAPON IS RELOADED", "ALREADY FULL",
    /// "NOT ENOUGH MONEY".</summary>
    public static string Said(string who, AmmoRule.Choice choice, AmmoRule.Outcome outcome) => outcome switch
    {
        AmmoRule.Outcome.Bought => choice == AmmoRule.Choice.Clip ? $"{who} PURCHASES A CLIP" : $"{who}'S WEAPON IS RELOADED",
        AmmoRule.Outcome.AlreadyFull => "ALREADY FULL",
        _ => "NOT ENOUGH MONEY",
    };

    /// <summary>The line with no stack: "NAME HAS NO MISSILE WEAPONS".</summary>
    public static string NoWeapons(string who) => $"{who} HAS NO MISSILE WEAPONS";
}
