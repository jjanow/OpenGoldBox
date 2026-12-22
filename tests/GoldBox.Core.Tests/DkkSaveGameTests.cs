using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;

namespace GoldBox.Core.Tests;

/// <summary>Death Knights' saves both ways (docs/re/dkk-save.md): <c>SAVGAMx.PTY</c>, the member files and the vault.</summary>
public sealed class DkkSaveGameTests
{
    private static readonly SaveModuleRef Module = new() { Id = "dkk", Version = "1" };

    private static byte[]? ReadDir(string name) => DkkData.Open().Find(name) is { } p ? File.ReadAllBytes(p) : null;

    private static EngineSaveDocument Shipped() =>
        DkkEngineSave.FromFolders(ReadDir("SAVGAMA.PTY")!, "savgama.pty", Module, DkkData.Dir!);

    private static EngineSaveDocument Json(EngineSaveDocument save) => System.Text.Json.JsonSerializer.Deserialize<EngineSaveDocument>(
        System.Text.Json.JsonSerializer.Serialize(save, ModuleJson.Options), ModuleSchemas.Strict)!;

    private static EclVm Vm() => new(new EclMemory(profile: EclProfiles.Dkk110), new ScriptedEclHost());

    private static EclCharacter Character(string name, bool caster = false)
    {
        var r = new byte[DkkRecord.Size];
        DkkRecord.SetCaster(r, caster);
        return new EclCharacter(r, DkkRecord.Size) { Name = name };
    }

    [DkkFact]
    public void The_shipped_save_has_the_layout()
    {
        var sg = new DkkSaveGame(ReadDir("SAVGAMA.PTY")!);
        Assert.Equal((1, 0, 0), (sg.Disk, sg.ScriptId, (int)sg.Mode));
        Assert.Equal(4, sg.PreviousMode);
        Assert.Equal([7, 13, 0, 0, 0], sg.Position.ToArray());
        Assert.Equal([(0, 1), (-1, -1), (-1, -1), (-1, -1)], sg.WallSets.Select(w => ((int)w.Id, (int)w.Slot)));
        Assert.Equal(["CHRDATA1", "CHRDATA2", "CHRDATA3", "CHRDATA4", "CHRDATA5", "CHRDATA6"], sg.PartyFileStems);
    }

    [DkkFact]
    public void The_shipped_save_round_trips_through_json()
    {
        var save = Json(Shipped());
        Assert.True(DkkEngineSave.IsDkk(save));
        Assert.Equal("A", save.Dkk!.Slot);
        Assert.Equal(["SIR DRYDEN", "LILLITH", "TANAR", "FLAVIUS", "NEACAIL", "CELESTE"], save.Party!.Select(m => (string)m.Fields!["name"]!));
        Assert.All(save.Party!, m => Assert.Equal(500, (int)m.Fields!["money"]!["steel"]!));
        Assert.Equal((0u, 0u, 0u, 0), (save.Dkk.Vault!.Steel, save.Dkk.Vault.Gems, save.Dkk.Vault.Jewelry, save.Dkk.Vault.Items.Count));
        var files = DkkEngineSave.ToOriginalFiles(save);
        Assert.Equal(1 + 6 + 6 + 6 + 5 + 1, files.Count); // .PTY, .GAM, .WIZ, .JNK, .EFF (none for member 1), vault
        foreach (var (name, bytes) in files)
            Assert.Equal(ReadDir(name), bytes);
    }

    [DkkFact]
    public void Renaming_to_slot_C_names_every_file_after_it()
    {
        var files = DkkEngineSave.ToOriginalFiles(Shipped(), 'C');
        Assert.Contains(files, f => f.Name == "SAVGAMC.PTY");
        Assert.Contains(files, f => f.Name == "CHRDATC6.WIZ");
        Assert.Contains(files, f => f.Name == "VAULTC.DAT");
        Assert.DoesNotContain(files, f => f.Name.Contains("DATA", StringComparison.Ordinal));
        Assert.Equal("CHRDATC1", new DkkSaveGame(files[0].Bytes).PartyFileStems[0]);
    }

    /// <summary>The loader, then the writer (<c>tpov_005a:1ef0</c>, <c>:2808</c>): the file comes back as shipped up to the name slots.</summary>
    [DkkFact]
    public void The_loader_and_the_writer_rebuild_the_shipped_save()
    {
        var shipped = ReadDir("SAVGAMA.PTY")!;
        var sg = new DkkSaveGame(shipped);
        var vm = Vm();
        var party = new EclParty();
        bool missing = false;
        sg.ApplyTo(vm.Memory);
        foreach (var stem in sg.PartyFileStems)
            DkkSaveGame.Join(vm, party, DkkSaveGame.LoadChar(vm, ReadDir(stem + ".GAM")!, ReadDir(stem + ".WIZ"), ReadDir(stem + ".JNK"),
                ReadDir(stem + ".EFF"), null, ref missing), ref missing);
        Assert.True(missing); // no recalculation attached here
        Assert.Equal(6, GoldBox.Data.Module.Sotsb.SotsbSaveGame.Stored(vm.Memory, DkkSaveGame.PartySizeCell));
        Assert.Equal((4, 0), ((int)vm.Memory.PreviousGameMode, (int)vm.Memory.GameMode));
        Assert.Equal([0, 1, 2, 3, 4, 5], party.Members.Select(m => (int)m[DkkSaveGame.IconSlot]));
        int view = sg.Cell(0x4BFF);
        var files = DkkSaveGame.Build(vm.Memory, party, 'a', (byte)(view >> 1), (byte)(view & 1), sg.WallSets);
        Assert.Equal("SAVGAMA.PTY", files.SaveName);
        Assert.Equal(shipped[..DkkSaveGame.OffNames], files.Pty[..DkkSaveGame.OffNames]);
        Assert.Equal(sg.PartyFileStems, new DkkSaveGame(files.Pty).PartyFileStems);
        foreach (var stem in sg.PartyFileStems)
        {
            var gam = ReadDir(stem + ".GAM")!;
            foreach (int o in DkkSaveGame.ListPointers) // the program's heap addresses
                gam.AsSpan(o, 4).Clear();
            Assert.Equal(gam, files.Read(stem + ".GAM"));
            Assert.Equal(ReadDir(stem + ".WIZ"), files.Read(stem + ".WIZ"));
            Assert.Equal(ReadDir(stem + ".JNK")!.Length, files.Read(stem + ".JNK")!.Length);
            Assert.Equal(ReadDir(stem + ".EFF")?.Length, files.Read(stem + ".EFF")?.Length);
        }
    }

    private static string? Saves()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (Path.Combine(d.FullName, "tests", "fixtures-private", "dkk", "dosbox-v1.10") is var p && Directory.Exists(p))
                return p;
        return null;
    }

    public sealed class ProgramSaveTheoryAttribute : TheoryAttribute
    {
        public ProgramSaveTheoryAttribute()
        {
            if (Saves() is null)
                Skip = "needs the private fixtures tests/fixtures-private/dkk/dosbox-v1.10";
        }
    }

    /// <summary>Every save the program wrote (tests/fixtures-private/dkk/dosbox-v1.10): each of its files comes back byte for byte
    /// through our engine save, and through the loader <c>tpov_005a:1ef0</c> and the writer <c>:2808</c> all but heap addresses.</summary>
    [ProgramSaveTheory]
    [InlineData("save_gate", 'A')]
    [InlineData("save_outpost", 'B')]
    [InlineData("save_vault", 'C')]
    [InlineData("save_overland", 'D')]
    [InlineData("import/dkk", 'B')]
    [InlineData("import/dkk-roster", 'C')]
    public void The_programs_own_saves_come_back_byte_for_byte(string folder, char slot)
    {
        var dir = Path.Combine(Saves()!, folder);
        var pty = File.ReadAllBytes(Path.Combine(dir, $"SAVGAM{slot}.PTY"));
        var save = Json(DkkEngineSave.FromFolders(pty, $"SAVGAM{slot}.PTY", Module, dir));
        var files = DkkEngineSave.ToOriginalFiles(save);
        Assert.Equal(Directory.GetFiles(dir).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal), files.Select(f => f.Name).Order(StringComparer.Ordinal));
        var fails = new List<string>();
        void Compare(string how, string name, byte[] want, byte[] got)
        {
            if (want.Length != got.Length)
                fails.Add($"{how} {name}: {got.Length} bytes, want {want.Length}");
            for (int i = 0, shown = 0; i < Math.Min(want.Length, got.Length) && shown < 6; i++)
                if (want[i] != got[i])
                {
                    fails.Add($"{how} {name} +{i:X}: {got[i]:X2} want {want[i]:X2}");
                    shown++;
                }
        }
        foreach (var (name, bytes) in files)
            Compare("json", name, File.ReadAllBytes(Path.Combine(dir, name)), bytes);

        byte[]? Read(string name) => Path.Combine(dir, name) is var p && File.Exists(p) ? File.ReadAllBytes(p) : null;
        var sg = new DkkSaveGame(pty);
        var vm = Vm();
        var party = new EclParty();
        bool missing = false;
        sg.ApplyTo(vm.Memory);
        foreach (var stem in sg.PartyFileStems)
            DkkSaveGame.Join(vm, party, DkkSaveGame.LoadChar(vm, Read(stem + ".GAM")!, Read(stem + ".WIZ"), Read(stem + ".JNK"), Read(stem + ".EFF"),
                null, ref missing), ref missing);
        int view = sg.Cell(0x4BFF);
        vm.Memory.GameMode = pty[DkkSaveGame.OffMode]; // the loader starts at 0; the camp and the menu set theirs before they save
        var built = DkkSaveGame.Build(vm.Memory, party, slot, (byte)(view >> 1), (byte)(view & 1), sg.WallSets);
        Compare("writer", "pty", pty[..DkkSaveGame.OffNames], built.Pty[..DkkSaveGame.OffNames]);
        static byte[] Blank(byte[] b, int size, int at, int count)
        {
            b = (byte[])b.Clone();
            for (int o = 0; o + size <= b.Length; o += size)
                b.AsSpan(o + at, count).Clear();
            return b;
        }
        for (int i = 0; i < sg.PartyFileStems.Count; i++)
        {
            string from = sg.PartyFileStems[i], to = new DkkSaveGame(built.Pty).PartyFileStems[i];
            byte[] Lists(byte[] gam)
            {
                foreach (int o in DkkSaveGame.ListPointers)
                    gam.AsSpan(o, 4).Clear();
                return gam;
            }
            Compare("writer", from + ".GAM", Lists(Read(from + ".GAM")!), Lists([.. built.Read(to + ".GAM")!]));
            Compare("writer", from + ".WIZ", Read(from + ".WIZ") ?? [], built.Read(to + ".WIZ") ?? []);
            // an item's name cache and next pointer; an effect's next pointer
            Compare("writer", from + ".JNK", Blank(Read(from + ".JNK") ?? [], 0x3F, 0, 0x2E), Blank(built.Read(to + ".JNK") ?? [], 0x3F, 0, 0x2E));
            Compare("writer", from + ".EFF", Blank(Read(from + ".EFF") ?? [], 9, 5, 4), Blank(built.Read(to + ".EFF") ?? [], 9, 5, 4));
        }
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(40)));
    }

    [Fact]
    public void A_member_without_a_caster_part_or_lists_writes_only_the_record()
    {
        Assert.Equal(["X1.GAM"], DkkSaveGame.MemberFiles("X1", Character("A").Record, [], []).Select(f => f.Name));
        Assert.Equal(["X1.GAM", "X1.WIZ"], DkkSaveGame.MemberFiles("X1", Character("A", caster: true).Record, [], []).Select(f => f.Name));
    }

    [Fact]
    public void The_writer_stores_the_low_byte_of_each_cell_and_the_options()
    {
        var m = new EclMemory(profile: EclProfiles.Dkk110) { GameSpeed = 7, Disk = 3, GameMode = 2, PreviousGameMode = 4 };
        m.Cells4900[5] = 0xAB;
        var party = new EclParty();
        party.Members.Add(Character("A"));
        var sg = new DkkSaveGame(DkkSaveGame.Build(m, party, 'b', 2, 1, [(5, 1), (-1, -1), (-1, -1), (9, 4)]).Pty);
        Assert.Equal((0xAB, 7, 5, 3), ((int)sg.Cell(0x4B05), (int)sg.Cell(0x4BFC), (int)sg.Cell(0x4BFF), sg.DiskCell));
        Assert.Equal((4, 2, 1), ((int)sg.PreviousMode, (int)sg.Mode, (int)sg.PartySize));
        Assert.Equal((9, 4), ((int)sg.WallSets[3].Id, (int)sg.WallSets[3].Slot));
        Assert.Equal(["CHRDATB1"], sg.PartyFileStems);
    }

    [Theory]
    [InlineData(0, 3, false, false, true)]  // outdoors: BIGPIC 112
    [InlineData(1, 3, true, true, false)]
    [InlineData(1, 0, false, false, false)] // slot 0's id 0: nothing is read
    public void The_loader_reads_only_the_first_wall_set(int view, short id, bool map, bool wall, bool big)
    {
        var m = new EclMemory(profile: EclProfiles.Dkk110);
        GoldBox.Data.Module.Sotsb.SotsbSaveGame.Store(m, 0x4BE6, (ushort)view);
        var load = new DkkSaveGame(DkkSaveGame.Build(m, new EclParty(), 'a', 0, 0, [(id, 1), (7, 2), (8, 3), (9, 4)]).Pty).Load();
        Assert.Equal((map, wall, big), (load.ReadsMap, load.WallSetLoad is not null, load.BigPicture112));
    }

    /// <summary>HP above 255 lives beside the record (docs/re/wide-hp.md): the engine save gives it back, the export names the cut.</summary>
    [Fact]
    public void Wide_hit_points_survive_the_engine_save()
    {
        var c = Character("BIG");
        c.HpMax = 400;
        c.HpRolled = 300;
        c.Hp = 350;
        var party = new EclParty();
        party.Members.Add(c);
        var built = DkkSaveGame.Build(new EclMemory(profile: EclProfiles.Dkk110), party, 'a', 0, 0, [(-1, -1), (-1, -1), (-1, -1), (-1, -1)]);
        var save = SavedHitPoints.Attach(DkkEngineSave.FromOriginal(built.Pty, built.Read, Module, 'a'), party.Members);
        save = Json(save);
        Assert.Equal((400, 300, 350), (save.Party![0].HitPoints!.Max, save.Party[0].HitPoints!.Rolled, save.Party[0].HitPoints!.Current));
        var vm = Vm();
        bool missing = false;
        var back = DkkSaveGame.LoadChar(vm, built.Read("CHRDATA1.GAM")!, null, null, null, null, ref missing);
        SavedHitPoints.Restore(save, [back]);
        Assert.Equal((400, 300, 350), (back.HpMax, back.HpRolled, back.Hp));
        Assert.Equal(3, SavedHitPoints.Cuts(save).Count);
    }

    [Fact]
    public void The_vault_holds_steel_gems_jewelry_and_items()
    {
        var item = Enumerable.Range(0, 63).Select(i => (byte)i).ToArray();
        var file = PodVault.Write([70000, 5, 6], [item, item]);
        Assert.Equal(12 + 126, file.Length);
        var (money, items, fromBank) = DkkVault.Load(file, bank: 9);
        Assert.Equal([70000u, 5, 6], money);
        Assert.Equal(2, items.Count);
        Assert.False(fromBank); // a vault file: the bank is not read
    }

    [Theory]
    [InlineData(0, 0u, false)]
    [InlineData(12, 1200u, true)]
    [InlineData(65535, 6553500u, true)]
    public void A_slot_without_a_vault_starts_with_the_bank_of_champions(int bank, uint steel, bool flag)
    {
        var (money, items, fromBank) = DkkVault.Load(null, (ushort)bank);
        Assert.Equal([steel, 0, 0], money);
        Assert.Empty(items);
        Assert.Equal(flag, fromBank);
    }

    /// <summary>What the shipped save lacks: a filled vault with an unfinished item at its end, a member without a caster part
    /// beside one with it, and a slot known only from the names.</summary>
    [Fact]
    public void A_save_with_a_filled_vault_and_a_member_without_spells_round_trips()
    {
        var party = new EclParty();
        party.Members.Add(Character("FIGHTER"));
        party.Members.Add(Character("MAGE", caster: true));
        var built = DkkSaveGame.Build(new EclMemory(profile: EclProfiles.Dkk110), party, 'b', 0, 0, [(-1, -1), (-1, -1), (-1, -1), (-1, -1)]);
        var item = Enumerable.Range(0, 63).Select(i => (byte)i).ToArray();
        var vault = PodVault.Write([70000, 5, 6], [item, item], [1, 2, 3]);
        var save = Json(DkkEngineSave.FromOriginal(built.Pty, n => n == "VAULTB.DAT" ? vault : built.Read(n), Module));
        Assert.Equal("B", save.Dkk!.Slot);
        Assert.Equal((70000u, 2, 3), (save.Dkk.Vault!.Steel, save.Dkk.Vault.Items.Count, save.Dkk.Vault.ItemsTrailing!.Length));
        var files = DkkEngineSave.ToOriginalFiles(save);
        Assert.Equal(["SAVGAMB.PTY", "CHRDATB1.GAM", "CHRDATB2.GAM", "CHRDATB2.WIZ", "VAULTB.DAT"], files.Select(f => f.Name));
        Assert.Equal(built.Pty, files[0].Bytes);
        Assert.Equal(vault, files[^1].Bytes);
        foreach (var (name, bytes) in files.Skip(1).SkipLast(1))
            Assert.Equal(built.Read(name), bytes);
    }

    [Fact]
    public void A_slot_letter_outside_A_to_J_is_not_taken_from_the_names()
    {
        var party = new EclParty();
        party.Members.Add(Character("A"));
        var built = DkkSaveGame.Build(new EclMemory(profile: EclProfiles.Dkk110), party, 'z', 0, 0, [(-1, -1), (-1, -1), (-1, -1), (-1, -1)]);
        Assert.Null(DkkEngineSave.FromOriginal(built.Pty, built.Read, Module).Dkk!.Slot);
    }

    [Fact]
    public void A_damaged_save_is_left_out_with_a_warning()
    {
        var game = TestTemp.Create("test-");
        var module = TestTemp.Create("test-");
        try
        {
            new ModuleManifest { FormatVersion = ModuleManifest.CurrentFormatVersion, Id = "dkk", Version = "1", Title = "T", Kind = "game", Game = "dkk", Vm = EclProfiles.Dkk110Name }.Save(module);
            foreach (char slot in "AB")
            {
                var party = new EclParty();
                party.Members.Add(Character("MAGE", caster: true));
                var b = DkkSaveGame.Build(new EclMemory(profile: EclProfiles.Dkk110), party, slot, 0, 0, [(-1, -1), (-1, -1), (-1, -1), (-1, -1)]);
                File.WriteAllBytes(Path.Combine(game, b.SaveName), b.Pty);
                File.WriteAllBytes(Path.Combine(game, $"CHRDAT{slot}1.GAM"), b.Read($"CHRDAT{slot}1.GAM")!);
                File.WriteAllBytes(Path.Combine(game, $"CHRDAT{slot}1.WIZ"), b.Read($"CHRDAT{slot}1.WIZ")![..(slot == 'A' ? 100 : DkkRecord.CasterSize)]);
            }
            var warnings = new List<string>();
            Assert.Equal(1, DkkEngineSave.WriteShipped(game, module, warnings));
            Assert.Contains("SAVGAMA.PTY", Assert.Single(warnings));
            Assert.True(File.Exists(Path.Combine(module, "saves", "b.json")));
        }
        finally
        {
            Directory.Delete(game, true);
            Directory.Delete(module, true);
        }
    }

    [Fact]
    public void Only_slots_A_to_J_are_death_knights_saves()
    {
        Assert.Equal('A', DkkSaveGame.SlotOfFile("savgama.pty"));
        Assert.Equal('J', DkkSaveGame.SlotOfFile("SAVGAMJ.PTY"));
        Assert.Null(DkkSaveGame.SlotOfFile("SAVGAMZ.PTY")); // PoD's automatic slot
        Assert.Null(DkkSaveGame.SlotOfFile("SAVGAMA.DAT"));
        Assert.Throws<FormatException>(() => new DkkSaveGame(new byte[PodSaveGame.Size]));
    }
}
