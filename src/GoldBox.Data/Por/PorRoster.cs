using System.Text;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Por;

/// <summary>
/// The party menu's character files (Pool of Radiance DOS v1.3, GAME.OVR SaveLoad unit; docs/re/start-menu.md
/// "Roster"). The program keeps them on the save disk: <c>charlist.txt</c>, one name per line, and per character
/// <c>NAME.cha</c> (the record) with <c>.itm</c> / <c>.spc</c> when it has items / effects. Create and Remove write a
/// character (SaveChar 0x1E684 with no file name); Add lists <c>charlist.txt</c> (0x1DFF6) and loads (0x1EAD2).
/// The program takes a party member's name off that list; ours keeps it (the roster keeps every character), so one who
/// joined a party that was never saved can be added again.
/// <para>
/// The engine keeps the same list file and writes each character as one JSON file, a save's party entry
/// (<see cref="SavedCharacter"/>, docs/module-format.md §15). A character copied from the DOS game
/// (<c>NAME.CHA</c> and its <c>.ITM</c> / <c>.SPC</c>) is read when no JSON file of that name exists.
/// The program's file name is the name through its own clean-up (<see cref="DosStem"/>, START 0x8445, read s52); ours
/// keeps letters, digits, '-' and '_' and replaces the rest with '_' (two names that clean up the same share a file, as
/// in the program); a DOS file is looked up by the program's rule.
/// </para>
/// </summary>
public sealed class PorRoster(string folder)
{
    public const string ListFile = "charlist.txt";
    /// <summary>Party members' names are marked so in the list (LoadCharlist 0x1DFF6).</summary>
    public const string Mark = "* ";

    public string Folder { get; } = folder;

    /// <summary>
    /// LoadCharlist (0x1DFF6): the names in the list file, in order, each once, then the characters in the folder that no
    /// line names (<see cref="Unlisted"/>); a name some party member has is marked (<see cref="Mark"/>).
    /// </summary>
    public List<string> Entries(EclParty? party)
    {
        var names = party?.Members.Select(m => m.Name).ToHashSet(StringComparer.Ordinal) ?? [];
        return [.. Names().Select(n => names.Contains(n) ? Mark + n : n)];
    }

    private List<string> Names()
    {
        List<string> listed = Find(ListFile) is { } path
            ? [.. File.ReadAllLines(path, Encoding.Latin1).Distinct(StringComparer.Ordinal)]
            : [];
        return [.. listed, .. Unlisted(listed)];
    }

    /// <summary>
    /// The characters whose file is in the folder but whose name is on no line: up to v7.0.0 Add took a member's name off
    /// the list as the program does, so one whose party was never saved was gone from it. By name; a file that cannot be
    /// read, or that <see cref="Load"/> would not give for its name, is left out.
    /// </summary>
    private List<string> Unlisted(List<string> listed)
    {
        var found = new List<string>();
        if (!Directory.Exists(Folder))
            return found;
        var stems = listed.Select(Stem).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var dosStems = listed.Select(DosStem).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var f in Directory.EnumerateFiles(Folder).Order(StringComparer.Ordinal))
        {
            string ext = Path.GetExtension(f), stem = Path.GetFileNameWithoutExtension(f);
            bool json = ext.Equals(".json", StringComparison.OrdinalIgnoreCase);
            if (!json && !ext.Equals(".cha", StringComparison.OrdinalIgnoreCase) || (json ? stems : dosStems).Contains(stem))
                continue;
            if (NameIn(f, json) is { Length: > 0 } name && !name.StartsWith('*') && !found.Contains(name)
                && (json ? Find(Stem(name) + ".json") : Find(Stem(name) + ".json") ?? Find(DosStem(name) + ".cha")) == f)
                found.Add(name);
        }
        return found;
    }

    private static string? NameIn(string file, bool json)
    {
        try
        {
            if (json)
                return PorEngineSave.Character(ModuleJson.Read<SavedCharacter>(file)).Name;
            var record = File.ReadAllBytes(file);
            return record.Length == EclCharacter.RecordSize ? new EclCharacter(record).Name : null;
        }
        catch (Exception e) when (e is FormatException or IOException or UnauthorizedAccessException or ArgumentException
                                      or InvalidOperationException or System.Text.Json.JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// SaveChar (0x1E684) with no file name: the list is written back with this name at its end, on one line only (and no
    /// other name that has the same file), then the character's file is written over any old one. The program also drops
    /// the party members' lines here.
    /// </summary>
    public void Save(EclCharacter c)
    {
        var stem = Stem(c.Name);
        Directory.CreateDirectory(Folder);
        File.WriteAllLines(Find(ListFile) ?? Path.Combine(Folder, ListFile),
            [.. Names().Where(n => Stem(n) != stem), c.Name], Encoding.Latin1);
        ModuleJson.Write(Path.Combine(Folder, stem + ".json"), PorEngineSave.Character(c, stem));
    }

    /// <summary>LoadChar (0x1EAD2): the character by its name, or null when no file has it. (The program allocates the
    /// first item before testing EOF, so an empty <c>.itm</c> would give one stale record; it never writes one.)</summary>
    public EclCharacter? Load(string name)
    {
        var stem = Stem(name);
        if (Find(stem + ".json") is { } json)
        {
            var saved = PorEngineSave.Character(ModuleJson.Read<SavedCharacter>(json));
            AfterCombat.EndHold(saved); // original-bugs.md
            return saved;
        }
        var dos = DosStem(name);
        if (Find(dos + ".cha") is not { } cha)
            return null;
        var c = new EclCharacter(File.ReadAllBytes(cha));
        foreach (var r in Records(Find(dos + ".itm"), EclCharacter.ItemRecordSize))
            c.Items.Add(r);
        foreach (var r in Records(Find(dos + ".spc"), EclCharacter.EffectRecordSize))
            c.Effects.Add(r);
        AfterCombat.EndHold(c);
        return c;
    }

    /// <summary>Whether the roster has a file that <see cref="Load"/> gives for <paramref name="name"/>, other than the
    /// one it gives for <paramref name="besides"/> (a rename's old name).</summary>
    public bool Holds(string name, string besides) =>
        Find(Stem(name) + ".json") is not null && Stem(name) != Stem(besides)
        || Find(DosStem(name) + ".cha") is not null && DosStem(name) != DosStem(besides);

    /// <summary>The name of the character that a <see cref="Save"/> under <paramref name="name"/> would replace (their
    /// names can differ: "BO.B" and "BO B" have one file), or null when the roster has none.</summary>
    public string? Replaced(string name)
    {
        var stem = Stem(name);
        bool json = Find(stem + ".json") is not null;
        return Names().Find(n => Stem(n) == stem && (json || Find(DosStem(n) + ".cha") is not null)) ?? (json ? name : null);
    }

    private static IEnumerable<byte[]> Records(string? path, int size)
    {
        if (path is null)
            yield break;
        var b = File.ReadAllBytes(path);
        for (int o = 0; o + size <= b.Length; o += size)
            yield return b[o..(o + size)];
    }

    /// <summary>The file stem of a name (see the class remarks).</summary>
    public static string Stem(string name)
    {
        var sb = new StringBuilder();
        foreach (char ch in name)
            sb.Append(char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_' ? char.ToUpperInvariant(ch) : '_');
        return sb.Length > 0 ? sb.ToString() : "_";
    }

    /// <summary>The characters the program's clean-up removes, in its order (DS:0D1A, ten bytes).</summary>
    public const string DosRemoved = " .*,?/\\:;|";

    /// <summary>
    /// The program's file stem of a name (START 0x8445, read s52): each character of <see cref="DosRemoved"/> in turn is
    /// removed by START 0x8376, which walks the positions 1..(length at its start) and deletes a match without looking
    /// at the position again (so of two adjacent matches the second stays); then the first 8 characters, upper case.
    /// </summary>
    public static string DosStem(string name)
    {
        var s = new StringBuilder(name);
        foreach (char r in DosRemoved)
        {
            int n = s.Length;
            for (int i = 0; i < n; i++)
                if (i < s.Length && s[i] == r)
                    s.Remove(i, 1);
        }
        var t = s.ToString();
        // Turbo Pascal's UpCase (START 0xC7AA) changes a..z only
        return new string((t.Length > 8 ? t[..8] : t).Select(ch => ch is >= 'a' and <= 'z' ? (char)(ch - 32) : ch).ToArray());
    }

    /// <summary>A file in the folder, any case (the DOS files are upper case).</summary>
    private string? Find(string name)
    {
        if (!Directory.Exists(Folder))
            return null;
        var exact = Path.Combine(Folder, name);
        if (File.Exists(exact))
            return exact;
        return Directory.EnumerateFiles(Folder).FirstOrDefault(f => string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase));
    }
}
