using GoldBox.Data.Module;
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
        public int Bumps, DoorMenus;
        public List<TimeSpan> Holds { get; } = [];
        public DoorAction? ChooseDoorAction(DoorBarrier barrier, IReadOnlyList<DoorAction> choices)
        {
            DoorMenus++;
            return null;
        }
        public void Bump() => Bumps++;
        public Action? OnHold { get; init; }
        public void Hold(TimeSpan time)
        {
            Holds.Add(time);
            OnHold?.Invoke();
        }
        public void Message(AreaMessage message) { }
        public bool Camp() => false;
    }

    private static (PorGame Game, ListTraceSink Trace) Host(IGameContent content, string save, bool hooks = true, Ui? ui = null)
    {
        var program = hooks ? GoldBox.Characters.CotabProgram.Open(CotabData.Dir!) : null;
        var trace = new ListTraceSink();
        var player = new PorPlayer(new ScriptedEclHost { StopWhenInputMissing = true },
            new ScriptedEncounterUi { StopWhenInputMissing = true }, new RecordingCombatRunner(), ui ?? new Ui(),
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

    // One face of the party's square: the wall nibble (N / E in plane 0, S / W in plane 1) and the barrier bits.
    private static void SetFace(Span<byte> planes, int x, int y, int facing, int wall, int barrier)
    {
        ref byte w = ref planes[(facing is 0 or 2 ? 0 : DoorMap.PlaneSize) + y * 16 + x];
        w = facing is 0 or 4 ? (byte)((w & 0x0F) | wall << 4) : (byte)((w & 0xF0) | wall);
        int shift = facing;
        ref byte b = ref planes[DoorMap.BarrierPlane + y * 16 + x];
        b = (byte)((b & ~(3 << shift)) | barrier << shift);
    }

    private static PorGame RunningSave(Ui ui)
    {
        var (g, _) = Host(new CotabGameDirectory(CotabData.Dir!), Path.Combine(CotabData.Fixtures!, "running", "SAVGAME.DAT"),
            ui: ui);
        Assert.True(g.Loop.VmSteps);
        Assert.Equal(4, g.Memory.GameMode); // the 3D view: tpov_0099:0b80 steps
        return g;
    }

    [CotabFact]
    public void A_forward_step_moves_through_the_vm_with_the_move_delay()
    {
        // tpov_0099:0765 / 0b80 / 0813 (cotab-ecl.md §7 "Doors"): a passable face moves one square, with the step
        // sound's Delay(50); the cancel cell $7EC9 stays 0 and the door flags are reset.
        var ui = new Ui();
        var g = RunningSave(ui);
        var p = g.Memory.Position;
        var (x, y, f) = (p.X, p.Y, p.Facing);
        SetFace(g.Loop.Map!.Planes, x, y, f, 0, 0);
        g.Loop.DoorFlags.Bash = false;
        g.Loop.Execute(AreaCommand.Forward);
        int nx = ((sbyte)x + Facing.DeltaX(f) + 16) % 16, ny = ((sbyte)y + Facing.DeltaY(f) + 16) % 16;
        Assert.Equal((nx, ny), (g.Memory.Position.X, g.Memory.Position.Y));
        Assert.Equal([TimeSpan.FromMilliseconds(50)], ui.Holds);
        Assert.True(g.Loop.DoorFlags.Bash);
        Assert.True(g.Loop.LastVmCommand!.Stepped);
        Assert.Equal(0, ui.Bumps);
    }

    [CotabFact]
    public void A_door_with_only_exit_left_stays_a_door_and_makes_no_bump()
    {
        // Curse's tpov_0099:003c is empty (PoR 0x166CB seals the face) and its step has no bump call.
        var ui = new Ui();
        var g = RunningSave(ui);
        var p = g.Memory.Position;
        var (x, y, f) = (p.X, p.Y, p.Facing);
        var planes = g.Loop.Map!.Planes;
        SetFace(planes, x, y, f, 1, (int)DoorBarrier.Locked);
        g.Loop.DoorFlags.Bash = g.Loop.DoorFlags.Pick = g.Loop.DoorFlags.Knock = false;
        g.Loop.Execute(AreaCommand.Forward);
        Assert.Equal((x, y), (g.Memory.Position.X, g.Memory.Position.Y));
        Assert.Equal(DoorBarrier.Locked, g.Loop.Map.Passage(x, y, f));
        Assert.Equal(0, ui.DoorMenus);
        Assert.Equal(0, ui.Bumps);
        Assert.Empty(ui.Holds);
    }

    [CotabFact]
    public void The_door_menu_opens_on_a_locked_face_and_exit_leaves_it_shut()
    {
        var ui = new Ui();
        var g = RunningSave(ui);
        var p = g.Memory.Position;
        var (x, y, f) = (p.X, p.Y, p.Facing);
        SetFace(g.Loop.Map!.Planes, x, y, f, 1, (int)DoorBarrier.Locked);
        g.Loop.Execute(AreaCommand.Forward);
        Assert.Equal(1, ui.DoorMenus); // Bash is listed (DS:75A2 = 1 after the load)
        Assert.Equal((x, y), (g.Memory.Position.X, g.Memory.Position.Y));
        Assert.Equal(0, ui.Bumps);
    }

    // Curse's clock words $4BC6–$4BCC (tpov_00b6:03fa), read straight from the area.
    private static ushort[] ClockWords(PorGame g) =>
        [.. Enumerable.Range(0, GameClock.Cells).Select(i => g.Memory.Read((ushort)(0x4BC6 + i)))];

    [CotabFact]
    public void A_move_counts_curses_clock_words_a_minute_or_ten_with_search()
    {
        // tpov_0099:0813: tpov_00b6:03fa(1, 1), or (2, 1) with $7ECA bit 0 (Search); the clock words are $4BC6–$4BCC.
        var g = RunningSave(new Ui());
        var p = g.Memory.Position;
        SetFace(g.Loop.Map!.Planes, p.X, p.Y, p.Facing, 0, 0);
        long t0 = GameClock.TotalMinutes(g.Memory);
        var before = ClockWords(g);
        g.Loop.Execute(AreaCommand.Forward);
        Assert.Equal(t0 + 1, GameClock.TotalMinutes(g.Memory));
        Assert.NotEqual(before, ClockWords(g));
        g.Loop.Execute(AreaCommand.Search);
        p = g.Memory.Position;
        SetFace(g.Loop.Map.Planes, p.X, p.Y, p.Facing, 0, 0);
        g.Loop.Execute(AreaCommand.Forward);
        Assert.Equal(t0 + 11, GameClock.TotalMinutes(g.Memory));
    }

    [CotabFact]
    public void Look_costs_ten_minutes_on_curses_clock()
    {
        // The command read's L (tpov_0099:08df): $7ECA |= 2, tpov_00b6:03fa(2, 1); then the Look path.
        var g = RunningSave(new Ui());
        long t0 = GameClock.TotalMinutes(g.Memory);
        g.Loop.Execute(AreaCommand.Look);
        Assert.Equal(t0 + 10, GameClock.TotalMinutes(g.Memory));
    }

    [CotabFact]
    public void Clock_counts_the_unit_cell_through_the_host_chain()
    {
        // CLOCK (OVR 0x35E3) → tpov_00b6:03fa(unit = o2, count = o1): 3 hours on the clock words.
        var g = RunningSave(new Ui());
        long t0 = GameClock.TotalMinutes(g.Memory);
        ((IEclHost)g.Encounter).AdvanceClock(3, GameClock.Hours);
        Assert.Equal(t0 + 180, GameClock.TotalMinutes(g.Memory));
        Assert.Contains("AdvanceClock 3 3", ((ScriptedEclHost)g.AreaHost.Inner).Calls);
    }

    [CotabFact]
    public void Encamp_runs_curses_camp_routine_through_the_vm()
    {
        // OVR 0x399D: tpov_003c:3094 (vector 2, the camp menu, vector 3 after an interrupted rest), then the view
        // redraw; the camp menu is the host's PROGRAM 9 camp (the Client's camp screens), not PoR's Encamp.
        var ui = new Ui();
        var g = RunningSave(ui);
        var host = (ScriptedEclHost)g.AreaHost.Inner;
        host.CampInterrupted.Enqueue(true);
        long t0 = GameClock.TotalMinutes(g.Memory);
        g.Loop.Execute(AreaCommand.Encamp);
        Assert.Contains("Program 9", host.Calls);
        Assert.NotNull(g.Loop.LastVmCommand);
        Assert.False(g.Loop.LastVmCommand!.Stepped);
        Assert.False(g.Loop.Ended);
        Assert.Equal(t0, GameClock.TotalMinutes(g.Memory)); // no time passes outside the camp's own rest
        // The next key is no top-of-loop read: a step after it still runs vectors 0 and 1.
        var p = g.Memory.Position;
        SetFace(g.Loop.Map!.Planes, p.X, p.Y, p.Facing, 0, 0);
        g.Loop.Execute(AreaCommand.Forward);
        Assert.True(g.Loop.LastVmCommand!.Stepped);
    }

    [CotabFact]
    public void The_leave_area_flag_ends_the_area_loop()
    {
        // DS:4FE0 (PROGRAM 3, or DAMAGE's wipe): no step, the loop ends and the flag is cleared; no command runs after.
        var g = RunningSave(new Ui());
        var p = g.Memory.Position;
        var (x, y) = (p.X, p.Y);
        SetFace(g.Loop.Map!.Planes, x, y, p.Facing, 0, 0);
        g.Vm.LeaveArea = true;
        Assert.True(g.Loop.Ended); // already set at the prompt: the program reads no command
        g.Loop.Execute(AreaCommand.Forward);
        Assert.True(g.Loop.Ended);
        Assert.True(g.Loop.Defeated);
        Assert.Equal((x, y), (g.Memory.Position.X, g.Memory.Position.Y));
    }

    [CotabFact]
    public void A_step_that_sets_the_leave_area_flag_ends_the_loop()
    {
        // The flag set inside the step (here at the move's delay, as DAMAGE's wipe or PROGRAM 3 would): vector 1 runs
        // nothing, the command ends the loop and EclVm clears the flag (the loop's end, DS:4FE0 := 0).
        PorGame? game = null;
        var ui = new Ui { OnHold = () => game!.Vm.LeaveArea = true };
        var g = game = RunningSave(ui);
        var p = g.Memory.Position;
        SetFace(g.Loop.Map!.Planes, p.X, p.Y, p.Facing, 0, 0);
        g.Loop.Execute(AreaCommand.Forward);
        Assert.True(g.Loop.LastVmCommand!.AreaLoopEnded);
        Assert.False(g.Vm.LeaveArea);
        Assert.True(g.Loop.Ended);
        var q = (g.Memory.Position.X, g.Memory.Position.Y);
        g.Loop.Execute(AreaCommand.Forward); // nothing runs any more
        Assert.Equal(q, (g.Memory.Position.X, g.Memory.Position.Y));
    }

    [CotabFact]
    public void The_modules_shipped_save_loads_as_the_original()
    {
        var (dir, _) = Module.Value;
        var module = GameModule.Open(dir); // Curse's handler set is played now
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
    public void The_sky_pictures_have_the_sizes_the_backdrop_draw_places()
    {
        // tpov_0116:0184 (cotab-program-tables.md §4b): DS:7242 at text row 7 fills the view's lower 48 lines (block
        // 252, 88×48), the sun DS:723E is 24×24 (251), the north picture DS:723A 88×16 (250); the mapping is by size.
        var (dir, _) = Module.Value;
        foreach (var content in new GoldBox.Data.Games.IGameContent[] { new CotabGameDirectory(CotabData.Dir!), GameModule.Open(dir) })
        {
            Assert.Equal((88, 16), Size(content, 250));
            Assert.Equal((24, 24), Size(content, 251));
            Assert.Equal((88, 48), Size(content, 252));
        }
        static (int, int) Size(GoldBox.Data.Games.IGameContent c, int id) =>
            c.Picture("SKY", id) is [var p, ..] ? (p.Width, p.Height) : (0, 0);
    }

    [CotabFact]
    public void The_view_tables_come_from_curses_start_exe()
    {
        var (dir, _) = Module.Value;
        var folder = new CotabGameDirectory(CotabData.Dir!).ViewTables()!;
        // Curse's wall-piece layout is PoR's value for value (cotab-program-tables.md §3).
        Assert.Equal([0, 2, 6, 10, 22, 38, 54, 110, 132, 154], folder.Layout.Start);
        Assert.Equal(6, folder.ExploreCommands!.Count); // the 3D area's command line, six words
        // The sky list the redraw tpov_010d:00ba indexes by $4BFD / $4BFE: DS:0A8A (cotab-program-tables.md §4b).
        Assert.Equal([0, 15, 4, 11, 13, 2, 9, 14, 0, 15, 4, 11, 13, 2, 9, 14], folder.SkyColours);
        var doc = System.Text.Json.JsonSerializer.Deserialize<GoldBox.Data.Module.ViewTablesDocument>(
            File.ReadAllText(Path.Combine(dir, GoldBox.Data.Module.ViewTablesDocument.RelativePath)), GoldBox.Data.Module.ModuleSchemas.Strict)!;
        var module = GameModule.Open(dir).ViewTables()!;
        Assert.Equal(folder.Layout.Row, doc.Row);
        Assert.Equal(folder.SkyColours, module.SkyColours);
        Assert.Equal(folder.Layout.Column, module.Layout.Column);
        Assert.Equal(folder.ExploreCommands, module.ExploreCommands);
        Assert.Null(GameModule.Open(dir).Program()); // the other program tables are not located yet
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

    [CotabFact]
    public void Loadmon_takes_curses_loader_and_record_size()
    {
        var content = new CotabGameDirectory(CotabData.Dir!);
        var (g, _) = Host(content, SavePath("A"));
        byte[]? Read(string n) => File.Exists(Path.Combine(CotabData.Dir!, n)) ? File.ReadAllBytes(Path.Combine(CotabData.Dir!, n)) : null;
        // A monster with at least two items and two effects, so the copies' reversed lists show.
        var (disk, id, expected) = Enumerable.Range(1, 6)
            .Where(d => Read($"MON{d}CHA.DAX") is not null)
            .SelectMany(d => new GoldBox.Data.Dax.DaxFile(Read($"MON{d}CHA.DAX")!, "CHA").Entries
                .Select(e => (Disk: d, Id: (byte)e.Id, Rec: CotabNpcLoader.Load(Read, d, (byte)e.Id)!)))
            .First(x => x.Rec.Items.Count >= 2 && x.Rec.Effects.Count >= 2);
        g.Memory.Disk = (byte)disk;
        var party = g.Memory.Party!;
        int members = party.Members.Count;
        var before = g.Rng.Seed;
        g.Encounter.ClearMonsters();
        g.Encounter.LoadMonster(id, 3, 17);
        Assert.Equal(before, g.Rng.Seed); // tpov_00a1:329c draws no icon size or colour dice
        Assert.Equal(members + 3, party.Members.Count);
        Assert.Equal(3, g.Encounter.State.Monsters.Count);
        int slot = g.Encounter.State.Monsters[0][0x143];
        for (int k = 0; k < 3; k++)
        {
            var m = g.Encounter.State.Monsters[k];
            Assert.Equal(CotabNpcLoader.RecordSize, m.Record.Length);
            var want = (byte[])expected.Record.Clone();
            want[0x143] = (byte)slot; // the icon slot DS:761D, the only byte LOADMON sets
            Assert.Equal(want, m.Record);
            // tpov_003c:0465: the first keeps the loader's lists; each copy pushes the nodes onto its head (reversed).
            Assert.Equal(k == 0 ? expected.Items : Enumerable.Reverse(expected.Items), m.Items);
            Assert.Equal(k == 0 ? expected.Effects : Enumerable.Reverse(expected.Effects), m.Effects);
        }
        Assert.Equal(slot + 1, g.Encounter.State.IconSlot);
        Assert.True(g.Encounter.State.MonstersLoaded);
        // The DIFFICULTY option scales Curse's own fields (hostile 0x197, HP max 0x78, HP 0x1A4).
        Assert.Equal(new DifficultyRecord(0x197, 0x78, 0x1A4), DifficultyRecord.For(g.Encounter.State.Monsters[0]));
        // A missing block: the program halts; nothing is appended.
        g.Encounter.LoadMonster(250, 1, 17);
        Assert.Equal(3, g.Encounter.State.Monsters.Count);
    }

    [CotabFact]
    public void The_encounter_cells_are_curses()
    {
        var content = new CotabGameDirectory(CotabData.Dir!);
        var (g, _) = Host(content, SavePath("A"));
        var area = g.Memory.Cells6B00; // $7C00 on Curse
        g.Encounter.SetupMonster(5, 3, 7); // tpov_003c:03c9: area 0x580 = $7EC0, 0x582 = $7EC1
        int view = g.Encounter.ViewDistance();
        Assert.Equal(3, area[0x2C0]);
        Assert.Equal(Math.Min(3, view), area[0x2C1]);
        area[0x2C1] = 2;
        g.Encounter.Approach(); // tpov_003c:0835
        Assert.Equal(1, area[0x2C1]);

        var runner = (RecordingCombatRunner)g.Encounter.CombatRunner;
        g.Encounter.ClearMonsters();
        area[0x36C] = 1; // $7F6C, COMBAT tpov_003c:17e4 area 0x6D8
        area[0x2CA] = 3; // $7ECA (0x594): Search kept, Look cleared
        g.Encounter.Combat();
        Assert.Equal("Shop", runner.Calls[^1]);
        Assert.Equal(0, area[0x36C]);
        Assert.Equal(1, area[0x2CA]);
        area[0x2E2] = 1; // $7EE2 (0x5C4)
        g.Encounter.Combat();
        Assert.Equal("Temple", runner.Calls[^1]);
        Assert.Equal(0, area[0x2E2]);
        // The handler ends with DS:4FD3 := 3 outdoors ($4BE6 = 0), else 4, straight (DS:4FD4 kept).
        g.Memory.PreviousGameMode = 9;
        g.Memory.Cells4900[0xE6] = 0;
        g.Encounter.Combat();
        Assert.Equal(3, g.Memory.GameMode);
        g.Memory.Cells4900[0xE6] = 1;
        g.Encounter.Combat();
        Assert.Equal(4, g.Memory.GameMode);
        Assert.Equal(9, g.Memory.PreviousGameMode);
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

    [Fact]
    public void Sotsbs_load_and_save_erase_nothing_under_the_amiga_keys_or_with_roster_deletes_off()
    {
        // The Client's SotSB load / save roster erase (Program.cs): DOS's tpov_00f8:0c33 behind ROSTER DELETES; the
        // Amiga program's load and save delete no roster file (read s170), so under the Amiga keys nothing goes.
        var tmp = new TempFolder();
        string[] names = ["ALIAS.GUY", "ALIAS.SWG", "ALIAS.FX"];
        foreach (var f in names)
            File.WriteAllBytes(Path.Combine(tmp.Path, f), [1]);
        Assert.Equal(0, CotabRosterFiles.SotsbLoadSaveErase(rosterDeletes: true, amigaKeys: true, tmp.Path, names));
        Assert.Equal(0, CotabRosterFiles.SotsbLoadSaveErase(rosterDeletes: false, amigaKeys: false, tmp.Path, names));
        Assert.Equal(3, Directory.EnumerateFiles(tmp.Path).Count());
        Assert.Equal(3, CotabRosterFiles.SotsbLoadSaveErase(rosterDeletes: true, amigaKeys: false, tmp.Path, names));
        Assert.Empty(Directory.EnumerateFiles(tmp.Path));
    }
}

