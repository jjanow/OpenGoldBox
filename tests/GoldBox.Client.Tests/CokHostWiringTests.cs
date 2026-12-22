using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Client.Play;
using GoldBox.Core.Shell.Rules1992;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Cok;
using GoldBox.Data.Por;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>
/// The CoK host's bindings (s220 lane W): a CoK folder gets CoK's kit (<see cref="PorFight.Kit(GoldBox.Data.Games.IGameContent)"/>
/// → <see cref="CokFight.Kit(GoldBox.Data.Por.DaxGameDirectory)"/>) and the game its recalculation and item handler
/// (<see cref="PorGame"/>.WireCok); the camp's MOONS (<see cref="CampScreens.CampRulesOf"/>), Memorize's slot box
/// (<see cref="SpellLists.CokSlotBox"/>), Ready (<see cref="CharacterView.CokReady"/>), the clock's moons
/// (<see cref="GameClock.Advance"/> on <see cref="EclProfiles.Cok12"/>) and the rest time's fixed carry.
/// </summary>
public sealed class CokHostWiringTests
{
    private static string? Dir()
    {
        var d = Environment.GetEnvironmentVariable("GOLDBOX_COK_DIR");
        return string.IsNullOrWhiteSpace(d) || !Directory.Exists(d) ? null : d;
    }

    public sealed class CokDataFactAttribute : FactAttribute
    {
        public CokDataFactAttribute()
        {
            if (Dir() is null)
                Skip = "needs GOLDBOX_COK_DIR";
        }
    }

    public sealed class CokDataTheoryAttribute : TheoryAttribute
    {
        public CokDataTheoryAttribute()
        {
            if (Dir() is null)
                Skip = "needs GOLDBOX_COK_DIR";
        }
    }

    private static EclParty PartyOf(params EclCharacter[] members)
    {
        var p = new EclParty();
        p.Members.AddRange(members);
        p.CurrentIndex = 0;
        return p;
    }

    private static TradeContext Trade(params EclCharacter[] members)
    {
        var p = new EclParty();
        p.Members.AddRange(members);
        p.CurrentIndex = 0;
        return new TradeContext
        {
            Dialog = new Dialog(_ => null, new TextWindow()),
            Text = new GameText(),
            Party = p,
            Pool = new uint[7],
            Treasure = [],
            Random = _ => 0,
        };
    }

    private static EclCharacter Krynn(string name = "TANIS") =>
        new(new byte[CreatureLayout.Cok.RecordSize], CreatureLayout.Cok.RecordSize, CreatureLayout.Cok) { Name = name };

    [CokDataFact]
    public void A_module_run_given_coks_folder_gets_train_from_its_program()
    {
        // s223: a module imported before s227 has no rules/recalc.json, so no training tables of its own; CokModule reads
        // them from the folder's START.EXE.
        var t = CokModule.FolderTables(Dir());
        Assert.NotNull(t);
        Assert.True(t.Ds.Length > CokCharacterCreation.ClericSpells, "the data segment reaches Create's tables");
        Assert.Null(CokModule.FolderTables(null));
        Assert.Null(CokModule.FolderTables(Path.Combine(Dir()!, "no-such-folder")));
    }

    [CokDataFact]
    public void A_cok_sheet_names_race_class_and_alignment_from_the_program()
    {
        // s223: the CoK module's texts carry no race / class / alignment names, so Create's roll sheet read "RACE 6".
        var t = CokModule.FolderTables(Dir())!;
        var c = new EclCharacter();
        c[CreatureField.Race] = 6;
        c[CreatureField.Class] = 7; // the record's class byte 0x5B of a created knight (s223, STURM.WHO)
        c[CreatureField.Alignment] = 0;
        var sheet = SheetRules.Por(new ClientResources(), c, null, null, _ => "", names: PartyMenuFlow.CokNames(t.Ds));
        Assert.Equal("HUMAN", sheet.Race);
        Assert.Equal("KNIGHT", sheet.Class);
        Assert.Equal("LAWFUL GOOD", sheet.Alignment);
    }

    private static ClientResources Loaded() => ClientResources.Load(new GoldBox.Data.Games.CokGameDirectory(Dir()!));

    /// <summary><c>tpov_00a8:00a3</c>: the deity before a cleric's class, the robe before "Mage", the order after a
    /// knight's class; the levels are current + former, a former one alone while it is below the human's first level.</summary>
    [CokDataFact]
    public void Coks_class_line_has_the_deity_the_robe_and_the_order()
    {
        var r = Loaded();
        string Class(Action<EclCharacter> set)
        {
            var c = Krynn();
            set(c);
            return SheetRules.Por(r, c, null, null, _ => "").Class;
        }
        string Name(int k) => r.ClassName(k)!.ToUpperInvariant();
        int cleric = Enumerable.Range(0, 18).First(k => Name(k) == "CLERIC"), knight = 7;
        int mage = Enumerable.Range(0, 18).First(k => Name(k).StartsWith("MAG", StringComparison.Ordinal));
        int mix = Enumerable.Range(0, 18).First(k => Name(k).StartsWith("FIGHTER/MAG", StringComparison.Ordinal));
        Assert.Equal(r.CokDeity(2)!.ToUpperInvariant() + " CLERIC", Class(c => { c[0x5B] = (byte)cleric; c[0x5D] = 2; c[0xF9] = 3; }));
        Assert.Equal(r.CokRobe(1)!.ToUpperInvariant() + " " + Name(mage), Class(c => { c[0x5B] = (byte)mage; c[0x5E] = 1; c[0xFE] = 1; }));
        Assert.Equal("FIGHTER/" + r.CokRobe(2)!.ToUpperInvariant() + " " + Name(mix)["FIGHTER/".Length..],
            Class(c => { c[0x5B] = (byte)mix; c[0x5E] = 2; c[0xFE] = 1; }));
        Assert.Equal("KNIGHT OF THE SWORD", Class(c => { c[0x5B] = (byte)knight; c[0x5C] = 2; c[0x100] = 1; }));
        Assert.Equal("KNIGHT", Class(c => { c[0x5B] = (byte)knight; c[0x5C] = 2; })); // no knight level: no order
    }

    [Fact]
    public void Coks_levels_add_the_former_ones_and_its_scores_are_marked_when_changed()
    {
        ShellSheet Sheet(Action<EclCharacter> set)
        {
            var c = Krynn();
            set(c);
            return SheetRules.Por(new ClientResources(), c, null, null, _ => "");
        }
        Assert.Equal("5/4", Sheet(c => { c[0xF9] = 5; c[0xFE] = 4; }).Levels);
        Assert.Equal("5", Sheet(c => { c[0xF9] = 3; c[0x101] = 2; }).Levels);
        // a dual-class human: the former class shows while it is below the new one's level
        Assert.Equal("3/6", Sheet(c => { c[0x5A] = 6; c[0x101] = 3; c[0xFB] = 6; }).Levels);
        Assert.Equal("6", Sheet(c => { c[0x5A] = 6; c[0x101] = 6; c[0xFB] = 6; }).Levels);
        Assert.Equal("6", Sheet(c => { c[0x5A] = 2; c[0x101] = 3; c[0xFB] = 6; }).Levels);

        var a = Sheet(c =>
        {
            c[0x10] = c[0x11] = 18;
            c[0x1C] = 50;             // exceptional strength changed, the score not
            c[0x12] = 9; c[0x13] = 8; // intelligence changed
            c[0x14] = c[0x15] = 12;
        }).Abilities;
        Assert.Equal([true, true, false, false, false, false], a.Select(x => x.Changed));
    }

    /// <summary>The program's temple names and coin names (<see cref="CokTextCatalog.Image"/>) on the pages the player sees.</summary>
    [CokDataFact]
    public void Coks_temple_and_coin_names_reach_the_screen()
    {
        var r = Loaded();
        var c = Krynn();
        c[CreatureField.InPlay] = 1;
        for (int k = 0; k < 7; k++)
            c.Record[0xEB + 2 * k] = 1;
        var cells = ShellSheetPage.Cells(SheetRules.Por(r, c, null, null, _ => "")).Select(x => x.Text).ToList();
        foreach (var coin in new[] { "COPPER", "BRONZE", "PLATINUM", "STEEL", "GEMS", "JEWELRY" })
            Assert.Contains(cells, t => t.Contains(coin, StringComparison.Ordinal));

        ListRequest? page = null;
        var p = new EclParty();
        p.Members.Add(c);
        p.CurrentIndex = 0;
        var trade = new TradeContext
        {
            Dialog = new Dialog(q => { page ??= q as ListRequest; return new ListAnswer(-1, 0); }, new TextWindow()),
            Text = r.Texts, Party = p, Pool = new uint[7], Treasure = [], Random = _ => 0,
            Cotab = true, CokItemRules = true, CokMemberPick = true, TempleNames = r.TempleNames,
        };
        GoldBox.Core.Shell.ShellTemple.Heal(trade.Dialog, VenueScreens.TempleVenueOf(trade));
        Assert.Equal(10, page!.Rows.Count);
        Assert.Contains("CURE BLINDNESS", page.Rows[0]);
        Assert.Contains("STONE TO FLESH", page.Rows[9]);
    }

    [CokDataFact]
    public void A_cok_folder_gives_alt_x_its_word_and_line()
    {
        // tpov_0088:41e2: CoK's content has no Program(), so the word comes from its texts (s227: Alt-X never worked).
        var content = new GoldBox.Data.Games.CokGameDirectory(Dir()!);
        Assert.Null(content.Program());
        var word = GoldBox.Client.Screens.ExploreScreen.SecondAltXWord(content);
        Assert.False(string.IsNullOrEmpty(word));
        Assert.True(GoldBox.Client.Screens.ExploreScreen.AltXAllowed(null, "X " + word, word));
        Assert.False(GoldBox.Client.Screens.ExploreScreen.AltXAllowed(null, word, word));
        Assert.False(string.IsNullOrEmpty(content.ModuleTexts()!["CombatMsg.GodsIntervene"]));
    }

    [CokDataFact]
    public void A_cok_folder_gets_coks_kit_and_the_game_its_recalculation()
    {
        var content = new GoldBox.Data.Games.CokGameDirectory(Dir()!);
        var kit = PorFight.Kit(content);
        Assert.NotNull(kit);
        Assert.True(kit!.Cok);
        Assert.Equal(FightProgram.Cotab, kit.Program);
        Assert.NotNull(kit.CokRecalc); // tpov_00e6:0d20 / tpov_00f7:0433 on the program's data segment
    }

    [Fact]
    public void The_cok_profile_magic_offers_moons_and_the_others_do_not()
    {
        var t = Trade(Krynn());
        var basic = CampScreenTests.Camp(t);
        var cok = new CampContext
        {
            Trade = basic.Trade, State = basic.State, Spells = basic.Spells, Rest = basic.Rest, Memory = basic.Memory,
            RulesProfile = "cok-1.2",
        };
        var moons = Assert.Single(CampScreens.MagicRulesOf(cok).Ruleset);
        Assert.Equal((CokMoonsShell.Word, CokMoonsShell.Hotkey), (moons.Word, moons.Hotkey));
        Assert.Empty(CampScreens.MagicRulesOf(basic).Ruleset);
    }

    /// <summary>The shop's money and AMMO on CoK records: coins at +0xEB, paid in steel (Pool and the money lines threw
    /// on them before s227's live check).</summary>
    [Fact]
    public void Coks_shop_pools_shares_shows_and_takes_its_own_coins()
    {
        var c = Krynn();
        for (int k = 0; k < 7; k++)
            c.SetWord(CokShop.Coins + 2 * k, (ushort)(10 + k));
        c.SetWord(Money.Weight, 91); // the coins' weight, as the recalculation leaves it
        var arrows = new byte[0x3F];
        arrows[PartyTools.ItemType] = PartyTools.AmmoTypesOf(c)[0];
        arrows[PartyTools.ItemCount] = 10;
        arrows[0x3A] = 1;
        c.Items.Add(arrows);
        var t = new TradeContext
        {
            Dialog = new Dialog(_ => null, new TextWindow()), Text = new GameText(), Party = PartyOf(c), Pool = new uint[7],
            Treasure = [], Random = _ => 0, CokItemRules = true,
        };
        MoneyScreens.Pool(t);
        Assert.Equal(new uint[] { 10, 11, 12, 13, 14, 15, 16 }, t.Pool);
        Assert.DoesNotContain(Enumerable.Range(0, 7), k => c.Word(CokShop.Coins + 2 * k) != 0);
        MoneyScreens.Share(t);
        Assert.Equal(new uint[7], t.Pool);
        Assert.Equal((ushort)13, c.Word(CokShop.Coins + 6));
        Assert.True(TradeRules.GiveCoins(c, Krynn("STURM"), 4, 3, 0));
        Assert.Equal((ushort)11, c.Word(CokShop.Coins + 8));

        c.SetWord(CokShop.Steel, 50);
        int before = (int)CokShop.CharacterSteel(c);
        var ammo = VenueScreens.AmmoVenueOf(t);
        Assert.Single(ammo.Rows());
        Assert.Contains("PURCHASES A CLIP", ammo.Buy(0, AmmoRule.Choice.Clip));
        Assert.Equal(20, arrows[PartyTools.ItemCount]);
        Assert.InRange((int)CokShop.CharacterSteel(c), before - 50, before - 1); // paid, every coin made steel
        Assert.Equal((int)CokShop.CharacterSteel(c), c.Word(CokShop.Steel));
    }

    /// <summary>CoK's own numbers in the party tools: arrows 0x1E, bolts 0x0C, darts 5; human 6, Silvanesti 0.</summary>
    /// <summary>An autosave's snapshot is the camp save's document and leaves the game's memory alone; the autosave
    /// writes before a fight and on an area change.</summary>
    [CokDataFact]
    public void Cok_autosaves_before_a_fight_and_on_an_area_change()
    {
        var folder = Directory.CreateTempSubdirectory("goldbox-cok-auto-");
        try
        {
            var dir = GoldBox.Data.Module.GameModule.OpenContent(GoldBox.Core.Tests.Support.TestImportCache.Import("cok-module", Dir()!,
                importer: (g, o) => GoldBox.Data.Module.Cok.CokImporter.Import(g, o)).Dir);
            var settings = new ClientSettings { Autosaves = 3 };
            using var runner = new ScriptRunner();
            GoldBox.Data.Por.PorGame? game = null;
            var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(dir), Game = () => game, TypesText = false };
            player.Saves = new SaveBook(settings, folder.FullName);
            player.Saves.Register(player.Qol);
            player.Autosaves = new Autosave(settings);
            player.SaveFolder = folder.FullName;
            game = GoldBox.Data.Por.PorGame.LoadCokSave(dir, GoldBox.Data.Por.PorViewArt.Load(dir), Path.Combine(Dir()!, "SAVGAMA.DAT"),
                new GoldBox.Data.Por.PorPlayer(player, player, player, player, Qol: player.Qol), 7);
            var m = game.Memory;
            int[] cells = [0x4BFC, 0x4BFF, 0x7F12, 0x4C3C];
            var before = cells.Select(a => m.Read((ushort)a)).ToArray();
            Assert.NotNull(player.CokSnapshot('1'));
            Assert.Equal(before, cells.Select(a => m.Read((ushort)a)));

            string auto = Path.Combine(folder.FullName, "auto");
            player.Autosaves.Prompt(player, game);
            Assert.False(Directory.Exists(auto)); // the first prompt of a loaded game
            player.Autosaves.FightStarting();
            Assert.Contains("auto-fight", File.ReadAllText(Path.Combine(auto, "auto-1.json")));
            game.Vm.SetCurrentScript(game.Vm.CurrentScript + 1, m.Disk);
            player.Autosaves.Prompt(player, game);
            Assert.Contains("auto-area", File.ReadAllText(Path.Combine(auto, "auto-2.json")));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    /// <summary>The knight's spells 101..107 are level 0: the program's own heading (DS:0BFA), not "LEVEL 0"; the
    /// effect lines and the aim line come from the program, the aim line within the 40 columns.</summary>
    [CokDataFact]
    public void Cok_level_0_heading_effect_lines_and_aim_line_come_from_the_program()
    {
        var r = Loaded();
        Assert.Equal("Special", r.LevelName(0));
        Assert.Equal("1st Level", r.LevelName(1));
        Assert.True(r.CombatTexts[CombatMsg.AimPrompt].Length <= 40, r.CombatTexts[CombatMsg.AimPrompt]);
        Assert.Equal(" STEEL PIECES.", r.Texts[Msg.CokSteelPieces]);
        Assert.Equal("CANNOT BE RAISED", r.Texts[Msg.CokCannotBeRaised]);
    }

    /// <summary>The shop line fits the 40 columns with every word on it, the first letters unchanged.</summary>
    [Fact]
    public void The_shop_line_fits_the_screen()
    {
        foreach (bool money in new[] { false, true })
            foreach (bool ammo in new[] { false, true })
            {
                var offered = GoldBox.Core.Shell.ShellShop.Offered(money, ammo);
                var line = GoldBox.Core.Shell.ShellShop.Line(offered);
                Assert.True(string.Join(' ', line).Length <= 40);
                Assert.Equal(offered.Select(o => GoldBox.Core.Shell.ShellShop.Words[(int)o][0]), line.Select(w => w[0]));
                Assert.Equal(money && ammo, line.Contains(GoldBox.Core.Shell.ShellShop.ShortAppraise));
            }
    }

    [Fact]
    public void The_party_tools_use_coks_ammunition_and_race_numbers()
    {
        var c = Krynn();
        Assert.Equal(new byte[] { 0x1E, 0x0C, 5 }, PartyTools.AmmoTypesOf(c));
        c[PartyTools.Race] = 0;
        Assert.Equal((byte)0, PartyTools.RaceHack(c));
        Assert.Equal(6, c[PartyTools.Race]);
        Assert.Null(PartyTools.RaceHack(c)); // human already
    }

    [Fact]
    public void Coks_slot_box_shows_the_magic_user_row_from_its_own_slot_bytes()
    {
        var mage = Krynn("RAISTLIN");
        mage[CokCampSpells.Slot(mage, CokCampSpells.MageClass, 1)] = 2; // 0x12B: two first-level slots
        var box = SpellLists.CokSlotBox(mage, new GameText(), new CokCampSpells(new SpellTable(new Dictionary<int, SpellInfo>())), new EclMemory());
        Assert.Contains(box, l => l.Row == 18 && l.Column == 20 && l.Text == "2"); // the first class row covers the name's
        Assert.DoesNotContain(box, l => l.Row > 18); // no cleric or druid slot bytes, no knight, no robe: one row
        Assert.DoesNotContain(box, l => l.Glyphs);   // CoK types no "can memorize" words

        mage[CokCampSpells.ClericLevel] = 1;
        mage[CokCampSpells.Deity] = 4;
        box = SpellLists.CokSlotBox(mage, new GameText(), new CokCampSpells(new SpellTable(new Dictionary<int, SpellInfo>())), new EclMemory());
        Assert.Contains(box, l => l.Row == 18 && l.Column == 20 && l.Text == "3"); // the knight's row comes before the magic-user's
        Assert.Contains(box, l => l.Row == 19 && l.Column == 20 && l.Text == "2");
    }

    [Theory]
    [InlineData(0, false)] // a human: "Usable Only By Kender" (tpov_00a8:1e91; our wording without the program)
    [InlineData(CokItems.Kender, true)]
    public void Coks_ready_keeps_the_kender_only_type(byte race, bool readied)
    {
        var c = Krynn();
        c[CokItems.Race] = race;
        c[CokItems.ClassMask] = 0xFF;
        var types = new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]);
        types.Set(CokItems.KenderType, 0, 3);
        types.Set(CokItems.KenderType, 13, 0xFF);
        var item = new byte[0x40];
        item[0x2E] = CokItems.KenderType;
        var r = CharacterView.CokReady(Trade(c), c, item, types, Venue.Camp);
        Assert.Equal(readied, item[0x34] == 1);
        Assert.Equal(readied ? ReadyRefusal.None : ReadyRefusal.KenderOnly, r.Refusal);
        Assert.Equal(readied ? CokItems.Message.None : CokItems.Message.KenderOnly, r.Message);
        var x = new CombatText(new Dictionary<string, string> { ["CombatMsg.CokKenderOnly"] = "the module's words" });
        Assert.Equal(readied ? null : "THE MODULE'S WORDS", CharacterView.CokReadyMessage(x, r, _ => ""));
        Assert.Equal(readied ? null : "FOR KENDER ONLY", CharacterView.CokReadyMessage(new CombatText(), r, _ => ""));
    }

    [Fact]
    public void Coks_clock_runs_on_its_cells_and_moves_the_moons_at_midnight()
    {
        var memory = new EclMemory(profile: EclProfiles.Cok12);
        CokMoons.Start(memory);
        ushort first = 0x4BC6; // tpov_00af:0549
        memory.Write((ushort)(first + GameClock.Minutes), 9);
        memory.Write((ushort)(first + GameClock.TenMinutes), 5);
        memory.Write((ushort)(first + GameClock.Hours), 23);
        GameClock.Advance(memory, GameClock.Minutes, 1);
        Assert.Equal(1, memory.Read((ushort)(first + GameClock.Days)));
        Assert.Equal(0, memory.Read((ushort)(first + GameClock.Hours)));
        Assert.Equal(1, CokMoons.Counter(memory, CokMoons.Solinari)); // tpov_00af:0143 stepped each moon once
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void Rest_time_carry_leaves_the_moons_unless_faithful(bool faithful, int counter)
    {
        var memory = new EclMemory(profile: EclProfiles.Cok12);
        CokMoons.Start(memory);
        var s = new CampState();
        s.RestTime[GameClock.Hours] = 24;
        CampTime.Validate(s, null, faithful ? memory : null);
        Assert.Equal(1, s.RestTime[GameClock.Days]);
        Assert.Equal(counter, CokMoons.Counter(memory, CokMoons.Solinari));
    }

    /// <summary>The fight's DOS art: icons with 8 made 0 and drawn (<c>tpov_011f:01d0</c>, DS:1E26 to DS:1E36), no 13 made 8,
    /// and no colours swapped for the screen (<c>tpov_0116:00f2</c> is a bare return).</summary>
    [CokDataFact]
    public void The_fights_icons_and_palette_are_the_programs()
    {
        var art = new CombatArt(GameModule.OpenContent(
            TestImportCache.Import("cok-dos-art", CokData.Dir!, null, (game, outDir) => CokImporter.Import(game, outDir)).Dir));
        Assert.True(art.KeepsEgaPalette);
        var icons = Enumerable.Range(1, 127).Select(n => art.Monster(n, false)).OfType<CombatPicture>().ToList();
        Assert.True(icons.Count > 20, $"{icons.Count} icons");
        Assert.All(icons, p => Assert.DoesNotContain((byte)8, p.Pixels));
        Assert.Contains(icons, p => p.Pixels.Contains((byte)13));
        Assert.Contains(icons, p => p.Pixels.Zip(p.Clear!).Any(x => x.First == 0 && !x.Second)); // the outline, black and drawn
    }
}
