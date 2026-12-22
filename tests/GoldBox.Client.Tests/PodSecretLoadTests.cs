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
        var d = GoldBox.Core.Tests.Support.TestTemp.Track(Path.Combine(Path.GetTempPath(), "goldbox-tests", "pod-secret-" + what + "-" + Guid.NewGuid().ToString("N")[..8]));
        Directory.CreateDirectory(d);
        return d;
    }

    private static (PodModule Pod, ScriptRunner Runner, PodGame Game) NewGame()
    {
        var dir = TestImportCache.Import("pod-module", PodData.Dir!, importer: (g, o) => PodImporter.Import(g, o)).Dir;
        var pod = PodModule.Open(ClientOptions.Parse(["--module", dir]), null, Path.GetTempPath())!;
        var runner = new ScriptRunner();
        PodGame game = null!;
        game = pod.NewGame(pod.NewPlayer(runner, () => game, new MenuHighlight()), 1, null);
        return (pod, runner, game);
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
            runner.Start(() => pod.LoadSaved(game, saves, SotsbData.Dir));
            var from = Assert.IsType<ChoiceRequest>(Wait(runner));
            Assert.Equal(["Pools", "Secret", "Exit"], from.Items);
            runner.Answer(1); // Secret
            var which = Assert.IsType<ChoiceRequest>(Wait(runner));
            Assert.Equal(["A"], which.Items); // only SAVGAMA.DAT ships
            runner.Answer(0);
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

            Assert.NotNull(PodModule.SecretSave('C', saves, null)); // found without a game folder
            Assert.Null(PodModule.SecretSave('A', saves, null));
            Assert.NotNull(PodModule.SecretSave('A', saves, SotsbData.Dir));
            Assert.Null(PodModule.SecretSave('B', saves, SotsbData.Dir));

            runner.Start(() => pod.LoadSaved(game, saves, null));
            Wait(runner);
            runner.Answer(1);
            var which = Assert.IsType<ChoiceRequest>(Wait(runner));
            Assert.Equal(["C"], which.Items);
            runner.Answer(0);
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

    /// <summary>s211 lane G: Load and Add &gt; Secret read the imported SotSB modules' saves (modules/sotsb-*/saves) after the
    /// player's own; Add lists each save's members (NPCs and party names left out) with the slot in the note.</summary>
    [PodAndSotsbFact]
    public void Secret_reads_the_imported_modules_saves_and_add_lists_their_members()
    {
        var saves = Scratch("modsaves");
        try
        {
            var dat = PodSecretLoad.FolderReader(SotsbData.Dir!)("SAVGAMA.DAT")!;
            var doc = SotsbEngineSave.FromFolders(dat, "SAVGAMA.DAT", new SaveModuleRef { Id = "sotsb" }, SotsbData.Dir!);
            var module = Path.Combine(saves, "modules", "sotsb-x", "saves");
            Directory.CreateDirectory(module);
            ModuleJson.Write(Path.Combine(module, "a.json"), doc);
            Directory.CreateDirectory(Path.Combine(saves, "sotsb"));
            ModuleJson.Write(Path.Combine(saves, "sotsb", "c.json"), doc); // the player's own, slot C

            Assert.Null(PodModule.SecretSave('A', saves, null));
            Assert.NotNull(PodModule.SecretSave('A', saves, null, [module]));
            Assert.NotNull(PodModule.SecretSave('C', saves, null, [module]));

            var read = PodSecretLoad.FolderReader(SotsbData.Dir!);
            var names = new SotsbSaveGame(dat).PartyFileStems
                .Select(stem => read(stem + ".SAV")).OfType<byte[]>()
                .Where(b => b.Length == 0x1B7 && b[0xFF] < 0x80)
                .Select(b => System.Text.Encoding.Latin1.GetString(b, 1, Math.Min((int)b[0], 15)).TrimEnd()).ToList();
            Assert.NotEmpty(names);
            var rows = PodModule.SecretSaveMembers(saves, null, [module], [names[0]]);
            Assert.Equal([.. names.Skip(1).Select(n => (n, "from saved game A")), .. names.Skip(1).Select(n => (n, "from saved game C"))],
                rows.Select(r => (r.Name, r.Note)));
            Assert.All(rows, r => Assert.Equal((0, 0x1B7), (r.Mode, r.Record.Length)));
            Assert.DoesNotContain(PodModule.SecretSaveMembers(saves, null, null, []), r => r.Note.EndsWith('A'));
        }
        finally
        {
            Directory.Delete(saves, true);
        }
    }

    /// <summary>docs/re/wide-hp.md section 6: a Client SotSB save's <c>hitPoints</c> (HP above 255; its rebuilt records hold
    /// 255) come over in Load &gt; Secret and Add &gt; Secret, through the import's HP recount (section 7); an original SAVGAMx.DAT has none.</summary>
    [PodAndSotsbFact]
    public void Secret_load_and_add_keep_hp_above_255_from_a_client_sotsb_save()
    {
        var saves = Scratch("widehp");
        var (_, runner, game) = NewGame();
        try
        {
            var dat = PodSecretLoad.FolderReader(SotsbData.Dir!)("SAVGAMA.DAT")!;
            var doc = SotsbEngineSave.FromFolders(dat, "SAVGAMA.DAT", new SaveModuleRef { Id = "sotsb" }, SotsbData.Dir!);
            doc = doc with
            {
                Party = [.. doc.Party!.Select(m =>
                {
                    var c = new GoldBox.Core.Ecl.EclCharacter(m.Raw, 0x1B7) { HpMax = 320, Hp = 300, HpRolled = 310 };
                    return m with { Raw = [.. c.Record], HitPoints = SavedHitPoints.Of(c) };
                })],
            };
            var own = Path.Combine(saves, "sotsb", "c.json");
            Directory.CreateDirectory(Path.GetDirectoryName(own)!);
            ModuleJson.Write(own, doc);

            var secret = PodModule.SecretSave('C', saves, null)!.Value;
            Assert.NotNull(secret.Doc);
            var joined = PodSecretLoad.Load(game, secret.Savgam, secret.Read, secret.Doc);
            Assert.NotEmpty(joined);
            // PoD's HP recount (tpov_006e:14c4) on the whole values: never less than before, the current HP moves with the maximum
            Assert.All(joined, m =>
            {
                Assert.True(m.HpMax >= 320 && m.HpRolled >= 310, $"{m.Name}: {m.Hp} {m.HpMax} {m.HpRolled}");
                Assert.Equal(m.HpMax - 320, m.Hp - 300);
                Assert.Equal(m.HpMax - m.HpRolled, game.Recalc!.ConstitutionHitPoints(m.Record, m.Record[0x19]) ?? 10);
            });

            var rows = PodModule.SecretSaveMembers(saves, null, null, []);
            Assert.NotEmpty(rows);
            Assert.All(rows, r => Assert.Equal((300, 320, 310), (r.WideHp!.Current, r.WideHp.Max, r.WideHp.Rolled)));
            Assert.Null(PodModule.SecretSave('A', saves, SotsbData.Dir)!.Value.Doc); // the original file: none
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

    /// <summary>The roster keeps every character (ROSTER DELETES removed, user s193): the program's erase
    /// <c>tpov_006e:09f2</c> (Drop, the writer, the loads) leaves the roster folder's files.</summary>
    [Fact]
    public void The_roster_folder_erases_nothing()
    {
        var rosterDir = Scratch("erase-roster");
        try
        {
            foreach (var f in PodSaveRules.RosterErased("Guy de Valois"))
                File.WriteAllBytes(Path.Combine(rosterDir, f), [1]);
            new PodRosterFolder(rosterDir, null).Erase("Guy de Valois");
            Assert.Equal(PodSaveRules.RosterErased("Guy de Valois").Order(StringComparer.Ordinal),
                Directory.GetFiles(rosterDir).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        }
        finally
        {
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
            runner.Start(() => pod.LoadSaved(game, saves, null));
            Wait(runner);
            runner.Answer(1); // Secret: no save anywhere, the load ends (DS:AB0E empty, no message)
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
