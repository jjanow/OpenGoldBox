using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// Lane W2's host wiring (s176, docs/re/pod-explore.md section 6a): the start menu PoD tpov_0075:011f on
/// <see cref="PodStartMenuHost"/> (Add tpov_0075:34c0 with the scan tpov_006e:0000 and the join tpov_006e:1ea6, Begin,
/// Exit), the game flow (PoD root:0002 and CONTROL's loop ctl:0038: the intro, the title menu, PROGRAM 1's slot Z, the
/// ending, the restart with "1"), the temple tpov_004c:0b3c, the treasure Take tpov_004f:0e4b, the Items page's Sell
/// tpov_00aa:21e2, and the catalogue's new PoD words.
/// </summary>
public class PodStartFlowTests
{
    internal sealed class FlowPlayer : IPodPlayer
    {
        public Queue<ushort> Answers { get; } = new();
        public List<string> Log { get; } = [];
        public void Print(string text, bool clearFirst) => Log.Add("print " + text);
        public void PrintReturn() { }
        public void ClearText() { }
        public void Pause(int milliseconds) { }
        /// <summary>The menus' prompts, in order.</summary>
        public List<string?> Prompts { get; } = [];
        /// <summary>The list windows set, in order.</summary>
        public List<PodListWindowSpec> Windows { get; } = [];
        public void SetListWindow(PodListWindowSpec spec) => Windows.Add(spec);
        public ushort Menu(string? prompt, IReadOnlyList<string> items, bool vertical)
        {
            Prompts.Add(prompt);
            Log.Add("menu " + string.Join("/", items));
            if (Answers.Count > 0)
                return Answers.Dequeue();
            // Past the script every menu answers 0; a flow still asking after many of those loops (s198: the shop's BUY
            // and the temple's HEAL picked forever until the test host ran out of memory): fail the test instead.
            if (++_dry > DryMenus)
                throw new InvalidOperationException($"the answers ran out {DryMenus} menus ago and the flow still asks: {string.Join("/", items)}");
            return 0;
        }
        private const int DryMenus = 500;
        private int _dry;
        /// <summary>The amounts typed, in order (then 0).</summary>
        public Queue<int> Numbers { get; } = new();
        /// <summary>The members picked, in order (null: none; then member 0).</summary>
        public Queue<int?> Picks { get; } = new();
        public int InputNumber() => Numbers.Count > 0 ? Numbers.Dequeue() : 0;
        /// <summary>The amount question tpov_00b5:019b: its prompt and colour logged, the number clamped to 0..max.</summary>
        public long InputAmount(string prompt, long max, byte colour)
        {
            Log.Add($"amount {prompt} ({colour})");
            return Math.Clamp((long)InputNumber(), 0, max);
        }
        public string InputString() => "TESTER";
        public void WaitKey() { }
        public int? PickMember(string prompt) => Picks.Count > 0 ? Picks.Dequeue() : 0;
        public void Refused(string what) => Log.Add("refused " + what);
        public void Animation(string id) => Log.Add("vace " + id);
        public void Introduction(PodIntro intro) => Log.Add("intro");
    }

    private static string Temp(string tag)
    {
        var d = GoldBox.Core.Tests.Support.TestTemp.Track(Path.Combine(Path.GetTempPath(), "goldbox-tests", $"podw2-{tag}-{Guid.NewGuid():N}"[..30]));
        Directory.CreateDirectory(d);
        return d;
    }

    private static PodGame NewGame(FlowPlayer player)
    {
        var g = new PodGame(GameModule.OpenContent(PodGameTests.Module()), player, 1);
        g.UseRecalc(PodProgram.RecalcFor(PodData.Dir!));
        return g;
    }

    private static void Answer(FlowPlayer p, params ushort[] a)
    {
        foreach (var x in a)
            p.Answers.Enqueue(x);
    }

    [PodFact]
    public void New_game_runs_the_intro_title_and_start_menu_and_add_joins_a_roster_character()
    {
        var roster = Temp("roster");
        try
        {
            // A roster record (PoD's .pc, 0x1FE bytes): the shipped save's first member.
            File.Copy(Path.Combine(PodData.Dir!, "CHRDATA1.SAV"), Path.Combine(roster, "ONE.pc"));
            var player = new FlowPlayer();
            var g = NewGame(player);
            var flow = new PodGameFlow(g, new PodStartFiles(new PodRosterFolder(roster, null)), PodProgram.Open(PodData.Dir!));
            // title Play (0); the hall's Add (listed 1 of Create/Add/Load/Exit); source Pools (0); row 0, Add (0); row 0, Exit (1);
            // the hall's Begin (listed 8 of Create/Add/Remove/Modify/New name/View/Delete/Save/Begin/Exit); the tour: No (1)
            Answer(player, 0, 1, 0, 0, 0, 0, 1, 8, 1);
            flow.Enter();
            Assert.Equal("vace intro", player.Log[0]);
            Assert.Contains("intro", player.Log);
            Assert.Contains("menu Play/Demo", player.Log); // the prompt DS:27B5 on its line
            Assert.Contains("menu Play/Demo", player.Log);
            Assert.Contains("menu CREATE CHARACTER/ADD CHARACTER/LOAD SAVED GAME/EXIT", player.Log); // the shell's hall (merge step 11)
            Assert.Contains("menu POOLS OF DARKNESS/SECRET OF THE SILVER BLADES/EXIT", player.Log); // DS:2E1B
            Assert.Single(g.Memory.Party!.Members);
            Assert.Equal(1, g.Memory.PodGlobals[PodJoin.PartySizeGlobal]);
            Assert.Equal(16, g.Vm.CurrentScript); // a new game's entry script
            Assert.False(g.Quit);
            Assert.Equal(PodControlStep.Game, flow.Control.Step);
        }
        finally
        {
            Directory.Delete(roster, true);
        }
    }

    /// <summary>
    /// s211 lane G: SotSB characters added from the Secret roster (<c>*.who</c>, the shipped CHRDATA records) and the hall's
    /// Begin: the new game starts with them (the s211 PoD check saw the hall come back empty after Begin).
    /// </summary>
    [PodFact]
    public void Begin_after_adding_silver_blades_characters_starts_the_game_with_them()
    {
        if (!SotsbData.Present)
            return;
        var pod = Temp("pod");
        var secret = Temp("secret");
        try
        {
            foreach (var n in new[] { 1, 2, 3 })
                foreach (var (from, to) in new[] { (".SAV", ".WHO"), (".SFX", ".SFX"), (".STF", ".STF") })
                    if (File.Exists(Path.Combine(SotsbData.Dir!, $"CHRDATA{n}{from}")))
                        File.Copy(Path.Combine(SotsbData.Dir!, $"CHRDATA{n}{from}"), Path.Combine(secret, $"CHR{n}{to}"));
            var player = new FlowPlayer();
            var g = NewGame(player);
            var flow = new PodGameFlow(g, new PodStartFiles(new PodRosterFolder(pod, secret)), PodProgram.Open(PodData.Dir!));
            // title Play (0); the hall's Add (1); source Secret (1); row 0 Add, row 1 Add, row 2 Add (the list keeps its rows),
            // then Exit (1); the hall's Begin (8); the tour: No (1)
            Answer(player, 0, 1, 1, 0, 0, 1, 0, 2, 0, 0, 1, 8, 1);
            flow.Enter();
            Assert.Equal(3, g.Memory.Party!.Members.Count);
            Assert.Equal(16, g.Vm.CurrentScript); // a new game's entry script
            Assert.False(g.Quit);
            Assert.Equal(PodControlStep.Game, flow.Control.Step);
            Assert.False(g.Over);
        }
        finally
        {
            Directory.Delete(pod, true);
            Directory.Delete(secret, true);
        }
    }

    /// <summary>
    /// s211 lane G: after a wipe (the after-combat step sets DS:8814 and the run loop's stop) the reset clears both, so
    /// the next party's Begin starts a game instead of ending its area loop at once (the hall came back empty).
    /// </summary>
    [PodFact]
    public void Begin_after_a_wipe_starts_the_next_party_s_game()
    {
        var roster = Temp("wipe");
        try
        {
            File.Copy(Path.Combine(PodData.Dir!, "CHRDATA1.SAV"), Path.Combine(roster, "ONE.pc"));
            var player = new FlowPlayer();
            var g = NewGame(player);
            var flow = new PodGameFlow(g, new PodStartFiles(new PodRosterFolder(roster, null)), PodProgram.Open(PodData.Dir!));
            Answer(player, 0, 1, 0, 0, 0, 0, 1, 8, 1);
            flow.Enter();
            Assert.False(g.Loop.Ended);
            g.Vm.PodPartyGone = g.Vm.ExternalStop = true; // the wipe (PodHostScreens.AfterCombat)
            Assert.True(g.Over);
            // the empty hall: Add (1), Pools (0), row 0 Add, row 0 Exit; Begin (8); the tour: No (1)
            Answer(player, 1, 0, 0, 0, 0, 1, 8, 1);
            Assert.True(flow.AreaLoopEnded());
            Assert.Single(g.Memory.Party!.Members);
            Assert.False(g.Loop.Ended);
            Assert.False(g.Over);
            Assert.Equal(16, g.Vm.CurrentScript);
        }
        finally
        {
            Directory.Delete(roster, true);
        }
    }

    /// <summary>s211 lane G: Add > Secret lists the SotSB saved games' members after the roster's files.</summary>
    [PodFact]
    public void Add_from_secret_lists_the_saved_games_members()
    {
        var player = new FlowPlayer();
        var g = NewGame(player);
        var who = new byte[0x1B7];
        who[0] = 4;
        "ANNA"u8.CopyTo(who.AsSpan(1));
        var files = new PodStartFiles(new PodRosterFolder(Path.Combine(Path.GetTempPath(), "goldbox-tests", "pod-none"), null))
        {
            SecretSaves = names => names.Contains("ANNA") ? [] : [new PodAddCharacter("ANNA", "from saved game A", 0, who, [], [])],
        };
        Answer(player, 1, 0, 0, 0, 1); // Secret; row 0, Add; row 0, Exit
        new PodStartMenuHost(g, files, null).Run(PodMenuEntry.Add);
        Assert.Equal("ANNA", Assert.Single(g.Memory.Party!.Members).Name);
        Assert.Equal(0x1FE, g.Memory.Party.Members[0].Record.Length);
    }

    /// <summary>Add > Manager (s204): a Silver Blades character of the character manager joins through PoD's import.</summary>
    [PodFact]
    public void Add_from_the_manager_joins_a_converted_character()
    {
        var player = new FlowPlayer();
        var g = NewGame(player);
        var who = new byte[0x1B7];
        who[0] = 4;
        "ANNA"u8.CopyTo(who.AsSpan(1));
        var files = new PodStartFiles(new PodRosterFolder(Path.Combine(Path.GetTempPath(), "goldbox-tests", "pod-none"), null))
        {
            Manager = names => names.Contains("ANNA") ? [] : [new PodAddCharacter("ANNA", "from Secret", 0, who, [], [])],
        };
        Answer(player, 2, 0, 0, 0, 1); // Manager; row 0, Add; row 0, Exit
        new PodStartMenuHost(g, files, null).Run(PodMenuEntry.Add);
        Assert.Contains("menu POOLS OF DARKNESS/SECRET OF THE SILVER BLADES/CHARACTER MANAGER/EXIT", player.Log);
        Assert.Equal("ANNA", Assert.Single(g.Memory.Party!.Members).Name);
        Assert.Equal(0x1FE, g.Memory.Party.Members[0].Record.Length);
    }

    [PodFact]
    public void Load_saved_game_then_begin_enters_the_loaded_game_in_its_mode()
    {
        var player = new FlowPlayer();
        var g = NewGame(player);
        var a = Path.Combine(PodGameTests.Module(), "saves", "a.json");
        var probePlayer = new FlowPlayer();
        Answer(probePlayer, 1); // the same game entered from --save: No to the tour
        var probe = NewGame(probePlayer);
        probe.LoadSave(a);
        // PoD tpov_006e:203e ends a Pools load with DS:880C := 0 (:2818) and DS:8811 := 1 (:235c); Begin's
        // DS:880C := DS:880D then enters the saved previous mode (s187: the shipped slot A, 880D 4 / 880C 0, enters 4).
        byte mode = probe.Memory.PreviousGameMode;
        var files = new PodStartFiles(new PodRosterFolder(Path.Combine(Path.GetTempPath(), "goldbox-tests", "podw2-none"), null),
            Load: game => game.LoadSave(a));
        var flow = new PodGameFlow(g, files, null);
        Answer(player, 0, 2, 8, 1); // Play; Load Saved Game (listed 2); Begin (listed 8); No to the tour
        flow.Enter();
        Assert.Equal(probe.Memory.Party!.Members.Count, g.Memory.Party!.Members.Count);
        Assert.Equal(mode, g.Memory.GameMode);
        Assert.Equal(16, g.Vm.CurrentScript);
    }

    /// <summary>s188: a Secret load (DS:AE83 = 0) sets DS:8811 := 0 (tpov_006e:2352), also after a Pools load set it:
    /// the game is no longer a loaded one, Begin starts a new game with the imported party.</summary>
    [PodFact]
    public void A_secret_load_after_a_pools_load_begins_a_new_game()
    {
        if (!SotsbData.Present)
            return;
        var player = new FlowPlayer();
        var g = NewGame(player);
        var a = Path.Combine(PodGameTests.Module(), "saves", "a.json");
        var files = new PodStartFiles(new PodRosterFolder(Path.Combine(Path.GetTempPath(), "goldbox-tests", "podr2-none"), null),
            Load: game =>
            {
                game.LoadSave(a);
                Assert.True(game.Loaded);
                game.Memory.Party!.Members.Clear(); // the menu offers Load only with no party: as if all were dropped
                PodSecretLoad.Load(game, File.ReadAllBytes(Path.Combine(SotsbData.Dir!, "SAVGAMA.DAT")),
                    PodSecretLoad.FolderReader(SotsbData.Dir!));
            });
        Answer(player, 2, 8); // Load Saved Game (listed 2); Begin (listed 8)
        Assert.True(new PodStartMenuHost(g, files, null).Run());
        Assert.False(g.Loaded);
        Assert.Equal(1, g.SecretLoads);
        Assert.NotEmpty(g.Memory.Party!.Members);
    }

    /// <summary>s186 lane R2: the start menu entered from a game loaded before it (PROGRAM 0: the training hall from a
    /// --save game) takes Begin's DS:880C := DS:880D; it left mode 0 (the start menu's screen over the script).</summary>
    [PodFact]
    public void Begin_from_a_game_loaded_before_the_menu_restores_the_mode()
    {
        var player = new FlowPlayer();
        var g = NewGame(player);
        g.LoadSave(Path.Combine(PodGameTests.Module(), "saves", "a.json"));
        Assert.True(g.Loaded);
        g.Memory.GameMode = 4;
        var files = new PodStartFiles(new PodRosterFolder(Path.Combine(Path.GetTempPath(), "goldbox-tests", "podr2-none"), null));
        Answer(player, 8); // Begin (listed 8 of Create/Add/Remove/Modify/New name/View/Delete/Save/Begin/Exit)
        Assert.True(new PodStartMenuHost(g, files, null).Run());
        Assert.Equal(4, g.Memory.GameMode);
    }

    /// <summary>NEW NAME (ours, ALL-Q8) in PoD's hall: refused onto a roster file (PoD's writer asks nothing), else taken.</summary>
    [PodFact]
    public void A_member_is_renamed_but_not_onto_a_roster_file()
    {
        var roster = Temp("rename");
        try
        {
            var player = new FlowPlayer(); // types TESTER
            var g = NewGame(player);
            g.LoadSave(Path.Combine(PodGameTests.Module(), "saves", "a.json"));
            var party = g.Memory.Party!;
            party.CurrentIndex = 0;
            string old = party.Members[0].Name;
            File.WriteAllText(Path.Combine(roster, "tester.pc"), "someone else");
            var files = new PodStartFiles(new PodRosterFolder(roster, null));
            Answer(player, 4, 8); // New name, Begin
            Assert.True(new PodStartMenuHost(g, files, null).Run());
            Assert.Contains(player.Log, l => l.Contains("MODIFY CHARACTER/NEW NAME FOR CHARACTER/", StringComparison.Ordinal));
            Assert.Equal(old, party.Members[0].Name);
            File.Move(Path.Combine(roster, "tester.pc"), Path.Combine(roster, "other.pc"));
            Answer(player, 4, 8);
            Assert.True(new PodStartMenuHost(g, files, null).Run());
            Assert.Equal("TESTER", party.Members[0].Name);
        }
        finally
        {
            Directory.Delete(roster, true);
        }
    }

    [PodFact]
    public void Exit_to_dos_ends_the_program()
    {
        var player = new FlowPlayer();
        var g = NewGame(player);
        var flow = new PodGameFlow(g, new PodStartFiles(new PodRosterFolder(Path.Combine(Path.GetTempPath(), "goldbox-tests", "podw2-none"), null)), null);
        Answer(player, 0, 3, 0); // Play; Exit (listed 3 of Create/Add/Load/Exit); Yes
        flow.Enter();
        Assert.True(g.Quit);
        // DS:199F: tpov_0108:2254 hands it to the menu as its prompt (row 24), not the text window (s187, DOSBox-X)
        Assert.Equal("Quit to DOS ", player.Prompts[^1]);
        Assert.DoesNotContain("print Quit to DOS ", player.Log);
        Assert.False(flow.AreaLoopEnded());
        Assert.Equal(PodControlStep.Quit, flow.Control.Step);
    }

    /// <summary>The original reads one more command on a destroyed party's area screen; the port goes straight to the start menu (original-bugs.md).</summary>
    [PodFact]
    public void A_party_destroyed_in_the_init_goes_to_the_start_menu_without_a_command()
    {
        if (PodFightHostingTests.Fixture(Path.Combine("pod", "dosbox-v1.10", "saves", "temple", "SAVGAMA.PTY")) is null)
            return;
        var roster = Temp("wipe");
        try
        {
            var player = new FlowPlayer();
            var g = PodFightHostingTests.FromSave("temple", player); // the save's init exits at once
            var flow = new PodGameFlow(g, new PodStartFiles(new PodRosterFolder(roster, null)), PodProgram.Open(PodData.Dir!));
            flow.Enter();
            var pos = (g.Memory.Position.X, g.Memory.Position.Y, g.Memory.Position.Facing);
            g.Vm.PodPartyGone = true; // a wipe in the script's init fight (DS:8814)
            Assert.True(g.Loop.Ended);
            Assert.False(g.Loop.Execute(GoldBox.Core.Explore.PodCommand.Forward));
            Assert.Null(g.Loop.LastStep);
            Assert.Equal(pos, (g.Memory.Position.X, g.Memory.Position.Y, g.Memory.Position.Facing));
            player.Log.Clear();
            Answer(player, 3, 0); // Exit (listed 3 of Create/Add/Load/Exit); Yes to "Quit to DOS"
            flow.AreaLoopEnded();
            Assert.Contains("menu CREATE CHARACTER/ADD CHARACTER/LOAD SAVED GAME/EXIT", player.Log); // the shell's hall (merge step 11)
            Assert.False(g.Vm.PodPartyGone); // the reset cleared it
        }
        finally
        {
            Directory.Delete(roster, true);
        }
    }

    [PodFact]
    public void Program_1_saves_slot_z_plays_the_ending_and_resumes_without_the_start_menu()
    {
        var dir = Temp("slotz");
        try
        {
            var player = new FlowPlayer();
            var g = PodGameTestsShipped(player);
            int members = g.Memory.Party!.Members.Count;
            var flow = new PodGameFlow(g, new PodStartFiles(new PodRosterFolder(dir, null)), null)
            {
                SaveSlotZ = game =>
                {
                    var path = Path.Combine(dir, "savgamz.json");
                    ModuleJson.Write(path, game.Save('Z'));
                    return path;
                },
                EraseSlotZ = File.Delete,
            };
            Answer(player, 1); // No to the tour
            flow.Enter();
            var host = new PodGameHost(g);
            host.Program(1); // PROGRAM 1 (tpov_0040:1f1f): the AutoSave hook, slot Z
            g.Vm.GameEnded = true; // root:6700(17h)
            Assert.True(File.Exists(Path.Combine(dir, "savgamz.json")));
            player.Log.Clear();
            bool goesOn = flow.AreaLoopEnded();
            Assert.True(goesOn, string.Join(" | ", player.Log) + $" party {g.Memory.Party?.Members.Count} script {g.Vm.CurrentScript}");
            Assert.Equal("vace ending", player.Log[0]);
            Assert.DoesNotContain(player.Log, l => l.StartsWith("menu Create", StringComparison.Ordinal));
            Assert.DoesNotContain("intro", player.Log);
            Assert.Equal("1", flow.Control.GameArgument);
            Assert.Equal(members, g.Memory.Party!.Members.Count);
            Assert.False(File.Exists(Path.Combine(dir, "savgamz.json"))); // the loader erased slot Z
            Assert.False(g.Quit);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    private static PodGame PodGameTestsShipped(FlowPlayer player)
    {
        var g = NewGame(player);
        g.LoadSave(Path.Combine(PodGameTests.Module(), "saves", "a.json"));
        return g;
    }

    [PodFact]
    public void Temple_cure_light_heals_the_current_member()
    {
        var player = new FlowPlayer();
        var g = PodGameTestsShipped(player);
        var who = g.Memory.Party!.Current!;
        who[CreatureField.Hp] = 1;
        who.Record[0x1ED] = 0;
        Answer(player, 0, 2, 0, 11, 3); // Heal; Cure Light Wounds (row 2) and its word; the list again: Exit; Exit
        PodHostScreens.Temple(g, PodProgram.Open(PodData.Dir!));
        Assert.True(who[CreatureField.Hp] > 1);
        Assert.Contains(player.Log, l => l.StartsWith("menu Heal/View/Repair/Exit", StringComparison.Ordinal)); // DS:316D
        Assert.Contains(player.Log, l => l.StartsWith("menu Cure Blindness/", StringComparison.Ordinal) || l.Contains("/Cure Light Wounds/", StringComparison.Ordinal));
    }

    [PodFact]
    public void Shop_view_sells_an_item_for_platinum()
    {
        var player = new FlowPlayer();
        var g = PodGameTestsShipped(player);
        var who = g.Memory.Party!.Current!;
        int i = who.Items.FindIndex(it => it[0x34] == 0 && PodItems.SellPrice(it) > 0);
        Assert.True(i >= 0);
        int before = who.Items.Count;
        uint money = who.Word(0x14B) + g.Vm.PodTreasureMoney[0];
        ushort price = PodItems.SellPrice(who.Items[i]);
        g.Memory.GameMode = 1; // the shop's menu sets DS:880C := 1 (PoD tpov_0052:071e)
        var entries = PodTownScreens.ItemsEntries(who, 1, g.Memory.PodGlobals[1], g.Memory.PodGlobals[0x13], false).ToList();
        Answer(player, 0, (ushort)i, (ushort)entries.IndexOf(7), 0, (ushort)(before - 1), 99); // View: Items, item, Sell, Yes, Exit, Exit
        PodHostScreens.ShopEntry(g, 1);
        Assert.Equal(before - 1, who.Items.Count);
        Assert.Equal(money + price, who.Word(0x14B) + g.Vm.PodTreasureMoney[0]);
    }

    [PodFact]
    public void The_catalogue_has_pods_camp_temple_and_start_words()
    {
        var t = GameModule.OpenContent(PodGameTests.Module()).ModuleTexts()!;
        Assert.Equal("Save View Magic Rest Alter Fix Exit", t["PodCamp.Menu"]);
        Assert.Equal("Order Drop Speed Icon Level Exit", t["PodCamp.Alter"]);
        Assert.Equal("Select Place Exit", t["PodCamp.Order"]); // DS:2EE8, tpov_006b:1445 (s186)
        Assert.Equal("party order ", t["PodCamp.OrderPrompt"]); // DS:29CA
        Assert.Equal("Cast Memorize Scribe Display Rest Exit", t["PodCamp.Magic"]); // DS:32CE (s185 lane H)
        Assert.Equal("Faster Slower Exit", t["PodCamp.Speed"]);
        Assert.Equal("Move Aim Use Cast Turn Guard Quick@Delay Bandage View Speed End", t["PodCombat.Menu"]); // DS:2F8C
        Assert.Equal("Next Prev Manual Target Center Exit", t["PodCombat.AimMenu"]); // DS:3006 (s186 lane A)
        Assert.Equal("aim: ", t["PodCombat.AimPrompt"]);
        Assert.Equal("Target Exit", t["PodCombat.WalkMenu"]);
        Assert.Equal("(use cursor keys) ", t["PodCombat.WalkPrompt"]);
        Assert.Equal("range = ", t["CombatMsg.Range"]);
        Assert.Equal("attack ally? ", t["CombatMsg.AttackAlly"]);
        Assert.Equal("Novice Squire Veteran Adept Champion", t["PodCamp.Difficulty"]);
        Assert.Equal("Heal View Repair Exit", t["PodTemple.Menu"]);
        Assert.Equal("Pools Secret Exit", t["PodStart.AddSources"]);
        Assert.Equal("add a character: ", t["PodStart.AddPrompt"]);
    }
}
