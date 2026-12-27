using System.Globalization;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;

namespace GoldBox.Client.Play;

/// <summary>
/// View and Items on the Client's own stack (PoR, Curse, SotSB): the shell's View and Items (<see cref="ShellView"/>,
/// <see cref="ShellItems"/>; backlog step 18b merge step 9) with each game's rules: which entries the program offers, its
/// commands (Items, the memorised Spells <see cref="TradeContext.ShowMemorised"/>, the money's Trade 0x23190 and Drop
/// 0x234E1, the paladin's LAY / CURE; on the Items page Ready 0x2250A with the item handler 0x2AEEA, Use, the item's Trade
/// 0x2276E, Drop 0x21DAA / 0x22398, Halve 0x22827, Join 0x228D7, Sell and Id, checked under emulation in s51,
/// ItemsPageProgramTests). The character page is the engine's (<see cref="ShellSheetPage"/> by <see cref="SheetRules"/>)
/// through <see cref="TradeContext.ViewPage"/>, the Items page through <see cref="TradeContext.ItemsPage"/>; our list pages
/// stand in without them.
/// </summary>
public static class CharacterView
{
    /// <summary>
    /// View until EXIT (or Escape): the shell's View (<see cref="ShellView"/>, backlog step 18b merge step 9) through
    /// <see cref="ShellUi"/> with this game's rules (<see cref="ViewRulesOf"/>). <paramref name="page"/> asks for the
    /// engine's character page with the shell's words and answers the word's index; null: the venue's
    /// (<see cref="TradeContext.ViewPage"/>), or our list page without one.
    /// </summary>
    public static void Run(TradeContext t, Venue venue, Func<EclCharacter, IReadOnlyList<string>, int>? page = null)
    {
        page ??= t.ViewPage;
        if (t.Current is not { } c)
            return;
        t.TradeTarget = c; // DS:471A := DS:5D92 (0x21B0B): Trade's pick starts on the viewed member
        ShellView.Run(new ShellUi(t, page), ViewRulesOf(t, venue, page is not null, c));
    }

    /// <summary>
    /// The View rules of PoR, Curse and SotSB: the entries each program offers (SotSB <c>tpov_0100:0d0f</c>
    /// <see cref="FightItemScreens.ViewEntriesSotsb"/>, Curse <c>tpov_00af:0b70</c> <see cref="FightItemScreens.ViewEntriesCotab"/>,
    /// PoR 0x21AED <see cref="FightItemScreens.ViewEntries"/>; LAY and CURE only for a paladin who may), the page by
    /// <see cref="SheetRules"/>, each entry the game's command: ITEMS the shell's Items (<see cref="Items"/>), SPELLS the
    /// memorised list (<see cref="TradeContext.ShowMemorised"/>), TRADE the money's 0x23190, DROP the money's 0x234E1 (SotSB's
    /// vault: DEPOSIT), LAY and CURE the paladin's (Curse <c>tpov_00af:36d7</c> / <c>:37ec</c>, SotSB <c>tpov_0100:3dc0</c> /
    /// <c>:3eea</c>). The page recalculates the member (0x21084 → START 0x1758) on entry and after ITEMS, SPELLS, TRADE;
    /// View's end draws the party list (0x21D4F).
    /// </summary>
    internal static ViewRules ViewRulesOf(TradeContext t, Venue venue, bool programPage, EclCharacter member) => new()
    {
        Member = member,
        Entries = c => t.Sotsb
            ? FightItemScreens.ViewEntriesSotsb(c, Context(venue), Context(venue) == FightItemScreens.InFight)
            : t.CokItemRules
            ? FightItemScreens.ViewEntriesCok(c, Context(venue))
            : t.Cotab
            ? FightItemScreens.ViewEntriesCotab(c, Context(venue))
            : FightItemScreens.ViewEntries(c, venue == Venue.Shop ? FightItemScreens.InShop : (byte)0),
        Sheet = c => SheetRules.Por(new ClientResources(), c, null, null, t.ItemName),
        Recalculate = t.Recalculate,
        Word = e => e == ViewEntry.Drop && venue == Venue.Vault ? "DEPOSIT" : null,
        Command = (e, c) =>
        {
            switch (e)
            {
                case ViewEntry.Items:
                    Items(t, venue);
                    break;
                case ViewEntry.Drop when programPage && t.Coins is { } coins:
                    DropMoney(t, c, venue, coins, c);
                    break;
                case ViewEntry.Drop when venue == Venue.Vault:
                    // SotSB's vault without the venue's page: the same deposit on the Client's own coin list
                    DropMoney(t, c, venue, (_, kinds, words) => OwnCoins(t, c, kinds, words), c);
                    break;
                case ViewEntry.Trade when programPage && t.Coins is { } coins:
                    TradeMoney(t, c, coins);
                    break;
                case ViewEntry.Spells when t.ShowMemorised is { } showSpells:
                    showSpells(); // 0x21D05: the memorised list (the shell's list page)
                    break;
                case ViewEntry.Heal when t.Sotsb:
                    SotsbHeal(t, c);
                    break;
                case ViewEntry.Cure when t.Sotsb:
                    SotsbCure(t, c);
                    break;
                case ViewEntry.Heal when t.Dkk:
                    DkkHeal(t, c);
                    break;
                case ViewEntry.Heal:
                    PaladinHeal(t, c);
                    break;
                case ViewEntry.Cure:
                    PaladinCure(t, c);
                    break;
                case ViewEntry.Spells or ViewEntry.Trade or ViewEntry.Drop:
                    NotBuilt(t, ShellView.Word(e), programPage);
                    break;
            }
            return false;
        },
        Leave = _ => t.RosterDrawn(), // View's end draws the party list (0x21D4F)
    };

    /// <summary>
    /// The shell's questions on the Client's own stack for View and Items: <see cref="TradeContext.Dialog"/>'s, with View's
    /// page (<see cref="IShellUi.SheetMenu"/>: the venue's page, else our list page of the sheet's lines) and the Items page
    /// (<see cref="IShellUi.ListPage(ShellListPage)"/>: <see cref="TradeContext.ItemsPage"/>, else our list page with the
    /// member's name and money above the rows).
    /// </summary>
    internal sealed class ShellUi(TradeContext t, Func<EclCharacter, IReadOnlyList<string>, int>? page) : IShellUi
    {
        private IShellUi D => t.Dialog;
        public void Print(string text, bool clearFirst) => D.Print(text, clearFirst);
        public void WaitKey() => D.WaitKey();
        public void Pause(int milliseconds) => D.Pause(milliseconds);
        public int? MenuLine(string? prompt, IReadOnlyList<string> words) => D.MenuLine(prompt, words);
        public int? MenuLine(string? prompt, IReadOnlyList<string> words, ShellMenuKeys keys) => D.MenuLine(prompt, words, keys);
        public int? VerticalMenu(string? prompt, IReadOnlyList<string> items) => D.VerticalMenu(prompt, items);
        public ShellListAnswer? ListPage(string? prompt, IReadOnlyList<string> rows, IReadOnlyList<string> words) => D.ListPage(prompt, rows, words);
        public int? ChooseMember(string prompt) => D.ChooseMember(prompt);
        public long? Amount(string prompt, long max) => D.Amount(prompt, max);
        public bool YesNo(string prompt) => D.YesNo(prompt);
        public string InputText(string prompt, int maxLength) => D.InputText(prompt, maxLength);
        public void TextPage(IReadOnlyList<string> lines) => D.TextPage(lines);

        public int? SheetMenu(EclCharacter member, ShellSheet sheet, IReadOnlyList<string> words, ShellMenuKeys keys)
        {
            t.LightWord?.Invoke(keys.Lit ?? 0); // the menu opens on its own word, whatever the last one left lit
            int a = page is not null
                ? page(member, words)
                : t.Dialog.Page(new ListRequest(SheetLines(sheet), [], words, words.Count - 1) { SharedHighlight = true }).Action;
            return a >= 0 && a < words.Count ? a : null;
        }

        public ShellListAnswer? ListPage(ShellListPage p)
        {
            if (p.Member is not { } c)
                return D.ListPage(p);
            if (t.ItemsPage is { } itemsPage)
            {
                var a = itemsPage(c, p.Words, p.Row, t.ItemName);
                if (a.Action >= 0 && a.Action < p.Words.Count)
                    return new ShellListAnswer(a.Action, a.Row >= 0 && a.Row < p.Rows.Count ? a.Row : null);
                // ours: the option marks (ITEM DETAILS, WEAPON SETS) answer below 0
                return a.Action is PartyQol.DetailsAction || WeaponSetQol.IsMarkAction(a.Action) ? new ShellListAnswer(a.Action, a.Row) : null;
            }
            var lines = new List<ListLine> { new(c.Name.ToUpperInvariant(), 15, 1), new(MoneyScreens.MoneyLine(t, c), 14, 1) };
            int exit = p.Words.Count;
            var r = t.Dialog.Page(new ListRequest(lines, p.Rows, [.. p.Words, "EXIT"], exit)
            {
                Selected = p.Row,
                SelectedAction = Math.Min(p.Lit ?? 0, exit),
                RowActions = Enumerable.Range(0, exit).ToHashSet(),
            });
            return r.Action >= 0 && r.Action < exit ? new ShellListAnswer(r.Action, r.Row >= 0 && r.Row < p.Rows.Count ? r.Row : null) : null;
        }
    }

    /// <summary>Our list page's lines of the engine's page: each row's cells joined.</summary>
    private static List<ListLine> SheetLines(ShellSheet sheet) =>
        [.. ShellSheetPage.Cells(sheet).GroupBy(x => x.Row).OrderBy(g => g.Key)
            .Select(g => new ListLine(string.Join(" ", g.OrderBy(x => x.Col).Select(x => x.Text)), g.First().Colour, 1))];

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
        var r = CotabPaladin.Heal(paladin, target, heal ?? ((who, amount) => PorKnights.IsPor(who)
            ? fx.RestoreHitPoints(who, amount, false) // PoR's own heal (PorKnights)
            : fx.CotabRestoreHitPoints(who, amount, false)));
        if (target is not null)
            RowMessage(t, Cut40(target.NameInText.ToUpperInvariant()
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
                {
                    bool por = PorKnights.IsPor(who);
                    if (por)
                        fx.Cells.Lock = 1; // PoR's own Cure Disease (0x292A2) takes them under the lock
                    fx.RemoveEffect(who, id);
                    if (por)
                        fx.Cells.Lock = 0;
                }
                else
                    who.Effects.RemoveAll(e => e.Length > 0 && e[0] == id);
            });
        if (r == CotabAbilityResult.Cured && target is not null)
            RowMessage(t, Cut40(target.NameInText.ToUpperInvariant() + x[CombatMsg.ViewCured]));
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
            RowMessage(t, Cut40(target.NameInText.ToUpperInvariant()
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
            RowMessage(t, Cut40(target.NameInText.ToUpperInvariant() + x[CombatMsg.ViewCured]));
        else if (r == SotsbAbilityResult.CuredHealthy)
            RowMessage(t, Cut40(paladin.NameInText.ToUpperInvariant() + x[CombatMsg.SotsbViewCuresHealthy]));
        t.RosterDrawn();
        return r;
    }

    /// <summary>Death Knights' View Heal <c>tpov_0092:2f47</c>: the pick from the head of the party, 2 x the paladin's level in
    /// hit points, only below the most; the day's effect is set either way.</summary>
    internal static bool DkkHeal(TradeContext t, EclCharacter paladin)
    {
        InterfaceRedraw(t);
        var x = t.CombatTexts;
        var target = MemberPick.Run(t, x[CombatMsg.ViewHealWhom], PartyHead(t), t.PickMenu, cotabPrompt: true);
        bool healed = false;
        if (target is not null)
        {
            var fx = t.Effects ?? new EffectHandlers(_ => 0) { Cotab = true, Cok = true, Dkk = true };
            healed = FightItemScreens.LayOnHandsDkk(fx, paladin, target);
            RowMessage(t, Cut40(target.NameInText.ToUpperInvariant() + x[healed ? CombatMsg.ViewHealed : CombatMsg.ViewHealUnaffected]));
        }
        t.RosterDrawn();
        return healed;
    }

    /// <summary>The vault's Money (<c>tpov_0092:26d0</c>): the current member's coins into the vault.</summary>
    internal static void Deposit(TradeContext t)
    {
        if (t.Current is { } c)
            DropMoney(t, c, Venue.Vault, t.Coins ?? ((_, kinds, words) => OwnCoins(t, c, kinds, words)), c);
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
        w.Put(TextWindow.Top + 1, TextWindow.Left, who.Name.ToUpperInvariant(), CombatChooser.NameColour(who));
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
    /// money words and encumbrance (the program redraws only the money lines and leaves the old encumbrance until the page is
    /// opened again; fixed, original-bugs.md).
    /// </summary>
    internal static EclCharacter DropMoney(TradeContext t, EclCharacter c, Venue venue,
        Func<EclCharacter, IReadOnlyList<int>, CoinTexts?, (int Kind, ushort Amount)?> coins, EclCharacter shownBefore)
    {
        var shown = Shown(shownBefore);
        void Money()
        {
            for (int k = 0; k < FightItemScreens.CoinKinds; k++)
                FightItemScreens.SetCoins(shown, k, FightItemScreens.Coins(c, k));
            shown.SetWord(CreatureField.Encumbrance, c.Word(CreatureField.Encumbrance));
        }
        while (true)
        {
            Money();
            var kinds = FightItemScreens.KindsHeld(c);
            if (kinds.Count == 0 || coins(shown, kinds, venue == Venue.Vault ? VaultCoinTexts(t) : null) is not { } pick || !kinds.Contains(pick.Kind))
                break;
            ushort amount = Math.Min(pick.Amount, FightItemScreens.Coins(c, pick.Kind));
            FightItemScreens.DropCoins(c, pick.Kind, amount, Context(venue), t.Pool);
        }
        Money();
        return shown;
    }

    /// <summary>
    /// The copy of <paramref name="c"/> the page keeps showing under the coin list: the same record size and layout (a
    /// default copy took PoR's: a Curse or SotSB member read as a garbage sheet, s211 Curse check F2), items and effects.
    /// </summary>
    internal static EclCharacter Shown(EclCharacter c)
    {
        var shown = new EclCharacter(c.Record, c.Record.Length, c.Layout);
        shown.CopyHpFrom(c);
        shown.Items.AddRange(c.Items);
        shown.Effects.AddRange(c.Effects);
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

    /// <summary>
    /// Items: the shell's Items (<see cref="ShellItems"/>, backlog step 18b merge step 9) through <see cref="ShellUi"/> with
    /// this game's rules: the entries of <see cref="FightItemScreens.ItemsEntries"/> (SotSB <c>tpov_0100:136a</c>
    /// <see cref="FightItemScreens.ItemsEntriesSotsb"/>; Curse's <c>tpov_00af:1583</c> and CoK's <c>tpov_00a8:17f9</c>:
    /// <see cref="FightItemScreens.ItemsEntriesCotab"/>, the no-item-use cell $4BE5) for the venue's DS:49F3 (USE at 2–4; SELL and ID in a shop or
    /// temple, 1; DEPOSIT for DROP in SotSB's vault), each the game's command (<see cref="ItemsCommand"/>), the member
    /// recalculated after each (0x224AF: START 0x1758).
    /// </summary>
    public static void Items(TradeContext t, Venue venue)
    {
        if (t.Current is not { } member)
            return;
        bool deposit = ItemsPages.SotsbDeposit;
        ItemsPages.SotsbDeposit = venue == Venue.Vault;
        try
        {
            ShellItems.Run(new ShellUi(t, t.ViewPage), new ItemsRules
            {
                Member = member,
                Entries = c =>
                {
                    PartyQol.SortIfOn(t, c); // ours, option SORT ITEMS (off: the pack's own order)
                    return t.Sotsb
                        ? FightItemScreens.ItemsEntriesSotsb(c, Context(venue), null, t.Memory ?? new EclMemory())
                        : t.Cotab
                        ? FightItemScreens.ItemsEntriesCotab(c, Context(venue), null, t.Memory ?? new EclMemory())
                        : FightItemScreens.ItemsEntries(c, Context(venue), null, t.Memory ?? new EclMemory());
                },
                Row = it => (it[CombatRules.ItemEquipped] != 0 ? "YES " : "NO  ") + t.ItemName(it),
                Word = e => e == ItemsEntry.Drop && venue == Venue.Vault ? "DEPOSIT" : null,
                Command = (e, c, item, _) =>
                {
                    ItemsCommand(t, venue, e, c, item);
                    return false; // 0x222F0 outside a fight: done is cleared after the use (0x22351)
                },
                After = t.Recalculate,
                Other = (c, a) =>
                {
                    if (a.Word == PartyQol.DetailsAction && a.Row is int r && r < c.Items.Count)
                        PartyQol.ShowDetails(t, c, c.Items[r]); // ours, option ITEM DETAILS
                    else if (WeaponSetQol.IsMarkAction(a.Word) && a.Row is int m && m < c.Items.Count && t.ItemTypes is { } types)
                        WeaponSetQol.Apply(c, c.Items[m], a.Word, types); // ours, option WEAPON SETS: no record byte changes
                    return true;
                },
            });
        }
        finally
        {
            ItemsPages.SotsbDeposit = deposit;
        }
    }

    /// <summary>
    /// An Items command of PoR, Curse and SotSB (read whole s51, <c>por_items_oracle.py</c>): READY 0x2250A
    /// (<see cref="Ready"/>), USE <see cref="TradeContext.UseItem"/>, TRADE after 0x21DAA (<see cref="TradeItem"/>), DROP after
    /// 0x21DAA (<see cref="DropOnPage"/>; SotSB's vault: into the vault), HALVE 0x22827, JOIN 0x228D7, SELL 0x22D28, ID
    /// 0x22F8C; each one's messages over the page.
    /// </summary>
    private static void ItemsCommand(TradeContext t, Venue venue, ItemsEntry e, EclCharacter c, byte[] item)
    {
        if (e == ItemsEntry.Join)
        {
            FightItemScreens.Join(c, item); // 0x228D7: no message
            return;
        }
        if (e == ItemsEntry.Trade)
        {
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
            return;
        }
        t.TalkOverItemsPage(true);
        try
        {
            switch (e)
            {
                case ItemsEntry.Sell:
                    SellOnPage(t, c, item);
                    break;
                case ItemsEntry.Id:
                    IdentifyOnPage(t, c, item);
                    break;
                case ItemsEntry.Use when t.UseItem is { } use:
                    use(c, item);
                    break;
                case ItemsEntry.Ready when t.ItemTypes is { } types:
                    Ready(t, c, item, types, venue);
                    break;
                case ItemsEntry.Drop:
                    if (LetGoOnPage(t, c, item))
                        DropOnPage(t, c, item, venue);
                    break;
                case ItemsEntry.Halve:
                    Halve(t, c, item);
                    break;
                default:
                    NotBuilt(t, ShellItems.Word(e), bottomLine: true);
                    break;
            }
        }
        finally
        {
            t.TalkOverItemsPage(false);
        }
    }

    // The Items page's text box (START 0x77F8 with (1, 21)–(38, 22), colour 14: 0x21E53, 0x22DF7, 0x22FE2, 0x230CC,
    // 0x23126), blanked at each command's end (03F1:0137 at 0x21E8F, 0x22EF7, 0x23149).
    private const int BoxLeft = 1, BoxTop = 21, BoxRight = 38, BoxBottom = 22;
    private const byte BoxColour = 14;

    /// <summary>START 0x77F8 in the box in colour 14; under the Amiga pages the page's pen 24 (hunk 10, s69).</summary>
    private static void BoxText(TradeContext t, string text, bool clear = true) =>
        t.Dialog.Text.PrintIn(BoxLeft, BoxTop, BoxRight, BoxBottom, text, clear,
            BoxColour);

    private static void BoxBlank(TradeContext t) => t.Dialog.Text.ClearRect(BoxLeft, BoxTop, BoxRight, BoxBottom);

    /// <summary>START 0x2233 (0x1693): the text on row 24 in green, the game-speed pause (PauseOnly), row 24 cleared. Curse's <c>tpov_00ed:172c</c>: row 24 cleared, the text (string[40]) at
    /// column 0 in colour 10, <c>root:57f9</c> = Delay(DS:4FC2 × 100 ms), row 24 cleared (DOSBox-X s117: the camp
    /// View's "MATHEW FEELS BETTER" 0.40 s at speed 4; the Client held PoR's 0.9 s).</summary>
    internal static void RowMessage(TradeContext t, string text)
    {
        if (Hold(t) is { Ticks: > 0 } pause)
            t.Dialog.Ask(new DelayRequest(pause) { BottomLine = (text, TextWindow.ScriptColour) });
    }

    /// <summary>The message pause (<see cref="ShellTiming.Message"/>).</summary>
    private static TimeSpan Hold(TradeContext t) =>
        ShellTiming.Message(t.GameSpeed);

    /// <summary>PauseOnly (START 0x7E4E): the message pause with no text and no key.</summary>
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
        ushort price = t.CokItemRules ? CokShop.SellPrice(c, item) : ShopRules.SellPrice(item); // CoK tpov_00a8:2822
        BoxText(t, GameText.Cat(GameText.Cat(t.Text[Msg.IllGiveYou], price) + t.Text[Msg.GoldPiecesForYour], t.ItemName(item)));
        if (d.YesNo(t.Text[Msg.IsItADeal]))
        {
            RowMessage(t, t.Text[Msg.Sold]);
            if (t.CokItemRules ? CokShop.Sell(c, t.Pool, item, Carrying.StrengthAllowance(c)) // all of it in steel
                    : ShopRules.Sell(c, t.Pool, item, Carrying.StrengthAllowance(c)))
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
                var name = c.NameInText.ToUpperInvariant();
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
            RowMessage(t, ClientPlayer.RefusalLine("magic items"));
            return;
        }
        // SotSB tpov_0100:1c0f: on the record's equipment pointers when the recalculations are attached (SotsbReady),
        // else on pointers rebuilt from the readied items.
        if (t.SotsbReady is null && t.CokItemRules)
        {
            var k = CokReady(t, c, item, types, venue);
            if (CokReadyMessage(t.CombatTexts, k, t.StoredItemName) is { } line)
                RowMessage(t, line);
            return;
        }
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
    /// CoK's Ready <c>tpov_00a8:1ea7</c> (<see cref="CokItems.Ready"/>, s220 lane W): Curse's tests plus "Wrong Magical
    /// Order" (type 0x27 and the robe 0x5E) and "Usable Only By Kender" (type 0x43, race 0x5A), with its handler
    /// <c>tpov_00a8:1d96</c> through <see cref="TradeContext.ItemHandler"/>.
    /// </summary>
    internal static CokItems.Result CokReady(TradeContext t, EclCharacter c, byte[] item, BaseItemTable types, Venue venue)
    {
        var handler = t.ItemHandler;
        return CokItems.Ready(c, item, CokItems.Equipment(c, types), (ty, b) => types[ty, b], Context(venue),
            handler is null ? null : (readied, it) => handler(c, it, !readied));
    }

    /// <summary>The row-24 line of CoK's Ready (<c>tpov_00a8:1ea7</c>), or null for none: its six strings
    /// <c>tpov_00a8:1e41</c>..<c>1e91</c> (<see cref="GoldBox.Data.Cok.CokTextCatalog"/>), "already using " followed by
    /// the item in the slot's name.</summary>
    internal static string? CokReadyMessage(CombatText x, CokItems.Result r, Func<byte[], string> name) => r.Message switch
    {
        CokItems.Message.Cursed => x[CombatMsg.Cursed],
        CokItems.Message.WrongClass => x[CombatMsg.WrongClass],
        CokItems.Message.AlreadyUsing => x[CombatMsg.AlreadyUsing] + (r.InTheWay is { } w ? name(w) : ""),
        CokItems.Message.HandsFull => x[CombatMsg.HandsFull],
        CokItems.Message.WrongOrder => x[CombatMsg.CokWrongOrder],
        CokItems.Message.KenderOnly => x[CombatMsg.CokKenderOnly],
        CokItems.Message.ThiefLevel => x[CombatMsg.DkkThiefLevel],
        _ => null,
    };

    /// <summary>
    /// Drop after 0x21DAA let the item go (0x223A9–0x2244A): the item's name (START 0xFE2), "Your " + the name + "will
    /// be gone forever" in the box (1, 21)–(38, 22) in colour 14, cleared first (START 0x77F8); the yes/no "Drop It? "
    /// (0x2D9A0, colours 13, 10, 15); Yes: the item leaves the list and is freed (START 0x20A9), in every venue alike.
    /// The box is blanked at the end (START 0x4047).
    /// </summary>
    private static void DropOnPage(TradeContext t, EclCharacter c, byte[] item, Venue venue)
    {
        var x = t.CombatTexts;
        if (venue == Venue.Vault)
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
            var shown = Shown(c);
            t.TradeTarget = pick;
            while (true)
            {
                for (int k = 0; k < FightItemScreens.CoinKinds; k++)
                    FightItemScreens.SetCoins(shown, k, FightItemScreens.Coins(c, k));
                shown.SetWord(CreatureField.Encumbrance, c.Word(CreatureField.Encumbrance));
                var kinds = FightItemScreens.KindsHeld(c);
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
            switch (t.CokItemRules ? CokShop.Identify(c, t.Pool, item) : ShopRules.Identify(c, t.Pool, item)) // CoK tpov_00a8:2a59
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
}
