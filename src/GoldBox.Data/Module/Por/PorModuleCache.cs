using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace GoldBox.Data.Module.Por;

/// <summary>
/// <c>--game DIR</c> plays through a module too (docs/module-format.md section 17.4): the folder is imported once into
/// <c>&lt;cache&gt;/por-&lt;source&gt;-&lt;build&gt;</c>. The source part hashes every file of the folder (name and
/// bytes); with an Amiga folder (<c>--amiga DIR</c>) the overlay is imported too and the source part also hashes the
/// Amiga files the overlay reads (<see cref="PorAmigaArt.InputFiles"/>), so a cache without the overlay (or with another
/// one) is not reused. The build part (<see cref="BuildKey"/>) hashes <see cref="PorImporter.ImporterName"/> and the
/// module version ids of the built <c>GoldBox.Core</c> and <c>GoldBox.Data</c> assemblies (all the code an import
/// runs), so any release whose importer or engine code differs imports again, bumped name or not (s129; until then the
/// key held the name only). The import is written to a temporary folder and renamed into place when complete; a
/// reused folder gets its write time set to now.
/// <para>
/// Old folders (<see cref="Prune"/>, run on every <see cref="Ensure"/>): entries of the same source made by another
/// build, the one pre-s129 folder of that source (<c>por-&lt;16 hex&gt;</c>, the old key: name + files) and abandoned
/// temporary folders are removed once no run has used them for <see cref="PruneAfter"/> (a Client of another build may
/// still be playing from one). Only directories directly in the cache root whose names this class makes, never a link,
/// never the folder in use, and a module folder only with its manifest inside; each is renamed to a tombstone first, so a
/// delete that stops midway never leaves a gutted module under a reusable name. Other games' folders, other sources and
/// anything else in the cache root are left alone. Nothing the player writes lives here: saves, settings and automap
/// exports go to the saves and settings folders (the module's <c>saves/</c> holds the game's shipped saves, only read).
/// </para>
/// <para>
/// A Curse of the Azure Bonds folder (<see cref="Games.GameDetector"/>) is imported the same way by
/// <see cref="Cotab.CotabImporter"/> into <c>cotab-&lt;source&gt;-&lt;build&gt;</c>; with an Amiga folder the source part
/// hashes the Amiga files that import reads (<see cref="Cotab.CotabAmigaArtImport.InputFiles"/> and the sound's
/// <see cref="Cotab.CotabAmigaSoundImport.InputFiles"/>). Its prune touches only <c>cotab-</c> folders (PLAN step 1 G9).
/// </para>
/// <para>
/// A Secret of the Silver Blades folder is imported by <see cref="Sotsb.SotsbImporter"/> into
/// <c>sotsb-&lt;source&gt;-&lt;build&gt;</c>, keyed by every file of the folder as Curse's and, with SotSB's Amiga folder,
/// the art libraries its import reads (s160, docs/re/sotsb-amiga-art.md); its prune touches only <c>sotsb-</c> folders
/// (PLAN step 2 G6).
/// </para>
/// </summary>
public static class PorModuleCache
{
    private const string Prefix = "por-";
    private const string CotabPrefix = "cotab-";
    private const string SotsbPrefix = "sotsb-";
    private const string CokPrefix = "cok-";
    private const string DkkPrefix = "dkk-";
    private const string DqkPrefix = "dqk-";
    private const string GtsfPrefix = "gtsf-";
    private const string TempPrefix = ".import-";
    private const string TombstonePrefix = ".old-";

    /// <summary>How long an old build's folder of the same source, or a temporary folder, is kept after its last use.</summary>
    public static readonly TimeSpan PruneAfter = TimeSpan.FromDays(1);

    private static readonly Lazy<string> Build = new(() => BuildId(PorImporter.ImporterName,
        [typeof(GoldBox.Core.Ecl.EclVm).Assembly.ManifestModule.ModuleVersionId, typeof(PorImporter).Assembly.ManifestModule.ModuleVersionId]));

    /// <summary>
    /// This build's part of the key (12 hex digits): the importer's name and the module version ids of <c>GoldBox.Core</c>
    /// and <c>GoldBox.Data</c>. The ids come from the (deterministic) compiler, so they are the same for one build on
    /// every machine and need no file on disk (a single-file publish has none); any change to the code, or the version
    /// and git commit the SDK stamps into the assemblies, gives new ids (so each release, and each commit of a developer
    /// build, imports once again).
    /// </summary>
    public static string BuildKey => Build.Value;

    /// <summary>The build part of the key for <paramref name="importerName"/> and the assemblies' module version ids.</summary>
    public static string BuildId(string importerName, IEnumerable<Guid> moduleVersionIds)
    {
        using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        h.AppendData(System.Text.Encoding.UTF8.GetBytes(importerName + "\n"));
        foreach (var id in moduleVersionIds)
            h.AppendData(id.ToByteArray());
        return Convert.ToHexStringLower(h.GetHashAndReset())[..12];
    }

    /// <summary>The cached module for <paramref name="gameDir"/> (plus the Amiga overlay from <paramref name="amigaDir"/>), importing it first when needed; returns its folder.</summary>
    /// <param name="warn">Called with each problem an import of this run found (missing files); never for a module already in the cache.</param>
    public static string Ensure(string gameDir, string cacheRoot, string? amigaDir = null, Action<string>? warn = null)
    {
        var (cotab, sotsb, cok, dkk, source, legacy, prefix, target) = Target(gameDir, cacheRoot, amigaDir);
        if (File.Exists(Path.Combine(target, ModuleManifest.FileName)))
        {
            try
            {
                Directory.SetLastWriteTimeUtc(target, DateTime.UtcNow);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
        else
        {
            Directory.CreateDirectory(cacheRoot);
            var temp = Path.Combine(cacheRoot, $"{TempPrefix}{Guid.NewGuid():N}");
            var report = cotab ? Cotab.CotabImporter.Import(gameDir, temp, amigaDir)
                : sotsb ? Sotsb.SotsbImporter.Import(gameDir, temp, amigaDir)
                : dkk ? Dkk.DkkImporter.Import(gameDir, temp, amigaDir)
                : cok ? Cok.CokImporter.Import(gameDir, temp, amigaDir)
                : prefix == DqkPrefix ? Module.Dqk.DqkImporter.Import(gameDir, temp) // no Amiga part
                : prefix == GtsfPrefix ? Module.Gtsf.GtsfImporter.Import(gameDir, temp, amigaDir)
                : PorImporter.Import(gameDir, temp, amigaDir);
            foreach (var warning in report.Warnings)
            {
                Console.Error.WriteLine($"{gameDir}: {warning}");
                warn?.Invoke(warning);
            }
            try
            {
                Directory.Move(temp, target);
            }
            catch (IOException) when (File.Exists(Path.Combine(target, ModuleManifest.FileName)))
            {
                // Another run imported the same folder meanwhile; its copy is used (the temporary one stays, and a
                // later prune removes it).
            }
        }
        Prune(cacheRoot, source, legacy, Path.GetFileName(target), DateTime.UtcNow, PruneAfter, prefix);
        return target;
    }

    /// <summary>The game's kind, the source keys, the folder name prefix and the cache folder of this build for a game folder.</summary>
    private static (bool Cotab, bool Sotsb, bool Cok, bool Dkk, string Source, string? Legacy, string Prefix, string Target) Target(
        string gameDir, string cacheRoot, string? amigaDir)
    {
        bool cotab = IsCotab(gameDir), sotsb = !cotab && IsSotsb(gameDir), cok = !cotab && !sotsb && IsCok(gameDir), dkk = IsDkk(gameDir), dqk = IsDqk(gameDir), gtsf = IsGtsf(gameDir);
        var (source, legacy) = cotab ? (CotabSourceKey(gameDir, amigaDir), null)
            : sotsb ? (SotsbSourceKey(gameDir, amigaDir), null)
            : cok ? (CokSourceKey(gameDir, amigaDir), null)
            : dkk ? (DkkSourceKey(gameDir, amigaDir), null)
            : dqk ? (DqkSourceKey(gameDir), null)
            : gtsf ? (FolderKey("gtsf", gameDir, amigaDir is null ? null : [.. Module.Gtsf.GtsfAmigaArtImport.InputFiles(amigaDir),
                .. Module.Gtsf.GtsfAmigaSoundImport.InputFiles.Select(n => Cotab.CotabAmigaSoundImport.Find(amigaDir, n)).OfType<string>()]), null)
            : SourceKeys(gameDir, amigaDir);
        var prefix = cotab ? CotabPrefix : sotsb ? SotsbPrefix : cok ? CokPrefix : dkk ? DkkPrefix : dqk ? DqkPrefix : gtsf ? GtsfPrefix : Prefix;
        return (cotab, sotsb, cok, dkk, source, legacy, prefix, Path.Combine(cacheRoot, prefix + source + "-" + BuildKey));
    }

    /// <summary>
    /// The cached module of this build for <paramref name="gameDir"/> (with the overlay from <paramref name="amigaDir"/>)
    /// when it was imported already, else null. Unlike <see cref="Ensure"/> it never imports, prunes or touches a folder
    /// (the main menu's title pictures, backlog step 17); null too when the files cannot be read.
    /// </summary>
    public static string? Find(string gameDir, string cacheRoot, string? amigaDir = null)
    {
        if (!Directory.Exists(gameDir) || !Directory.Exists(cacheRoot))
            return null;
        string target;
        try
        {
            target = Target(gameDir, cacheRoot, amigaDir).Target;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null; // files that cannot be read (an Amiga folder without the disks' files): never imported so
        }
        return File.Exists(Path.Combine(target, ModuleManifest.FileName)) ? target : null;
    }

    /// <summary>True when <paramref name="gameDir"/> is Curse of the Azure Bonds' DOS folder (<see cref="Games.GameDetector"/>).</summary>
    public static bool IsCotab(string gameDir) => Games.GameDetector.Detect(gameDir).Game == Games.GameProfiles.Cotab;

    /// <summary>True when <paramref name="gameDir"/> is Secret of the Silver Blades' DOS folder (<see cref="Games.GameDetector"/>).</summary>
    public static bool IsSotsb(string gameDir) => Games.GameDetector.Detect(gameDir).Game == Games.GameProfiles.Sotsb;

    /// <summary>True when <paramref name="gameDir"/> is Champions of Krynn's DOS folder (<see cref="Games.GameDetector"/>).</summary>
    public static bool IsCok(string gameDir) => Games.GameDetector.Detect(gameDir).Game == Games.GameProfiles.Cok;

    /// <summary>True when <paramref name="gameDir"/> is Death Knights of Krynn's DOS folder (<see cref="Games.GameDetector"/>).</summary>
    public static bool IsDkk(string gameDir) => Games.GameDetector.Detect(gameDir).Game == Games.GameProfiles.Dkk;

    /// <summary>True when <paramref name="gameDir"/> is The Dark Queen of Krynn's DOS folder (<see cref="Games.GameDetector"/>).</summary>
    public static bool IsDqk(string gameDir) => Games.GameDetector.Detect(gameDir).Game == Games.GameProfiles.Dqk;

    /// <summary>True when <paramref name="gameDir"/> is Gateway to the Savage Frontier's DOS folder (<see cref="Games.GameDetector"/>).</summary>
    public static bool IsGtsf(string gameDir) => Games.GameDetector.Detect(gameDir).Game == Games.GameProfiles.Gtsf;

    /// <summary>A Death Knights folder's source key (16 hex digits), made as <see cref="CokSourceKey"/>.</summary>
    public static string DkkSourceKey(string gameDir, string? amigaDir = null)
    {
        using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        h.AppendData("dkk\n"u8);
        foreach (var f in Directory.EnumerateFiles(gameDir).Order(StringComparer.Ordinal))
        {
            h.AppendData(System.Text.Encoding.UTF8.GetBytes(Path.GetFileName(f).ToUpperInvariant() + "\n"));
            h.AppendData(File.ReadAllBytes(f));
        }
        if (amigaDir is not null)
        {
            h.AppendData("--amiga\n"u8);
            foreach (var f in Dkk.DkkAmigaArtImport.InputFiles(amigaDir))
            {
                h.AppendData(System.Text.Encoding.UTF8.GetBytes("amiga/" + Path.GetFileName(f).ToLowerInvariant() + "\n"));
                h.AppendData(File.ReadAllBytes(f));
            }
        }
        return Convert.ToHexStringLower(h.GetHashAndReset())[..16];
    }

    /// <summary>A Dark Queen folder's source key (16 hex digits): every file of the folder and of its DISK folders, where
    /// nearly all of the game is.</summary>
    public static string DqkSourceKey(string gameDir)
    {
        using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        h.AppendData("dqk\n"u8);
        foreach (var dir in Data.Dqk.DqkFiles.Folders(gameDir))
            foreach (var f in Directory.EnumerateFiles(dir).Order(StringComparer.Ordinal))
            {
                h.AppendData(System.Text.Encoding.UTF8.GetBytes(Path.GetRelativePath(gameDir, f).Replace('\\', '/').ToUpperInvariant() + "\n"));
                h.AppendData(File.ReadAllBytes(f));
            }
        return Convert.ToHexStringLower(h.GetHashAndReset())[..16];
    }

    private static string FolderKey(string kind, string gameDir, IReadOnlyList<string>? amigaFiles = null)
    {
        using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        h.AppendData(System.Text.Encoding.UTF8.GetBytes(kind + "\n"));
        foreach (var f in Directory.EnumerateFiles(gameDir).Order(StringComparer.Ordinal))
        {
            h.AppendData(System.Text.Encoding.UTF8.GetBytes(Path.GetFileName(f).ToUpperInvariant() + "\n"));
            h.AppendData(File.ReadAllBytes(f));
        }
        if (amigaFiles is not null)
        {
            h.AppendData("--amiga\n"u8);
            foreach (var f in amigaFiles)
            {
                h.AppendData(System.Text.Encoding.UTF8.GetBytes("amiga/" + Path.GetFileName(f).ToLowerInvariant() + "\n"));
                h.AppendData(File.ReadAllBytes(f));
            }
        }
        return Convert.ToHexStringLower(h.GetHashAndReset())[..16];
    }

    /// <summary>A CoK folder's source key (16 hex digits): every file of the folder (name and bytes), as Curse's, then with an
    /// Amiga folder the art files the import reads (<see cref="Cok.CokAmigaArtImport.InputFiles"/>).</summary>
    public static string CokSourceKey(string gameDir, string? amigaDir = null)
    {
        using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        h.AppendData("cok\n"u8);
        foreach (var f in Directory.EnumerateFiles(gameDir).Order(StringComparer.Ordinal))
        {
            h.AppendData(System.Text.Encoding.UTF8.GetBytes(Path.GetFileName(f).ToUpperInvariant() + "\n"));
            h.AppendData(File.ReadAllBytes(f));
        }
        if (amigaDir is not null)
        {
            h.AppendData("--amiga\n"u8);
            foreach (var f in Cok.CokAmigaArtImport.InputFiles(amigaDir))
            {
                h.AppendData(System.Text.Encoding.UTF8.GetBytes("amiga/" + Path.GetFileName(f).ToLowerInvariant() + "\n"));
                h.AppendData(File.ReadAllBytes(f));
            }
        }
        return Convert.ToHexStringLower(h.GetHashAndReset())[..16];
    }

    /// <summary>
    /// A SotSB folder's source key (16 hex digits): every file of the folder (name and bytes), as Curse's, then with an
    /// Amiga folder the art libraries the import reads.
    /// </summary>
    public static string SotsbSourceKey(string gameDir, string? amigaDir = null)
    {
        using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        h.AppendData("sotsb\n"u8);
        foreach (var f in Directory.EnumerateFiles(gameDir).Order(StringComparer.Ordinal))
        {
            h.AppendData(System.Text.Encoding.UTF8.GetBytes(Path.GetFileName(f).ToUpperInvariant() + "\n"));
            h.AppendData(File.ReadAllBytes(f));
        }
        if (amigaDir is not null)
        {
            h.AppendData("--amiga\n"u8);
            var files = Cotab.CotabAmigaArtImport.InputFiles(amigaDir)
                .Concat(Sotsb.SotsbAmigaSoundImport.InputFiles.Select(n => Cotab.CotabAmigaSoundImport.Find(amigaDir, n)).OfType<string>());
            foreach (var f in files)
            {
                h.AppendData(System.Text.Encoding.UTF8.GetBytes("amiga/" + Path.GetFileName(f).ToLowerInvariant() + "\n"));
                h.AppendData(File.ReadAllBytes(f));
            }
        }
        return Convert.ToHexStringLower(h.GetHashAndReset())[..16];
    }

    /// <summary>
    /// A Curse folder's source key (16 hex digits): every file of the folder (name and bytes), then with an Amiga folder
    /// the art libraries and sound files the Curse import reads.
    /// </summary>
    public static string CotabSourceKey(string gameDir, string? amigaDir = null)
    {
        using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        h.AppendData("cotab\n"u8);
        foreach (var f in Directory.EnumerateFiles(gameDir).Order(StringComparer.Ordinal))
        {
            h.AppendData(System.Text.Encoding.UTF8.GetBytes(Path.GetFileName(f).ToUpperInvariant() + "\n"));
            h.AppendData(File.ReadAllBytes(f));
        }
        if (amigaDir is not null)
        {
            h.AppendData("--amiga\n"u8);
            var files = Cotab.CotabAmigaArtImport.InputFiles(amigaDir)
                .Concat(Cotab.CotabAmigaSoundImport.InputFiles.Select(n => Cotab.CotabAmigaSoundImport.Find(amigaDir, n)).OfType<string>());
            foreach (var f in files)
            {
                h.AppendData(System.Text.Encoding.UTF8.GetBytes("amiga/" + Path.GetFileName(f).ToLowerInvariant() + "\n"));
                h.AppendData(File.ReadAllBytes(f));
            }
        }
        return Convert.ToHexStringLower(h.GetHashAndReset())[..16];
    }

    /// <summary>The cache key of a game folder, and of the Amiga files when an Amiga folder is given: source and build parts.</summary>
    public static string Key(string gameDir, string? amigaDir = null) => Key(gameDir, amigaDir, BuildKey);

    /// <summary>The cache key with another build part (<paramref name="buildKey"/>; tests).</summary>
    public static string Key(string gameDir, string? amigaDir, string buildKey) =>
        SourceKeys(gameDir, amigaDir).Source + "-" + buildKey;

    /// <summary>
    /// The source part of the key (16 hex digits: the game files, and the Amiga files when given) and the pre-s129 key
    /// of the same files (the importer's name, then the same data), read in one pass.
    /// </summary>
    public static (string Source, string Legacy) SourceKeys(string gameDir, string? amigaDir = null)
    {
        using var source = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var legacy = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        legacy.AppendData(System.Text.Encoding.UTF8.GetBytes(PorImporter.ImporterName + "\n"));
        void Add(ReadOnlySpan<byte> data)
        {
            source.AppendData(data);
            legacy.AppendData(data);
        }
        foreach (var f in Directory.EnumerateFiles(gameDir).Order(StringComparer.Ordinal))
        {
            Add(System.Text.Encoding.UTF8.GetBytes(Path.GetFileName(f).ToUpperInvariant() + "\n"));
            Add(File.ReadAllBytes(f));
        }
        if (amigaDir is not null)
        {
            Add("--amiga\n"u8);
            foreach (var f in PorAmigaArt.InputFiles(amigaDir))
            {
                Add(System.Text.Encoding.UTF8.GetBytes("amiga/" + Path.GetFileName(f).ToLowerInvariant() + "\n"));
                Add(File.ReadAllBytes(f));
            }
        }
        return (Convert.ToHexStringLower(source.GetHashAndReset())[..16], Convert.ToHexStringLower(legacy.GetHashAndReset())[..16]);
    }

    private static readonly Regex Hex16 = new("^[0-9a-f]{16}$");
    private static readonly Regex TempName = new(@"^\.import-[0-9a-f]{32}$");
    private static readonly Regex TombstoneName = new(@"^\.old-[0-9a-f]{32}$");

    /// <summary>
    /// Removes from <paramref name="cacheRoot"/> (directly in it, never below a link) what this cache made and no longer
    /// needs: the folders of source <paramref name="sourceKey"/> made by other builds (<c>por-&lt;source&gt;-&lt;12
    /// hex&gt;</c> with a manifest inside) and the pre-s129 folder <c>por-&lt;legacyKey&gt;</c> (with a manifest), when
    /// not written to for <paramref name="keepFor"/> before <paramref name="nowUtc"/>; temporary <c>.import-</c> folders
    /// as old; and tombstones left by an earlier prune. Never <paramref name="keepName"/>, never a link. Each is renamed
    /// to a tombstone, then deleted without following links. Errors are ignored (another run may be pruning, a file may
    /// be in use). Returns the number of entries removed.
    /// </summary>
    public static int Prune(string cacheRoot, string sourceKey, string? legacyKey, string keepName, DateTime nowUtc, TimeSpan keepFor,
        string prefix = Prefix)
    {
        if (!Hex16.IsMatch(sourceKey) || (legacyKey is not null && !Hex16.IsMatch(legacyKey)))
            throw new ArgumentException("source and legacy keys are 16 lower-case hex digits");
        if (prefix is not (Prefix or CotabPrefix or SotsbPrefix or CokPrefix or DkkPrefix or DqkPrefix or GtsfPrefix))
            throw new ArgumentException("prefix is por-, cotab-, sotsb-, cok-, dkk-, dqk- or gtsf-");
        var otherBuild = new Regex($"^{prefix}{sourceKey}-[0-9a-f]{{12}}$");
        var legacyName = legacyKey is null ? null : prefix + legacyKey;
        var cutoff = nowUtc - keepFor;
        var removed = 0;
        try
        {
            var root = new DirectoryInfo(cacheRoot);
            if (!root.Exists)
                return 0;
            foreach (var entry in root.EnumerateDirectories())
            {
                var name = entry.Name;
                if (name == keepName || entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                    continue;
                bool tombstone = TombstoneName.IsMatch(name);
                bool module = otherBuild.IsMatch(name) || name == legacyName;
                if (!tombstone && !module && !TempName.IsMatch(name))
                    continue;
                if (!tombstone && entry.LastWriteTimeUtc >= cutoff)
                    continue;
                if (module && !File.Exists(Path.Combine(entry.FullName, ModuleManifest.FileName)))
                    continue;
                try
                {
                    var path = entry.FullName;
                    if (!tombstone)
                    {
                        path = Path.Combine(cacheRoot, $"{TombstonePrefix}{Guid.NewGuid():N}");
                        Directory.Move(entry.FullName, path);
                    }
                    DeleteTree(new DirectoryInfo(path));
                    removed++;
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
        return removed;
    }

    /// <summary>Deletes a real directory and everything in it; a link inside is removed itself, never followed.</summary>
    private static void DeleteTree(DirectoryInfo dir)
    {
        foreach (var entry in dir.EnumerateFileSystemInfos())
        {
            if (entry is DirectoryInfo sub && !sub.Attributes.HasFlag(FileAttributes.ReparsePoint))
                DeleteTree(sub);
            else if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint) && entry is DirectoryInfo link)
                link.Delete(); // non-recursive: removes the link only
            else
                entry.Delete();
        }
        dir.Delete();
    }
}
