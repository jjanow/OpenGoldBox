using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module.Pod;

namespace GoldBox.Core.Tests;

/// <summary>PoD <c>root:5da4</c> (erase if present) and PoD <c>root:5df3</c> (rename if present) on a scratch folder.</summary>
public sealed class PodFileOpsTests
{
    [Fact]
    public void Erase_and_rename_act_only_on_files_that_are_there_PoD_root_5da4_5df3()
    {
        var d = TestTemp.Create("podfileops-");
        string vault = Path.Combine(d, "VAULTA.DAT"), temp = Path.Combine(d, "tmpVault.dat");
        Assert.False(PodFileOps.EraseIfPresent(vault));
        Assert.False(PodFileOps.RenameIfPresent(temp, vault));
        File.WriteAllBytes(vault, [1]);
        File.WriteAllBytes(temp, [2]);
        Assert.False(PodFileOps.RenameIfPresent(temp, vault)); // DOS refuses: both stay
        Assert.Equal([1], File.ReadAllBytes(vault));
        Assert.True(PodFileOps.EraseIfPresent(vault));
        Assert.False(File.Exists(vault));
        Assert.True(PodFileOps.RenameIfPresent(temp, vault));
        Assert.Equal([2], File.ReadAllBytes(vault));
        Assert.False(File.Exists(temp));
    }
}
