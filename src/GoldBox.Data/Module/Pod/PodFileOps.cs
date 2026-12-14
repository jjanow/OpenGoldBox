namespace GoldBox.Data.Module.Pod;

/// <summary>
/// PoD's two file helpers of root segment 05C3 (docs/re/pod-start-menu.md section 12), each guarded by the presence
/// test PoD <c>root:618e</c> (FindFirst with attribute 0 on the name, cut to 80 characters: a plain file) and compiled
/// with I/O checks off (a failing DOS call leaves IOResult set and stops nothing):
/// <list type="bullet">
/// <item>PoD <c>root:5da4(name)</c>: when the file is there, Assign, Close, Erase (the save writer's old
/// <c>VAULTx.DAT</c>, <c>tpov_006e:2f5f</c>; the auto-save's vault after reading, <c>:32b7</c>; the load's temporary
/// file, <c>:24af</c>). Curse's <c>root:5d64</c> (its roster erase is not followed, user s193).</item>
/// <item>PoD <c>root:5df3(name, newName)</c>: when the file is there, Assign, Close, Rename to the new name (the save
/// writer's <c>tmpVault.dat</c> onto <c>VAULTx.DAT</c>, <see cref="PodVault.SaveStep"/>); DOS refuses a rename onto a
/// name that exists, so the old file stays and the source keeps its name (the caller erases the target first).</item>
/// </list>
/// </summary>
public static class PodFileOps
{
    /// <summary>PoD <c>root:5da4</c>: the file erased when it exists. True when it was there.</summary>
    public static bool EraseIfPresent(string path)
    {
        if (!File.Exists(path))
            return false;
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
        return true;
    }

    /// <summary>PoD <c>root:5df3</c>: the file renamed when it exists and the new name is free. True when it was renamed.</summary>
    public static bool RenameIfPresent(string path, string newPath)
    {
        if (!File.Exists(path) || File.Exists(newPath) || Directory.Exists(newPath))
            return false;
        try
        {
            File.Move(path, newPath);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
