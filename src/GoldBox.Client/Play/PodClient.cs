using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Pod;

namespace GoldBox.Client.Play;

/// <summary>
/// Pools of Darkness in the Client (PLAN step 3 G6, docs/re/pod-explore.md section 5): under the developer switch
/// <c>--unplayable</c> only (<see cref="GameModule.Playable"/> still refuses PoD), from <c>--module DIR</c> or a PoD game
/// folder (imported into the module cache as <c>pod-…</c>); the shipped or the player's save (<c>saves/pod/</c>),
/// <see cref="PodGame"/> on the logic thread and <see cref="Screens.PodExploreScreen"/>. The other lanes' screens come in
/// through <see cref="Hooks"/>.
/// </summary>
public sealed class PodClient
{
    /// <summary>The module cache folder prefix of a PoD game folder's import.</summary>
    public const string CachePrefix = "pod-";

    public IGameContent Content { get; }
    public string ModuleDirectory { get; }
    public PodHooks Hooks { get; } = new();

    /// <summary>The game flow for a new game (the intro, title, start menu and end game; <see cref="PodGameFlow"/>), set by
    /// <see cref="PodClientWiring.Attach"/>; null runs the area loop at once.</summary>
    public Func<PodGame, PodGameFlow>? Flow { get; set; }

    /// <summary>PoD's recalculations (the game folder's program), handed to each new game; null without the folder.</summary>
    public GoldBox.Core.Game.PodRecalc? Recalc { get; set; }

    private PodClient(IGameContent content, string moduleDir)
    {
        Content = content;
        ModuleDirectory = moduleDir;
    }

    /// <summary>
    /// The PoD run this start asks for, or null: <c>--unplayable</c> with a PoD module (<c>--module</c>) or a PoD game
    /// folder (<paramref name="gameDir"/>, imported once per build into <paramref name="cacheRoot"/>).
    /// </summary>
    public static PodClient? Open(ClientOptions options, string? gameDir, string cacheRoot)
    {
        if (!options.Unplayable)
            return null;
        string? moduleDir = options.ModuleDirectory;
        if (moduleDir is null)
        {
            if (string.IsNullOrWhiteSpace(gameDir) || !Directory.Exists(gameDir)
                || GameDetector.Detect(gameDir).Game != GameProfiles.Pod)
                return null;
            moduleDir = Path.Combine(cacheRoot, CachePrefix + PorModuleCache.Key(gameDir));
            if (!File.Exists(Path.Combine(moduleDir, ModuleManifest.FileName)))
            {
                var temp = Path.Combine(cacheRoot, $".pod-import-{Guid.NewGuid():N}");
                Directory.CreateDirectory(cacheRoot);
                PodImporter.Import(gameDir, temp);
                Directory.Move(temp, moduleDir);
            }
        }
        var content = GameModule.OpenContent(moduleDir);
        return content.Game == GameProfiles.Pod ? new PodClient(content, moduleDir) : null;
    }

    /// <summary>
    /// The save of slot <paramref name="slot"/> (or a file path): the player's own in <c>saves/pod/</c>, else the module's
    /// shipped one; null when there is none (a new game then).
    /// </summary>
    public string? SavePath(string? slot, string savesRoot)
    {
        if (slot is null)
            return null;
        if (File.Exists(slot))
            return slot;
        char letter = ClientOptions.SlotOf(slot);
        var own = Path.Combine(ClientGame.SavesFolder(ClientGameKind.Pod, savesRoot), PorEngineSave.FileName(letter));
        if (File.Exists(own))
            return own;
        var shipped = Content.SaveFolder is { } f ? Path.Combine(f, PorEngineSave.FileName(letter)) : null;
        return shipped is not null && File.Exists(shipped) ? shipped : null;
    }

    /// <summary>A new <see cref="PodGame"/> with the save loaded (when given).</summary>
    public PodGame NewGame(IPodPlayer player, uint seed, string? savePath)
    {
        var game = new PodGame(Content, player, seed, Hooks);
        game.UseRecalc(Recalc);
        if (savePath is not null)
            game.LoadSave(savePath);
        return game;
    }

    /// <summary>Writes <paramref name="game"/>'s save for slot <paramref name="letter"/> into <c>saves/pod/</c>; returns the path.</summary>
    public static string WriteSave(PodGame game, char letter, string savesRoot)
    {
        var dir = ClientGame.SavesFolder(ClientGameKind.Pod, savesRoot);
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, PorEngineSave.FileName(letter));
        ModuleJson.Write(path, game.Save(letter));
        return path;
    }
}
