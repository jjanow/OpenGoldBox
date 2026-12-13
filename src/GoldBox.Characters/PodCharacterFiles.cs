using GoldBox.Data.Module.Pod;

namespace GoldBox.Characters;

/// <summary>
/// Where Pools of Darkness keeps characters (docs/re/pod-save.md sections 1 and 3, pod-characters.md section 1): a save
/// game's <c>CHRDATxn.SAV</c> with <c>.THG</c> (items) and <c>.EFX</c> (effects), listed by <c>SAVGAMx.PTY</c>; the
/// roster's <c>NAME.SAV</c> with the same two (the member files writer PoD <c>tpov_006e:0ad8</c> with an empty stem).
/// Absent side files mean none. Also Silver Blades' roster files (<c>NAME.WHO</c> with <c>.STF</c> / <c>.SFX</c>), the
/// files PoD's Add reads for its import.
/// </summary>
public static class PodCharacterFiles
{
    /// <summary>The roster record's extension (PoD <c>tpov_006e</c> CS:0A8F <c>.pc</c>; Add > POOLS lists <c>*.pc</c>,
    /// CS:0338).</summary>
    public const string RosterExtension = ".PC";

    public static NativeCharacter Read(string recordPath)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(recordPath))!;
        var stem = Path.GetFileNameWithoutExtension(recordPath);
        var rec = File.ReadAllBytes(recordPath);
        if (rec.Length != PodCharacterCodec.RecordSize)
            throw new FormatException($"{recordPath}: a PoD record is {PodCharacterCodec.RecordSize} bytes, not {rec.Length}");
        return new NativeCharacter(rec,
            PorCharacterFiles.Records(PorCharacterFiles.Find(dir, stem + ".thg"), PodSaveGame.ItemSize),
            PorCharacterFiles.Records(PorCharacterFiles.Find(dir, stem + ".efx"), PodSaveGame.EffectSize));
    }

    /// <summary>The party of an original PoD save game (<c>SAVGAMx.PTY</c>, the CHRDAT files beside it), in party order;
    /// a member whose <c>.SAV</c> is missing is skipped.</summary>
    public static List<NativeCharacter> ReadSaveGameParty(string ptyPath)
    {
        var sg = PodSaveGame.Open(ptyPath);
        var dir = Path.GetDirectoryName(Path.GetFullPath(ptyPath))!;
        var list = new List<NativeCharacter>();
        foreach (var stem in sg.PartyFileStems)
            if (PorCharacterFiles.Find(dir, stem + ".sav") is { } sav)
                list.Add(Read(sav));
        return list;
    }

    /// <summary>
    /// The member files writer PoD <c>tpov_006e:0ad8(stem, record)</c> (pod-save.md section 3): <c>stem.SAV</c> the
    /// record as it is; <c>stem.THG</c> erased, then written with every item when there are any; <c>stem.EFX</c>
    /// likewise with the effects. An empty <paramref name="stem"/> is the roster: the stem of the character's name
    /// (PoD root:62a7, as Curse's: <see cref="CotabCharacterFiles.Stem"/>) and the record as <c>.PC</c> (PoD CS:0A8F,
    /// <c>:0c40</c>; a save game's member gets CS:0A95 <c>.sav</c>). Returns the record file's path. The room check
    /// and the "Put save disk in" prompt (<c>:0b33</c>–<c>:0bfd</c>) are the host's (none here).
    /// </summary>
    public static string Write(string dir, string stem, NativeCharacter c)
    {
        if (c.Record.Length != PodCharacterCodec.RecordSize)
            throw new FormatException($"a PoD record is {PodCharacterCodec.RecordSize} bytes, this one {c.Record.Length}");
        string ext = PodSaveGame.RecordExtension;
        if (stem.Length == 0)
        {
            stem = CotabCharacterFiles.Stem(PorCharacterCodec.Name(c.Record));
            ext = RosterExtension;
        }
        Directory.CreateDirectory(dir);
        var sav = Path.Combine(dir, stem + ext);
        File.WriteAllBytes(sav, c.Record);
        Side(Path.Combine(dir, stem + PodSaveGame.ItemExtension), c.Items, PodSaveGame.ItemSize);
        Side(Path.Combine(dir, stem + PodSaveGame.EffectExtension), c.Effects, PodSaveGame.EffectSize);
        return sav;
    }

    private static void Side(string path, IReadOnlyList<byte[]> records, int size)
    {
        // :0ef0 / :0fc6: the old file erased first (any case), then written only when the list is not nil
        if (PorCharacterFiles.Find(Path.GetDirectoryName(path)!, Path.GetFileName(path)) is { } old)
            File.Delete(old);
        if (records.Count == 0)
            return;
        using var f = File.Create(path);
        foreach (var r in records)
        {
            if (r.Length != size)
                throw new FormatException($"{path}: a {r.Length}-byte record where PoD writes {size}");
            f.Write(r);
        }
    }

    /// <summary>A Silver Blades roster character (<c>NAME.WHO</c>, 439 bytes) with its <c>.STF</c> (67-byte items) and
    /// <c>.SFX</c> (9-byte effects) as raw files, the form PoD's import reads (null = absent).</summary>
    public static (byte[] Who, byte[]? Stf, byte[]? Sfx) ReadSotsbFiles(string whoPath)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(whoPath))!;
        var stem = Path.GetFileNameWithoutExtension(whoPath);
        byte[]? Opt(string ext) => PorCharacterFiles.Find(dir, stem + ext) is { } p ? File.ReadAllBytes(p) : null;
        return (File.ReadAllBytes(whoPath), Opt(".stf"), Opt(".sfx"));
    }

    /// <summary>Whole records of <paramref name="size"/> bytes (a short tail is dropped, as the readers' "while whole ones
    /// come"); null = none.</summary>
    public static List<byte[]> Split(byte[]? b, int size) =>
        b is null ? [] : [.. Enumerable.Range(0, b.Length / size).Select(i => b[(i * size)..((i + 1) * size)])];
}
