using System.Buffers.Binary;
using System.Text.Json;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Module.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's 13,149-byte <c>SAVGAMx.DAT</c> ↔ engine save (docs/re/cotab-character-format.md "Save game",
/// <see cref="CotabEngineSave"/>): each field lands where the writer <c>tpov_00a1:3f5e</c> put it, and every save
/// the program wrote (shipped A, the DOSBox-X fixtures) is rebuilt byte for byte.
/// </summary>
public sealed class CotabSaveTests
{
    private static readonly SaveModuleRef Module = new() { Id = "cotab" };

    /// <summary>A save with a distinct value in each part, as the writer lays it out.</summary>
    private static byte[] Synthetic()
    {
        var d = new byte[CotabSaveGame.Size];
        void Word(int off, int v) => BinaryPrimitives.WriteUInt16LittleEndian(d.AsSpan(off), (ushort)v);
        d[0] = 3;                                                        // DS:5C08
        Word(1 + 2 * (0x4BF2 - 0x4B00), 0x2A);                           // $4BF2: script 42
        Word(1 + 2 * (0x4BC5 - 0x4B00), 0x07);                           // $4BC5: map 7
        int[] clock = [0, 7, 3, 14, 21, 5, 2];                           // $4BC6-$4BCC: 14:37, day 21, month 5, year 2
        for (int i = 0; i < 7; i++)
            Word(1 + 2 * (0x4BC6 + i - 0x4B00), clock[i]);
        Word(2049 + 2 * (0x7F12 - 0x7C00), 3);                           // $7F12 (the $7C00 area comes second)
        Word(4097 + 2 * (0x7A10 - 0x7A00), 0xBEEF);                      // $7A10 (the $7A00 area third)
        for (int i = 0; i < 0x1E00; i++)
            d[5121 + i] = (byte)(i * 7 + 1);                             // script area
        new byte[] { 5, 6, 2, 1, 9 }.CopyTo(d, 12801);                   // position
        d[12806] = 4;                                                    // DS:4FD4
        d[12807] = 3;                                                    // DS:4FD3
        short[] walls = [12, 1, 13, 2, -1, -1];
        for (int k = 0; k < 6; k++)
            BinaryPrimitives.WriteInt16LittleEndian(d.AsSpan(12808 + 2 * k), walls[k]);
        d[12820] = 2;
        for (int i = 0; i < 2; i++)
        {
            var stem = $"CHRDATE{i + 1}";
            d[12821 + 41 * i] = (byte)stem.Length;
            System.Text.Encoding.ASCII.GetBytes(stem).CopyTo(d, 12822 + 41 * i);
        }
        d[13148] = 0x5A;                                                 // leftover after the last slot
        return d;
    }

    [Fact]
    public void Each_field_lands_in_its_named_place()
    {
        var bytes = Synthetic();
        var save = CotabEngineSave.FromOriginal(bytes, null, Module, source: new SourceRef { Container = "SAVGAME.DAT" });
        Assert.Equal("ecl-cotab-1.3", save.Vm);
        Assert.Equal(["4B00", "7A00", "7C00", "script"], save.Memory.Select(r => r.Name));
        byte[] R(string n) => save.Memory.Single(r => r.Name == n).Cells;
        Assert.Equal(3, BinaryPrimitives.ReadUInt16LittleEndian(R("7C00").AsSpan(2 * 0x312)));
        Assert.Equal(0xBEEF, BinaryPrimitives.ReadUInt16LittleEndian(R("7A00").AsSpan(2 * 0x10)));
        Assert.Equal((0x800, 0x400, 0x800, 0x1E00), (R("4B00").Length, R("7A00").Length, R("7C00").Length, R("script").Length));
        Assert.Equal(1, R("script")[0]);
        Assert.Equal(42, save.Script.Key.Id);           // $4BF2, not the map id $4BC5
        Assert.Equal(3, save.Script.Disk);
        Assert.Null(save.Script.MatchesModule);
        Assert.Equal((5, 6, 2, 1, 9), (save.Position.X, save.Position.Y, save.Position.Facing, save.Position.WallAhead, save.Position.EventByte));
        var c = save.Cotab!;
        Assert.Equal(("E", 3, 4, 3, 2), (c.Slot, c.Disk, c.PreviousMode, c.Mode, c.PartySize));
        Assert.Equal([(12, 1), (13, 2), (-1, -1)], c.WallSets.Select(w => (w.Id, w.Slot)));
        Assert.Equal((2, 5, 21, 14, 37), (save.Clock!.Year, save.Clock.Month, save.Clock.Day, save.Clock.Hour, save.Clock.Minute)); // PoR's order (tpov_00b6:03fa)
        Assert.Null(save.Party);

        // Through JSON (strict) and back to the same bytes.
        var json = JsonSerializer.Serialize(save, ModuleSchemas.Strict);
        var back = JsonSerializer.Deserialize<EngineSaveDocument>(json, ModuleSchemas.Strict)!;
        Assert.Equal(bytes, CotabEngineSave.ToSavgam(back));
        var files = CotabEngineSave.ToOriginalFiles(back);
        Assert.Equal("SAVGAME.DAT", files.Single().Name);

        // Another letter renames the set: stems CHRDAT<letter>n, zeros after them.
        var renamed = new CotabSaveGame(CotabEngineSave.ToSavgam(back, 'B'));
        Assert.Equal(["CHRDATB1", "CHRDATB2"], renamed.PartyFileStems);
        Assert.Equal(0, renamed.NameSlots[^1]);
        Assert.Throws<FormatException>(() => PorEngineSave.ToSavgam(back)); // no PoR block
    }

    [Fact]
    public void A_wrong_size_is_refused()
    {
        Assert.Throws<FormatException>(() => new CotabSaveGame(new byte[13137]));
    }

    public static TheoryData<string, string> FixtureSaves => new()
    {
        { "swg", "SAVGAMD.DAT" },
        { "items2", "SAVGAMD.DAT" },
        { "por-import/cotab", "SAVGAMC.DAT" },
        { "running", "SAVGAME.DAT" },
    };

    /// <summary>The saves the program wrote in DOSBox-X (tests/fixtures-private/cotab README): files back byte for byte.</summary>
    [Theory]
    [MemberData(nameof(FixtureSaves))]
    public void Fixture_saves_round_trip(string folder, string file)
    {
        if (CotabData.Fixtures is null)
            return;   // private fixtures absent (public tree)
        var dir = Path.Combine(CotabData.Fixtures, folder);
        var save = CotabEngineSave.FromFolders(File.ReadAllBytes(Path.Combine(dir, file)), file, Module, null, dir);
        Assert.Equal(6, save.Party!.Count);
        Assert.All(save.Party, m => Assert.NotNull(m.Fields));
        var expected = Directory.EnumerateFiles(dir)
            .Where(f => Path.GetFileName(f).StartsWith("CHRDAT" + file[6], StringComparison.Ordinal) || Path.GetFileName(f) == file)
            .ToDictionary(f => Path.GetFileName(f), File.ReadAllBytes);
        var rebuilt = CotabEngineSave.ToOriginalFiles(save);
        Assert.Equal(expected.Keys.Order(), rebuilt.Select(f => f.Name).Order());
        foreach (var (name, b) in rebuilt)
            Assert.True(expected[name].AsSpan().SequenceEqual(b), name);
        // Through JSON too.
        var back = JsonSerializer.Deserialize<EngineSaveDocument>(JsonSerializer.Serialize(save, ModuleSchemas.Strict), ModuleSchemas.Strict)!;
        Assert.Equal(expected[file], CotabEngineSave.ToSavgam(back));
    }

    /// <summary>
    /// fixtures-private/cotab/running: Load A, Begin Adventuring, two Returns (script 1 runs), Encamp, Save E. The save
    /// holds script 1 as the module has it, $4BF2 = 1 and the camp mode.
    /// </summary>
    [CotabFact]
    public void A_save_made_while_script_1_runs_holds_that_script()
    {
        var dir = TestImportCache.Import("cotab-module", CotabData.Dir!, importer: (g, o) => CotabImporter.Import(g, o)).Dir;
        var module = GameModule.OpenContent(dir);
        var folder = Path.Combine(CotabData.Fixtures!, "running");
        var bytes = File.ReadAllBytes(Path.Combine(folder, "SAVGAME.DAT"));
        var save = CotabEngineSave.FromFolders(bytes, "SAVGAME.DAT", PorEngineSave.Identity(module.Modules), module.LoadBlock, folder);
        Assert.Equal((1, 2, true), (save.Script.Key.Id, save.Script.Disk, save.Script.MatchesModule));
        Assert.Equal(1, new CotabSaveGame(bytes).MapId);
        Assert.Equal(("E", 0, 2), (save.Cotab!.Slot, save.Cotab.PreviousMode, save.Cotab.Mode)); // DS:4FD3 = 2 in camp
        Assert.Equal([(1, 1), (2, 2), (3, 3)], save.Cotab.WallSets.Select(w => (w.Id, w.Slot)));
        Assert.Equal((7, 13, 2), (save.Position.X, save.Position.Y, save.Position.Facing));
        Assert.Equal(bytes, CotabEngineSave.ToSavgam(save));
    }

    [CotabFact]
    public void The_shipped_save_is_a_fresh_start_and_round_trips_through_the_module()
    {
        var dir = TestImportCache.Import("cotab-module", CotabData.Dir!, importer: (g, o) => CotabImporter.Import(g, o)).Dir;
        var save = PorEngineSave.Read(Path.Combine(dir, "saves", "a.json"));
        Assert.True(CotabEngineSave.IsCotab(save));
        Assert.Equal(0, save.Script.Key.Id);             // $4BF2 = 0: a new game, the loop starts script 1
        Assert.Null(save.Script.MatchesModule);
        Assert.All(save.Memory.Single(r => r.Name == "script").Cells, b => Assert.Equal(0, b));
        Assert.Equal((7, 13, 0), (save.Position.X, save.Position.Y, save.Position.Facing));
        Assert.Equal(("A", 2, 6), (save.Cotab!.Slot, save.Cotab.Disk, save.Cotab.PartySize));
        Assert.Equal((0, 1), (save.Cotab.WallSets[0].Id, save.Cotab.WallSets[0].Slot));
        Assert.Equal(6, save.Party!.Count);
        var game = new GoldBox.Data.Games.CotabGameDirectory(CotabData.Dir!);
        Assert.Equal(File.ReadAllBytes(game.Find("SAVGAMA.DAT")!), CotabEngineSave.ToSavgam(save));
        var rt = PorRoundTrip.Check(game, GameModule.OpenContent(dir));
        Assert.Empty(rt.Mismatches);
        Assert.True(rt.Checked["ENGINE SAVE"] >= 7, $"{rt.Checked["ENGINE SAVE"]} save files"); // SAVGAMA + 6 .SAV (+ .FX)
    }
}
