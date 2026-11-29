using System.Globalization;
using System.Text.Json;
using GoldBox.Data.Module;

namespace GoldBox.Characters;

/// <summary>
/// The roster library (docs/character-format.md "Library"): characters stored outside any save, one JSON file each,
/// with a backup of every earlier version (undo) and parties as self-contained files for sharing.
/// <code>
/// characters/&lt;id&gt;.json          the current version
/// backups/&lt;id&gt;/&lt;stamp&gt;.json      each version replaced by a later write (or the delete)
/// parties/&lt;name&gt;.json            a party: name + full copies of its members
/// </code>
/// Nothing is ever erased: a delete moves the character to its backups, from where <see cref="Undo"/> brings it back.
/// </summary>
public sealed class CharacterLibrary(string folder)
{
    public string Folder { get; } = Path.GetFullPath(folder);
    private string Characters => Path.Combine(Folder, "characters");
    private string Backups => Path.Combine(Folder, "backups");
    private string Parties => Path.Combine(Folder, "parties");

    /// <summary>Clock for history stamps and backup names (tests set it).</summary>
    public Func<DateTime> Now { get; init; } = () => DateTime.UtcNow;

    public IEnumerable<CharacterDocument> List() =>
        Directory.Exists(Characters)
            ? Directory.EnumerateFiles(Characters, "*.json").Select(Read).OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            : [];

    public CharacterDocument? Get(string id) =>
        File.Exists(PathOf(id)) ? Read(PathOf(id)) : null;

    /// <summary>The characters whose id starts with <paramref name="key"/> or whose name equals it (any case).</summary>
    public List<CharacterDocument> Find(string key) =>
        [.. List().Where(c => c.Id.StartsWith(key, StringComparison.OrdinalIgnoreCase)
                            || string.Equals(c.Name, key, StringComparison.OrdinalIgnoreCase))];

    /// <summary>A library character with the same native record, items and effects (a re-import of the same file), or
    /// null. (A document with a library id is a new version of that character, not a duplicate.)</summary>
    public CharacterDocument? FindSame(CharacterDocument c)
    {
        if (c.Native is null || Get(c.Id) is not null)
            return null;
        return List().FirstOrDefault(o => o.Native is { } n && n.Format == c.Native.Format && n.Record.AsSpan().SequenceEqual(c.Native.Record)
            && o.Items.Count == c.Items.Count && o.Effects.Count == c.Effects.Count
            && o.Items.Zip(c.Items).All(p => p.First.Raw.AsSpan().SequenceEqual(p.Second.Raw))
            && o.Effects.Zip(c.Effects).All(p => p.First.Raw.AsSpan().SequenceEqual(p.Second.Raw)));
    }

    /// <summary>Stores <paramref name="c"/> (a new character or a new version), with a history entry; the version it
    /// replaces goes to the backups. Returns the stored document.</summary>
    public CharacterDocument Put(CharacterDocument c, string @event, string? target = null, string? note = null)
    {
        ValidateId(c.Id);
        if (File.Exists(PathOf(c.Id)))
            Backup(c.Id);
        var stored = c with
        {
            History = [.. c.History, new HistoryEntry { At = Stamp(), Event = @event, Target = target, Note = note }],
        };
        ModuleJson.Write(PathOf(c.Id), stored);
        return stored;
    }

    /// <summary>Moves the character to its backups (the library shows it no more; <see cref="Undo"/> restores it).</summary>
    public bool Delete(string id)
    {
        ValidateId(id);
        if (!File.Exists(PathOf(id)))
            return false;
        Backup(id);
        File.Delete(PathOf(id));
        return true;
    }

    /// <summary>The stored earlier versions of a character, oldest first.</summary>
    public List<string> Versions(string id)
    {
        ValidateId(id);
        var dir = Path.Combine(Backups, id);
        return Directory.Exists(dir) ? [.. Directory.EnumerateFiles(dir, "*.json").Order(StringComparer.Ordinal)] : [];
    }

    /// <summary>Puts back the latest earlier version (the current one, if any, is dropped from the library but kept
    /// as a backup under a <c>.undone</c> name). Returns the restored document, or null with nothing to undo.</summary>
    public CharacterDocument? Undo(string id)
    {
        var versions = Versions(id);
        if (versions.Count == 0)
            return null;
        var last = versions[^1];
        if (File.Exists(PathOf(id)))
            File.Move(PathOf(id), Path.Combine(Backups, id, Path.GetFileNameWithoutExtension(last) + ".undone"));
        File.Move(last, PathOf(id));
        return Read(PathOf(id));
    }

    public IEnumerable<PartyDocument> ListParties() =>
        Directory.Exists(Parties) ? Directory.EnumerateFiles(Parties, "*.json").Select(ReadParty) : [];

    /// <summary>Writes a party file with full copies of the members (for sharing).</summary>
    public string SaveParty(string name, IEnumerable<CharacterDocument> members)
    {
        var path = Path.Combine(Parties, SafeName(name) + ".json");
        ModuleJson.Write(path, new PartyDocument { Name = name, Members = [.. members] });
        return path;
    }

    public static PartyDocument ReadParty(string path)
    {
        var p = ModuleJson.Read<PartyDocument>(path);
        if (p.Format != PartyDocument.CurrentFormat)
            throw new FormatException($"{path}: format {p.Format}, expected {PartyDocument.CurrentFormat}");
        return p;
    }

    /// <summary>Adds a party file's members to the library; a member whose id is taken by a different character gets
    /// a new id. Returns the stored documents.</summary>
    public List<CharacterDocument> ImportParty(PartyDocument party, string source) =>
        [.. party.Members.Select(m => Put(Get(m.Id) is null || Get(m.Id)!.Name == m.Name ? m : m with { Id = Guid.NewGuid().ToString() },
            "import", PartyDocument.CurrentFormat, $"party {party.Name} from {source}"))];

    public static CharacterDocument Read(string path)
    {
        var c = ModuleJson.Read<CharacterDocument>(path);
        if (c.Format != CharacterDocument.CurrentFormat)
            throw new FormatException($"{path}: format {c.Format}, expected {CharacterDocument.CurrentFormat}");
        return c;
    }

    public static void Write(string path, CharacterDocument c) => ModuleJson.Write(path, c);

    public static string ToJson(CharacterDocument c) => JsonSerializer.Serialize(c, ModuleJson.Options);

    public static CharacterDocument FromJson(string json) =>
        JsonSerializer.Deserialize<CharacterDocument>(json, ModuleJson.Options) ?? throw new FormatException("empty JSON");

    private void Backup(string id)
    {
        var dir = Path.Combine(Backups, id);
        Directory.CreateDirectory(dir);
        var name = Now().ToString("yyyyMMdd'T'HHmmssfff", CultureInfo.InvariantCulture);
        var dest = Path.Combine(dir, name + ".json");
        for (int n = 1; File.Exists(dest); n++)
            dest = Path.Combine(dir, $"{name}-{n}.json");
        File.Copy(PathOf(id), dest);
    }

    private string Stamp() => Now().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    private string PathOf(string id) => Path.Combine(Characters, id + ".json");

    private static void ValidateId(string id)
    {
        if (id.Length == 0 || id.Any(ch => !(char.IsAsciiLetterOrDigit(ch) || ch == '-')))
            throw new ArgumentException($"bad character id '{id}'");
    }

    private static string SafeName(string name)
    {
        var s = new string([.. name.Select(ch => char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_' ? ch : '_')]);
        return s.Length > 0 ? s : "_";
    }
}

/// <summary>A shared party file (<c>goldbox-party/1</c>).</summary>
public sealed record PartyDocument
{
    public const string CurrentFormat = "goldbox-party/1";
    public string Format { get; init; } = CurrentFormat;
    public required string Name { get; init; }
    public List<CharacterDocument> Members { get; init; } = [];
}
