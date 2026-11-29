using GoldBox.Core.Ecl;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Characters;

/// <summary>
/// Where PoR keeps characters (docs/re/save-format.md): a save game's <c>CHRDATxn.SAV</c> with <c>.ITM</c> / <c>.SPC</c>,
/// the party menu's roster files <c>NAME.CHA</c> with the same two, and the engine's own roster (one JSON file per
/// character, <see cref="PorRoster"/>) and engine saves. The record files are headerless; an absent item or effect
/// file means none (the game writes no empty file).
/// </summary>
public static class PorCharacterFiles
{
    /// <summary>A character from its record file (<c>.SAV</c> or <c>.CHA</c>) and the <c>.ITM</c> / <c>.SPC</c> beside
    /// it (same stem, any case).</summary>
    public static NativeCharacter Read(string recordPath) => Read(recordPath, "itm", "spc");

    /// <summary>A record file with its item and effect files of these extensions (Curse: <c>swg</c>, <c>fx</c>).</summary>
    public static NativeCharacter Read(string recordPath, string itemExt, string effectExt)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(recordPath))!;
        var stem = Path.GetFileNameWithoutExtension(recordPath);
        return new NativeCharacter(File.ReadAllBytes(recordPath),
            Records(Find(dir, $"{stem}.{itemExt}"), PorCharacterCodec.ItemSize),
            Records(Find(dir, $"{stem}.{effectExt}"), PorCharacterCodec.EffectSize));
    }

    /// <summary>Writes <c>STEM.&lt;ext&gt;</c> (SAV or CHA) and, when not empty, <c>STEM.ITM</c> / <c>STEM.SPC</c> into
    /// <paramref name="dir"/>; refuses to overwrite. Returns the file names written.</summary>
    public static List<string> Write(NativeCharacter c, string dir, string stem, string recordExtension = "SAV",
        string itemExt = "ITM", string effectExt = "SPC")
    {
        var files = new List<(string Name, byte[] Bytes)> { ($"{stem}.{recordExtension}", c.Record) };
        if (c.Items.Count > 0)
            files.Add(($"{stem}.{itemExt}", [.. c.Items.SelectMany(x => x)]));
        if (c.Effects.Count > 0)
            files.Add(($"{stem}.{effectExt}", [.. c.Effects.SelectMany(x => x)]));
        Directory.CreateDirectory(dir);
        foreach (var (name, _) in files)
            if (Find(dir, name) is { } existing)
                throw new IOException($"{existing} exists");
        foreach (var (name, bytes) in files)
            File.WriteAllBytes(Path.Combine(dir, name), bytes);
        return [.. files.Select(f => f.Name)];
    }

    /// <summary>The party members of an original save game (<c>SAVGAMx.DAT</c>, with the CHRDAT files next to it), in
    /// party order.</summary>
    public static List<NativeCharacter> ReadSaveGameParty(string savgamPath)
    {
        var sg = new PorSaveGame(File.ReadAllBytes(savgamPath));
        var dir = Path.GetDirectoryName(Path.GetFullPath(savgamPath))!;
        var list = new List<NativeCharacter>();
        foreach (var stem in sg.PartyFileStems.Take(sg.PartySize))
            if (Find(dir, stem + ".sav") is { } sav)
                list.Add(Read(sav));
        return list;
    }

    /// <summary>The party of an engine save (<c>.json</c>).</summary>
    public static List<NativeCharacter> ReadEngineSaveParty(string path) =>
        [.. (PorEngineSave.Read(path).Party ?? []).Select(FromSaved)];

    /// <summary>A character of the engine's roster folder (<see cref="PorRoster"/>) by name.</summary>
    public static NativeCharacter? ReadEngineRoster(string folder, string name) =>
        new PorRoster(folder).Load(name) is { } c ? FromEcl(c) : null;

    /// <summary>Adds the character to the engine's roster folder as the party menu's Remove does (list line + file).</summary>
    public static void WriteEngineRoster(string folder, NativeCharacter c) => new PorRoster(folder).Save(ToEcl(c), null);

    public static NativeCharacter FromSaved(SavedCharacter m) => FromEcl(PorEngineSave.Character(m));

    public static NativeCharacter FromEcl(EclCharacter c) => new([.. c.Record], [.. c.Items.Select(i => i.ToArray())],
        [.. c.Effects.Select(e => e.ToArray())]);

    public static EclCharacter ToEcl(NativeCharacter n)
    {
        var c = new EclCharacter([.. n.Record]);
        foreach (var i in n.Items)
            c.Items.Add([.. i]);
        foreach (var e in n.Effects)
            c.Effects.Add([.. e]);
        return c;
    }

    public static List<byte[]> Records(string? path, int size)
    {
        if (path is null)
            return [];
        var b = File.ReadAllBytes(path);
        if (b.Length % size != 0)
            throw new FormatException($"{path}: {b.Length} bytes is not a whole number of {size}-byte records");
        return [.. Enumerable.Range(0, b.Length / size).Select(i => b[(i * size)..((i + 1) * size)])];
    }

    /// <summary>A file in <paramref name="dir"/>, any case.</summary>
    public static string? Find(string dir, string name)
    {
        var exact = Path.Combine(dir, name);
        if (File.Exists(exact))
            return exact;
        return Directory.Exists(dir)
            ? Directory.EnumerateFiles(dir).FirstOrDefault(f => string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase))
            : null;
    }
}
