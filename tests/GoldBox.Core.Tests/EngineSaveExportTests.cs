using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Core.Tests;

/// <summary>
/// The export of a whole save game (<see cref="EngineSaveExport"/>): per game, the engine save made from a shipped save
/// gives that save's files back byte for byte; the plan's question (files there, stale side files, the vault), the
/// slot letters and the hit points cut to one byte.
/// </summary>
public class EngineSaveExportTests
{
    private static readonly SaveModuleRef Module = new() { Id = "test", Version = "1" };

    /// <summary>Every save of <paramref name="game"/> with its files: through the engine save's own JSON, then compared.</summary>
    private static void Shipped(string game, string pattern, string vm, Func<byte[], string, EngineSaveDocument> read)
    {
        var there = Directory.GetFiles(game).ToDictionary(f => Path.GetFileName(f), f => f, StringComparer.OrdinalIgnoreCase);
        var saves = there.Values.Where(f => Path.GetFileName(f).StartsWith("SAVGAM", StringComparison.OrdinalIgnoreCase)
            && f.EndsWith(pattern, StringComparison.OrdinalIgnoreCase)).Order().ToList();
        Assert.NotEmpty(saves);
        foreach (var f in saves)
        {
            var dir = CharacterManagerTests.TempDir();
            var json = Path.Combine(dir, "save.json");
            ModuleJson.Write(json, read(File.ReadAllBytes(f), f));
            var save = PorEngineSave.Read(json);
            Assert.Equal(vm, save.Vm);
            var plan = EngineSaveExport.Plan(save, Path.Combine(dir, "out"), char.ToUpperInvariant(Path.GetFileName(f)[6]));
            Assert.Empty(plan.Existing);
            Assert.Empty(plan.Cuts);
            var written = EngineSaveExport.Write(plan, false);
            Assert.Contains(Path.GetFileName(f).ToUpperInvariant(), written);
            Assert.Equal(written.Count, Directory.GetFiles(Path.Combine(dir, "out")).Length);
            Assert.True(written.Count > 6, "the party's files");
            foreach (var name in written)
                Assert.Equal(File.ReadAllBytes(there[name]), File.ReadAllBytes(Path.Combine(dir, "out", name)));
        }
    }

    [PorFact]
    public void Pool_of_radiance() => Shipped(PorData.Dir!, ".DAT", EclProfiles.Por13Name,
        (b, f) => PorEngineSave.FromFolders(b, f, Module, null, PorData.Dir!));

    [CotabFact]
    public void Curse_of_the_azure_bonds() => Shipped(CotabData.Dir!, ".DAT", EclProfiles.Cotab13Name,
        (b, f) => CotabEngineSave.FromFolders(b, f, Module, null, CotabData.Dir!));

    [SotsbFact]
    public void Secret_of_the_silver_blades() => Shipped(SotsbData.Dir!, ".DAT", EclProfiles.Sotsb13Name,
        (b, f) => SotsbEngineSave.FromFolders(b, f, Module, SotsbData.Dir!));

    [PodFact]
    public void Pools_of_darkness() => Shipped(PodData.Dir!, ".PTY", EclProfiles.Pod110Name,
        (b, f) => PodEngineSave.FromFolders(b, f, Module, PodData.Dir!));

    [CokFact]
    public void Champions_of_krynn() => Shipped(CokData.Dir!, ".DAT", EclProfiles.Cok12Name,
        (b, f) => CokEngineSave.FromFolders(b, f, Module, CokData.Dir!));

    [DkkFact]
    public void Death_knights_of_krynn() => Shipped(DkkData.Dir!, ".PTY", EclProfiles.Dkk110Name,
        (b, f) => DkkEngineSave.FromFolders(b, f, Module, DkkData.Dir!));

    /// <summary>A Pools of Darkness save made here: two members, no files of the game.</summary>
    private static EngineSaveDocument Built(bool items, int hp = 20)
    {
        var pty = new byte[PodSaveGame.Size];
        var save = PodEngineSave.FromOriginal(pty, null, Module, 'A');
        SavedCharacter Member(string name)
        {
            var r = new byte[510];
            (r[0], r[1]) = (1, (byte)name[0]);
            r[0xB2] = (byte)Math.Min(hp, 255);
            return new SavedCharacter
            {
                Raw = r, Items = items ? [new RecordDocument { Raw = new byte[63] }] : null,
                HitPoints = hp > 255 ? new SavedHitPoints { Current = hp, Max = hp, Rolled = 20 } : null,
            };
        }
        return save with { Party = [Member("A"), Member("B")] };
    }

    [Fact]
    public void A_replaced_save_takes_its_stale_side_files_and_vault_with_it()
    {
        var dir = CharacterManagerTests.TempDir();
        EngineSaveExport.Write(EngineSaveExport.Plan(Built(true), dir, 'B'), false);
        Assert.Equal(["CHRDATB1.SAV", "CHRDATB1.THG", "CHRDATB2.SAV", "CHRDATB2.THG", "SAVGAMB.PTY"],
            Directory.GetFiles(dir).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        File.Move(Path.Combine(dir, "SAVGAMB.PTY"), Path.Combine(dir, "savgamb.pty"));   // a copy in lower case
        File.WriteAllBytes(Path.Combine(dir, "VAULTB.DAT"), new byte[12]);
        File.WriteAllBytes(Path.Combine(dir, "VAULTA.DAT"), new byte[12]);               // another slot's stays
        File.WriteAllBytes(Path.Combine(dir, "CHRDATB3.THG"), new byte[63]);             // no member of this save

        var plan = EngineSaveExport.Plan(Built(false), dir, 'B');
        Assert.Equal(["CHRDATB1.THG", "CHRDATB2.THG", "VAULTB.DAT"], plan.Stale.Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal(6, plan.Existing.Count());
        Assert.Throws<IOException>(() => EngineSaveExport.Write(plan, false));
        Assert.True(File.Exists(Path.Combine(dir, "VAULTB.DAT")));
        EngineSaveExport.Write(plan, true);
        Assert.Equal(["CHRDATB1.SAV", "CHRDATB2.SAV", "CHRDATB3.THG", "VAULTA.DAT", "savgamb.pty"],
            Directory.GetFiles(dir).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal('A', EngineSaveExport.FreeLetter(dir));
        File.WriteAllBytes(Path.Combine(dir, "savgama.pty"), []);
        Assert.Equal('C', EngineSaveExport.FreeLetter(dir));
    }

    [Fact]
    public void Wide_hit_points_are_named_and_an_unknown_game_is_refused()
    {
        var dir = CharacterManagerTests.TempDir();
        Assert.Contains("A: max HP 300 written as 255", EngineSaveExport.Plan(Built(false, 300), dir, 'A').Cuts);
        Assert.Throws<FormatException>(() => EngineSaveExport.Files(Built(false) with { Vm = "ecl-other-1.0" }, 'A'));
    }
}
