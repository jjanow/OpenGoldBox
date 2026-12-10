using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Secret of the Silver Blades v1.3's View page <c>tpov_0100:0d0f</c> (read s156, lane X; docs/re/sotsb-party.md §8
/// "View and Use"), against Curse's <c>tpov_00af:0b70</c> (<see cref="ViewEntriesCotab"/>).
/// </summary>
public sealed partial class FightItemScreens
{
    /// <summary>SotSB's "healed today" effect (Curse's 0x8C), the Heal entry's test <c>tpov_0100:3cda</c>.</summary>
    public const byte SotsbHealedToday = 0x6D;

    /// <summary>The game mode DS:67E7 in which the money entry reads "Deposit " (<c>tpov_0100:0cd8</c> otherwise "Drop "):
    /// 8, the vault (the same key D, the same routines <c>:3616</c> / <c>:063a</c>).</summary>
    public const byte SotsbDepositMode = 8;

    /// <summary>
    /// <c>tpov_0100:0d0f</c>'s entries, Curse's order with SotSB's tests: Items (the item list 0x161 not nil), Spells (a
    /// memorised byte of slots 0..0x4A, 0x1E..0x68), Trade (NPC byte 0xFF &lt; 0x80 or out of play 0x1A7 = 0, money, not a
    /// fight: <b>no "status 1" clause</b>, which Curse's and PoR's have), Drop (money; the word is "Deposit" in mode 8),
    /// Heal (<see cref="HealShownSotsb"/>), Cure (<see cref="CureShownSotsb"/>), Exit. The keys: I Items
    /// <c>:136a</c>, S the memorised list <c>:3b5a</c>, T Trade <c>:328f</c>, D (DS:8A61 := 1) <c>:3616</c> then
    /// <c>:063a</c>, H Heal <c>:3dc0</c> (only when the menu's flag is clear), C Cure <c>:3eea</c>; DS:8A61 is put back
    /// after each key; the page is drawn again after I, S and T (the set CS:0CEF) while the done flag is clear; the
    /// loop leaves on Escape or E. In a fight (DS:67E7 = 5) <c>tpov_018b:00ea</c> first, <c>:00e3</c> after (display).
    /// </summary>
    public static IReadOnlyList<ViewEntry> ViewEntriesSotsb(EclCharacter c, byte context, bool inFight)
    {
        var e = new List<ViewEntry>();
        if (c.Items.Count > 0)
            e.Add(ViewEntry.Items);
        if (Enumerable.Range(0, FightMenu.SotsbSpellSlotsLast + 1).Any(i => c[Spells + i] != 0))
            e.Add(ViewEntry.Spells);
        if ((c[Npc] < 0x80 || c[FightRules.InPlay] == 0) && HasMoney(c) && !inFight)
            e.Add(ViewEntry.Trade);
        if (HasMoney(c))
            e.Add(ViewEntry.Drop);
        if (HealShownSotsb(c, inFight))
            e.Add(ViewEntry.Heal);
        if (CureShownSotsb(c, inFight))
            e.Add(ViewEntry.Cure);
        e.Add(ViewEntry.Exit);
        return e;
    }

    /// <summary>
    /// <c>tpov_0100:136a</c>'s entries (the Items page; leaves at once with no items, 0x160 = 0), against Curse's
    /// <c>tpov_00af:1583</c> (<see cref="ItemsEntriesCotab"/>): Ready; Use when in play, the no-item-use cell
    /// [DS:67C6] + 0x1CA ($4BE5) is 0, and the mode is 2 or 4, or a fight (5) with item use allowed (+2) (<b>not mode
    /// 3</b>, which Curse's takes); Trade when (NPC byte 0xFF &lt; 0x80 or out of play) and not a fight (<b>no status-1
    /// clause</b>); Drop (the word "Deposit" in mode 8); Halve when fewer than 16 items; Join; Sell when (NPC &lt; 0x80 or
    /// out of play) in a shop (1); Id in a shop. No Exit word (Escape leaves; <see cref="ItemsEntry.Exit"/> stands for
    /// it). The words: Pascal strings at <c>tpov_0100:12d2</c>.. (Ready, Use, Drop, Halve, Join, Sell, Id) and the
    /// shared Trade / Deposit strings.
    /// </summary>
    public static IReadOnlyList<ItemsEntry> ItemsEntriesSotsb(EclCharacter c, byte context, CombatRecord? record, EclMemory memory)
    {
        var e = new List<ItemsEntry> { ItemsEntry.Ready };
        if (c[FightRules.InPlay] != 0 && memory.Read(CotabNoMagicCell) == 0 &&
            (context is 2 or 4 || (context == InFight && record is not null && record[CombatRecord.ItemUseAllowed] != 0)))
            e.Add(ItemsEntry.Use);
        bool deals = c[Npc] < 0x80 || c[FightRules.InPlay] == 0;
        if (deals && context != InFight)
            e.Add(ItemsEntry.Trade);
        e.Add(ItemsEntry.Drop);
        if (c[ItemCount] < 16)
            e.Add(ItemsEntry.Halve);
        e.Add(ItemsEntry.Join);
        if (deals && context == InShop)
            e.Add(ItemsEntry.Sell);
        if (context == InShop)
            e.Add(ItemsEntry.Id);
        e.Add(ItemsEntry.Exit);
        return e;
    }

    /// <summary>A paladin for <c>tpov_0100:3cda</c> / <c>:3d3f</c>: class 0x6C = 3, or the old paladin level 0x11B
    /// (signed) &gt; 0 with <c>tpov_0164:0d6b</c> (<see cref="EclMemory.SotsbSecondClassActive"/>).</summary>
    public static bool IsPaladinSotsb(EclCharacter c) =>
        c[CreatureField.Class] == 3 || ((sbyte)c[CreatureField.LevelsOld + 3] > 0 && EclMemory.SotsbSecondClassActive(c) != 0);

    /// <summary><c>tpov_0100:3cda</c>: a paladin, not a fight, status 0, no effect 0x6D.</summary>
    public static bool HealShownSotsb(EclCharacter c, bool inFight) =>
        IsPaladinSotsb(c) && !inFight && c[FightRules.Status] == 0 && EffectHandlers.FindEffect(c, SotsbHealedToday) is null;

    /// <summary><c>tpov_0100:3d3f</c>: a paladin, not a fight, status 0, cures left (0x6D ≠ 0).</summary>
    public static bool CureShownSotsb(EclCharacter c, bool inFight) =>
        IsPaladinSotsb(c) && !inFight && c[FightRules.Status] == 0 && c[CreatureField.CureDiseaseUses] != 0;
}
