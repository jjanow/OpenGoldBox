using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's module import, core part (docs/multi-game.md, survey-sotsb.md section 9): the folder class, the scripts, maps and
/// areas under <c>ecl-sotsb-1.3</c>, the 439-byte records (<see cref="PorRecordFields.SotsbCreature"/>), the item table
/// and the DOS art, checked block for block against the player's files (<c>GOLDBOX_SOTSB_DIR</c>; skipped without).
/// </summary>
public sealed class SotsbImporterTests
{
    private static readonly Lazy<(string Dir, PorImportReport Report)> Module =
        new(() => TestImportCache.Import("sotsb-module", SotsbData.Dir!, importer: (g, o) => SotsbImporter.Import(g, o)));

    [SotsbFact]
    public void The_folder_class_reads_three_disks_and_always_MON1()
    {
        var dir = new SotsbGameDirectory(SotsbData.Dir!);
        IGameContent content = dir;
        Assert.Same(GameProfiles.Sotsb, content.Game);
        Assert.Same(EclProfiles.Sotsb13, content.VmProfile);
        Assert.Equal([1, 2, 3], dir.EclFiles().Select(f => f.Disk));
        Assert.Equal(2, dir.ScriptDisk(17)); // a new game's script 17 (sotsb-party.md section 4)
        Assert.Equal(3, dir.ScriptDisk(80));
        // Monsters are always MON1 (OVR 0x25BDA): the same record from any disk.
        Assert.Equal(439, dir.Monster(1, 1)!.Record.Length);
        Assert.Equal(dir.Monster(1, 1)!.Record, dir.Monster(3, 1)!.Record);
        Assert.True(dir.NoWrapOffMap(80));
        Assert.True(dir.NoWrapOffMap(0));
        Assert.False(dir.NoWrapOffMap(10));
        Assert.Null(dir.Program());
    }

    [SotsbFact]
    public void SotSB_imports_and_rebuilds_every_block()
    {
        var (dir, report) = Module.Value;
        Assert.Equal((22, 17, 22, 70), (report.Scripts, report.Maps, report.Areas, report.Monsters));
        Assert.DoesNotContain(report.Notes, n => n.Contains("raw only"));
        Assert.Equal(128, report.ItemTypes);
        var manifest = ModuleManifest.Load(dir);
        Assert.Equal(("sotsb", "sotsb", "ecl-sotsb-1.3", "1.3"), (manifest.Id, manifest.Game, manifest.Vm, manifest.Source!.Release));
        Assert.Equal("sotsb-1.3", manifest.Rules);
        // The program's texts and rules tables (SotsbProgramImport; docs/re/sotsb-program-tables.md).
        Assert.True(report.Texts > 400, $"texts {report.Texts}");
        Assert.True(report.RulesTables >= 4, $"rules tables {report.RulesTables}");
        Assert.DoesNotContain(report.Notes, n => n.Contains("does not rebuild") || n.Contains("not found in the program"));
        Assert.True(File.Exists(Path.Combine(dir, TextDocument.RelativePath)));
        Assert.True(report.Sound);
        var module = GameModule.OpenContent(dir);
        // The 3D view's tables (docs/re/sotsb-view3d.md): rules/view.json equals the folder's.
        Assert.DoesNotContain(report.Notes, n => n.Contains("no rules/view.json"));
        var view = Assert.IsType<GoldBox.Data.Por.PorViewTables>(module.ViewTables());
        var folderView = new SotsbGameDirectory(SotsbData.Dir!).ViewTables()!;
        Assert.Equal(folderView.Layout.Column, view.Layout.Column);
        Assert.Equal(folderView.SkyColours, view.SkyColours);
        Assert.Equal(folderView.ExploreCommands, view.ExploreCommands);
        // The view art from the module: the font (8X8D5 201), the common and area-map tiles, a three-block wall set.
        var art = GoldBox.Data.Por.PorViewArt.Load(module);
        art.LoadWallSet(1, 1, 21);
        Assert.Empty(art.Diagnostics);
        Assert.Equal([21, 21, 21], art.Walls.SetIds);
        // The title music (docs/re/sound.md section 9.5): SOUND.DAX's song and driver data.
        Assert.DoesNotContain(report.Notes, n => n.Contains("music.json"));
        Assert.Equal(2684, module.Music()!.Song.Length);
        var rt = PorRoundTrip.Check(new SotsbGameDirectory(SotsbData.Dir!), module);
        Assert.Empty(rt.Mismatches);
        Assert.Equal(1, report.EngineSaves);
        Assert.Equal(70, rt.Checked["MONCHA (engine)"]);
        Assert.Equal(22, rt.Checked["ECL (engine)"]);
        Assert.Equal(17, rt.Checked["GEO (engine)"]);
        // A disk-2 or disk-3 script's monster request reaches MON1's record through the module (bank 0).
        Assert.Equal(module.Monster(1, 1)!.Record, module.Monster(3, 1)!.Record);
    }

    [SotsbFact]
    public void Every_shipped_439_byte_record_round_trips_through_the_fields()
    {
        var codec = PorRecordFields.SotsbCreature;
        var dir = new SotsbGameDirectory(SotsbData.Dir!);
        var records = new List<(string What, byte[] Raw)>();
        foreach (var e in dir.Dax("MON1CHA.DAX")!.Entries)
            records.Add(($"MON1CHA {e.Id}", dir.Dax("MON1CHA.DAX")!.Decode(e)));
        for (int i = 1; i <= 6; i++)
            records.Add(($"CHRDATA{i}.SAV", File.ReadAllBytes(dir.Find($"CHRDATA{i}.SAV")!)));
        Assert.Equal(76, records.Count);
        foreach (var (what, raw) in records)
        {
            Assert.True(raw.Length == 439, $"{what}: {raw.Length} bytes");
            var fields = codec.Decode(raw);
            var back = codec.Encode(fields, raw);
            Assert.True(back.AsSpan().SequenceEqual(raw), what);
            // The fields alone over a blank record give the decoded bytes back (no field is lost to the raw copy).
            Assert.Equal(fields.ToJsonString(), codec.Decode(codec.Encode(fields, new byte[439])).ToJsonString());
        }
        // The pregenerated party through the layout: HP max = HP (rested), the icon slots 0..5, Morgaine's mage slots.
        var morgaine = File.ReadAllBytes(dir.Find("CHRDATA6.SAV")!);
        var c = new EclCharacter(morgaine, 439);
        Assert.Equal(c[CreatureField.Hp], c[CreatureField.HpMax]);
        Assert.Equal(5, c[CreatureField.IconOrder]);
        Assert.Equal([4, 3, 3, 2, 1], Enumerable.Range(0, 5).Select(i => (int)c[CreatureField.MageSlots + i]));
        Assert.Equal(50, c[CreatureField.AcBase]); // stored 60 − AC: AC 10
    }

    [SotsbFact]
    public void Areas_carry_the_no_wrap_set_and_the_maps()
    {
        var (dir, _) = Module.Value;
        AreaDocument A(int id) => ModuleJson.Read<AreaDocument>(Path.Combine(dir, ResourceKey.Area(id).RelativePath(".json")));
        Assert.True(A(80).NoWrapOffMap); // survey-sotsb.md section 9 item 5: {0, 80}
        Assert.False(A(16).NoWrapOffMap);
        Assert.Contains("3d", A(16).Views);
        // Every one of the 17 maps is loaded by some script; 17, 49 and 50 load none (no view derived: an importer summary, rule (b); play runs the scripts).
        var ids = new SotsbGameDirectory(SotsbData.Dir!).EclFiles().SelectMany(f => f.File.Entries.Select(e => (int)e.Id)).ToList();
        var areas = ids.Select(A).ToList();
        Assert.Equal([16, 32, 33, 34, 48, 49, 50, 64, 65, 66, 68, 80, 81, 82, 96, 97, 98],
            areas.SelectMany(a => a.Maps).Distinct().Order());
        Assert.Equal([17, 49, 50], areas.Where(a => a.Views.Count == 0).Select(a => a.Id).Order());
        // Area names (Curse's rule, s87 / s119; sotsb-program-tables.md "Area names"): every script named, 19 at most.
        Assert.Equal("NEW VERDIGRIS", A(17).Name); // a new game's row (the area loop starts 17)
        Assert.Equal("WELL OF KNOWLEDGE", A(33).Name);
        Assert.Equal("DREADLORD'S SANCTUM", A(99).Name);
        Assert.All(areas, a => Assert.InRange(a.Name?.Length ?? 0, 1, 19));
        Assert.Equal(ids.Order(), SotsbAreaNames.Scripts.Keys.Order());
    }

    [SotsbFact]
    public void The_item_table_carries_sotsbs_usability_bits()
    {
        var (dir, _) = Module.Value;
        var doc = ModuleJson.Read<ItemTypesDocument>(Path.Combine(dir, ItemTypesDocument.RelativePath));
        Assert.NotNull(doc.ClassBits);
        // DS:4C92: cleric 2, druid 0x10, fighter 8, paladin 0x40, ranger 0x40, magic-user 1, thief 4 (the shipped
        // party's 0x130 bytes agree: paladin and ranger 64, fighter 8, fighter/thief 12, cleric 2, magic-user 1).
        Assert.Equal([2, 0x10, 8, 0x40, 0x40, 1, 4], doc.ClassBits!.Classes.Select(x => x.Bit));
        Assert.Equal("Magic-User", doc.ClassBits.Classes[5].Name);
        Assert.Equal([0x20, 0x80], doc.ClassBits.Unowned);
    }

    /// <summary>An imported module has no data segment: its rules files and item types give the record recalculations
    /// (<see cref="GoldBox.Data.Sotsb.SotsbRecalcRules"/>), which keep the shipped save's records as the folder's do.</summary>
    [SotsbFact]
    public void The_module_gives_the_recalculations()
    {
        var (dir, _) = Module.Value;
        var cells = ModuleJson.Read<RecalcCellsDocument>(Path.Combine(dir, RecalcCellsDocument.RelativePath));
        Assert.Equal((0x44AD, 0x5A2E), (cells.ReachStart, cells.ReachEnd));
        Assert.NotEmpty(cells.Runs);
        var recalc = GoldBox.Data.Sotsb.SotsbProgram.RecalcFor(GameModule.OpenContent(dir));
        Assert.NotNull(recalc);
        SotsbRecalcTests.KeepsTheShippedRecords(recalc);
        // The oracle's 900 cases (private fixture) on the segment the written files give.
        if (SotsbRecalcTests.File_ is null)
            return;
        var module = GameModule.OpenContent(dir);
        var bits = GoldBox.Data.Sotsb.SotsbRecalcRules.ClassBits(module.ItemTypesDocument()?.ClassBits)!;
        var segment = GoldBox.Data.Sotsb.SotsbRecalcRules.Segment(module.RulesTables()!, bits, cells)!;
        Assert.True(SotsbRecalcTests.MatchOracle(segment) >= 900);
    }

    /// <summary>The start menu's routines (Create, Train, Modify, H, the Curse import) read the data segment: the module
    /// rebuilds it from its rules files and <c>rules/startMenu.json</c>, equal to the program's on every table they read;
    /// Create's oracle cases (private fixture) match on it.</summary>
    [SotsbFact]
    public void The_module_gives_the_start_menus_segment()
    {
        var (dir, _) = Module.Value;
        var start = ModuleJson.Read<StartMenuCellsDocument>(Path.Combine(dir, StartMenuCellsDocument.RelativePath));
        Assert.Equal(StartMenuCellsDocument.Tables.Select(t => t.DsOffset), start.Runs.Select(r => r.DsOffset));
        var segment = GoldBox.Data.Sotsb.SotsbProgram.StartMenuSegment(GameModule.OpenContent(dir));
        Assert.NotNull(segment);
        var ds = GoldBox.Data.Sotsb.SotsbProgram.StartMenuSegment(new SotsbGameDirectory(SotsbData.Dir!))!;
        var cells = Enumerable.Range(GoldBox.Core.Game.SotsbRecalc.ReachStart,
                GoldBox.Core.Game.SotsbRecalc.ReachEnd - GoldBox.Core.Game.SotsbRecalc.ReachStart)
            .Concat(StartMenuCellsDocument.Tables.SelectMany(t => Enumerable.Range(t.DsOffset, t.Size)));
        // past the end of the program's initialised segment the cells read 0
        var differ = cells.Where(i => segment[i] != (i < ds.Length ? ds[i] : 0)).Select(i => $"DS:{i:X4}").ToList();
        Assert.True(differ.Count == 0, "differ at " + string.Join(", ", differ.Take(12)));
        if (SotsbCharacterCreationTests.File_ is not null)
            SotsbCharacterCreationTests.MatchOracle(segment);
    }

    /// <summary>The monster loader tpov_00f8:22e6 (LOADMON, ADDNPC): a 439-byte record with its pointers zeroed, the
    /// effects in 9-byte nodes, the items in 0x43-byte nodes (the 0x3F file bytes, the rest zero); the folder and the
    /// module give the same, from MON1 whatever the disk.</summary>
    [SotsbFact]
    public void The_npc_loader_gives_SotSBs_record_from_the_folder_and_the_module()
    {
        var (dir, _) = Module.Value;
        var module = GameModule.OpenContent(dir);
        var folder = new SotsbGameDirectory(SotsbData.Dir!);
        int withItems = 0;
        for (int id = 1; id <= 70; id++)
        {
            var a = SotsbNpcLoader.Load(folder.Monster(SotsbNpcLoader.Disk, id));
            var b = SotsbNpcLoader.Load(module.Monster(SotsbNpcLoader.Disk, id));
            if (a is null)
            {
                Assert.Null(b);
                continue;
            }
            Assert.NotNull(b);
            Assert.Equal(EclCharacter.SotsbRecordSize, a.Record.Length);
            Assert.Equal(a.Record, b.Record);
            Assert.Equal(a.Items, b.Items);
            Assert.Equal(a.Effects, b.Effects);
            Assert.All(a.Items, i => Assert.Equal(0x43, i.Length));
            Assert.All(a.Effects, e => Assert.Equal(9, e.Length));
            Assert.Equal(0, a.Record[0x161] | a.Record[0x162] | a.Record[0xFB] | a.Record[0x19D] | a.Record[0x1A1]);
            if (a.Items.Count > 0)
                withItems++;
        }
        Assert.True(withItems > 0);
    }

    [SotsbFact]
    public void The_modules_scripts_decode_clean_under_the_sotsb_profile()
    {
        // goldbox-tools ecl-check --vm ecl-sotsb-1.3, run on the module's blocks (what the engine loads) instead of the folder.
        var (dir, _) = Module.Value;
        var module = GameModule.OpenContent(dir);
        var folder = new SotsbGameDirectory(SotsbData.Dir!);
        int blocks = 0, insns = 0;
        foreach (var (disk, file) in folder.EclFiles())
            foreach (var e in file.Entries)
            {
                var block = module.LoadBlock(disk, e.Id);
                Assert.NotNull(block);
                var an = new EclAnalysis(block, EclProfiles.Sotsb13);
                Assert.Empty(an.HardErrors);
                Assert.Empty(an.Overlaps);
                Assert.Empty(an.Unhandled);
                Assert.Empty(an.Hazards);
                blocks++;
                insns += an.Instructions.Count;
            }
        Assert.Equal(22, blocks);
        Assert.Equal(15_322, insns); // survey-sotsb.md section 9
    }
}
