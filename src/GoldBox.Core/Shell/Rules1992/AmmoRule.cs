namespace GoldBox.Core.Shell.Rules1992;

/// <summary>
/// The shop's AMMO (Matrix Cubed only; docs/re/rules-1992.md section 2; MC <c>tpov_0067:08b6</c> and its price helper
/// <c>tpov_0067:0705</c>): reloading the active member's missile weapons. Each listed weapon offers a CLIP and a FILL;
/// the member pays, the team's pool making up a shortfall.
/// </summary>
public static class AmmoRule
{
    /// <summary>The two choices per weapon (hotkeys C and F).</summary>
    public enum Choice { Clip, Fill }

    /// <summary>What buying did.</summary>
    public enum Outcome
    {
        /// <summary>"&lt;name&gt; purchases a clip" (Clip) or "&lt;name&gt;'s weapon is reloaded" (Fill).</summary>
        Bought,
        /// <summary>"Already full": the rounds are at the maximum; nothing paid.</summary>
        AlreadyFull,
        /// <summary>"Not enough Money": member and pool together are short; nothing paid.</summary>
        NotEnoughMoney,
    }

    /// <summary>The weapon classes with a big magazine (MC's set constant CS:06E5 = {7, 9}).</summary>
    public static bool BigMagazine(byte typeClass) => typeClass is 7 or 9;

    /// <summary>Rounds a weapon holds: 250 for a big magazine, else 10.</summary>
    public static int Maximum(byte typeClass) => BigMagazine(typeClass) ? 250 : 10;

    /// <summary>A clip: 10 rounds for a big magazine, else 1.</summary>
    public static int ClipSize(byte typeClass) => BigMagazine(typeClass) ? 10 : 1;

    /// <summary>
    /// Whether an item is listed: its type's 9-byte record (MC's <c>ITEMS</c> table) has byte 0 = 0 and a class (byte 2)
    /// neither 0 nor 8, and the item's flag byte +0x34 has bit 0x20. MC's own test,
    /// kept with the rule; our shops list a member's stacks themselves (<see cref="GoldBox.Core.Game.AmmoShop.Listed"/>) and do not call it.
    /// </summary>
    public static bool Listed(byte typeByte0, byte typeClass, byte itemFlags) =>
        typeByte0 == 0 && typeClass is not (0 or 8) && (itemFlags & 0x20) != 0;

    /// <summary>Rounds the choice adds: min(maximum − rounds, clip or maximum), the subtraction unsigned 16-bit as the
    /// program's (rounds above the maximum leave the choice's full amount).</summary>
    public static int Amount(byte typeClass, int rounds, Choice choice)
    {
        int max = Maximum(typeClass);
        int want = choice == Choice.Fill ? max : ClipSize(typeClass);
        int room = (ushort)(max - rounds);
        return Math.Min(room, want);
    }

    /// <summary>The units paid for: (amount + 9) div 10 for a big magazine, else the amount.</summary>
    public static int Units(byte typeClass, int amount) => BigMagazine(typeClass) ? (amount + 9) / 10 : amount;

    /// <summary>The price: units × the type's price word (MC DS:0D7C + 2 × type, <see cref="MatrixCubedPrice"/>), 16-bit.</summary>
    public static int Price(byte typeClass, int amount, int unitPrice) => (ushort)(Units(typeClass, amount) * unitPrice);

    /// <summary>
    /// The purchase: nothing when the rounds are at the maximum; when the member's money is short and the pool can make
    /// up the rest, the pool pays the difference and the member's money becomes the price; still short: nothing; else
    /// the money less the price and the rounds plus the amount, at most the maximum.
    /// </summary>
    public static Outcome Buy(byte typeClass, ref int rounds, Choice choice, int unitPrice, ref long money, ref long pool)
    {
        int max = Maximum(typeClass);
        if (rounds >= max)
            return Outcome.AlreadyFull;
        int amount = Amount(typeClass, rounds, choice);
        long price = Price(typeClass, amount, unitPrice);
        if (money < price && money + pool >= price)
        {
            pool -= price - money;
            money = price;
        }
        if (money < price)
            return Outcome.NotEnoughMoney;
        money -= price;
        rounds = Math.Min(rounds + amount, max);
        return Outcome.Bought;
    }

    /// <summary>MC v1.0's price words DS:0D7C for the types it lists (types 5..18; the others are never listed).</summary>
    public static int? MatrixCubedPrice(int type) => type switch
    {
        5 => 10, 6 => 5, 7 => 10, 9 => 35, 10 => 50, 11 => 100, 12 => 50, 13 => 35, 14 => 100, 15 => 80, 17 => 80,
        18 => 100,
        _ => null,
    };
}
