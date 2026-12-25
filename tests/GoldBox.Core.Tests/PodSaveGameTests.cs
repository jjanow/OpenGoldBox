using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's save (docs/re/pod-save.md; writer <c>tpov_006e:2989</c>, loader <c>tpov_006e:203e</c>): the 1,364-byte
/// <c>SAVGAMx.PTY</c>, the member files and the slot's vault round-trip through the engine save byte for byte; the
/// writer's port builds the same files; empty side files are left out; the vault's layout.
/// </summary>
public sealed class PodSaveGameTests
{
    private static string Dir => PodData.Dir!;

    private static byte[]? ReadDir(string name) =>
        Directory.EnumerateFiles(Dir).FirstOrDefault(f => string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase))
            is { } p ? File.ReadAllBytes(p) : null;

    private static SaveModuleRef Module => new() { Id = "pod-test" };

    /// <summary>Every shipped save file (the .PTY, CHRDATAn.*, VAULTA.DAT), upper-case name → bytes.</summary>
    private static Dictionary<string, byte[]> ShippedFiles() =>
        Directory.EnumerateFiles(Dir)
            .Select(f => Path.GetFileName(f).ToUpperInvariant())
            .Where(f => f == "SAVGAMA.PTY" || f.StartsWith("CHRDATA", StringComparison.Ordinal) || f == "VAULTA.DAT")
            .ToDictionary(f => f, f => ReadDir(f)!);

    [PodFact]
    public void The_shipped_save_has_the_layout()
    {
        var sg = new PodSaveGame(ReadDir("SAVGAMA.PTY")!);
        Assert.Equal(0, sg.ScriptId); // a new game: the area loop starts script 16
        Assert.Equal(6, sg.MemberCount);
        Assert.Equal(["CHRDATA1", "CHRDATA2", "CHRDATA3", "CHRDATA4", "CHRDATA5", "CHRDATA6"], sg.PartyFileStems);
        Assert.Equal([7, 13, 0, 0, 0], sg.Position.ToArray());
        Assert.Equal((4, 0, 0, 0), (sg.PreviousMode, sg.Mode, (int)sg.WallSetBlock, (int)sg.WallSetArgument));
        var members = sg.ReadMembers(ReadDir);
        Assert.Equal(6, members.Count);
        Assert.All(members, m => Assert.Equal(PodSaveGame.RecordSize, m.Record.Length));
        // Each member's item count 0x1A6 equals the .THG file's 63-byte items (pod-records.md section 1).
        Assert.All(members, m => Assert.Equal(m.Record[0x1A6], (m.Items?.Length ?? 0) / PodSaveGame.ItemSize));
        Assert.Equal([false, true, true, false, false, true], members.Select(m => m.Effects is not null));
        var (money, items, trailing) = PodVault.Read(ReadDir("VAULTA.DAT")!);
        Assert.Equal([0u, 0u, 0u], money);
        Assert.Empty(items);
        Assert.Null(trailing);
    }

    [PodFact]
    public void The_shipped_save_round_trips_through_the_engine_save()
    {
        var doc = PodEngineSave.FromFolders(ReadDir("SAVGAMA.PTY")!, "SAVGAMA.PTY", Module, Dir);
        Assert.Equal(EclProfiles.Pod110Name, doc.Vm);
        Assert.Equal(["globals"], doc.Memory.Select(r => r.Name));
        Assert.Equal((1, 8, 1024), (doc.Memory[0].Start, doc.Memory[0].CellBits, doc.Memory[0].Cells.Length));
        Assert.Null(doc.Script.MatchesModule);
        Assert.Equal("A", doc.Pod!.Slot);
        Assert.NotNull(doc.Pod.Vault);
        Assert.Equal(6, doc.Party!.Count);
        Assert.All(doc.Party, m => Assert.NotNull(m.Fields)); // through PorRecordFields.PodCreature
        Assert.Equal((string)doc.Party[0].Fields!["name"]!, PorName(doc.Party[0].Raw));
        // Through JSON (strictly) and back to the original files, byte for byte, every file.
        var tmp = Path.Combine(new TempFolder().Path, "a.json");
        ModuleJson.Write(tmp, doc);
        var back = System.Text.Json.JsonSerializer.Deserialize<EngineSaveDocument>(File.ReadAllText(tmp), ModuleSchemas.Strict)!;
        var rebuilt = PodEngineSave.ToOriginalFiles(back).ToDictionary(f => f.Name, f => f.Bytes);
        var shipped = ShippedFiles();
        Assert.Equal(shipped.Keys.Order(), rebuilt.Keys.Order());
        foreach (var (name, bytes) in shipped)
            Assert.True(bytes.AsSpan().SequenceEqual(rebuilt[name]), name);
    }

    private static string PorName(byte[] r) => System.Text.Encoding.ASCII.GetString(r, 1, r[0]);

    [PodFact]
    public void The_writer_port_rebuilds_the_shipped_files_from_the_state()
    {
        var sg = new PodSaveGame(ReadDir("SAVGAMA.PTY")!);
        var party = sg.ReadMembers(ReadDir).Select(m =>
        {
            var c = new EclCharacter([.. m.Record], PodSaveGame.RecordSize, CreatureLayout.Pod);
            c.Items.AddRange((m.Items ?? []).Chunk(PodSaveGame.ItemSize));
            c.Effects.AddRange((m.Effects ?? []).Chunk(PodSaveGame.EffectSize));
            return c;
        }).ToList();
        var files = PodSaveGame.Build(sg.Globals, sg.Position, sg.PreviousMode, sg.Mode, sg.WallSetBlock, sg.WallSetArgument,
            party, 'a', trim: true);
        Assert.Equal("SAVGAMA.PTY", files.SaveName);
        // The name slots hold stack leftovers in the shipped file; the port writes zeros there. Everything else is equal.
        Assert.True(files.Pty.AsSpan(0, PodSaveGame.OffNames).SequenceEqual(sg.Bytes.AsSpan(0, PodSaveGame.OffNames)));
        Assert.Equal(sg.PartyFileStems, new PodSaveGame(files.Pty).PartyFileStems);
        foreach (var (name, bytes) in files.Files)
            Assert.True(bytes.AsSpan().SequenceEqual(ReadDir(name)), name);
        Assert.Equal(["CHRDATA1.EFX", "CHRDATA4.EFX", "CHRDATA5.EFX"], files.ErasedFiles);
        var load = sg.Load('A');
        Assert.Equal((0, true, false, 'A'), (load.ScriptId, load.KeepsInitCells, load.ErasesSaveFile, load.VaultSlot));
    }

    [PodFact]
    public void The_import_writes_the_shipped_save_and_reads_it_strictly()
    {
        var (outDir, report) = TestImportCache.Import("pod-module", Dir, importer: (g, o) => PodImporter.Import(g, o));
        Assert.Equal(1, report.EngineSaves);
        Assert.Equal(17, report.Saves); // SAVGAMA.PTY, 15 CHRDATA files, VAULTA.DAT
        var json = Path.Combine(outDir, "saves", "a.json");
        var doc = System.Text.Json.JsonSerializer.Deserialize<EngineSaveDocument>(File.ReadAllText(json), ModuleSchemas.Strict)!;
        Assert.Equal("pod", doc.Module.Id);
        Assert.NotNull(doc.Module.ContentHash);
        var check = Data.Module.Por.PorRoundTrip.Check(new Data.Games.PodGameDirectory(Dir), GameModule.OpenContent(outDir), art: false);
        Assert.Empty(check.Mismatches);
        Assert.Equal(17, check.Checked.GetValueOrDefault("ENGINE SAVE"));
    }

    private static EclCharacter Synthetic(int k, int items, int effects)
    {
        var r = new byte[PodSaveGame.RecordSize];
        r[0] = 5;
        "Hero1"u8.CopyTo(r.AsSpan(1));
        r[5] = (byte)('0' + k);
        r[0x1A6] = (byte)items;
        var c = new EclCharacter(r, PodSaveGame.RecordSize, CreatureLayout.Pod);
        for (int i = 0; i < items; i++)
            c.Items.Add([.. Enumerable.Repeat((byte)(k * 16 + i), PodSaveGame.ItemSize)]);
        for (int i = 0; i < effects; i++)
            c.Effects.Add([.. Enumerable.Repeat((byte)(0x80 + k), PodSaveGame.EffectSize)]);
        return c;
    }

    /// <summary>Scrolls out of a bundle can take a member past the 16 items he may pick up (POD-B6): the save keeps them all.</summary>
    [Fact]
    public void A_member_with_more_than_16_items_round_trips()
    {
        var stf = new byte[0x43 * (16 + 1 + 10)];
        for (int i = 0; i < 27; i++)
            (stf[0x43 * i], stf[0x43 * i + 0x2E], stf[0x43 * i + 0x39]) = ((byte)(i + 1), i == 16 ? (byte)0x49 : (byte)0x27, i == 16 ? (byte)10 : (byte)0);
        var got = GoldBox.Core.Game.PodSotsbImport.Import(new byte[GoldBox.Core.Game.PodSotsbImport.SotsbSize], stf, null);
        Assert.Equal(26, got.Items.Count);
        var c = Synthetic(1, 0, 0);
        c.Items.AddRange(got.Items);
        c.Record[0x1A6] = 26;
        var globals = new byte[PodSaveGame.GlobalsSize];
        globals[0x1F] = 1;
        var files = PodSaveGame.Build(globals, [3, 4, 2, 1, 0], 3, 4, 2, 0, [c], 'c', trim: true);
        var doc = PodEngineSave.FromOriginal(files.Pty, files.Read, Module, 'C');
        var thg = PodEngineSave.ToOriginalFiles(doc).Single(f => f.Name == "CHRDATC1.THG").Bytes;
        Assert.Equal(got.Items.SelectMany(i => i), thg);
    }

    [Fact]
    public void Eight_members_round_trip_and_empty_side_files_are_left_out()
    {
        var globals = new byte[PodSaveGame.GlobalsSize];
        globals[0x15] = 23; // the script id
        globals[0x1F] = 9;  // more than 8: the count stops at 8
        globals[0x21] = 1;  // 3D
        var party = Enumerable.Range(1, 9).Select(k => Synthetic(k, k % 3, k % 2)).ToList();
        var files = PodSaveGame.Build(globals, [3, 4, 2, 1, 0], 3, 4, 2, 0, party, 'c', trim: true);
        var sg = new PodSaveGame(files.Pty);
        Assert.Equal(8, sg.MemberCount);
        Assert.Equal(Enumerable.Range(1, 8).Select(k => $"CHRDATC{k}"), sg.PartyFileStems);
        Assert.Equal((23, 3, 4, (short)2), (sg.ScriptId, (int)sg.PreviousMode, (int)sg.Mode, sg.WallSetBlock));
        // Member k has k % 3 items and k % 2 effects: no .THG when 0, no .EFX when 0.
        for (int k = 1; k <= 8; k++)
        {
            Assert.Equal(k % 3 != 0, files.Files.Any(f => f.Name == $"CHRDATC{k}.THG"));
            Assert.Equal(k % 2 != 0, files.Files.Any(f => f.Name == $"CHRDATC{k}.EFX"));
        }
        Assert.DoesNotContain(files.Files, f => f.Name.StartsWith("CHRDATC9", StringComparison.Ordinal));
        Assert.Contains("CHRDATC2.EFX", files.ErasedFiles);
        Assert.True(sg.Load('C').ReloadsWallSet);

        // Engine save ↔ DOS save, both ways, with a vault.
        var vault = PodVault.Write([100, 2, 3], [Synthetic(1, 1, 0).Items[0]]);
        byte[]? Read(string name) => name == PodVault.FileName('C') ? vault : files.Read(name);
        var doc = PodEngineSave.FromOriginal(files.Pty, Read, Module, 'C');
        Assert.Equal(8, doc.Party!.Count);
        Assert.Null(doc.Party[1].Effects);   // member 2: no .EFX
        Assert.Null(doc.Party[2].Items);     // member 3: no .THG
        Assert.Equal((100u, 2u, 3u, 1), (doc.Pod!.Vault!.Platinum, doc.Pod.Vault.Gems, doc.Pod.Vault.Jewelry, doc.Pod.Vault.Items.Count));
        var rebuilt = PodEngineSave.ToOriginalFiles(doc);
        var expected = files.Files.Prepend((files.SaveName, files.Pty)).Append((PodVault.FileName('C'), vault)).ToList();
        Assert.Equal(expected.Select(f => f.Item1).Order(), rebuilt.Select(f => f.Name).Order());
        foreach (var (name, bytes) in rebuilt)
            Assert.True(bytes.AsSpan().SequenceEqual(expected.Single(f => f.Item1 == name).Item2), name);
        // Renamed into slot D: the stems follow, the rest is equal.
        var asD = PodEngineSave.ToOriginalFiles(doc, 'd');
        Assert.Contains(asD, f => f.Name == "SAVGAMD.PTY");
        Assert.Contains(asD, f => f.Name == "VAULTD.DAT");
        Assert.Equal(Enumerable.Range(1, 8).Select(k => $"CHRDATD{k}"), new PodSaveGame(asD[0].Bytes).PartyFileStems);
    }

    [Fact]
    public void The_vault_is_three_dwords_and_63_byte_items()
    {
        var item = Enumerable.Range(0, PodSaveGame.ItemSize).Select(i => (byte)i).ToArray();
        var file = PodVault.Write([0x01020304, 5, 0xFFFFFFFF], [item, item]);
        Assert.Equal(12 + 2 * 63, file.Length);
        Assert.Equal([4, 3, 2, 1, 5, 0, 0, 0, 0xFF, 0xFF, 0xFF, 0xFF], file[..12]);
        var (money, items, trailing) = PodVault.Read([.. file, 7, 7]);
        Assert.Equal([0x01020304u, 5u, 0xFFFFFFFFu], money);
        Assert.Equal(2, items.Count);
        Assert.Equal([7, 7], trailing);
        Assert.Throws<FormatException>(() => PodVault.Read(new byte[11]));
        // The writer's vault step (tpov_006e:2eba-3089) and the reader's file (tpov_006e:30b1).
        Assert.Equal(PodVaultStep.RenameTemp, PodVault.SaveStep('A', changed: true, currentSlot: 'A'));
        Assert.Equal(PodVaultStep.None, PodVault.SaveStep('a', changed: false, currentSlot: 'A'));
        Assert.Equal(PodVaultStep.CopyCurrentSlot, PodVault.SaveStep('B', changed: false, currentSlot: 'A'));
        Assert.Equal((PodVault.TempFileName, false), PodVault.LoadName(true, 'A'));
        Assert.Equal(("VAULTZ.DAT", true), PodVault.LoadName(false, 'Z'));
        Assert.Equal('Z', PodSaveGame.SlotOfFile("savgamz.pty"));
        Assert.Null(PodSaveGame.SlotOfFile("SAVGAMK.PTY"));
        Assert.Null(PodSaveGame.SlotOfFile("SAVGAMA.DAT"));
    }
}
