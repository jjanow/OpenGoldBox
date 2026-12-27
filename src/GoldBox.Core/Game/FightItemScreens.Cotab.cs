using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Curse of the Azure Bonds' View (tpov_00af:0b70) and Items (tpov_00af:1583) screens: PoR's 0x21AED / 0x21F32 on the
// Curse record, with View's two new entries Heal and Cure (tpov_00af:35f0 / :3655, run by :36d7 / :37ec) and Curse's
// no-magic cell (docs/re/cotab-items.md). The entry lines, item use, Heal and
// Cure are confirmed under emulation (tools/scripts/cotab_items_oracle.py, CotabItemsProgramTests); the screens' key
// dispatch is not run there.
public sealed partial class FightItemScreens
{
    /// <summary>Curse's no-item-use cell: VM $4BE5 (word [DS:4FB2]+0x1CA; PoR $49E5).</summary>
    public const ushort CotabNoMagicCell = 0x4BE5;
    /// <summary>Curse's memorised spell bytes: 84 from record 0x1E (tpov_00af:0b70 tests 0x1E..0x71).</summary>
    public const int CotabSpellSlots = 84;

    /// <summary>The effects Heal (0x8C) and Cure (0x8D) leave on the paladin (once a day, once a week).</summary>
    public const byte HealedToday = 0x8C, CuredThisWeek = 0x8D;

    /// <summary>
    /// <c>tpov_00af:35f0</c>: Heal is shown for a paladin (class 0x75 = 3, or an old paladin level +0x114 &gt; 0 with the
    /// second class past the first, <c>tpov_00fe:13d1</c>) outside a fight (DS:4FD3 ≠ 5), status 0 (+0x195) and no
    /// effect 0x8C (<c>tpov_00ed:2345</c>).
    /// </summary>
    public static bool HealShownCotab(EclCharacter c, byte context) =>
        IsPaladinCotab(c) && context != InFight && c[FightRules.Status] == 0 && EffectHandlers.FindEffect(c, HealedToday) is null;

    /// <summary>
    /// <c>tpov_00af:3655</c>: Cure is shown for a paladin (as <see cref="HealShownCotab"/>) outside a fight, status 0,
    /// with cures left (+0x191 &gt; 0). The week's effect 0x8D is not tested here.
    /// </summary>
    public static bool CureShownCotab(EclCharacter c, byte context) =>
        IsPaladinCotab(c) && context != InFight && c[FightRules.Status] == 0 && c[CreatureField.CureDiseaseUses] > 0;

    /// <summary>Class 0x75 = 3 (paladin), or the old paladin level +0x114 (signed) &gt; 0 and <c>tpov_00fe:13d1</c>.</summary>
    public static bool IsPaladinCotab(EclCharacter c) =>
        c[CreatureField.Class] == 3 || ((sbyte)c[CreatureField.LevelsOld + 3] > 0 && EclMemory.CotabSecondClassActive(c) != 0);

    /// <summary>
    /// <c>tpov_00a8:0d74</c>'s entries (CoK): <see cref="ViewEntriesCotab"/> without Heal and Cure, whose two tests
    /// (:3652, :3665) are stubs answering 0 (and whose commands :3678, :3684 are empty).
    /// </summary>
    public static IReadOnlyList<ViewEntry> ViewEntriesCok(EclCharacter c, byte context) =>
        [.. ViewEntriesCotab(c, context).Where(e => e is not (ViewEntry.Heal or ViewEntry.Cure)).SelectMany(e =>
            e == ViewEntry.Exit && HealShownDkk(c, context) ? new[] { ViewEntry.Heal, e } : [e])];

    /// <summary>Death Knights' Heal test <c>tpov_0092:2e95</c>: a paladin outside a fight, status 0, not used today. Its Cure
    /// (<c>:2ee0</c>, <c>:3018</c>) asks for a member and does nothing, the game having no disease: not offered.</summary>
    public static bool HealShownDkk(EclCharacter c, byte context) =>
        DkkShop.Is(c) && c[CreatureField.Class] == 3 && context != InFight && c[FightRules.Status] == 0
        && EffectHandlers.FindEffect(c, SotsbHealedToday) is null;

    /// <summary>Death Knights' lay on hands <c>tpov_0092:2f47</c> on the member picked: 2 x the paladin's level in hit points
    /// (<c>tpov_00c5:206f</c>), only below the most; the day's effect is set either way. Returns whether it healed.</summary>
    public static bool LayOnHandsDkk(EffectHandlers fx, EclCharacter paladin, EclCharacter target)
    {
        bool healed = fx.CokRestoreHitPoints(target, 2 * (sbyte)paladin[CreatureField.Levels + 3], true);
        EffectHandlers.AddEffect(paladin, SotsbHealedToday, 0x5A0, 0, false);
        return healed;
    }

    /// <summary>
    /// <c>tpov_00af:0b70</c>'s entries: Items when the item list is not empty (+0x14D), Spells when one of the 84
    /// memorised bytes (+0x1E..+0x71) is not 0, Trade (not an NPC in play, money, not a fight), Drop (money: the seven
    /// words +0xFB), Heal (<see cref="HealShownCotab"/>), Cure (<see cref="CureShownCotab"/>), Exit.
    /// </summary>
    public static IReadOnlyList<ViewEntry> ViewEntriesCotab(EclCharacter c, byte context)
    {
        var e = new List<ViewEntry>();
        if (c.Items.Count > 0)
            e.Add(ViewEntry.Items);
        if (Enumerable.Range(0, FightSpells.SlotCount(c)).Any(i => c[Spells + i] != 0)) // Curse 84, SotSB 75 (the layout's field)
            e.Add(ViewEntry.Spells);
        if (MayDeal(c) && HasMoney(c) && context != InFight)
            e.Add(ViewEntry.Trade);
        if (HasMoney(c))
            e.Add(ViewEntry.Drop);
        if (HealShownCotab(c, context))
            e.Add(ViewEntry.Heal);
        if (CureShownCotab(c, context))
            e.Add(ViewEntry.Cure);
        e.Add(ViewEntry.Exit);
        return e;
    }

    /// <summary>
    /// <c>tpov_00af:1583</c>'s entries: PoR's (<see cref="ItemsEntries"/>) with the no-item-use cell $4BE5. The menu line
    /// has no Exit word (Escape leaves); <see cref="ItemsEntry.Exit"/> stands for it.
    /// </summary>
    public static IReadOnlyList<ItemsEntry> ItemsEntriesCotab(EclCharacter c, byte context, CombatRecord? record, EclMemory memory)
    {
        var e = new List<ItemsEntry> { ItemsEntry.Ready };
        if (c[FightRules.InPlay] != 0 && memory.Read(CotabNoMagicCell) == 0 &&
            (context is 2 or 3 or 4 || (context == InFight && record is not null && record[CombatRecord.ItemUseAllowed] != 0)))
            e.Add(ItemsEntry.Use);
        if (MayDeal(c) && context != InFight)
            e.Add(ItemsEntry.Trade);
        e.Add(ItemsEntry.Drop);
        if (c[ItemCount] < 16)
            e.Add(ItemsEntry.Halve);
        e.Add(ItemsEntry.Join);
        if (MayDeal(c) && context == InShop)
            e.Add(ItemsEntry.Sell);
        if (context == InShop)
            e.Add(ItemsEntry.Id);
        e.Add(ItemsEntry.Exit);
        return e;
    }

    /// <summary>The View entries for the fight's program.</summary>
    private static IReadOnlyList<ViewEntry> ViewEntriesFor(Fight fight, EclCharacter c) =>
        fight.Sotsb ? ViewEntriesSotsb(c, InFight, true) // tpov_0100:0d0f
            : KrynnRecord.IsKrynn(c) ? ViewEntriesCok(c, InFight)
            : fight.Program == FightProgram.Cotab ? ViewEntriesCotab(c, InFight) : ViewEntries(c, InFight);

    /// <summary>The Items entries for the fight's program.</summary>
    private static IReadOnlyList<ItemsEntry> ItemsEntriesFor(Fight fight, EclCharacter c) =>
        fight.Sotsb ? ItemsEntriesSotsb(c, InFight, fight.Record(c), fight.Memory) // tpov_0100:136a
            : fight.Program == FightProgram.Cotab
            ? ItemsEntriesCotab(c, InFight, fight.Record(c), fight.Memory)
            : ItemsEntries(c, InFight, fight.Record(c), fight.Memory);
}

/// <summary>What the paladin's Heal and Cure did (<c>tpov_00af:36d7</c> / <c>:37ec</c>).</summary>
public enum CotabAbilityResult
{
    /// <summary>No member picked: nothing.</summary>
    NoTarget,
    /// <summary>Heal: hit points restored (the heal routine said yes).</summary>
    Healed,
    /// <summary>Heal: the heal routine said no (the "unaffected" words).</summary>
    Unaffected,
    /// <summary>Cure: the diseases were removed.</summary>
    Cured,
    /// <summary>Cure: the member had none of the diseases and the player said no.</summary>
    Declined,
}

/// <summary>
/// The paladin's View entries Heal (<c>tpov_00af:36d7</c>) and Cure (<c>tpov_00af:37ec</c>), new in Curse (PoR has
/// neither). Both pick a member with the member pick <c>tpov_00ed:2e23</c> (an answer of the caller) and redraw the page
/// (<c>:0081</c>) after.
/// </summary>
public static class CotabPaladin
{
    /// <summary>The six effects Cure removes: DS:082A..082F, read by <c>:37ec</c> through DS:0829 + k (k = 1..6).</summary>
    public static readonly byte[] Diseases = [0x1F, 0x22, 0x2B, 0x2C, 0x32, 0x39];

    /// <summary>Heal's amount: 2 × (paladin level +0x10C + old paladin level +0x114 × <c>tpov_00fe:13d1</c>), each signed;
    /// the heal routine takes the low byte.</summary>
    public static byte HealAmount(EclCharacter paladin) =>
        (byte)(2 * ((sbyte)paladin[CreatureField.Levels + 3]
                    + (IsPor(paladin) ? 0 : (sbyte)paladin[CreatureField.LevelsOld + 3] * EclMemory.CotabSecondClassActive(paladin))));

    /// <summary>A PoR record (<see cref="PorKnights"/>, ours): no class left behind and no count of cures.</summary>
    private static bool IsPor(EclCharacter c) => PorKnights.IsPor(c);

    /// <summary>
    /// <c>tpov_00af:36d7</c>: the target picked (null: nothing more); the heal <c>tpov_00e3:23d5</c>(target,
    /// <see cref="HealAmount"/>, 0) through <paramref name="heal"/> (true: healed); either way the paladin gets effect
    /// 0x8C for 1440 minutes (param 0, byte 4 = 0; <c>tpov_00e3:13f0</c>).
    /// </summary>
    public static CotabAbilityResult Heal(EclCharacter paladin, EclCharacter? target, Func<EclCharacter, byte, bool> heal)
    {
        if (target is null)
            return CotabAbilityResult.NoTarget;
        bool healed = heal(target, HealAmount(paladin));
        EffectHandlers.AddEffect(paladin, FightItemScreens.HealedToday, 0x5A0, 0, false);
        return healed ? CotabAbilityResult.Healed : CotabAbilityResult.Unaffected;
    }

    /// <summary>
    /// <c>tpov_00af:37ec</c>: the target picked (null: nothing more). Without any of <see cref="Diseases"/> the yes/no
    /// question <c>tpov_0104:11e4</c> (<paramref name="cureAnyway"/>; not Y: nothing more). Then DS:6FB6 = 1, each of the six
    /// removed (<c>tpov_00e3:010a</c>, <paramref name="remove"/>), DS:6FB6 = 0; the cures left +0x191 − 1 when above 0;
    /// effect 0x8D for 10080 minutes (param 0, byte 4 = 1) unless the paladin has it already.
    /// </summary>
    public static CotabAbilityResult Cure(EclCharacter paladin, EclCharacter? target, Func<EclCharacter, bool> cureAnyway,
        Action<EclCharacter, byte> remove)
    {
        if (target is null)
            return CotabAbilityResult.NoTarget;
        bool sick = Diseases.Any(d => EffectHandlers.FindEffect(target, d) is not null);
        if (!sick && !cureAnyway(target))
            return CotabAbilityResult.Declined;
        foreach (var d in Diseases)
            remove(target, d);
        if (IsPor(paladin))
        {
            // each cure leaves its own mark, counted by PorKnights.CuresLeft; no removal call: the id is past PoR's handlers
            EffectHandlers.AddEffect(paladin, FightItemScreens.CuredThisWeek, 0x2760, 0, false);
            return CotabAbilityResult.Cured;
        }
        if (paladin[CreatureField.CureDiseaseUses] > 0)
            paladin[CreatureField.CureDiseaseUses]--;
        if (EffectHandlers.FindEffect(paladin, FightItemScreens.CuredThisWeek) is null)
            EffectHandlers.AddEffect(paladin, FightItemScreens.CuredThisWeek, 0x2760, 0, true);
        return CotabAbilityResult.Cured;
    }
}
