using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>What SotSB's View Heal / Cure did (<c>tpov_0100:3dc0</c> / <c>:3eea</c>): Curse's results, plus a cure given
/// to a member with none of the diseases (its own line, the paladin's name).</summary>
public enum SotsbAbilityResult
{
    /// <summary>No member picked: nothing.</summary>
    NoTarget,
    /// <summary>Heal: the heal routine said yes (" feels better").</summary>
    Healed,
    /// <summary>Heal: the heal routine said no (" is unaffected").</summary>
    Unaffected,
    /// <summary>Cure: a member with one of the diseases, cured (the member's name + " is cured").</summary>
    Cured,
    /// <summary>Cure: a member with none, and the player said Y (the paladin's name + " cures the healthy").</summary>
    CuredHealthy,
    /// <summary>Cure: a member with none, and the player did not say Y.</summary>
    Declined,
}

/// <summary>
/// Secret of the Silver Blades v1.3's paladin entries of View (read s156, lane Z; docs/re/sotsb-party.md §8 "View"):
/// Heal <c>tpov_0100:3dc0</c> and Cure <c>tpov_0100:3eea</c>, Curse's <see cref="CotabPaladin"/> in shape with SotSB's
/// offsets, effect ids and disease list. Both first redraw the screen of the game mode (<c>tpov_0151:3031</c>) and pick a
/// member with <c>tpov_0151:36a2</c> from the party list's head DS:7D3C (prompts "Heal whom? " CS:3D97 / "Cure whom? "
/// CS:3EA3); none picked → the page (<c>:0041</c>) and nothing more. Their lines go through <c>tpov_0151:16e3</c> (the
/// row-24 line) and, for Cure on a healthy member, <c>tpov_0151:173f</c>(0, 0, "is not diseased", member), the yes/no
/// <c>tpov_016b:1885</c>("cure anyway: ") and the clear <c>tpov_0151:1827</c>: the caller's (<paramref name="cureAnyway"/>).
/// </summary>
public static class SotsbPaladin
{
    /// <summary>The four effects Cure tests and removes: DS:1B3E..1B41, read through DS:1B3D + k (k = 1..4, DS:90AB) —
    /// Curse's first four (Curse has six).</summary>
    public static IReadOnlyList<byte> Diseases => SotsbTemple.Diseases; // the temple's disease entry reads the same bytes

    /// <summary>"Cured this week" (Curse's 0x8D), added by Cure for 10080 minutes unless there.</summary>
    public const byte CuredThisWeek = 0x6E;

    /// <summary>Heal's amount (<c>:3e08</c>): 2 × (paladin level +0x114 + old paladin level +0x11B ×
    /// <c>tpov_0164:0d6b</c>), each a signed byte; the heal takes the low byte.</summary>
    public static byte HealAmount(EclCharacter paladin) =>
        (byte)(2 * ((sbyte)paladin[CreatureField.Levels + 3]
                    + (sbyte)paladin[CreatureField.LevelsOld + 3] * EclMemory.SotsbSecondClassActive(paladin)));

    /// <summary>
    /// <c>tpov_0100:3dc0</c>: the target picked (null: nothing more); the heal <c>tpov_0145:21bf</c>(0, <see cref="HealAmount"/>,
    /// target) through <paramref name="heal"/> (true: " feels better", false: " is unaffected", after the target's
    /// name); either way the paladin gets <see cref="FightItemScreens.SotsbHealedToday"/> 0x6D for 1440 minutes
    /// (<c>tpov_0145:1235</c>(0, 0, 0x5A0, 0x6D, paladin): param 0, no removal handler).
    /// </summary>
    public static SotsbAbilityResult Heal(EclCharacter paladin, EclCharacter? target, Func<EclCharacter, byte, bool> heal,
        Action<EclCharacter, byte, ushort, byte, bool> addEffect)
    {
        if (target is null)
            return SotsbAbilityResult.NoTarget;
        bool healed = heal(target, HealAmount(paladin));
        addEffect(paladin, FightItemScreens.SotsbHealedToday, 0x5A0, 0, false);
        return healed ? SotsbAbilityResult.Healed : SotsbAbilityResult.Unaffected;
    }

    /// <summary>
    /// <c>tpov_0100:3eea</c>: the target picked (null: nothing more). Sick = any of <see cref="Diseases"/> on the target
    /// (<c>tpov_0151:28c8</c>). Healthy: the "cure anyway" question (<paramref name="cureAnyway"/>; not Y: nothing more).
    /// Then DS:87DC = 1, each of the four removed (<c>tpov_0145:00a6</c>(nil, id, target), <paramref name="remove"/>
    /// with the lock up), DS:87DC = 0; the paladin's cures left +0x6D − 1 when above 0; <see cref="CuredThisWeek"/> for
    /// 10080 minutes (<c>tpov_0145:1235</c>(1, 0, 0x2760, 0x6E, paladin): its removal runs the handler) unless the
    /// paladin has it. The line: sick, the target's name + " is cured" (CS:3ECD); healthy, <b>the paladin's</b> name +
    /// " cures the healthy" (CS:3ED7).
    /// </summary>
    public static SotsbAbilityResult Cure(EclCharacter paladin, EclCharacter? target, Func<EclCharacter, bool> cureAnyway,
        Action<EclCharacter, byte> remove, Action<EclCharacter, byte, ushort, byte, bool> addEffect)
    {
        if (target is null)
            return SotsbAbilityResult.NoTarget;
        bool sick = Diseases.Any(d => EffectHandlers.FindEffect(target, d) is not null);
        if (!sick && !cureAnyway(target))
            return SotsbAbilityResult.Declined;
        foreach (var d in Diseases)
            remove(target, d);
        if (paladin[CreatureField.CureDiseaseUses] > 0)
            paladin[CreatureField.CureDiseaseUses]--;
        if (EffectHandlers.FindEffect(paladin, CuredThisWeek) is null)
            addEffect(paladin, CuredThisWeek, 0x2760, 0, true);
        return sick ? SotsbAbilityResult.Cured : SotsbAbilityResult.CuredHealthy;
    }
}
