using System.Globalization;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Play;

/// <summary>
/// View (GAME.OVR 0x21AED): the character page with its menu (Items, Spells, Trade, Drop, Exit), and the items page
/// whose menu adds Sell and Id in a shop or temple (DS:49F3 = 1; 0x22104–0x2217E). Every View entry runs for every
/// caller outside a fight (party menu, hall, camp, shop, temple, loot menu, command line): Items, Spells (the memorised
/// list, <see cref="TradeContext.ShowMemorised"/>), Trade (the money's 0x23190) and Drop (money, 0x234E1); they fall
/// back to our notice only when the host gives no program page or coin list. On the Items page (0x21F32) every command
/// runs for every caller: Ready (0x2250A, <see cref="ItemCommands.Ready"/>, the item handler 0x2AEEA through
/// <see cref="TradeContext.ItemHandler"/>), Use (DS:49F3 2–4, <see cref="TradeContext.UseItem"/>), the item's Trade
/// (0x2276E; <see cref="TradeRules"/>), Drop (0x21DAA, then 0x22398: the item is freed in every venue), Halve (0x22827),
/// Join (0x228D7), Sell and Id (s51; checked under emulation, ItemsPageProgramTests). The character page is the program's (0x21084,
/// <see cref="CombatSheet"/>) through <see cref="TradeContext.ViewPage"/>; our list page (<see cref="Sheet(TradeContext,
/// EclCharacter)"/>) only when the Client has no party pages. The items page is the program's 0x21F32 (<c>ProgramItems</c>,
/// through <see cref="TradeContext.ItemsPage"/>); our own list is the fallback without it.
/// </summary>
public static class CharacterView
{
    // Our short labels (the program's class and status names are not read yet).
    private static readonly string[] Classes =
        ["CLERIC", "DRUID", "FIGHTER", "PALADIN", "RANGER", "MAGIC-USER", "THIEF", "MONK"];

    private static readonly string[] Statuses =
        ["OKAY", "ANIMATED", "TEMP GONE", "RUNNING", "UNCONSCIOUS", "DYING", "DEAD", "STONED", "GONE"];

    /// <summary>
    /// The character page until Exit (or Escape). <paramref name="page"/> asks for the page with the entries shown and
    /// answers the picked entry's index, or a member answer (<see cref="TradeContext.SelectMember"/>); null: our page
    /// (<see cref="Sheet(TradeContext, EclCharacter)"/> as a list page). The party menu passes the program's page
    /// (<see cref="PartyMenuFlow"/>: its V calls this routine, 0x19D23 → 0x21AED, as the camp's does, 0x197B3).
    /// </summary>
    public static void Run(TradeContext t, Venue venue, Func<EclCharacter, IReadOnlyList<ViewEntry>, int>? page = null)
    {
        // The camp (0x197B3), shop (0x730D), temple (0x5341) and loot menu (0x65B4) all call 0x21AED: the program's
        // page whenever the Client has it (TradeContext.ViewPage).
        page ??= t.ViewPage;
        // After Drop the loop redraws only the money lines (0x21547): the page keeps the other values it showed.
        EclCharacter? shown = null;
        t.TradeTarget = t.Current; // DS:471A := DS:5D92 (0x21B0B): Trade's pick starts on the viewed member
        while (t.Current is { } c)
        {
            // The menu has only the entries 0x21AED offers (FightItemScreens.ViewEntries): DOSBox-X s24, a fighter with
            // no memorised spells gets Items, Trade, Drop, Exit, so its Exit (4th) leaves the shared highlight on the
            // shop menu's 4th entry (Appraise).
            // Curse (tpov_00af:0b70, FightItemScreens.ViewEntriesCotab): Items, Spells, Trade, Drop, Heal, Cure, Exit.
            var entries = t.Sotsb // SotSB tpov_0100:0d0f (FightItemScreens.ViewEntriesSotsb)
                ? FightItemScreens.ViewEntriesSotsb(c, Context(venue), Context(venue) == FightItemScreens.InFight)
                : t.Cotab
                ? FightItemScreens.ViewEntriesCotab(c, Context(venue))
                : AmigaView.Entries(FightItemScreens.ViewEntries(c, venue == Venue.Shop ? FightItemScreens.InShop : (byte)0), c);
            // Each full draw of the page recalculates the member (0x21084 → 0x21642 → START 0x1758): on entry and after
            // I, S and T (the redraw set 0x21ACD), so an edited save's weight word or a traded weapon's dice show fresh.
            // Drop and the Amiga's Rename redraw nothing but the money lines (shown): no recalculation there.
            if (shown is null)
                t.Recalculate(c);
            var onPage = shown ?? c;
            shown = null;
            int action = page is not null
                ? page(onPage, entries)
                : t.Dialog.Page(new ListRequest(Sheet(t, c), [], [.. entries.Select(e => ViewWord(t, e, venue))], entries.Count - 1)
                {
                    PartySelect = true,
                    SharedHighlight = true,
                }).Action;
            if (t.SelectMember(action))
                continue;
            var entry = action >= 0 && action < entries.Count ? entries[action] : ViewEntry.Exit;
            switch (entry)
            {
                case ViewEntry.Items:
                    Items(t, venue);
                    break;
                case ViewEntry.Drop when page is not null && t.Coins is { } coins:
                    shown = DropMoney(t, c, venue, coins, onPage);
                    break;
                case ViewEntry.Drop when t.Sotsb && venue == Venue.Vault:
                    // SotSB's vault without the program's page: the same deposit on the Client's own coin list
                    shown = DropMoney(t, c, venue, (_, kinds, words) => OwnCoins(t, c, kinds, words), onPage);
                    break;
                case ViewEntry.Trade when page is not null && t.Coins is { } coins:
                    TradeMoney(t, c, coins); // T is in the redraw set (0x21ACD): the page is drawn again after it
                    break;
                case ViewEntry.Rename:
                    shown = Rename(t, c, onPage);
                    break;
                case ViewEntry.Spells when t.ShowMemorised is { } showSpells:
                    showSpells(); // 0x21D05: 0x239D6 shows the memorised list; S is in the redraw set, the page again
                    break;
                case ViewEntry.Heal when t.Sotsb:
                    SotsbHeal(t, c);
                    break;
                case ViewEntry.Cure when t.Sotsb:
                    SotsbCure(t, c);
                    break;
                case ViewEntry.Heal:
                    PaladinHeal(t, c);
                    break;
                case ViewEntry.Cure:
                    PaladinCure(t, c);
                    break;
                case ViewEntry.Spells or ViewEntry.Trade or ViewEntry.Drop:
                    // Over the program's page there is no text window: the notice goes on its bottom line.
                    NotBuilt(t, Word(entry), page is not null);
                    break;
                default:
                    // View's end draws the party list (0x21D4F; view3d.md "Where the party list is drawn"; the Amiga's
                    // too: FS-UAE s41, a renamed member shows the new name in the camp's list after Exit).
                    t.RosterDrawn();
                    return;
            }
        }
    }

    private static string Word(ViewEntry e) => e.ToString().ToUpperInvariant();

    /// <summary>The page's word for an entry: SotSB's money entry reads "Deposit " in the vault (mode 8,
    /// <c>tpov_0100:0d0f</c>), else <see cref="Word(ViewEntry)"/>.</summary>
    private static string ViewWord(TradeContext t, ViewEntry e, Venue venue) =>
        e == ViewEntry.Drop && t.Sotsb && venue == Venue.Vault ? t.CombatTexts[CombatMsg.SotsbViewDeposit].Trim() : Word(e);

    // Curse's paladin entries (tpov_00af:36d7 / :37ec; the rules in CotabPaladin), read s116 from the disassembly (the
    // two are undefined code in the Ghidra project; docs/re/cotab-items.md "Heal and Cure"). Both: the screen of the
    // game mode first (tpov_00ed:2a29), the member pick tpov_00ed:2e23 from the party list's head DS:6524 with the
    // pool's prompt and an Exit; none picked → the page (:0081) and nothing more. Heal's and Cure's result lines are
    // tpov_00ed:172c (row 24 in green, the game-speed pause, row 24 cleared: RowMessage); Cure's "is not diseased" is
    // tpov_00ed:1788(target, text, 0, 0), its panel line, then the yes/no tpov_0104:11e4 and tpov_00ed:186f's clear.

    /// <summary>View's Heal (<c>tpov_00af:36d7</c>): the member pick, the heal <c>tpov_00e3:23d5</c>, the line on row 24,
    /// effect 0x8C.</summary>
    internal static CotabAbilityResult PaladinHeal(TradeContext t, EclCharacter paladin,
        Func<EclCharacter, byte, bool>? heal = null)
    {
        InterfaceRedraw(t); // tpov_00ed:2a29
        var x = t.CombatTexts;
        var target = MemberPick.Run(t, x[CombatMsg.ViewHealWhom], PartyHead(t), t.PickMenu, cotabPrompt: true);
        var fx = t.Effects ?? new EffectHandlers(_ => 0) { Cotab = true }; // the heal draws no random number
        var r = CotabPaladin.Heal(paladin, target, heal ?? ((who, amount) => fx.CotabRestoreHitPoints(who, amount, false)));
        if (target is not null)
            RowMessage(t, Cut40(AmigaView.Case(target.Name)
                + x[r == CotabAbilityResult.Healed ? CombatMsg.ViewHealed : CombatMsg.ViewHealUnaffected]));
        t.RosterDrawn();
        return r;
    }

    /// <summary>View's Cure (<c>tpov_00af:37ec</c>): the member pick; not diseased: the name and "is not diseased" in the
    /// text box (rows 17–22, no pause), the yes/no "cure anyway: " and rows 18–22 cleared; on Y (or diseased) the six
    /// removed and the line on row 24.</summary>
    internal static CotabAbilityResult PaladinCure(TradeContext t, EclCharacter paladin)
    {
        InterfaceRedraw(t); // tpov_00ed:2a29
        var x = t.CombatTexts;
        var target = MemberPick.Run(t, x[CombatMsg.ViewCureWhom], PartyHead(t), t.PickMenu, cotabPrompt: true);
        var r = CotabPaladin.Cure(paladin, target,
            who =>
            {
                PanelLine(t, who, x[CombatMsg.ViewNotDiseased]); // tpov_00ed:1788(who, text, 0, 0)
                bool yes = t.Dialog.YesNo(x[CombatMsg.ViewCureAnyway]); // tpov_0104:11e4(text, 13, 10, 15), as Drop's
                t.Dialog.Text.ClearRect(TextWindow.Left, TextWindow.Top + 1, TextWindow.Right, TextWindow.Bottom); // :186f
                return yes;
            },
            (who, id) =>
            {
                if (t.Effects is { } fx)
                    fx.RemoveEffect(who, id);
                else
                    who.Effects.RemoveAll(e => e.Length > 0 && e[0] == id);
            });
        if (r == CotabAbilityResult.Cured && target is not null)
            RowMessage(t, Cut40(AmigaView.Case(target.Name) + x[CombatMsg.ViewCured]));
        t.RosterDrawn();
        return r;
    }

    /// <summary>SotSB's View Heal <c>tpov_0100:3dc0</c> (<see cref="SotsbPaladin.Heal"/>): Curse's screens (the redraw
    /// <c>tpov_0151:3031</c>, the pick <c>:36a2</c> from DS:7D3C, the line <c>:16e3</c> on row 24) on SotSB's heal
    /// <c>tpov_0145:21bf</c> and effect 0x6D.</summary>
    internal static SotsbAbilityResult SotsbHeal(TradeContext t, EclCharacter paladin)
    {
        InterfaceRedraw(t); // tpov_0151:3031
        var x = t.CombatTexts;
        var target = MemberPick.Run(t, x[CombatMsg.ViewHealWhom], PartyHead(t), t.PickMenu, cotabPrompt: true);
        var fx = t.Effects ?? new EffectHandlers(_ => 0) { Sotsb = true }; // the heal draws no random number
        var r = SotsbPaladin.Heal(paladin, target, (who, amount) => fx.SotsbRestoreHitPoints(who, amount, false),
            (c, id, m, p, f) => EffectHandlers.AddEffect(c, id, m, p, f));
        if (target is not null)
            RowMessage(t, Cut40(AmigaView.Case(target.Name)
                + x[r == SotsbAbilityResult.Healed ? CombatMsg.ViewHealed : CombatMsg.ViewHealUnaffected]));
        t.RosterDrawn();
        return r;
    }

    /// <summary>SotSB's View Cure <c>tpov_0100:3eea</c> (<see cref="SotsbPaladin.Cure"/>): as Curse's screens; a healthy
    /// member's cure ends with the paladin's name and " cures the healthy".</summary>
    internal static SotsbAbilityResult SotsbCure(TradeContext t, EclCharacter paladin)
    {
        InterfaceRedraw(t); // tpov_0151:3031
        var x = t.CombatTexts;
        var target = MemberPick.Run(t, x[CombatMsg.ViewCureWhom], PartyHead(t), t.PickMenu, cotabPrompt: true);
        var r = SotsbPaladin.Cure(paladin, target,
            who =>
            {
                PanelLine(t, who, x[CombatMsg.ViewNotDiseased]); // tpov_0151:173f(0, 0, text, who)
                bool yes = t.Dialog.YesNo(x[CombatMsg.ViewCureAnyway]); // tpov_016b:1885(text, 13, 10, 15)
                t.Dialog.Text.ClearRect(TextWindow.Left, TextWindow.Top + 1, TextWindow.Right, TextWindow.Bottom); // :1827
                return yes;
            },
            (who, id) =>
            {
                if (t.Effects is { } fx)
                {
                    byte kept = fx.Cells.Lock; // DS:87DC = 1 around the removals
                    fx.Cells.Lock = 1;
                    fx.RemoveEffect(who, id);
                    fx.Cells.Lock = kept;
                }
                else
                    who.Effects.RemoveAll(e => e.Length > 0 && e[0] == id);
            },
            (c, id, m, p, f) => EffectHandlers.AddEffect(c, id, m, p, f));
        if (r == SotsbAbilityResult.Cured && target is not null)
            RowMessage(t, Cut40(AmigaView.Case(target.Name) + x[CombatMsg.ViewCured]));
        else if (r == SotsbAbilityResult.CuredHealthy)
            RowMessage(t, Cut40(AmigaView.Case(paladin.Name) + x[CombatMsg.SotsbViewCuresHealthy]));
        t.RosterDrawn();
        return r;
    }

    /// <summary>DS:6524, the party list's head: where Heal's and Cure's pick starts (not the paladin).</summary>
    private static EclCharacter? PartyHead(TradeContext t) => t.Party.Members.Count > 0 ? t.Party.Members[0] : null;

    /// <summary>tpov_00ed:172c copies its text into a string[40].</summary>
    private static string Cut40(string s) => s.Length > 40 ? s[..40] : s;

    /// <summary>
    /// <c>tpov_00ed:1788</c>(creature, text, row, pause 0) outside a fight: DS:7598 (the rest running, PoR's DS:6DDA) is 0
    /// here, so (1, 17)–(38, 22) cleared, the name at (1, 18) in its colour (<c>tpov_00ed:18a2</c>), the text word-wrapped
    /// from (1, 19) in green; no frame redraw (PoR's START 0x16EC draws one), no pause, nothing cleared after.
    /// </summary>
    private static void PanelLine(TradeContext t, EclCharacter who, string text)
    {
        var w = t.Dialog.Text;
        w.ClearRect(TextWindow.Left, TextWindow.Top, TextWindow.Right, TextWindow.Bottom);
        w.Put(TextWindow.Top + 1, TextWindow.Left, AmigaView.Case(who.Name), CombatChooser.NameColour(who));
        w.PrintIn(TextWindow.Left, TextWindow.Top + 2, TextWindow.Right, TextWindow.Bottom, text, true, TextWindow.ScriptColour);
    }

    /// <summary>DS:49F3 for a venue: 0 party menu / hall, 1 shop and temple, 2 camp, 4 (or 3) exploring, 6 loot.</summary>
    public static byte Context(Venue venue) => venue switch
    {
        Venue.Shop => FightItemScreens.InShop,
        Venue.Camp => 2,
        Venue.Loot => 6,
        Venue.Vault => FightItemScreens.SotsbDepositMode,
        Venue.Explore => 4, // 3 on the overland: the same entries (Use at 2, 3 and 4)
        _ => 0,
    };

    /// <summary>SotSB's money drop in the vault (<c>tpov_0100:3616</c> in mode 8): "How much " + the coin + "will you
    /// deposit? " (CS:35F3; "will you drop? " CS:3606 elsewhere).</summary>
    private static CoinTexts VaultCoinTexts(TradeContext t) =>
        new(t.CombatTexts[CombatMsg.SelectCoin], t.CombatTexts[CombatMsg.HowMuch], t.CombatTexts[CombatMsg.SotsbWillYouDeposit]);

    /// <summary>The coin kind and amount for <see cref="DropMoney"/> on the Client's own list page (where the program's
    /// page is not drawn): the member's coin kinds, then "How much " + coin + the question (<paramref name="words"/>:
    /// the vault's "will you deposit? "), at most what is held. Null: none picked.</summary>
    private static (int Kind, ushort Amount)? OwnCoins(TradeContext t, EclCharacter c, IReadOnlyList<int> kinds, CoinTexts? words)
    {
        var rows = kinds.Select(k => $"{t.Text.Coin(k)} {FightItemScreens.Coins(c, k).ToString(CultureInfo.InvariantCulture)}").ToList();
        var a = t.Dialog.Page(new ListRequest([], rows, ["EXIT"], 0) { EnterPicks = true });
        if (a.Action != ListRequest.RowPicked || a.Row < 0 || a.Row >= kinds.Count)
            return null;
        int kind = kinds[a.Row];
        string will = words?.WillYou ?? t.CombatTexts[CombatMsg.SotsbWillYouDeposit];
        string prompt = GameText.Cat(GameText.Cat(words?.HowMuch ?? t.Text[Msg.HowMuch], t.Text.Coin(kind)), will);
        var typed = t.Dialog.Ask(new TextRequest(prompt, true, 5) { Maximum = FightItemScreens.Coins(c, kind) }) as string;
        return ushort.TryParse(typed, NumberStyles.None, CultureInfo.InvariantCulture, out var amount) ? (kind, amount) : null;
    }

    /// <summary>
    /// View's Drop (0x234E1, then the money lines 0x21547): until no money is left or the player leaves the coin list, a
    /// coin kind and an amount (at most what is held; 0x2568A: coins and weight down, the pool up in a shop or the
    /// loot step). Returns the character as the page now shows it: <paramref name="shownBefore"/>'s bytes with the new
    /// money words, since the loop redraws only the money lines (encumbrance and the rest keep their old values).
    /// </summary>
    internal static EclCharacter DropMoney(TradeContext t, EclCharacter c, Venue venue,
        Func<EclCharacter, IReadOnlyList<int>, CoinTexts?, (int Kind, ushort Amount)?> coins, EclCharacter shownBefore)
    {
        var shown = new EclCharacter(shownBefore.Record);
        shown.Items.AddRange(shownBefore.Items);
        void Money()
        {
            for (int i = 0; i < 2 * FightItemScreens.CoinKinds; i++)
                shown[FightItemScreens.Money + i] = c[FightItemScreens.Money + i];
        }
        while (true)
        {
            Money();
            var kinds = Enumerable.Range(0, FightItemScreens.CoinKinds).Where(k => FightItemScreens.Coins(c, k) != 0).ToList();
            if (kinds.Count == 0 || coins(shown, kinds, venue == Venue.Vault ? VaultCoinTexts(t) : null) is not { } pick || !kinds.Contains(pick.Kind))
                break;
            ushort amount = Math.Min(pick.Amount, FightItemScreens.Coins(c, pick.Kind));
            FightItemScreens.DropCoins(c, pick.Kind, amount, Context(venue), t.Pool);
        }
        Money();
        return shown;
    }

    /// <summary>
    /// The Amiga's Rename (hunk 10 +0x5500–0x5536, <see cref="AmigaView"/>): "NEW NAME FOR " and the name in the input
    /// requester, its answer (an empty one too) becomes the name. The loop does not draw the page again after R, so it
    /// keeps showing <paramref name="shownBefore"/> (the old name; FS-UAE s41).
    /// </summary>
    private static EclCharacter Rename(TradeContext t, EclCharacter c, EclCharacter shownBefore)
    {
        var shown = new EclCharacter(shownBefore.Record);
        shown.Items.AddRange(shownBefore.Items);
        if (t.Dialog.Ask(new TextRequest(AmigaView.RenamePrompt(c), false, AmigaView.RenameLength) { KeepsCase = true }) is string name)
            c.Name = name;
        return shown;
    }

    /// <summary>Our notice for a command not built yet: in the text window, or on the bottom line where the screen has
    /// no text window (<see cref="TradeContext.MessagesOnBottomLine"/>: the party menu).</summary>
    private static void NotBuilt(TradeContext t, string what, bool bottomLine = false)
    {
        string text = what + ": NOT IN THIS BUILD YET.";
        if (bottomLine || t.MessagesOnBottomLine)
            t.Dialog.Ask(new KeyRequest(text) { Colour = 14 });
        else
            t.Dialog.Say(text, colour: 14);
    }

    /// <summary>The character page's lines: name, abilities, levels, hit points, money, weight.</summary>
    public static List<ListLine> Sheet(TradeContext t, EclCharacter c) => Sheet(t.Text, c);

    /// <summary>The character page's lines from the program's texts alone (the fight's View has no trade context).</summary>
    public static List<ListLine> Sheet(GameText x, EclCharacter c)
    {
        string I(int v) => v.ToString(CultureInfo.InvariantCulture);
        string L(Msg m) => x[m].Trim(); // the program pads its labels for its own layout
        var lines = new List<ListLine> { new(AmigaView.Case(c.Name), 15, 1) };
        string str = c[CreatureField.Abilities] == 18 && c[CreatureField.StrengthExceptional] > 0 ? $"18/{(c[CreatureField.StrengthExceptional] == 100 ? "00" : I(c[CreatureField.StrengthExceptional]).PadLeft(2, '0'))}" : I(c[CreatureField.Abilities]);
        lines.Add(new($"{L(Msg.Age)} {I(c.Word(CreatureField.Age))}", 10, 1));
        (Msg, string)[] abilities =
        [
            (Msg.Str, str), (Msg.Int, I(c[CreatureField.Abilities + 1])), (Msg.Wis, I(c[CreatureField.Abilities + 2])), (Msg.Dex, I(c[CreatureField.Abilities + 3])), (Msg.Con, I(c[CreatureField.Abilities + 4])),
            (Msg.Cha, I(c[CreatureField.Abilities + 5])),
        ];
        foreach (var (m, v) in abilities)
            lines.Add(new($"{L(m)} {v}", 10, 1));
        var levels = new List<string>();
        // The record's class levels: 8 in PoR and Curse, 7 in SotSB (CreatureLayout).
        int levelCount = Math.Min(8, c.Layout?.Slot(CreatureField.Levels)?.Count ?? 8);
        for (int k = 0; k < levelCount; k++)
            if ((sbyte)c[CreatureField.Levels + k] > 0)
                levels.Add($"{Classes[k]} {I((sbyte)c[CreatureField.Levels + k])}");
        lines.Add(new($"{L(Msg.Level)} {string.Join("/", levels)}", 10, 1));
        uint xp = c.DWord(CreatureField.Experience);
        lines.Add(new($"{L(Msg.Exp)} {xp.ToString(CultureInfo.InvariantCulture)}", 10, 1));
        // Our fallback page (no party pages): AC as 60 − 0x111 and HP as 0x11B / 0x32, as the explore screen's party list.
        lines.Add(new($"HP {I(c[CreatureField.Hp])}/{I(c[CreatureField.HpMax])}  AC {I(60 - c[CreatureField.Ac])}", 10, 1));
        byte st = c[CreatureField.Status];
        lines.Add(new($"{L(Msg.Status)} {(st < Statuses.Length ? Statuses[st] : I(st))}", 10, 1));
        lines.Add(new(MoneyScreens.MoneyLine(x, c), 14, 1));
        lines.Add(new($"{L(Msg.Encumbrance)} {I(c.Word(Money.Weight))}  {L(Msg.Movement)} {I(c[CreatureField.Movement])}", 10, 1));
        // One row each (the screen places the lines top down from row 1).
        return lines;
    }

    /// <summary>
    /// The items page: the item list (readied column, name) with Ready, Use, Trade, Drop, Halve, Join, (Sell, Id)
    /// and Exit. Sell is added for a member with 0x84 &lt; 0x80, and for others only when in play = 0 or status = 1
    /// (0x22104–0x2217E; the same gate as Trade, settled s15).
    /// </summary>
    public static void Items(TradeContext t, Venue venue)
    {
        if (t.ItemsPage is { } itemsPage)
        {
            // SotSB's vault (tpov_0100:136a in mode 8): the Drop word is " Deposit" (CS:12E4)
            bool deposit = ItemsPages.SotsbDeposit;
            ItemsPages.SotsbDeposit = t.Sotsb && venue == Venue.Vault;
            try
            {
                ProgramItems(t, venue, itemsPage);
            }
            finally
            {
                ItemsPages.SotsbDeposit = deposit;
            }
            return;
        }
        int selected = 0, lastAction = 0;
        while (t.Current is { } c)
        {
            t.Recalculate(c); // START 0x1758 before each draw (the program: after each command, 0x224AF; DOSBox s11)
            PartyQol.SortIfOn(t, c); // ours, option SORT ITEMS
            // Use needs DS:49F3 at 2–4 (or a fight; 0x21F32): never at the party menu or in the training hall (0).
            var actions = new List<string> { "READY" };
            if (venue != Venue.PartyMenu)
                actions.Add("USE");
            // SotSB's vault (mode 8): the drop word is Deposit (tpov_0100:136a, CS:12E4)
            bool deposit = t.Sotsb && venue == Venue.Vault;
            actions.AddRange(["TRADE", deposit ? t.CombatTexts[CombatMsg.SotsbItemsDeposit].Trim() : "DROP", "HALVE", "JOIN"]);
            int sell = -1, id = -1;
            if (venue == Venue.Shop)
            {
                if (c[CreatureField.Npc] < 0x80 || c[CreatureField.InPlay] == 0 || c[CreatureField.Status] == 1)
                {
                    sell = actions.Count;
                    actions.Add("SELL");
                }
                id = actions.Count;
                actions.Add("ID");
            }
            actions.Add("EXIT");
            int exit = actions.Count - 1;
            var rows = c.Items.Select(i => (i[0x34] != 0 ? "YES " : "NO  ") + t.ItemName(i)).ToList();
            var lines = new List<ListLine>
            {
                new(AmigaView.Case(c.Name), 15, 1),
                new(MoneyScreens.MoneyLine(t, c), 14, 1),
            };
            var a = t.Dialog.Page(new ListRequest(lines, rows, actions, exit)
            {
                Selected = Math.Clamp(selected, 0, Math.Max(0, rows.Count - 1)),
                SelectedAction = Math.Min(lastAction, exit),
                RowActions = Enumerable.Range(0, exit).ToHashSet(),
                PartySelect = true,
            });
            if (t.SelectMember(a.Action))
                continue;
            if (a.Action < 0 || a.Action == exit)
                return;
            selected = a.Row;
            lastAction = a.Action;
            if (a.Row < 0 || a.Row >= c.Items.Count)
                continue;
            var item = c.Items[a.Row];
            var d = t.Dialog;
            if (a.Action == sell)
                Sell(t, c, item);
            else if (a.Action == id)
                Identify(t, c, item);
            else if (actions[a.Action] == "READY" && t.ItemTypes is { } types)
                Ready(t, c, item, types, venue);
            else if (a.Action == 2 + (venue != Venue.PartyMenu ? 1 : 0))
            {
                if (ShopRules.SellCheck(item, t.IsScroll(item[0x2E])) is not { } scroll)
                    d.Say(t.Text[Msg.MustBeUnreadied]);
                else if (!scroll || d.YesNo(t.Text[Msg.OkayToLose]))
                {
                    var x = t.CombatTexts;
                    if (deposit)
                    {
                        // the vault (tpov_0100:136a mode 8): no question; the item onto the vault's list
                        d.Show(x[CombatMsg.Your] + t.StoredItemName(item) + x[CombatMsg.SotsbLeftInVault]);
                        if (ItemCommands.Drop(c, item, true))
                            t.Treasure.Add((byte[])item.Clone());
                    }
                    else
                    {
                        d.Show(x[CombatMsg.Your] + t.StoredItemName(item) + x[CombatMsg.GoneForever]);
                        ItemCommands.Drop(c, item, d.YesNo(x[CombatMsg.DropIt]));
                    }
                }
            }
            else if (actions[a.Action] == "HALVE")
                Halve(t, c, item);
            else if (actions[a.Action] == "JOIN")
                FightItemScreens.Join(c, item);
            else
                NotBuilt(t, actions[a.Action]);
        }
    }

    /// <summary>
    /// 0x21F32 on the program's page (<see cref="TradeContext.ItemsPage"/>): while the character has items, the entries
    /// of <see cref="FightItemScreens.ItemsEntries"/> for the venue's DS:49F3 (Use at 2–4; Sell and Id in a shop or
    /// temple, 1) and the list, the row kept between choices; Exit or Escape back to View. Ready, Use, Trade, Drop,
    /// Halve, Join, Sell and Id run (read whole s51, <c>por_items_oracle.py</c>). After each choice the member (DS:5D92,
    /// the giver of a Trade) is recalculated (START 0x1758 at 0x224AF, on [bp−0x3F] := DS:5D92 from 0x21F39).
    /// </summary>
    private static void ProgramItems(TradeContext t, Venue venue,
        Func<EclCharacter, IReadOnlyList<ItemsEntry>, int, Func<byte[], string>, ListAnswer> itemsPage)
    {
        int row = 0;
        t.ItemsFrameDrawn(); // hunk 10 +0x5660 enters with its redraw flag set
        while (t.Current is { } c && c.Items.Count > 0)
        {
            PartyQol.SortIfOn(t, c); // ours, option SORT ITEMS (off: the pack's own order)
            var entries = t.Sotsb // SotSB tpov_0100:136a (FightItemScreens.ItemsEntriesSotsb)
                ? FightItemScreens.ItemsEntriesSotsb(c, Context(venue), null, t.Memory ?? new EclMemory())
                : FightItemScreens.ItemsEntries(c, Context(venue), null, t.Memory ?? new EclMemory());
            var a = itemsPage(c, entries, row, t.ItemName);
            if (a.Action == PartyQol.DetailsAction && a.Row >= 0 && a.Row < c.Items.Count)
            {
                row = a.Row;
                PartyQol.ShowDetails(t, c, c.Items[a.Row]); // ours, option ITEM DETAILS
                continue;
            }
            if (WeaponSetQol.IsMarkAction(a.Action))
            {
                // Ours, option WEAPON SETS: a mark readies nothing and changes no record byte.
                row = a.Row;
                if (a.Row >= 0 && a.Row < c.Items.Count && t.ItemTypes is { } markTypes)
                    WeaponSetQol.Apply(c, c.Items[a.Row], a.Action, markTypes);
                continue;
            }
            if (a.Action < 0 || a.Action >= entries.Count || entries[a.Action] == ItemsEntry.Exit)
                return;
            row = a.Row;
            if (a.Row < 0 || a.Row >= c.Items.Count)
            {
                t.Recalculate(c);
                continue;
            }
            var item = c.Items[a.Row];
            switch (entries[a.Action])
            {
                case ItemsEntry.Sell:
                    t.TalkOverItemsPage(true);
                    try
                    {
                        SellOnPage(t, c, item);
                    }
                    finally
                    {
                        t.TalkOverItemsPage(false);
                    }
                    break;
                case ItemsEntry.Id:
                    t.TalkOverItemsPage(true);
                    try
                    {
                        IdentifyOnPage(t, c, item);
                    }
                    finally
                    {
                        t.TalkOverItemsPage(false);
                    }
                    break;
                case ItemsEntry.Trade:
                    bool letGo;
                    t.TalkOverItemsPage(true); // 0x21DAA's refusal and question talk over the page
                    try
                    {
                        letGo = LetGoOnPage(t, c, item);
                    }
                    finally
                    {
                        t.TalkOverItemsPage(false);
                    }
                    if (letGo)
                        TradeItem(t, c, item);
                    t.ItemsFrameDrawn(); // hunk 10 +0x5660 sets its redraw flag after T whatever happened
                    break;
                case ItemsEntry.Use when t.UseItem is { } use:
                    // 0x222F0 outside a fight: done is cleared after the use (0x22351), so the page stays.
                    t.TalkOverItemsPage(true);
                    try
                    {
                        use(c, item);
                    }
                    finally
                    {
                        t.TalkOverItemsPage(false);
                    }
                    // hunk 10 +0x5660: the frame again after the use of a readied usable item (not after the refusal)
                    if (item[CombatRules.ItemEquipped] != 0 && (t.ItemTypes is not { } usable || FightSpells.IsUsable(usable, item)))
                        t.ItemsFrameDrawn();
                    break;
                case ItemsEntry.Ready when t.ItemTypes is { } types:
                    t.TalkOverItemsPage(true); // a handler's text (START 0x16EC) and the refusals talk over the page
                    try
                    {
                        Ready(t, c, item, types, venue);
                    }
                    finally
                    {
                        t.TalkOverItemsPage(false);
                    }
                    break;
                case ItemsEntry.Drop:
                    t.TalkOverItemsPage(true);
                    try
                    {
                        if (LetGoOnPage(t, c, item))
                            DropOnPage(t, c, item, venue);
                    }
                    finally
                    {
                        t.TalkOverItemsPage(false);
                    }
                    break;
                case ItemsEntry.Halve:
                    t.TalkOverItemsPage(true); // the refusal on row 24 over the page
                    try
                    {
                        Halve(t, c, item);
                    }
                    finally
                    {
                        t.TalkOverItemsPage(false);
                    }
                    break;
                case ItemsEntry.Join:
                    FightItemScreens.Join(c, item); // 0x228D7: no message
                    break;
                case var e:
                    NotBuilt(t, e.ToString().ToUpperInvariant(), bottomLine: true);
                    break;
            }
            t.Recalculate(c); // 0x224AF: START 0x1758 on DS:5D92 after every command
        }
    }

    // The Items page's text box (START 0x77F8 with (1, 21)–(38, 22), colour 14: 0x21E53, 0x22DF7, 0x22FE2, 0x230CC,
    // 0x23126), blanked at each command's end (03F1:0137 at 0x21E8F, 0x22EF7, 0x23149).
    private const int BoxLeft = 1, BoxTop = 21, BoxRight = 38, BoxBottom = 22;
    private const byte BoxColour = 14;

    /// <summary>START 0x77F8 in the box in colour 14; under the Amiga pages the page's pen 24 (hunk 10, s69).</summary>
    private static void BoxText(TradeContext t, string text, bool clear = true) =>
        t.Dialog.Text.PrintIn(BoxLeft, BoxTop, BoxRight, BoxBottom, text, clear,
            AmigaView.ItemBoxPen is int pen ? (byte)pen : BoxColour);

    private static void BoxBlank(TradeContext t) => t.Dialog.Text.ClearRect(BoxLeft, BoxTop, BoxRight, BoxBottom);

    /// <summary>START 0x2233 (0x1693): the text on row 24 in green, the game-speed pause (PauseOnly), row 24 cleared. The
    /// Amiga's copy (hunk 13 +0x4928) draws the whole string (no per-word wait) and waits speed · 100 ms
    /// (<see cref="AmigaView.MessagePause"/>). Curse's <c>tpov_00ed:172c</c>: row 24 cleared, the text (string[40]) at
    /// column 0 in colour 10, <c>root:57f9</c> = Delay(DS:4FC2 × 100 ms), row 24 cleared (DOSBox-X s117: the camp
    /// View's "MATHEW FEELS BETTER" 0.40 s at speed 4; the Client held PoR's 0.9 s).</summary>
    internal static void RowMessage(TradeContext t, string text)
    {
        if (Hold(t) is { Ticks: > 0 } pause)
            t.Dialog.Ask(new DelayRequest(pause) { BottomLine = (text, TextWindow.ScriptColour) });
    }

    /// <summary>The game-speed pause of the venue's game: PoR's PauseOnly (× 225 ms; the Amiga's × 100), Curse's only
    /// one <c>root:57f9</c> (× 100 ms, <see cref="CampContext.CotabHold"/>); SotSB's row message <c>tpov_0151:16e3</c>
    /// waits <c>root:5ff7</c>, Delay(DS:67D6 × 100) ms, Curse's (read s158).</summary>
    private static TimeSpan Hold(TradeContext t) =>
        t.Cotab || t.Sotsb ? CampContext.CotabHold(t.GameSpeed) : AmigaView.MessagePause(t.GameSpeed);

    /// <summary>PauseOnly (START 0x7E4E): DS:49E2 × 225 ms, no key (the Amiga's Sell / Id: hunk 10 +0x6096 / +0x64A0,
    /// speed · 100 ms).</summary>
    private static void PauseOnly(TradeContext t)
    {
        if (Hold(t) is { Ticks: > 0 } pause)
            t.Dialog.Ask(new DelayRequest(pause));
    }

    /// <summary>
    /// Sell on the program's Items page (0x22472 → 0x21DAA, 0x22D28; read s41): a readied item gets the unready message
    /// on row 24; a scroll with spells its owner's name at (1, 21), the warning after it (column name length + 2) in the
    /// box and the yes/no; then the offer in the box (cleared first), the deal question (0x2D9A0); Yes: the sold message on row 24,
    /// the item goes and the money with the overloaded message on row 24 when it went to the pool (0x24CDD). The box is
    /// blanked at the end of each routine.
    /// </summary>
    private static void SellOnPage(TradeContext t, EclCharacter c, byte[] item)
    {
        var d = t.Dialog;
        if (!LetGoOnPage(t, c, item))
            return;
        ushort price = ShopRules.SellPrice(item);
        BoxText(t, GameText.Cat(GameText.Cat(t.Text[Msg.IllGiveYou], price) + t.Text[Msg.GoldPiecesForYour], t.ItemName(item)));
        if (d.YesNo(t.Text[Msg.IsItADeal]))
        {
            RowMessage(t, t.Text[Msg.Sold]);
            if (ShopRules.Sell(c, t.Pool, item, Carrying.StrengthAllowance(c)))
                RowMessage(t, t.Text[Msg.SoldOverloaded]);
        }
        BoxBlank(t);
    }

    /// <summary>
    /// 0x21DAA on the program's Items page (Trade, Drop and Sell ask it first): a readied item gets the unready message
    /// on row 24; a scroll with a spell to scribe its owner's name at (1, 21) (START 0x23B6), the warning from column
    /// name length + 2 in the box and the yes/no. The box is blanked at its end (0x21E8F). True: the item may go.
    /// </summary>
    private static bool LetGoOnPage(TradeContext t, EclCharacter c, byte[] item)
    {
        var d = t.Dialog;
        switch (ShopRules.SellCheck(item, t.IsScroll(item[0x2E])))
        {
            case null:
                RowMessage(t, t.Text[Msg.MustBeUnreadied]);
                BoxBlank(t);
                return false;
            case true:
                var name = AmigaView.Case(c.Name);
                d.Text.ClearRect(BoxLeft, BoxTop, BoxRight, BoxBottom);
                d.Text.Put(BoxTop, BoxLeft, name, CombatChooser.NameColour(c)); // START 0x23B6 at (1, 21)
                d.Text.MoveTo(BoxLeft + name.Length + 1, BoxTop);               // DS:5E24 = name length + 2
                BoxText(t, t.Text[Msg.ScribeWarning], clear: false);
                bool lose = d.YesNo(t.Text[Msg.OkayToLose]);
                BoxBlank(t);
                return lose;
            default:
                return true;
        }
    }

    /// <summary>
    /// Ready (0x2250A, <see cref="ItemCommands.Ready"/>) on the page's member: the item readied or unreadied, an item
    /// handler (kind 0x3E &gt; 0x7F) run through 0x2AEEA (<see cref="TradeContext.ItemHandler"/>); a refusal's words on
    /// row 24 (START 0x1693, the game-speed pause): "It's Cursed", "Wrong Class", "already using " and the name of the
    /// item in the slot (START 0xFE2 on it), "Your hands are full!" (outside a fight always).
    /// </summary>
    internal static void Ready(TradeContext t, EclCharacter c, byte[] item, BaseItemTable types, Venue venue)
    {
        if (t.Sotsb && item[ItemCommands.Kind] > 0x7F && (t.SotsbItemRules is null || t.ItemHandler is null))
        {
            // SotSB's handler tpov_0100:1a23 (SotsbItemHandler, sotsb-party.md section 8) needs the SotSB kit's spells: without
            // one a magic item is neither readied nor unreadied, rather than flipping +0x34 with no handler.
            Console.Error.WriteLine("(b) no-engine fallback (no SotSB kit attached): readying a magic item (its handler tpov_0100:1a23) refused");
            RowMessage(t, ClientGame.RefusalLine("magic items"));
            return;
        }
        // SotSB tpov_0100:1c0f: on the record's equipment pointers when the recalculations are attached (SotsbReady),
        // else on pointers rebuilt from the readied items.
        var r = t.SotsbReady is { } sotsb ? sotsb(c, item, Context(venue), t.ItemHandler)
            : t.Sotsb
            ? ItemCommands.Ready(types, c, item, Context(venue), t.ItemHandler,
                GoldBox.Core.Game.SotsbRecalc.ArrowType, GoldBox.Core.Game.SotsbRecalc.BoltType) // tpov_0100:1c0f
            : ItemCommands.Ready(types, c, item, Context(venue), t.ItemHandler);
        if (!r.Message)
            return;
        var x = t.CombatTexts;
        RowMessage(t, r.Refusal switch
        {
            ReadyRefusal.Cursed => x[CombatMsg.Cursed],
            ReadyRefusal.WrongClass => x[CombatMsg.WrongClass],
            ReadyRefusal.HandsFull => x[CombatMsg.HandsFull],
            _ => x[CombatMsg.AlreadyUsing] + (r.InTheWay is { } w ? t.StoredItemName(w) : ""),
        });
    }

    /// <summary>
    /// Drop after 0x21DAA let the item go (0x223A9–0x2244A): the item's name (START 0xFE2), "Your " + the name + "will
    /// be gone forever" in the box (1, 21)–(38, 22) in colour 14, cleared first (START 0x77F8); the yes/no "Drop It? "
    /// (0x2D9A0, colours 13, 10, 15); Yes: the item leaves the list and is freed (START 0x20A9), in every venue alike.
    /// The box is blanked at the end (START 0x4047).
    /// </summary>
    private static void DropOnPage(TradeContext t, EclCharacter c, byte[] item, Venue venue)
    {
        var x = t.CombatTexts;
        if (t.Sotsb && venue == Venue.Vault)
        {
            // SotSB tpov_0100:136a's D in mode 8: "Your " + name + "will be left in the vault" (CS:1331) in the box, the
            // pause (root:5ff7), no question; the item copied (0x43 bytes) onto the end of the treasure list DS:87C8 and
            // taken off the member (tpov_0151:151b). The program then clears +0x3F..+0x42 of the member's own copy of a
            // type-0x49 item, which is freed: nothing kept.
            BoxText(t, x[CombatMsg.Your] + t.StoredItemName(item) + x[CombatMsg.SotsbLeftInVault]);
            PauseOnly(t);
            if (ItemCommands.Drop(c, item, true))
                t.Treasure.Add((byte[])item.Clone());
            BoxBlank(t);
            return;
        }
        BoxText(t, x[CombatMsg.Your] + t.StoredItemName(item) + x[CombatMsg.GoneForever]);
        ItemCommands.Drop(c, item, t.Dialog.YesNo(x[CombatMsg.DropIt])); // 13, 10, 15 as 0x21DAA's and Sell's
        BoxBlank(t);
    }

    /// <summary>Halve (0x22827, <see cref="FightItemScreens.Halve"/>): a count below 2 gives "Can't halve that" on row 24
    /// (START 0x1693, 0x228CC), in every venue as in a fight.</summary>
    private static void Halve(TradeContext t, EclCharacter c, byte[] item)
    {
        if (!FightItemScreens.Halve(c, item))
            RowMessage(t, t.CombatTexts[CombatMsg.CannotHalve]);
    }

    /// <summary>START 0x3379 for the venue (<see cref="TradeContext.InterfaceRedraw"/>): the item and money Trade draw
    /// it before their member pick.</summary>
    private static void InterfaceRedraw(TradeContext t)
    {
        if (t.InterfaceRedraw is { } redraw)
        {
            redraw();
            return;
        }
        t.Dialog.Text.Clear();
        t.FrameTextBox(false);
        t.RosterDrawn();
    }

    /// <summary>
    /// The item Trade (0x2276E, after 0x21DAA let the item go): START 0x3379 redraws the venue's screen (the exploring
    /// layout from the command line; on the overland the marker steps on), START's member pick (<see cref="MemberPick"/>)
    /// with the ask-whom prompt starts on DS:471A (<see cref="TradeContext.TradeTarget"/>); nobody picked ends. Else
    /// DS:471A := the pick and <see cref="TradeRules.GiveItem"/>: the carry test refuses with the overloaded message on
    /// row 24 (START 0x1693, the game-speed pause), or the item moves. The Items loop then draws its page again
    /// (0x2238A sets its redraw flag).
    /// </summary>
    private static void TradeItem(TradeContext t, EclCharacter c, byte[] item)
    {
        InterfaceRedraw(t);
        if (MemberPick.Run(t, t.Text[Msg.TradeWithWhom], t.TradeTarget, t.PickMenu) is not { } pick)
            return;
        t.TradeTarget = pick;
        if (!TradeRules.GiveItem(c, pick, item, Carrying.StrengthAllowance, t.Recalculate))
            RowMessage(t, t.Text[Msg.TradeOverloaded]);
    }

    /// <summary>
    /// The money Trade (0x23190): START 0x3379 redraws the venue's screen and the member pick asks with the trade-to
    /// prompt from DS:471A; nobody picked ends. Else View's page of the viewed member (0x21084, its recalculation) and,
    /// with DS:471A := the pick, until the coin list is left: the money lines (0x21547), the coin list of the viewed
    /// member and the amount (the input 0x24F1D, at most what it holds) with Trade's own texts, then the transfer
    /// 0x250D5 (<see cref="TradeRules.GiveCoins"/>; refused: the overloaded message on row 24). With no money left Trade
    /// ends; leaving the coin list after a transfer of this Trade (in this pass or an earlier one) goes back to the
    /// redraw and the pick (0x23468 → 0x2315D: the flag [bp−0x131] the last transfer cleared, kept across passes).
    /// Leaving a coin list before any transfer reads that flag unwritten (rule (b) stack residue): the Client ends
    /// Trade there.
    /// </summary>
    internal static void TradeMoney(TradeContext t, EclCharacter c,
        Func<EclCharacter, IReadOnlyList<int>, CoinTexts?, (int Kind, ushort Amount)?> coins)
    {
        var texts = new CoinTexts(t.Text[Msg.TradeSelectCoin], t.Text[Msg.TradeHowMuch], t.Text[Msg.WillYouTrade]);
        // The flag [bp−0x131] is the routine's own local: a transfer that leaves money clears it, and it keeps that value
        // through later redraws and picks, so leaving a coin list after any transfer of this Trade goes back to the pick
        // (run under emulation: por_money_oracle.py, MoneyTradeProgramTests; camp.md "Trade").
        bool traded = false;
        while (true)
        {
            InterfaceRedraw(t);
            if (MemberPick.Run(t, t.Text[Msg.TradeTo], t.TradeTarget, t.PickMenu) is not { } pick)
                return;
            t.Recalculate(c); // the page 0x21084 recalculates DS:5D92 (0x21642 → START 0x1758)
            var shown = new EclCharacter(c.Record);
            shown.Items.AddRange(c.Items);
            t.TradeTarget = pick;
            while (true)
            {
                for (int i = 0; i < 2 * FightItemScreens.CoinKinds; i++)
                    shown[FightItemScreens.Money + i] = c[FightItemScreens.Money + i];
                var kinds = Enumerable.Range(0, FightItemScreens.CoinKinds).Where(k => FightItemScreens.Coins(c, k) != 0).ToList();
                if (coins(shown, kinds, texts) is not { } p || !kinds.Contains(p.Kind))
                {
                    if (!traded)
                        return;
                    break;
                }
                ushort amount = Math.Min(p.Amount, FightItemScreens.Coins(c, p.Kind));
                if (!TradeRules.GiveCoins(c, pick, p.Kind, amount, Carrying.StrengthAllowance(pick)))
                    RowMessage(t, t.Text[Msg.Overloaded]);
                traded = true;
                if (!TradeRules.HasMoney(c))
                    return;
            }
        }
    }

    /// <summary>
    /// Id on the program's Items page (0x22F8C, read s41): the 200-gold offer in the box, the yes/no; Yes: paid from the
    /// character or else the pool (<see cref="ShopRules.Identify"/>), the no-money message on row 24 when neither can;
    /// paid: the nothing-new words and the item when it was identified already, else the item identified (0x35 := 0) and
    /// the looks-like words and its new name, both in the box, then PauseOnly. The box is blanked at the end.
    /// </summary>
    private static void IdentifyOnPage(TradeContext t, EclCharacter c, byte[] item)
    {
        BoxText(t, GameText.Cat(t.Text[Msg.IdentifyOffer], t.ItemName(item)));
        if (t.Dialog.YesNo(t.Text[Msg.IdentifyDeal]))
        {
            switch (ShopRules.Identify(c, t.Pool, item))
            {
                case ShopRules.IdentifyResult.NotEnoughMoney:
                    RowMessage(t, t.Text[Msg.IdentifyNoMoney]);
                    break;
                case ShopRules.IdentifyResult.AlreadyIdentified:
                    BoxText(t, GameText.Cat(t.Text[Msg.NothingNew], t.ItemName(item)));
                    PauseOnly(t);
                    break;
                default:
                    BoxText(t, GameText.Cat(t.Text[Msg.LooksLike], t.ItemName(item)));
                    PauseOnly(t);
                    break;
            }
        }
        BoxBlank(t);
    }

    /// <summary>Sell (0x22472): the readied check, the scroll question, the offer, then <see cref="ShopRules.Sell"/>.</summary>
    public static void Sell(TradeContext t, EclCharacter c, byte[] item)
    {
        var d = t.Dialog;
        switch (ShopRules.SellCheck(item, t.IsScroll(item[0x2E])))
        {
            case null:
                d.Say(t.Text[Msg.MustBeUnreadied]);
                return;
            case true:
                d.Show(AmigaView.Case(c.Name) + t.Text[Msg.ScribeWarning]);
                if (!d.YesNo(t.Text[Msg.OkayToLose]))
                    return;
                break;
        }
        ushort price = ShopRules.SellPrice(item);
        d.Show(GameText.Cat(GameText.Cat(t.Text[Msg.IllGiveYou], price) + t.Text[Msg.GoldPiecesForYour], t.ItemName(item)));
        if (!d.YesNo(t.Text[Msg.IsItADeal]))
            return;
        bool toPool = ShopRules.Sell(c, t.Pool, item, Carrying.StrengthAllowance(c));
        d.Say(t.Text[toPool ? Msg.SoldOverloaded : Msg.Sold]);
    }

    /// <summary>Id (0x22F8C): the 200-gold offer, then <see cref="ShopRules.Identify"/>.</summary>
    public static void Identify(TradeContext t, EclCharacter c, byte[] item)
    {
        var d = t.Dialog;
        d.Show(GameText.Cat(t.Text[Msg.IdentifyOffer], t.ItemName(item)));
        if (!d.YesNo(t.Text[Msg.IdentifyDeal]))
            return;
        switch (ShopRules.Identify(c, t.Pool, item))
        {
            case ShopRules.IdentifyResult.NotEnoughMoney:
                d.Say(t.Text[Msg.IdentifyNoMoney]);
                break;
            case ShopRules.IdentifyResult.AlreadyIdentified:
                d.Say(GameText.Cat(t.Text[Msg.NothingNew], t.ItemName(item)));
                break;
            default:
                d.Say(GameText.Cat(t.Text[Msg.LooksLike], t.ItemName(item))); // 0x23112: the looks-like words, the new name
                break;
        }
    }
}
