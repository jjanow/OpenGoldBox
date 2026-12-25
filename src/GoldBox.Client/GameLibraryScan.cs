using GoldBox.Data.Games;

namespace GoldBox.Client;

/// <summary>A game found by <see cref="GameLibraryScan.Scan"/>: its id, title and folder; Amiga disks or the DOS game.</summary>
public sealed record FoundGame(string Id, string Title, string Folder, bool Amiga, string? Release = null);

/// <summary>What <see cref="GameLibraryScan.Scan"/> found: the games, the Gold Box folders it could not match (folder,
/// why), and whether it stopped at its folder limit.</summary>
public sealed record LibraryScanResult(IReadOnlyList<FoundGame> Found, IReadOnlyList<(string Folder, string Why)> NotMatched,
    bool Truncated);

/// <summary>
/// ADD A GAME's scan (backlog step 17): the folder the player picked and the folders under it, so one GOG or
/// <c>~/games</c> folder sets up every game in it. A DOS game folder is told by <see cref="GameDetector"/>; Amiga disks
/// by the checks the AMIGA FOLDER row uses (<see cref="AmigaGame"/>). Breadth first, at most <see cref="MaxDepth"/>
/// folders deep and <see cref="MaxFolders"/> folders; links, hidden and unreadable folders are skipped. Nothing is
/// written.
/// </summary>
public static class GameLibraryScan
{
    public const int MaxDepth = 4;
    public const int MaxFolders = 20000;

    /// <summary>The Amiga programs whose folders are tried as Amiga disks (any case).</summary>
    private static readonly string[] AmigaPrograms = ["program", "Curse", "Secret", "Pools of Darkness", "game", "GateWay"];

    /// <summary>The id of the game whose unpacked Amiga disks <paramref name="dir"/> holds (SotSB, Curse, PoD, CoK, DKoK, Gateway, PoR are tried
    /// in that order, as their checks look for their own programs), or null.</summary>
    public static string? AmigaGame(string dir)
    {
        if (!Directory.Exists(dir))
            return null;
        if (SettingToggle.LooksLikeSotsbAmiga(dir) is null)
            return GameProfiles.Sotsb.Id;
        if (SettingToggle.LooksLikeCotabAmiga(dir) is null)
            return GameProfiles.Cotab.Id;
        if (SettingToggle.LooksLikePodAmiga(dir) is null)
            return GameProfiles.Pod.Id;
        if (SettingToggle.LooksLikeCokAmiga(dir) is null)
            return GameProfiles.Cok.Id;
        if (SettingToggle.LooksLikeDkkAmiga(dir) is null)
            return GameProfiles.Dkk.Id;
        if (SettingToggle.LooksLikeGtsfAmiga(dir) is null)
            return GameProfiles.Gtsf.Id;
        try
        {
            Data.Module.Por.PorAmigaArt.Locate(dir);
            return GameProfiles.Por.Id;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return null;
        }
    }

    /// <summary>A folder that goes away or fails while it is looked at is no game: the scan goes on.</summary>
    private static bool IsDarkQueen(string dir)
    {
        try
        {
            return Data.Dqk.DqkFiles.IsGame(dir);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return false;
        }
    }

    public static LibraryScanResult Scan(string root, CancellationToken cancel = default)
    {
        var found = new List<FoundGame>();
        var notMatched = new List<(string, string)>();
        var amigaTried = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<(string Dir, int Depth)>();
        root = Path.GetFullPath(root);
        queue.Enqueue((root, 0));
        int seen = 0;
        bool truncated = false;
        var options = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System,
            MatchCasing = MatchCasing.CaseInsensitive,
        };
        while (queue.Count > 0)
        {
            cancel.ThrowIfCancellationRequested();
            var (dir, depth) = queue.Dequeue();
            if (++seen > MaxFolders)
            {
                truncated = true;
                break;
            }
            string[] files, subdirs;
            try
            {
                files = Directory.GetFiles(dir, "*", options).Select(f => Path.GetFileName(f)).ToArray();
                subdirs = Directory.GetDirectories(dir, "*", options);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                continue;
            }
            if (KrynnAmigaSet(dir, files, subdirs) is { } krynn)
            {
                // Its disks hold ECL1.DAX and ECL2.DAX: they are not looked at as DOS folders.
                if (krynn.Importable)
                    found.Add(new FoundGame(krynn.Id, krynn.Title, dir, Amiga: true));
                else
                    notMatched.Add((dir, $"{krynn.Title}: not playable yet")); // as its DOS folder below
                subdirs = [.. subdirs.Where(s => !HasAmigaArt(s, options))];
            }
            else if (files.Any(IsEclDax) || IsDarkQueen(dir)) // the Dark Queen has libraries in DISK1-3, no DAX
            {
                var d = GameDetector.Detect(dir);
                if (d.Game is { Importable: true } g)
                    found.Add(new FoundGame(g.Id, g.Title, dir, Amiga: false, d.Release));
                else if (d.Game is { } notYet)
                    notMatched.Add((dir, $"{notYet.Title}: not playable yet")); // known, not hosted yet (none since the Dark Queen, s239)
                else
                    notMatched.Add((dir, d.Reason));
            }
            else if (files.Any(f => AmigaPrograms.Any(p => f.Equals(p, StringComparison.OrdinalIgnoreCase))))
            {
                // The disks may be one folder or a folder of disk folders (xdftool's a/ and b/): the folder above the
                // program's is the set when it passes and holds no other Amiga program and no DOS game (else it is a
                // folder of games); otherwise the program's own folder when it passes.
                string? parent = Path.GetDirectoryName(dir);
                string? set = parent is not null && parent.StartsWith(root, StringComparison.Ordinal) && SetFolder(parent)
                              && AmigaGame(parent) is not null ? parent
                    : AmigaGame(dir) is not null ? dir : null;
                if (set is not null && amigaTried.Add(set))
                    found.Add(new FoundGame(AmigaGame(set)!, GameProfiles.ById(AmigaGame(set))!.Title, set, Amiga: true));
            }
            if (depth < MaxDepth)
                foreach (var s in subdirs.Order(StringComparer.Ordinal))
                    if (!Path.GetFileName(s).StartsWith('.'))
                        queue.Enqueue((s, depth + 1));
        }
        return new LibraryScanResult(found, notMatched, truncated);
    }

    /// <summary>The report's first line, over the games found.</summary>
    internal const string FoundLine = "FOUND:";

    /// <summary>
    /// Puts a scan's games into the library: for each game id the first DOS folder found (the shallowest) and the
    /// first Amiga folder. Folders already set are replaced, as the player chose this folder. Returns the report lines
    /// (upper case, for the menu): FOUND: and a line per game found (DOS, AMIGA or both), a second copy (not used), the
    /// folders not matched.
    /// </summary>
    public static List<string> Apply(LibraryScanResult scan, ClientSettings settings)
    {
        var lines = new List<string>();
        var dosDone = new HashSet<string>(StringComparer.Ordinal);
        var amigaDone = new HashSet<string>(StringComparer.Ordinal);
        var extra = new List<string>();
        foreach (var f in scan.Found)
        {
            var done = f.Amiga ? amigaDone : dosDone;
            if (!done.Add(f.Id))
            {
                extra.Add("ALSO FOUND, NOT USED: " + f.Title.ToUpperInvariant() + (f.Amiga ? " (AMIGA)" : ""));
                continue;
            }
            var e = settings.Entry(f.Id);
            if (f.Amiga)
                e.AmigaFolder = f.Folder;
            else
                e.Folder = f.Folder;
        }
        // One line per game: its title and what was found of it.
        foreach (var g in GameProfiles.All)
        {
            bool dos = dosDone.Contains(g.Id), amiga = amigaDone.Contains(g.Id);
            if (dos || amiga)
                lines.Add(g.Title.ToUpperInvariant() + (dos && amiga ? " (DOS+AMIGA)" : dos ? " (DOS)" : " (AMIGA)"));
        }
        if (lines.Count > 0)
            lines.Insert(0, FoundLine);
        lines.AddRange(extra);
        foreach (var (folder, _) in scan.NotMatched)
            lines.Add("NOT MATCHED: " + FolderBrowser.Shorten(folder, 24));
        if (scan.Truncated)
            lines.Add($"STOPPED AFTER {MaxFolders} FOLDERS: PICK A NARROWER ONE");
        if (lines.Count == 0)
            lines.Add("NO GOLD BOX GAME FOUND THERE");
        return lines;
    }

    /// <summary>Whether <paramref name="dir"/> holds one Amiga program (any case, three folders deep) and no DOS game
    /// script (ECL1.DAX …): a set of disk folders, not a folder of games.</summary>
    private static bool SetFolder(string dir)
    {
        try
        {
            var names = Directory.EnumerateFiles(dir, "*", new EnumerationOptions
            {
                RecurseSubdirectories = true, MaxRecursionDepth = 3, IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
            }).Select(Path.GetFileName).ToList();
            return names.Count(n => AmigaPrograms.Any(p => p.Equals(n, StringComparison.OrdinalIgnoreCase))) == 1
                   && !names.Any(n => n is not null && IsEclDax(n));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return false;
        }
    }

    /// <summary>Champions' or Death Knights of Krynn's Amiga disks: one folder, or a folder of the disks' folders (both programs are
    /// <c>game</c>, a name too common to look for on its own); null: neither.</summary>
    private static GameProfile? KrynnAmigaSet(string dir, string[] files, string[] subdirs) =>
        !files.Contains("game", StringComparer.OrdinalIgnoreCase) && !subdirs.Any(s => File.Exists(Path.Combine(s, "game"))) ? null
        : SettingToggle.LooksLikeCokAmiga(dir) is null ? GameProfiles.Cok
        : SettingToggle.LooksLikeDkkAmiga(dir) is null ? GameProfiles.Dkk : null;

    private static bool HasAmigaArt(string dir, EnumerationOptions options)
    {
        try
        {
            return Directory.EnumerateFiles(dir, "*.DAA", options).Any();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return false;
        }
    }

    private static bool IsEclDax(string f) =>
        f.Length == "ECL1.DAX".Length && f.StartsWith("ECL", StringComparison.OrdinalIgnoreCase)
        && f.EndsWith(".DAX", StringComparison.OrdinalIgnoreCase) && char.IsAsciiDigit(f[3]);
}
