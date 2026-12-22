using GoldBox.Core.Ecl;
using GoldBox.Data.Module.Dkk;

namespace GoldBox.Client.Play;

/// <summary>
/// Death Knights' roster files in the save folder (<c>tpov_005a:0abc</c>): <c>NAME.PC</c> (the 216-byte record),
/// <c>NAME.WIZ</c> (the caster part), <c>NAME.JNK</c> (items) and <c>NAME.EFF</c> (effects), docs/re/dkk-save.md.
/// </summary>
public static class DkkRosterFiles
{
    private static readonly string[] Sides = [DkkSaveGame.CasterExtension, DkkSaveGame.ItemExtension, DkkSaveGame.EffectExtension];

    /// <summary>The list <c>tpov_005a:0342</c>: the characters' files, without NPCs and the party's names.</summary>
    public static List<(string File, string Shown)> List(string folder, IEnumerable<string> members) =>
        SotsbRosterFiles.List(folder, DkkSaveGame.RosterExtension, DkkRecord.CharacterSize, DkkSaveGame.NpcByte, members);

    /// <summary>The files of the list's <paramref name="file"/>, or null when it is gone.</summary>
    public static (byte[] Record, byte[]? Caster, byte[]? Items, byte[]? Effects)? Read(string folder, string file)
    {
        var path = Path.Combine(folder, file);
        if (!File.Exists(path))
            return null;
        string stem = Path.GetFileNameWithoutExtension(file);
        byte[]? Side(string ext) => Directory.EnumerateFiles(folder)
            .FirstOrDefault(f => Path.GetFileName(f).Equals(stem + ext, StringComparison.OrdinalIgnoreCase)) is { } p ? File.ReadAllBytes(p) : null;
        return (File.ReadAllBytes(path), Side(Sides[0]), Side(Sides[1]), Side(Sides[2]));
    }

    /// <summary>The writer: the record's file, and each side file the character has; the others are erased first.</summary>
    public static void Write(string folder, string stem, EclCharacter c)
    {
        Directory.CreateDirectory(folder);
        foreach (string ext in Sides)
            File.Delete(Path.Combine(folder, stem + ext));
        foreach (var (name, bytes) in DkkSaveGame.MemberFiles(stem, c.Record, c.Items, c.Effects))
            File.WriteAllBytes(Path.Combine(folder,
                name.EndsWith(DkkSaveGame.RecordExtension, StringComparison.Ordinal) ? stem + DkkSaveGame.RosterExtension : name), bytes);
    }
}
