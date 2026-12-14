using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>The shop, temple, loot and camp screens driven with scripted answers (no window, no game files).</summary>
public class VenueTests
{
    /// <summary>
    /// The position line under the party list: PoR's shop, temple and loot redraw draw none (START 0x3379 cases 1
    /// and 6); Curse's mode 1 draws it (<c>tpov_00ed:2a29</c>, DOSBox-X s127: the shop's and the temple's menu on
    /// entry, after View and after Buy / Heal), its loot (mode 6) does not.
    /// </summary>
    [Theory]
    [InlineData(null, false, true)]
    [InlineData(null, true, true)]
    [InlineData(Venue.Camp, false, true)]
    [InlineData(Venue.Camp, true, true)]
    [InlineData(Venue.Shop, false, false)]
    [InlineData(Venue.Shop, true, true)]
    [InlineData(Venue.Loot, false, false)]
    [InlineData(Venue.Loot, true, false)]
    public void The_position_line_stays_on_Curses_shop_and_temple_menu(Venue? venue, bool cotab, bool shown) =>
        Assert.Equal(shown, GoldBox.Client.Screens.ExploreScreen.PositionLineShown(venue, cotab));

    /// <summary>Answers requests in order and keeps them for checks.</summary>
    private sealed class Script(params object?[] answers)
    {
        private readonly Queue<object?> _answers = new(answers);
        public List<PlayerRequest> Asked { get; } = [];
        public List<IReadOnlyList<WindowLine>> Windows { get; } = [];

        public object? Ask(PlayerRequest r)
        {
            Asked.Add(r);
            if (_answers.Count == 0)
                throw new InvalidOperationException($"no answer left for {r}");
            return _answers.Dequeue();
        }

        public int Left => _answers.Count;
    }

    private static EclCharacter Member(string name, ushort pp = 0, ushort gp = 0, byte str = 12)
    {
        var c = new EclCharacter { Name = name };
        c[0x10] = str;
        c.SetWord(Money.Platinum, pp);
        c.SetWord(Money.Gold, gp);
        c[0x10C] = 0;
        c[0x10D] = 1;
        Carrying.RecalculateWeight(c);
        return c;
    }

    private static byte[] Item(ushort value, ushort weight, byte type = 1)
    {
        var r = new byte[EclCharacter.ItemRecordSize];
        r[0x2E] = type;
        r[0x31] = 7;
        r[0x37] = (byte)weight; r[0x38] = (byte)(weight >> 8);
        r[0x3A] = (byte)value; r[0x3B] = (byte)(value >> 8);
        return r;
    }

    private static (TradeContext T, Script S) Context(Script s, EclParty party, List<byte[]>? treasure = null, uint[]? pool = null,
        Action? rosterDrawn = null, Func<EclCharacter, IReadOnlyList<ViewEntry>, int>? viewPage = null) =>
        (new TradeContext
        {
            Dialog = new Dialog(s.Ask, new TextWindow()),
            Text = new GameText(),
            Party = party,
            Pool = pool ?? new uint[7],
            Treasure = treasure ?? [],
            Random = n => n - 1,
            Word = w => w == 7 ? "SWORD" : null,
            ShowWindow = w => { if (w is not null) s.Windows.Add(w); },
            RosterDrawn = rosterDrawn ?? (() => { }),
            ViewPage = viewPage,
        }, s);

    private static TradeContext Ctx(Func<PlayerRequest, object?> ask, EclParty party, List<byte[]>? treasure = null,
        uint[]? pool = null, Action? redrawn = null) =>
        new()
        {
            Dialog = new Dialog(ask, new TextWindow()),
            Text = new GameText(),
            Party = party,
            Pool = pool ?? new uint[7],
            Treasure = treasure ?? [],
            Random = n => n - 1,
            Word = _ => null,
            ShowWindow = _ => { },
            RosterDrawn = () => { },
            VenueRedrawn = redrawn ?? (() => { }),
        };

    private static EclParty Party(params EclCharacter[] members)
    {
        var p = new EclParty();
        p.Members.AddRange(members);
        p.CurrentIndex = 0;
        return p;
    }

    [Fact]
    public void Buy_pays_after_the_copy_and_keeps_the_weight_of_the_old_coins()
    {
        var c = Member("ANNA", pp: 600);                 // 3000 gold
        var stock = new List<byte[]> { Item(2000, 10) };
        var (t, s) = Context(new Script(
            0,                          // BUY
            new ListAnswer(0, 0),       // buy the first item
            new ListAnswer(1, 0),       // leave the list
            4), Party(c), stock);       // EXIT (no money in the pool: BUY VIEW POOL APPRAISE EXIT)
        VenueScreens.Shop(t);
        Assert.Single(c.Items);
        Assert.Equal(200, c.Word(Money.Platinum));       // 1000 left = 200 pp
        Assert.Equal(610, c.Word(Money.Weight));         // recalculated in the copy, before the payment (DOSBox s11)
        Assert.Single(stock);                            // the stock keeps its item
        Assert.Equal(0, s.Left);
        var list = Assert.IsType<ListRequest>(s.Asked[1]);
        Assert.Equal("SWORD                     2000", list.Rows[0]);
    }

    [Fact]
    public void A_free_stock_item_costs_one_gold()
    {
        var stock = new List<byte[]> { Item(0, 1) };
        ShopRules.PriceStock(stock);
        Assert.Equal(1, stock[0][0x3A] | stock[0][0x3B] << 8);
    }

    [Fact]
    public void Leaving_with_money_in_the_pool_asks_to_go_back()
    {
        var c = Member("ANNA", pp: 600);
        var (t, s) = Context(new Script(
            2,                          // POOL
            6,                          // EXIT (money: BUY VIEW TAKE POOL SHARE APPRAISE EXIT)
            0,                          // go back? YES
            6,                          // EXIT
            1), Party(c));              // NO: leave
        VenueScreens.Shop(t);
        Assert.Equal(600u, t.Pool[Money.PoolPlatinum]);
        Assert.Equal(0, c.Word(Money.Platinum));
        Assert.Equal(0, s.Left);
        Assert.Equal(["BUY", "VIEW", "TAKE", "POOL", "SHARE", "APPRAISE", "EXIT"], Assert.IsType<ChoiceRequest>(s.Asked[1]).Items);
    }

    [Fact]
    public void Share_with_no_member_to_take_a_share_halts_the_program()
    {
        // The loot's pool with money and only an NPC in the party (0x84 = 0x81: not counted, 0x84 = 0 or 0xB3).
        var npc = Member("SKULLCRUSHER");
        npc[0x84] = 0x81;
        ProgramHaltException? seen = null;
        var s = new Script();
        var t = new TradeContext
        {
            Dialog = new Dialog(s.Ask, new TextWindow()),
            Text = new GameText(),
            Party = Party(npc),
            Pool = [0, 0, 0, 40, 0, 0, 0],
            Treasure = [],
            Random = n => n - 1,
            Halt = e => seen = e,
        };
        // Run-time error 200 (pool div 0): the original quits to DOS, so the menu never resumes.
        var e = Assert.Throws<ProgramHaltException>(() => MoneyScreens.Share(t));
        Assert.Same(e, seen);
        Assert.Equal(200, e.Code);
        Assert.Equal(40u, t.Pool[3]);                    // nothing has changed by then
        Assert.Equal(0, npc.Word(Money.Gold));
    }

    [Fact]
    public void The_client_shows_a_halt_then_quits()
    {
        using var runner = new ScriptRunner();
        var memory = new EclMemory();
        bool quit = false;
        var player = new ClientPlayer(runner, () => memory) { Quit = () => quit = true };
        var halt = new ProgramHaltException(200, "test");
        runner.Start(() => player.Halt(halt));
        Assert.IsType<KeyRequest>(runner.Pending);       // the message waits for a key
        Assert.Same(halt, player.Halted);
        Assert.False(quit);
        runner.Answer(null);
        Assert.True(quit);
        Assert.False(runner.Busy);
        Assert.Null(runner.Fault);
    }

    [Fact]
    public void The_shop_starts_with_an_empty_pool_and_switches_members()
    {
        var a = Member("ANNA");
        var b = Member("BORIS");
        var pool = new uint[] { 0, 0, 0, 0, 99, 0, 0 };
        var (t, s) = Context(new Script(ChoiceRequest.NextMember, ChoiceRequest.NextMember, TradeContext.MemberPick - 1, 4),
            Party(a, b), pool: pool);
        VenueScreens.Shop(t);
        Assert.Equal(new uint[7], pool);                 // 0x7212 zeroes the pool on entry
        Assert.Same(b, t.Current);                       // next, next (wraps to the head), then a click on BORIS
        var menu = Assert.IsType<ChoiceRequest>(s.Asked[0]);
        Assert.True(menu.PartySelect);
        Assert.Equal("GO", menu.MemberLetters);
    }

    [Fact]
    public void Sotsbs_member_pick_moves_on_down_and_up()
    {
        // tpov_0151:36a2 (sotsb13 s171): Down / Up (0x50 / 0x48) the next / previous member; Home / End stay the Client's.
        var a = Member("ANNA");
        var b = Member("BORIS");
        var s = new Script(ChoiceRequest.NextMember, 0);
        var t = new TradeContext
        {
            Dialog = new Dialog(s.Ask, new TextWindow()), Text = new GameText(), Party = Party(a, b), Pool = new uint[7],
            Treasure = [], Random = n => n - 1, RosterDrawn = () => { }, Sotsb = true,
        };
        Assert.Same(b, MemberPick.Run(t, "Heal whom?", a, "Select Exit"));
        var menu = Assert.IsType<ChoiceRequest>(s.Asked[0]);
        Assert.Equal(ChoiceRequest.NextMember, menu.DownAnswer);
        Assert.Equal(ChoiceRequest.PreviousMember, menu.UpAnswer);
        Assert.Equal(ChoiceRequest.NextMember, menu.ExtendedKeys!(0x50));
        Assert.Equal(ChoiceRequest.NextMember, menu.ExtendedKeys!(0x4F));
        Assert.Null(menu.ExtendedKeys!(0x4B));
        Assert.Null(menu.ConfirmAnswer);                 // Return answers the lit word (Exit lit: no pick)
        // Escape clears the pick only with Exit shown; on a Select-only line it does nothing
        var e = new Script(-10, 0);
        var only = new TradeContext
        {
            Dialog = new Dialog(e.Ask, new TextWindow()), Text = new GameText(), Party = Party(a, b), Pool = new uint[7],
            Treasure = [], Random = n => n - 1, RosterDrawn = () => { }, Sotsb = true,
        };
        Assert.Same(a, MemberPick.Run(only, "Select whom?", a, "Select"));
        var p = new Script(0);
        var (por, _) = Context(p, Party(a, b));
        MemberPick.Run(por, "Heal whom?", a, "Select Exit");
        var porMenu = Assert.IsType<ChoiceRequest>(p.Asked[0]);
        Assert.Null(porMenu.DownAnswer);
        Assert.Equal(ChoiceRequest.NextMember, porMenu.ExtendedKeys!(0x4F));
        Assert.Equal(0, porMenu.ConfirmAnswer);
    }

    [Fact]
    public void Temple_heals_after_payment()
    {
        var c = Member("ANNA", gp: 3, pp: 20);           // 103 gold
        c[0x32] = 10;
        c[0x11B] = 1;
        var (t, s) = Context(new Script(
            0,                          // HEAL
            new ListAnswer(0, 2),       // Heal on cure light wounds
            0,                          // pay: YES ("is cured" is START 0x16EC with the speed pause: no key, s47)
            new ListAnswer(0, 9),       // the 10th entry leaves
            4), Party(c));              // EXIT
        VenueScreens.Temple(t);
        Assert.Equal(9, c[0x11B]);                       // 1 + 1d8 (8 with Random(8) = 7)
        Assert.Equal(0, c.Word(Money.Platinum));         // 3 gold left: 0 pp, 3 gp
        Assert.Equal(3, c.Word(Money.Gold));
        Assert.Equal(0, s.Left);
        // The pay question's word colours (0x46CE: 13, 15, 10; DOSBox-X s46).
        Assert.Contains(s.Asked, r => r is ChoiceRequest { Items: ["YES", "NO"], MenuColours: (15, 10) });
        Assert.DoesNotContain(s.Asked, r => r is KeyRequest);
        // 0x476B: (1, 18)–(38, 22) blanked, then the name on row 18 and "is cured." from row 19; the pause blanks them.
        Assert.All(t.Dialog.Text.Lines.Skip(1), l => Assert.Equal("", l));
    }

    [Fact]
    public void The_heal_list_is_the_list_routine_page_lit_on_its_first_row_then_on_the_row_it_returned()
    {
        // P + D s46: the position word [bp−0xC] is 0 on every entry (the temple menu's call left its 0 argument there);
        // the window (2, 4)–(38, 15), "HEAL EXIT" from column 0, the title the name and the question in white; the next
        // pass keeps the returned row (DOSBox-X: Cure Light Wounds lit again after its price was refused).
        var c = Member("ANNA", pp: 1000);
        var (t, s) = Context(new Script(0, new ListAnswer(0, 2), 1, new ListAnswer(1, 2), 4), Party(c)); // HEAL, row 2, NO, Exit, EXIT
        VenueScreens.Temple(t);
        Assert.Equal(0, s.Left);
        var pages = s.Asked.OfType<ListRequest>().ToList();
        Assert.Equal(2, pages.Count);
        Assert.Equal(0, pages[0].Selected);
        Assert.Equal(2, pages[1].Selected);
        var p = pages[0];
        Assert.Equal(["HEAL", "EXIT"], p.Actions);
        Assert.Equal(10, p.Rows.Count);
        Assert.Equal(VenueScreens.HealFirstRow, p.FirstRow);
        Assert.Equal(12, p.Paging?.Rows);
        Assert.True(p.Spell is { WholeTitle: true, RowColumn: 2, MenuStart: 0, Box: [] });
        Assert.StartsWith("ANNA, ", p.Spell!.Title);
        Assert.Equal(1000, c.Word(Money.Platinum));
    }

    [Fact]
    public void Shop_and_temple_draw_the_party_list_on_entry_and_after_every_pass()
    {
        // P s39: 0x722B / 0x5298 on entry, 0x745A / 0x5497 at the end of every pass of the menu loop (before the exit
        // test): a held light red name shows its colour again there.
        int drawn = 0;
        var (t, s) = Context(new Script(-2, 4), Party(Member("ANNA"), Member("BEN")), rosterDrawn: () => drawn++); // Home, EXIT
        VenueScreens.Shop(t);
        Assert.Equal(3, drawn);                                        // entry, the pick's pass, the exit pass
        drawn = 0;
        (t, s) = Context(new Script(4), Party(Member("ANNA")), rosterDrawn: () => drawn++); // EXIT at once
        VenueScreens.Temple(t);
        Assert.Equal(2, drawn);                                        // entry, then the exit pass
        Assert.Equal(0, s.Left);
    }

    [Fact]
    public void Temple_asks_before_a_cure_that_is_not_needed()
    {
        var c = Member("ANNA", pp: 1000);
        var (t, s) = Context(new Script(0, new ListAnswer(0, 0), 1, new ListAnswer(1, 0), 4), Party(c)); // HEAL, cure blindness, anyway? NO, Exit, EXIT
        VenueScreens.Temple(t);
        Assert.Equal(1000, c.Word(Money.Platinum));
        Assert.Equal(0, s.Left);
        Assert.Contains(s.Asked, r => r is ChoiceRequest { Items: ["YES", "NO"] });
    }

    [Fact]
    public void Loot_shows_the_summary_and_takes_an_item()
    {
        var c = Member("ANNA", str: 18);
        var loot = new List<byte[]> { Item(5, 20) };
        var outcome = new AfterCombatOutcome(false, false, true, true, 90, 9);
        var (t, s) = Context(new Script(
            null,                       // summary key
            1,                          // TAKE (VIEW TAKE POOL EXIT)
            new ListAnswer(0, 0),       // take the item
            2), Party(c), loot);        // EXIT (VIEW POOL EXIT)
        VenueScreens.Loot(t, outcome, duel: false, []);
        Assert.Empty(loot);
        Assert.Single(c.Items);
        Assert.Equal(20, c.Word(Money.Weight));
        Assert.Equal(["VIEW", "TAKE", "POOL", "EXIT"], Assert.IsType<ChoiceRequest>(s.Asked[1]).Items);
        Assert.Contains("90", Assert.Single(s.Windows)[1].Text);
    }

    [Fact]
    public void Npc_share_is_a_full_screen_window_with_a_white_press_enter_menu()
    {
        // 0x695E (DOSBox-X s22, a gnoll that joined by ADDNPC): column 5, rows 5, 7, …, wrapped at column 34; then the
        // press-enter text through the menu routine (white, cell back to the first), before the summary's window.
        var (t, s) = Context(new Script(null, null, 2), Party(Member("ANNA")));
        var outcome = new AfterCombatOutcome(false, false, false, false, 0, 0);
        VenueScreens.Loot(t, outcome, duel: false, [Member("GNOLL"), Member("A VERY LONG NAMED HIRELING")]);
        var share = s.Windows[0];
        Assert.Equal(5, share[0].Column);
        Assert.Equal(5, share[0].Row);
        Assert.Equal(7, share.First(l => l.Text.StartsWith("A VERY", StringComparison.Ordinal)).Row);
        Assert.All(share, l => Assert.True(l.Column + l.Text.Length - 1 <= 34));
        var key = Assert.IsType<KeyRequest>(s.Asked[0]);
        Assert.True(key.AsMenu);
        Assert.Equal(2, s.Windows.Count); // the share window, then the summary's
    }

    [Theory]
    [InlineData(true, false, false, Msg.PartyWon)]
    [InlineData(false, false, false, Msg.FoundTreasure)]   // COMBAT with no monsters: treasure only
    [InlineData(false, true, false, Msg.PartyFled)]
    [InlineData(false, false, true, Msg.LostDuel)]
    public void Summary_line_follows_the_programs_flags(bool hostile, bool fled, bool duel, Msg expected)
    {
        var (t, s) = Context(new Script((object?)null), Party(Member("ANNA")));
        VenueScreens.Summary(t, new AfterCombatOutcome(false, fled, false, hostile, 0, 0), duel);
        // 0x5E94: a full-screen window, the result at column 1 row 3, the experience lines at rows 5 and 7.
        var w = Assert.Single(s.Windows);
        Assert.Equal(new WindowLine(1, 3, t.Text[expected]), w[0]);
        Assert.Equal([5, 7], w.Skip(1).Select(l => l.Row));
        var key = Assert.IsType<KeyRequest>(s.Asked[0]);
        Assert.True(key.AsMenu);
        Assert.Equal(0, key.MenuEntries); // a lower-case text has no entries: the cell goes back to the first
    }

    [Theory]
    [InlineData(AfterCombatSummary.Lost, 0, Msg.LostDuel)]          // outside a duel: $7EE6 set and no winner
    [InlineData(AfterCombatSummary.PartyWon, 250, Msg.PartyWon)]
    [InlineData(AfterCombatSummary.FoundTreasure, 40, Msg.FoundTreasure)]
    public void Curse_summary_shows_the_programs_line_and_share(AfterCombatSummary picked, int share, Msg expected)
    {
        // tpov_0045:0abc (AfterCombat.CotabSummary picks the line and the share): the flags alone would say PartyWon.
        var (t, s) = Context(new Script((object?)null), Party(Member("ANNA")));
        var outcome = new AfterCombatOutcome(false, false, false, true, share, 0) { Summary = picked };
        VenueScreens.Summary(t, outcome, duel: false);
        var w = Assert.Single(s.Windows);
        Assert.Equal(new WindowLine(1, 3, t.Text[expected]), w[0]);
        Assert.EndsWith(share.ToString(System.Globalization.CultureInfo.InvariantCulture), w[1].Text);
    }

    [Fact]
    public void Curse_npc_share_line_says_his_or_her_by_the_records_sex()
    {
        // tpov_0045:150e: the name, the verb, his (sex 0) or her, the end.
        var (t, s) = Context(new Script(null, null, 2), Party(Member("ANNA")));
        var he = Member("GNOLL");
        var she = Member("HILDA");
        she[CreatureField.Gender] = 1;
        var outcome = new AfterCombatOutcome(false, false, true, true, 0, 0) { Summary = AfterCombatSummary.PartyWon };
        VenueScreens.Loot(t, outcome, duel: false, [he, she]);
        string all = string.Join("|", s.Windows[0].Select(l => l.Text));
        Assert.Contains(t.Text[Msg.NpcHidesShare].Trim() + " " + t.Text[Msg.NpcHis], all);
        Assert.Contains(t.Text[Msg.NpcHidesShare].Trim() + " " + t.Text[Msg.NpcHer], all);
    }

    [Theory]
    [InlineData(1, true)]       // KEEP
    [InlineData(0, false)]      // SELL
    public void Appraise_keeps_or_sells_a_gem(int answer, bool kept)
    {
        var c = Member("ANNA", str: 18);
        c.SetWord(Money.Gems, 1);
        var dagger = new byte[EclCharacter.ItemRecordSize];
        dagger[0x2E] = 7;
        c.Items.Add(dagger); // with an empty pack the program loses a kept gem (fixed s53: Core's ShopRules tests)
        Carrying.RecalculateWeight(c);
        // GEMS, keep/sell; with none left after an appraisal the routine just ends (0x26698: no "no gems" key wait).
        var (t, s) = Context(new Script(0, answer), Party(c));
        MoneyScreens.Appraise(t);                                       // Random(n) = n - 1: 1d100 = 100, 5000
        Assert.Equal(0, c.Word(Money.Gems));
        if (kept)
        {
            Assert.Equal(2, c.Items.Count);
            var gem = c.Items[1];
            Assert.Equal(5000, gem[0x3A] | gem[0x3B] << 8);
            Assert.Equal(70, gem[0x2E]);
        }
        else
        {
            Assert.Single(c.Items);
            Assert.Equal(1000, c.Word(Money.Platinum));                 // 5000 div 5
        }
        Assert.Equal(0, s.Left);
        Assert.Equal(0, Assert.IsType<ChoiceRequest>(s.Asked[1]).CancelIndex);
    }

    /// <summary>
    /// The loot menu's extended keys (user s51, combat-format.md "Loot menu"): Del / Shift-F1 / Shift-F3 answer Share /
    /// Take / View whether or not the line has the word (the program's loop does not look at it), F10 answers Detect
    /// only with Detect on the line. Del with items and no money runs Share off the line (nothing to share).
    /// </summary>
    [Fact]
    public void Loot_extended_keys_follow_the_s51_rule()
    {
        var c = Member("ANNA");
        var loot = new List<byte[]> { Item(5, 20) };
        var pool = new uint[] { 30, 0, 0, 0, 0, 0, 0 };
        var (t, s) = Context(new Script(4, 1), Party(c), loot, pool);  // EXIT, then No
        VenueScreens.LootMenu(t);
        var m = Assert.IsType<ChoiceRequest>(s.Asked[0]);
        Assert.Equal(["VIEW", "TAKE", "POOL", "SHARE", "EXIT"], m.Items);
        Assert.Equal(3, m.ExtendedKeys!(0x53));           // Del: Share
        Assert.Equal(1, m.ExtendedKeys(0x54));            // Shift-F1: Take
        Assert.Equal(0, m.ExtendedKeys(0x56));            // Shift-F3: View
        Assert.Null(m.ExtendedKeys(0x44));                // F10 with no Detect on the line: nothing
        Assert.Null(m.ExtendedKeys(0x3C));                // F2

        c[0x17] = 11;                                     // a magic-user's Detect Magic memorised
        pool[0] = 0;
        int? share = null;
        var asked = new List<ChoiceRequest>();
        // Each pass of the menu answers through its own extended-key map: Del, then F10, then Exit and No.
        var keys = new Queue<byte>([0x53, 0x44]);
        object? Answer(PlayerRequest req)
        {
            if (req is not ChoiceRequest r)
                return null;
            if (!r.Items.Contains("VIEW"))
                return 1;                                 // the exit question: No
            asked.Add(r);
            if (keys.Count == 0)
                return r.Items.Count - 1;                 // EXIT
            int? a = r.ExtendedKeys!(keys.Dequeue());
            share ??= a;
            return a;
        }
        int detected = 0;
        var t2 = new TradeContext
        {
            Dialog = new Dialog(Answer, new TextWindow()), Text = new GameText(), Party = Party(c), Pool = pool,
            Treasure = loot, Random = n => n - 1, Word = _ => null, ShowWindow = _ => { }, RosterDrawn = () => { },
            LootDetect = _ => detected++,
        };
        VenueScreens.LootMenu(t2);
        Assert.Equal(["VIEW", "TAKE", "POOL", "DETECT", "EXIT"], asked[0].Items);
        Assert.True(share >= 100);                         // past the line
        Assert.Equal(3, asked[1].ExtendedKeys!(0x44));
        Assert.Equal(1, detected);
        Assert.Single(loot);
    }

    /// <summary>
    /// The s53 rule (user; shop-format.md "Extended keys in the venue menus"): the shop, temple, Take: and Appraise
    /// loops compare the menu routine's byte with their letters whatever the extended flag, so F8 / Shift-F3 / Shift-F1 /
    /// Del / F7 and keypad 7 / 1 act as B / V / T / S / A and G / O; Shift-F1 and Del reach Take and Share with no money
    /// in the pool too; P and the temple's H only for a plain key (Down / Up do nothing); PgUp (keypad 9) takes items;
    /// Home (keypad 7) appraises a gem.
    /// </summary>
    [Fact]
    public void Venue_extended_keys_follow_the_s53_rule()
    {
        var c = Member("ANNA");
        var (t, s) = Context(new Script(4), Party(c));                  // EXIT (no money: BUY VIEW POOL APPRAISE EXIT)
        VenueScreens.Shop(t);
        var shop = Assert.IsType<ChoiceRequest>(s.Asked[0]);
        Assert.Equal(0, shop.ExtendedKeys!(0x42));                     // F8: Buy
        Assert.Equal(1, shop.ExtendedKeys(0x56));                      // Shift-F3: View
        Assert.True(shop.ExtendedKeys(0x54) >= 200);                   // Shift-F1: Take, off the line
        Assert.True(shop.ExtendedKeys(0x53) >= 200);                   // Del: Share, off the line
        Assert.Equal(3, shop.ExtendedKeys(0x41));                      // F7: Appraise
        Assert.Null(shop.ExtendedKeys(0x50));                          // Down (P): Pool only for a plain key
        Assert.Equal(ChoiceRequest.PreviousMember, shop.ExtendedKeys(0x47)); // keypad 7
        Assert.Equal(ChoiceRequest.NextMember, shop.ExtendedKeys(0x4F));     // keypad 1
        Assert.Null(shop.ExtendedKeys(0x3C));                          // F2

        (t, s) = Context(new Script(4), Party(c));                     // the temple clears the pool: EXIT
        VenueScreens.Temple(t);
        var temple = Assert.IsType<ChoiceRequest>(s.Asked[0]);
        Assert.Equal(["HEAL", "VIEW", "POOL", "APPRAISE", "EXIT"], temple.Items);
        Assert.Null(temple.ExtendedKeys!(0x48));                       // Up (H): Heal only for a plain key
        Assert.True(temple.ExtendedKeys(0x54) >= 200);                 // Shift-F1: Take, off the line
        Assert.Equal(1, temple.ExtendedKeys(0x56));                    // Shift-F3: View
        Assert.Equal(3, temple.ExtendedKeys(0x41));                    // F7: Appraise
        Assert.True(temple.ExtendedKeys(0x42) >= 200);                 // F8: no Buy, but the shop's B / T redraw test (0x5471, shop-format.md)

        // Shift-F1 at the shop with an empty pool runs the coin take (nothing to take) and the redraw, then the menu.
        int redraws = 0;
        var asked = new List<ChoiceRequest>();
        var keys = new Queue<byte>([0x54]);
        object? Ask(PlayerRequest r)
        {
            if (r is not ChoiceRequest q)
                return null;
            asked.Add(q);
            return keys.Count > 0 ? q.ExtendedKeys!(keys.Dequeue()) : q.Items.Count - 1;
        }
        VenueScreens.Shop(Ctx(Ask, Party(c), redrawn: () => redraws++));
        Assert.Equal(2, asked.Count);
        Assert.Equal(1, redraws);                                      // 0x743C after T

        // The Take: menu: PgUp / keypad 9 (0x49 = I) takes items; Right (0x4D = M) keeps the Client's meaning there
        var loot = new List<byte[]> { Item(5, 20) };
        ChoiceRequest? take = null;
        VenueScreens.LootTake(Ctx(r => r is ChoiceRequest q ? (take = q).Items.Count - 1 : null, Party(c), loot,
            [30, 0, 0, 0, 0, 0, 0]));
        Assert.NotNull(take);
        Assert.Equal(["MONEY", "ITEMS", "EXIT"], take!.Items);
        Assert.Equal(1, take.ExtendedKeys!(0x49));
        Assert.Equal(0, take.ExtendedKeys(0x4D));
        Assert.Equal(ChoiceRequest.NextMember, take.ExtendedKeys(0x4F));

        // Appraise: Home / keypad 7 (0x47 = G) appraises a gem; End does nothing
        c.SetWord(Money.Gems, 1);
        (t, s) = Context(new Script(1), Party(c));                     // EXIT
        MoneyScreens.Appraise(t);
        var appraise = Assert.IsType<ChoiceRequest>(s.Asked[0]);
        Assert.Equal(0, appraise.ExtendedKeys!(0x47));
        Assert.Null(appraise.ExtendedKeys(0x4F));
    }

    [Fact]
    public void Loot_exit_with_treasure_left_asks_and_detect_is_offered_with_the_spell()
    {
        var c = Member("ANNA");
        c[0x17] = 5;                                     // detect magic memorised
        var loot = new List<byte[]> { Item(5, 20) };
        var (t, s) = Context(new Script(4, 1), Party(c), loot);
        VenueScreens.LootMenu(t);
        Assert.Equal(["VIEW", "TAKE", "POOL", "DETECT", "EXIT"], Assert.IsType<ChoiceRequest>(s.Asked[0]).Items);
        Assert.True(((ChoiceRequest)s.Asked[0]).Animates);       // 0x659D: animate flag 1 (the loot picture moves)
        Assert.Single(loot);                             // left behind after "no"
        Assert.Equal(0, s.Left);
    }

    /// <summary>
    /// The loot menu's D (0x6605, s51): the first of 5 / 11 among the memorised bytes is cast (0x27C38 with announce 0,
    /// on the caster), the copy goes, so the next pass has no Detect; effect 5 marks the magical item "* ".
    /// </summary>
    [Fact]
    public void Loot_detect_casts_the_first_detect_spell_and_marks_magic_items()
    {
        var c = Member("ANNA");
        c[0x96] = 1;                                     // cleric level 1
        c[0x17] = 3;
        c[0x18] = 0x85;                                  // detect magic still to be memorised: not counted
        c[0x19] = 5;                                     // the one D casts
        var magic = Item(5, 20, type: 7);
        magic[0x32] = 1;                                 // plus 1
        var loot = new List<byte[]> { magic };
        var (t, s) = Context(new Script(3, null, 3, 1), Party(c), loot); // DETECT, the effect message's pause, EXIT on the new line, No
        var table = new SpellTable(new Dictionary<int, SpellInfo>
        {
            [5] = new(0, 1, 3, 0, 10, 0, 0, 1, 0, 4, 5, 2, 1, 0, 0, 0), // v1.3's row: target 1 (caster), effect 5, 10 minutes
        });
        var fx = new EffectHandlers(_ => 0) { List = () => t.Party.Members, CurrentCharacter = () => t.Party.Current };
        var camp = new CampContext
        {
            Trade = t,
            State = new CampState(),
            Spells = new CampSpells(table, _ => false),
            Rest = new CampRest(new EclMemory(), new CampState(), new CampSpells(table, _ => false), _ => 0, (_, _) => { }, _ => false),
            Memory = new EclMemory(),
            Cast = new CampCast(new FightSpells(table, fx, _ => 0), t.Party),
        };
        Assert.DoesNotContain("*", t.ItemName(magic));
        t.LootDetect = spell => CampScreens.LootDetect(camp, spell);
        VenueScreens.LootMenu(t);
        Assert.Equal(["VIEW", "TAKE", "POOL", "DETECT", "EXIT"], Assert.IsType<ChoiceRequest>(s.Asked[0]).Items);
        Assert.Equal(["VIEW", "TAKE", "POOL", "EXIT"], s.Asked.OfType<ChoiceRequest>().ElementAt(1).Items);
        Assert.True((c[0x19] & 0x80) != 0); // the shell keeps the cast spell pending for the next rest (s196)
        Assert.Equal(0x85, c[0x18]);
        Assert.True(c.HasEffect(5));
        Assert.StartsWith("* ", t.ItemName(magic));
        Assert.Equal(0, s.Left);
    }

    /// <summary>
    /// The exit questions go through the menu helper 0x8B57 (P + D s47): no Escape answer, Return ignored on the
    /// keyboard, Home / End pick a member and ask again; any answer but No blanks the text box and stays (0x66D6,
    /// 0x7408, 0x5445), No leaves with the question still in the box.
    /// </summary>
    [Fact]
    public void Exit_questions_stay_on_any_answer_but_no_and_take_member_keys()
    {
        static bool Empty(TextWindow w) =>
            Enumerable.Range(TextWindow.Top, 6).All(r => Enumerable.Range(TextWindow.Left, 38).All(k => w.Cell(r, k).Char is '\0' or ' '));
        var a = Member("ANNA");
        var b = Member("BORIS");
        var (t, s) = Context(new Script(4, 0, 4, ChoiceRequest.NextMember, 1), Party(a, b), new List<byte[]> { Item(5, 20) });
        VenueScreens.LootMenu(t);
        var q = Assert.IsType<ChoiceRequest>(s.Asked[1]);
        Assert.Equal(["YES", "NO"], q.Items);
        Assert.Null(q.CancelIndex);
        Assert.Equal(0, q.Selected);                     // Return answers the lit word (s48), Yes after Exit
        Assert.True(q.PartySelect);
        Assert.Equal(["VIEW", "TAKE", "POOL", "EXIT"], Assert.IsType<ChoiceRequest>(s.Asked[2]).Items); // Yes: the menu again
        Assert.Same(b, t.Party.Current);                 // End during the question, then asked again
        Assert.IsType<ChoiceRequest>(s.Asked[4]);
        Assert.False(Empty(t.Dialog.Text));              // No: the question stays until COMBAT's START 0x3379
        Assert.Equal(0, s.Left);

        // The shop's question runs on after the message in colour 15. The temple's runs on too, in its colour 10: the
        // program's clear flag there (0x53E8) wiped the priest's message, an original bug fixed (user, s48).
        var pool = new uint[] { 1, 0, 0, 0, 0, 0, 0 };
        (t, s) = Context(new Script(0), Party(a), pool: pool);
        Assert.True(MoneyScreens.StayForMoney(t, Msg.ShopMoneyLeft, Msg.ShopGoBack));
        Assert.True(Empty(t.Dialog.Text));               // Yes: the box blanked (0709:0DD3)
        (t, s) = Context(new Script(1), Party(a), pool: pool);
        Assert.False(MoneyScreens.StayForMoney(t, Msg.TempleMoneyLeft, Msg.TempleGoBack, goBackColour: TextWindow.ScriptColour));
        string top = string.Concat(Enumerable.Range(TextWindow.Left, 4).Select(k => t.Dialog.Text.Cell(TextWindow.Top, k).Char));
        Assert.StartsWith(t.Text[Msg.TempleMoneyLeft].TrimStart()[..4], top);   // the priest's message kept at the top
        var question = t.Text[Msg.TempleGoBack].Trim();
        bool found = false;
        for (int r = TextWindow.Top; r <= TextWindow.Bottom && !found; r++)
        {
            string row = string.Concat(Enumerable.Range(TextWindow.Left, 38).Select(k => t.Dialog.Text.Cell(r, k).Char));
            int at = row.IndexOf(question.Split(' ')[0] + " ", StringComparison.Ordinal);
            if (at >= 0 && (r > TextWindow.Top || at > 0))
            {
                found = true;
                Assert.Equal(TextWindow.ScriptColour, t.Dialog.Text.Cell(r, TextWindow.Left + at).Colour);
            }
        }
        Assert.True(found, "the go-back question runs on below the message");
    }

    [Fact]
    public void Take_moves_coins_from_the_pool()
    {
        var c = Member("ANNA");
        var pool = new uint[] { 0, 0, 0, 7, 0, 0, 0 };
        var (t, s) = Context(new Script(new ListAnswer(ListRequest.RowPicked, 0), "5", new ListAnswer(0, 0)), Party(c), pool: pool);
        MoneyScreens.Take(t);                            // gold, 5; the list again (2 left), Exit
        Assert.Equal(5, c.Word(Money.Gold));
        Assert.Equal(2u, pool[3]);
        Assert.Equal(0, s.Left);
        Assert.Equal(3, s.Asked.Count);
        Assert.Equal(0, Assert.IsType<ListRequest>(s.Asked[2]).Selected); // the position word kept
        Assert.Equal((ushort?)7, Assert.IsType<TextRequest>(s.Asked[1]).Maximum);  // at most the pool's count (0x25B89)
        Assert.False(Assert.IsType<TextRequest>(s.Asked[1]).ScriptInput); // its grid stays put under the QoL option
    }

    /// <summary>
    /// The original bug fixed (user, s48; shop-format.md "Take"): the program caps the amount at the pool's low word, so
    /// a pool of 65536 gave a maximum of 0 and 70000 one of 4464. The Client caps at the pool, at most 65535.
    /// </summary>
    [Theory]
    [InlineData(7u, 7)]
    [InlineData(65535u, 65535)]
    [InlineData(65536u, 65535)]
    [InlineData(70000u, 65535)]
    public void Take_maximum_is_the_pool_up_to_65535(uint pool, int max)
    {
        var c = Member("ANNA");
        Assert.Equal((ushort)max, MoneyScreens.TakeMaximum(c, pool, 3));
        var coins = new uint[] { 0, 0, 0, pool, 0, 0, 0 };
        var (t, s) = Context(new Script(new ListAnswer(ListRequest.RowPicked, 0), "5", new ListAnswer(0, 0)), Party(c), pool: coins);
        MoneyScreens.Take(t);
        Assert.Equal((ushort?)max, Assert.IsType<TextRequest>(s.Asked[1]).Maximum);
        Assert.Equal(pool - 5, coins[3]);                // 5 taken even from a pool of exactly 65536
    }

    /// <summary>
    /// The s50 fix (shop-format.md "Take"): the program's 16-bit carry test let weight + amount and the coin word wrap;
    /// the maximum leaves room under 65535 for both, and Take cuts a larger amount to it.
    /// </summary>
    [Fact]
    public void Take_maximum_leaves_no_wrap_of_weight_or_coins()
    {
        var c = Member("ANNA");
        c.SetWord(Money.Weight, 1000);
        c.SetWord(Money.Coins + 2 * 3, 500);
        Assert.Equal((ushort)64535, MoneyScreens.TakeMaximum(c, 70000, 3)); // 65535 − weight
        c.SetWord(Money.Coins + 2 * 3, 65000);
        Assert.Equal((ushort)535, MoneyScreens.TakeMaximum(c, 70000, 3));   // 65535 − coins
        var pool = new uint[] { 0, 0, 0, 70000, 0, 0, 0 };
        Assert.True(ShopRules.Take(c, pool, 3, 60000, 0x7FFF));
        Assert.Equal(65535, c.Word(Money.Coins + 2 * 3));
        Assert.Equal(1535, c.Word(Money.Weight));
        Assert.Equal(70000u - 535, pool[3]);
    }

    /// <summary>
    /// Take with an amount of 0 (Escape, or Return with nothing typed: 0x24F1D answers 0, Val('') = 0), P s47: 0x25974
    /// still calls 0x25711 (0x25BAF), whose carry test (0x24CDD, weight + 0 &gt; limit) refuses a member already over the
    /// limit with the row-24 message; anyone else gets 0 of everything. Then the list again.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Take_of_nothing_still_runs_the_carry_test(bool overloaded)
    {
        var c = Member("ANNA", pp: overloaded ? (ushort)60000 : (ushort)0);
        var pool = new uint[] { 0, 0, 0, 7, 0, 0, 0 };
        var s = overloaded
            ? new Script(new ListAnswer(ListRequest.RowPicked, 0), "", null, new ListAnswer(0, 0)) // null: the message's pause
            : new Script(new ListAnswer(ListRequest.RowPicked, 0), "", new ListAnswer(0, 0));
        var t = new TradeContext
        {
            Dialog = new Dialog(s.Ask, new TextWindow()),
            Text = new GameText(),
            Party = Party(c),
            Pool = pool,
            Treasure = [],
            Random = n => n - 1,
            ShowWindow = _ => { },
            RosterDrawn = () => { },
            Memory = new EclMemory { GameSpeed = 3 },
        };
        MoneyScreens.Take(t);
        Assert.Equal(7u, pool[3]);
        Assert.Equal(0, c.Word(Money.Gold));
        Assert.Equal(0, s.Left);
        var messages = s.Asked.OfType<DelayRequest>().Select(d => d.BottomLine?.Text).ToList();
        Assert.Equal(overloaded ? [t.Text[Msg.Overloaded]] : [], messages);
    }

    /// <summary>
    /// Take's coin kinds (0x25974, P + D s46): copper first (the list is built 6 down to 0, each kind put in front), the
    /// window (2, 2)–(15, 8) under a frame with no title, the prompt and Exit on row 24, Return takes the lit row; the
    /// loop goes on until the pool is empty or the player leaves (DOSBox-X: COPPER 70 after taking 30, the list back).
    /// </summary>
    [Fact]
    public void Take_lists_copper_first_in_the_programs_window_and_loops_until_the_pool_is_empty()
    {
        var c = Member("ANNA", str: 18);
        var pool = new uint[] { 3, 0, 0, 2, 0, 0, 1 };
        var (t, s) = Context(new Script(
            new ListAnswer(ListRequest.RowPicked, 1), "2",   // gold: all of it
            new ListAnswer(ListRequest.RowPicked, 1), "9",   // the second row is jewellery now: 9 becomes 1
            new ListAnswer(ListRequest.RowPicked, 0), "3"), Party(c), pool: pool);
        MoneyScreens.Take(t);
        Assert.Equal(0, s.Left);                         // the pool emptied: no list after the last take
        Assert.All(pool, v => Assert.Equal(0u, v));
        var first = Assert.IsType<ListRequest>(s.Asked[0]);
        Assert.StartsWith(t.Text.Coin(0), first.Rows[0]);
        Assert.StartsWith(t.Text.Coin(6), first.Rows[2]);
        Assert.True(first.EnterPicks);
        Assert.Equal((2, 7, 2), (first.FirstRow, first.Paging!.Rows, first.Spell!.RowColumn));
        Assert.True(first.Spell!.CentredTitle);
        Assert.Equal(["EXIT"], first.Actions);
        Assert.Equal(1, Assert.IsType<ListRequest>(s.Asked[2]).Selected);
        Assert.Equal((ushort?)1, Assert.IsType<TextRequest>(s.Asked[3]).Maximum);
    }

    [Fact]
    public void Selling_in_the_view_pays_half()
    {
        var c = Member("ANNA");
        c.Items.Add(Item(30, 5));
        var (t, s) = Context(new Script(
            new ListAnswer(0, 0),       // ITEMS
            new ListAnswer(6, 0),       // SELL (READY USE TRADE DROP HALVE JOIN SELL ID EXIT)
            0,                          // a deal: YES
            null,                       // "sold" key
            new ListAnswer(8, 0),       // EXIT the items
            new ListAnswer(2, 0)), Party(c));  // EXIT the view (TRADE DROP EXIT: the item is gone, money came)
        CharacterView.Run(t, Venue.Shop);
        Assert.Empty(c.Items);
        Assert.Equal(3, c.Word(Money.Platinum));         // 15 gold = 3 pp
        Assert.Equal(0, s.Left);
    }

    [Fact]
    public void The_view_menu_offers_only_the_entries_of_0x21AED()
    {
        // DOSBox-X s24 (shop, Thrender: items and money, no spells): ITEMS TRADE DROP EXIT, so its Exit leaves the shared
        // highlight on the shop menu's 4th entry (Appraise), as the program does.
        var c = Member("ANNA", pp: 2);
        c.Items.Add(Item(30, 5));
        var (t, s) = Context(new Script(new ListAnswer(3, 0)), Party(c));
        CharacterView.Run(t, Venue.Shop);
        Assert.Equal(["ITEMS", "TRADE", "DROP", "EXIT"], s.Asked.OfType<ListRequest>().Single().Actions);
        c[0x17] = 5;                                     // a memorised spell adds SPELLS
        (t, s) = Context(new Script(new ListAnswer(4, 0)), Party(c));
        CharacterView.Run(t, Venue.Shop);
        Assert.Equal(["ITEMS", "SPELLS", "TRADE", "DROP", "EXIT"], s.Asked.OfType<ListRequest>().Single().Actions);
    }

    /// <summary>
    /// The camp (0x197B3), shop (0x730D), temple (0x5341) and loot menu (0x65B4) all call 0x21AED: with the program's
    /// page at hand their View asks it (DOSBox-X s39: the same page and words as the party menu's, no member switch
    /// inside View), Items still opens the items page, and a command not built yet is said on the page's bottom line
    /// (no text window over the page).
    /// </summary>
    [Fact]
    public void Camp_shop_and_loot_view_use_the_programs_page()
    {
        var c = Member("ANNA", pp: 2);
        c.Items.Add(Item(30, 5));
        c[0x17] = 5;
        var pages = new List<IReadOnlyList<ViewEntry>>();
        var answers = new Queue<int>([1, 0, 4]);          // SPELLS (not built), ITEMS, EXIT
        var (t, s) = Context(new Script(
            null,                       // the SPELLS notice's key
            new ListAnswer(8, 0)),      // EXIT the items page (shop: … SELL ID EXIT)
            Party(c), viewPage: (who, entries) =>
            {
                Assert.Same(c, who);
                pages.Add(entries);
                return answers.Dequeue();
            });
        CharacterView.Run(t, Venue.Shop);
        Assert.Equal(3, pages.Count);
        Assert.Equal([ViewEntry.Items, ViewEntry.Spells, ViewEntry.Trade, ViewEntry.Drop, ViewEntry.Exit], pages[0]);
        var note = Assert.IsType<KeyRequest>(s.Asked[0]);
        Assert.Equal("SPELLS: NOT IN THIS BUILD YET.", note.Prompt);
        Assert.IsType<ListRequest>(s.Asked[1]);
        Assert.Equal(0, s.Left);

        // The loot menu's View and the camp's V reach the same page.
        int asked = 0;
        (t, s) = Context(new Script(), Party(c), viewPage: (_, e) => { asked++; return e.Count - 1; });
        CharacterView.Run(t, Venue.Loot);
        Assert.Equal(1, asked);
        (t, s) = Context(new Script(1, 5), Party(c), viewPage: (_, e) => { asked++; return e.Count - 1; });  // VIEW, EXIT
        Assert.False(VenueScreens.Camp(CampScreenTests.Camp(t), null));
        Assert.Equal(2, asked);
        Assert.Equal(0, s.Left);
    }

    [Fact]
    public void Camp_view_has_no_sell()
    {
        var c = Member("ANNA");
        c.Items.Add(Item(30, 5));
        var (t, s) = Context(new Script(
            1,                          // VIEW
            new ListAnswer(0, 0),       // ITEMS
            new ListAnswer(6, 0),       // EXIT (no SELL / ID in camp)
            new ListAnswer(1, 0),       // EXIT the view (ITEMS EXIT)
            5), Party(c));              // EXIT
        Assert.False(VenueScreens.Camp(CampScreenTests.Camp(t), null));
        Assert.Equal(0, s.Left);
        var items = s.Asked.OfType<ListRequest>().ElementAt(1);
        Assert.DoesNotContain("SELL", items.Actions);
        Assert.Equal("CAMP:", Assert.IsType<ChoiceRequest>(s.Asked[0]).MenuPrompt);
    }
}

/// <summary>The program texts and tables the screens read (skipped without GOLDBOX_POR_DIR).</summary>
public class ClientResourcesTests
{
    [PorFact]
    public void Every_text_and_table_is_found_in_v13()
    {
        var d = PorData.Dir!;
        var dir = new PorGameDirectory(d);
        var r = ClientResources.Load(dir);
        Assert.Equal(Enum.GetValues<Msg>().Length - GameText.CotabOnly.Count - GameText.SotsbOnly.Count, r.Texts.FromGame);
        Assert.Equal(10, r.TempleNames?.Count);
        Assert.NotNull(r.CampMenu);
        Assert.Equal(6, r.CampMenu!.Split(' ').Length);
        Assert.NotNull(r.PagePrompt);
        // The camp's DS strings (v1.3 offsets, trusted because DS:0508 holds the camp line).
        Assert.Equal(6, r.MagicMenu?.Split(' ').Length);
        Assert.Equal(6, r.AlterMenu?.Split(' ').Length);
        Assert.Equal(2, r.OrderMenus?.Count);
        Assert.All(Enumerable.Range(1, 56), id => Assert.NotNull(r.SpellName(id)));
        Assert.NotNull(r.LevelName(1));
        Assert.NotNull(r.Spells);
        Assert.All(CampSpells.LabelledEffects, id => Assert.NotNull(r.Texts.EffectLabel(id)));
        Assert.Equal(7, CampScreens.ParseMenu(r.Texts.Original(Msg.RestMenu)).Items.Count);
        Assert.NotNull(r.ItemWord(1));
    }
}
