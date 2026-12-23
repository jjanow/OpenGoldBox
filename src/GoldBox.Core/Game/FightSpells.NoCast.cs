using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>Why memorised spells are missing from the fight's Cast list (<see cref="FightSpells.NoCastWhy"/>).</summary>
public enum NoCastReason
{
    /// <summary>Nothing is held back.</summary>
    None,
    /// <summary>A human magic-user in body armour: castable outside a fight, not in one.</summary>
    Armour,
    /// <summary>Intelligence or Wisdom below 9.</summary>
    Mind,
    /// <summary>Another reason (no class level that casts them).</summary>
    Other,
}

public sealed partial class FightSpells
{
    /// <summary>
    /// Ours (the programs give an empty list and no word): why a memorised spell is not on the fight's Cast list. Asked
    /// from the games' own castable test with and without the fight, so each game's rule stands: Curse and later hold a
    /// human's magic-user spells back in body armour, in a fight only. Pool of Radiance has no such test: always
    /// <see cref="NoCastReason.None"/>. <paramref name="listed"/>: how many memorised spells the list does take.
    /// </summary>
    public NoCastReason NoCastWhy(EclCharacter c, out int listed)
    {
        listed = 0;
        if (!Cotab)
        {
            listed = MemorisedList(c).Count;
            return NoCastReason.None;
        }
        var fight = CotabCastList(c, true);
        var camp = CotabCastList(c, false);
        listed = fight.Sum(r => r.Count);
        if (camp.Sum(r => r.Count) > listed)
            return NoCastReason.Armour;
        if (MemorisedCount(c) <= listed)
            return NoCastReason.None;
        return c[CreatureField.Abilities + 1] < 9 || c[CreatureField.Abilities + 2] < 9 ? NoCastReason.Mind : NoCastReason.Other;
    }

    private static int MemorisedCount(EclCharacter c)
    {
        int n = c.Layout?.Slot(CreatureField.SpellsMemorised)?.Count ?? MemorisedSlots, count = 0;
        for (int i = 0; i < n; i++)
            if (c[Memorised + i] is > 0 and < 0x80)
                count++;
        return count;
    }
}
