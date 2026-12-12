using System.Globalization;
using GoldBox.Core.Explore;

namespace GoldBox.Client;

/// <summary>
/// Command line of the Client:
/// <code>
///   GoldBox.Client [--game DIR] [--amiga DIR] [--cotab DIR] [--module DIR] [--art dos|best|amiga] [--save A|FILE] [--area N --at X,Y,F] [--scale K] [--seed N] [--combat-seed N]
/// </code>
/// With no game named, the Client opens on the main menu (<see cref="Screens.MainMenuScreen"/>: the game library,
/// ADD A GAME, the character manager, the options). <c>--game DIR</c> is a game's DOS folder (Pool of Radiance, Curse of
/// the Azure Bonds or Secret of the Silver Blades): it is put in the library under the game it holds and played at once.
/// <c>--last</c> plays the game last played; so do <c>--save</c>, <c>--area</c> and <c>--characters</c> without
/// <c>--game</c> (the environment variable <c>GOLDBOX_POR_DIR</c> when the library is empty). The folder is imported into a module in the cache
/// folder first (<see cref="ClientSettings.ModuleCacheFolder"/>, again only when the folder or the build changes) and the game runs
/// from that module. <c>--module DIR</c> plays a module made by <c>goldbox-import por</c> (docs/module-format.md)
/// instead, with no game folder. Without <c>--save</c> or <c>--area</c> the Client
/// starts at the party menu, the original's first screen (create, add and load characters, load a saved game, begin a
/// new game; docs/re/start-menu.md). <c>--save A</c> loads save A (<see cref="ResolveSave"/>: the player's
/// <c>a.json</c>, else the module's shipped save A). <c>--area N --at X,Y,F</c> enters area script N at square X,Y facing F (N, E, S,
/// W) with no save. <c>--scale</c> sets the window size (default 3 × 320×200). <c>--stretch</c> switches on the QoL 4:3
/// display (remembered; <c>--no-stretch</c> switches it off). <c>--amiga DIR</c> names the unpacked Amiga disks (remembered in the library, under the game played or else the game
/// the disks hold;
/// the environment variable <c>GOLDBOX_POR_AMIGA_DIR</c> also works): their art is imported with the game folder as the
/// module's Amiga overlay (the cache key covers the Amiga files). <c>--art dos|best|amiga</c> sets the art (remembered;
/// also on the controls screen): Original DOS, Best (default: the module's mix, PoR: Amiga with DOS filling the gaps) or
/// Amiga wherever the module has it. <c>--param WORD</c> gives the program the word the DOS game takes after
/// <c>START</c> on its command line (remembered; <c>--no-param</c> drops it; docs/re/training.md, the hall's J).
/// <c>--anim-speed</c> sets the QoL animation speed (remembered; also on the controls screen; original = the program's
/// timings). <c>--amiga-alt-keys</c> / <c>--amiga-grid-off-text</c> switch on the two Amiga QoL options (remembered;
/// <c>--no-…</c> switches each off; also on the controls screen; <see cref="ClientSettings.AmigaAltKeys"/>,
/// <see cref="ClientSettings.AmigaGridOffText"/>). <c>--roster-deletes</c> / <c>--no-roster-deletes</c> switch the
/// program's roster deletes on a game Save / Load (remembered; off by default; <see cref="ClientSettings.RosterDeletes"/>).
/// <c>--key-hints</c> / <c>--no-key-hints</c> switch the Client's keyboard hints (remembered; off by default;
/// <see cref="ClientSettings.KeyHints"/>).
/// <c>--debug</c> / <c>--no-debug</c> switch the debug tools (remembered; off by default; <see cref="ClientSettings.DebugTools"/>).
/// <c>--unplayable</c> (developer, not remembered) opens a module the game host does not play yet
/// (<c>GameModule.Playable</c>; SotSB was one until s157) as content, to smoke-test its menus and screens from a save.
/// </summary>
public sealed record ClientOptions
{
    public string? GameDirectory { get; init; }
    /// <summary>--module DIR: an imported module (not remembered).</summary>
    public string? ModuleDirectory { get; init; }
    public string? Save { get; init; }
    public int? Area { get; init; }
    public (int X, int Y, int Facing)? At { get; init; }
    public int Scale { get; init; } = 3;

    /// <summary>--seed N: the random generator's start value (tests and replays); default the clock, as the game.</summary>
    public uint? Seed { get; init; }
    /// <summary>--combat-seed N: RandSeed := N at every ECL COMBAT (tests: one seed with DOSBox-X's seedprobe_cotab.s).</summary>
    public uint? CombatSeed { get; init; }
    /// <summary>--stretch / --no-stretch: 4:3 display (remembered).</summary>
    public bool? Stretch43 { get; init; }
    /// <summary>--amiga DIR: the unpacked Amiga disks for the overlay (remembered).</summary>
    public string? AmigaDirectory { get; init; }
    /// <summary>--cotab DIR: the player's Curse of the Azure Bonds folder, for the character manager's PoR → Curse
    /// transfer and Curse rules check (its program's tables).</summary>
    public string? CotabDirectory { get; init; }
    /// <summary>--art dos|best|amiga (remembered).</summary>
    public Data.Por.PorArtChoice? Art { get; init; }
    /// <summary>--sound speaker|tandy|tandy-early|amiga|off (remembered).</summary>
    public string? Sound { get; init; }
    /// <summary>--anim-speed slowest|slower|original|faster|fastest|instant (remembered; QoL, original = off).</summary>
    public Play.AnimationSpeed? AnimationSpeed { get; init; }
    /// <summary>--param WORD: the word after START on the DOS command line (remembered; --no-param clears it, as "").</summary>
    public string? ProgramWord { get; init; }
    /// <summary>--amiga-alt-keys / --no-amiga-alt-keys: Alt-M / Alt-Q under the Amiga art (remembered; QoL).</summary>
    public bool? AmigaAltKeys { get; init; }
    /// <summary>--amiga-grid-off-text / --no-amiga-grid-off-text: the Amiga input grid off the text window (remembered; QoL).</summary>
    public bool? AmigaGridOffText { get; init; }
    /// <summary>--roster-deletes / --no-roster-deletes: the program's roster deletes on Save and Load (remembered; off by default).</summary>
    public bool? RosterDeletes { get; init; }
    /// <summary>--ending-wait / --no-ending-wait: the ending's pages wait for a key (remembered; QoL, on by default;
    /// <see cref="ClientSettings.EndingPagesWait"/>).</summary>
    public bool? EndingPagesWait { get; init; }
    /// <summary>--key-hints / --no-key-hints: the Client's key hints while the keyboard is the input (remembered; QoL, off
    /// by default; <see cref="ClientSettings.KeyHints"/>).</summary>
    public bool? KeyHints { get; init; }
    /// <summary>--debug / --no-debug: the debug tools (remembered; off by default; <see cref="ClientSettings.DebugTools"/>).</summary>
    public bool? DebugTools { get; init; }
    /// <summary>--unplayable: a developer switch (not remembered) that opens a module whose VM profile the game host does
    /// not play yet as content (<c>GameModule.OpenContent</c>), so its menus and screens can be smoke-tested.</summary>
    public bool Unplayable { get; init; }
    /// <summary>--last: start the game last played (the main menu's cursor game) without the menu.</summary>
    public bool Last { get; init; }
    /// <summary>--characters: the game's party menu with the character manager open over it (the main menu's CHARACTER
    /// MANAGER row starts the Client again this way).</summary>
    public bool Characters { get; init; }

    public const string Usage = "usage: GoldBox.Client [--game DIR | --last] [--amiga DIR] [--cotab DIR] [--module DIR] [--art dos|best|amiga] [--save A|FILE] [--area N --at X,Y,F] [--scale K] [--stretch|--no-stretch] [--sound speaker|tandy|tandy-early|amiga|adlib|cms|innovation|covox|off] [--anim-speed slowest|slower|original|faster|fastest|instant] [--param WORD|--no-param] [--amiga-alt-keys|--no-amiga-alt-keys] [--amiga-grid-off-text|--no-amiga-grid-off-text] [--roster-deletes|--no-roster-deletes] [--ending-wait|--no-ending-wait] [--key-hints|--no-key-hints] [--debug|--no-debug] [--unplayable] [--characters] [--seed N] [--combat-seed N]";

    public static ClientOptions Parse(IReadOnlyList<string> args)
    {
        var o = new ClientOptions();
        for (int i = 0; i < args.Count; i++)
        {
            string Next() => i + 1 < args.Count ? args[++i] : throw new ArgumentException($"{args[i]} needs a value");
            o = args[i] switch
            {
                "--game" => o with { GameDirectory = Next() },
                "--module" => o with { ModuleDirectory = Next() },
                "--save" => o with { Save = Next() },
                "--area" => o with { Area = int.Parse(Next(), CultureInfo.InvariantCulture) },
                "--at" => o with { At = ParseAt(Next()) },
                "--scale" => o with { Scale = int.Parse(Next(), CultureInfo.InvariantCulture) },
                "--seed" => o with { Seed = uint.Parse(Next(), CultureInfo.InvariantCulture) },
                "--combat-seed" => o with { CombatSeed = uint.Parse(Next(), CultureInfo.InvariantCulture) },
                "--stretch" => o with { Stretch43 = true },
                "--no-stretch" => o with { Stretch43 = false },
                "--amiga" => o with { AmigaDirectory = Next() },
                "--cotab" => o with { CotabDirectory = Next() },
                "--param" => o with { ProgramWord = Next() },
                "--no-param" => o with { ProgramWord = "" },
                "--amiga-alt-keys" => o with { AmigaAltKeys = true },
                "--no-amiga-alt-keys" => o with { AmigaAltKeys = false },
                "--amiga-grid-off-text" => o with { AmigaGridOffText = true },
                "--no-amiga-grid-off-text" => o with { AmigaGridOffText = false },
                "--roster-deletes" => o with { RosterDeletes = true },
                "--no-roster-deletes" => o with { RosterDeletes = false },
                "--ending-wait" => o with { EndingPagesWait = true },
                "--no-ending-wait" => o with { EndingPagesWait = false },
                "--key-hints" => o with { KeyHints = true },
                "--no-key-hints" => o with { KeyHints = false },
                "--debug" => o with { DebugTools = true },
                "--no-debug" => o with { DebugTools = false },
                "--unplayable" => o with { Unplayable = true },
                "--last" => o with { Last = true },
                "--characters" => o with { Characters = true },
                "--sound" => Next() is var sw && (Audio.ClientAudio.Parse(sw) is not null || sw.Equals("off", StringComparison.OrdinalIgnoreCase))
                    ? o with { Sound = Audio.ClientAudio.Word(Audio.ClientAudio.Parse(sw)) }
                    : throw new ArgumentException($"--sound {sw}: use speaker, adlib, cms, innovation, covox, tandy, tandy-early, amiga or off"),
                "--anim-speed" => Next() is var aw && Play.AnimationTiming.Parse(aw) is { } anim
                    ? o with { AnimationSpeed = anim }
                    : throw new ArgumentException($"--anim-speed {aw}: use slowest, slower, original, faster, fastest or instant"),
                "--art" => Next() is var w && Play.ClientArt.Parse(w) is { } art
                    ? o with { Art = art }
                    : throw new ArgumentException($"--art {w}: use dos, best or amiga"),
                _ => throw new ArgumentException($"unknown argument {args[i]}"),
            };
        }
        if (o.Area is not null && o.At is null)
            throw new ArgumentException("--area needs --at X,Y,F");
        if (o.Area is not null && o.Save is not null)
            throw new ArgumentException("--area and --save exclude each other");
        return o;
    }

    private static (int, int, int) ParseAt(string s)
    {
        var p = s.Split(',');
        if (p.Length != 3)
            throw new ArgumentException("--at wants X,Y,F (e.g. 15,4,W)");
        int x = int.Parse(p[0], CultureInfo.InvariantCulture), y = int.Parse(p[1], CultureInfo.InvariantCulture);
        int f = p[2].ToUpperInvariant() switch
        {
            "N" => Facing.North,
            "E" => Facing.East,
            "S" => Facing.South,
            "W" => Facing.West,
            _ => throw new ArgumentException($"facing {p[2]}: use N, E, S or W"),
        };
        if (x is < 0 or > 15 || y is < 0 or > 15)
            throw new ArgumentException("squares are 0..15");
        return (x, y, f);
    }

    /// <summary>The save file a --save value names: a single letter is SAVGAM&lt;letter&gt;.DAT in the game folder.</summary>
    public static string SaveFileName(string save) =>
        save.Length == 1 && char.IsLetter(save[0]) ? $"SAVGAM{char.ToUpperInvariant(save[0])}.DAT" : save;

    /// <summary>
    /// The file a <c>--save</c> value loads. A slot letter X is looked up in this order: the player's engine save
    /// <c>x.json</c> in <paramref name="ownFolder"/>, an original <c>SAVGAMX.DAT</c> there (written by earlier Clients;
    /// converted on load), the content's engine save <c>saves/x.json</c>, then an original <c>SAVGAMX.DAT</c> in the
    /// content's save folder (a game folder; an imported module holds its shipped saves only as engine saves).
    /// Any other value is a file name looked up in the same two folders, then a path. A <c>.json</c> file is an engine
    /// save, anything else an original <c>SAVGAMx.DAT</c>. Null when nothing is found.
    /// </summary>
    public static string? ResolveSave(string save, string ownFolder, string? moduleSaves)
    {
        static string? In(string? folder, string name) =>
            folder is not null && Directory.Exists(folder) && new Data.Por.PorGameDirectory(folder).Find(name) is { } p ? p : null;
        if (save.Length == 1 && char.IsLetter(save[0]))
        {
            string json = Data.Module.Por.PorEngineSave.FileName(save[0]), dat = SaveFileName(save);
            return In(ownFolder, json) ?? In(ownFolder, dat) ?? In(moduleSaves, json) ?? In(moduleSaves, dat);
        }
        if (Path.GetFileName(save) == save && (In(ownFolder, save) ?? In(moduleSaves, save)) is { } named)
            return named;
        return File.Exists(save) ? save : null;
    }

    /// <summary>The camp's default slot for a --save value: the letter, or the letter in a <c>SAVGAMx.DAT</c> / <c>x.json</c> name; else A.</summary>
    public static char SlotOf(string save)
    {
        var name = Path.GetFileName(save).ToUpperInvariant();
        if (name.Length == 1 && char.IsLetter(name[0]))
            return name[0];
        if (name.Length == 11 && name.StartsWith("SAVGAM", StringComparison.Ordinal) && name.EndsWith(".DAT", StringComparison.Ordinal))
            return name[6];
        if (name.Length == 6 && name.EndsWith(".JSON", StringComparison.Ordinal) && name[0] is >= 'A' and <= 'J')
            return name[0];
        return 'A';
    }
}
