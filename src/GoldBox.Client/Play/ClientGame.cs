using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Games;

namespace GoldBox.Client.Play;

/// <summary>The game a Client run plays: its path through the Client's screens and flows.</summary>
public enum ClientGameKind
{
    /// <summary>Pool of Radiance (and any module without a game id): PoR's program.</summary>
    Por,
    /// <summary>Curse of the Azure Bonds: Curse's program.</summary>
    Cotab,
    /// <summary>Secret of the Silver Blades: Curse's program for the most part (its texts are Curse's keys at SotSB's
    /// offsets, its sound unit is Curse's), with its own saves and records; the host entry points that would run PoR's
    /// routine on its records are refused (<see cref="ClientGame.NotRead"/>); the paths still on the non-Curse branch
    /// are listed in docs/re/survey-sotsb.md §11.</summary>
    Sotsb,
    /// <summary>Pools of Darkness (PLAN step 3 G6): its own host (<see cref="PodClient"/>, under --unplayable until G6 ends);
    /// every screen not read yet is refused with a "NOT READ YET" line.</summary>
    Pod,
}

/// <summary>
/// The game discriminator of the Client (PLAN step 2 G6): which game's path a screen or flow takes. SotSB runs on
/// Curse's path where its program is Curse's (<see cref="CurseProgram"/>), and refuses where it differs and is not
/// read (<see cref="NotRead"/>).
/// </summary>
public static class ClientGame
{
    /// <summary>The game of a content's profile (<see cref="IGameContent.Game"/>).</summary>
    public static ClientGameKind Of(GameProfile? game) =>
        game == GameProfiles.Cotab ? ClientGameKind.Cotab
        : game == GameProfiles.Sotsb ? ClientGameKind.Sotsb
        : game == GameProfiles.Pod ? ClientGameKind.Pod
        : ClientGameKind.Por;

    /// <summary>The game of a running VM, by its profile.</summary>
    public static ClientGameKind Of(EclMemory memory) => memory.Profile.Name switch
    {
        EclProfiles.Cotab13Name => ClientGameKind.Cotab,
        EclProfiles.Sotsb13Name => ClientGameKind.Sotsb,
        EclProfiles.Pod110Name => ClientGameKind.Pod,
        _ => ClientGameKind.Por,
    };

    /// <summary>The game's program is Curse's (Curse, and SotSB where it shares Curse's code): Curse's chrome, its
    /// texts by catalogue key, its sound unit.</summary>
    public static bool CurseProgram(ClientGameKind game) => game is ClientGameKind.Cotab or ClientGameKind.Sotsb;

    /// <summary>The player's own saves: each game in a folder of its own under <paramref name="savesRoot"/>, so a save of
    /// one game never loads into another (PoR's in the root, as before Curse).</summary>
    public static string SavesFolder(ClientGameKind game, string savesRoot) => game switch
    {
        ClientGameKind.Cotab => Path.Combine(savesRoot, "cotab"),
        ClientGameKind.Sotsb => Path.Combine(savesRoot, "sotsb"),
        ClientGameKind.Pod => Path.Combine(savesRoot, "pod"),
        _ => savesRoot,
    };

    /// <summary>The window's title.</summary>
    public static string Title(ClientGameKind game) => game switch
    {
        ClientGameKind.Cotab => GameProfiles.Cotab.Title,
        ClientGameKind.Sotsb => GameProfiles.Sotsb.Title,
        ClientGameKind.Pod => GameProfiles.Pod.Title,
        _ => GameProfiles.Por.Title,
    };

    /// <summary>
    /// The refusal of a SotSB feature whose program is not read yet `[?]`: the Client says so rather than run PoR's or
    /// Curse's routine in its place (docs/re/survey-sotsb.md, sotsb-party.md "Open").
    /// </summary>
    public static string NotRead(string what) => NotRead(ClientGameKind.Sotsb, what);

    /// <summary>The refusal of <paramref name="game"/>'s feature whose program is not read yet `[?]` (SotSB's, PoD's).</summary>
    public static string NotRead(ClientGameKind game, string what) => $"{Title(game)}: {what} is not read yet [?]";

    /// <summary>The bottom row's form of a refusal (<see cref="NotRead"/>): the feature's name and NOT READ YET, cut to
    /// the 40 columns of the row.</summary>
    public static string RefusalLine(string what)
    {
        var line = $"{what.ToUpperInvariant()}: NOT READ YET";
        return line.Length <= 40 ? line : line[..40];
    }
}
