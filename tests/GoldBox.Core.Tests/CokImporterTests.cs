using GoldBox.Core.Doors;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's module import, records part (step 4 G4; docs/re/cok-records.md): the folder class, detection (v1.2 by START.EXE;
/// the folder's TILES.DAX and SOUND.DAX do not make it a mix), the scripts, maps and areas under <c>ecl-cok-1.2</c>, the
/// 409-byte monsters and the item table, rebuilt block for block (<c>GOLDBOX_COK_DIR</c>; skipped without).
/// </summary>
public sealed class CokImporterTests
{
    private static readonly Lazy<(string Dir, PorImportReport Report)> Module =
        new(() => TestImportCache.Import("cok-module", CokData.Dir!, importer: (g, o) => CokImporter.Import(g, o)));

    [CokFact]
    public void The_cok_folder_is_cok_v12()
    {
        var d = GameDetector.Detect(CokData.Dir!);
        Assert.Same(GameProfiles.Cok, d.Game);
        Assert.Equal("1.2", d.Release);
        Assert.True(d.Game!.Importable); // playable since s227
        Assert.Same(EclProfiles.Cok12, d.Game.VmProfile);
        Assert.Contains("1.1", GameProfiles.Cok.KnownReleases.Values);
        var e = Assert.Throws<WrongGameFolderException>(() => PorImporter.Import(CokData.Dir!, Path.Combine(Path.GetTempPath(), "goldbox-tests", "cok-refused-" + Guid.NewGuid().ToString("N"))));
        Assert.Contains("Champions of Krynn", e.Message);
    }

    [CokFact]
    public void A_missing_script_file_is_a_warning()
    {
        Assert.Empty(Module.Value.Report.Warnings);
        var root = Path.Combine(Path.GetTempPath(), "goldbox-tests", "cok-missing-" + Guid.NewGuid().ToString("N"));
        var game = Directory.CreateDirectory(Path.Combine(root, "game")).FullName;
        try
        {
            foreach (var f in Directory.EnumerateFiles(CokData.Dir!).Where(f => !Path.GetFileName(f).Equals("ECL2.DAX", StringComparison.OrdinalIgnoreCase)))
                File.CreateSymbolicLink(Path.Combine(game, Path.GetFileName(f)), f);
            var warning = Assert.Single(CokImporter.Import(game, Path.Combine(root, "module")).Warnings);
            Assert.StartsWith("ECL2.DAX is missing", warning);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [CokFact]
    public void The_folder_class_reads_three_disks_and_banks_the_monsters()
    {
        var dir = new CokGameDirectory(CokData.Dir!);
        IGameContent content = dir;
        Assert.Same(GameProfiles.Cok, content.Game);
        Assert.Equal([1, 2, 3], dir.EclFiles().Select(f => f.Disk));
        Assert.Null(dir.Program());
        Assert.True(dir.NoWrapOffMap(0)); // blocks 0 and 0x50 read 0 off the map (tpov_010b:07a5)
        Assert.False(dir.NoWrapOffMap(10));
        Assert.Contains("monster", EclProfiles.Cok12.BankedKinds); // MON ids repeat across disks (cok-ecl.md section 5)
        Assert.Equal(["map", "script"], EclProfiles.Cok12.DiskCheckedKinds.Order());
    }

    [CokFact]
    public void CoK_imports_and_rebuilds_every_block()
    {
        var (dir, report) = Module.Value;
        Assert.Equal((22, 15, 22, 88), (report.Scripts, report.Maps, report.Areas, report.Monsters));
        Assert.Equal((35, 44, 32), (report.ItemLists, report.EffectLists, report.TreasureLists));
        Assert.Equal(128, report.ItemTypes);
        Assert.True(report.Pictures > 0); // the art (CokArtTests)
        var types = ModuleJson.Read<ItemTypesDocument>(Path.Combine(dir, ItemTypesDocument.RelativePath));
        Assert.Equal([2, 0x20, 8, 0x40, 0x80, 1, 4, 0x10], types.ClassBits!.Classes.Select(c => c.Bit)); // DS:38EA
        Assert.DoesNotContain(report.Notes, n => n.Contains("raw only"));
        var manifest = ModuleManifest.Load(dir);
        Assert.Equal(("cok", "cok", "ecl-cok-1.2", "1.2"), (manifest.Id, manifest.Game, manifest.Vm, manifest.Source!.Release));
        var module = GameModule.OpenContent(dir);
        var rt = PorRoundTrip.Check(new CokGameDirectory(CokData.Dir!), module, art: false);
        Assert.Empty(rt.Mismatches);
        Assert.Equal(88, rt.Checked["MONCHA (engine)"]);
        Assert.Equal(22, rt.Checked["ECL (engine)"]);
        Assert.Equal(15, rt.Checked["GEO (engine)"]);
        Assert.Equal(1, rt.Checked["ITEMS"]);
    }

    [CokFact]
    public void The_view_tables_come_from_start_exe_and_the_overlay()
    {
        var (dir, _) = Module.Value;
        var view = GameModule.OpenContent(dir).ViewTables()!;
        Assert.Equal([0, 2, 6, 10, 22, 38, 54, 110, 132, 154], view.Layout.Start); // DS:0DF4, PoR's layout value for value
        // the sky list DS:0DC4 (GAME.OVR 0x3C8D4 / 0x3C8E6 mov al,[di+0DC4])
        Assert.Equal([0, 15, 4, 11, 13, 2, 9, 14, 0, 15, 4, 11, 13, 2, 9, 14], view.SkyColours);
        // the 3D area's command line, GAME.OVR 0x19C70
        Assert.Equal(["Move", "Area", "Cast", "View", "Encamp", "Search", "Look"], view.ExploreCommands);
    }

    [CokFact]
    public void The_shipped_save_loads_six_members_through_cok_loader()
    {
        var (dir, _) = Module.Value;
        var content = GameModule.OpenContent(dir);
        var player = new PorPlayer(new ScriptedEclHost { StopWhenInputMissing = true },
            new ScriptedEncounterUi { StopWhenInputMissing = true }, new RecordingCombatRunner(), new NoUi());
        var g = PorGame.LoadCokSave(content, PorViewArt.Load(content), Path.Combine(CokData.Dir!, "SAVGAMA.DAT"), player, 1);
        var party = g.Memory.Party!;
        Assert.Equal(6, party.Members.Count);
        Assert.Equal(0, party.CurrentIndex);
        Assert.Equal([0, 1, 2, 3, 4, 5], party.Members.Select(m => (int)m[0x137])); // the join's icon slots +0x137
        Assert.All(party.Members, m => Assert.True(m.Hp > 0 && m.Hp <= m.HpMax));
        Assert.All(party.Members, m => Assert.False(string.IsNullOrWhiteSpace(m.Name)));
    }

    /// <summary>docs/re/wide-hp.md section 6: a CoK engine save's <c>hitPoints</c> (HP above 255; the files rebuilt from it
    /// hold 255) go back on the loaded member; the others keep their record bytes.</summary>
    [CokFact]
    public void An_engine_save_load_restores_hp_above_255()
    {
        var (dir, _) = Module.Value;
        var content = GameModule.OpenContent(dir);
        var doc = PorEngineSave.Read(Path.Combine(dir, "saves", "a.json"));
        var first = doc.Party![0];
        var wide = doc with { Party = [first with { HitPoints = new() { Current = 300, Max = 320, Rolled = 310 } }, .. doc.Party.Skip(1)] };
        string tmp = Path.Combine(Path.GetTempPath(), "goldbox-tests", "cok-widehp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        try
        {
            string path = Path.Combine(tmp, "save.json");
            PorEngineSave.Write(path, wide);
            var player = new PorPlayer(new ScriptedEclHost { StopWhenInputMissing = true },
                new ScriptedEncounterUi { StopWhenInputMissing = true }, new RecordingCombatRunner(), new NoUi());
            var g = PorGame.LoadCokSave(content, PorViewArt.Load(content), path, player, 1);
            var members = g.Memory.Party!.Members;
            Assert.Equal(EclCharacter.NameOf(first.Raw), members[0].Name);
            Assert.Equal((300, 320, 310), (members[0].Hp, members[0].HpMax, members[0].HpRolled));
            Assert.All(members.Skip(1), m => Assert.False(m.HasWideHp));
        }
        finally
        {
            Directory.Delete(tmp, recursive: true);
        }
    }

    private sealed class NoUi : IAreaUi
    {
        public DoorAction? ChooseDoorAction(DoorBarrier barrier, IReadOnlyList<DoorAction> choices) => null;
        public void Bump() { }
        public void Hold(TimeSpan time) { }
        public void Message(AreaMessage message) { }
        public bool Camp() => false;
    }
}
