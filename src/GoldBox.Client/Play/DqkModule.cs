using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dqk;
using GoldBox.Data.Module.Por;

namespace GoldBox.Client.Play;

/// <summary>
/// The Dark Queen of Krynn in the shell: Pools of Darkness' module (<see cref="PodModule"/>) on her imported files, since her program is
/// Pools' written over in C and <see cref="Data.Pod.PodGame"/> hosts both. Only with <c>--unplayable</c> until her rules are done:
/// start menu, begin and load; her own art, title and creation pages are not connected yet.
/// </summary>
public static class DqkModule
{
    public const string CachePrefix = "dqk-";

    /// <summary>The module <c>--module</c> names, or the one the player's folder is imported into (in the cache); null
    /// without <c>--unplayable</c> or for another game.</summary>
    public static PodModule? Open(ClientOptions options, string? gameDir, string cacheRoot, Action<string>? warn = null)
    {
        if (!options.Unplayable)
            return null;
        string? dir = options.ModuleDirectory;
        if (dir is null)
        {
            if (string.IsNullOrWhiteSpace(gameDir) || !Directory.Exists(gameDir) || GameDetector.Detect(gameDir).Game != GameProfiles.Dqk)
                return null;
            dir = Path.Combine(cacheRoot, CachePrefix + PorModuleCache.Key(gameDir));
            if (!File.Exists(Path.Combine(dir, ModuleManifest.FileName)))
            {
                var temp = Path.Combine(cacheRoot, $".dqk-import-{Guid.NewGuid():N}");
                Directory.CreateDirectory(cacheRoot);
                foreach (var warning in DqkImporter.Import(gameDir, temp).Warnings)
                {
                    Console.Error.WriteLine($"{gameDir}: {warning}");
                    warn?.Invoke(warning);
                }
                Directory.Move(temp, dir);
            }
        }
        try
        {
            var content = GameModule.OpenContent(dir);
            return content.Game == GameProfiles.Dqk ? new PodModule(content, dir) : null;
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or FormatException or IOException or InvalidDataException
                                   or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            return null;
        }
    }
}
