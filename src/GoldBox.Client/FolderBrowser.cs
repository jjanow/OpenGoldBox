using System.Security;
using System.Text;

namespace GoldBox.Client;

/// <summary>
/// The folder model behind the folder picker (<see cref="Screens.FolderPickerScreen"/>; the automap's export folder,
/// docs/automap.md "Export"): the current folder, its subfolders sorted by name (case ignored; folders whose name starts
/// with '.' are left out), the parent, entering a subfolder and making a new one. A folder that cannot be listed is
/// <see cref="Unreadable"/> with no subfolders, never an exception.
/// </summary>
public sealed class FolderBrowser
{
    /// <param name="start">Where to start (<see cref="StartFolder"/>).</param>
    /// <param name="files">The extension of the files listed too (".pdf"), or null: folders only.</param>
    public FolderBrowser(string start, string? files = null)
    {
        _files = files;
        Open(StartFolder(start));
    }

    private readonly string? _files;

    /// <summary>The names of the files with the wanted extension, sorted (empty when none is wanted).</summary>
    public IReadOnlyList<string> Files { get; private set; } = [];

    /// <summary>The folder shown (a full path).</summary>
    public string Current { get; private set; } = "";

    /// <summary>The subfolders' names, sorted (empty when <see cref="Unreadable"/>).</summary>
    public IReadOnlyList<string> Folders { get; private set; } = [];

    /// <summary>The folder could not be listed (no permission, gone, an I/O error).</summary>
    public bool Unreadable { get; private set; }

    /// <summary>The parent folder, or null at a root.</summary>
    public string? Parent => Directory.GetParent(Current)?.FullName;

    /// <summary>Shows <paramref name="path"/> (made full) and lists it.</summary>
    public void Open(string path)
    {
        Current = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)); // a root keeps its separator
        try
        {
            Folders = [.. new DirectoryInfo(Current).EnumerateDirectories()
                .Select(d => d.Name)
                .Where(n => !n.StartsWith('.'))
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ThenBy(n => n, StringComparer.Ordinal)];
            Files = _files is null ? [] : [.. new DirectoryInfo(Current).EnumerateFiles()
                .Select(f => f.Name)
                .Where(n => !n.StartsWith('.') && n.EndsWith(_files, StringComparison.OrdinalIgnoreCase))
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ThenBy(n => n, StringComparer.Ordinal)];
            Unreadable = false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
        {
            (Folders, Files) = ([], []);
            Unreadable = true;
        }
    }

    /// <summary>Lists the folder again (after a change outside).</summary>
    public void Refresh() => Open(Current);

    /// <summary>To the parent folder; false at a root.</summary>
    public bool Up()
    {
        if (Parent is not { } p)
            return false;
        Open(p);
        return true;
    }

    /// <summary>Into the subfolder <paramref name="name"/> (one of <see cref="Folders"/>).</summary>
    public void Enter(string name) => Open(Path.Combine(Current, name));

    /// <summary>
    /// Makes a new subfolder named <paramref name="baseName"/>, or <c>baseName-2</c>, <c>-3</c>… when taken, and
    /// lists the folder again; its name, or null when it could not be made.
    /// </summary>
    public string? MakeFolder(string baseName = "maps")
    {
        try
        {
            for (int i = 1; i < 1000; i++)
            {
                string name = i == 1 ? baseName : $"{baseName}-{i}";
                var path = Path.Combine(Current, name);
                if (Directory.Exists(path) || File.Exists(path))
                    continue;
                Directory.CreateDirectory(path);
                Refresh();
                return name;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
        {
        }
        return null;
    }

    /// <summary>
    /// A file can be made in <see cref="Current"/> (a probe file, opened with delete-on-close, so nothing is left).
    /// </summary>
    public bool Writable()
    {
        try
        {
            using var probe = new FileStream(Path.Combine(Current, $".goldbox-probe-{Guid.NewGuid():N}"), FileMode.CreateNew,
                FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
        {
            return false;
        }
    }

    /// <summary>
    /// Where the picker starts for <paramref name="wanted"/>: the folder itself when it exists, else its nearest
    /// existing parent, else the home folder.
    /// </summary>
    public static string StartFolder(string? wanted)
    {
        if (!string.IsNullOrWhiteSpace(wanted))
        {
            try
            {
                for (var d = new DirectoryInfo(Path.GetFullPath(wanted)); d is not null; d = d.Parent)
                    if (d.Exists)
                        return Path.TrimEndingDirectorySeparator(d.FullName);
            }
            catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException or SecurityException
                                          or NotSupportedException)
            {
            }
        }
        return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) is { Length: > 0 } home ? home : Path.GetPathRoot(Environment.CurrentDirectory) ?? "/";
    }

    /// <summary>
    /// A path as the game font shows it in <paramref name="width"/> cells: upper case, characters the font has no
    /// glyph for (above 0x7F, and ` { | } ~) as '?', and when too long its end kept after "...", cut at a folder
    /// separator when one fits (<c>.../POR-SAVES/AUTOMAP</c>).
    /// </summary>
    public static string Shorten(string path, int width)
    {
        var sb = new StringBuilder(path.Length);
        foreach (char c in path)
            sb.Append(c is >= ' ' and <= '_' || c is >= 'a' and <= 'z' ? char.ToUpperInvariant(c) : '?');
        string s = sb.ToString();
        if (s.Length <= width)
            return s;
        if (width <= 3)
            return s[^Math.Max(0, width)..];
        int keep = width - 3;
        string tail = s[^keep..];
        // Start the tail at a separator when one is in it (but not at its last character).
        int cut = tail.IndexOfAny(['/', '\\']);
        if (cut > 0 && cut < tail.Length - 1)
            tail = tail[cut..];
        return "..." + tail;
    }
}
