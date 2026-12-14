using GoldBox.Client.Play;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>s186 lane C: a PoD engine save reads in the save list (before: UNREADABLE, so the main menu had no
/// CONTINUE for PoD).</summary>
public class PodSaveBookTests
{
    private static SaveEntry Describe(int script)
    {
        var d = new byte[PodSaveGame.Size];
        d[0x15] = (byte)script;
        byte[] clock = [0, 5, 3, 14, 2, 1, 0]; // global bytes 4..10
        clock.CopyTo(d, 4);
        var save = PodEngineSave.FromOriginal(d, null, new SaveModuleRef { Id = "pod" }, 'A');
        var folder = Path.Combine(Path.GetTempPath(), "goldbox-pod-savebook-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "a.json");
            PorEngineSave.Write(path, save);
            var book = new SaveBook(new ClientSettings(), folder)
            {
                ModuleArea = id => id == 16 ? new AreaDocument { Id = 16, Name = "Phlan" } : null,
            };
            return book.Describe('A', path);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void The_save_list_reads_a_pod_save()
    {
        var e = Describe(20);
        Assert.Equal("AREA 20", e.Area);
        Assert.Equal("0.01.02 14:35", e.Time);
        Assert.Equal("PHLAN", Describe(0).Area); // global byte 0x15 = 0: a new game, script 16
    }

    /// <summary>s186 lane C: Add > Secret (DS:AE83 0) lists Silver Blades' roster, the folder SotSB's characters are
    /// saved to in the Client (before: no folder, so Secret listed nothing).</summary>
    [Fact]
    public void Add_secret_reads_the_sotsb_roster_folder()
    {
        var root = Path.Combine(Path.GetTempPath(), "goldbox-pod-secret-" + Guid.NewGuid().ToString("N"));
        try
        {
            var dir = PodClientWiring.SotsbRosterFolder(root);
            Directory.CreateDirectory(dir);
            var rec = new byte[0x1B7];
            rec[0] = 3;
            "BOB"u8.CopyTo(rec.AsSpan(1));
            File.WriteAllBytes(Path.Combine(dir, "BOB.WHO"), rec);
            var roster = new GoldBox.Data.Pod.PodRosterFolder(Path.Combine(root, "pod"), dir);
            var list = GoldBox.Core.Game.PodAdd.Scan(0, roster.Files(0), []);
            Assert.Equal("BOB.WHO", Assert.Single(list).File);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }
}
