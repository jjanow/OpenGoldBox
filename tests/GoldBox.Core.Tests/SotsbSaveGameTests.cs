using System.Buffers.Binary;
using GoldBox.Core.Doors;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Sotsb;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's save (docs/re/sotsb-save.md; writer <c>tpov_00f8:2fab</c>, loader <c>tpov_00f8:2813</c>): the 5,469-byte
/// <c>SAVGAMx.DAT</c> and its member files round-trip through the engine save, the loader puts the right cells and party
/// into the VM, the area loop reloads the script by id (no script bytes), and the game host loads save A and starts a
/// new game on SotSB's handlers.
/// </summary>
public sealed class SotsbSaveGameTests
{
    private static string Dir => SotsbData.Dir!;
    private static string SaveA => Path.Combine(Dir, "SAVGAMA.DAT");

    private static byte[]? ReadDir(string name) =>
        Directory.EnumerateFiles(Dir).FirstOrDefault(f => string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase))
            is { } p ? File.ReadAllBytes(p) : null;

    private static SaveModuleRef Module => new() { Id = "sotsb-test" };

    private static EclVm Vm(IEclScriptSource? scripts = null) =>
        new(new EclMemory(profile: EclProfiles.Sotsb13), new ScriptedEclHost { StopWhenInputMissing = true }) { Scripts = scripts };

    [SotsbFact]
    public void The_shipped_save_has_the_layout()
    {
        var sg = SotsbSaveGame.Open(SaveA);
        Assert.Equal(1, sg.Disk);
        Assert.Equal(1, sg.DiskCell);
        Assert.Equal(0, sg.ScriptId); // a new game: the area loop starts script 17
        Assert.Equal(6, sg.PartySize);
        Assert.Equal(["CHRDATA1", "CHRDATA2", "CHRDATA3", "CHRDATA4", "CHRDATA5", "CHRDATA6"], sg.PartyFileStems);
        Assert.Equal([(0, 1), (-1, -1), (-1, -1)], sg.WallSets.Select(w => ((int)w.Id, (int)w.Slot)));
        Assert.Equal(1, sg.Cell(0x4BE6));
        Assert.Equal(6, sg.Cell(0x7F3E));
    }

    [SotsbFact]
    public void The_shipped_save_round_trips_through_the_engine_save()
    {
        var doc = SotsbEngineSave.FromFolders(File.ReadAllBytes(SaveA), "SAVGAMA.DAT", Module, Dir);
        Assert.Equal(EclProfiles.Sotsb13Name, doc.Vm);
        Assert.Equal(["4B00", "7A00", "7C00"], doc.Memory.Select(r => r.Name));
        Assert.Null(doc.Script.MatchesModule);
        Assert.Equal("A", doc.Sotsb!.Slot);
        Assert.Equal(6, doc.Party!.Count);
        // Through JSON and back to the original files, byte for byte.
        var tmp = Path.Combine(new TempFolder().Path, "a.json");
        ModuleJson.Write(tmp, doc);
        var back = ModuleJson.Read<EngineSaveDocument>(tmp);
        var files = SotsbEngineSave.ToOriginalFiles(back);
        Assert.Equal(1 + 6 + 3, files.Count); // SAVGAMA, six .SAV, three .SFX (members 1, 2, 4)
        foreach (var (name, bytes) in files)
            Assert.True(ReadDir(name) is { } orig && orig.SequenceEqual(bytes), name);
    }

    [SotsbFact]
    public void The_importer_step_writes_saves_a_json()
    {
        var root = ShippedModule();
        var doc = ModuleJson.Read<EngineSaveDocument>(Path.Combine(root, "saves", "a.json"));
        Assert.Equal("sotsb", doc.Module.Id);
        Assert.True(File.ReadAllBytes(SaveA).SequenceEqual(SotsbEngineSave.ToSavgam(doc)));
    }

    /// <summary>A module folder with only the manifest and the importer step's <c>saves/a.json</c>.</summary>
    private static string ShippedModule()
    {
        var root = Path.Combine(new TempFolder().Path, "sotsb");
        Directory.CreateDirectory(root);
        new ModuleManifest { FormatVersion = "0.1", Id = "sotsb", Vm = EclProfiles.Sotsb13Name }.Save(root);
        Assert.Equal(1, SotsbEngineSave.WriteShipped(Dir, root));
        return root;
    }

    [SotsbFact]
    public void A_member_whose_file_is_missing_is_skipped_and_not_counted()
    {
        var vm = Vm();
        var sg = SotsbSaveGame.Open(SaveA);
        sg.ApplyTo(vm, name => name.Equals("CHRDATA3.SAV", StringComparison.OrdinalIgnoreCase) ? null : ReadDir(name));
        Assert.Equal(5, vm.Memory.Party!.Members.Count);
        var w = SotsbSaveGame.Build(vm.Memory, vm.Memory.Party, 'B', 1, 1, sg.WallSets);
        var b = new SotsbSaveGame(w.Savgam);
        Assert.Equal((5, 5), (b.Cell(0x7F3E), (int)b.PartySize));
        Assert.Equal(["CHRDATB1", "CHRDATB2", "CHRDATB3", "CHRDATB4", "CHRDATB5"], b.PartyFileStems);
    }

    [SotsbFact]
    public void The_loader_fills_the_vm()
    {
        var vm = Vm();
        var load = SotsbSaveGame.Open(SaveA).ApplyTo(vm, ReadDir);
        var m = vm.Memory;
        Assert.Equal(1, m.Read(0x4BE6));
        Assert.Equal(6, m.Read(0x7F3E)); // zeroed, then counted up per member
        Assert.Equal(1, m.Disk);
        Assert.Equal((0, 0), (m.GameMode, m.PreviousGameMode));
        Assert.Equal(4, m.GameSpeed); // $4BFC → DS:67D6
        Assert.Equal((7, 13, 0), (m.Position.X, m.Position.Y, m.Position.Facing));
        var party = m.Party!;
        Assert.Equal(6, party.Members.Count);
        Assert.Equal(0, party.CurrentIndex);
        Assert.Equal([0, 1, 2, 3, 4, 5], party.Members.Select(c => (int)c[0x155]));
        foreach (var c in party.Members)
            foreach (int o in (int[])[0x161, 0xFB, 0x1A1, 0x19D])
                Assert.Equal(0, BinaryPrimitives.ReadInt32LittleEndian(c.Record.AsSpan(o)));
        Assert.Equal([1, 1, 0, 3, 0, 0], party.Members.Select(c => c.Effects.Count));
        Assert.False(load.ReadsMap); // the first wall-set slot's id is 0
        Assert.Empty(load.WallSetLoads);
        Assert.False(load.BigPicture121);
        Assert.Equal((1, 1, 4), (load.Ds67EB, load.Ds67ED, load.Ds67D6)); // $4BFF = 3
        Assert.Equal(18, load.ErasedFiles.Count);
        Assert.Contains(vm.Diagnostics, d => d.Contains("tpov_0151:2141"));
    }

    [SotsbFact]
    public void The_writer_writes_the_loaded_save_again()
    {
        var vm = Vm();
        var sg = SotsbSaveGame.Open(SaveA);
        var load = sg.ApplyTo(vm, ReadDir);
        // The loader's last stores: DS:67E8 = the saved DS:67E7, DS:67E7 = 0; the saved bytes are both 0 here.
        var w = SotsbSaveGame.Build(vm.Memory, vm.Memory.Party!, 'A', load.Ds67EB, load.Ds67ED, sg.WallSets);
        var orig = File.ReadAllBytes(SaveA);
        Assert.Equal(orig[..SotsbSaveGame.OffNames], w.Savgam[..SotsbSaveGame.OffNames]);
        Assert.Equal(sg.PartyFileStems, new SotsbSaveGame(w.Savgam).PartyFileStems);
        // The records as loaded (list pointers zeroed); the effects' +5 pointers too.
        Assert.Equal(6 + 3, w.Files.Count);
    }

    [SotsbFact]
    public void A_new_game_save_starts_script_17_on_disk_2()
    {
        var dir = new SotsbContent(Dir);
        var vm = Vm(dir);
        var (_, run) = SotsbSaveGame.Open(SaveA).LoadGame(vm, ReadDir);
        Assert.NotEqual(EclStopReason.Fault, run.Reason);
        Assert.Equal(2, vm.Memory.Disk);
        Assert.Equal((17, 2), (vm.CurrentScript, vm.CurrentDisk));
    }

    [SotsbFact]
    public void A_saved_script_is_reloaded_by_id_from_the_saved_disk()
    {
        var dir = new SotsbContent(Dir);
        int script = Enumerable.Range(1, 255).First(id => id != 17 && dir.LoadBlock(3, id) is not null);
        var bytes = File.ReadAllBytes(SaveA);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(SotsbSaveGame.Off4B00 + 2 * (0x4BF2 - 0x4B00)), (ushort)script);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(SotsbSaveGame.Off7C00 + 2 * (0x7F12 - 0x7C00)), 3);
        var sources = new LoggingScripts(dir);
        var vm = Vm(sources);
        new SotsbSaveGame(bytes).ApplyTo(vm, ReadDir);
        Assert.Equal((script, 3), (vm.CurrentScript, vm.CurrentDisk));
        vm.RunLoadedGame();
        Assert.Equal((3, script), sources.Loaded[0]); // the area loop's load by id: nothing came from the save
        var block = dir.LoadBlock(3, script)!;
        Assert.True(vm.Memory.ScriptArea[..(block.Length - 2)].SequenceEqual(block.AsSpan(2)));
    }

    private sealed class LoggingScripts(IEclScriptSource inner) : IEclScriptSource
    {
        public List<(int Disk, int Script)> Loaded { get; } = [];
        public byte[]? LoadBlock(int disk, int script)
        {
            Loaded.Add((disk, script));
            return inner.LoadBlock(disk, script);
        }
    }

    [Fact]
    public void A_container_keeps_its_contents_after_it()
    {
        static byte[] Item(byte type = 0, byte count = 0)
        {
            var r = new byte[SotsbSaveGame.ItemFileRecordSize];
            Array.Fill(r, (byte)0x11);
            r[0x2E] = type;
            r[0x39] = count;
            return r;
        }
        byte[] file = [.. Item(), .. Item(SotsbSaveGame.ContainerType, 2), .. Item(), .. Item(), .. Item()];
        var items = SotsbSaveGame.ReadItems(file);
        Assert.Equal([67, 3 * 67, 67], items.Select(i => i.Length));
        Assert.All(items, i => Assert.Equal(0, BinaryPrimitives.ReadInt32LittleEndian(i.AsSpan(0x2A))));
        Assert.Equal(0x11, items[0][0x3F]); // not a container: +0x3F is kept
        foreach (int k in (int[])[0, 67, 134])
            Assert.Equal(0, BinaryPrimitives.ReadInt32LittleEndian(items[1].AsSpan(k + 0x3F)));
        Assert.Equal(0x11, items[1][67 + 0x2A]); // a content's own +0x2A stays as the file has it
    }

    [Fact]
    public void LoadChar_sets_0x6D_and_zeroes_the_list_pointers()
    {
        var vm = Vm();
        bool missing = false;
        var r = new byte[SotsbSaveGame.RecordFileSize];
        Array.Fill(r, (byte)0x22);
        r[0x114] = 0; r[0x101] = 3; r[0x6B] = 6; r[0x111] = 0; r[0x112] = 5; r[0xEF] = 4; r[0x6D] = 0;
        var c = SotsbSaveGame.LoadChar(vm, r, null, [1, 2, 3, 4, 5, 6, 7, 8, 9], ref missing);
        Assert.Equal(1, c[0x6D]); // 0x101 = 3 and 0xEF (4) < the first class level (5)
        Assert.Equal(0, BinaryPrimitives.ReadInt32LittleEndian(c.Record.AsSpan(0x161)));
        Assert.Equal([1, 2, 3, 4, 5, 0, 0, 0, 0], c.Effects.Single());
        Assert.True(missing);
        r[0xEF] = 5;
        Assert.Equal(0, SotsbSaveGame.LoadChar(vm, r, null, null, ref missing)[0x6D]);
        r[0x114] = 1;
        Assert.Equal(1, SotsbSaveGame.LoadChar(vm, r, null, null, ref missing)[0x6D]);
    }

    [Fact]
    public void Join_takes_the_lowest_free_icon_slot_and_counts_the_party()
    {
        var vm = Vm();
        var party = new EclParty();
        bool missing = false;
        var a = new EclCharacter(null, EclCharacter.SotsbRecordSize) { [0x155] = 9 };
        var b = new EclCharacter(null, EclCharacter.SotsbRecordSize) { [0xFF] = 0x80 };
        SotsbSaveGame.Join(vm, party, a, ref missing);
        Assert.False(missing);
        SotsbSaveGame.Join(vm, party, b, ref missing);
        Assert.Equal((0, 1), (a[0x155], b[0x155]));
        Assert.Equal(2, vm.Memory.Read(0x7F3E));
        Assert.Equal(1, party.CurrentIndex);
        Assert.True(missing); // 0xFF ≥ 0x80: tpov_0164:0366, not wired on this VM
    }

    // --- The game host ---

    private sealed class NoUi : IAreaUi
    {
        public DoorAction? ChooseDoorAction(DoorBarrier barrier, IReadOnlyList<DoorAction> choices) => null;
        public void Bump() { }
        public void Hold(TimeSpan time) { }
        public void Message(AreaMessage message) { }
        public bool Camp() => false;
    }

    /// <summary>SotSB's own view art (sotsb-view3d.md): its 3D view tables, wall sets and tiles.</summary>
    private static PorViewArt StandInArt() => PorViewArt.Load(new SotsbContent(Dir));

    private static PorPlayer Player() => new(new ScriptedEclHost { StopWhenInputMissing = true },
        new ScriptedEncounterUi { StopWhenInputMissing = true }, new RecordingCombatRunner(), new NoUi());

    [SotsbHostFact]
    public void The_host_loads_save_A_on_sotsb_handlers()
    {
        var content = new SotsbContent(Dir);
        var g = PorGame.FromSotsbSave(content, StandInArt(), SaveA, Player(), 1);
        Assert.Equal(EclHandlerSet.Sotsb, g.Vm.Profile.Handlers);
        Assert.True(g.SotsbLoaded);
        Assert.Equal(6, g.Memory.Party!.Members.Count);
        // $4BF2 = 0: script 17 on disk 2, loaded by id; its vector 4 runs to its first input (the scripted host has none).
        Assert.Equal((17, 2), (g.Vm.CurrentScript, g.Vm.CurrentDisk));
        Assert.Equal(EclStopReason.AwaitingInput, g.EntryRun.Reason);
        Assert.Equal(2, g.Memory.Disk);
    }

    /// <summary>A host on an imported module (no data segment): the recalculations come from its rules files
    /// (PorGame.SotsbRecalc, the VM's hooks), and LOADMON's record from SotSB's loader (439 bytes, 0x43-byte items).</summary>
    [SotsbHostFact]
    public void A_host_on_the_module_recalculates_and_loads_sotsb_monsters()
    {
        var (dir, _) = TestImportCache.Import("sotsb-module", Dir, importer: (gd, o) => SotsbImporter.Import(gd, o));
        var content = GameModule.OpenContent(dir);
        var g = PorGame.FromSotsbSave(content, StandInArt(), Path.Combine(dir, "saves", "a.json"), Player(), 1);
        Assert.NotNull(g.SotsbRecalc);
        Assert.NotNull(g.Vm.SotsbStatRecalc);
        Assert.NotNull(g.Vm.SotsbReady);
        Assert.NotNull(g.Vm.SotsbItemHandler);
        Assert.DoesNotContain(g.Vm.Diagnostics, d => d.Contains("2141") || d.Contains("0366"));
        g.Encounter.ClearMonsters();
        g.Encounter.LoadMonster(1, 1, 1);
        var m = Assert.Single(g.Encounter.State.Monsters);
        Assert.Equal(EclCharacter.SotsbRecordSize, m.Record.Length);
        Assert.All(m.Items, i => Assert.Equal(0x43, i.Length));
    }

    /// <summary>A SotSB fight on the kit from the folder's rules (sotsb-party.md §4b "Wiring"): save A's party against
    /// monsters on the 3D arena (fight start and placement on SotSB's tables), the round start with the square scan on
    /// the fight's map and SotSB's turn order.</summary>
    [SotsbHostFact]
    public void A_fight_runs_on_the_sotsb_kit()
    {
        var content = new GoldBox.Data.Games.SotsbGameDirectory(Dir);
        var g = PorGame.FromSotsbSave(content, StandInArt(), SaveA, Player(), 1);
        Assert.True(PorFight.Kit(content) is { Sotsb: true }); // the host gets the kit (s156)
        var kit = GoldBox.Data.Sotsb.SotsbFight.Kit(content.RulesTables()!, content.ItemTypes()!)!;
        Assert.True(kit.Sotsb);
        kit.Recalculate = _ => { }; // stand-in: SotSB's recalculation is not ported (PoR's does not fit the record)
        g.Encounter.ClearMonsters();
        g.Encounter.LoadMonster(1, 4, 1);
        var area = PorFight.Area(g.Memory, (g.Encounter.Map as MapPlanes)?.Planes, g.Vm.CurrentScript);
        Assert.Equal(1, area.ViewMode); // $4BE6 set
        // The SotSB host loads no area map yet: an open one (no walls) stands in.
        area = new FightStartArea { ViewMode = 1, PartyX = area.PartyX, PartyY = area.PartyY, PartyFacing = area.PartyFacing,
            Map = new AreaMap(new byte[AreaMap.PlanesLength]) };
        var fight = kit.Create(g.Memory, g.Encounter.State, g.Rng.Next, area);
        Assert.True(fight.Sotsb);
        Assert.True(fight.List.Count > 6);
        Assert.Equal(Fight.CotabIdleRounds, fight.State.RoundLimit); // tpov_0097:15d5: DS:8DC8 = 15
        Assert.True(((CombatMap)fight.Geometry).Sotsb); // SotSB's probe, body types and placement
        // The round's own steps (Fight.Round with Sotsb); the turns are left out: they run Curse's AI, which does not
        // fit SotSB's record yet (its memorised-spell slots) [?].
        var map = Assert.IsType<CombatMap>(fight.Geometry);
        foreach (var c in fight.List)
            FightRules.BeginRoundSotsb(c, fight.Record(c), fight.State, fight.Items, g.Memory, g.Rng.Next, fight.Effects, map);
        var order = FightRules.TurnOrderSotsb(fight.List, c => fight.Record(c).InitiativeValue, g.Rng.Next);
        Assert.Equal(fight.List.Count, order.Count);
        for (int i = 1; i < order.Count; i++)
            Assert.True(fight.Record(order[i - 1]).InitiativeValue >= fight.Record(order[i]).InitiativeValue);
        Assert.Contains(fight.List, c => map.OnMap(c));
    }

    [SotsbHostFact]
    public void The_host_wires_LoadChars_recalculations_for_a_game_folder()
    {
        var g = PorGame.FromSotsbSave(new SotsbContent(Dir), StandInArt(), SaveA, Player(), 1);
        Assert.NotNull(g.Vm.SotsbStatRecalc); // SotsbProgram.RecalcFor: START.EXE's data segment and ITEMS
        Assert.NotNull(g.Vm.SotsbClassRecalc);
        Assert.DoesNotContain(g.Vm.Diagnostics, d => d.Contains("tpov_0151:2141"));
    }

    [SotsbHostFact]
    public void The_host_starts_a_new_game_and_the_demo()
    {
        var content = new SotsbContent(Dir);
        var g = PorGame.SotsbNewGame(content, StandInArt(), new EclParty(), Player(), 1);
        Assert.Equal(2, g.Memory.Read(0x4CF4));
        g.RunSotsbBegin();
        Assert.NotEqual(EclStopReason.Fault, g.EntryRun.Reason);
        Assert.Equal((17, 2), (g.Vm.CurrentScript, (int)g.Memory.Disk));
        Assert.Equal(17, g.Memory.Read(0x4BF2)); // no switch: the running id stored
        var demo = PorGame.SotsbNewGame(content, StandInArt(), new EclParty(), Player(), 1, demo: true);
        demo.RunSotsbBegin();
        Assert.NotEqual(EclStopReason.Fault, demo.EntryRun.Reason);
        Assert.Equal((3, 1), (demo.Vm.CurrentScript, (int)demo.Memory.Disk));
    }

    /// <summary>A new game's level word $4CF4 is the module's <c>difficulty.default</c> (the level's number 0-4, as camp
    /// Alter stores it; s207): SQUIRE 1 where the module sets it, fixed or not; the shipped game's VETERAN 2 above.</summary>
    [SotsbHostFact]
    public void A_new_game_takes_the_modules_default_level()
    {
        foreach (var (allowed, word, level) in new[] { (true, "squire", 1), (false, "champion", 4) })
        {
            var root = Path.Combine(new TempFolder().Path, "sotsb");
            Directory.CreateDirectory(root);
            new ModuleManifest
            {
                FormatVersion = "0.2", Id = "sotsb", Vm = EclProfiles.Sotsb13Name,
                Features = new ModuleFeatures { Difficulty = new ModuleDifficulty { Allowed = allowed, Default = word } },
            }.Save(root);
            var content = GameModule.OpenContent(root);
            var g = PorGame.SotsbNewGame(content, StandInArt(), new EclParty(), Player(), 1);
            Assert.Equal(level, g.Memory.Read(0x4CF4));
            Assert.Equal((DifficultyLevel)level, g.Encounter.Difficulty());
        }
    }

    [SotsbHostFact]
    public void The_area_jump_enters_the_script_on_its_disk_at_the_square()
    {
        var content = new SotsbContent(Dir);
        // nobody in play: the entry leaves at once (tpov_0050:3d56); with save A's party it enters the script's map
        var empty = PorGame.EnterSotsb(content, StandInArt(), 16, 3, 3, 0, Player(), 1);
        Assert.Null(empty.Loop.Map);
        var party = PorGame.LoadSotsbSave(content, StandInArt(), SaveA, Player(), 1).Memory.Party;
        var g = PorGame.EnterSotsb(content, StandInArt(), 16, 3, 3, 0, Player(), 1, party: party);
        Assert.NotEqual(EclStopReason.Fault, g.EntryRun.Reason);
        Assert.NotNull(g.Loop.Map);
        Assert.Equal(6, g.Memory.Party!.Members.Count);
        Assert.Equal(16, g.Vm.CurrentScript);
        Assert.Equal(content.ScriptDisk(16), g.Memory.Disk);
        Assert.Throws<ArgumentException>(() => PorGame.EnterSotsb(content, StandInArt(), 250, 0, 0, 0, Player(), 1));
    }

    [SotsbHostFact]
    public void A_save_written_on_disk_2_keeps_disk_2_and_loads_its_script_again()
    {
        var content = new SotsbContent(Dir);
        var g = PorGame.FromSotsbSave(content, StandInArt(), SaveA, Player(), 1);
        var w = g.SaveSotsb('B');
        var b = new SotsbSaveGame(w.Savgam);
        Assert.Equal((2, 2, 17), ((int)b.Disk, b.DiskCell, b.ScriptId)); // the raw $7F12, not the ECL writer's disk rule
        Assert.Equal(2, g.Memory.Disk);
        var vm = Vm(content);
        b.LoadGame(vm, w.Read);
        Assert.Equal((17, 2), (vm.CurrentScript, vm.CurrentDisk));
        Assert.Equal(6, vm.Memory.Party!.Members.Count);
    }

    [SotsbHostFact]
    public void Pictures_and_animation_come_from_start_up_or_the_load()
    {
        // DS:67EB / 67ED: 1 at start-up (tpov_00a1:0513), kept by the new game: a new game's save holds $4BFF = 3.
        var content = new SotsbContent(Dir);
        var g = PorGame.SotsbNewGame(content, StandInArt(), new EclParty(), Player(), 1);
        g.RunSotsbBegin();
        Assert.Equal(3, new SotsbSaveGame(g.SaveSotsb('C').Savgam).Cell(0x4BFF));
        // a load puts $4BFF back into both (tpov_00f8:2b6e–:2b89); the next save writes them again
        var l = PorGame.FromSotsbSave(content, StandInArt(), SaveA, Player(), 1);
        l.Memory.CotabAnimationOn = 0;
        var w = l.SaveSotsb('B');
        Assert.Equal(2, new SotsbSaveGame(w.Savgam).Cell(0x4BFF));
        var vm = Vm(content);
        new SotsbSaveGame(w.Savgam).LoadGame(vm, w.Read);
        Assert.Equal((1, 0), (vm.Memory.CotabPicturesOn, vm.Memory.CotabAnimationOn));
    }

    [SotsbHostFact]
    public void The_camp_save_counts_saves_in_4C3C_and_wraps_after_29()
    {
        // tpov_00e1:30df key S: $4C3C + 1, past 29 back to 0 (after the protection question, left out), then the writer
        var content = new SotsbContent(Dir);
        var g = PorGame.FromSotsbSave(content, StandInArt(), SaveA, Player(), 1);
        SotsbSaveGame.Store(g.Memory, 0x4C3C, 28);
        Assert.Equal(29, new SotsbSaveGame(g.CampSaveSotsb('B').Savgam).Cell(0x4C3C));
        Assert.Equal(0, new SotsbSaveGame(g.CampSaveSotsb('B').Savgam).Cell(0x4C3C));
        Assert.Equal(0, new SotsbSaveGame(g.SaveSotsb('B').Savgam).Cell(0x4C3C)); // the writer alone does not count
    }

    [SotsbHostFact]
    public void The_host_loads_the_importers_engine_save()
    {
        var content = new SotsbContent(Dir);
        var g = PorGame.FromSotsbSave(content, StandInArt(), Path.Combine(ShippedModule(), "saves", "a.json"), Player(), 1);
        Assert.Equal(6, g.Memory.Party!.Members.Count);
        Assert.Equal((17, 2), (g.Vm.CurrentScript, g.Vm.CurrentDisk));
        Assert.Equal(EclStopReason.AwaitingInput, g.EntryRun.Reason);
    }
}
