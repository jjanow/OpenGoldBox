using GoldBox.Client.Play;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Sotsb;
using GoldBox.Data.Pod;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>
/// PoD's Load Saved Game > SECRET (PoD <c>tpov_006e:203e</c> with DS:AE83 = 0, read s187 lane S): the Client lists the
/// slots of Silver Blades' saves (its own <c>saves/sotsb/x.json</c>, else <c>SAVGAMx.DAT</c> in SotSB's game folder)
/// and takes their party through the SotSB import (<see cref="PodSecretLoad"/>), the game state left a new game's.
/// </summary>
public class PodSecretLoadTests
{
    public sealed class PodAndSotsbFactAttribute : FactAttribute
    {
        public PodAndSotsbFactAttribute()
        {
            if (!PodData.Present)
                Skip = PodData.SkipReason;
            else if (!SotsbData.Present)
                Skip = SotsbData.SkipReason;
        }
    }

    private static string Scratch(string what)
    {
        var d = Path.Combine(Path.GetTempPath(), "goldbox-tests", "pod-secret-" + what + "-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(d);
        return d;
    }

    private static (PodClient Pod, ScriptRunner Runner, PodGame Game) NewGame()
    {
        var dir = TestImportCache.Import("pod-module", PodData.Dir!, importer: (g, o) => PodImporter.Import(g, o)).Dir;
        var pod = PodClient.Open(ClientOptions.Parse(["--module", dir]), null, Path.GetTempPath())!;
        var runner = new ScriptRunner();
        var player = new PodClientPlayer(runner, pod.Content.ModuleTexts());
        return (pod, runner, pod.NewGame(player, 1, null));
    }

    /// <summary>The program's members of SotSB's shipped slot A, as <c>:10ba</c> imports them with the game's recalculations.</summary>
    private static List<byte[]> Expected(PodGame g, string sotsbDir, Func<int, bool>? keep = null)
    {
        var read = PodSecretLoad.FolderReader(sotsbDir);
        var sg = new SotsbSaveGame(read(SotsbSaveGame.FileName('A'))!);
        var list = new List<byte[]>();
        var recalcs = g.Recalc?.ImportRecalcs(g.PartyModifier);
        int i = 0;
        foreach (var stem in sg.PartyFileStems)
        {
            if (keep is not null && !keep(i++))
                continue;
            var c = PodSotsbImport.Import(read(stem + ".SAV")!, read(stem + ".STF"), read(stem + ".SFX"), recalcs);
            if (!PodSotsbImport.LoadDrops(c))
                list.Add(c.Record);
        }
        return list;
    }

    [PodAndSotsbFact]
    public void Secret_lists_the_game_folders_slots_and_takes_its_party_as_a_new_game()
    {
        var saves = Scratch("root");
        var (pod, runner, game) = NewGame();
        try
        {
            Assert.NotNull(game.Recalc);
            var before = game.Memory.PodGlobals.ToArray();
            runner.Start(() => PodClientWiring.LoadSaved(pod, game, saves, SotsbData.Dir));
            var from = Assert.IsType<PodKeyMenuRequest>(Wait(runner));
            Assert.Equal(["Pools", "Secret", "Exit"], from.Items);
            runner.Answer((1, false)); // Secret
            var which = Assert.IsType<PodKeyMenuRequest>(Wait(runner));
            Assert.Equal(["A"], which.Items); // only SAVGAMA.DAT ships
            runner.Answer((0, false));
            WaitDone(runner);

            var party = game.Memory.Party!;
            var want = Expected(game, SotsbData.Dir!);
            Assert.Equal(6, want.Count);
            Assert.Equal(want.Count, party.Members.Count);
            for (int i = 0; i < want.Count; i++)
            {
                var got = party.Members[i].Record.ToArray();
                Assert.Equal(i, got[PodJoin.IconSlot]); // the join's icon slots 0..5
                got[PodJoin.IconSlot] = want[i][PodJoin.IconSlot];
                Assert.Equal(want[i], got);
            }
            Assert.Equal(0, party.CurrentIndex);                         // current := the list head
            Assert.Equal(6, game.Memory.PodGlobals[PodJoin.PartySizeGlobal]);
            var after = game.Memory.PodGlobals.ToArray();
            after[PodJoin.PartySizeGlobal] = before[PodJoin.PartySizeGlobal];
            Assert.Equal(before, after);                                 // SotSB's globals do not come over
            Assert.Equal(0, game.Memory.GameMode);                       // DS:880C := 0
            Assert.False(game.Loaded);                                   // Begin starts a new game with this party
        }
        finally
        {
            runner.Dispose();
            Directory.Delete(saves, true);
        }
    }

    [PodAndSotsbFact]
    public void The_clients_own_sotsb_save_comes_first_and_its_files_rebuilt()
    {
        var saves = Scratch("own");
        var (pod, runner, game) = NewGame();
        try
        {
            // slot C: SotSB's slot A as the Client writes a SotSB save (saves/sotsb/c.json)
            var dat = PodSecretLoad.FolderReader(SotsbData.Dir!)("SAVGAMA.DAT")!;
            var doc = SotsbEngineSave.FromFolders(dat, "SAVGAMA.DAT", new SaveModuleRef { Id = "sotsb" }, SotsbData.Dir!);
            var own = Path.Combine(saves, "sotsb", "c.json");
            Directory.CreateDirectory(Path.GetDirectoryName(own)!);
            ModuleJson.Write(own, doc);

            Assert.NotNull(PodClientWiring.SecretSave('C', saves, null)); // found without a game folder
            Assert.Null(PodClientWiring.SecretSave('A', saves, null));
            Assert.NotNull(PodClientWiring.SecretSave('A', saves, SotsbData.Dir));
            Assert.Null(PodClientWiring.SecretSave('B', saves, SotsbData.Dir));

            runner.Start(() => PodClientWiring.LoadSaved(pod, game, saves, null));
            Wait(runner);
            runner.Answer((1, false));
            var which = Assert.IsType<PodKeyMenuRequest>(Wait(runner));
            Assert.Equal(["C"], which.Items);
            runner.Answer((0, false));
            WaitDone(runner);
            var want = Expected(game, SotsbData.Dir!);
            Assert.Equal(want.Count, game.Memory.Party!.Members.Count);
            for (int i = 0; i < want.Count; i++)
                Assert.Equal(want[i][..0x19C], game.Memory.Party.Members[i].Record[..0x19C]);
        }
        finally
        {
            runner.Dispose();
            Directory.Delete(saves, true);
        }
    }

    [PodAndSotsbFact]
    public void An_npc_is_dropped_and_a_missing_member_file_skipped()
    {
        var (_, runner, game) = NewGame();
        try
        {
            var read = PodSecretLoad.FolderReader(SotsbData.Dir!);
            var dat = read("SAVGAMA.DAT")!;
            var stems = new SotsbSaveGame(dat).PartyFileStems;
            Func<string, byte[]?> files = name =>
            {
                if (name.Equals(stems[1] + ".SAV", StringComparison.OrdinalIgnoreCase))
                    return null; // the second member's record file is gone: skipped (root:55e)
                var b = read(name);
                if (b is not null && name.Equals(stems[2] + ".SAV", StringComparison.OrdinalIgnoreCase))
                {
                    b = (byte[])b.Clone();
                    b[0xFF] = 0x80; // SotSB 0x0FF lands on PoD's 0x147 (the move 0x0F2 -> 0x13A): an NPC, freed
                }
                return b;
            };
            var joined = PodSecretLoad.Load(game, dat, files);
            var want = Expected(game, SotsbData.Dir!, i => i != 1 && i != 2);
            Assert.Equal(want.Count, joined.Count);
            Assert.Equal(4, joined.Count);
            for (int i = 0; i < want.Count; i++)
                Assert.Equal(want[i][..0x19C], joined[i].Record[..0x19C]);
            Assert.Equal(4, game.Memory.PodGlobals[PodJoin.PartySizeGlobal]);
        }
        finally
        {
            runner.Dispose();
        }
    }

    /// <summary>The loader's roster erase <c>tpov_006e:09f2</c> per member after a Secret load: only under ROSTER DELETES
    /// (off by default, decided s61), and only in the PoD roster folder.</summary>
    [PodAndSotsbFact]
    public void The_roster_erase_after_a_secret_load_runs_only_under_roster_deletes()
    {
        var saves = Scratch("erase");
        var rosterDir = Scratch("erase-roster");
        try
        {
            foreach (bool on in new[] { false, true })
            {
                var (pod, runner, game) = NewGame();
                try
                {
                    // the members' names, as the import gives them; their roster files planted
                    var probe = NewGame();
                    PodSecretLoad.Load(probe.Game, File.ReadAllBytes(Path.Combine(SotsbData.Dir!, "SAVGAMA.DAT")),
                        PodSecretLoad.FolderReader(SotsbData.Dir!));
                    probe.Runner.Dispose();
                    var names = probe.Game.Memory.Party!.Members.Select(c => c.Name).ToList();
                    Assert.NotEmpty(names);
                    foreach (var n in names)
                        foreach (var f in PodSaveRules.RosterErased(n))
                            File.WriteAllBytes(Path.Combine(rosterDir, f), [1]);
                    File.WriteAllBytes(Path.Combine(rosterDir, "OTHER.pc"), [1]);
                    var roster = new PodRosterFolder(rosterDir, null, () => on);
                    runner.Start(() => PodClientWiring.LoadSaved(pod, game, saves, SotsbData.Dir, roster));
                    Wait(runner);
                    runner.Answer((1, false)); // Secret
                    Wait(runner);
                    runner.Answer((0, false)); // A
                    WaitDone(runner);
                    Assert.Equal(1, game.SecretLoads);
                    var left = Directory.GetFiles(rosterDir).Select(Path.GetFileName).ToHashSet();
                    Assert.Contains("OTHER.pc", left);
                    foreach (var n in names)
                        foreach (var f in PodSaveRules.RosterErased(n))
                            Assert.Equal(!on, left.Contains(f));
                }
                finally
                {
                    runner.Dispose();
                }
            }
        }
        finally
        {
            Directory.Delete(saves, true);
            Directory.Delete(rosterDir, true);
        }
    }

    /// <summary>A Secret load clears DS:8811 (<c>:2352</c>): after a Pools load the game is no longer a loaded one.</summary>
    [PodAndSotsbFact]
    public void A_secret_load_after_a_pools_load_leaves_a_new_game()
    {
        var (_, runner, game) = NewGame();
        try
        {
            game.LoadSave(Path.Combine(PodData.Dir!, "SAVGAMA.PTY"));
            Assert.True(game.Loaded);
            game.Memory.Party!.Members.Clear(); // the start menu offers Load only with no party left
            PodSecretLoad.Load(game, File.ReadAllBytes(Path.Combine(SotsbData.Dir!, "SAVGAMA.DAT")), PodSecretLoad.FolderReader(SotsbData.Dir!));
            Assert.False(game.Loaded);
            Assert.Equal(1, game.SecretLoads);
            Assert.Equal(0, game.Memory.GameMode);
        }
        finally
        {
            runner.Dispose();
        }
    }

    [PodAndSotsbFact]
    public void No_sotsb_save_ends_the_load_with_no_slot_menu()
    {
        var saves = Scratch("none");
        var (pod, runner, game) = NewGame();
        try
        {
            runner.Start(() => PodClientWiring.LoadSaved(pod, game, saves, null));
            Wait(runner);
            runner.Answer((1, false)); // Secret: no save anywhere, the load ends (DS:AB0E empty, no message)
            WaitDone(runner);
            Assert.Empty(game.Memory.Party?.Members ?? []);
        }
        finally
        {
            runner.Dispose();
            Directory.Delete(saves, true);
        }
    }

    /// <summary>The request the logic parked on (Start / Answer run it until it asks or ends); a delay answered.</summary>
    private static PlayerRequest? Wait(ScriptRunner runner)
    {
        while (runner.Pending is DelayRequest)
            runner.Answer(null);
        return runner.Pending;
    }

    private static void WaitDone(ScriptRunner runner)
    {
        Assert.Null(Wait(runner));
        Assert.Null(runner.Fault);
        Assert.False(runner.Busy);
    }
}
