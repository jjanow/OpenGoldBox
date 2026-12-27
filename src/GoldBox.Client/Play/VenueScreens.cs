using System.Globalization;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;

namespace GoldBox.Client.Play;

/// <summary>
/// The shop (GAME.OVR 0x7212), the temple (0x5280), the loot step after a fight (0x5E94, 0x644B) and the camp menu
/// (0x196A0), run on the logic thread through a <see cref="TradeContext"/>. Since backlog step 18b merge steps 7 and 8
/// the menus are the shell's (<see cref="ShellTreasure"/>, <see cref="ShellShop"/>, <see cref="ShellTemple"/>,
/// <see cref="ShellVault"/>); this class holds PoR's, Curse's and SotSB's rules for them (docs/re/shop-format.md,
/// combat-format.md "After combat").
/// </summary>
public static partial class VenueScreens
{
    /// <summary>Runs the test seam <see cref="TradeContext.SubRoutine"/> in place of a sub-routine when it is set.</summary>
    private static bool Seam(TradeContext t, string word, int row = 0)
    {
        if (t.SubRoutine is not { } sub)
            return false;
        sub(word, row);
        return true;
    }


    // ---- Shop (0x7212) ---------------------------------------------------------------------------------------------

    /// <summary>
    /// The shop: the shell's shop (<see cref="ShellShop"/>, backlog step 18b merge step 8) on the game's rules
    /// (<see cref="ShopVenueOf"/>).
    /// </summary>
    public static void Shop(TradeContext t) => ShellShop.Run(t.Dialog, ShopVenueOf(t));

    /// <summary>
    /// The shop's rules for PoR, Curse and SotSB: the pool cleared on entry (0x7212); Buy's rows and purchase by the game
    /// (PoR 0x7035 / 0x6D04: <see cref="ShopRules.PriceStock"/>, <see cref="PriceRow"/>, <see cref="ShopRules.Buy"/>; Curse
    /// <c>tpov_0048:0474</c>: <see cref="CotabVenues.Buy"/> at the shop's class; SotSB <c>tpov_0079:0469</c>:
    /// <see cref="SotsbShop.Buy"/>, its purchase line); View, Take, Pool, Share, Appraise (<see cref="MoneyScreens"/>, the
    /// test seam <see cref="TradeContext.SubRoutine"/>), AMMO (<see cref="AmmoShop"/>, paid in gold), the member keys.
    /// </summary>
    public static ShopVenue ShopVenueOf(TradeContext t) => new()
    {
        Enter = () =>
        {
            Array.Clear(t.Pool);
            t.RosterDrawn();
        },
        Leave = t.RosterDrawn,
        PoolMoney = () => t.PoolHasMoney,
        Stock = () => StockRows(t),
        Buy = k => BuyRow(t, k),
        View = () => { if (!Seam(t, "VIEW")) CharacterView.Run(t, Venue.Shop); },
        Take = () => { if (!Seam(t, "TAKE")) MoneyScreens.Take(t, t.Sotsb); },
        Pool = () => { if (!Seam(t, "POOL")) MoneyScreens.Pool(t); },
        Share = () => { if (!Seam(t, "SHARE")) MoneyScreens.Share(t); },
        Appraise = () => { if (!Seam(t, "APPRAISE")) MoneyScreens.Appraise(t); },
        Ammo = AmmoVenueOf(t),
        Redraw = () =>
        {
            t.VenueRedrawn();
            t.RosterDrawn();
        },
        MemberKey = i =>
        {
            t.SelectMember(i);
            t.RosterDrawn(); // the pass's party list (0x745A / 0x5497), a member pick's pass too
        },
        MoneyLeft = t.Text[Msg.ShopMoneyLeft],
        GoBack = t.Text[Msg.ShopGoBack],
    };

    /// <summary>Buy's rows: the stock priced (a value 0 becomes 1) and named with its price by the game's rule.</summary>
    private static IReadOnlyList<string> StockRows(TradeContext t)
    {
        ShopRules.PriceStock(t.Treasure);
        int cls = t.CotabPriceClass;
        if (t.Sotsb)
            return [.. t.Treasure.Select(it => SotsbShop.ListRow(t.StoredItemName(it), SotsbShop.Price(SotsbShop.Value(it), cls)))];
        if (t.CokItemRules) // CoK's list tpov_004a:004e (steel prices by the class, a value 0 shown as 1)
            return [.. t.Treasure.Select(it => t.Dkk ? DkkShop.ListRow(t.StoredItemName(it), DkkShop.Price(it, cls)) : CotabVenues.ListRow(t.StoredItemName(it), CokShop.ListPrice(it, cls)))];
        if (t.Cotab)
            return [.. t.Treasure.Select(it => CotabVenues.ListRow(t.StoredItemName(it), CotabVenues.ListPrice(CotabVenues.Value(it), cls)))];
        return [.. t.Treasure.Select(it => PriceRow(t.StoredItemName(it), it))];
    }

    /// <summary>Buy of stock row <paramref name="k"/> by the current member: the line to show (not enough money,
    /// overloaded, SotSB's purchase line), or null.</summary>
    private static string? BuyRow(TradeContext t, int k)
    {
        if (t.Current is not { } c || k < 0 || k >= t.Treasure.Count)
            return null;
        var item = t.Treasure[k];
        int cls = t.CotabPriceClass;
        bool Carry(EclCharacter m, byte[] it)
        {
            t.Recalculate(m);
            return ShopRules.CanCarry(m, it, Carrying.StrengthAllowance(m));
        }
        if (t.Sotsb)
            return SotsbShop.Buy(c, t.Pool, item, SotsbShop.Price(SotsbShop.Value(item), cls), Carry, t.Recalculate) switch
            {
                SotsbShop.BuyResult.NotEnoughMoney => t.Text[Msg.ShopNoMoney],
                SotsbShop.BuyResult.CannotCarry => t.Text[Msg.ShopOverloaded],
                _ => (c.NameInText + SotsbShop.BoughtJoint(item) + t.ItemName(item)).ToUpperInvariant(),
            };
        if (t.CokItemRules) // CoK's Buy tpov_004a:0484 (carry check tpov_00a8:32b0, paid in steel)
            return CokShop.Buy(c, t.Pool, item, cls, it => CokShop.CanCarry(c, it, t.Recalculate), () => t.Recalculate(c), _ => { })
                switch
                {
                    CokShop.Bought.NoMoney => t.Text[Msg.ShopNoMoney],
                    CokShop.Bought.CannotCarry => t.Text[Msg.ShopOverloaded],
                    _ => (c.NameInText + SotsbShop.BoughtJoint(item) + t.ItemName(item)).ToUpperInvariant(), // :0462 / :0469
                };
        if (t.Cotab)
            return CotabVenues.Buy(c, t.Pool, item, CotabVenues.BuyPrice(CotabVenues.Value(item), cls), Carry, t.Recalculate) switch
            {
                CotabVenues.BuyResult.NotEnoughMoney => t.Text[Msg.ShopNoMoney],
                CotabVenues.BuyResult.CannotCarry => t.Text[Msg.ShopOverloaded],
                _ => null,
            };
        // The copy step 0x6F0D runs START 0x1758 before the carry test and after the copy, then the price is paid with no
        // recalculation: the weight keeps the old coins (DOSBox s11: until the items screen is drawn again).
        return ShopRules.Buy(c, t.Pool, item, Carrying.StrengthAllowance(c), t.Recalculate) switch
        {
            ShopRules.BuyResult.NotEnoughMoney => t.Text[Msg.ShopNoMoney],
            ShopRules.BuyResult.CannotCarry => t.Text[Msg.ShopOverloaded],
            _ => null,
        };
    }

    /// <summary>
    /// AMMO for PoR, Curse and SotSB (<see cref="AmmoShop"/>): the current member's ammunition stacks, paid in gold by the
    /// member, the pool making up the rest (PoR and SotSB <see cref="Money.Pay"/>, Curse <see cref="CotabVenues.PayGold"/>);
    /// CoK's in steel, the member or else the pool (<see cref="CokShop.Pay"/>), as its shop's Buy.
    /// </summary>
    public static AmmoVenue AmmoVenueOf(TradeContext t) => new()
    {
        Rows = () => t.Current is { } c ? [.. AmmoShop.Listed(c).Select(it => AmmoShop.Row(t.StoredItemName(it), it))] : [],
        Buy = (k, choice) =>
        {
            if (t.Current is not { } c || AmmoShop.Listed(c) is not { } stacks || k >= stacks.Count)
                return "";
            var outcome = AmmoShop.Buy(stacks[k], choice, price => price <= ushort.MaxValue && (t.CokItemRules
                ? CokShop.Pay(c, t.Pool, (ushort)price) != CokShop.Payer.None
                : (t.Cotab
                ? CotabVenues.PayGold(c, t.Pool, (ushort)price)
                : Money.Pay(c, t.Pool, (ushort)price, wideCharacterTotal: false)) != Money.Payer.None));
            return AmmoShop.Said(c.NameInText, choice, outcome).ToUpperInvariant();
        },
        NoWeapons = () => AmmoShop.NoWeapons(t.Current?.Name ?? "").ToUpperInvariant(),
    };

    /// <summary>
    /// A refusal on a list page (START 0x2233 through 00BA:1693): the text on row 24 in green over the page, its rows
    /// unlit as the list routine left them, for the game-speed pause, then the page again (DOSBox-X s46: Buy of a cloak
    /// without the money, "NOT ENOUGH MONEY." under the shop's rows).
    /// </summary>
    public static void RowMessageOver(TradeContext t, ListRequest page, string text)
    {
        t.ShowPageAlone(page);
        CharacterView.RowMessage(t, text);
        t.ShowPageAlone(null);
    }

    /// <summary>
    /// A stock row (0x6D04): 30 spaces, the value right-aligned in them, then the name copied over from the first
    /// character and the length set to 30, so a name of 30 characters or more hides the value (DOSBox-X s46: the
    /// cleric scroll's 29 letters and the naming routine's closing space cover it, the row shows the name alone).
    /// Under every art: the Amiga's copy has no bound and runs a longer name on into the value's digits
    /// (<see cref="AmigaPriceRow"/>), an original bug fixed (s72).
    /// </summary>
    public static string PriceRow(string name, byte[] item)
    {
        string v = ((ushort)(item[0x3A] | item[0x3B] << 8)).ToString(CultureInfo.InvariantCulture);
        var row = v.PadLeft(PriceField).ToCharArray();
        for (int i = 0; i < name.Length && i < PriceField; i++)
            row[i] = name[i];
        return new string(row);
    }

    private const int PriceField = 30;

    // ---- Temple (0x5280) -------------------------------------------------------------------------------------------

    /// <summary>
    /// The temple: the shell's temple HEAL VIEW REPAIR EXIT (<see cref="ShellTemple"/>, backlog step 18b merge step 8) on
    /// the game's rules (<see cref="TempleVenueOf"/>).
    /// </summary>
    public static void Temple(TradeContext t) => Temple(t, null);

    /// <summary>The temple with VAULT on its line (<paramref name="vault"/>, null: none).</summary>
    public static void Temple(TradeContext t, Action? vault) => ShellTemple.Run(t.Dialog, TempleVenueOf(t) with { Vault = vault });

    /// <summary>
    /// The temple's rules for PoR, Curse and SotSB: the pool cleared on entry (0x5280); the heal list's names (the game's
    /// table, else ours) and each entry on the current member (PoR <see cref="Heal"/> 0x4F4E, Curse
    /// <see cref="CotabVenues.Run"/>, SotSB <see cref="SotsbTemple.Run"/>, free); REPAIR, the 1992 temple's
    /// (<see cref="GoldBox.Core.Shell.Rules1992.RepairRule.Totsf"/>: <see cref="TempleRules.Repair"/>,
    /// <see cref="CotabVenues.Repair"/>, <see cref="SotsbTemple.Repair"/>).
    /// </summary>
    public static TempleVenue TempleVenueOf(TradeContext t)
    {
        var all = t.Sotsb
            ? (t.TempleNames is { Count: SotsbTemple.Rows } own ? own : SotsbCures)
            : t.Dkk ? DkkCureNames(t)
            : t.TempleNames ?? (t.Cotab ? CotabCures : OurCures);
        var names = all.Select(n => n.ToUpperInvariant()).ToList();
        int entries = t.Sotsb ? SotsbTemple.Rows - 1 : t.Dkk ? DkkTemple.Rows : t.Cotab ? CotabVenues.HealRows : 9; // PoR's 10th row leaves
        var rule = GoldBox.Core.Shell.Rules1992.RepairRule.Totsf;
        return new TempleVenue
        {
            Enter = () =>
            {
                Array.Clear(t.Pool);
                t.RosterDrawn();
            },
            Leave = t.RosterDrawn,
            Cures = () => [.. names.Take(entries)],
            HealTitle = () => t.Current is { } c ? c.NameInText.ToUpperInvariant() + t.Text[Msg.HowCanWeHelp] : null,
            Heal = i =>
            {
                if (t.Current is not { } c || Seam(t, "CURE", i))
                    return;
                string who = c.NameInText.ToUpperInvariant();
                if (t.Sotsb)
                    new SotsbTemple(t.Random, new SotsbTempleScreen(t)) { ClassLevels = t.Effects?.SotsbClassLevels }.Run((SotsbTemple.Cure)i, c);
                else if (t.Dkk)
                    DkkHeal(t, c, i);
                else if (t.CokItemRules) // CoK's kit: its own temple tpov_0044 on CoK's record (VenueScreens.Cok.cs)
                    CokHeal(t, c, names, who, i);
                else if (t.Cotab)
                    CotabHeal(t, c, names, who, i);
                else
                    Heal(t, c, names, who, i);
            },
            View = () => { if (!Seam(t, "VIEW")) CharacterView.Run(t, Venue.Shop); },
            Repair = () =>
            {
                if (Seam(t, "REPAIR"))
                    return;
                var party = t.Party.Members;
                if (t.Sotsb)
                    new SotsbTemple(t.Random, new SotsbTempleScreen(t)) { ClassLevels = t.Effects?.SotsbClassLevels }.Repair(party, rule);
                else if (t.Dkk)
                    DkkRepair(t, rule);
                else if (t.CokItemRules) // CoK's kit: its own entries on CoK's record (VenueScreens.Cok.cs)
                    CokRepair(t, names, rule);
                else if (t.Cotab && t.Effects is { } fx)
                    new CotabVenues(fx, t.Random, new CotabTempleScreen(t, names, ""), t.CotabClassLevels).Repair(party, rule);
                else if (!t.Cotab)
                    TempleRules.Repair(party, rule, t.Random, t.Effects, (who2, e) =>
                    {
                        if (CombatText.SpellMessage(e) is { } m)
                        {
                            string text = t.CombatTexts[m.Text];
                            MemberMessage(t, who2, who2.Name.ToUpperInvariant(), text.Length > 40 ? text[..40] : text, pause: true);
                        }
                    }, t.Training);
            },
            Redraw = () =>
            {
                t.VenueRedrawn();
                t.RosterDrawn();
            },
            MemberKey = i =>
            {
                t.SelectMember(i);
                t.RosterDrawn(); // the pass's party list (0x745A / 0x5497), a member pick's pass too
            },
        };
    }

    /// <summary>Our names for the heal list when the program's table is not found.</summary>
    private static readonly string[] OurCures =
        ["BLINDNESS", "SICKNESS", "LIGHT WOUNDS", "SERIOUS WOUNDS", "CRITICAL WOUNDS", "POISON", "RAISE", "CURSE",
         "STONE", "LEAVE"];

    /// <summary>Our names for Curse's heal list when the module carries no names (the Client's fallback; the program's table is DS:00BD + 41·k).</summary>
    private static readonly string[] CotabCures =
        ["BLINDNESS", "SICKNESS", "LIGHT WOUNDS", "SERIOUS WOUNDS", "CRITICAL WOUNDS", "HEAL", "POISON", "RAISE", "CURSE",
         "STONE"];

    /// <summary>
    /// One of Curse's heal entries (<c>tpov_0042:027e</c> … <c>:0a62</c>) through <see cref="CotabVenues.Run"/>, its calls
    /// drawn as PoR's (the same texts and boxes, <see cref="Heal"/>).
    /// </summary>
    private static void CotabHeal(TradeContext t, EclCharacter c, List<string> names, string who, int i)
    {
        if (t.Effects is not { } fx)
            return;
        new CotabVenues(fx, t.Random, new CotabTempleScreen(t, names, who), t.CotabClassLevels)
            .Run((CotabVenues.Cure)i, c, t.Pool);
    }

    /// <summary>The Client's side of <see cref="ICotabTempleCalls"/>.</summary>
    private sealed class CotabTempleScreen(TradeContext t, List<string> names, string who) : ICotabTempleCalls
    {
        public void MemberMessage(EclCharacter c, CotabVenues.Said text, CotabVenues.Cure cure, int row, bool pause)
        {
            string? s = text switch
            {
                CotabVenues.Said.Cured => t.Text[Msg.IsCured],
                CotabVenues.Said.EffectRemoved => CombatText.SpellMessage(EffectEvent.SpellEffectRemoved) is { } m ? t.CombatTexts[m.Text] : null,
                _ => CotabAbsent(cure) is { } a ? t.Text[a] : null,
            };
            if (s is not null)
                VenueScreens.MemberMessage(t, c, c.Name.ToUpperInvariant(), (s.Length > 40 ? s[..40] : s).ToUpperInvariant(), pause);
        }

        public bool YesNo(CotabVenues.Asked question, CotabVenues.Cure cure) => question == CotabVenues.Asked.CureAnyway
            ? t.Dialog.YesNo(t.Text[Msg.CureAnyway])
            : t.Dialog.YesNo(t.Text[Msg.PayForCure], colours: PayColours);

        public void ClearBox() =>
            t.Dialog.Text.ClearRect(TextWindow.Left, TextWindow.Top + 1, TextWindow.Right, TextWindow.Bottom);

        public void PriceText(CotabVenues.Cure cure, ushort price) =>
            t.Dialog.Show(GameText.Cat(names[(int)cure] + t.Text[Msg.WillOnlyCost], price) + t.Text[Msg.GoldPieces]);

        public void NoMoney() => CharacterView.RowMessage(t, t.Text[Msg.TempleNoMoney]);

        public void SpellMessage(EclCharacter c, EffectEvent e)
        {
            if (CombatText.SpellMessage(e) is { } m)
            {
                string text = t.CombatTexts[m.Text];
                VenueScreens.MemberMessage(t, c, c.Name.ToUpperInvariant(), text.Length > 40 ? text[..40] : text, pause: true);
            }
        }
    }

    private static Msg? CotabAbsent(CotabVenues.Cure cure) => cure switch
    {
        CotabVenues.Cure.Blindness => Msg.NotBlind,
        CotabVenues.Cure.Disease => Msg.NotDiseased,
        CotabVenues.Cure.Poison => Msg.NotPoisoned,
        CotabVenues.Cure.RaiseDead => Msg.NotDead,
        CotabVenues.Cure.RemoveCurse => Msg.NotCursed,
        CotabVenues.Cure.StoneToFlesh => Msg.NotStoned,
        _ => null,
    };

    private static Msg? Absent(TempleRules.Cure cure) => cure switch
    {
        TempleRules.Cure.Blindness => Msg.NotBlind,
        TempleRules.Cure.Disease => Msg.NotDiseased,
        TempleRules.Cure.Poison => Msg.NotPoisoned,
        TempleRules.Cure.RaiseDead => Msg.NotDead,
        TempleRules.Cure.RemoveCurse => Msg.NotCursed,
        TempleRules.Cure.StoneToFlesh => Msg.NotStoned,
        _ => null,
    };

    /// <summary>The pay question's word colours (0x4636 → 0x3C5:0x39 at 0x46CE with 13, 15, 10: words white, lit and hotkeys green).</summary>
    public static readonly (byte Words, byte Lit) PayColours = (15, 10);

    /// <summary>
    /// One PoR heal entry (0x4F4E's rows): absent condition → "cure anyway?" (0x458A); then the price question (0x4636)
    /// and payment (character, else pool, else "not enough money"); after payment the "cured" text and the effect
    /// (<see cref="TempleRules.Apply"/>).
    /// </summary>
    internal static void Heal(TradeContext t, EclCharacter c, List<string> names, string who, int i)
    {
        var cure = (TempleRules.Cure)i;
        var d = t.Dialog;
        if (!TempleRules.Applies(cure, c) && Absent(cure) is { } absent)
        {
            // 0x458A: START 0x16EC(member, text, 0, no pause) outside a fight: (1, 17)–(38, 22) cleared, the name at
            // (1, 18) in its colour, the text word-wrapped from (1, 19) in green (DOSBox-X s46: "THRENDER GRONE" cyan on
            // row 18, "IS NOT BLIND." on row 19), then the question (13, 10, 15).
            MemberMessage(t, c, who, t.Text[absent].ToUpperInvariant(), pause: false);
            if (!d.YesNo(t.Text[Msg.CureAnyway]))
                return;
        }
        ushort price = TempleRules.Price(cure);
        d.Show(GameText.Cat(names[i] + t.Text[Msg.WillOnlyCost], price) + t.Text[Msg.GoldPieces]);
        if (!d.YesNo(t.Text[Msg.PayForCure], colours: PayColours))
            return;
        if (Money.Pay(c, t.Pool, price, wideCharacterTotal: false) == Money.Payer.None)
        {
            // 0x475A: START 0x1693, row 24 (Amiga hunk 25 +0x3AE2 → hunk 13 +0x4928), the price text left in the box
            // (FS-UAE s47); the Client had typed it into the box and waited for a key.
            CharacterView.RowMessage(t, t.Text[Msg.TempleNoMoney]);
            return;
        }
        // 0x476B: START 0x17E3 blanks (1, 18)–(38, 22) (Amiga hunk 13 +0x4A8C), then 0x16EC(member, "is cured.", 0, 1):
        // the name on row 18, the text from row 19, the pause and the rows blanked (Amiga hunk 25 +0x3AF0–0x3B06).
        d.Text.ClearRect(TextWindow.Left, TextWindow.Top + 1, TextWindow.Right, TextWindow.Bottom);
        MemberMessage(t, c, who, t.Text[Msg.IsCured], pause: true);
        // Cure 7's spell routine 0x29558 says its own texts (s60): 0x2BF6B's START 0x16EC(member, text, 10, 1) and
        // 0x29558's START 0x2B8B(member, text, 1), whose out-of-fight branch is START 0x16EC with the pause too (the
        // text cut to 40 characters first, 0x2B9B); outside a fight 0x16EC ignores the row.
        TempleRules.Apply(cure, c, t.Random, t.Effects, (who2, e) =>
        {
            if (CombatText.SpellMessage(e) is { } m)
            {
                string text = t.CombatTexts[m.Text];
                MemberMessage(t, who2, who2.Name.ToUpperInvariant(), text.Length > 40 ? text[..40] : text, pause: true);
            }
        }, t.Training);
    }

    /// <summary>
    /// START 0x16EC(member, text, 0, pause) outside a fight (Amiga hunk 13 +0x4970): (1, 17)–(38, 22) cleared, the name at
    /// (1, 18) in its colour, the text word-wrapped from (1, 19) in green; with the pause, the game-speed wait (DOS
    /// PauseOnly, 225 ms a step; Amiga hunk 25 +0xD7A, 100 ms) and (1, 18)–(38, 22) blanked (START 0x2383; hunk 13 +0x4A8C).
    /// </summary>
    private static void MemberMessage(TradeContext t, EclCharacter c, string who, string text, bool pause)
    {
        var w = t.Dialog.Text;
        w.ClearRect(TextWindow.Left, TextWindow.Top, TextWindow.Right, TextWindow.Bottom);
        w.Put(TextWindow.Top + 1, TextWindow.Left, who, CombatChooser.NameColour(c));
        w.PrintIn(TextWindow.Left, TextWindow.Top + 2, TextWindow.Right, TextWindow.Bottom, text, true, TextWindow.ScriptColour);
        if (!pause)
            return;
        int speed = t.Memory?.GameSpeed ?? 0; // a venue always has a game (ClientPlayer sets Memory)
        if (ShellTiming.Message(speed) is { Ticks: > 0 } wait)
            t.Dialog.Ask(new DelayRequest(wait));
        w.ClearRect(TextWindow.Left, TextWindow.Top + 1, TextWindow.Right, TextWindow.Bottom);
    }

    // ---- After combat (0x6866, 0x5E94, 0x644B) ---------------------------------------------------------------------

    /// <summary>
    /// The loot part of the after-combat step: the NPCs' share window (when any took a share), the summary (0x5E94),
    /// then the loot menu (0x644B).
    /// </summary>
    public static void Loot(TradeContext t, AfterCombatOutcome outcome, bool duel, IReadOnlyList<EclCharacter> npcsTakingShare)
    {
        var d = t.Dialog;
        if (npcsTakingShare.Count > 0)
        {
            // 0x695E (DOSBox-X s22): a full-screen window (START 03F1:02E8 with 1, 1, 38, 22, empty title); each NPC
            // through the text routine in the box (5, 5 + 2k)–(34, 22), colour 10, cleared first; then the press-enter
            // text as a white menu of the menu routine (as after the summary). The text routine (START 0x77F8 at
            // 0x69F0, P s30) types while DS:4A00 is set: the value the fight began with, as 0x6BAF sets it only after
            // the loot step.
            var box = new TextWindow(1, 1, 38, 22);
            t.TypesInto(box);
            int k = 0;
            foreach (var npc in npcsTakingShare)
            {
                // Curse (tpov_0045:150e, the outcome carries the program's summary line): the name, the verb, his or her
                // by the record's sex (0: his), the end, in one string.
                string line = outcome.Summary is null
                    ? t.Text[Msg.TakesShare]
                    : t.Text[Msg.NpcHidesShare] + t.Text[npc[CreatureField.Gender] == 0 ? Msg.NpcHis : Msg.NpcHer] + t.Text[Msg.NpcShareEnd];
                box.PrintIn(5, 5 + k, 34, 22, npc.NameInText.ToUpperInvariant() + line, clear: true, colour: 10);
                k += 2;
            }
            t.ShowWindow(box.WindowLines());
            d.MenuKey(t.Text[Msg.ShareContinue], t.Text.Original(Msg.ShareContinue));
            t.ShowWindow(null);
        }
        Summary(t, outcome, duel);
        // SotSB's step runs its loot menu tpov_0072:0fb0 (Death Knights' tpov_003b:0eed, Gateway's tpov_004d:122b) only with money or items left (DS:59C2 / 59C3)
        if (!(t.Sotsb || t.Dkk || outcome.NothingFoundLine) || t.PoolHasMoney || t.Treasure.Count > 0)
            LootMenu(t);
    }

    /// <summary>
    /// The summary screen (0x5E94, program read s12, rows s21): a full-screen window (START 03F1:02E8 with 1, 1, 38, 22),
    /// then in colour 10 at column 1: the result on row 3, the experience line (the text and the share) on row 5, the
    /// "experience points" text on row 7; then the press-enter words as a white menu (0x6071). The result: when a
    /// hostile creature that did not flee was in the list (DS:443A) or in a duel (DS:84D4): the duel lost (no winner,
    /// DS:84DA = 0) or won, else the party won; otherwise the party fled (DS:443B) or found treasure (no monsters).
    /// The experience line names the duelist in a duel, else each character. DOSBox-X s21: the slums' kobolds.
    /// Every line is a fixed-cell string (START 0709:0626 = 0x76B6, glyph by glyph with no DS:4A00 test) and the key
    /// is the menu routine's (P s30), so the summary never types.
    /// </summary>
    public static void Summary(TradeContext t, AfterCombatOutcome outcome, bool duel)
    {
        var d = t.Dialog;
        d.Text.Clear();
        if (outcome.SotsbSummary)
        {
            SotsbSummary(t, outcome);
            return;
        }
        Msg result = outcome.HostileFound || duel
            ? duel ? (outcome.Won ? Msg.WonDuel : Msg.LostDuel) : Msg.PartyWon
            : outcome.PartyFled ? Msg.PartyFled : Msg.FoundTreasure;
        // 0x5E94: after the fled and the lost-duel lines the program sets its share argument to 0 before the
        // number is written (run under emulation, SummaryProgramTests; combat-format.md "After combat").
        int share = result is Msg.PartyFled or Msg.LostDuel ? 0 : outcome.ExperienceShare;
        // Curse (tpov_0045:0abc, AfterCombat.CotabSummary): the program's own pick, the lost line also outside a duel
        // ($7EE6 set and no winner), and the share it shows (0 after the fled and lost lines).
        if (outcome.Summary is { } picked)
        {
            result = picked switch
            {
                AfterCombatSummary.FoundTreasure => Msg.FoundTreasure,
                AfterCombatSummary.PartyWon => Msg.PartyWon,
                AfterCombatSummary.WonDuel => Msg.WonDuel,
                AfterCombatSummary.Lost => Msg.LostDuel,
                _ => Msg.PartyFled,
            };
            share = outcome.ExperienceShare;
        }
        // CoK (tpov_0047:0b23, AfterCombat.CokSummary): with $4CF5 set no experience lines, and in place of the
        // found-treasure line the bank's two lines on rows 5 and 7 (CokTextCatalog.Overlay).
        var lines = new List<WindowLine>();
        if (outcome.Summary != AfterCombatSummary.BankFee)
            lines.Add(new WindowLine(1, 3, t.Text[result]));
        else
        {
            lines.Add(new WindowLine(1, 5, t.Text[Msg.CokBankWithdrawal]));
            lines.Add(new WindowLine(1, 7, t.Text[Msg.CokBankFee]));
        }
        if (outcome.ExperienceShown)
        {
            lines.Add(new WindowLine(1, 5, GameText.Cat(t.Text[duel ? Msg.DuelistReceives : Msg.EachReceives], share)));
            lines.Add(new WindowLine(1, 7, t.Text[Msg.ExperiencePoints]));
        }
        if (outcome.TreasureLine) // Death Knights' row 10, after the fled line emptied the pool
            lines.Add(new WindowLine(1, 10, t.Text[t.PoolHasMoney || t.Treasure.Count > 0 ? Msg.FoundTreasure : Msg.DkkNoTreasure]));
        if (outcome.NothingFoundLine && !t.PoolHasMoney && t.Treasure.Count == 0)
            lines.Add(new WindowLine(1, 9, t.Text[Msg.GtsfNoTreasure]));
        t.ShowWindow(lines);
        d.MenuKey(t.Text[Msg.PressEnter], t.Text.Original(Msg.PressEnter));
        t.ShowWindow(null);
        // The loot menu then redraws the screen for DS:49F3 = 6 (START 0x3379): the text window starts empty.
        d.Text.Clear();
    }

    /// <summary>
    /// The loot menu after a fight: the shell's Treasure (<see cref="ShellTreasure"/>, backlog step 18b merge step 7) on the
    /// game's rules (<see cref="TreasureRulesOf"/>).
    /// </summary>
    public static void LootMenu(TradeContext t) => ShellTreasure.Run(t.Dialog, TreasureRulesOf(t));

    /// <summary>
    /// The treasure's rules for PoR, Curse and SotSB: the pool (<see cref="TradeContext.Pool"/>, the treasure list), the
    /// stored item names, Detect's spell (<see cref="LootRules.DetectSpell"/>: PoR 0x64A6, Curse <c>tpov_0045:10c3</c>, SotSB
    /// <c>tpov_0072:0fb0</c>) and its cast (<see cref="TradeContext.LootDetect"/>), View, Pool, Share and the coin take
    /// (<see cref="MoneyScreens"/>), the copy step (<see cref="ShopRules.GiveCopy"/>, 0x6F0D; refused: overloaded), the
    /// venue's redraw and party list, the member keys (<see cref="TradeContext.SelectMember"/>).
    /// </summary>
    public static TreasureRules TreasureRulesOf(TradeContext t) => new()
    {
        Money = () => t.PoolHasMoney,
        ItemCount = () => t.Treasure.Count,
        ItemNames = () => [.. t.Treasure.Select(t.StoredItemName)],
        DetectSpell = () => LootRules.DetectSpell(t.Current, t.Treasure.Count > 0),
        View = () => CharacterView.Run(t, Venue.Loot),
        Pool = () => MoneyScreens.Pool(t),
        Share = () => MoneyScreens.Share(t),
        Detect = spell =>
        {
            if (t.LootDetect is { } detect)
                detect(spell);
            else
                t.Dialog.Say("CASTING NEEDS THE SPELL TABLE.", colour: 14);
        },
        TakeMoney = () => MoneyScreens.Take(t, t.Sotsb),
        TakeItem = k =>
        {
            if (t.Current is not { } c)
                return "";
            var item = t.Treasure[k];
            // CoK: the after-combat Take loop tpov_0047:0ec5 gives through tpov_004a:034c (its own carry check)
            if (t.CokItemRules ? !CokShop.GiveCopy(c, item, it => CokShop.CanCarry(c, it, t.Recalculate), () => t.Recalculate(c))
                : !ShopRules.GiveCopy(c, item, Carrying.StrengthAllowance(c), t.Recalculate))
                return t.Text[Msg.ShopOverloaded];
            t.Treasure.RemoveAt(k);
            return null;
        },
        Redraw = t.VenueRedrawn,
        PartyList = t.RosterDrawn,
        MemberKey = i => t.SelectMember(i),
        TreasureLeft = t.Text[Msg.TreasureLeft],
        ClaimIt = t.Text[Msg.ClaimTreasure],
    };

    // ---- Camp (0x196A0) --------------------------------------------------------------------------------------------

    /// <summary>
    /// The camp menu (DS:49F3 = 2): Save, View, Magic, Rest, Alter, Exit from the program's line (<see cref="CampScreens"/>).
    /// Returns whether a rest was interrupted (the area loop then runs vector 3).
    /// </summary>
    public static bool Camp(CampContext c) => CampScreens.Camp(c);
}
