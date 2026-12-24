using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// The player's module cache (<see cref="PorModuleCache"/>): the key's build part and the pruning of old folders, on
/// made-up folders (no game data needed).
/// </summary>
public class PorModuleCacheTests
{
    private static string NewRoot()
    {
        var root = Path.Combine(TestImportCache.Root, $"test-{Guid.NewGuid()}");
        Directory.CreateDirectory(root);
        return root;
    }

    private static string FakeGame(string root, string text)
    {
        var dir = Path.Combine(root, "game");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "ECL1.DAX"), text);
        File.WriteAllText(Path.Combine(dir, "GAME.OVR"), "program");
        return dir;
    }

    /// <summary>Nearly all of the Dark Queen is in her DISK folders: another library there is another import (s239: the key read the
    /// top folder only, so a repaired copy kept the broken import).</summary>
    [Fact]
    public void The_dark_queens_key_reads_her_disk_folders()
    {
        var root = NewRoot();
        try
        {
            var disk = Directory.CreateDirectory(Path.Combine(root, "game", "DISK2")).FullName;
            var game = Path.GetDirectoryName(disk)!;
            File.WriteAllText(Path.Combine(game, "DQK.EXE"), "program");
            File.WriteAllText(Path.Combine(disk, "MONCHA.GLB"), "one");
            var before = PorModuleCache.DqkSourceKey(game);
            Assert.Equal(before, PorModuleCache.DqkSourceKey(game));
            File.WriteAllText(Path.Combine(disk, "MONCHA.GLB"), "two");
            Assert.NotEqual(before, PorModuleCache.DqkSourceKey(game));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void The_key_changes_with_the_build_and_only_with_it()
    {
        var root = NewRoot();
        try
        {
            var game = FakeGame(root, "one");
            string a = new('a', 12), b = new('b', 12);
            Assert.Equal(PorModuleCache.Key(game, null, a), PorModuleCache.Key(game, null, a));
            Assert.NotEqual(PorModuleCache.Key(game, null, a), PorModuleCache.Key(game, null, b));
            Assert.Equal(PorModuleCache.SourceKeys(game).Source + "-" + PorModuleCache.BuildKey, PorModuleCache.Key(game));
            Assert.Equal(PorModuleCache.Key(game), PorModuleCache.Key(game));
            // The legacy key (pre-s129: importer name + files) differs from the source part, which holds no name.
            Assert.NotEqual(PorModuleCache.SourceKeys(game).Source, PorModuleCache.SourceKeys(game).Legacy);

            // The build part: the importer's name and every module version id count, and nothing else.
            Guid core = Guid.NewGuid(), data = Guid.NewGuid();
            var build = PorModuleCache.BuildId("GoldBox.Importer 1", [core, data]);
            Assert.Matches("^[0-9a-f]{12}$", build);
            Assert.Equal(build, PorModuleCache.BuildId("GoldBox.Importer 1", [core, data]));
            Assert.NotEqual(build, PorModuleCache.BuildId("GoldBox.Importer 2", [core, data]));
            Assert.NotEqual(build, PorModuleCache.BuildId("GoldBox.Importer 1", [core, Guid.NewGuid()]));
            Assert.NotEqual(build, PorModuleCache.BuildId("GoldBox.Importer 1", [Guid.NewGuid(), data]));
            Assert.Matches("^[0-9a-f]{12}$", PorModuleCache.BuildKey);

            // A changed game file changes the source part.
            var before = PorModuleCache.SourceKeys(game);
            File.WriteAllText(Path.Combine(game, "ECL1.DAX"), "two");
            Assert.NotEqual(before.Source, PorModuleCache.SourceKeys(game).Source);
            Assert.NotEqual(before.Legacy, PorModuleCache.SourceKeys(game).Legacy);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void A_curse_folder_has_its_own_key_and_prune()
    {
        var root = NewRoot();
        try
        {
            var game = FakeGame(root, "one");
            Assert.False(PorModuleCache.IsCotab(game));
            File.WriteAllText(Path.Combine(game, "START.EXE"), "... CURSE.CFG ...");
            Assert.True(PorModuleCache.IsCotab(game));
            var key = PorModuleCache.CotabSourceKey(game);
            Assert.Matches("^[0-9a-f]{16}$", key);
            Assert.NotEqual(PorModuleCache.SourceKeys(game).Source, key);
            File.WriteAllText(Path.Combine(game, "ECL1.DAX"), "two");
            Assert.NotEqual(key, PorModuleCache.CotabSourceKey(game));

            // A Curse prune removes only cotab- folders of its source; PoR's of the same key stay.
            var cache = Path.Combine(root, "cache");
            Directory.CreateDirectory(cache);
            var old = DateTime.UtcNow - TimeSpan.FromDays(3);
            var src = new string('c', 16);
            var cotabOld = Module(cache, $"cotab-{src}-{new string('1', 12)}", old);
            var porOld = Module(cache, $"por-{src}-{new string('1', 12)}", old);
            var keep = $"cotab-{src}-{new string('2', 12)}";
            Module(cache, keep, old);
            Assert.Equal(1, PorModuleCache.Prune(cache, src, null, keep, DateTime.UtcNow, TimeSpan.FromDays(1), "cotab-"));
            Assert.False(Directory.Exists(cotabOld));
            Assert.True(Directory.Exists(porOld));
            Assert.True(Directory.Exists(Path.Combine(cache, keep)));
            Assert.Throws<ArgumentException>(() => PorModuleCache.Prune(cache, src, null, keep, DateTime.UtcNow, TimeSpan.FromDays(1), "x-"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [CotabFact]
    public void A_curse_folder_is_imported_into_the_cache()
    {
        var root = NewRoot();
        try
        {
            var dir = PorModuleCache.Ensure(CotabData.Dir!, root);
            Assert.StartsWith("cotab-" + PorModuleCache.CotabSourceKey(CotabData.Dir!) + "-", Path.GetFileName(dir));
            Assert.Equal(GoldBox.Data.Games.GameProfiles.Cotab, GameModule.Open(dir).Game);
            Assert.Equal(dir, PorModuleCache.Ensure(CotabData.Dir!, root)); // reused, not imported again
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void A_sotsb_prune_touches_only_sotsb_folders()
    {
        var root = NewRoot();
        try
        {
            var cache = Path.Combine(root, "cache");
            Directory.CreateDirectory(cache);
            var old = DateTime.UtcNow - TimeSpan.FromDays(3);
            var src = new string('d', 16);
            var sotsbOld = Module(cache, $"sotsb-{src}-{new string('1', 12)}", old);
            var cotabOld = Module(cache, $"cotab-{src}-{new string('1', 12)}", old);
            var keep = $"sotsb-{src}-{new string('2', 12)}";
            Module(cache, keep, old);
            Assert.Equal(1, PorModuleCache.Prune(cache, src, null, keep, DateTime.UtcNow, TimeSpan.FromDays(1), "sotsb-"));
            Assert.False(Directory.Exists(sotsbOld));
            Assert.True(Directory.Exists(cotabOld));
            Assert.True(Directory.Exists(Path.Combine(cache, keep)));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [SotsbFact]
    public void A_sotsb_folder_is_imported_into_the_cache()
    {
        var root = NewRoot();
        try
        {
            Assert.True(PorModuleCache.IsSotsb(SotsbData.Dir!));
            Assert.False(PorModuleCache.IsCotab(SotsbData.Dir!));
            var key = PorModuleCache.SotsbSourceKey(SotsbData.Dir!);
            Assert.NotEqual(PorModuleCache.CotabSourceKey(SotsbData.Dir!), key);
            var dir = PorModuleCache.Ensure(SotsbData.Dir!, root);
            Assert.StartsWith("sotsb-" + key + "-", Path.GetFileName(dir));
            Assert.Equal(GoldBox.Data.Games.GameProfiles.Sotsb, GameModule.OpenContent(dir).Game);
            Assert.Equal(dir, PorModuleCache.Ensure(SotsbData.Dir!, root)); // reused, not imported again
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string Module(string root, string name, DateTime written, bool manifest = true)
    {
        var dir = Path.Combine(root, name);
        Directory.CreateDirectory(Path.Combine(dir, "art"));
        File.WriteAllText(Path.Combine(dir, "art", "x.png"), "x");
        if (manifest)
            File.WriteAllText(Path.Combine(dir, ModuleManifest.FileName), "{}");
        Directory.SetLastWriteTimeUtc(dir, written);
        return dir;
    }

    [Fact]
    public void Pruning_removes_old_builds_of_the_same_source_and_nothing_else()
    {
        var root = NewRoot();
        try
        {
            var cache = Path.Combine(root, "cache");
            var outside = Path.Combine(root, "outside");
            Directory.CreateDirectory(outside);
            File.WriteAllText(Path.Combine(outside, "keep.txt"), "player's");
            File.WriteAllText(Path.Combine(outside, ModuleManifest.FileName), "{}");

            var now = new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);
            var old = now - TimeSpan.FromDays(3);
            var recent = now - TimeSpan.FromHours(2);
            string src = "0123456789abcdef", other = "fedcba9876543210", legacy = "00112233445566ff";
            string current = $"por-{src}-{new string('c', 12)}";

            var oldBuild = Module(cache, $"por-{src}-{new string('1', 12)}", old);
            // An old build holding a link to a folder outside: the link goes, the folder it points at stays.
            var oldWithLink = Module(cache, $"por-{src}-{new string('2', 12)}", old);
            Directory.CreateSymbolicLink(Path.Combine(oldWithLink, "art", "linked"), outside);
            File.CreateSymbolicLink(Path.Combine(oldWithLink, "linked.txt"), Path.Combine(outside, "keep.txt"));
            Directory.SetLastWriteTimeUtc(oldWithLink, old);
            var legacyDir = Module(cache, $"por-{legacy}", old);
            var oldTemp = Module(cache, $".import-{new string('a', 32)}", old, manifest: false);
            var tombstone = Module(cache, $".old-{new string('b', 32)}", recent, manifest: false);

            var keep = new List<string>
            {
                Module(cache, current, old),                                         // the folder in use
                Module(cache, $"por-{other}-{new string('1', 12)}", old),             // another source
                Module(cache, $"por-{other}", old),                                   // another source's old folder
                Module(cache, $"por-{src}-{new string('3', 12)}", recent),            // used lately (another Client?)
                Module(cache, $"por-{src}-{new string('4', 12)}", old, manifest: false), // not a module
                Module(cache, $"por-{src}-{new string('1', 12)}-mine", old),          // not a name the cache makes
                Module(cache, "saves", old),                                          // not the cache's
                Module(cache, $".import-{new string('d', 32)}", recent, manifest: false), // an import in progress
            };
            var linkEntry = Path.Combine(cache, $"por-{src}-{new string('5', 12)}");
            Directory.CreateSymbolicLink(linkEntry, outside);                         // a link named like an entry
            var fileEntry = Path.Combine(cache, $"por-{src}-{new string('6', 12)}");
            File.WriteAllText(fileEntry, "a file");                                   // a file named like an entry
            File.SetLastWriteTimeUtc(fileEntry, old);

            var removed = PorModuleCache.Prune(cache, src, legacy, current, now, TimeSpan.FromDays(1));

            Assert.Equal(5, removed);
            foreach (var gone in new[] { oldBuild, oldWithLink, legacyDir, oldTemp, tombstone })
                Assert.False(Directory.Exists(gone), gone);
            foreach (var kept in keep)
                Assert.True(Directory.Exists(kept), kept);
            Assert.True(new DirectoryInfo(linkEntry).Attributes.HasFlag(FileAttributes.ReparsePoint));
            Assert.True(File.Exists(fileEntry));
            Assert.Equal("player's", File.ReadAllText(Path.Combine(outside, "keep.txt")));
            Assert.True(File.Exists(Path.Combine(outside, ModuleManifest.FileName)));
            // Nothing else appeared or was left behind (no tombstone of a removed entry).
            Assert.Equal(keep.Count + 2, Directory.EnumerateFileSystemEntries(cache).Count());

            // Without a cache folder nothing happens.
            Assert.Equal(0, PorModuleCache.Prune(Path.Combine(root, "none"), src, legacy, current, now, TimeSpan.FromDays(1)));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
