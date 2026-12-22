using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Por;

namespace GoldBox.Core.Tests.Support;

/// <summary>
/// Imports reused across test runs, so runs do not each leave a new module folder under <c>&lt;temp&gt;/goldbox-tests/</c>
/// (s29: ~1,200 left-behind imports filled the tmpfs's inodes). A folder is named by
/// <see cref="PorModuleCache.Key"/> (game files, Amiga files, the player cache's build part) plus <see cref="BuildKey"/>: a hash of
/// the built <c>GoldBox.Core</c> and <c>GoldBox.Data</c> assemblies (all the code an import runs), so any change to
/// the importer or to the engine code under it imports again (s128: the key had hashed <c>GoldBox.Data</c> only, and
/// the Client tests' modules none of the code), and, when <c>GOLDBOX_TEST_RUN</c> is set (tools/scripts/test_all.sh
/// sets it), that run's id, so such a run reuses nothing an earlier run made or touched. The import report is kept next to
/// the folder as <c>&lt;folder&gt;.report.json</c>. A reused folder is touched, and <see cref="Prune"/> (run once when
/// the test assembly loads) removes what no run has used for <see cref="KeepFor"/> (user decision s29; three hours since s42).
/// </summary>
public static class TestImportCache
{
    public static string Root => Path.Combine(Path.GetTempPath(), "goldbox-tests");

    private static readonly Lazy<string> AssemblyKey = new(() =>
    {
        using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var assembly in new[] { typeof(GoldBox.Core.Ecl.EclVm).Assembly, typeof(PorImporter).Assembly })
            h.AppendData(File.ReadAllBytes(assembly.Location));
        var key = Convert.ToHexStringLower(h.GetHashAndReset())[..12];
        var run = Environment.GetEnvironmentVariable(RunVariable);
        if (string.IsNullOrEmpty(run))
            return key;
        if (!System.Text.RegularExpressions.Regex.IsMatch(run, "^[0-9a-f]{1,32}$"))
            throw new InvalidOperationException($"{RunVariable} must be 1-32 lower-case hex digits, not '{run}'.");
        return key + "-" + run;
    });

    /// <summary>The environment variable naming a test run (hex) whose caches are its own.</summary>
    public const string RunVariable = "GOLDBOX_TEST_RUN";

    /// <summary>
    /// A key for this build of the engine and importer (plus the run's id when <see cref="RunVariable"/> is set): test
    /// caches use it in their folder names.
    /// </summary>
    public static string BuildKey => AssemblyKey.Value;

    /// <summary>
    /// The Client tests' module of PoR's folder <paramref name="gameDir"/> (with the Amiga overlay when given), imported
    /// once per build like <see cref="Import"/>. The Client tests use this, never <see cref="PorModuleCache.Ensure"/>'s
    /// player cache, which prunes its old builds' folders (and whose key leaves out the test run's id).
    /// </summary>
    public static string ClientModule(string gameDir, string? amigaDir = null) =>
        Import(amigaDir is null ? "client-module" : "client-amiga-module", gameDir, amigaDir).Dir;

    private static readonly JsonSerializerOptions Json = new()
    {
        PreferredObjectCreationHandling = JsonObjectCreationHandling.Populate,
        WriteIndented = true,
    };

    /// <summary>
    /// The module of <paramref name="gameDir"/> (with the Amiga overlay when given), imported once per build, by PoR's
    /// importer or by <paramref name="importer"/> (another game's: (game folder, new module folder) → report).
    /// </summary>
    public static (string Dir, PorImportReport Report) Import(string name, string gameDir, string? amigaDir = null,
        Func<string, string, PorImportReport>? importer = null)
    {
        var dir = Path.Combine(Root, $"{name}-{PorModuleCache.Key(gameDir, amigaDir)}-{BuildKey}");
        var reportFile = dir + ".report.json";
        if (File.Exists(Path.Combine(dir, ModuleManifest.FileName)) && File.Exists(reportFile)
            && JsonSerializer.Deserialize<PorImportReport>(File.ReadAllText(reportFile), Json) is { } cached)
        {
            Touch(dir);
            Touch(reportFile);
            return (dir, cached);
        }

        Directory.CreateDirectory(Root);
        var temp = Path.Combine(Root, $".import-{Guid.NewGuid():N}");
        PorImportReport report;
        try
        {
            report = importer is null ? PorImporter.Import(gameDir, temp, amigaDir) : importer(gameDir, temp);
            try
            {
                Directory.Move(temp, dir);
            }
            catch (IOException) when (File.Exists(Path.Combine(dir, ModuleManifest.FileName)))
            {
                // Another test process imported the same build meanwhile: its folder is used, ours removed below.
            }
        }
        finally
        {
            // s227: the losers of that race (and failed imports) had stayed until Prune, 1.4 GB in an afternoon.
            RemoveOwn(temp);
        }
        var tempReport = $"{reportFile}.{Guid.NewGuid():N}";
        File.WriteAllText(tempReport, JsonSerializer.Serialize(report, Json));
        File.Move(tempReport, reportFile, overwrite: true);
        return (dir, report);
    }

    private static void RemoveOwn(string temp)
    {
        try
        {
            if (Directory.Exists(temp))
                Directory.Delete(temp, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Marks a reused folder or file as used now, so <see cref="Prune"/> keeps it.</summary>
    public static void Touch(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.SetLastWriteTimeUtc(path, DateTime.UtcNow);
            else if (File.Exists(path))
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    /// <summary>
    /// How long an unused folder is kept. Three hours since s42 (was a day): every rebuild of <c>GoldBox.Data</c> imports
    /// again (~4,300 inodes for an Amiga import), and with several lanes rebuilding all day the old builds filled 70 % of
    /// the tmpfs's inodes. A run touches what it uses, so a lane's current build stays.
    /// </summary>
    public static readonly TimeSpan KeepFor = TimeSpan.FromHours(3);

    /// <summary>
    /// Removes the test folders under <see cref="Root"/> that no run has used for <see cref="KeepFor"/>: entries made by
    /// these tests only (the name patterns below), directly in <see cref="Root"/> or in the Client tests' two cache
    /// folders; never a link. Reused folders are touched on use, so a run of another build or worktree in progress keeps
    /// its own. Errors are ignored (another process may be pruning too).
    /// </summary>
    public static void Prune()
    {
        if (!Directory.Exists(Root))
            return;
        var cutoff = DateTime.UtcNow - KeepFor;
        PruneIn(Root, IsTestEntry, cutoff);
        PruneSuperseded();
        foreach (var cache in new[] { "client-module-cache", "client-amiga-cache" })
        {
            var dir = Path.Combine(Root, cache);
            if (Directory.Exists(dir) && !new DirectoryInfo(dir).Attributes.HasFlag(FileAttributes.ReparsePoint))
                PruneIn(dir, n => n.StartsWith("por-", StringComparison.Ordinal) || n.StartsWith(".import-", StringComparison.Ordinal), cutoff);
        }
    }

    // Every name the tests create under Root besides the Import() folders (ImportEntry): the scratch folders of
    // TestTemp.Create (prefix + guid), the tests' own guid folders (prefix [+ tag] + guid; s210: these were missing and
    // 822 old folders, 4.2 GB, piled up), the import / release work folders and the reports. Exact patterns only: a new
    // prefix + guid folder goes through TestTemp.Create / Track and its prefix goes here.
    private static readonly System.Text.RegularExpressions.Regex TestEntry = new(
        @"^(\.import-|\.release-|test-|rules-|sotsb-sound-empty-|sotsb-sound-|setup-|update-|picker-|detect-|automap-|sotsb-savebook-|cotab-menu-save-|amiga-export-|"
        + @"por-release-|"
        + @"pod-save-|pod-camp-load-|pod-chars-|pod-roster-|pod-create-|podprog-|podsnd-|podfileops-|mainmenu-|"
        + @"(?:pod-secret|podend|podw2)-[a-z]+(?:-[a-z]+)?-)[0-9a-f-]+(\.report\.json(\.[0-9a-f]+)?)?$");

    /// <summary>How long a folder of an older build of the same game files is kept once a newer build's exists.</summary>
    public static readonly TimeSpan KeepSupersededFor = TimeSpan.FromMinutes(30);

    // An Import() folder or its report, by its shape: any name + game key + importer build + build key [+ run]. No list of
    // names (s227: cok-module was missing from it, so CoK's old imports were never pruned).
    private static readonly System.Text.RegularExpressions.Regex ImportEntry = new(
        @"^(?<name>[a-z]+(?:-[a-z]+)*)-(?<game>[0-9a-f]{16})-[0-9a-f]{12}-(?<build>[0-9a-f]{12})(?<run>-[0-9a-f]+)?(?<report>\.report\.json(?:\.[0-9a-f]+)?)?$");

    /// <summary>
    /// A rebuild imports ~4,300 files again under a new <see cref="BuildKey"/>. When another build's folder of the same
    /// name and game key exists that is newer than a folder at hand, the older one is removed once it has been unused for
    /// <see cref="KeepSupersededFor"/> (shorter than <see cref="KeepFor"/>). A run in progress touches its own folder, so it
    /// stays; this build's folders are never removed.
    /// </summary>
    private static void PruneSuperseded()
    {
        var cutoff = DateTime.UtcNow - KeepSupersededFor;
        var newest = new Dictionary<string, DateTime>();
        var entries = new List<(FileSystemInfo Info, string Group, string Build)>();
        foreach (var info in new DirectoryInfo(Root).EnumerateFileSystemInfos())
        {
            var m = ImportEntry.Match(info.Name);
            if (!m.Success || info.Attributes.HasFlag(FileAttributes.ReparsePoint))
                continue;
            var group = m.Groups["name"].Value + "-" + m.Groups["game"].Value + m.Groups["run"].Value;
            entries.Add((info, group, m.Groups["build"].Value));
            if (!m.Groups["report"].Success && (!newest.TryGetValue(group, out var t) || info.LastWriteTimeUtc > t))
                newest[group] = info.LastWriteTimeUtc;
        }
        foreach (var (info, group, build) in entries)
        {
            if (BuildKey.StartsWith(build, StringComparison.Ordinal) || info.LastWriteTimeUtc >= cutoff
                || !newest.TryGetValue(group, out var latest) || latest <= info.LastWriteTimeUtc)
                continue;
            try
            {
                if (info is DirectoryInfo d)
                    d.Delete(recursive: true);
                else
                    info.Delete();
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    internal static bool IsTestEntry(string name) => TestEntry.IsMatch(name) || ImportEntry.IsMatch(name);

    private static void PruneIn(string parent, Func<string, bool> ours, DateTime cutoff)
    {
        foreach (var info in new DirectoryInfo(parent).EnumerateFileSystemInfos())
        {
            if (!ours(info.Name) || info.Attributes.HasFlag(FileAttributes.ReparsePoint) || info.LastWriteTimeUtc >= cutoff)
                continue;
            try
            {
                if (info is DirectoryInfo d)
                    d.Delete(recursive: true);
                else
                    info.Delete();
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}

/// <summary>
/// Scratch folders of single tests, under <see cref="TestImportCache.Root"/>: <see cref="Create"/> makes one (name =
/// prefix + guid, a name <see cref="TestImportCache.Prune"/> knows) and every folder made or <see cref="Track"/>ed is
/// removed when the test process exits, so a test needs no teardown of its own (user rule, 2026-12-10: /tmp is a shared
/// RAM tmpfs; code that makes temp files removes them itself). A killed run leaves them for Prune.
/// </summary>
public static class TestTemp
{
    private static readonly List<string> Folders = [];

    static TestTemp() => AppDomain.CurrentDomain.ProcessExit += (_, _) => RemoveAll();

    /// <summary>A new folder <c>Root/&lt;prefix&gt;&lt;guid&gt;</c> (prefix e.g. <c>"test-"</c>), removed at exit.</summary>
    public static string Create(string prefix, string guidFormat = "N")
    {
        var d = Track(Path.Combine(TestImportCache.Root, prefix + Guid.NewGuid().ToString(guidFormat)));
        Directory.CreateDirectory(d);
        return d;
    }

    /// <summary>Registers a folder a test (or the code under test) makes itself, to be removed at exit.</summary>
    public static string Track(string path)
    {
        lock (Folders)
            Folders.Add(path);
        return path;
    }

    private static void RemoveAll()
    {
        string[] all;
        lock (Folders)
            all = [.. Folders];
        foreach (var d in all)
        {
            try
            {
                if (Directory.Exists(d) && !new DirectoryInfo(d).Attributes.HasFlag(FileAttributes.ReparsePoint))
                    Directory.Delete(d, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}

/// <summary>Prunes the old test folders once, when the test assembly loads (<see cref="TestImportCache.Prune"/>).</summary>
internal static class TestFolderPruning
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void Run() => TestImportCache.Prune();
}
