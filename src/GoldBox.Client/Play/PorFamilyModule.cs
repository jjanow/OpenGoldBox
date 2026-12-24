using GoldBox.Client.Audio;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>
/// What the start-up hands a game's module once the shell's player exists (<see cref="PorFamilyModule.Wire"/>): the
/// shared pieces every start menu, hall and load is built on. The running game lives in the start-up (the player's hosts
/// read it), so it is read and written through <see cref="Game"/> and <see cref="SetGame"/>.
/// </summary>
public sealed class PorFamilyWiring
{
    public required ScriptRunner Runner { get; init; }
    public required ClientPlayer Player { get; init; }
    public required PorViewArt Art { get; init; }
    public required PorPlayer Who { get; init; }
    public required uint Seed { get; init; }
    public PorProgramData? Program { get; init; }
    public required PorRoster Roster { get; init; }
    /// <summary>Curse's and SotSB's roster folder (the program's own character files beside the game's saves).</summary>
    public required string CotabRoster { get; init; }
    public required AddRosters AddFrom { get; init; }

    /// <summary>Where Champions of Krynn's characters and saves are, for Death Knights' Add and Load; null: not offered.</summary>
    public DkkChampions? Champions { get; init; }
    public required string OwnSaves { get; init; }
    public required Func<IReadOnlyList<char>> Slots { get; init; }
    public required Func<char, string> SlotPath { get; init; }
    public required MenuHighlight Highlight { get; init; }
    /// <summary>The start-up's hook on every game made (its sound, outside effects, slot icons, automap).</summary>
    public required Func<PorGame, PorGame> WithSound { get; init; }
    public required Func<PorGame?> Game { get; init; }
    public required Action<PorGame?> SetGame { get; init; }
    /// <summary>The party pages' overlay exists (the explore screen draws View and Items over the map).</summary>
    public required bool PartyPages { get; init; }
    public required Action<int> PlaySong { get; init; }
    public required ClientArt ClientArt { get; init; }
    public required ScreenPalette Palette { get; init; }
    public required Func<ClientAudio?> Audio { get; init; }

    /// <summary>The game made becomes the running one (with the start-up's hook on it).</summary>
    public PorGame Use(PorGame g)
    {
        var made = WithSound(g);
        SetGame(made);
        return made;
    }
}

/// <summary>
/// One Pool of Radiance family game in the shell (PoR, Curse, Silver Blades; Pools of Darkness has <see cref="PodModule"/>):
/// what the start-up wires per game. Its start menu and hall (<see cref="PartyMenuFlow"/>), the load in the game, the
/// recalculations the VM runs, the start from <c>--area</c> or <c>--save</c>, the introduction or title before the start
/// menu, and the menu after the area loop. Nothing here changes a rule or a screen; it is where each game's hooks live.
/// </summary>
public abstract class PorFamilyModule
{
    protected PorFamilyModule(IGameContent content) => Content = content;

    public IGameContent Content { get; }

    private PorFamilyWiring? _wiring;

    /// <summary>The start-up's pieces, once <see cref="Wire"/> ran.</summary>
    protected PorFamilyWiring W => _wiring ?? throw new InvalidOperationException("the module is not wired yet");

    /// <summary>A new start menu on an empty party (the start-up's, after a wipe, after the area loop); null: none.</summary>
    public Func<PartyMenuFlow>? MakeFlow { get; protected set; }

    /// <summary>The start menu on the running game (PROGRAM 0's hall, the camp's View and Items pages).</summary>
    public PartyMenuFlow? HallFlow { get; protected set; }

    /// <summary>A load in the game: the slot and the hook called with the loaded game before its entry runs.</summary>
    public Func<char, Action<PorGame>, PorGame>? LoadSlot { get; protected set; }

    /// <summary>The info panels' and the party tools' effect names for this game.</summary>
    public abstract void UseEffectLabels();

    /// <summary>The game's record recalculations on each VM made (ADDNPC, the loader); null: none.</summary>
    public virtual Action<EclVm>? ConfigureVm => null;

    /// <summary>The item types the start menu's pages read.</summary>
    public virtual BaseItemTable? MenuItems() => Content.ItemTypes();

    /// <summary>Checks the start menu's tables before anything is wired (<paramref name="items"/>: <see cref="MenuItems"/>).</summary>
    public virtual void Prepare(bool startAtMenu, PorProgramData? program, BaseItemTable? items)
    {
    }

    /// <summary>The start menu, the hall and the load in the game, on the start-up's player.</summary>
    public void Wire(PorFamilyWiring wiring)
    {
        _wiring = wiring;
        WireMenus();
    }

    protected abstract void WireMenus();

    /// <summary>The <c>--area</c> start: script <paramref name="script"/> at the place given.</summary>
    public abstract PorGame Enter(int script, int x, int y, int facing);

    /// <summary>The <c>--save</c> start.</summary>
    public abstract PorGame FromSave(string savePath);

    /// <summary>The first screen of a start at the menu: the introduction or title over <paramref name="menu"/>, or the menu.</summary>
    public abstract IScreen StartScreen(IScreenHost host, IScreen menu);

    /// <summary>
    /// The game's own screen after its area loop ends (Curse's and SotSB's start menu again), or null: the shell's party
    /// menu after a destroyed party only. <paramref name="newMenu"/> makes the next start menu's screen.
    /// </summary>
    public virtual Func<IScreen?>? MenuAfter(PorGame ended, IScreenHost host, Func<IScreen?> newMenu) => null;

    /// <summary>Curse's program for the party tools (its tables); null: the game's own.</summary>
    public virtual GoldBox.Characters.CotabProgram? PartyToolsProgram() => null;

    /// <summary>SotSB's training for the party tools; null: none.</summary>
    public virtual SotsbTraining? Training => null;

    /// <summary>The party watch's recalculation of a changed character in <paramref name="running"/>; null: PoR's own.</summary>
    public virtual Action<EclCharacter>? WatchRecalc(PorGame? running) =>
        running?.Kit is { Program: FightProgram.Cotab, Sotsb: false } ck ? ck.Recalculate : null;

    /// <summary>The module of <paramref name="shell"/>'s game (a custom module goes by Pool of Radiance's).</summary>
    public static PorFamilyModule For(ModuleShell shell, IGameContent content, ClientOptions options, string? gameDir,
        bool gameFolderIsSotsb, Func<GoldBox.Characters.CotabProgram?> cotabProgram) =>
        shell.Game == GameProfiles.Cotab ? new CotabModule(content, options.CotabDirectory, cotabProgram)
        : shell.Game == GameProfiles.Gtsf ? new GtsfModule(content, gameDir)
        : shell.Game == GameProfiles.Sotsb ? new SotsbModule(content, gameDir, gameFolderIsSotsb)
        : shell.Game == GameProfiles.Cok ? new CokModule(content, gameDir)
        : shell.Game == GameProfiles.Dkk ? new DkkModule(content, gameDir)
        : new PorModule(content);
}
