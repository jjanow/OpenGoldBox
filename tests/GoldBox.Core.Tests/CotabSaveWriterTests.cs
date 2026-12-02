using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cotab;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's save writer <c>tpov_00a1:3f5e</c> (<see cref="CotabSaveGame.Build"/>) against saves DOS Curse wrote
/// (tests/fixtures-private/cotab: <c>swg/</c> and <c>items2/</c> = Load A, then Save D at the start menu; <c>running/</c>
/// = Save E in camp while script 1 ran).
/// </summary>
public class CotabSaveWriterTests
{
    private static EclProfile C => EclProfiles.Cotab13;

    private static string ShippedSave() => new[] { CotabData.Dir!, Path.Combine(CotabData.Dir!, "SAVE") }
        .Select(x => Path.Combine(x, "SAVGAMA.DAT")).First(File.Exists);

    private static byte[]? ReadBeside(string save, string name) =>
        new[] { Path.GetDirectoryName(save)!, CotabData.Dir!, Path.Combine(CotabData.Dir!, "SAVE") }
            .Select(x => Path.Combine(x, name)).FirstOrDefault(File.Exists) is { } f ? File.ReadAllBytes(f) : null;

    /// <summary>The name slots' bytes after each stem are the program's stack: not compared.</summary>
    private static List<string> SavgamDiff(byte[] want, byte[] got)
    {
        var sg = new CotabSaveGame(want);
        var stems = new HashSet<int>();
        for (int k = 0; k < sg.PartySize; k++)
            for (int i = 0; i <= want[CotabSaveGame.OffNames + 41 * k]; i++)
                stems.Add(CotabSaveGame.OffNames + 41 * k + i);
        return [.. Enumerable.Range(0, CotabSaveGame.Size)
            .Where(o => (o < CotabSaveGame.OffNames || stems.Contains(o)) && want[o] != got[o]).Select(o => $"0x{o:X4}")];
    }

    // stale far pointers: effects 0xF2, items 0x14D, readied 0x151-0x184, next 0x189, combat 0x18D
    private static bool Stale(int o) => o is >= 0xF2 and < 0xF6 || o is >= 0x14D and < 0x185 || o is >= 0x189 and < 0x191;

    [CotabTheory]
    [InlineData("swg")]
    [InlineData("items2")]
    public void Load_A_then_save_D_writes_the_programs_files(string fixture)
    {
        string dir = Path.Combine(CotabData.Fixtures!, fixture);
        string save = ShippedSave();
        var sg = new CotabSaveGame(File.ReadAllBytes(save));
        var memory = new EclMemory(profile: C);
        var vm = new EclVm(memory, new ScriptedEclHost());
        GoldBox.Characters.CotabVmHooks.Attach(vm, GoldBox.Characters.CotabProgram.Open(CotabData.Dir!), faithful: true);
        // The DOS run's folder held the shipped .FX only of the members whose output has one (swg/: member 1).
        var load = sg.ApplyTo(vm, name =>
            File.Exists(Path.Combine(dir, name + ".in")) ? File.ReadAllBytes(Path.Combine(dir, name + ".in"))
            : name.EndsWith(".SWG", StringComparison.OrdinalIgnoreCase) ? null
            : name.EndsWith(".FX", StringComparison.OrdinalIgnoreCase)
              && !File.Exists(Path.Combine(dir, name.Replace("CHRDATA", "CHRDATD", StringComparison.OrdinalIgnoreCase))) ? null
            : ReadBeside(save, name));

        // The start menu's Save after its Load: DS:4FD3 = 0 (the loader's last store), the wall-set slots as loaded.
        var files = CotabSaveGame.Build(memory, memory.Party!, 'd', load.Ds4FD7, load.Ds4FD8,
            [.. sg.WallSets.Select(w => (w.Id, w.Slot))]);

        Assert.Equal("SAVGAMD.DAT", files.SaveName);
        var diff = SavgamDiff(File.ReadAllBytes(Path.Combine(dir, "SAVGAMD.DAT")), files.Savgam);
        Assert.True(diff.Count == 0, "SAVGAMD.DAT: " + string.Join(' ', diff));
        for (int k = 1; k <= 6; k++)
        {
            var want = File.ReadAllBytes(Path.Combine(dir, $"CHRDATD{k}.SAV"));
            var got = files.Read($"CHRDATD{k}.SAV")!;
            var bad = Enumerable.Range(0, want.Length).Where(o => !Stale(o) && want[o] != got[o]).Select(o => $"0x{o:X3}").ToList();
            Assert.True(bad.Count == 0, $"member {k}: {string.Join(' ', bad)}");
            foreach (var (ext, size, ptr) in new[] { (".SWG", 63, 0x2A), (".FX", 9, 5) })
            {
                string path = Path.Combine(dir, $"CHRDATD{k}{ext}");
                var mine = files.Read($"CHRDATD{k}{ext}");
                Assert.Equal(File.Exists(path), mine is not null);
                if (mine is null)
                    continue;
                var theirs = File.ReadAllBytes(path);
                Assert.Equal(theirs.Length, mine.Length);
                for (int r = 0; r < theirs.Length; r += size)
                    for (int i = 0; i < size; i++)
                        if (i < ptr || i >= ptr + 4)
                            Assert.True(theirs[r + i] == mine[r + i], $"CHRDATD{k}{ext} record {r / size} byte {i}");
            }
        }
        // The cells the writer stores first.
        Assert.Equal(memory.GameSpeed, memory.Read(0x4BFC));
        Assert.Equal(load.Ds4FD7 * 2 + load.Ds4FD8, memory.Read(0x4BFF));
        Assert.Equal(memory.Disk, memory.Read(0x7F12));
    }

    [CotabFact]
    public void A_camp_save_written_again_gives_the_same_file()
    {
        string dir = Path.Combine(CotabData.Fixtures!, "running");
        var bytes = File.ReadAllBytes(Path.Combine(dir, "SAVGAME.DAT"));
        var sg = new CotabSaveGame(bytes);
        var memory = new EclMemory(profile: C);
        var vm = new EclVm(memory, new ScriptedEclHost());
        var load = sg.ApplyTo(vm, name => File.Exists(Path.Combine(dir, name)) ? File.ReadAllBytes(Path.Combine(dir, name)) : null);
        // In camp: DS:4FD4 / 4FD3 as when it was saved (the loader moved them).
        memory.PreviousGameMode = sg.PreviousMode;
        memory.GameMode = sg.Mode;
        var files = CotabSaveGame.Build(memory, memory.Party!, 'E', load.Ds4FD7, load.Ds4FD8,
            [.. sg.WallSets.Select(w => (w.Id, w.Slot))]);
        Assert.Empty(SavgamDiff(bytes, files.Savgam));
        for (int k = 1; k <= 6; k++)
        {
            Assert.Equal(File.ReadAllBytes(Path.Combine(dir, $"CHRDATE{k}.SAV")).Where((_, o) => !Stale(o)),
                files.Read($"CHRDATE{k}.SAV")!.Where((_, o) => !Stale(o)));
            Assert.Equal(File.Exists(Path.Combine(dir, $"CHRDATE{k}.FX")), files.Read($"CHRDATE{k}.FX") is not null);
        }

        // The engine save of the written files loads the same memory again.
        var doc = CotabEngineSave.FromOriginal(files.Savgam, files.Read, new SaveModuleRef { Id = "cotab" },
            source: new SourceRef { Container = files.SaveName });
        var back = CotabEngineSave.ToSavgam(doc, 'E');
        Assert.Empty(SavgamDiff(files.Savgam, back));
    }

    [Fact]
    public void Roster_files_take_the_cleaned_name_and_leave_empty_lists_out()
    {
        var c = new EclCharacter(new byte[C.RecordSize], C.RecordSize) { Name = "Sir. Al?n Long" };
        c.Items.Add(new byte[63]);
        var files = CotabSaveGame.RosterFiles(c);
        Assert.Equal(["SIRALNLO.GUY", "SIRALNLO.SWG"], files.Select(f => f.Name));
        Assert.Equal(C.RecordSize, files[0].Bytes.Length);
    }
}
