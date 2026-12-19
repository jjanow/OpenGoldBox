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

        /// <summary>The text window to read at each request (set by <see cref="Context"/>).</summary>
        public TextWindow? Window { get; set; }

        /// <summary>What was on screen at each request: the text window's rows, a key prompt or a bottom line, joined
        /// with single spaces and upper-cased (where and how it shows is the shell's own, s193).</summary>
        public List<string> Seen { get; } = [];

        public object? Ask(PlayerRequest r)
        {
            Asked.Add(r);
            var parts = new List<string>();
            if (Window is { } w)
                for (int row = 0; row < 25; row++)
                    parts.Add(new string(Enumerable.Range(0, 40).Select(c => w.Cell(row, c).Char is var ch && ch != '\0' ? ch : ' ').ToArray()));
            if (r is KeyRequest { Prompt: { } prompt })
                parts.Add(prompt);
            if (r is DelayRequest { BottomLine: { } bottom })
                parts.Add(bottom.Text);
            Seen.Add(Squash(string.Join(' ', parts)));
            if (_answers.Count == 0)
                throw new InvalidOperationException($"no answer left for {r}");
            return _answers.Dequeue();
        }

        public int Left => _answers.Count;

        /// <summary>Whether <paramref name="text"/> was on screen at any request.</summary>
        public bool Showed(string text) => Seen.Any(x => x.Contains(Squash(text)));
    }

    private static string Squash(string s) =>
        string.Join(' ', s.ToUpperInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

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
        s.Window = new TextWindow();
        return (new TradeContext
        {
            Dialog = new Dialog(s.Ask, s.Window),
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
        var fx = new EffectHandlers(_ => 0) { List = () => t.Party.Members, CurrentCharacter = () => t.Party.Current, KeepCastDefault = true }; // the shell keeps cast spells (s196)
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
    /// Scribe's refusal of a spell already known (s132, DOSBox-X: Philippe's scroll with Charm Person, known; Curse
    /// <c>tpov_009d:0bab</c>, PoR 0x18318): the refusal line is shown, nothing is marked, and the scroll list comes
    /// back. How the line shows (a hold or a key, over the list or alone) is the shell's own (s193).
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Scribing_a_known_scroll_spell_is_refused_and_the_list_comes_back(bool cotab)
    {
        var a = Member("PHILIPPE");
        a[0x32 + 15] = 1;               // knows spell 15
        var scroll = new byte[63];
        (scroll[0x2E], scroll[0x3C]) = (99, 15); // a readable scroll of spell 15
        a.Items.Add(scroll);
        var (t, s) = Context(new Script(
            new ListAnswer(0, 1),       // the scroll list: row 0 is the level heading, row 1 spell 15
            null,                       // the refusal line
            new ListAnswer(1, 0)), a);  // EXIT
        var camp = Camp(t, new EclMemory { GameSpeed = 4 }, cotab: cotab);
        CampScreens.Scribe(camp);
        Assert.Equal(0, s.Left);
        Assert.Equal(15, scroll[0x3C]); // nothing marked
        Assert.True(s.Showed(camp.Text[Msg.AlreadyKnow]));
        Assert.IsType<ListRequest>(s.Asked[2]); // the list again
        Assert.Equal(1, a[0x32 + 15]);  // known as before, nothing learned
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
    /// The camp's save (Curse <c>tpov_00a1:3f5e</c>, PoR 0x1FD3E) writes the slot picked, then the quit question, for
    /// every game; whether its line goes on row 24 or in the text window is the shell's own (s193).
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_camp_save_writes_the_slot_picked_then_asks_to_quit(bool cotab)
    {
        var (t, s) = Context(new Script(
            0, 1,                       // SAVE, slot B
            1,                          // Quit to DOS? NO
            5), Member("ANNA"));
        t = new TradeContext
        {
            Dialog = t.Dialog, Text = t.Text, Party = t.Party, Pool = t.Pool, Treasure = t.Treasure, Random = t.Random,
            Cotab = cotab,
        };
        var saved = new List<char>();
        VenueScreens.Camp(Camp(t, saved: saved, cotab: cotab));
        Assert.Equal(['B'], saved);
        Assert.Equal(0, s.Left);
        Assert.Equal(4, s.Asked.Count); // the camp menu, the slot, the quit question, the camp menu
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
    /// Cast's loop (Curse <c>tpov_009d:04d5</c>, PoR 0x17CD2): after a cast the list comes back and the next cast works.
    /// Which row the list opens on is one shell choice for every game (s193), not pinned here.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void After_a_cast_the_list_comes_back_and_the_next_cast_works(bool cotab)
    {
        var a = Member("ANNA");
        a[0x17] = 3;                    // CLW memorised three times
        a[0x18] = 3;
        a[0x19] = 3;
        var lists = new List<ListRequest>();
        object? Ask(PlayerRequest r)
        {
            switch (r)
            {
                case ListRequest l:
                    lists.Add(l);
                    // the first two lists: a CLW row (row 0 is the level's heading); then EXIT
                    return lists.Count <= 2 ? new ListAnswer(0, 1) : new ListAnswer(l.Actions.Count - 1, 0);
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
        Assert.Equal(3, lists.Count);
        // two of the three are cast (kept pending for the next rest, s196), one is left
        Assert.Equal(2, new[] { a[0x17], a[0x18], a[0x19] }.Count(v => (v & 0x80) != 0));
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
    /// Cast with nothing memorised (Curse <c>tpov_009d:04d5</c>, s116; PoR 0x17CD2): "has no spells memorized" is shown,
    /// nothing is cast, and Cast returns to the camp menu. Row 24, the menu cell and the hold are the shell's (s193).
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_empty_cast_shows_the_no_spells_line_and_casts_nothing(bool cotab)
    {
        var (t, s) = Context(new Script(new object?[] { null }), Member("MATHEW"));
        var camp = Camp(t, new EclMemory { GameSpeed = 4 }, cotab: cotab);
        CampScreens.CastMenu(camp);
        Assert.Equal(0, s.Left);
        Assert.Single(s.Asked);
        Assert.True(s.Showed(camp.Text[Msg.NoSpellsMemorised]));
    }

    /// <summary>
    /// A cast from the spell list (s116, DOSBox-X: Philippe's Detect Magic and Read Magic from the command line): the
    /// cast happens, and the no-spells line follows the last one. Whether the box is cleared or framed under it is the
    /// shell's own (s193).
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_cast_from_the_list_is_followed_by_the_no_spells_line(bool cotab)
    {
        var a = Member("ANNA");
        a[0x17] = 15;                   // a combat-only spell: the lose question, no routine
        var (t, s) = Context(new Script(
            new ListAnswer(0, 1),       // spell 15
            0,                          // Lose it? YES
            null), a);                  // nothing memorised now: the line
        var camp = Camp(t, new EclMemory { GameSpeed = 4 }, cotab: cotab);
        CampScreens.CastMenu(camp);
        Assert.Equal(0, s.Left);
        Assert.True((a[0x17] & 0x80) != 0); // the shell keeps the cast spell pending for the next rest (s196)
        Assert.Contains(Squash(camp.Text[Msg.NoSpellsMemorised]), s.Seen[^1]);
    }

    /// <summary>
    /// Cast refused by the check (Curse <c>tpov_009d:03a0</c>, s117; PoR 0x17B9D) for a member not in play: the refusal
    /// line is shown and Cast returns to the camp menu. The hold, row 24 and the menu cell are the shell's (s193).
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_refused_cast_shows_the_refusal_and_returns(bool cotab)
    {
        var m = Member("MATHEW");
        m[0x10D] = 0; // not in play
        m[0x17] = 3;  // one CLW memorised: not spent
        var (t, s) = Context(new Script(new object?[] { null }), m);
        var camp = Camp(t, new EclMemory { GameSpeed = 4 }, cotab: cotab);
        CampScreens.CastMenu(camp);
        Assert.Equal(0, s.Left);
        Assert.Single(s.Asked);
        Assert.True(s.Showed(camp.Text[Msg.NoCondition]));
        Assert.Equal(3, m[0x17]);
    }

    /// <summary>
    /// Memorize with no slots (Curse <c>tpov_009d:0955</c>, DOSBox-X s134; PoR 0x1813B): the no-slots line is shown and
    /// nothing is memorised; a member not in play gets the refusal instead. The menu cell is the shell's (s193).
    /// </summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public void Memorize_with_no_slots_shows_its_line_and_memorises_nothing(bool cotab, bool refused)
    {
        var m = Member("MATHEW");
        if (refused)
            m[0x10D] = 0; // not in play: the check's refusal
        var (t, s) = Context(new Script(new object?[] { null }), m);
        var camp = Camp(t, new EclMemory { GameSpeed = 4 }, cotab: cotab);
        CampScreens.Memorise(camp);
        Assert.Equal(0, s.Left);
        Assert.Single(s.Asked);
        Assert.True(s.Showed(camp.Text[refused ? Msg.NoCondition : Msg.CannotMemorise]));
        Assert.Equal(0, m[0x17]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Scribe_with_no_scrolls_shows_its_line_and_changes_nothing(bool cotab)
    {
        var m = Member("MATHEW");
        var (t, s) = Context(new Script(new object?[] { null }), m);
        var camp = Camp(t, new EclMemory { GameSpeed = 4 }, cotab: cotab);
        CampScreens.Scribe(camp);
        Assert.Equal(0, s.Left);
        Assert.Single(s.Asked);
        Assert.True(s.Showed(camp.Text[Msg.NoCopyableScrolls]));
        Assert.Empty(m.Items);
    }

    /// <summary>
    /// The rest lines ("has memorized", "has scribed", the heal line, the interruption) ask no key and hold
    /// <see cref="ShellTiming.Message"/>: one shell rule for every game (s193).
    /// </summary>
    [Fact]
    public void The_rest_lines_hold_the_message_time_with_no_key()
    {
        var who = Member("PHILIPPE");
        var (t, s) = Context(new Script(null, null, null, null), who);
        var camp = Camp(t, new EclMemory { GameSpeed = 4 });
        var ui = new CampScreens.RestUi(camp);
        ui.Memorised(who, 3);
        Assert.Single(s.Asked);
        ui.Scribed(who, 5);
        ui.PartyHealed(true);
        ui.Interrupted();
        Assert.Equal(4, s.Asked.Count);
        foreach (var r in s.Asked)
            Assert.Equal(ShellTiming.Message(4), Assert.IsType<DelayRequest>(r).Duration);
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
