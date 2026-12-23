using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Sotsb;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>Silver Blades' vault belongs to the save (docs/saves-qol.md): each save has its own, and a save made before that
/// takes the one <c>vault.dat</c> all saves shared.</summary>
public sealed class SotsbVaultSaveTests
{
    private static string Dir => SotsbData.Dir!;

    private sealed class NoUi : GoldBox.Core.Explore.IAreaUi
    {
        public GoldBox.Core.Doors.DoorAction? ChooseDoorAction(GoldBox.Core.Doors.DoorBarrier barrier,
            IReadOnlyList<GoldBox.Core.Doors.DoorAction> choices) => null;
        public void Bump() { }
        public void Hold(TimeSpan time) { }
        public void Message(GoldBox.Core.Explore.AreaMessage message) { }
        public bool Camp() => false;
    }

    private static byte[] Vault(uint gold, int items) =>
        SotsbVault.Write([0, 0, 0, gold, 0, 0, 0], Enumerable.Range(1, items).Select(i =>
        {
            var r = new byte[SotsbSaveGame.ItemFileRecordSize];
            r[0x2E] = (byte)i;
            return r;
        }));

    private static PorGame Load(string path, string? own)
    {
        var content = new SotsbContent(Dir);
        var player = new PorPlayer(new ScriptedEclHost { StopWhenInputMissing = true },
            new ScriptedEncounterUi { StopWhenInputMissing = true },
            new RecordingCombatRunner(), new NoUi(), OwnSaves: own);
        return PorGame.LoadSotsbSave(content, PorViewArt.Load(content), path, player, 1);
    }

    private static void Save(PorGame g, string path)
    {
        var f = g.SaveSotsb('A');
        PorEngineSave.Write(path, SotsbEngineSave.FromOriginal(f.Savgam, f.Read, new SaveModuleRef { Id = "sotsb-test" }));
    }

    [Fact]
    public void The_block_gives_the_file_again()
    {
        byte[] file = [.. Vault(7, 2), 1, 2, 3];
        var doc = SotsbVault.ToDocument(file);
        Assert.Equal((7u, 2, 3), (doc.Money[3], doc.Items.Count, doc.ItemsTrailing!.Length));
        Assert.Equal(file, SotsbVault.FromDocument(doc));
        Assert.Equal(new byte[SotsbVault.PoolSize], SotsbVault.FromDocument(SotsbVault.ToDocument([])));
    }

    [SotsbFact]
    public void An_old_save_takes_the_shared_vault_once_and_each_save_keeps_its_own()
    {
        var tmp = new TempFolder();
        string own = tmp.Path, more = Path.Combine(own, "more"), shared = Path.Combine(own, SotsbVault.FileName);
        Directory.CreateDirectory(more);
        var file = Vault(5, 3);
        File.WriteAllBytes(shared, file);
        // an old save: no vault inside, in a subfolder of the save folder (slots K to Z, backups, autosaves)
        var old = Path.Combine(more, "k.json");
        PorEngineSave.Write(old, SotsbEngineSave.FromFolders(File.ReadAllBytes(Path.Combine(Dir, "SAVGAMA.DAT")), "SAVGAMA.DAT",
            new SaveModuleRef { Id = "sotsb-test" }, Dir));
        Assert.Null(PorEngineSave.Read(old).Sotsb!.Vault);

        var g = Load(old, own);
        Assert.Equal(file, g.SotsbVaultFile);
        string a = Path.Combine(own, "a.json"), b = Path.Combine(own, "b.json");
        Save(g, a);
        g.SotsbVaultFile = Vault(0, 1); // two items and the gold taken out
        Save(g, b);

        Assert.Equal(file, File.ReadAllBytes(shared)); // never changed: other old saves still find it
        Assert.Equal(file, Load(a, own).SotsbVaultFile);
        File.WriteAllBytes(shared, Vault(99, 9));
        Assert.Equal(Vault(0, 1), Load(b, own).SotsbVaultFile); // a save with a vault never reads the file again
        Assert.Equal(Vault(99, 9), Load(old, own).SotsbVaultFile);
        // the export holds it
        Assert.Equal(Vault(0, 1), EngineSaveExport.Files(PorEngineSave.Read(b)).Single(f => f.Name == SotsbVault.FileName).Bytes);
    }

    [SotsbFact]
    public void An_upper_case_file_name_is_found()
    {
        var tmp = new TempFolder();
        string old = Path.Combine(tmp.Path, "k.json");
        PorEngineSave.Write(old, SotsbEngineSave.FromFolders(File.ReadAllBytes(Path.Combine(Dir, "SAVGAMA.DAT")), "SAVGAMA.DAT",
            new SaveModuleRef { Id = "sotsb-test" }, Dir));
        File.WriteAllBytes(Path.Combine(tmp.Path, "VAULT.DAT"), Vault(5, 3));
        Assert.Equal(Vault(5, 3), Load(old, null).SotsbVaultFile);
    }

    [SotsbFact]
    public void An_emptied_vault_stays_empty_and_no_file_is_an_empty_vault()
    {
        var tmp = new TempFolder();
        string a = Path.Combine(tmp.Path, "a.json"), shared = Path.Combine(tmp.Path, SotsbVault.FileName);
        var g = Load(Path.Combine(Dir, "SAVGAMA.DAT"), tmp.Path);
        Assert.Equal(Vault(0, 0), g.SotsbVaultFile);
        Save(g, a);
        File.WriteAllBytes(shared, Vault(5, 3));
        Assert.Equal(Vault(0, 0), Load(a, tmp.Path).SotsbVaultFile);
    }

    [SotsbFact]
    public void A_vault_that_cannot_be_read_stays_closed_and_unsaved()
    {
        if (OperatingSystem.IsWindows())
            return;
        var tmp = new TempFolder();
        string a = Path.Combine(tmp.Path, "a.json"), shared = Path.Combine(tmp.Path, SotsbVault.FileName);
        File.WriteAllBytes(shared, Vault(5, 3));
        File.SetUnixFileMode(shared, UnixFileMode.None);
        var g = Load(Path.Combine(Dir, "SAVGAMA.DAT"), tmp.Path);
        Assert.Null(g.SotsbVaultNow());
        Save(g, a);
        Assert.Null(PorEngineSave.Read(a).Sotsb!.Vault);
        File.SetUnixFileMode(shared, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        Assert.Equal(3, g.SotsbVaultNow()!.Value.Items.Count);
        Assert.Equal(Vault(5, 3), Load(a, tmp.Path).SotsbVaultFile);
    }
}
