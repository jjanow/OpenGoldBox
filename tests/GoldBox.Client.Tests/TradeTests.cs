using GoldBox.Core.Shell;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>
/// View's Trade (the Items page's 0x2276E, View's money 0x23190; docs/re/camp.md "Trade"): START 0x3379 before the
/// member pick, the pick's prompt and its start on DS:471A, the overloaded refusals on row 24, the item and coin moves,
/// and the money Trade's loop. Our wordings (no game files).
/// </summary>
public class TradeTests
{
    private sealed class Rig
    {
        public readonly List<object> Seen = [];
        public readonly Queue<object?> Answers = new();
        public readonly EclParty Party = new();
        public int Redraws;
        public readonly List<EclCharacter?> Lit = [];
        public TradeContext T = null!;
        public readonly Queue<int> ViewAnswers = new();
        public readonly Queue<ItemsEntry> ItemsAnswers = new();
        public readonly Queue<(int Kind, ushort Amount)?> CoinAnswers = new();
        public readonly List<CoinTexts?> CoinWords = [];
        public readonly List<EclCharacter> ViewPages = [];
        public readonly List<ViewEntry[]> ViewMenus = [];
        /// <summary>Each View page's encumbrance and damage dice as they were when it was drawn.</summary>
        public readonly List<(ushort Weight, byte Dice, byte Sides)> ViewShown = [];

        public Rig(params EclCharacter[] members) : this(null, members)
        {
        }

        public Rig(BaseItemTable? items, params EclCharacter[] members) : this(false, items, members)
        {
        }

        public Rig(bool cotab, BaseItemTable? items, params EclCharacter[] members)
        {
            Party.Members.AddRange(members);
            Party.CurrentIndex = 0;
            var w = new TextWindow();
            T = new TradeContext
            {
                Dialog = new Dialog(r =>
                {
                    switch (r)
                    {
                        case ChoiceRequest ch:
                            Seen.Add(("pick", ch.MenuPrompt));
                            return Answers.Dequeue();
                        case DelayRequest d:
                            Seen.Add(("pause", d.BottomLine?.Text));
                            return null;
                        case KeyRequest when cotab:
                            Seen.Add(("key", w.ToString()));
                            return null;
                        default:
                            throw new InvalidOperationException($"unexpected {r}");
                    }
                }, w),
                Text = new GameText(),
                Cotab = cotab,
                Party = Party,
                Pool = new uint[7],
                Treasure = [],
                Random = _ => 0,
                ItemTypes = items,
                Memory = new EclMemory { GameSpeed = 2 },
                InterfaceRedraw = () => Redraws++,
                RosterDrawnLit = who => Lit.Add(who),
                ViewPage = (c, entries) =>
                {
                    ViewPages.Add(c);
                    ViewMenus.Add([.. entries.Select(w => w == "DEPOSIT" ? ViewEntry.Drop : Enum.GetValues<ViewEntry>().First(e => ShellView.Word(e) == w))]);
                    ViewShown.Add((c.Word(Money.Weight), c[0x115], c[0x117]));
                    return ViewAnswers.Count > 0 ? entries.ToList().IndexOf(ShellView.Word((ViewEntry)ViewAnswers.Dequeue())) : entries.Count - 1;
                },
                ItemsPage = (_, entries, row, _) => ItemsAnswers.Count > 0
                    ? new ListAnswer(entries.ToList().IndexOf(ShellItems.Word(ItemsAnswers.Dequeue())), 0)
                    : new ListAnswer(entries.Count, 0),
                Coins = (c, kinds, words) =>
                {
                    CoinWords.Add(words);
                    return CoinAnswers.Dequeue();
                },
            };
        }
    }

    private static EclCharacter Member(string name, ushort gold = 0)
    {
        var c = new EclCharacter { Name = name };
        c.SetWord(Money.Gold, gold);
        return c;
    }

    private static byte[] Item(byte tag, ushort weight = 10)
    {
        var r = new byte[EclCharacter.ItemRecordSize];
        r[0x2F] = tag;
        r[0x37] = (byte)weight;
        r[0x38] = (byte)(weight >> 8);
        return r;
    }

    [Fact]
    public void An_item_goes_to_the_member_picked_after_the_redraw()
    {
        var (a, b, c) = (Member("ANNA"), Member("BRAN"), Member("CARA"));
        a.Items.AddRange([Item(1), Item(2)]);
        var rig = new Rig(a, b, c);
        rig.ItemsAnswers.Enqueue(ItemsEntry.Trade);
        rig.Answers.Enqueue(ChoiceRequest.NextMember);       // End: from ANNA (DS:471A, the viewed member) to BRAN
        rig.Answers.Enqueue(0);                              // Select
        rig.T.TradeTarget = a;
        CharacterView.Items(rig.T, Venue.Explore);
        Assert.Equal(1, rig.Redraws);                        // START 0x3379 before the pick
        Assert.Equal([a, b], rig.Lit);                       // the list lit on DS:471A, then on the next member
        Assert.Equal(("pick", new GameText()[Msg.TradeWithWhom].TrimEnd()), rig.Seen[0]);
        Assert.Equal([2], a.Items.Select(i => i[0x2F]));     // the lit row (0) went
        Assert.Equal([1], b.Items.Select(i => i[0x2F]));
        Assert.Same(b, rig.T.TradeTarget);                   // DS:471A := the pick
        Assert.Equal(10, b.Word(Money.Weight));              // the pick recalculated
    }

    [Fact]
    public void A_full_member_refuses_the_item_on_row_24_and_exit_keeps_it()
    {
        var (a, b) = (Member("ANNA"), Member("BRAN"));
        a.Items.Add(Item(1));
        for (int i = 0; i < 16; i++)
            b.Items.Add(Item(9, 0));
        var rig = new Rig(a, b);
        rig.T.TradeTarget = a;
        rig.ItemsAnswers.Enqueue(ItemsEntry.Trade);
        rig.Answers.Enqueue(ChoiceRequest.NextMember);
        rig.Answers.Enqueue(0);
        rig.ItemsAnswers.Enqueue(ItemsEntry.Trade);
        rig.Answers.Enqueue(1);                              // Exit: nobody, nothing moves, DS:471A kept
        CharacterView.Items(rig.T, Venue.Camp);
        Assert.Contains(("pause", (string?)new GameText()[Msg.TradeOverloaded]), rig.Seen);
        Assert.Single(a.Items);
        Assert.Equal(16, b.Items.Count);
        Assert.Same(b, rig.T.TradeTarget);                   // set before the carry test
        Assert.Equal(b, rig.Lit[2]);                         // the second Trade's pick starts on the last one
        Assert.Equal(2, rig.Redraws);
    }

    /// <summary>An ITEMS table with type 5 a one-handed weapon (base slot 0) of 1d8.</summary>
    private static BaseItemTable Weapons()
    {
        var t = new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]);
        for (int k = 0; k < BaseItemTable.Count; k++)
            t.Set(k, BaseItemTable.Slot, 14); // nothing readied counts as a weapon
        t.Set(5, BaseItemTable.Slot, FightRules.SlotWeapon);
        t.Set(5, 1, 1);
        t.Set(5, 9, 1);
        t.Set(5, 10, 8);
        return t;
    }

    private static EclCharacter Fighter(string name)
    {
        var c = Member(name);
        c[0xA3] = 1; // natural attack 1d2
        c[0xA5] = 2;
        // a weapon's 1d8 left from before it was unreadied (the derived bytes keep it until START 0x1758)
        c[0x115] = 1;
        c[0x117] = 8;
        return c;
    }

    [Fact]
    public void After_an_item_trade_giver_and_pick_are_recalculated_in_full()
    {
        // 0x2276E recalculates the pick (0x237A1 in the carry test, 0x2280B after the move) and the Items loop the giver
        // (0x224AF, DS:5D92) after every command: START 0x1758, so the traded weapon's dice leave both damage lines.
        var (a, b) = (Fighter("ANNA"), Fighter("BRAN"));
        var sword = Item(1);
        sword[0x2E] = 5;
        a.Items.Add(sword);
        var rig = new Rig(Weapons(), a, b);
        rig.ItemsAnswers.Enqueue(ItemsEntry.Trade);
        rig.Answers.Enqueue(ChoiceRequest.NextMember);
        rig.Answers.Enqueue(0);
        rig.T.TradeTarget = a;
        CharacterView.Items(rig.T, Venue.Camp);
        Assert.Empty(a.Items);
        Assert.Single(b.Items);
        Assert.Equal((1, 2), (a[0x115], a[0x117]));     // bare hands
        Assert.Equal((1, 2), (b[0x115], b[0x117]));     // the sword is not readied
        Assert.Equal(0, a[StatRecalc.ItemCount]);
        Assert.Equal(1, b[StatRecalc.ItemCount]);
        Assert.Equal(0, a.Word(Money.Weight));
        Assert.Equal(10, b.Word(Money.Weight));
    }

    [Fact]
    public void Views_page_recalculates_each_full_draw_but_not_after_drop()
    {
        // 0x21084 → 0x21642 → START 0x1758 on every full draw of the page (entry, and after I, S, T); not after Drop.
        // An edited save's weight word (DOSBox-X s42: 1058 on the page for a stored 538). The shell's page always shows
        // the record as it stands (merge step 9): after Drop the weight word Drop lowered (0x2568A), not the old page's.
        var a = Fighter("ANNA");
        a.SetWord(Money.Gold, 100);
        a.SetWord(Money.Weight, 538);
        a.Items.Add(Item(1)); // 10 coins' weight, so Items is offered
        var rig = new Rig(Weapons(), a);
        rig.ViewAnswers.Enqueue((int)ViewEntry.Drop);
        rig.CoinAnswers.Enqueue(((Money.Gold.Index - Money.Coins.Index) / 2, 40)); // 40 gold
        rig.CoinAnswers.Enqueue(null);
        rig.ViewAnswers.Enqueue((int)ViewEntry.Items);
        CharacterView.Run(rig.T, Venue.Camp);
        Assert.Equal((110, (byte)1, (byte)2), rig.ViewShown[0]);  // entry: weight and dice fresh
        Assert.Equal(70, rig.ViewShown[1].Weight);                // after Drop: 0x2568A took the 40 coins' weight off
        Assert.Equal(70, rig.ViewShown[2].Weight);                // after Items: drawn (and recalculated) again
        Assert.Equal(3, rig.ViewShown.Count);
    }

    [Fact]
    public void A_readied_item_is_refused_before_any_redraw()
    {
        var (a, b) = (Member("ANNA"), Member("BRAN"));
        var it = Item(1);
        it[0x34] = 1;
        a.Items.Add(it);
        var rig = new Rig(a, b);
        rig.ItemsAnswers.Enqueue(ItemsEntry.Trade);
        CharacterView.Items(rig.T, Venue.Explore);
        Assert.Equal(0, rig.Redraws);
        Assert.Equal(("pause", (string?)new GameText()[Msg.MustBeUnreadied]), rig.Seen.Single());
        Assert.Single(a.Items);
    }

    [Fact]
    public void Money_goes_until_the_coin_list_is_left_then_the_pick_asks_again()
    {
        var (a, b) = (Member("ANNA", gold: 300), Member("BRAN"));
        var rig = new Rig(a, b);
        rig.ViewAnswers.Enqueue((int)ViewEntry.Trade);
        rig.Answers.Enqueue(ChoiceRequest.NextMember);       // the pick starts on ANNA (View set DS:471A)
        rig.Answers.Enqueue(0);
        rig.CoinAnswers.Enqueue((3, 100));                   // 100 gold to BRAN
        rig.CoinAnswers.Enqueue((3, 500));                   // more than held: the input's maximum (200)
        rig.Answers.Enqueue(1);                              // never asked: ANNA has no money left
        CharacterView.Run(rig.T, Venue.Explore);
        Assert.Equal(0, a.Word(Money.Gold));
        Assert.Equal(300, b.Word(Money.Gold));
        Assert.Equal(1, rig.Redraws);
        Assert.All(rig.CoinWords, w => Assert.Equal(new GameText()[Msg.TradeSelectCoin], w!.Title));
        Assert.Equal(2, rig.ViewPages.Count);                 // T redraws View's page: the viewed member's
        Assert.All(rig.ViewPages, p => Assert.Same(a, p));
        Assert.Single(rig.Answers);
    }

    [Fact]
    public void Leaving_the_coin_list_after_a_transfer_redraws_and_asks_whom_again()
    {
        var (a, b) = (Member("ANNA", gold: 300), Member("BRAN"));
        b.SetWord(Money.Weight, 1450);                        // allowance 0: limit 1500
        var rig = new Rig(a, b);
        rig.ViewAnswers.Enqueue((int)ViewEntry.Trade);
        rig.Answers.Enqueue(ChoiceRequest.NextMember);
        rig.Answers.Enqueue(0);
        rig.CoinAnswers.Enqueue((3, 51));                     // refused: 1450 + 51 > 1500
        rig.CoinAnswers.Enqueue((3, 50));                     // goes
        rig.CoinAnswers.Enqueue((3, 50));                     // refused: BRAN's weight word went up (bug fixed, s42)
        rig.CoinAnswers.Enqueue(null);                        // Escape
        rig.Answers.Enqueue(0);                               // the pick again, on BRAN: Select
        rig.CoinAnswers.Enqueue(null);                        // Escape at once: the flag is still the transfer's (s64)
        rig.Answers.Enqueue(1);                               // the pick a third time: Exit ends Trade
        CharacterView.Run(rig.T, Venue.Explore);
        Assert.Contains(("pause", (string?)new GameText()[Msg.Overloaded]), rig.Seen);
        Assert.Equal(250, a.Word(Money.Gold));
        Assert.Equal(50, b.Word(Money.Gold));
        Assert.Equal(1500, b.Word(Money.Weight));
        Assert.Equal(3, rig.Redraws);
        Assert.Equal([a, b, b, b], rig.Lit);                  // the later picks start on BRAN (DS:471A)
    }

    private static EclCharacter CursePaladin(string name, byte hp = 10, byte maxHp = 20)
    {
        var c = new EclCharacter(null, 0x1A6, CreatureLayout.Cotab) { Name = name };
        c[CreatureField.Class] = 3;              // 0x75 = 3: paladin
        c[CreatureField.Levels + 3] = 4;         // paladin level 4: Heal restores 2 x 4
        c[CreatureField.CureDiseaseUses] = 1;    // +0x191: a cure left
        c[CreatureField.Hp] = hp;
        c[CreatureField.HpMax] = maxHp;
        c.SetWord(CreatureField.Money + 2 * 3, 50); // gold: Trade and Drop
        return c;
    }

    [Fact]
    public void Curse_view_offers_heal_and_cure_to_a_paladin_and_trade_comes_first()
    {
        // tpov_00af:0b70: no items, no spells, money, a paladin with no effect 0x8C and a cure left outside a fight:
        // Trade Drop Heal Cure Exit (the Client showed PoR's Trade Drop Exit).
        var rig = new Rig(true, null, CursePaladin("ANNA"));
        CharacterView.Run(rig.T, Venue.Camp);
        Assert.Equal([ViewEntry.Trade, ViewEntry.Drop, ViewEntry.Heal, ViewEntry.Cure, ViewEntry.Exit], rig.ViewMenus.Single());
    }

    /// <summary>Ours (<see cref="PorKnights"/>): a PoR paladin has both too, on PoR's record and with PoR's heal.</summary>
    [Fact]
    public void Pool_paladin_heals_and_cures_a_fighter_does_not()
    {
        static EclCharacter Make(int cls)
        {
            var c = new EclCharacter { Name = "BRAN" };
            c[CreatureField.Class] = (byte)cls;
            c[CreatureField.Levels + cls] = 4;
            c.Hp = 5;
            c.HpMax = 30;
            return c;
        }
        var fighter = new Rig(false, null, Make(2));
        CharacterView.Run(fighter.T, Venue.Camp);
        Assert.Equal([ViewEntry.Exit], fighter.ViewMenus.Single());
        var p = Make(3);
        EffectHandlers.AddEffect(p, 0x22, 600, 0, false); // Cause Disease
        var rig = new Rig(false, null, p);
        rig.ViewAnswers.Enqueue((int)ViewEntry.Heal);
        rig.Answers.Enqueue(0);
        rig.ViewAnswers.Enqueue((int)ViewEntry.Cure);
        rig.Answers.Enqueue(0);
        CharacterView.Run(rig.T, Venue.Camp);
        Assert.Equal(13, p.Hp);
        Assert.Equal([ViewEntry.Heal, ViewEntry.Cure, ViewEntry.Exit], rig.ViewMenus[0]);
        Assert.Equal([ViewEntry.Exit], rig.ViewMenus[^1]);
        Assert.Equal([FightItemScreens.HealedToday, FightItemScreens.CuredThisWeek], p.Effects.Select(e => e[0]));
    }

    [Fact]
    public void Curse_heal_restores_the_picked_member_and_leaves_effect_0x8C()
    {
        var a = CursePaladin("ANNA", hp: 5);
        var rig = new Rig(true, null, a);
        rig.ViewAnswers.Enqueue((int)ViewEntry.Heal);
        rig.Answers.Enqueue(0);                              // Select: the pick starts on the paladin herself
        CharacterView.Run(rig.T, Venue.Camp);
        Assert.Equal(13, a[CreatureField.Hp]);               // 5 + 2 x 4
        Assert.NotNull(EffectHandlers.FindEffect(a, FightItemScreens.HealedToday));
        // The page drawn again after Heal no longer offers it (once a day).
        Assert.DoesNotContain(ViewEntry.Heal, rig.ViewMenus[1]);
        Assert.Contains(ViewEntry.Cure, rig.ViewMenus[1]);
    }
}
