using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>SotSB's camp, shop, temple and vault screens (docs/re/sotsb-town.md) driven headless with scripted answers on
/// SotSB records (no window, no game files).</summary>
public class SotsbTownScreenTests
{
    /// <summary>Answers choices and pages from a queue; key waits, delays and the like pass with null.</summary>
    private sealed class Script(params object?[] answers)
    {
        private readonly Queue<object?> _answers = new(answers);
        public List<PlayerRequest> Asked { get; } = [];

        public object? Ask(PlayerRequest r)
        {
            Asked.Add(r);
            if (r is not (ChoiceRequest or ListRequest))
                return null;
            if (_answers.Count == 0)
                throw new InvalidOperationException($"no answer left for {r}");
            return _answers.Dequeue();
        }

        public int Left => _answers.Count;
    }

    private static EclCharacter Member(string name)
    {
        var c = new EclCharacter(null, EclCharacter.SotsbRecordSize) { Name = name };
        c[CreatureField.Status] = 0;
        c[CreatureField.InPlay] = 1;
        return c;
    }

    private static TradeContext Trade(Script s, EclMemory m, params EclCharacter[] members)
    {
        var p = new EclParty();
        p.Members.AddRange(members);
        p.CurrentIndex = 0;
        m.Party = p;
        return new TradeContext
        {
            Dialog = new Dialog(s.Ask, new TextWindow()) { SotsbMemberKeys = () => true },
            Text = new GameText(),
            Party = p,
            Pool = new uint[7],
            Treasure = [],
            Random = _ => 0,
            Sotsb = true,
            Effects = new EffectHandlers(_ => 0) { List = () => p.Members, CurrentCharacter = () => p.Current, Sotsb = true },
        };
    }

    [Fact]
    public void The_camp_alters_the_level_counts_the_save_and_refuses_fix()
    {
        var m = new EclMemory(profile: EclProfiles.Sotsb13);
        var s = new Script(
            4,    // Alter
            4, 3, // Level, ADEPT
            6,    // Exit (the shell's Alter: word 6)
            0, 1, // Save, slot B
            1,    // quit to DOS? No
            5,    // Fix (refused)
            6);   // Exit
        var t = Trade(s, m, Member("ANNA"));
        var level = DifficultyLevel.Veteran;
        int counted = 0;
        var saved = new List<char>();
        var refused = new List<string>();
        var state = new CampState();
        var spells = new CampSpells(new SpellTable(new Dictionary<int, SpellInfo>()), _ => false);
        var camp = new CampContext
        {
            Trade = t,
            State = state,
            Spells = spells,
            Rest = new CampRest(m, state, spells, _ => 0, (c, e) => c.Effects.Remove(e), _ => false),
            Memory = m,
            Sotsb = true,
            Refuse = refused.Add,
            SaveCount = () => counted++,
            Save = k =>
            {
                saved.Add(k);
                return null;
            },
            Care = new CampCareOptions { Level = () => level, SetLevel = l => level = l },
        };
        Assert.False(VenueScreens.Camp(camp, CampScreens.SotsbCampLine));
        Assert.Equal(0, s.Left);
        Assert.Equal(DifficultyLevel.Adept, level);
        Assert.Equal(1, counted);
        Assert.Equal(['B'], saved);
        Assert.Equal(["the camp's Fix"], refused);
        // The camp menu tpov_00e1:30df and Level tpov_00e1:1db0 pass extended keys to SotSB's pick tpov_0100:39ae.
        var menus = s.Asked.OfType<ChoiceRequest>().ToList();
        Assert.True(menus[0].SotsbMemberKeys && menus[0].ExtendedKeysPickFirst);
        Assert.Equal(ChoiceRequest.NextMember, menus[0].DownAnswer);
        Assert.Contains(menus, r => r.Items.Contains("ADEPT") && r.SotsbMemberKeys);
        Assert.Equal(1, m.CotabAnimationOn); // the shell's Alter leaves ANIM as the player set it (SotSB's set it on entry)
        // the camp line has no prompt
        Assert.All(s.Asked.OfType<ChoiceRequest>().Where(r => r.Items.Contains("FIX")), r => Assert.True(string.IsNullOrEmpty(r.MenuPrompt)));
    }

    /// <summary>
    /// SotSB Amiga v1.0's camp Load (<c>h0:2516</c>, the line "Save View Magic Rest Alt Fix Load Exit"): with a member and
    /// no save written in this camp "Game not saved.  Load anyway?"; N: the camp goes on; Y: the camp ends with the load
    /// taken (the host's removal, load and start-up menu). After a save in the camp (<c>h0:27e30</c> sets the flag) no
    /// question. DOS's line has no Load.
    /// </summary>
    [Fact]
    public void The_amiga_camp_load_asks_when_unsaved_and_ends_the_camp()
    {
        Assert.DoesNotContain("Load", CampScreens.SotsbCampLine);
        foreach (var (answers, taken, questions) in new (object?[], bool, int)[]
                 {
                     ([6, 1, 7], false, 1),   // Load, load anyway? N, Exit
                     ([6, 0], true, 1),       // Load, Y: the camp ends
                     ([0, 0, 1, 6], true, 0), // Save, slot A, quit? N; Load: no question
                 })
        {
            var m = new EclMemory(profile: EclProfiles.Sotsb13);
            var s = new Script(answers);
            var t = Trade(s, m, Member("ANNA"), Member("BRAN"));
            var state = new CampState();
            var spells = new CampSpells(new SpellTable(new Dictionary<int, SpellInfo>()), _ => false);
            var camp = new CampContext
            {
                Trade = t,
                State = state,
                Spells = spells,
                Rest = new CampRest(m, state, spells, _ => 0, (c, e) => c.Effects.Remove(e), _ => false),
                Memory = m,
                Sotsb = true,
                SaveCount = () => { },
                Save = _ => null,
                SotsbLoadQuestion = () => "Game not saved.  Load anyway? ",
            };
            Assert.False(VenueScreens.Camp(camp, CampScreens.SotsbAmigaCampLine));
            Assert.Equal(0, s.Left);
            Assert.Equal(taken, camp.SotsbLoadTaken);
            Assert.Equal(2, t.Party.Members.Count); // the camp removes nobody: the host does
            Assert.Equal(questions, s.Asked.OfType<ChoiceRequest>().Count(r => (r.MenuPrompt ?? "").Contains("load anyway", StringComparison.OrdinalIgnoreCase)));
        }
    }

    [Fact]
    public void The_camp_fix_rests_and_heals_with_the_clerics_cures()
    {
        var m = new EclMemory(profile: EclProfiles.Sotsb13);
        var s = new Script(5, 6); // Fix, Exit
        var cleric = Member("ANNA");
        cleric[CreatureField.Abilities + 2] = 12; // Wisdom
        cleric[CreatureField.ClericSlots] = 2;   // two cleric level 1 slots
        cleric[0x1E] = 3;                        // Cure Light Wounds memorised
        cleric[CreatureField.HpMax] = cleric[CreatureField.Hp] = 10;
        var hurt = Member("BRAN");
        hurt[CreatureField.HpMax] = 30;
        hurt[CreatureField.Hp] = 10;
        var t = Trade(s, m, cleric, hurt);
        var state = new CampState();
        var spells = new CampSpells(new SpellTable(new Dictionary<int, SpellInfo>()), _ => false);
        var refused = new List<string>();
        var camp = new CampContext
        {
            Trade = t,
            State = state,
            Spells = spells,
            Rest = new CampRest(m, state, spells, _ => 0, (c, e) => c.Effects.Remove(e), _ => false),
            Memory = m,
            Effects = t.Effects,
            Sotsb = true,
            Refuse = refused.Add,
            SotsbRandom = _ => 0,
        };
        long before = GoldBox.Core.Explore.GameClock.TotalMinutes(m);
        Assert.False(VenueScreens.Camp(camp, CampScreens.SotsbCampLine));
        Assert.Empty(refused);
        Assert.Equal(0, s.Left);
        // the rest: base 240 + 2 slots × 15; capacity 27 above the 20 missing HP: ÷ (27 div 20 = 1); the second rest
        // has no cure to cast (0 minutes)
        Assert.Equal(270, GoldBox.Core.Explore.GameClock.TotalMinutes(m) - before);
        // 1d8 for the memorised cure and one per slot, every draw 0: 3 HP; the spell stays memorised
        Assert.Equal(13, hurt[CreatureField.Hp]);
        Assert.Equal(3, cleric[0x1E]);
        Assert.Equal(new ushort[7], state.RestTime); // put back after the rests
    }

    [Fact]
    public void Buy_gives_a_67_byte_copy_and_says_so()
    {
        var m = new EclMemory(profile: EclProfiles.Sotsb13);
        var s = new Script(new ListAnswer(0, 0), new ListAnswer(-1, 0));
        var c = Member("ANNA");
        c.SetWord(CreatureField.Money + 8, 10); // 10 platinum = 50 gold
        var t = Trade(s, m, c);
        var sword = new byte[EclCharacter.ItemRecordSize]; // a 63-byte stock record
        sword[0x3A] = 20;
        t.Treasure.Add(sword);
        VenueScreens.Buy(t);
        var item = Assert.Single(c.Items);
        Assert.Equal(SotsbItems.RecordSize, item.Length);
        Assert.Equal(30 / 5, c.Word(CreatureField.Money + 8)); // 50 − 20 gold left
    }

    [Fact]
    public void The_temple_heals_for_free()
    {
        var m = new EclMemory(profile: EclProfiles.Sotsb13);
        var s = new Script(new ListAnswer(0, 2), new ListAnswer(-1, 0)); // Cure Light Wounds, then leave
        var c = Member("ANNA");
        c[CreatureField.HpMax] = 20;
        c[CreatureField.Hp] = 5;
        var t = Trade(s, m, c);
        VenueScreens.HealList(t);
        Assert.Equal(6, c[CreatureField.Hp]); // 1d8 with every draw 0
        Assert.Equal(new uint[7], t.Pool);
        Assert.Equal(0, s.Left);
    }

    [Fact]
    public void The_vault_menu_offers_take_only_with_something_to_take()
    {
        var m = new EclMemory(profile: EclProfiles.Sotsb13);
        var s = new Script(-1, 2); // Escape does nothing; then Exit (View, Pool, Exit)
        var t = Trade(s, m, Member("ANNA"));
        VenueScreens.SotsbVault(t);
        var menus = s.Asked.OfType<ChoiceRequest>().ToList();
        Assert.Equal(["VIEW", "POOL", "EXIT"], menus[^1].Items);
        Assert.Equal(0, s.Left);
    }

    /// <summary>The vault's Take with money in the pool (DOSBox-X s157): the coin list has the words "Select Exit", Return
    /// takes the lit word (Exit first, the menu's cell: Take is word 1), and after a pick the lit word is Select.</summary>
    [Fact]
    public void The_vault_take_lists_coins_with_select_and_exit()
    {
        var m = new EclMemory(profile: EclProfiles.Sotsb13);
        var s = new Script(1, new ListAnswer(0, 0), new ListAnswer(1, 0), 3); // Take; Select gold; Exit; Exit
        var t = Trade(s, m, Member("ANNA"));
        t.Pool[3] = 4;
        VenueScreens.SotsbVault(t);
        var lists = s.Asked.OfType<ListRequest>().ToList();
        Assert.Equal(2, lists.Count);
        Assert.Equal(["SELECT", "EXIT"], lists[0].Actions);
        Assert.False(lists[0].EnterPicks);
        Assert.True(lists[0].ActionFromCell);             // the menu's cell (Take, word 2): Exit on the screen
        Assert.False(lists[1].ActionFromCell);            // after a pick: Select
        Assert.Equal(0, lists[1].SelectedAction);
        Assert.Equal(0, s.Left);
    }

    /// <summary>The shop's and the temple's Take (tpov_013c:0da4 → tpov_016b:13ee): the coin list has the words "Select
    /// Exit", Return takes the lit word, the list opens on the shared cell DS:8A61 (the lit words on the screen:
    /// <c>SotsbCommandLineTests.The_take_lists_light_the_shared_cell</c>) and after a pick on Select.</summary>
    [Fact]
    public void The_shop_and_temple_take_lists_coins_with_select_lit()
    {
        foreach (var venue in new Action<TradeContext>[] { VenueScreens.Shop, VenueScreens.Temple })
        {
            var m = new EclMemory(profile: EclProfiles.Sotsb13);
            // Pool (no money yet: word 2), Take (word 2 with money), Select gold, Exit the list, Exit, No (leave)
            var s = new Script(2, 2, new ListAnswer(0, 0), new ListAnswer(1, 0), 6, 1);
            var c = Member("ANNA");
            c.SetWord(CreatureField.Money + 6, 4); // 4 gold
            var t = Trade(s, m, c);
            venue(t);
            var lists = s.Asked.OfType<ListRequest>().ToList();
            Assert.Equal(2, lists.Count);
            Assert.Equal(["SELECT", "EXIT"], lists[0].Actions);
            Assert.False(lists[0].EnterPicks);
            Assert.True(lists[0].ActionFromCell);         // the shared cell (the screen: SotsbCommandLineTests)
            Assert.Equal(0, lists[1].SelectedAction);     // after a pick: Select
            Assert.Equal(0, s.Left);
        }
    }

    /// <summary>tpov_0072:0dee (G9 s161): the coin list opens on the shared cell, with money only as the loot's / vault's
    /// menu left it (Take, word 2: Exit lit), from the "Take:" menu as its Money (word 1) left it (Select).</summary>
    [Fact]
    public void The_loot_and_vault_take_light_the_word_their_menu_left()
    {
        var m = new EclMemory(profile: EclProfiles.Sotsb13);
        var s = new Script(1, new ListAnswer(1, 0)); // Take; Exit the list; then no answer left
        var t = Trade(s, m, Member("ANNA"));
        t.Pool[3] = 4;
        try { VenueScreens.LootMenu(t); } catch (InvalidOperationException) { }
        Assert.True(s.Asked.OfType<ListRequest>().Single().ActionFromCell);

        s = new Script(1, 0, new ListAnswer(1, 0), 2, 3); // Take; Money; Exit the list; Exit the "Take:" menu; Exit
        t = Trade(s, m, Member("ANNA"));
        t.Pool[3] = 4;
        t.Treasure.Add(new byte[SotsbItems.RecordSize]);
        VenueScreens.SotsbVault(t);
        Assert.True(s.Asked.OfType<ListRequest>().Single().ActionFromCell);
        Assert.Equal(0, s.Left);
    }

    /// <summary>SotSB's Appraise from the shop (tpov_013c:19f2, G9 s161): a gem at half Curse's value (1d100 = 1: 5
    /// gold), sold for value div 5 platinum.</summary>
    [Fact]
    public void The_shop_appraises_a_gem_at_sotsbs_value()
    {
        var m = new EclMemory(profile: EclProfiles.Sotsb13);
        var s = new Script(0, 0); // Gems, Sell
        var c = Member("ANNA");
        c.SetWord(CreatureField.Money + 10, 1); // one gem
        var t = Trade(s, m, c);
        MoneyScreens.Appraise(t);
        Assert.Equal(0, c.Word(CreatureField.Money + 10));
        Assert.Equal(1, c.Word(CreatureField.Money + 8)); // 5 div 5 platinum
        Assert.Empty(c.Items);
        Assert.Equal(0, s.Left);
    }

    /// <summary>tpov_0100:136a in mode 8 (the vault): the Items page's drop word is Deposit; a readied item is refused
    /// (the let-go test); another goes onto the vault's list with "will be left in the vault" and no question.</summary>
    [Fact]
    public void An_item_deposited_in_the_vault_goes_onto_its_list()
    {
        var m = new EclMemory(profile: EclProfiles.Sotsb13);
        var s = new Script(new ListAnswer(3, 0), new ListAnswer(3, 1), new ListAnswer(6, 0));
        var c = Member("ANNA");
        var readied = new byte[0x43];
        readied[0x2E] = 0x0A;
        readied[0x34] = 1;
        var kept = new byte[0x43];
        kept[0x2E] = 0x0A;
        kept[0x39] = 1;
        c.Items.AddRange([readied, kept]);
        var t = Trade(s, m, c);
        CharacterView.Items(t, Venue.Vault);
        var pages = s.Asked.OfType<ListRequest>().ToList();
        Assert.Equal(["READY", "USE", "TRADE", "DEPOSIT", "HALVE", "JOIN", "EXIT"], pages[0].Actions);
        Assert.Equal([readied], c.Items);
        Assert.Single(t.Treasure);
        Assert.Equal(kept, t.Treasure[0]);
        Assert.DoesNotContain(s.Asked, r => r is ChoiceRequest);
        Assert.Equal(0, s.Left);
    }

    /// <summary>tpov_0066:03bc: the vault's member pick is SotSB's tpov_0100:39ae on Up / Down (both wrapping); the letters
    /// G / O and other extended keys are no member keys there.</summary>
    [Fact]
    public void The_vault_picks_the_member_with_up_and_down()
    {
        var m = new EclMemory(profile: EclProfiles.Sotsb13);
        var s = new Script(ChoiceRequest.PreviousMember, ChoiceRequest.NextMember, ChoiceRequest.NextMember, 2);
        var t = Trade(s, m, Member("ANNA"), Member("BORIS"), Member("CARL"));
        var seen = new List<int>();
        var ask = s.Ask;
        t = new TradeContext
        {
            Dialog = new Dialog(r => { seen.Add(t.Party.CurrentIndex); return ask(r); }, new TextWindow()),
            Text = t.Text, Party = t.Party, Pool = t.Pool, Treasure = t.Treasure, Random = t.Random, Sotsb = true, Effects = t.Effects,
        };
        VenueScreens.SotsbVault(t);
        var menu = s.Asked.OfType<ChoiceRequest>().First();
        Assert.Equal(ChoiceRequest.PreviousMember, menu.UpAnswer);
        Assert.Equal(ChoiceRequest.NextMember, menu.DownAnswer);
        Assert.True(menu.SotsbMemberKeys);
        Assert.False(menu.ExtendedKeysPickFirst);
        Assert.Null(menu.MemberLetters);
        Assert.Equal([0, 2, 0, 1], seen.Where((_, i) => s.Asked[i] is ChoiceRequest));
        Assert.Equal(0, s.Left);
    }

    /// <summary>The temple (tpov_006c:0d4b / :0d85) and the shop (tpov_0079:096d / :0aa1): H / P's codes (Up / Down,
    /// keypad 8 / 2) pick the member, G / O's do nothing; the other codes keep the s53 rule.</summary>
    [Fact]
    public void The_shop_and_temple_take_up_and_down_as_the_member_keys()
    {
        foreach (var venue in new Action<TradeContext>[] { VenueScreens.Shop, VenueScreens.Temple })
        {
            var m = new EclMemory(profile: EclProfiles.Sotsb13);
            var s = new Script(ChoiceRequest.NextMember, 4); // the next member, then Exit (no money in the pool)
            var t = Trade(s, m, Member("ANNA"), Member("BORIS"));
            venue(t);
            var menu = s.Asked.OfType<ChoiceRequest>().First();
            Assert.Equal(ChoiceRequest.PreviousMember, menu.ExtendedKeys!(0x48));
            Assert.Equal(ChoiceRequest.NextMember, menu.ExtendedKeys!(0x50));
            Assert.Null(menu.ExtendedKeys!(0x47));
            Assert.Null(menu.ExtendedKeys!(0x4F));
            Assert.Equal(1, menu.ExtendedKeys!(0x56)); // Shift-F3: View, as PoR
            Assert.Equal(ChoiceRequest.NextMember, menu.DownAnswer);
            Assert.Null(menu.MemberLetters);
            Assert.Equal(1, t.Party.CurrentIndex);
        }
    }

    /// <summary>tpov_0072:0fb0: SotSB's loot menu passes every extended key to the member pick (the head unless Up / Down);
    /// its letters count only for a plain key.</summary>
    [Fact]
    public void The_loot_menu_passes_every_extended_key_to_the_member_pick()
    {
        var m = new EclMemory(profile: EclProfiles.Sotsb13);
        var s = new Script(ChoiceRequest.FirstMember, 99);
        var t = Trade(s, m, Member("ANNA"), Member("BORIS"));
        t.Party.CurrentIndex = 1;
        try { VenueScreens.LootMenu(t); } catch (InvalidOperationException) { } // an exit question may follow: no answer left
        var menu = s.Asked.OfType<ChoiceRequest>().First();
        Assert.True(menu.ExtendedKeysPickFirst);
        Assert.True(menu.SotsbMemberKeys);
        Assert.Null(menu.ExtendedKeys);
        Assert.Equal(0, t.Party.CurrentIndex);
    }

    /// <summary>SotSB's member answers go through tpov_0100:39ae; Down with no member current picks the head (an
    /// original bug fixed: the program reads 0000:019D).</summary>
    [Fact]
    public void A_sotsb_member_answer_follows_its_pick()
    {
        var m = new EclMemory(profile: EclProfiles.Sotsb13);
        var t = Trade(new Script(), m, Member("ANNA"), Member("BORIS"), Member("CARL"));
        t.Party.CurrentIndex = -1;
        Assert.True(t.SelectMember(ChoiceRequest.NextMember));
        Assert.Equal(0, t.Party.CurrentIndex);
        Assert.True(t.SelectMember(ChoiceRequest.PreviousMember));
        Assert.Equal(2, t.Party.CurrentIndex);
        Assert.True(t.SelectMember(ChoiceRequest.FirstMember));
        Assert.Equal(0, t.Party.CurrentIndex);
    }
}
