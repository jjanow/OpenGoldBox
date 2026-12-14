using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Module.Pod;

namespace GoldBox.Data.Pod;

/// <summary>
/// The start menu's character files (PoD's save directory DS:93D4 and the SotSB directory DS:92D4; docs/re/pod-start-menu.md
/// section 1.3): Add's scan <c>tpov_006e:0000</c> (<see cref="PodAdd.Scan"/>), the record loads of <c>tpov_006e:10ba</c>
/// (<see cref="PodSotsbImport"/>), the roster writer <c>tpov_006e:0ad8</c> (record, "") and the erase <c>tpov_006e:09f2</c>.
/// </summary>
public interface IPodRoster
{
    /// <summary>The files Add's scan reads for DS:AE83 = <paramref name="mode"/> (0 SotSB <c>*.who</c>, 1 PoD <c>*.pc</c>),
    /// in directory order.</summary>
    IEnumerable<(string File, byte[] Bytes)> Files(byte mode);

    /// <summary>A file beside the scanned ones (<c>.stf</c>, <c>.sfx</c>, <c>.thg</c>, <c>.efx</c>), any case, or null.</summary>
    byte[]? Side(byte mode, string file);

    /// <summary>PoD <c>tpov_006e:0ad8</c>(record, ""): <c>STEM.pc</c>, <c>.thg</c>, <c>.efx</c> written (the side files erased
    /// first, written only when not empty).</summary>
    void Write(EclCharacter c);

    /// <summary>PoD <c>tpov_006e:09f2</c>: the roster files of <paramref name="name"/> erased (<see cref="PodSaveRules.RosterErased"/>).</summary>
    void Erase(string name);
}

/// <summary>The roster erase <c>tpov_006e:09f2</c> run per member by the save writer (after the member's files,
/// docs/re/pod-ecl.md) and the loaders (Pools and Secret, after the joins).</summary>
public static class PodRosterErase
{
    public static void Members(IPodRoster roster, EclParty? party)
    {
        if (party is null)
            return;
        foreach (var c in party.Members)
            roster.Erase(c.Name);
    }
}

/// <summary>The roster in folders: PoD's characters in <paramref name="podDir"/>, SotSB's in <paramref name="sotsbDir"/> (none: empty).
/// <paramref name="deletes"/>: ROSTER DELETES (decided s61, off by default; null = off): the program's erase
/// <c>tpov_006e:09f2</c> (Drop, the save writer, the loads) removes files only when it answers true, and then only in
/// <paramref name="podDir"/> (the engine's roster folder, never the game's).</summary>
public sealed class PodRosterFolder(string podDir, string? sotsbDir, Func<bool>? deletes = null) : IPodRoster
{
    private string? Dir(byte mode) => mode == 0 ? sotsbDir : podDir;

    private static string? Find(string? dir, string name) =>
        dir is not null && Directory.Exists(dir)
            ? Directory.EnumerateFiles(dir).FirstOrDefault(f => Path.GetFileName(f).Equals(name, StringComparison.OrdinalIgnoreCase))
            : null;

    public IEnumerable<(string File, byte[] Bytes)> Files(byte mode)
    {
        if (Dir(mode) is not { } dir || !Directory.Exists(dir))
            yield break;
        string ext = mode == 0 ? ".who" : ".pc";
        foreach (var f in Directory.EnumerateFiles(dir).Order(StringComparer.Ordinal))
            if (Path.GetExtension(f).Equals(ext, StringComparison.OrdinalIgnoreCase))
                yield return (Path.GetFileName(f), File.ReadAllBytes(f));
    }

    public byte[]? Side(byte mode, string file) => Find(Dir(mode), file) is { } f ? File.ReadAllBytes(f) : null;

    public void Write(EclCharacter c)
    {
        Directory.CreateDirectory(podDir);
        var stem = PodSaveRules.RosterStem(c.Name);
        File.WriteAllBytes(Path.Combine(podDir, stem + ".pc"), c.Record);
        Side(stem + ".thg", c.Items);
        Side(stem + ".efx", c.Effects);
    }

    private void Side(string name, List<byte[]> records)
    {
        if (Find(podDir, name) is { } old)
            File.Delete(old);
        if (records.Count > 0)
            File.WriteAllBytes(Path.Combine(podDir, name), records.SelectMany(r => r).ToArray());
    }

    public void Erase(string name)
    {
        if (deletes?.Invoke() != true)
            return; // ROSTER DELETES off: the roster keeps every character
        foreach (var n in PodSaveRules.RosterErased(name))
            if (Find(podDir, n) is { } f)
            {
                try
                {
                    File.Delete(f);
                }
                catch (Exception x) when (x is IOException or UnauthorizedAccessException)
                {
                    // a failed delete leaves the file (the program's handling of one not read [?])
                }
            }
    }

    /// <summary>
    /// The record load <c>tpov_006e:10ba</c>(file, record, 0, 1) (PoD): DS:AE83 = 0 the SotSB import
    /// (<see cref="PodSotsbImport.Import"/>, its <c>.stf</c> and <c>.sfx</c>), 1 PoD's own record (<see cref="PodSotsbImport.LoadSaved"/>,
    /// its <c>.thg</c> and <c>.efx</c>), with the recalculations when known.
    /// </summary>
    public static EclCharacter Load(IPodRoster roster, string file, byte mode, PodSotsbRecalcs? recalcs)
    {
        var stem = Path.GetFileNameWithoutExtension(file);
        var bytes = roster.Side(mode, file) ?? throw new FileNotFoundException(file);
        var c = mode == 0
            ? PodSotsbImport.Import(bytes, roster.Side(0, stem + ".stf"), roster.Side(0, stem + ".sfx"), recalcs)
            : PodSotsbImport.LoadSaved(bytes, roster.Side(1, stem + ".thg"), roster.Side(1, stem + ".efx"), recalcs);
        var e = new EclCharacter(c.Record, PodSaveGame.RecordSize);
        e.Items.AddRange(c.Items);
        e.Effects.AddRange(c.Effects);
        return e;
    }
}
