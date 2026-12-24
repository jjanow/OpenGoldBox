using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dqk;
using GoldBox.Data.Module.Por;

namespace GoldBox.Client.Play;

/// <summary>
/// The Dark Queen of Krynn in the shell: Pools of Darkness' module (<see cref="PodModule"/>) on her imported files, since her program is
/// Pools' written over in C and <see cref="Data.Pod.PodGame"/> hosts both.
/// </summary>
public static class DqkModule
{
    /// <summary>The module <c>--module</c> names, or the one the player's folder is imported into (in the cache); null
    /// for another game. A damaged game folder throws (<see cref="InvalidDataException"/>, <see cref="IOException"/>).</summary>
    public static PodModule? Open(ClientOptions options, string? gameDir, string cacheRoot, Action<string>? warn = null)
    {
        string? dir = options.ModuleDirectory;
        if (dir is null)
        {
            if (string.IsNullOrWhiteSpace(gameDir) || !Directory.Exists(gameDir) || GameDetector.Detect(gameDir).Game != GameProfiles.Dqk)
                return null;
            dir = PorModuleCache.Ensure(gameDir, cacheRoot, warn: warn);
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
