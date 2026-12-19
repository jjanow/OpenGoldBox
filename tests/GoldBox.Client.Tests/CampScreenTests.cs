using GoldBox.Core.Shell;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>The camp screens (CampScreens, docs/re/camp.md) driven with scripted answers (no window, no game files).</summary>
public class CampScreenTests
{
    private sealed class Script(params object?[] answers)
    {
        private readonly Queue<object?> _answers = new(answers);
        public List<PlayerRequest> Asked { get; } = [];

        public object? Ask(PlayerRequest r)
        {
            Asked.Add(r);
            if (_answers.Count == 0)
                throw new InvalidOperationException($"no answer left for {r}");
            return _answers.Dequeue();
        }

        public int Left => _answers.Count;
    }

    private static EclCharacter Member(string name)
    {
        var c = new EclCharacter { Name = name };
        c[0x10C] = 0;
        c[0x10D] = 1;
        return c;
    }

    private static (TradeContext T, Script S) Context(Script s, params EclCharacter[] members)
    {
        var p = new EclParty();
        p.Members.AddRange(members);
        p.CurrentIndex = 0;
        return (new TradeContext
        {
            Dialog = new Dialog(s.Ask, new TextWindow()),
            Text = new GameText(),
            Party = p,
            Pool = new uint[7],
            Treasure = [],
            Random = n => 0,
        }, s);
    }

    [Theory]
    [InlineData("por")]
    [InlineData("cotab")]
    [InlineData("sotsb")]
    public void Rest_and_fix_leave_the_camp_line_where_the_games_cells_make_rest_never_safe(string game)
    {
        // Step 18e: PoR's own camp menu (0x196A0), Curse's (tpov_009d:242b) and SotSB's (tpov_00e1:30df) always show
        // Rest; the shell's 1992 rule (CampRules1992.RestOffered) runs on each game's interruption cells: PoR's
        // $6DD2 / $6DD3, Curse's and SotSB's $7ED2 / $7ED3. Percent 100 with a roll every tick hides REST and FIX (and
        // the Magic line's REST); 99 %, or 2 ticks between rolls, keeps them.
        var profile = game switch
        {
            "cotab" => GoldBox.Core.Ecl.Profiles.EclProfiles.Cotab13,
            "sotsb" => GoldBox.Core.Ecl.Profiles.EclProfiles.Sotsb13,
            _ => null,
        };
        var memory = profile is null ? new EclMemory() : new EclMemory(profile: profile);
        var (safe, percent) = CampRest.InterruptCells(memory);
        Assert.Equal(game == "por" ? (CampRest.SafeTicksCell, CampRest.InterruptPercentCell)
            : (CampRest.CotabSafeTicksCell, CampRest.CotabInterruptPercentCell), (safe, percent));
        var (t, _) = Context(new Script(), Member("A"));
        var c = Camp(t, memory);
        var rules = CampScreens.CampRulesOf(c);
        var magic = CampScreens.MagicRulesOf(c);

        void Expect(ushort ticks, ushort pct, bool offered)
        {
            memory.Write(safe, ticks);
            memory.Write(percent, pct);
            Assert.Equal(offered, ShellCamp.Offered(rules).Contains(ShellCamp.Entry.Rest));
            if (rules.Fix is not null || !offered)
                Assert.Equal(offered && rules.Fix is not null, ShellCamp.Offered(rules).Contains(ShellCamp.Entry.Fix));
            Assert.Equal(offered, ShellMagic.Offered(magic).Contains(ShellMagic.Entry.Rest));
        }

        Expect(0, 0, true); // the script init's zeros: no rolls
        Expect(1, 100, false);
        Expect(1, 255, false);
        Expect(1, 99, true);
        Expect(2, 100, true);
    }

    /// <summary>A camp on a hand-made party: spells 3 (cleric 1, one member), 5 (cleric 1, caster), 15 (magic-user 1,
    /// combat only); every generator draw 0.</summary>
    internal static CampContext Camp(TradeContext t, EclMemory? memory = null, List<char>? saved = null,
        bool cotab = false, Action? cellFirst = null, Action? interfaceRedraw = null,
        GoldBox.Data.Module.ModuleFeatures? features = null)
    {
        var m = memory ?? new EclMemory();
        m.Party = t.Party;
        m.Write(EclPartyRules.PartySizeCell, (ushort)t.Party.Members.Count);
        var d = new Dictionary<int, SpellInfo>
        {
            [3] = new(0, 1, 0, 0, 0, 0, 0, 2, 0, 0, 0, 1, 0, 0, 0, 0),
            [5] = new(0, 1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 0),
            [15] = new(1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0),
        };
        var table = new SpellTable(d);
        var spells = new CampSpells(table, it => it[0x2E] == 99);
        var state = new CampState();
        var fx = new EffectHandlers(_ => 0) { List = () => t.Party.Members, CurrentCharacter = () => t.Party.Current };
        return new CampContext
        {
            Trade = t,
            State = state,
            Spells = spells,
            Rest = new CampRest(m, state, spells, _ => 0, (c, e) => c.Effects.Remove(e), c => fx.RestoreHitPoints(c, 1, false)),
            Memory = m,
            Cast = new CampCast(new FightSpells(table, fx, _ => 0) { Globals = m.SpellGlobals }, t.Party), // as ClientPlayer
            Save = k =>
            {
                saved?.Add(k);
                return null;
            },
            CotabCast = cotab,
            MenuCellFirst = cellFirst,
            InterfaceRedraw = interfaceRedraw,
            Features = features ?? GoldBox.Data.Module.ModuleFeatures.All,
        };
    }

    [Fact]
    public void Menu_lines_take_every_capital_as_a_hotkey()
    {
        var (items, keys) = CampScreens.ParseMenu("Go   fiNd Here Mark   Exit");
        Assert.Equal(["GO", "FIND", "HERE", "MARK", "EXIT"], items);
        Assert.Equal("GNHME", keys);
        (items, keys) = CampScreens.ParseMenu("Lamps on  Bells off  Exit");
        Assert.Equal(["LAMPS ON", "BELLS OFF", "EXIT"], items);
        Assert.Equal("LBE", keys);
    }

    [Fact]
    public void Rest_eight_hours_by_the_rest_menu()
    {
        var answers = new List<object?> { 3, 2 };            // REST, then HOURS
        answers.AddRange(Enumerable.Repeat<object?>(4, 8));  // INC ×8 (Up answers INC as well)
        answers.Add(0);                                       // REST
        answers.AddRange(Enumerable.Repeat<object?>(false, 19)); // the key polls, one after each rest-time line (ticks 5…95): nothing pressed
        answers.Add(5);                                       // EXIT the camp
        var (t, s) = Context(new Script([.. answers]), Member("ANNA"));
        var camp = Camp(t);
        Assert.False(VenueScreens.Camp(camp));
        Assert.Equal("08:00", GameClock.Format(camp.Memory));
        var restMenu = s.Asked.OfType<ChoiceRequest>().ElementAt(1);
        Assert.Equal("RYHMIDE", restMenu.Hotkeys);
        Assert.Equal(4, restMenu.UpAnswer);
        Assert.Equal(5, restMenu.DownAnswer);
        Assert.All(s.Asked.OfType<DelayRequest>(), d => Assert.True(d.ReportInput));
        Assert.Equal(0, s.Left);
    }

    [Fact]
    public void A_key_during_the_rest_asks_to_stop()
    {
        var (t, s) = Context(new Script(
            3, 2, 4, 0,                 // REST, HOURS, INC, REST
            true, 0,                    // input at the first poll (the frame after the first line); Stop resting? YES
            5), Member("ANNA"));
        var camp = Camp(t);
        VenueScreens.Camp(camp);
        Assert.Equal("00:25", GameClock.Format(camp.Memory));   // five ticks, the line, then the poll before the sixth
        Assert.Equal(0, s.Left);
    }

    /// <summary>
    /// Scribe's refusal of a spell already known (s132, DOSBox-X: Philippe's scroll with Charm Person, known). Curse's
    /// <c>tpov_009d:0bab</c> → <c>tpov_00ed:172c</c>: the line on row 24 in colour 10 for the game-speed hold
    /// (speed × 100 ms) over the scroll list as it stands (no text box), no key, then the list again. PoR (0x18318):
    /// the line and a key.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_known_scroll_spell_flashes_its_line_over_the_list_on_curse(bool cotab)
    {
        var a = Member("PHILIPPE");
        a[0x32 + 15] = 1;               // knows spell 15
        var scroll = new byte[63];
        (scroll[0x2E], scroll[0x3C]) = (99, 15); // a readable scroll of spell 15
        a.Items.Add(scroll);
        var (t0, s) = Context(new Script(
            new ListAnswer(0, 1),       // the scroll list: row 0 is the level heading, row 1 spell 15
            null,                       // the refusal (Curse: the hold; PoR: the key)
            new ListAnswer(1, 0)), a);  // EXIT
        var under = new List<(string, bool)>();
        var t = new TradeContext
        {
            Dialog = t0.Dialog, Text = t0.Text, Party = t0.Party, Pool = t0.Pool, Treasure = t0.Treasure, Random = t0.Random,
            ShowPageUnder = p => under.Add(("framed", p is not null)),
            ShowPageAlone = p => under.Add(("alone", p is not null)),
        };
        var camp = Camp(t, new EclMemory { GameSpeed = 4 }, cotab: cotab);
        CampScreens.Scribe(camp);
        Assert.Equal(0, s.Left);
        Assert.Equal(15, scroll[0x3C]); // nothing marked
        var asked = s.Asked[1];
        if (cotab)
        {
            var hold = Assert.IsType<DelayRequest>(asked);
            Assert.Equal(TimeSpan.FromMilliseconds(400), hold.Duration);
            Assert.Equal((camp.Text[Msg.AlreadyKnow], (byte)10), hold.BottomLine);
            Assert.Equal([("alone", true), ("framed", false)], under);
        }
        else
        {
            Assert.Equal(camp.Text[Msg.AlreadyKnow], Assert.IsType<KeyRequest>(asked).Prompt);
            Assert.Empty(under);
        }
    }

    [Fact]
    public void Memorise_from_the_book_then_rest_learns_it()
    {
        var c = Member("ANNA");
        c[0xB2] = 1;                    // one cleric level-1 slot
        c[0x32 + 3] = 1;                // knows spell 3
        var answers = new List<object?>
        {
            2, 1,                       // MAGIC, MEMORIZE (nothing pending: no first list)
            new ListAnswer(0, 1),       // the book: row 0 is the level heading, row 1 spell 3
            new ListAnswer(1, 0),       // EXIT the book
            new ListAnswer(0, 0),       // the pending list (display only: EXIT)
            0,                          // Memorize these spells? YES
            4, 0,                       // REST (4 h 15 min = 51 ticks), REST in the rest menu
        };
        answers.AddRange(Enumerable.Repeat<object?>(false, 10));      // a poll after each rest-time line of the 51 ticks
        answers.Add(null);              // "has memorized" at tick 51
        answers.Add(5);                 // EXIT magic
        answers.Add(5);                 // EXIT camp
        var (t, s) = Context(new Script([.. answers]), c);
        var camp = Camp(t);
        VenueScreens.Camp(camp);
        Assert.Equal(3, c[0x2B]);
        Assert.Equal("04:15", GameClock.Format(camp.Memory));
        Assert.Equal(0, s.Left);
        var book = s.Asked.OfType<ListRequest>().First();
        Assert.Contains(0, book.Labels);
    }

    [Fact]
    public void Alter_order_place_moves_the_current_member_and_drop_removes_it()
    {
        var a = Member("ANNA");
        var b = Member("BORN");
        var (t, s) = Context(new Script(
            4, 0,                       // ALTER, ORDER
            0,                          // SELECT → place mode ("has been selected")
            ChoiceRequest.NextMember,   // End: ANNA one place down
            1,                          // EXIT order
            1, 0,                       // DROP, Drop from party? YES
            null,                       // "bids you farewell" key
            6, 5), a, b);               // EXIT alter (the shell's line: word 6), EXIT camp
        var camp = Camp(t);
        VenueScreens.Camp(camp);
        Assert.Same(b, Assert.Single(t.Party.Members));
        Assert.Equal(1, camp.Memory.Read(EclPartyRules.PartySizeCell));
        Assert.Equal(0, s.Left);
    }

    /// <summary>
    /// The s50 rule (user; shop-format.md "Party selection"): the camp's menus pass every extended key to 0x23819, so a
    /// key the Client leaves free (an F-key, PgUp, Alt-letter, keypad digit) makes the first member current. The camp,
    /// Magic and Alter menus and Order's Select carry the flag; the screen answers <see cref="ChoiceRequest.FirstMember"/>.
    /// </summary>
    [Fact]
    public void Camp_extended_keys_make_the_first_member_current()
    {
        var a = Member("ANNA");
        var b = Member("BORN");
        var (t, s) = Context(new Script(
            4,                          // ALTER
            ChoiceRequest.NextMember,   // End: BORN current
            ChoiceRequest.FirstMember,  // F5 (say): ANNA current
            3,                          // ICON
            6, 5), a, b);               // EXIT alter (word 6), EXIT camp
        var edited = new List<EclCharacter>();
        var c = Camp(t);
        c = new CampContext
        {
            Trade = c.Trade, State = c.State, Spells = c.Spells, Rest = c.Rest, Memory = c.Memory,
            EditIcon = edited.Add,
        };
        VenueScreens.Camp(c);
        Assert.Same(a, Assert.Single(edited));
        Assert.All(s.Asked.OfType<ChoiceRequest>().Where(r => r.PartySelect), r => Assert.True(r.ExtendedKeysPickFirst));
        Assert.Equal(0, s.Left);
    }

    [Fact]
    public void Alter_icon_runs_the_icon_editor_on_the_current_member()
    {
        var a = Member("ANNA");
        var b = Member("BORN");
        var (t, s) = Context(new Script(
            4,                          // ALTER
            ChoiceRequest.NextMember,   // End: BORN current
            3,                          // ICON
            6, 5), a, b);               // EXIT alter (word 6), EXIT camp
        var edited = new List<EclCharacter>();
        var c = Camp(t);
        c = new CampContext
        {
            Trade = c.Trade, State = c.State, Spells = c.Spells, Rest = c.Rest, Memory = c.Memory,
            EditIcon = edited.Add,
        };
        VenueScreens.Camp(c);
        Assert.Same(b, Assert.Single(edited));
        Assert.Equal(0, s.Left);
    }

    [Fact]
    public void Speed_and_anim_change_the_option_cells()
    {
        var m = new EclMemory { GameSpeed = 0 };
        var (t, s) = Context(new Script(
            4, 2,                       // ALTER, SPEED (at 0: SLOWER EXIT)
            ShellAlter.SpeedUp,         // Up: slower
            0,                          // FASTER (FASTER SLOWER EXIT at 1)
            1,                          // EXIT (SLOWER EXIT at 0)
            5,                          // ANIM (the shell's, PICS gone)
            6, 5), Member("ANNA"));     // EXIT alter, EXIT camp
        VenueScreens.Camp(Camp(t, m));
        Assert.Equal(0, CampSettings.Speed(m));
        Assert.Equal(0, m.CotabAnimationOn);
        Assert.Equal(0, s.Left);
    }

    [Fact]
    public void Save_picks_a_slot_then_asks_to_quit()
    {
        var saved = new List<char>();
        var (t, s) = Context(new Script(
            0, 1,                       // SAVE, slot B
            1,                          // Quit to DOS? NO
            5), Member("ANNA"));
        VenueScreens.Camp(Camp(t, saved: saved));
        Assert.Equal(['B'], saved);
        Assert.Equal(0, s.Left);
    }

    /// <summary>
    /// Curse's game save <c>tpov_00a1:3f5e</c> writes its line on row 24 only and never the text window (DOSBox-X s131,
    /// the overland camp of script 80: "THE PARTY MAKES CAMP..." stays over the quit question); PoR's 0x1FD3E shows its
    /// saving line in the text window and clears it.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Curses_save_leaves_the_text_window_alone(bool cotab)
    {
        var (t, _) = Context(new Script(1), Member("ANNA")); // slot B
        t = new TradeContext
        {
            Dialog = t.Dialog, Text = t.Text, Party = t.Party, Pool = t.Pool, Treasure = t.Treasure, Random = t.Random,
            Cotab = cotab,
        };
        var camp = Camp(t, saved: []);
        camp.Dialog.Text.Put(18, 1, "THE PARTY MAKES CAMP...", 10);
        Assert.True(CampScreens.Save(camp));
        Assert.Equal(cotab, !camp.Dialog.Text.IsEmpty);
    }

    [Fact]
    public void Cast_cure_light_wounds_on_a_picked_member_uses_the_spell()
    {
        var a = Member("ANNA");
        var b = Member("BORN");
        a[0x17] = 3;                    // CLW memorised
        b[0x32] = 10;                   // HP max 10
        b[0x11B] = 2;                   // HP 2
        var (t, s) = Context(new Script(
            2, 0,                       // MAGIC, CAST
            new ListAnswer(0, 1),       // spell 3 (row 0 is the heading)
            null,                       // "casts" pause
            ChoiceRequest.NextMember,   // START's member pick (0x37E8) from the caster: End to BORN
            0,                          // Select
            null,                       // START 0x2EEA's healed words, the pause
            null,                       // nothing memorised now: "has no spells memorized" pause
            5, 5), a, b);
        VenueScreens.Camp(Camp(t));
        Assert.True((a[0x17] & 0x80) != 0); // the shell keeps the cast spell pending for the next rest (s196)
        Assert.Equal(3, b[0x11B]);      // 1d8 with every draw 0 → 1
        Assert.Equal(0, s.Left);
        var pick = s.Asked.OfType<ChoiceRequest>().First(r => r.Items.Contains("SELECT"));
        Assert.Equal(["SELECT", "EXIT"], pick.Items);
        Assert.True(pick.PartySelect);
        Assert.Equal(0, t.Party.CurrentIndex);      // the caster stays current (DS:5D92 is not changed)
    }

    /// <summary>
    /// Curse's Cast <c>tpov_009d:04d5</c> keeps its list position word through the loop (−1 once before it, read s131):
    /// after a cast the list opens on the row picked last (DOSBox-X s131, the overland camp: Cure Light Wounds cast, the
    /// list back with Cause Light Wounds lit in its place). PoR's 0x17CD2 starts each list afresh.
    /// </summary>
    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)] // PoR starts afresh: the shell's list opens on its first spell (row 0 is the level's heading)
    public void Curses_cast_list_comes_back_on_the_row_picked(bool cotab, int secondSelected)
    {
        var a = Member("ANNA");
        a[0x17] = 3;                    // CLW memorised twice: the list keeps a row 2 after the cast
        a[0x18] = 3;
        a[0x19] = 3;
        var lists = new List<ListRequest>();
        object? Ask(PlayerRequest r)
        {
            switch (r)
            {
                case ListRequest l:
                    lists.Add(l);
                    return lists.Count == 1 ? new ListAnswer(0, 2) : new ListAnswer(l.Actions.Count - 1, 0);
                case ChoiceRequest c when c.Items.Contains("SELECT"):
                    return 0;
                default:
                    return null;
            }
        }
        var p = new EclParty();
        p.Members.Add(a);
        p.CurrentIndex = 0;
        var t = new TradeContext
        {
            Dialog = new Dialog(Ask, new TextWindow()), Text = new GameText(), Party = p, Pool = new uint[7], Treasure = [],
            Random = n => 0,
        };
        CampScreens.CastMenu(Camp(t, cotab: cotab));
        Assert.Equal(2, lists.Count);
        Assert.Equal(secondSelected, lists[1].Selected);
    }

    [Fact]
    public void A_combat_only_spell_offers_to_lose_it()
    {
        var a = Member("ANNA");
        a[0x17] = 15;
        var (t, s) = Context(new Script(
            2, 0, new ListAnswer(0, 1), // MAGIC, CAST, spell 15
            0,                          // Lose it? YES
            null,                       // nothing memorised now: message key
            5, 5), a);
        VenueScreens.Camp(Camp(t));
        Assert.True((a[0x17] & 0x80) != 0); // the shell keeps the cast spell pending for the next rest (s196)
        Assert.Equal(0, s.Left);
    }

    /// <summary>The Items page's Use outside a fight (0x222F0 → 0x22AC4 → 0x27C38 with DS:6DBF = 1, s49): a readied
    /// wand of the combat-only spell 15 asks "Use it?"; Yes spends a charge with no effect, No keeps it; an item not
    /// readied only gets the message.</summary>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    public void A_combat_only_item_asks_use_it_and_yes_spends_a_charge(int answer, int chargesLeft)
    {
        var a = Member("ANNA");
        var types = new byte[BaseItemTable.EntrySize * BaseItemTable.Count];
        types[7 * BaseItemTable.EntrySize + BaseItemTable.Slot] = 2;
        var wand = new byte[63];
        (wand[0x2E], wand[0x34], wand[0x3D], wand[0x3C], wand[0x39]) = (7, 1, 15, 2, 1);
        a.Items.Add(wand);
        var s = new Script(null, answer); // the item message's pause, Use it?
        var p = new EclParty();
        p.Members.Add(a);
        p.CurrentIndex = 0;
        var t = new TradeContext
        {
            Dialog = new Dialog(s.Ask, new TextWindow()),
            Text = new GameText(),
            Party = p,
            Pool = new uint[7],
            Treasure = [],
            Random = n => 0,
            ItemTypes = new BaseItemTable(types),
            Memory = new EclMemory { GameSpeed = 0 }, // a camp has a game; speed 0: the messages' pauses wait nothing
        };
        var camp = Camp(t);
        CampScreens.UseItem(camp, a, wand);
        Assert.Equal(chargesLeft, wand[0x3C]);
        Assert.Equal(0, s.Left);
        var yesNo = s.Asked.OfType<ChoiceRequest>().Single();
        Assert.Contains(t.Text[Msg.UseIt].Trim(), yesNo.ToString() ?? "");

        wand[0x34] = 0; // not readied: the message only
        CampScreens.UseItem(camp, a, wand);
        Assert.Equal(chargesLeft, wand[0x3C]);
        Assert.Equal(0, s.Left);
    }
    /// <summary>PoR DOS 0x22AC4 outside a fight (read s173): the power item's name through START 0xFE2 at row 22,
    /// column 1, with no label (the fight's label at GAME.OVR 0x22ABE is drawn only in a fight).</summary>
    [Fact]
    public void A_power_item_used_in_camp_shows_its_name_on_row_22_without_the_label()
    {
        var a = Member("ANNA");
        var types = new byte[BaseItemTable.EntrySize * BaseItemTable.Count];
        types[7 * BaseItemTable.EntrySize + BaseItemTable.Slot] = 2;
        var wand = new byte[63];
        (wand[0x2E], wand[0x34], wand[0x3D], wand[0x3C], wand[0x39]) = (7, 1, 15, 2, 1);
        a.Items.Add(wand);
        var s = new Script(null, 1); // the item message's pause, Use it? No
        var window = new TextWindow();
        string? row22 = null;
        var p = new EclParty();
        p.Members.Add(a);
        p.CurrentIndex = 0;
        var t = new TradeContext
        {
            Dialog = new Dialog(r => { row22 ??= window.Lines[22 - TextWindow.Top]; return s.Ask(r); }, window),
            Text = new GameText(),
            Party = p,
            Pool = new uint[7],
            Treasure = [],
            Random = n => 0,
            ItemTypes = new BaseItemTable(types),
            Memory = new EclMemory { GameSpeed = 0 },
        };
        var camp = Camp(t);
        CampScreens.UseItem(camp, a, wand);
        string label = camp.Resources.CombatTexts[CombatMsg.ItemLabel];
        Assert.False(string.IsNullOrWhiteSpace(row22));
        Assert.Equal(t.ItemName(wand), row22!.Trim());
        Assert.DoesNotContain(label.Trim(), row22);
    }

    /// <summary>
    /// DS:6DB5, the remembered target, is a program global (read s51: written only by the start-up 0x2A42B, the Cast menu
    /// 0x17CE3, the camp's end 0x197E9, 0x27AA9 and the member pick it hands it to). The command line's View builds a
    /// new camp context for each V, so the target lives on the game's spell globals: a wand's second Use, from a new
    /// context on the same game memory, starts its pick on the member the first Use chose; the Cast menu clears it.
    /// </summary>
    [Fact]
    public void The_remembered_target_carries_over_to_the_next_use_and_the_cast_menu_clears_it()
    {
        var a = Member("ANNA");
        var b = Member("BO");
        var types = new byte[BaseItemTable.EntrySize * BaseItemTable.Count];
        types[7 * BaseItemTable.EntrySize + BaseItemTable.Slot] = 2;
        var wand = new byte[63];
        (wand[0x2E], wand[0x34], wand[0x3D], wand[0x3C], wand[0x39]) = (7, 1, 3, 5, 1); // spell 3: one member
        a.Items.Add(wand);
        var memory = new EclMemory();
        var lit = new List<EclCharacter?>();
        bool talking = false; // the Items page's text over the page (CharacterView sets it around Use)

        CampContext Use(params object?[] answers)
        {
            var s = new Script(answers);
            var p = new EclParty();
            p.Members.AddRange([a, b]);
            p.CurrentIndex = 0;
            var t = new TradeContext
            {
                Dialog = new Dialog(s.Ask, new TextWindow()),
                Text = new GameText(),
                Party = p,
                Pool = new uint[7],
                Treasure = [],
                Random = n => 0,
                ItemTypes = new BaseItemTable(types),
                // The pick redraws the venue's screen (0x27AFA; DOSBox-X s51): the page's text no longer talks over it.
                RosterDrawnLit = who => { Assert.False(talking); lit.Add(who); },
                TalkOverItemsPage = on => talking = on,
            };
            var camp = Camp(t, memory);
            talking = true;
            CampScreens.UseItem(camp, a, wand);
            Assert.Equal(0, s.Left);
            return camp;
        }

        Use(null, ChoiceRequest.NextMember, 0, null); // the item message's pause; End → BO; Select; the heal message
        Assert.Equal([a, b], lit);                  // the first pick starts on the caster (0x27ABF)
        Assert.Same(b, memory.SpellGlobals.Ds6DB5);
        Assert.Equal(4, wand[0x3C]);

        lit.Clear();
        Use(null, 0, null);                         // a new context (the next V): Select at once
        Assert.Equal([b], lit);                     // the pick starts on BO
        Assert.Same(b, memory.SpellGlobals.Ds6DB5);
        Assert.Equal(3, wand[0x3C]);

        // The command line's C (Cast 0x17CD2) clears it at once (0x17CE3): nothing memorised, the message and out.
        var (t2, s2) = Context(new Script(new object?[] { null }), a, b);
        CampScreens.CastMenu(Camp(t2, memory));
        Assert.Null(memory.SpellGlobals.Ds6DB5);
        Assert.Equal(0, s2.Left);

        // The camp keeps it while it runs and clears it at its end (0x197E9).
        memory.SpellGlobals.Ds6DB5 = b;
        var (t3, s3) = Context(new Script(5), a, b); // EXIT
        Assert.False(VenueScreens.Camp(Camp(t3, memory)));
        Assert.Null(memory.SpellGlobals.Ds6DB5);
        Assert.Equal(0, s3.Left);
    }

    /// <summary>
    /// Curse's Cast <c>tpov_009d:04d5</c> with nothing memorised (s116, DOSBox-X save A, Mathew, command line C at
    /// speed 4): "has no spells memorized" for DS:4FC2 × 100 ms (<c>tpov_00ed:1788</c> mode 1 → <c>root:57f9</c>), no key,
    /// row 24 as it was (the command line, CAST lit), no redraw, then the command line with its first word lit
    /// (DS:72AE := 1). PoR's 0x17CD2: 225 ms a step, row 24 not kept, the cell left.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_empty_cast_flashes_the_no_spells_line_for_the_game_speed(bool cotab)
    {
        var (t, s) = Context(new Script(new object?[] { null }), Member("MATHEW"));
        int cellFirst = 0, redraws = 0;
        var camp = Camp(t, new EclMemory { GameSpeed = 4 }, cotab: cotab, cellFirst: () => cellFirst++,
            interfaceRedraw: () => redraws++);
        CampScreens.CastMenu(camp);
        Assert.Equal(0, s.Left);
        var d = Assert.IsType<DelayRequest>(Assert.Single(s.Asked));
        Assert.Equal(TimeSpan.FromMilliseconds(400), d.Duration);
        Assert.Equal(cotab, d.KeepCommandLine);
        Assert.Equal(cotab ? 1 : 0, cellFirst);
        Assert.Equal(0, redraws);
    }

    /// <summary>
    /// Curse's cast over the spell list (s116, DOSBox-X: Philippe's Detect Magic and Read Magic from the command line):
    /// <c>root:17fd</c> clears (1, 17)–(38, 22) with no frame (<see cref="TradeContext.ShowPageCleared"/>; PoR frames the
    /// box, <see cref="TradeContext.ShowPageUnder"/>); the no-spells line after the last spell holds speed × 100 ms over
    /// the stale list the same way; a list was drawn, so the redraw runs and the cell is not reset.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_cast_over_the_list_clears_the_box_with_no_frame_on_curse(bool cotab)
    {
        var a = Member("ANNA");
        a[0x17] = 15;                   // a combat-only spell: the lose question, no routine
        var (t0, s) = Context(new Script(
            new ListAnswer(0, 1),       // spell 15
            0,                          // Lose it? YES
            null), a);                  // nothing memorised now: the message's hold
        var under = new List<(string, bool)>();
        var t = new TradeContext
        {
            Dialog = t0.Dialog, Text = t0.Text, Party = t0.Party, Pool = t0.Pool, Treasure = t0.Treasure, Random = t0.Random,
            ShowPageUnder = p => under.Add(("framed", p is not null)),
            ShowPageCleared = p => under.Add(("cleared", p is not null)),
        };
        int cellFirst = 0, redraws = 0;
        var camp = Camp(t, new EclMemory { GameSpeed = 4 }, cotab: cotab, cellFirst: () => cellFirst++,
            interfaceRedraw: () => redraws++);
        CampScreens.CastMenu(camp);
        Assert.Equal(0, s.Left);
        Assert.True((a[0x17] & 0x80) != 0); // the shell keeps the cast spell pending for the next rest (s196)
        var kind = cotab ? "cleared" : "framed";
        Assert.Equal([(kind, true), ("framed", false), (kind, true), ("framed", false)], under);
        Assert.Equal(0, cellFirst);
        Assert.Equal(1, redraws);
        var hold = Assert.IsType<DelayRequest>(s.Asked.Last());
        Assert.Equal(TimeSpan.FromMilliseconds(400), hold.Duration);
    }

    /// <summary>
    /// Curse's refusal check <c>tpov_009d:03a0</c> (s117) shows its line through <c>tpov_00ed:1788</c> mode 1: speed ×
    /// 100 ms, row 24 kept; Cast sets DS:72AE := 1 before the check (<c>:04ec</c>), so a refused Cast still puts the
    /// shared cell on the first word; nothing was drawn, no redraw. PoR: 225 ms × speed, the cell left.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_refused_cast_holds_the_game_speed_and_resets_the_menu_cell_on_curse(bool cotab)
    {
        var m = Member("MATHEW");
        m[0x10D] = 0; // not in play
        var (t, s) = Context(new Script(new object?[] { null }), m);
        int cellFirst = 0, redraws = 0;
        var camp = Camp(t, new EclMemory { GameSpeed = 4 }, cotab: cotab, cellFirst: () => cellFirst++,
            interfaceRedraw: () => redraws++);
        CampScreens.CastMenu(camp);
        Assert.Equal(0, s.Left);
        var d = Assert.IsType<DelayRequest>(Assert.Single(s.Asked));
        Assert.Equal(TimeSpan.FromMilliseconds(400), d.Duration);
        Assert.Equal(cotab, d.KeepCommandLine);
        Assert.Equal(cotab ? 1 : 0, cellFirst);
        Assert.Equal(0, redraws);
    }

    /// <summary>
    /// Curse's Memorize <c>tpov_009d:0955</c> stores DS:72AE := 1 once its check passed (<c>:0972</c>; a refusal jumps
    /// to the end before it), so after the no-slots line (<c>tpov_00ed:1788</c> mode 1, speed × 100 ms) the Magic menu
    /// comes back with CAST lit (DOSBox-X s134, the 80-forest camp: Mathew, a paladin 5). Scribe has no such store:
    /// after "has no copyable scrolls" SCRIBE stays lit. PoR's 0x1813B / 0x1838C leave the cell.
    /// </summary>
    [Theory]
    [InlineData(true, false, 1)]
    [InlineData(false, false, 0)]
    [InlineData(true, true, 0)]
    public void Memorize_with_no_slots_puts_the_menu_cell_on_cast_on_curse(bool cotab, bool refused, int expected)
    {
        var m = Member("MATHEW");
        if (refused)
            m[0x10D] = 0; // not in play: the check's refusal, before the store
        var (t, s) = Context(new Script(new object?[] { null }), m);
        int cellFirst = 0;
        var camp = Camp(t, new EclMemory { GameSpeed = 4 }, cotab: cotab, cellFirst: () => cellFirst++);
        CampScreens.Memorise(camp);
        Assert.Equal(0, s.Left);
        var d = Assert.IsType<DelayRequest>(Assert.Single(s.Asked));
        Assert.Equal(TimeSpan.FromMilliseconds(400), d.Duration);
        Assert.Equal(expected, cellFirst);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Scribe_with_no_scrolls_leaves_the_menu_cell(bool cotab)
    {
        var (t, s) = Context(new Script(new object?[] { null }), Member("MATHEW"));
        int cellFirst = 0;
        var camp = Camp(t, new EclMemory { GameSpeed = 4 }, cotab: cotab, cellFirst: () => cellFirst++);
        CampScreens.Scribe(camp);
        Assert.Equal(0, s.Left);
        Assert.IsType<DelayRequest>(Assert.Single(s.Asked));
        Assert.Equal(0, cellFirst);
    }

    /// <summary>
    /// Curse's rest lines (s117): the finishes' "has memorized" / "has scribed" (<c>tpov_00c2:648d</c>), the heal line
    /// (<c>tpov_00b6:08a1</c>) and the interruption (<c>tpov_00b6:0cef</c>) all hold <c>root:57f9</c>, speed × 100 ms,
    /// and ask no key (DOSBox-X: Philippe's two spells 0.39 s each at speed 4). PoR's DOS program holds PauseOnly
    /// (START 0x7E4E, speed × 225 ms) at the same three places and reads no key either (s127: 0x2463D, 0x2A332,
    /// 0x24A66; DOSBox-X: the heal line 0.90 s at speed 4).
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_rest_lines_hold_the_game_speed_with_no_key(bool cotab)
    {
        var who = Member("PHILIPPE");
        var (t, s) = Context(new Script(null, null, null, null), who);
        var camp = Camp(t, new EclMemory { GameSpeed = 4 }, cotab: cotab);
        var ui = new CampScreens.RestUi(camp);
        ui.Memorised(who, 3);
        Assert.Single(s.Asked);
        ui.Scribed(who, 5);
        ui.PartyHealed(true);
        ui.Interrupted();
        Assert.Equal(4, s.Asked.Count);
        foreach (var r in s.Asked)
            Assert.Equal(TimeSpan.FromMilliseconds(400), Assert.IsType<DelayRequest>(r).Duration);
    }

    /// <summary>
    /// Curse's rest has no wait of its own (DOSBox-X s122, 3000 cycles: a day's 57 rest-time lines one per screen
    /// refresh, 0.86 s), nor has PoR's (0x24A66; DOSBox-X s125: a line every refresh, 3 ms a tick): the Client takes
    /// one frame per line it draws, not one per tick.
    /// </summary>
    [Theory]
    [InlineData(true, 57)]
    [InlineData(false, 57)]
    public void A_days_rest_takes_a_frame_per_line(bool cotab, int frames)
    {
        var polls = new List<DelayRequest>();
        var t = new TradeContext
        {
            Dialog = new Dialog(r =>
            {
                if (r is DelayRequest { ReportInput: true } d)
                {
                    polls.Add(d);
                    return false;
                }
                return null;
            }, new TextWindow()),
            Text = new GameText(),
            Party = new EclParty(),
            Pool = new uint[7],
            Treasure = [],
            Random = n => 0,
        };
        t.Party.Members.Add(Member("ANNA"));
        t.Party.CurrentIndex = 0;
        var camp = Camp(t, new EclMemory { GameSpeed = 4 }, cotab: cotab);
        var ui = new CampScreens.RestUi(camp);
        int lines = 0;
        for (int tick = 1; tick <= 288; tick++) // CampRest.Run's order: the key poll, then every 5th tick the line
        {
            Assert.False(ui.StopAsked());
            if (tick % 5 == 0)
            {
                ui.ShowRestTime();
                lines++;
            }
        }
        Assert.Equal(57, lines);
        Assert.Equal(frames, polls.Count);
        Assert.All(polls, d => Assert.Equal(TimeSpan.Zero, d.Duration));
    }

    [Fact]
    public void A_key_stops_curses_rest_at_the_frame_after_a_line()
    {
        var (t, s) = Context(new Script(true, 0), Member("ANNA"));
        var ui = new CampScreens.RestUi(Camp(t, new EclMemory { GameSpeed = 4 }, cotab: true));
        for (int tick = 1; tick <= 5; tick++)
            Assert.False(ui.StopAsked());      // no line yet: no frame, nothing asked
        Assert.Empty(s.Asked);
        ui.ShowRestTime();
        Assert.True(ui.StopAsked());           // the key, then "Stop resting?" YES
        Assert.Equal(0, s.Left);
    }

    /// <summary>Curse's rest-time menu <c>tpov_00b6:0751</c> (CS:070A): D is Days, A adds, S subtracts; PoR's line is hot
    /// on Y, I and D. Both in the shell's order, so the roles go by position (<see cref="GoldBox.Core.Shell.ShellRest.Roles"/>).</summary>
    [Fact]
    public void The_rest_menu_of_curse_takes_its_roles_by_position()
    {
        var (items, keys) = CampScreens.RestUi.RestMenu("Rest Days Hours Mins Add Subtract Exit");
        Assert.Equal(["REST", "DAYS", "HOURS", "MINS", "ADD", "SUBTRACT", "EXIT"], items);
        Assert.Equal("RDHMASE", keys);
        Assert.Equal(RestTimeMenu.Key.Days, GoldBox.Core.Shell.ShellRest.Key(keys.IndexOf('D')));
        (_, keys) = CampScreens.RestUi.RestMenu("Rest daYs Hrs Mins Inc Dec Exit");
        Assert.Equal("RYHMIDE", keys);
        Assert.Equal(RestTimeMenu.Key.Dec, GoldBox.Core.Shell.ShellRest.Key(keys.IndexOf('D')));
    }
}
