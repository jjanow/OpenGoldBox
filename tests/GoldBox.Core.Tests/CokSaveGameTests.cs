using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's save (docs/re/cok-save.md; writer <c>tpov_009e:22de</c>, loader <c>tpov_009e:1b34</c>): the 5,469-byte
/// <c>SAVGAMx.DAT</c> (SotSB's layout) and its member files round-trip through the engine save byte for byte, and the
/// importer step writes the shipped party as <c>saves/a.json</c> (<c>GOLDBOX_COK_DIR</c>; skipped without).
/// </summary>
public sealed class CokSaveGameTests
{
    private static string Dir => CokData.Dir!;
    private static string SaveA => Path.Combine(Dir, "SAVGAMA.DAT");

    private static byte[]? ReadDir(string name) =>
        Directory.EnumerateFiles(Dir).FirstOrDefault(f => string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase))
            is { } p ? File.ReadAllBytes(p) : null;

    private static SaveModuleRef Module => new() { Id = "cok-test" };

    private static EngineSaveDocument ShippedDoc() =>
        CokEngineSave.FromFolders(File.ReadAllBytes(SaveA), "SAVGAMA.DAT", Module, Dir);

    [CokFact]
    public void The_shipped_save_has_the_layout()
    {
        var sg = CokSaveGame.Open(SaveA);
        Assert.Equal(1, sg.Disk);
        Assert.Equal(1, sg.DiskCell);
        Assert.Equal(0, sg.ScriptId); // a new game
        Assert.Equal(6, sg.PartySize);
        Assert.Equal(["CHRDATA1", "CHRDATA2", "CHRDATA3", "CHRDATA4", "CHRDATA5", "CHRDATA6"], sg.PartyFileStems);
        Assert.Equal([(0, 1), (-1, -1), (-1, -1)], sg.WallSets.Select(w => ((int)w.Id, (int)w.Slot)));
        Assert.Equal(1, sg.Cell(0x4BE6));
        Assert.Equal(4, sg.Cell(0x4BFC));
        Assert.Equal([7, 13, 0, 0, 0], sg.Position.ToArray());
        var load = sg.Load();
        Assert.False(load.BigPicture121);
        Assert.False(load.ReadsMap); // the first wall-set id is 0
    }

    [CokFact]
    public void The_shipped_save_round_trips_through_the_engine_save()
    {
        var doc = ShippedDoc();
        Assert.Equal(EclProfiles.Cok12Name, doc.Vm);
        Assert.Equal(["4B00", "7A00", "7C00"], doc.Memory.Select(r => r.Name));
        Assert.Null(doc.Script.MatchesModule);
        Assert.Null(doc.Sotsb);
        Assert.Equal("A", doc.Cok!.Slot);
        Assert.Equal(6, doc.Party!.Count);
        Assert.All(doc.Party, m => Assert.NotNull(m.Fields));
        var tmp = Path.Combine(new TempFolder().Path, "a.json");
        ModuleJson.Write(tmp, doc);
        var back = ModuleJson.Read<EngineSaveDocument>(tmp);
        var files = CokEngineSave.ToOriginalFiles(back);
        Assert.Equal(1 + 6 + 6 + 5, files.Count); // SAVGAMA, six .SAV, six .STF, five .SFX (CHRDATA1 has none)
        foreach (var (name, bytes) in files)
            Assert.True(ReadDir(name) is { } orig && orig.SequenceEqual(bytes), name);
    }

    [CokFact]
    public void The_importer_step_writes_saves_a_json()
    {
        var root = Path.Combine(new TempFolder().Path, "cok");
        Directory.CreateDirectory(root);
        new ModuleManifest { FormatVersion = "0.1", Id = "cok", Vm = EclProfiles.Cok12Name }.Save(root);
        Assert.Equal(1, CokEngineSave.WriteShipped(Dir, root));
        var doc = ModuleJson.Read<EngineSaveDocument>(Path.Combine(root, "saves", "a.json"));
        Assert.Equal("cok", doc.Module.Id);
        Assert.True(File.ReadAllBytes(SaveA).SequenceEqual(CokEngineSave.ToSavgam(doc)));
    }

    [CokFact]
    public void The_module_import_writes_the_shipped_party()
    {
        var (dir, report) = TestImportCache.Import("cok-module", Dir, importer: (g, o) => CokImporter.Import(g, o));
        Assert.Equal(1, report.EngineSaves);
        Assert.Contains("SAVGAMA.DAT", report.Inputs.Select(i => i.File));
        var doc = ModuleJson.Read<EngineSaveDocument>(Path.Combine(dir, "saves", "a.json"));
        Assert.Equal(GoldBox.Data.Games.GameProfiles.Cok.Id, doc.Module.Id);
        Assert.Equal(6, doc.Party!.Count);
        Assert.True(File.ReadAllBytes(SaveA).SequenceEqual(CokEngineSave.ToSavgam(doc)));
    }

    [CokFact]
    public void Renaming_to_slot_C_names_the_files_after_it()
    {
        var files = CokEngineSave.ToOriginalFiles(ShippedDoc(), 'C');
        Assert.Equal("SAVGAMC.DAT", files[0].Name);
        Assert.Contains(files, f => f.Name == "CHRDATC1.SAV");
        Assert.Equal("CHRDATC1", new CokSaveGame(files[0].Bytes).PartyFileStems[0]);
    }

    [Fact]
    public void LoadRecord_zeroes_the_list_pointers()
    {
        var rec = Enumerable.Repeat((byte)0xAA, CokSaveGame.RecordFileSize).ToArray();
        var r = CokSaveGame.LoadRecord(rec);
        foreach (int o in CokSaveGame.ListPointers)
            Assert.All(r[o..(o + 4)], b => Assert.Equal(0, b));
        Assert.Equal(0xAA, r[0]);
        Assert.Equal(0xAA, rec[0x143]);
        Assert.Throws<FormatException>(() => CokSaveGame.LoadRecord(new byte[408]));
    }

    [Fact]
    public void Items_and_effects_split_and_lose_their_next_pointers()
    {
        var items = CokSaveGame.ReadItems(Enumerable.Repeat((byte)0x11, 2 * 63 + 5).ToArray());
        Assert.Equal(2, items.Count);
        Assert.All(items, i => { Assert.Equal(63, i.Length); Assert.All(i[0x2A..0x2E], b => Assert.Equal(0, b)); Assert.Equal(0x11, i[0x2E]); });
        var effects = CokSaveGame.ReadEffects(Enumerable.Repeat((byte)0x22, 18).ToArray());
        Assert.Equal(2, effects.Count);
        Assert.All(effects, e => { Assert.All(e[5..9], b => Assert.Equal(0, b)); Assert.Equal(0x22, e[4]); });
    }

    /// <summary>
    /// The writer <c>tpov_009e:22de</c> (<see cref="CokSaveGame.Build"/>) on the shipped save's state writes the shipped
    /// SAVGAMA.DAT back byte for byte up to the name slots (whose stack leftovers it writes as 0), the same stems, and
    /// each member's <c>.sav</c> (and <c>.sfx</c>) as shipped.
    /// </summary>
    [CokFact]
    public void The_writer_rebuilds_the_shipped_save()
    {
        var shipped = File.ReadAllBytes(SaveA);
        var sg = new CokSaveGame(shipped);
        var m = new EclMemory(profile: EclProfiles.Cok12);
        CokProfileTests.ApplyShippedSave(m, Dir);
        m.GameSpeed = (byte)sg.Cell(0x4BFC);
        int view = sg.Cell(0x4BFF);
        var files = CokSaveGame.Build(m, m.Party!, 'a', (byte)(view >> 1), (byte)(view & 1), sg.WallSets);
        Assert.Equal("SAVGAMA.DAT", files.SaveName);
        Assert.Equal(CokSaveGame.Size, files.Savgam.Length);
        Assert.Equal(shipped[..CokSaveGame.OffNames], files.Savgam[..CokSaveGame.OffNames]);
        Assert.Equal(sg.PartyFileStems, new CokSaveGame(files.Savgam).PartyFileStems);
        foreach (var (name, bytes) in files.Files.Where(f => !f.Name.EndsWith(CokSaveGame.ItemExtension)))
            Assert.Equal(ReadDir(name), bytes);
        Assert.Contains(files.Files, f => f.Name == "CHRDATA1.SAV");
    }

    /// <summary>
    /// The camp menu's Save <c>tpov_009a:2c31</c> (<see cref="GoldBox.Data.Por.PorGame.CampSaveCok"/>): the count $4C3C
    /// goes up by one and back to 0 once past 9 (SotSB's limit is 29), and the file holds it and the camp's game mode 2
    /// (<see cref="GoldBox.Data.Por.PorGame.SaveCok"/> sets it for the writer).
    /// </summary>
    [CokFact]
    public void The_camp_save_counts_to_9_and_writes_mode_2()
    {
        var m = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty() };
        GoldBox.Data.Module.Sotsb.SotsbSaveGame.Store(m, 0x4C3C, 8);
        Assert.Equal(9, GoldBox.Data.Por.PorGame.CokCampSaveCount(m));
        m.GameMode = 2;
        var nine = new CokSaveGame(CokSaveGame.Build(m, m.Party!, 'b', 1, 1, [(0, 1), (-1, -1), (-1, -1)]).Savgam);
        Assert.Equal((9, 2), (nine.Cell(0x4C3C), (int)nine.Mode));
        Assert.Equal(0, GoldBox.Data.Por.PorGame.CokCampSaveCount(m));
        Assert.Equal(1, GoldBox.Data.Por.PorGame.CokCampSaveCount(m));
    }
}
