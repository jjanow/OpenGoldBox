using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Module.Gtsf;

namespace GoldBox.Core.Tests;

/// <summary>Gateway's save files (docs/re/gtsf-save.md): Curse's layout, the mode byte 3 of the program, and the slot's vault.</summary>
public class GtsfSaveTests
{
    private static readonly string[] Shipped = ["ERSWELL", "FE'THOS", "GULAIL", "KAUNAS", "KLAIPEDA", "VILNIA"];

    private static byte[]? File(string name) => System.IO.File.Exists(Path.Combine(GtsfData.Dir!, name)) ? System.IO.File.ReadAllBytes(Path.Combine(GtsfData.Dir!, name)) : null;

    private static EclParty Party(EclVm vm)
    {
        var party = new EclParty();
        bool missing = false;
        foreach (var stem in Shipped)
            CotabSaveGame.Join(party, CotabSaveGame.LoadChar(vm, File(stem + ".GUY")!, File(stem + ".SWG"), File(stem + ".FX"), ref missing));
        return party;
    }

    private static (EclVm Vm, CotabSaveFiles Files) Saved(byte mode)
    {
        var vm = new EclVm(new EclMemory(profile: EclProfiles.Gtsf12), new ScriptedEclHost());
        var m = vm.Memory;
        m.Party = Party(vm);
        m.Position.X = 5;
        m.Position.Y = 9;
        m.Position.Facing = 4;
        m.Disk = 3;
        m.GameSpeed = 6;
        m.PreviousGameMode = 4;
        m.GameMode = mode;
        m.Write(0x4BC5, 7);
        m.Write(0x4BF2, 12);
        m.Write(0x4CF4, 3);
        return (vm, CotabSaveGame.Build(m, m.Party, 'c', 1, 0, [(4, 0), (5, 1), (-1, -1)]));
    }

    [GtsfFact]
    public void A_save_has_Curses_layout_with_the_programs_mode_bytes()
    {
        var (_, files) = Saved(mode: 2);
        var sg = new CotabSaveGame(files.Savgam);
        Assert.Equal(13149, files.Savgam.Length);
        Assert.Equal((3, 2), (sg.PreviousMode, sg.Mode)); // exploring is the program's mode 3
        Assert.Equal(6, sg.PartySize);
        Assert.Equal(["CHRDATC1", "CHRDATC2", "CHRDATC3", "CHRDATC4", "CHRDATC5", "CHRDATC6"], sg.PartyFileStems);
        Assert.Equal(3, sg.Cell(0x4CF4));
    }

    [GtsfFact]
    public void A_save_loads_again_member_for_member()
    {
        var (from, files) = Saved(mode: 4);
        var vm = new EclVm(new EclMemory(profile: EclProfiles.Gtsf12), new ScriptedEclHost());
        var load = new CotabSaveGame(files.Savgam).ApplyTo(vm, files.Read);
        Assert.Equal((byte)4, vm.Memory.PreviousGameMode);
        Assert.Equal((byte)6, vm.Memory.GameSpeed);
        Assert.False(load.BigPicture121);
        Assert.True(load.ReadsMap); // $4BE6 is not tested by Gateway's loader
        Assert.Equal(2, load.WallSetLoads.Count);
        Assert.Equal(6, vm.Memory.Party!.Members.Count);
        foreach (var (a, b) in from.Memory.Party!.Members.Zip(vm.Memory.Party.Members))
        {
            Assert.Equal(a.Record, b.Record);
            Assert.Equal(a.Items, b.Items);
            Assert.Equal(a.Effects, b.Effects);
        }
    }

    [GtsfFact]
    public void The_engine_save_writes_the_files_again_with_the_slots_vault()
    {
        var (_, files) = Saved(mode: 2);
        var vault = GtsfVault.Write([1, 2, 3, 400_000, 5, 6, 7], File("KAUNAS.SWG")!.Chunk(63));
        files = files with { Files = [.. files.Files, (GtsfVault.FileName('c'), vault)] };
        var doc = CotabEngineSave.FromOriginal(files.Savgam, files.Read, new SaveModuleRef { Id = "gtsf" }, vm: EclProfiles.Gtsf12);
        Assert.Equal(EclProfiles.Gtsf12Name, doc.Vm);
        var plan = EngineSaveExport.Files(doc);
        Assert.Equal(files.Files.Count + 1, plan.Count);
        Assert.Equal(files.Savgam, plan[0].Bytes);
        foreach (var (name, bytes) in files.Files)
            Assert.Equal(bytes, plan.Single(f => f.Name == name).Bytes);
        // Another slot renames the vault too.
        Assert.Contains(EngineSaveExport.Files(doc, 'F'), f => f.Name == "VAULT.F" && f.Bytes.SequenceEqual(vault));
        var (money, items) = GtsfVault.Read(vault);
        Assert.Equal(400_000u, money[3]);
        Assert.Equal(File("KAUNAS.SWG")!.Length / 63, items.Count);
    }

    [Fact]
    public void A_missing_or_short_vault_is_empty()
    {
        foreach (var file in new byte[]?[] { null, [], new byte[27] })
        {
            var (money, items) = GtsfVault.Read(file);
            Assert.All(money, m => Assert.Equal(0u, m));
            Assert.Empty(items);
        }
    }

    [Fact]
    public void Curses_mode_bytes_stay_as_they_are()
    {
        var m = new EclMemory(profile: EclProfiles.Cotab13) { GameMode = 4, PreviousGameMode = 3 };
        var sg = new CotabSaveGame(CotabSaveGame.Build(m, new EclParty(), 'A', 1, 1, [(0, 1), (-1, -1), (-1, -1)]).Savgam);
        Assert.Equal((3, 4), (sg.PreviousMode, sg.Mode));
    }
}
