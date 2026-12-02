using GoldBox.Core.Doors;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cotab.Dosbox;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's save into play on the game host (<see cref="PorGame.FromCotabSave"/>, PLAN step 1 G6): the host chain runs
/// the same entry as the bare VM the golden traces confirm (<see cref="CotabTraceReplay.ApplySave"/> +
/// <see cref="EclVm.RunLoadedGame"/>), ADDNPC takes Curse's loader, and the roster erase follows the option.
/// </summary>
public sealed class CotabGameHostTests
{
    private static readonly Lazy<(string Dir, PorImportReport Report)> Module =
        new(() => TestImportCache.Import("cotab-module", CotabData.Dir!, importer: (g, o) => CotabImporter.Import(g, o)));

    private sealed class Ui : IAreaUi
    {
        public DoorAction? ChooseDoorAction(DoorBarrier barrier, IReadOnlyList<DoorAction> choices) => null;
        public void Bump() { }
        public void Message(AreaMessage message) { }
        public bool Camp() => false;
    }

    private static (PorGame Game, ListTraceSink Trace) Host(IGameContent content, string save, bool hooks = true)
    {
        var program = hooks ? GoldBox.Characters.CotabProgram.Open(CotabData.Dir!) : null;
        var trace = new ListTraceSink();
        var player = new PorPlayer(new ScriptedEclHost { StopWhenInputMissing = true },
            new ScriptedEncounterUi { StopWhenInputMissing = true }, new RecordingCombatRunner(), new Ui(),
            ConfigureVm: vm =>
            {
                vm.Trace = trace;
                if (program is not null)
                    GoldBox.Characters.CotabVmHooks.Attach(vm, program, faithful: true);
            });
        return (PorGame.FromCotabSave(content, PorViewArt.Load(content), save, player, 1), trace);
    }

    private static (EclVm Vm, EclRunResult Run, ListTraceSink Trace) Bare(string save)
    {
        var memory = new EclMemory(profile: EclProfiles.Cotab13);
        var trace = new ListTraceSink();
        var dir = new PorGameDirectory(CotabData.Dir!);
        var vm = new EclVm(memory, new ScriptedEclHost { StopWhenInputMissing = true }) { Scripts = dir, Trace = trace };
        GoldBox.Characters.CotabVmHooks.Attach(vm, GoldBox.Characters.CotabProgram.Open(CotabData.Dir!), faithful: true);
        CotabTraceReplay.ApplySave(vm, save, CotabData.Dir!);
        return (vm, vm.RunLoadedGame(), trace);
    }

    public static TheoryData<string> Saves() => [.. "ABCDEFGHIJ".Select(c => c.ToString())];

    private static string SavePath(string letter) => letter == "A"
        ? Path.Combine(CotabData.Dir!, "SAVGAMA.DAT")
        : Path.Combine(CotabData.Fixtures!, "dosbox-v1.3", "saves", $"SAVGAM{letter}.DAT");

    [CotabTraceTheory]
    [MemberData(nameof(Saves))]
    public void The_host_runs_the_entry_the_bare_vm_runs(string letter)
    {
        var path = SavePath(letter);
        var (g, trace) = Host(new CotabGameDirectory(CotabData.Dir!), path);
        var (vm, run, bare) = Bare(path);
        Assert.Equal(run.Reason, g.EntryRun.Reason);
        Assert.Equal((vm.CurrentScript, vm.CurrentDisk), (g.Vm.CurrentScript, g.Vm.CurrentDisk));
        Assert.Equal(bare.Steps.Select(s => (s.Pc, s.Op, s.Script)), trace.Steps.Select(s => (s.Pc, s.Op, s.Script)));
        Assert.Equal(vm.Memory.Cells4900.ToArray(), g.Memory.Cells4900.ToArray());
        Assert.Equal(vm.Memory.Cells6B00.ToArray(), g.Memory.Cells6B00.ToArray());
        var (p, q) = (vm.Memory.Position, g.Memory.Position);
        Assert.Equal((p.X, p.Y, p.Facing), (q.X, q.Y, q.Facing));
        Assert.Equal(vm.Memory.Party!.Members.Select(m => m.Name), g.Memory.Party!.Members.Select(m => m.Name));
        Assert.Equal(6, g.Memory.Party.Members.Count);
        Assert.NotNull(g.CotabLoad);
        // Every save of the set was made with the mode byte 0 (cotab_test_save.py patches save A): the loader reads no
        // map; only a LOADFILES in the entry puts one in memory (D–G's vectors 4 load none, as mapless_35's trace).
        Assert.False(g.CotabLoad!.ReadsMap);
    }

    [CotabFact]
    public void A_program_written_save_reads_its_map_and_wall_sets()
    {
        // tests/fixtures-private/cotab/running: the camp's Save in script 1 (mode byte 2, $4BC5 = 1, wall sets 1–3 in slots
        // 1–3): the loader reads the map and the three sets before the entry (CotabSaveGame.Load).
        var path = Path.Combine(CotabData.Fixtures!, "running", "SAVGAME.DAT");
        var content = new CotabGameDirectory(CotabData.Dir!);
        var (g, trace) = Host(content, path);
        var (vm, run, bare) = Bare(path);
        Assert.True(g.CotabLoad!.ReadsMap);
        Assert.Equal([(1, 1), (2, 2), (3, 3)], g.CotabLoad.WallSetLoads.Select(w => ((int)w.Id, (int)w.Slot)));
        Assert.Equal(1, g.Loop.Map!.Id);
        for (int k = 1; k <= 3; k++)
            Assert.Equal(k, g.Art.WallCache.Set(k));
        Assert.Empty(g.Art.Diagnostics);
        Assert.Equal(run.Reason, g.EntryRun.Reason);
        Assert.Equal(bare.Steps.Select(s => (s.Pc, s.Op, s.Script)), trace.Steps.Select(s => (s.Pc, s.Op, s.Script)));
        var p = g.Memory.Position;
        Assert.Equal((byte)g.Loop.Map.Wall(p.X, p.Y, p.Facing), p.WallAhead);
    }

    [CotabFact]
    public void The_modules_shipped_save_loads_as_the_original()
    {
        var (dir, _) = Module.Value;
        var module = PorModule.Open(dir); // Curse's handler set is played now
        Assert.Same(GameProfiles.Cotab, module.Game);
        var json = Path.Combine(module.SaveFolder!, "a.json");
        Assert.True(PorGame.IsCotabSave(json));
        Assert.True(PorGame.IsCotabSave(SavePath("A")));
        var (g, trace) = Host(module, json);
        var (vm, run, bare) = Bare(SavePath("A"));
        Assert.Equal(run.Reason, g.EntryRun.Reason);
        Assert.Equal(1, g.Vm.CurrentScript); // a new game: script 1 from disk 2
        Assert.Equal(bare.Steps.Select(s => (s.Pc, s.Op)), trace.Steps.Select(s => (s.Pc, s.Op)));
        Assert.Equal(vm.Memory.Party!.Members.Select(m => m.Record), g.Memory.Party!.Members.Select(m => m.Record));
        // The members the loader names: their roster files (tpov_00a1:0c90), stem + .GUY / .SWG / .FX.
        Assert.Equal(3 * g.Memory.Party.Members.Count, g.CotabLoad!.ErasedFiles.Count);
    }

    [CotabFact]
    public void The_view_tables_come_from_curses_start_exe()
    {
        var (dir, _) = Module.Value;
        var folder = new CotabGameDirectory(CotabData.Dir!).ViewTables()!;
        // Curse's wall-piece layout is PoR's value for value (cotab-program-tables.md §3).
        Assert.Equal([0, 2, 6, 10, 22, 38, 54, 110, 132, 154], folder.Layout.Start);
        Assert.Equal(6, folder.ExploreCommands!.Count); // the 3D area's command line, six words
        var doc = System.Text.Json.JsonSerializer.Deserialize<GoldBox.Data.Module.ViewTablesDocument>(
            File.ReadAllText(Path.Combine(dir, GoldBox.Data.Module.ViewTablesDocument.RelativePath)), GoldBox.Data.Module.ModuleSchemas.Strict)!;
        var module = PorModule.Open(dir).ViewTables()!;
        Assert.Equal(folder.Layout.Row, doc.Row);
        Assert.Equal(folder.SkyColours, module.SkyColours);
        Assert.Equal(folder.Layout.Column, module.Layout.Column);
        Assert.Equal(folder.ExploreCommands, module.ExploreCommands);
        Assert.Null(PorModule.Open(dir).Program()); // the other program tables are not located yet
    }

    [CotabFact]
    public void A_pool_of_radiance_save_is_refused()
    {
        var tmp = new TempFolder();
        var bad = Path.Combine(tmp.Path, "SAVGAMA.DAT");
        File.WriteAllBytes(bad, new byte[100]);
        Assert.False(PorGame.IsCotabSave(bad));
        Assert.Throws<FormatException>(() => Host(new CotabGameDirectory(CotabData.Dir!), bad, hooks: false));
    }

    [CotabFact]
    public void Addnpc_takes_curses_loader_and_draws_no_roll()
    {
        var content = new CotabGameDirectory(CotabData.Dir!);
        var (g, _) = Host(content, SavePath("A"));
        var id = (byte)new GoldBox.Data.Dax.DaxFile(File.ReadAllBytes(Path.Combine(CotabData.Dir!, "MON2CHA.DAX")), "MON2CHA.DAX").Entries[0].Id;
        g.Memory.Disk = 2;
        var before = g.Rng.Seed;
        var npc = g.Encounter.CreateNpc(id);
        Assert.NotNull(npc);
        var expected = CotabNpcLoader.Load(n => File.Exists(Path.Combine(CotabData.Dir!, n)) ? File.ReadAllBytes(Path.Combine(CotabData.Dir!, n)) : null, 2, id)!;
        Assert.Equal(expected.Record, npc!.Record);
        Assert.Equal(expected.Items, npc.Items);
        Assert.Equal(expected.Effects, npc.Effects);
        Assert.Equal(before, g.Rng.Seed); // PoR's random byte and portrait dice are not drawn
        Assert.Null(g.Encounter.CreateNpc(250)); // no such block: the program halts
    }

    [Fact]
    public void The_roster_erase_touches_only_the_named_files_in_the_folder()
    {
        var tmp = new TempFolder();
        foreach (var f in new[] { "ALIAS.GUY", "alias.swg", "OTHER.GUY", "ALIAS.TXT" })
            File.WriteAllBytes(Path.Combine(tmp.Path, f), [1]);
        Assert.Equal(2, CotabRosterFiles.Erase(tmp.Path, ["ALIAS.GUY", "ALIAS.SWG", "ALIAS.FX", "../OTHER.GUY"]));
        Assert.Equal(["ALIAS.TXT", "OTHER.GUY"], Directory.EnumerateFiles(tmp.Path).Select(Path.GetFileName).Order());
        Assert.Equal(0, CotabRosterFiles.Erase(Path.Combine(tmp.Path, "none"), ["ALIAS.GUY"]));
    }
}

