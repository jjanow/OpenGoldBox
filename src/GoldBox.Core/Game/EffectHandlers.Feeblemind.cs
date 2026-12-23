using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

public sealed partial class EffectHandlers
{
    /// <summary>The effect of Feeblemind in this game: 0x44, Death Knights' 0x3D; -1 in the games without it (Pool of Radiance,
    /// Champions, whose 0x44 is another effect).</summary>
    private int FeeblemindEffect => Dkk ? 0x3D : !Cok && (Cotab || Sotsb || PodRolls) ? 0x44 : -1;

    /// <summary>The current Intelligence and Wisdom rebuilt from the permanent ones and the items (the games' own recalculation,
    /// abilities 1 and 2, which their Heal runs). A record of a game without Feeblemind is left alone.</summary>
    public static void RestoreMind(EclCharacter c)
    {
        for (byte ability = 1; ability <= 2; ability++)
        {
            if (c.Layout == CreatureLayout.Cotab)
                CotabAbilities.Recalculate(ability, c);
            else if (c.Layout == CreatureLayout.Sotsb)
                SotsbAbilities.Recalculate(ability, c);
            else if (c.Layout == CreatureLayout.Dkk)
                CokAbilities.Recalculate(ability, c);
            else if (c.Layout == CreatureLayout.Pod)
                Mind.Value.Abilities(c, ability);
        }
    }

    /// <summary>Abilities 1 and 2 read no table of the program.</summary>
    private static readonly Lazy<PodRecalc> Mind = new(() => new PodRecalc(new byte[0x10000]));

    /// <summary>
    /// A loaded member whose feeblemind was dispelled before s235, or by the original game: both values are what Feeblemind
    /// leaves (3, Curse 7), the effect is gone, and a permanent one is higher. Then <see cref="RestoreMind"/>.
    /// </summary>
    public static bool RestoreLostMind(EclCharacter c)
    {
        if (c.Layout is not { } layout || layout != CreatureLayout.Cotab && layout != CreatureLayout.Sotsb && layout != CreatureLayout.Pod)
            return false;
        byte left = layout == CreatureLayout.Cotab ? (byte)7 : (byte)3;
        if (c[CreatureField.Abilities + 1] != left || c[CreatureField.Abilities + 2] != left || FindEffect(c, 0x44) is not null
            || c[CreatureField.AbilitiesPermanent + 1] <= left && c[CreatureField.AbilitiesPermanent + 2] <= left)
            return false;
        RestoreMind(c);
        return true;
    }
}
