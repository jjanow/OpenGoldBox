using GoldBox.Client.Play;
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
        // s223: a module's rules files carry no CokTraining (CokFight.Kit with no data segment), so the hall's Train said
        // "needs the game folder's program"; CokModule reads it from the folder's START.EXE.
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
    public void The_cok_profile_camp_offers_moons_and_the_others_do_not()
    {
        var t = Trade(Krynn());
        var basic = CampScreenTests.Camp(t);
        var cok = new CampContext
        {
            Trade = basic.Trade, State = basic.State, Spells = basic.Spells, Rest = basic.Rest, Memory = basic.Memory,
            RulesProfile = "cok-1.2",
        };
        var moons = Assert.Single(CampScreens.CampRulesOf(cok).Ruleset);
        Assert.Equal((CokMoonsShell.Word, CokMoonsShell.Hotkey), (moons.Word, moons.Hotkey));
        Assert.Empty(CampScreens.CampRulesOf(basic).Ruleset);
    }

    [Fact]
    public void Coks_slot_box_shows_the_magic_user_row_from_its_own_slot_bytes()
    {
        var mage = Krynn("RAISTLIN");
        mage[CokCampSpells.SlotBase + 5 * CokCampSpells.MageClass + 1] = 2; // 0x12B: two first-level slots
        var box = SpellLists.CokSlotBox(mage, new GameText(), new CokCampSpells(new SpellTable(new Dictionary<int, SpellInfo>())));
        Assert.Contains(box, l => l.Row == 20 && l.Column == 20 && l.Text == "2");
        Assert.DoesNotContain(box, l => l.Row == 21); // no cleric or druid slot bytes: one row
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
        Assert.Equal(readied ? ReadyRefusal.None : ReadyRefusal.WrongClass, r.Refusal);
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
}
