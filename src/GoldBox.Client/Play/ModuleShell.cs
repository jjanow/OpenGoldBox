using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Games;

namespace GoldBox.Client.Play;

/// <summary>
/// What the Client keeps per game outside the running adventure (<see cref="IGameSession"/>): its saves folder and which
/// family of programs its flows follow. One per game; nothing here says how a screen looks (backlog step 18b merge step 14).
/// </summary>
/// <param name="Game">The game.</param>
/// <param name="Folder">Its folder below the saves root; null: the root itself.</param>
/// <param name="CurseFlows">Its start menu and records go through Curse's flows (Curse and Silver Blades share that program's shape).</param>
public sealed record ModuleShell(GameProfile Game, string? Folder, bool CurseFlows)
{
    public static readonly IReadOnlyList<ModuleShell> All =
    [
        new(GameProfiles.Por, null, false),
        new(GameProfiles.Cotab, "cotab", true),
        new(GameProfiles.Gtsf, "gtsf", true), // Curse's program
        new(GameProfiles.Sotsb, "sotsb", true),
        new(GameProfiles.Pod, "pod", false),
        new(GameProfiles.Cok, "cok", true), // Curse's engine family: no PoR cell written on its memory
        new(GameProfiles.Dkk, "dkk", true), // Champions' program
        new(GameProfiles.Dqk, "dqk", false), // Pools' program written over in C
    ];

    /// <summary>The shell facts of <paramref name="game"/>; a game without its own (a custom module) goes by Pool of Radiance's.</summary>
    public static ModuleShell Of(GameProfile? game) => All.FirstOrDefault(s => s.Game == game) ?? All[0];

    /// <summary>The same from a running memory's script profile.</summary>
    public static ModuleShell Of(EclMemory memory) => Of(memory.Profile.Name switch
    {
        EclProfiles.Cotab13Name => GameProfiles.Cotab,
        EclProfiles.Gtsf12Name => GameProfiles.Gtsf,
        EclProfiles.Sotsb13Name => GameProfiles.Sotsb,
        EclProfiles.Pod110Name => GameProfiles.Pod,
        EclProfiles.Cok12Name => GameProfiles.Cok,
        EclProfiles.Dkk110Name => GameProfiles.Dkk,
        EclProfiles.Dqk11Name => GameProfiles.Dqk,
        _ => GameProfiles.Por,
    });

    /// <summary>The player's saves of this game below <paramref name="savesRoot"/> (never moved, user s168).</summary>
    public string SavesFolder(string savesRoot) => Folder is null ? savesRoot : Path.Combine(savesRoot, Folder);
}
