using GoldBox.Client;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Sound;
using GoldBox.Data.Games;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>The Client's SotSB path (PLAN step 2 G6): the game discriminator, its saves folder, the refusals of what is
/// not read, the developer switch and SotSB's CALL $B203 sound.</summary>
public class SotsbClientRoutingTests
{
    [Fact]
    public void Each_game_has_its_shell_facts()
    {
        Assert.Equal(GameProfiles.Por, ModuleShell.Of((GameProfile?)null).Game);
        foreach (var g in new[] { GameProfiles.Por, GameProfiles.Cotab, GameProfiles.Sotsb, GameProfiles.Pod, GameProfiles.Cok, GameProfiles.Dkk, GameProfiles.Gtsf })
            Assert.Equal(g, ModuleShell.Of(g).Game);
        Assert.Equal(GameProfiles.Sotsb, ModuleShell.Of(new EclMemory(profile: EclProfiles.Sotsb13)).Game);
        Assert.Equal(GameProfiles.Cotab, ModuleShell.Of(new EclMemory(profile: EclProfiles.Cotab13)).Game);
        Assert.Equal(GameProfiles.Gtsf, ModuleShell.Of(new EclMemory(profile: EclProfiles.Gtsf12)).Game);
        Assert.Equal(GameProfiles.Pod, ModuleShell.Of(new EclMemory(profile: EclProfiles.Pod110)).Game);
        Assert.Equal(GameProfiles.Cok, ModuleShell.Of(new EclMemory(profile: EclProfiles.Cok12)).Game);
        Assert.Equal(GameProfiles.Dkk, ModuleShell.Of(new EclMemory(profile: EclProfiles.Dkk110)).Game);
        Assert.Equal(GameProfiles.Por, ModuleShell.Of(new EclMemory()).Game);
        Assert.Equal([GameProfiles.Cotab, GameProfiles.Gtsf, GameProfiles.Sotsb, GameProfiles.Cok, GameProfiles.Dkk], ModuleShell.All.Where(x => x.CurseFlows).Select(x => x.Game));
    }

    [Fact]
    public void Each_game_saves_in_a_folder_of_its_own()
    {
        string root = Path.Combine("x", "saves");
        Assert.Equal([root, Path.Combine(root, "cotab"), Path.Combine(root, "gtsf"), Path.Combine(root, "sotsb"), Path.Combine(root, "pod"), Path.Combine(root, "cok"),
            Path.Combine(root, "dkk"), Path.Combine(root, "dqk")],
            ModuleShell.All.Select(x => x.SavesFolder(root)));
    }

    /// <summary>The later programs' view redraw goes over a CLEARBOX blank (Death Knights script 36's walk to the
    /// temple); Pool of Radiance keeps the blank until the next command. Curse is not here: its test needs a running game.</summary>
    [Fact]
    public void The_later_programs_redraw_the_view_over_a_clearbox_blank()
    {
        foreach (var (profile, blank) in new[] { (EclProfiles.Dkk110, false), (EclProfiles.Cok12, false),
            (EclProfiles.Sotsb13, false), (new EclMemory().Profile, true) })
        {
            var memory = new EclMemory(profile: profile);
            using var runner = new ScriptRunner();
            var player = new ClientPlayer(runner, () => memory) { ViewBlanked = true };
            player.ViewKept(); // CALL $C01E moved the party: the old square stays until a redraw
            player.RestoreView();
            Assert.Equal(blank, player.ViewBlanked);
            Assert.Equal(blank, player.ViewHeld);
        }
    }

    /// <summary>A member key in a script's horizontal menu: Champions picks the member and asks again; Death Knights
    /// (<c>tpov_0041:1631</c>) picks only while $4CF7 is 1 outside game mode 3, else it only asks again.</summary>
    [Theory]
    [InlineData(false, 0, 4, 1)]
    [InlineData(true, 0, 4, 0)]
    [InlineData(true, 1, 4, 1)]
    [InlineData(true, 1, 3, 0)]
    public void A_script_menus_member_keys_follow_the_program(bool dkk, byte cell, byte mode, int current)
    {
        var party = new EclParty();
        for (int i = 0; i < 3; i++)
            party.Members.Add(new EclCharacter(new byte[dkk ? 436 : 409]));
        var memory = new EclMemory(profile: dkk ? EclProfiles.Dkk110 : EclProfiles.Cok12) { Party = party, GameMode = mode };
        party.CurrentIndex = 0;
        if (dkk)
            memory.WriteByteAt(0x4CF7, cell);
        using var runner = new ScriptRunner();
        var player = new ClientPlayer(runner, () => memory);
        int picked = -1;
        runner.Start(() => picked = player.HorizontalMenu(["YES", "NO"]));
        Assert.IsType<ChoiceRequest>(runner.Pending);
        runner.Answer(ChoiceRequest.NextMember);
        Assert.IsType<ChoiceRequest>(runner.Pending);
        Assert.Equal(-1, picked);
        Assert.Equal(current, party.CurrentIndex);
        runner.Answer(1);
        Assert.Equal(1, picked);
    }

    [Fact]
    public void Unplayable_is_a_developer_switch()
    {
        Assert.False(ClientOptions.Parse([]).Unplayable);
        var o = ClientOptions.Parse(["--module", "m", "--unplayable", "--save", "A"]);
        Assert.True(o.Unplayable);
        Assert.Equal("A", o.Save);
        Assert.Contains("--unplayable", ClientOptions.Usage);
    }

    [Theory]
    [InlineData(8, "Step")]
    [InlineData(10, "Fireball")]
    [InlineData(3, "Step")]
    public void Call_b203_on_sotsb_plays_the_sound_picked_by_03de(ushort value, string cue)
    {
        var memory = new EclMemory(profile: EclProfiles.Sotsb13);
        using var runner = new ScriptRunner();
        var log = new SoundLog();
        var player = new ClientPlayer(runner, () => memory) { Sound = log };
        memory.Write(0x03DE, value);
        player.Call(ClientPlayer.CallSotsbSound);
        Assert.Equal([cue], log.Calls);
    }

    /// <summary>SotSB's PROGRAM <c>tpov_0050:3596</c> acts on 0 and 9 only: 8 (PoR's and Curse's end game) and the start
    /// script's 3 load their operand and do nothing.</summary>
    [Theory]
    [InlineData(8)]
    [InlineData(3)]
    [InlineData(1)]
    public void Sotsb_program_ids_other_than_0_and_9_do_nothing(ushort id)
    {
        var memory = new EclMemory(profile: EclProfiles.Sotsb13);
        using var runner = new ScriptRunner();
        var player = new ClientPlayer(runner, () => memory);
        runner.Start(() => player.Program(id));
        Assert.Null(runner.Pending);
        Assert.Null(runner.Fault);
        Assert.DoesNotContain(player.Log, l => l.Contains("needs the game's program data", StringComparison.Ordinal));
    }

    /// <summary>SotSB's DELAY <c>tpov_0050:2d56</c> and CALL $6803's hold are Curse's: root:5ff7, Delay(DS:67D6 × 100) ms
    /// (not PoR's message pause); $6803 steps the picture frame and chains its hold.</summary>
    [Fact]
    public void Sotsb_delay_and_call_6803_hold_the_game_speed_times_100_ms()
    {
        var memory = new EclMemory(profile: EclProfiles.Sotsb13) { GameSpeed = 4 };
        using var runner = new ScriptRunner();
        var player = new ClientPlayer(runner, () => memory);
        runner.Start(player.Delay);
        Assert.Equal(TimeSpan.FromMilliseconds(400), Assert.IsType<DelayRequest>(runner.Pending).Duration);
        runner.Answer(null);
        runner.Start(() => player.Call(ClientPlayer.CallPictureFrame));
        var hold = Assert.IsType<DelayRequest>(runner.Pending);
        Assert.Equal((TimeSpan.FromMilliseconds(400), true), (hold.Duration, hold.Chained));
        runner.Answer(null);
        Assert.Null(runner.Fault);
        Assert.Equal(1, player.TakePictureFrameSteps());
    }

    /// <summary>View's Ready on SotSB (tpov_0100:1c0f): a magic item (kind 0x3E &gt; 0x7F) is refused, since its handler
    /// tpov_0100:1a23 is not read; a plain item is readied with SotSB's types.</summary>
    [Fact]
    public void Sotsb_ready_refuses_a_magic_item_and_readies_a_plain_one()
    {
        var c = new EclCharacter(new byte[EclCharacter.SotsbRecordSize], EclCharacter.SotsbRecordSize) { Name = "X" };
        c.Record[0x130] = 0xFF;
        var magic = new byte[0x43];
        magic[0x3E] = 0x80;
        var plain = new byte[0x43];
        c.Items.Add(magic);
        c.Items.Add(plain);
        var party = new EclParty();
        party.Members.Add(c);
        party.CurrentIndex = 0;
        var asked = new List<PlayerRequest>();
        var table = new byte[GoldBox.Core.Game.BaseItemTable.EntrySize * GoldBox.Core.Game.BaseItemTable.Count];
        table[13] = 0xFF; // type 0: every class
        var types = new GoldBox.Core.Game.BaseItemTable(table);
        var t = new TradeContext
        {
            Dialog = new Dialog(r => { asked.Add(r); return null; }, new TextWindow()),
            Text = new GameText(),
            Party = party,
            Pool = new uint[7],
            Treasure = [],
            Random = _ => 0,
            ItemTypes = types,
            Sotsb = true,
        };
        CharacterView.Ready(t, c, magic, types, Venue.Explore);
        Assert.Equal(0, magic[0x34]);
        Assert.Contains(asked, r => r is DelayRequest { BottomLine: { } line } && line.Item1 == "MAGIC ITEMS: NO PROGRAM DATA");
        CharacterView.Ready(t, c, plain, types, Venue.Explore);
        Assert.Equal(1, plain[0x34]);
    }

    /// <summary>SotSB's missile cue by item type (tpov_00c9:2872, sound.md §9.4): its own types, Curse's tunes.</summary>
    [Theory]
    [InlineData(0x42, "MissileIn")]
    [InlineData(0x1E, "MissileIn")]
    [InlineData(3, "Miss")]
    [InlineData(0x1D, "MissileOut")]
    [InlineData(9, "Miss")]
    public void Sotsb_missile_cue_by_item_type(byte type, string cue) =>
        Assert.Equal(cue, GoldBox.Core.Game.Fight.SotsbMissileCue(type).ToString());

    /// <summary>What SotSB's program does there is not read: each entry asks for a key on the refusal line and runs no
    /// PoR or Curse routine (no game is needed: the refusal comes before any).</summary>
    [Theory]
    [InlineData("program0", "THE TRAINING HALL: NO PROGRAM DATA")]
    [InlineData("cast", "CAST: NO PROGRAM DATA")]
    [InlineData("fight", "THE FIGHT: NO PROGRAM DATA")]
    public void Unread_sotsb_entries_are_refused(string entry, string line)
    {
        var memory = new EclMemory(profile: EclProfiles.Sotsb13);
        using var runner = new ScriptRunner();
        var player = new ClientPlayer(runner, () => memory);
        var state = new GoldBox.Core.Game.EncounterState();
        Action run = entry switch
        {
            "program0" => () => player.Program(0),
            "camp" => () => player.Camp(),
            "cast" => player.Cast,
            "shop" => () => player.Shop(state),
            "temple" => () => player.Temple(state),
            "loot" => () => player.Loot(state, default),
            _ => () => player.Fight(state),
        };
        runner.Start(run);
        var key = Assert.IsType<KeyRequest>(runner.Pending);
        Assert.Equal(line, key.Prompt);
        Assert.Contains(player.Log, l => l.Contains("needs the game's program data", StringComparison.Ordinal));
        runner.Answer(null);
        Assert.Null(runner.Fault);
    }

    [Fact]
    public void The_sheet_reads_a_sotsb_record_s_seven_levels()
    {
        var c = new EclCharacter(new byte[EclCharacter.SotsbRecordSize], EclCharacter.SotsbRecordSize) { Name = "X" };
        Assert.Equal(7, c.Layout!.Slot(CreatureField.Levels)?.Count);
        c[CreatureField.Levels + 6] = 3;
        var sheet = SheetRules.Por(new ClientResources(), c, null, null, _ => "");
        Assert.Equal("3", sheet.Levels);
    }

    [Fact]
    public void A_refusal_fits_the_bottom_row()
    {
        Assert.Equal("THE CAMP: NO PROGRAM DATA", ClientPlayer.RefusalLine("the camp"));
        Assert.True(ClientPlayer.RefusalLine("the training hall (PROGRAM 0)").Length <= 40);
    }

    private static readonly Lazy<(string Dir, GoldBox.Data.Module.Por.PorImportReport Report)> Module =
        new(() => TestImportCache.Import("sotsb-module", SotsbData.Dir!,
            importer: (g, o) => GoldBox.Data.Module.Sotsb.SotsbImporter.Import(g, o)));

    /// <summary>The shipped save A (an engine save of <c>ecl-sotsb-1.3</c>) gets a SotSB row in the save list: its area
    /// from $4BC5 / $4BF2, not PoR's cells (UNREADABLE or a PoR area).</summary>
    [SotsbFact]
    public void The_shipped_save_gets_a_sotsb_row()
    {
        var module = Module.Value.Dir;
        var content = GoldBox.Data.Module.GameModule.OpenContent(module);
        Assert.Equal(GameProfiles.Sotsb, content.Game);
        Assert.Equal(GameProfiles.Sotsb, GoldBox.Data.Module.GameModule.Open(module).Game); // playable since s157
        string save = Path.Combine(module, "saves", "a.json");
        var doc = GoldBox.Data.Module.Por.PorEngineSave.Read(save);
        Assert.True(GoldBox.Data.Module.Sotsb.SotsbEngineSave.IsSotsb(doc));
        var sg = new GoldBox.Data.Module.Sotsb.SotsbSaveGame(GoldBox.Data.Module.Sotsb.SotsbEngineSave.ToSavgam(doc));
        string folder = GoldBox.Core.Tests.Support.TestTemp.Track(Path.Combine(GoldBox.Core.Tests.Support.TestImportCache.Root, "sotsb-savebook-" + Guid.NewGuid().ToString("N")));
        var book = new SaveBook(new ClientSettings(), folder) { ModuleArea = content.AreaDocument };
        var row = book.Describe('A', save);
        Assert.NotEqual("UNREADABLE", row.Area);
        // The shipped party has not begun: script 0 and an unset clock (s233; the row named script 17's area before).
        Assert.Equal(0, sg.ScriptId);
        Assert.All(Enumerable.Range(0, 7), i => Assert.Equal(0, sg.Cell(0x4BC6 + i) & 0xFF));
        Assert.Equal((SaveBook.NotStarted, ""), (row.Area, row.Time));
    }

    [Fact]
    public void Each_games_sound_call_id_is_its_own()
    {
        foreach (var (profile, otherId) in new[] { (EclProfiles.Sotsb13, ClientPlayer.CallCotabSound), (EclProfiles.Cotab13, ClientPlayer.CallSotsbSound) })
        {
            var memory = new EclMemory(profile: profile);
            using var runner = new ScriptRunner();
            var log = new SoundLog();
            var player = new ClientPlayer(runner, () => memory) { Sound = log };
            memory.Write(0x03DE, 10);
            player.Call(otherId);
            Assert.Empty(log.Calls);
        }
        var por = new EclMemory();
        using var porRunner = new ScriptRunner();
        var porLog = new SoundLog();
        new ClientPlayer(porRunner, () => por) { Sound = porLog }.Call(ClientPlayer.CallSotsbSound);
        Assert.Empty(porLog.Calls);
    }
}
