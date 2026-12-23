using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>What the paladin entries of PoD's View need from their host (<see cref="PodPaladin"/>).</summary>
public interface IPodPaladinCalls
{
    /// <summary>PoD <c>tpov_00ec:00d9</c>(prompt, 1, 0, var member): the member picked from the party list's head
    /// DS:9CF2 (null: none). <paramref name="cure"/>: "Cure whom? " (CS:340E), else "Heal whom? " (CS:3309).</summary>
    EclCharacter? Pick(bool cure);

    /// <summary>PoD <c>tpov_00e2:212c</c>(target, amount, 0), the heal (<see cref="PodRecalc.Heal"/>): true when healed.</summary>
    bool Heal(EclCharacter target, byte amount);

    /// <summary>PoD <c>tpov_00ec:0987</c>(target, 1): the target's hit-point line redrawn.</summary>
    void HpLine(EclCharacter target);

    /// <summary>The "is not diseased" line (CS:341A) on <paramref name="target"/> (<c>tpov_00ec:0084</c>), the question "cure anyway: " (CS:342A,
    /// <c>tpov_0108:0043</c>, default N) and the line's end (<c>tpov_00ec:0089</c>): true on Y.</summary>
    bool CureAnyway(EclCharacter target);

    /// <summary>PoD <c>tpov_00ec:00a7</c>(member, id): the member has the effect.</summary>
    bool HasEffect(EclCharacter c, byte id);

    /// <summary>The effect removal PoD <c>tpov_00e2:0104</c>(nil, id, member) with the lock DS:A7DB up.</summary>
    void RemoveEffectLocked(EclCharacter c, byte id);

    /// <summary>PoD <c>tpov_00e2:0057</c>(member, id, minutes, param, on-remove): an effect added.</summary>
    void AddEffect(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove);
}

/// <summary>
/// The paladin entries of PoD's View (<c>tpov_00aa:0c9d</c>, offered by <see cref="PodTownScreens.CanLay"/> /
/// <see cref="PodTownScreens.CanCure"/>): Lay on hands <c>tpov_00aa:3332</c> and Cure <c>tpov_00aa:3455</c>
/// (docs/re/pod-town.md section 20). SotSB's <see cref="SotsbPaladin"/> in shape, on PoD's offsets. PoD's Cure lost its
/// disease test and removal (it always asks "cure anyway" and cures nothing); the engine cures the four diseases as
/// SotSB does (user s179, original-bugs.md "PoD paladin's Cure").
/// </summary>
public static class PodPaladin
{
    /// <summary>Lay on hands used today (0x6D, 1440 minutes) and cured this week (0x6E, 10080 minutes).</summary>
    public const byte HealedToday = 0x6D, CuredThisWeek = 0x6E;

    /// <summary>The PoD record's cures left (<see cref="CreatureField.CureDiseaseUses"/> on the PoD layout).</summary>
    public const int CuresLeft = 0xAF;

    /// <summary>The Dark Queen's mark of a day's use (0x5FCFE), and the rot (effect 0xB9) her paladins end by laying on hands.</summary>
    public const byte DqkHealedToday = 0x8C, DqkRot = 0xB9;

    /// <summary>The effect that says a paladin has healed today.</summary>
    public static byte HealedTodayOf(EclCharacter c) => c.PoolsRecord.IsDqk ? DqkHealedToday : HealedToday;

    /// <summary>The CS strings of <c>tpov_00aa</c> the entries print after a name: " feels better", " is unaffected",
    /// " is cured" (unused by the program since its disease test is gone), " cures the healthy".</summary>
    public const int CsFeelsBetter = 0x3315, CsUnaffected = 0x3323, CsIsCured = 0x3438, CsCuresHealthy = 0x3442;

    /// <summary>Lay's amount: 2 × the paladin level (<c>tpov_0102:1276</c>(3), <see cref="PodRecalc.Level"/>), a byte.</summary>
    public static byte LayAmount(EclCharacter paladin) => (byte)(2 * PodRecalc.Level(paladin.Record, 3));

    /// <summary>
    /// PoD <c>tpov_00aa:3332</c>: the target picked (null: nothing more, the page); the heal of
    /// <see cref="LayAmount"/>; healed: the target's hit-point line, then the target's name + " feels better", else
    /// + " is unaffected"; either way the paladin gets <see cref="HealedToday"/> for 1440 minutes (param 0, no removal
    /// handler).
    /// </summary>
    public static SotsbAbilityResult Lay(EclCharacter paladin, IPodPaladinCalls calls)
    {
        if (calls.Pick(cure: false) is not { } target)
            return SotsbAbilityResult.NoTarget;
        bool healed = calls.Heal(target, LayAmount(paladin));
        if (target.PoolsRecord.IsDqk && calls.HasEffect(target, DqkRot)) // 0x5FDB0: ended with it, and that counts as better
        {
            calls.RemoveEffectLocked(target, DqkRot);
            healed = true;
        }
        if (healed)
            calls.HpLine(target);
        calls.AddEffect(paladin, HealedTodayOf(paladin), 0x5A0, 0, false);
        return healed ? SotsbAbilityResult.Healed : SotsbAbilityResult.Unaffected;
    }

    /// <summary>
    /// PoD <c>tpov_00aa:3455</c> with SotSB's disease test (<c>tpov_0100:3eea</c>): the target picked (null: nothing
    /// more). Sick = any of <see cref="PodTemple.Diseases"/> (DS:4012..4015). Healthy: the "cure anyway" question (not
    /// Y: nothing more). Then the four removed with the lock up; the paladin's cures left 0xAF − 1 when above 0;
    /// <see cref="CuredThisWeek"/> for 10080 minutes (param 0, its removal handler runs) unless the paladin has it.
    /// The line: sick, the target's name + " is cured"; healthy, the paladin's name + " cures the healthy".
    /// The program skips the test and the removal (its locals for them are never set): every target is asked about.
    /// </summary>
    public static SotsbAbilityResult Cure(EclCharacter paladin, IPodPaladinCalls calls)
    {
        if (calls.Pick(cure: true) is not { } target)
            return SotsbAbilityResult.NoTarget;
        bool sick = PodTemple.DiseasesOf(target).Any(d => calls.HasEffect(target, d));
        if (!sick && !calls.CureAnyway(target))
            return SotsbAbilityResult.Declined;
        if (sick)
            foreach (byte d in PodTemple.DiseasesOf(target))
                calls.RemoveEffectLocked(target, d);
        if (paladin.PoolsRecord[CuresLeft] > 0)
            paladin.PoolsRecord[CuresLeft]--;
        if (!calls.HasEffect(paladin, CuredThisWeek))
            calls.AddEffect(paladin, CuredThisWeek, 0x2760, 0, true);
        return sick ? SotsbAbilityResult.Cured : SotsbAbilityResult.CuredHealthy;
    }
}
