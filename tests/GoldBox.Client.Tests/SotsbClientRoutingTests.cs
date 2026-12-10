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
    public void Each_game_profile_has_its_own_path()
    {
        Assert.Equal(ClientGameKind.Por, ClientGame.Of(GameProfiles.Por));
        Assert.Equal(ClientGameKind.Por, ClientGame.Of((GameProfile?)null));
        Assert.Equal(ClientGameKind.Cotab, ClientGame.Of(GameProfiles.Cotab));
        Assert.Equal(ClientGameKind.Sotsb, ClientGame.Of(GameProfiles.Sotsb));
        Assert.Equal(ClientGameKind.Sotsb, ClientGame.Of(new EclMemory(profile: EclProfiles.Sotsb13)));
        Assert.Equal(ClientGameKind.Cotab, ClientGame.Of(new EclMemory(profile: EclProfiles.Cotab13)));
        Assert.Equal(ClientGameKind.Por, ClientGame.Of(new EclMemory()));
    }

    [Fact]
    public void Sotsb_runs_on_curses_program_path()
    {
        Assert.True(ClientGame.CurseProgram(ClientGameKind.Sotsb));
        Assert.True(ClientGame.CurseProgram(ClientGameKind.Cotab));
        Assert.False(ClientGame.CurseProgram(ClientGameKind.Por));
    }

    [Fact]
    public void Each_game_saves_in_a_folder_of_its_own()
    {
        string root = Path.Combine("x", "saves");
        Assert.Equal(root, ClientGame.SavesFolder(ClientGameKind.Por, root));
        Assert.Equal(Path.Combine(root, "cotab"), ClientGame.SavesFolder(ClientGameKind.Cotab, root));
        Assert.Equal(Path.Combine(root, "sotsb"), ClientGame.SavesFolder(ClientGameKind.Sotsb, root));
        Assert.Equal(GameProfiles.Sotsb.Title, ClientGame.Title(ClientGameKind.Sotsb));
    }

    [Fact]
    public void Only_a_save_starts_sotsb()
    {
        Assert.Null(ClientGame.SotsbStartRefusal(atMenu: false, area: false));
        Assert.Contains("[?]", ClientGame.SotsbStartRefusal(atMenu: true, area: false));
        Assert.Contains("start menu", ClientGame.SotsbStartRefusal(atMenu: true, area: false));
        Assert.Contains("--area", ClientGame.SotsbStartRefusal(atMenu: false, area: true));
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
    [InlineData("program0", "THE TRAINING HALL: NOT READ YET")]
    [InlineData("program8", "PROGRAM 8: NOT READ YET")]
    [InlineData("camp", "THE CAMP: NOT READ YET")]
    [InlineData("cast", "CAST: NOT READ YET")]
    [InlineData("shop", "THE SHOP: NOT READ YET")]
    [InlineData("temple", "THE TEMPLE: NOT READ YET")]
    [InlineData("loot", "THE TREASURE: NOT READ YET")]
    [InlineData("fight", "THE FIGHT: NOT READ YET")]
    public void Unread_sotsb_entries_are_refused(string entry, string line)
    {
        var memory = new EclMemory(profile: EclProfiles.Sotsb13);
        using var runner = new ScriptRunner();
        var player = new ClientPlayer(runner, () => memory);
        var state = new GoldBox.Core.Game.EncounterState();
        Action run = entry switch
        {
            "program0" => () => player.Program(0),
            "program8" => () => player.Program(8),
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
        Assert.Contains(player.Log, l => l.Contains("[?]", StringComparison.Ordinal));
        runner.Answer(null);
        Assert.Null(runner.Fault);
    }

    [Fact]
    public void The_sheet_reads_a_sotsb_record_s_seven_levels()
    {
        var c = new EclCharacter(new byte[EclCharacter.SotsbRecordSize], EclCharacter.SotsbRecordSize) { Name = "X" };
        Assert.Equal(7, c.Layout!.Slot(CreatureField.Levels)?.Count);
        c[CreatureField.Levels + 6] = 3;
        var lines = CharacterView.Sheet(new GameText(), c);
        Assert.NotEmpty(lines);
    }

    [Fact]
    public void A_refusal_fits_the_bottom_row()
    {
        Assert.Equal("THE CAMP: NOT READ YET", ClientGame.RefusalLine("the camp"));
        Assert.True(ClientGame.RefusalLine("the training hall (PROGRAM 0)").Length <= 40);
        Assert.Contains("[?]", ClientGame.NotRead("the camp"));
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
        Assert.Equal(ClientGameKind.Sotsb, ClientGame.Of(content.Game));
        Assert.Throws<EclProfileNotRunnableException>(() => GoldBox.Data.Module.GameModule.Open(module));
        string save = Path.Combine(module, "saves", "a.json");
        var doc = GoldBox.Data.Module.Por.PorEngineSave.Read(save);
        Assert.True(GoldBox.Data.Module.Sotsb.SotsbEngineSave.IsSotsb(doc));
        var sg = new GoldBox.Data.Module.Sotsb.SotsbSaveGame(GoldBox.Data.Module.Sotsb.SotsbEngineSave.ToSavgam(doc));
        string folder = Path.Combine(Path.GetTempPath(), "goldbox-tests", "sotsb-savebook-" + Guid.NewGuid().ToString("N"));
        var book = new SaveBook(new ClientSettings(), folder) { ModuleArea = content.AreaDocument };
        var row = book.Describe('A', save);
        Assert.NotEqual("UNREADABLE", row.Area);
        Assert.Equal(SaveBook.AreaName(0, sg.MapId, sg.ScriptId, content.AreaDocument), row.Area);
        Assert.Equal("", row.Time);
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
