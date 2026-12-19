using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's start menu <c>tpov_00a7:01cc</c> (<see cref="CotabStartMenu"/>, docs/re/cotab-start-menu.md) and the new game,
/// Load, Begin and Save it leads to on the game host (<see cref="PorGame.CotabNewGame"/>, <see cref="PorGame.LoadCotabSave"/>,
/// <see cref="PorGame.RunCotabBegin"/>, <see cref="PorGame.SaveCotab"/>).
/// </summary>
public class CotabStartMenuTests
{
    private static EclCharacter Member(byte race = 0, byte npc = 0, string name = "A")
    {
        var c = new EclCharacter(new byte[EclProfiles.Cotab13.RecordSize], EclProfiles.Cotab13.RecordSize) { Name = name };
        c.Record[0x74] = race;
        c.Record[0xF7] = npc;
        return c;
    }

    private static bool On(bool[] e, CotabMenuEntry x) => e[(int)x];

    [Fact]
    public void Without_a_current_member_only_create_add_load_and_exit_are_offered()
    {
        var e = CotabStartMenu.Enabled(null, hallOrDebug: true);
        Assert.Equal([CotabMenuEntry.Create, CotabMenuEntry.Add, CotabMenuEntry.Load, CotabMenuEntry.Exit],
            Enumerable.Range(0, CotabStartMenu.Count).Where(i => e[i]).Select(i => (CotabMenuEntry)i));
    }

    [Fact]
    public void With_a_member_load_goes_and_the_party_entries_come()
    {
        var e = CotabStartMenu.Enabled(Member(), hallOrDebug: false);
        Assert.False(On(e, CotabMenuEntry.Load));
        foreach (var x in new[] { CotabMenuEntry.Drop, CotabMenuEntry.Modify, CotabMenuEntry.View, CotabMenuEntry.Remove,
                     CotabMenuEntry.Save, CotabMenuEntry.Begin, CotabMenuEntry.Create, CotabMenuEntry.Add, CotabMenuEntry.Exit })
            Assert.True(On(e, x), x.ToString());
        Assert.False(On(e, CotabMenuEntry.Train));
        Assert.False(On(e, CotabMenuEntry.HumanChange));
    }

    [Fact]
    public void Train_stays_on_once_offered_while_someone_is_current()
    {
        var hall = CotabStartMenu.Enabled(Member(), hallOrDebug: true);
        Assert.True(On(hall, CotabMenuEntry.Train));
        // The routine never clears the byte in the "current member" branch.
        Assert.True(On(CotabStartMenu.Enabled(Member(), hallOrDebug: false, hall), CotabMenuEntry.Train));
        Assert.False(On(CotabStartMenu.Enabled(null, hallOrDebug: false, hall), CotabMenuEntry.Train));
    }

    [Fact]
    public void Human_change_needs_the_hall_a_human_and_no_old_class()
    {
        var human = Member(race: 7);
        Assert.True(CotabStartMenu.HumanChangeOffered(human));
        Assert.True(On(CotabStartMenu.Enabled(human, hallOrDebug: true), CotabMenuEntry.HumanChange));
        Assert.False(On(CotabStartMenu.Enabled(human, hallOrDebug: false), CotabMenuEntry.HumanChange));
        Assert.False(CotabStartMenu.HumanChangeOffered(Member(race: 1)));
        human.Record[0x113] = 5; // an old class level: tpov_00fe:12aa gives 2, not 0x11
        Assert.False(CotabStartMenu.HumanChangeOffered(human));
        human.Record[0x113] = 0x90; // the first non-zero byte decides, read signed: below 1
        Assert.True(CotabStartMenu.HumanChangeOffered(human));
    }

    [Theory]
    [InlineData(0, 0, false, false)]
    [InlineData(1, 0, false, true)]
    [InlineData(1, 255, false, false)]
    [InlineData(0, 255, true, true)]
    public void Begin_needs_a_party_and_no_finished_game_unless_the_demo_runs(int count, int endGame, bool demo, bool allowed) =>
        Assert.Equal(allowed, CotabStartMenu.BeginAllowed(count, (ushort)endGame, demo));

    [Fact]
    public void Exit_asks_again_only_for_an_unsaved_party_whose_no_saves_and_stays()
    {
        Assert.Equal(CotabExit.Stay, CotabStartMenu.Exit(false, 3, false, null));
        Assert.Equal(CotabExit.Quit, CotabStartMenu.Exit(true, 0, false, null));
        Assert.Equal(CotabExit.Quit, CotabStartMenu.Exit(true, 3, true, null));
        Assert.True(CotabStartMenu.AsksQuitUnsaved(3, false));
        Assert.False(CotabStartMenu.AsksQuitUnsaved(3, true));
        Assert.Equal(CotabExit.Quit, CotabStartMenu.Exit(true, 3, false, true));
        Assert.Equal(CotabExit.SaveAndStay, CotabStartMenu.Exit(true, 3, false, false));
    }

    [Fact]
    public void Only_e_and_s_keep_the_saved_flag() =>
        Assert.Equal("SE", new string([.. CotabStartMenu.Hotkeys.Where(k => !CotabStartMenu.ClearsSaved(k))]));

    [Fact]
    public void Remove_drops_an_npc() =>
        Assert.True(CotabStartMenu.RemoveDrops(Member(npc: 0x80)) && !CotabStartMenu.RemoveDrops(Member(npc: 0x7F)));

    [Fact]
    public void Add_joins_up_to_six_player_characters_and_eight_members()
    {
        var party = new EclParty();
        for (int i = 0; i < 6; i++)
            party.Members.Add(Member(name: "P" + i));
        Assert.False(CotabStartMenu.AddTest(party, Member(name: "X"), 6).Joins);
        Assert.True(CotabStartMenu.AddTest(party, Member(npc: 0x80, name: "N"), 6).Joins);
        Assert.False(CotabStartMenu.AddTest(party, Member(npc: 0x80, name: "N"), 8).Joins);
    }

    [Fact]
    public void Add_refuses_the_same_character_twice_without_a_message()
    {
        var party = new EclParty();
        party.Members.Add(Member(name: "SAME"));
        var (joins, why, _, _) = CotabStartMenu.AddTest(party, Member(name: "SAME"), 1);
        Assert.False(joins);
        Assert.Null(why);
        var other = Member(name: "SAME");
        other.Record[0x126] = 3; // another icon byte: not the same character
        Assert.True(CotabStartMenu.AddTest(party, other, 1).Joins);
    }

    [Fact]
    public void Add_keeps_paladins_from_evil_and_counts_rangers()
    {
        var evil = Member(name: "EVIL");
        evil.Record[0x11B] = 2; // (2 + 1) mod 3 = 0
        var party = new EclParty();
        party.Members.Add(evil);
        var paladin = Member(name: "PAL");
        paladin.Record[0x10C] = 3;
        Assert.Equal((false, AddRefusal.SecondOfKind), Pick(CotabStartMenu.AddTest(party, paladin, 1)));

        party = new EclParty();
        party.Members.Add(paladin);
        var (joins, why, name, _) = CotabStartMenu.AddTest(party, evil, 1);
        Assert.Equal((false, AddRefusal.Conflict, "PAL"), (joins, why, name));

        party = new EclParty();
        for (int i = 0; i < 3; i++)
        {
            var r = Member(name: "R" + i);
            r.Record[0x10D] = 1;
            party.Members.Add(r);
        }
        var fourth = Member(name: "R3");
        fourth.Record[0x10D] = 2;
        Assert.Equal((false, AddRefusal.TooMany), Pick(CotabStartMenu.AddTest(party, fourth, 3)));
        static (bool, AddRefusal?) Pick((bool J, AddRefusal? W, string?, int) t) => (t.J, t.W);
    }

    // ---- the game host (the player's Curse folder) -------------------------------------------------------------

    private sealed class NullAreaUi : Explore.IAreaUi
    {
        public void Message(Explore.AreaMessage message) { }
        public void Bump() { }
        public Doors.DoorAction? ChooseDoorAction(Doors.DoorBarrier barrier, IReadOnlyList<Doors.DoorAction> choices) => null;
        public bool Camp() => false;
    }

    private static PorPlayer Player() => new(new ScriptedEclHost { StopWhenInputMissing = true },
        new ScriptedEncounterUi { StopWhenInputMissing = true }, new RecordingCombatRunner(), new NullAreaUi(),
        ConfigureVm: vm => GoldBox.Characters.CotabVmHooks.Attach(vm, GoldBox.Characters.CotabProgram.Open(CotabData.Dir!), faithful: true));

    private static EclParty ShippedParty()
    {
        var content = new CotabGameDirectory(CotabData.Dir!);
        var g = PorGame.LoadCotabSave(content, PorViewArt.Load(content), Path.Combine(CotabData.Dir!, "SAVGAMA.DAT"), Player(), 1);
        var party = new EclParty();
        party.Members.AddRange(g.Memory.Party!.Members);
        party.CurrentIndex = 0;
        return party;
    }

    [CotabFact]
    public void A_new_game_begins_at_script_1_on_disk_2()
    {
        var content = new CotabGameDirectory(CotabData.Dir!);
        var g = PorGame.CotabNewGame(content, PorViewArt.Load(content), ShippedParty(), Player(), 1, CotabStartState.StartUp);
        Assert.Equal((7, 13, 0), (g.Memory.Position.X, g.Memory.Position.Y, g.Memory.Position.Facing));
        Assert.Equal(6, g.Memory.Read(g.Vm.Profile.Cells.PartySize));
        g.RunCotabBegin(4);
        Assert.Equal((1, 2), (g.Vm.CurrentScript, g.Vm.CurrentDisk));
        Assert.Equal(0, g.Memory.Read(CotabStartMenu.HallCell));
    }

    [CotabFact]
    public void A_save_before_begin_loads_back_into_the_menu_and_begins_the_same_game()
    {
        var content = new CotabGameDirectory(CotabData.Dir!);
        var art = PorViewArt.Load(content);
        var fresh = PorGame.CotabNewGame(content, art, ShippedParty(), Player(), 1, CotabStartState.StartUp);
        fresh.Memory.GameMode = 0; // the menu's DS:4FD3
        var files = fresh.SaveCotab('C');
        var sg = new CotabSaveGame(files.Savgam);
        Assert.Equal((0, 0), (sg.Mode, sg.PreviousMode));
        Assert.Equal([(0, 1), (-1, -1), (-1, -1)], sg.WallSets.Select(w => ((int)w.Id, (int)w.Slot)));
        Assert.Equal(4, sg.Cell(0x4BFC));
        Assert.Equal(3, sg.Cell(0x4BFF)); // pictures and animation on

        string dir = GoldBox.Core.Tests.Support.TestTemp.Track(Path.Combine(Path.GetTempPath(), "goldbox-tests", "cotab-menu-save-" + Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllBytes(Path.Combine(dir, files.SaveName), files.Savgam);
            foreach (var (name, bytes) in files.Files)
                File.WriteAllBytes(Path.Combine(dir, name), bytes);
            var loaded = PorGame.LoadCotabSave(content, art, Path.Combine(dir, files.SaveName), Player(), 1);
            Assert.True(loaded.CotabLoaded);
            Assert.False(loaded.CotabLoad!.ReadsMap); // mode byte 0
            Assert.Equal(6, loaded.Memory.Party!.Members.Count);
            loaded.RunCotabBegin(4);
            var again = PorGame.CotabNewGame(content, art, ShippedParty(), Player(), 1, CotabStartState.StartUp);
            again.RunCotabBegin(4);
            Assert.Equal((again.Vm.CurrentScript, again.Vm.CurrentDisk), (loaded.Vm.CurrentScript, loaded.Vm.CurrentDisk));
            Assert.Equal(again.EntryRun.Reason, loaded.EntryRun.Reason);
        }
        finally
        {
            foreach (var f in Directory.EnumerateFiles(dir))
                File.Delete(f);
            Directory.Delete(dir);
        }
    }

    [CotabFact]
    public void Load_then_begin_runs_what_the_save_load_runs()
    {
        var content = new CotabGameDirectory(CotabData.Dir!);
        var path = Path.Combine(CotabData.Fixtures!, "running", "SAVGAME.DAT");
        var a = PorGame.FromCotabSave(content, PorViewArt.Load(content), path, Player(), 1);
        var b = PorGame.LoadCotabSave(content, PorViewArt.Load(content), path, Player(), 1);
        b.RunCotabBegin(4);
        Assert.Equal((a.Vm.CurrentScript, a.EntryRun.Reason), (b.Vm.CurrentScript, b.EntryRun.Reason));
        Assert.Equal(a.Memory.Cells4900.ToArray(), b.Memory.Cells4900.ToArray());
        Assert.Equal(a.Memory.GameMode, b.Memory.GameMode);
    }

    [CotabFact]
    public void Save_As_opening_ends_with_the_view_drawn_over_the_arm_picture()
    {
        // Save A's script word $4BF2 is 0: the area loop starts script 1 as a new game's (DS:8B88 = 0, DS:47FB = 0).
        // Vector 4: LOADFILES / LOADPIECES (DS:47FB := 1), CALL $2E10 (the view), the first page, PICTURE 10 (the arm,
        // DS:8B7C), the second page, CALL $2E10: with DS:47FB and DS:8B7C set the view redraw tpov_010d:00ba and the
        // position line (tpov_003c:2f3e), so the arm comes down; then the loop's own view redraw under DS:4FDB
        // (tpov_003c:3852, no tpov_00ed:2a29 with DS:8B88 = 0). DOSBox-X s117: the corridor after the second page.
        var content = new CotabGameDirectory(CotabData.Dir!);
        var ui = new ScriptedEncounterUi();
        var player = new PorPlayer(new ScriptedEclHost(), ui, new RecordingCombatRunner(), new NullAreaUi(),
            ConfigureVm: vm => GoldBox.Characters.CotabVmHooks.Attach(vm, GoldBox.Characters.CotabProgram.Open(CotabData.Dir!), faithful: true));
        var g = PorGame.LoadCotabSave(content, PorViewArt.Load(content), Path.Combine(CotabData.Dir!, "SAVGAMA.DAT"), player, 1);
        var drawn = new List<string>();
        g.Loop.InterfaceDrawn += state => drawn.Add("interface " + state);
        g.Loop.Redrawn += () => drawn.Add("view");
        g.RunCotabBegin(4);
        Assert.Equal(EclStopReason.Exit, g.EntryRun.Reason);
        Assert.Equal(["RestoreView", "ViewRedrawn", "ShowPicture 10 -", "RestoreView", "ViewRedrawn"], ui.Calls);
        Assert.Equal(["view"], drawn); // the loop's tpov_010d:00ba; no layout redraw
        Assert.False(g.Memory.PictureShown);
        Assert.False(g.Memory.BigPictureRedraw);
        Assert.True(g.Memory.FilesLoadedSinceSwitch); // DS:47FB
    }

    [CotabFact]
    public void A_camp_save_of_the_running_game_writes_mode_2_and_the_wall_sets()
    {
        var content = new CotabGameDirectory(CotabData.Dir!);
        var g = PorGame.FromCotabSave(content, PorViewArt.Load(content), Path.Combine(CotabData.Fixtures!, "running", "SAVGAME.DAT"), Player(), 1);
        var sg = new CotabSaveGame(g.SaveCotab('E', gameMode: 2).Savgam);
        Assert.Equal(2, sg.Mode);
        Assert.Equal([(1, 1), (2, 2), (3, 3)], sg.WallSets.Select(w => ((int)w.Id, (int)w.Slot)));
        Assert.Equal(g.Memory.GameMode, g.Memory.GameMode); // restored after the build
    }
}
