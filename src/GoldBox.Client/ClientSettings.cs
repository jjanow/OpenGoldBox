using System.Text.Json;
using GoldBox.Client.Input;

namespace GoldBox.Client;

/// <summary>
/// The player's settings: their game library (<see cref="Games"/>, ClientSettings.Library.cs) and the options; the input
/// bindings beside them. Stored as JSON in
/// <c>$XDG_CONFIG_HOME/goldbox/</c> (default <c>~/.config/goldbox/</c>); nothing from the game is ever copied there.
/// </summary>
public sealed partial class ClientSettings
{
    /// <summary>
    /// The art setting (PLAN section 4.3), key <c>"Art"</c>: <c>"dos"</c> (Original DOS), <c>"best"</c> (default: the module's
    /// per-category mix, PoR: Amiga with DOS filling the gaps) or <c>"amiga"</c>. Changed with <c>--art</c> or the
    /// controls screen's ART row; an unknown word reads as Best.
    /// </summary>
    public string Art { get; set; } = "best";

    /// <summary>The art setting as a choice (Best for an unknown word).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Data.Por.PorArtChoice ArtChoice
    {
        get => Play.ClientArt.Parse(Art) ?? Data.Por.PorArtChoice.Best;
        set => Art = value switch
        {
            Data.Por.PorArtChoice.Dos => "dos",
            Data.Por.PorArtChoice.Amiga => "amiga",
            _ => "best",
        };
    }

    /// <summary>
    /// The sound (docs/re/sound.md), key <c>"Sound"</c>: <c>"speaker"</c> (default: the PC speaker, the installer's
    /// usual choice), <c>"tandy"</c> (the Tandy 1000 EX/HX/TX's NCR 8496), <c>"tandy-early"</c> (the early Tandy 1000 / PCjr's
    /// SN76496), <c>"amiga"</c> (with its imported samples), <c>"adlib"</c> (SotSB's title music on the AdLib's OPL2,
    /// the effects on the speaker), <c>"cms"</c>, <c>"innovation"</c>, <c>"covox"</c> (the title music on the Game
    /// Blaster's SAA1099s, the SSI-2001's SID or the Sound Master's AY-3-8930, the effects on the speaker; s170), or
    /// <c>"off"</c>. Changed
    /// with <c>--sound</c> or the controls screen's SOUND row. Ctrl-S mutes or restores it for the session.
    /// </summary>
    public string Sound { get; set; } = "speaker";

    /// <summary>
    /// QoL, off = original (<c>"original"</c>): the animation speed (<see cref="Play.AnimationSpeed"/>), key
    /// <c>"AnimationSpeed"</c>: <c>"slowest"</c> (×3), <c>"slower"</c> (×2), <c>"original"</c>, <c>"faster"</c> (×0.5),
    /// <c>"fastest"</c> (×0.25) or <c>"instant"</c>. It scales the fixed delays the game speed does not (flights, hit
    /// pictures, the attack pose, steps, picture loops); the game speed itself is the party's, kept in the save. Changed
    /// with <c>--anim-speed</c> or the controls screen's ANIMATION row; an unknown word reads as Original.
    /// </summary>
    public string AnimationSpeed { get; set; } = "original";

    /// <summary>The animation speed as a choice (Original for an unknown word).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Play.AnimationSpeed AnimationSpeedChoice
    {
        get => Play.AnimationTiming.Parse(AnimationSpeed) ?? Play.AnimationSpeed.Original;
        set => AnimationSpeed = Play.AnimationTiming.Word(value);
    }

    /// <summary>
    /// QoL, off = original (user, s48): under the Amiga art the fight also takes DOS's Alt-M and Alt-Q (the bindings'
    /// keys) besides the Amiga program's own ';' / F8 and F6 (docs/re/combat-menu.md "The Amiga's keys"; the Amiga
    /// reads no Alt). Alt-X stays DOS-only. Changed with <c>--amiga-alt-keys</c> / <c>--no-amiga-alt-keys</c> or the
    /// controls screen's AMIGA ALT-M/Q row.
    /// </summary>
    public bool AmigaAltKeys { get; set; }

    /// <summary>
    /// QoL, off = original (user, s48): under the Amiga art the Client's pad / mouse letter grid of an area script's
    /// text input (INPUTSTR, INPUTNUM) is drawn over the view and party list instead of over the text window, so the
    /// script's question stays readable (docs/re/por-art-formats.md "INPUTSTR"). Off: the grid covers the text window,
    /// as under DOS. Changed with <c>--amiga-grid-off-text</c> / <c>--no-amiga-grid-off-text</c> or the controls
    /// screen's AMIGA INPUT GRID row.
    /// </summary>
    public bool AmigaGridOffText { get; set; }

    /// <summary>
    /// Option, off by default (user, s61): the program's roster deletes on a game Save and Load (GAME.OVR 0x1FD3E,
    /// 0x1F5E8; docs/re/start-menu.md "Roster deletes"). Off: the engine's roster keeps every character, so a member of a
    /// saved game can be Added again (a copy). On: a Save erases the members' roster files and a Load erases those of
    /// members whose character file exists, as the original, in the engine's roster folder only (never the game folder).
    /// Changed with <c>--roster-deletes</c> / <c>--no-roster-deletes</c> or the controls screen's ROSTER ON SAVE row.
    /// </summary>
    public bool RosterDeletes { get; set; }

    /// <summary>QoL, off = original: show the 320×200 screen stretched to 4:3 (pixels 1.2 times taller, as on a CRT).</summary>
    public bool Stretch43 { get; set; }

    /// <summary>
    /// QoL, off = original: after the party is destroyed, open the party menu again (a new menu, empty party, as at
    /// start-up). The original's game loop then returns and the program quits to DOS (docs/re/start-menu.md section 8).
    /// Changed on the controls screen's AFTER DEFEAT row (QUIT / PARTY MENU, <see cref="SettingToggle.AfterDefeat"/>).
    /// </summary>
    public bool AfterDefeatMenu { get; set; }

    /// <summary>
    /// QoL, <b>on by default</b> (user s126; the first option that ships on), off = original: the ending's timed pages
    /// wait for a key, a click or a pad button, so nobody misses them: Pool of Radiance's three pages (the program
    /// waits for no key in its end game: the dragon and the spirit go on looping while a page waits, and the last
    /// page's wait stands in for its three pauses) and the spirit's page of Curse's (the only one the program does
    /// not end on a key). Changed on the OPTIONS page's ENDING PAGES row (<see cref="SettingToggle.EndingPages"/>) or
    /// with <c>--ending-wait</c> / <c>--no-ending-wait</c>.
    /// </summary>
    public bool EndingPagesWait { get; set; } = true;

    /// <summary>
    /// QoL, off = original: Confirm (or a click) ends a pause early, and keys pressed during a pause are dropped. The
    /// original's pauses cannot be cut short and a key pressed meanwhile waits for the next key read, which keeps only
    /// the last one (docs/re/view3d.md "Keys while the program is busy").
    /// </summary>
    public bool SkipPauses { get; set; }

    /// <summary>
    /// The word after <c>START</c> on the DOS command line (the program's ParamStr(1)), key <c>"ProgramWord"</c>; null =
    /// none, as the game is normally started. The training hall's J compares it with a word in the player's files
    /// (docs/re/training.md). Changed with <c>--param WORD</c> / <c>--no-param</c>.
    /// </summary>
    public string? ProgramWord { get; set; }

    public static string Folder
    {
        get
        {
            var xdg = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
            var root = string.IsNullOrWhiteSpace(xdg)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config")
                : xdg;
            return Path.Combine(root, "goldbox");
        }
    }

    /// <summary>
    /// Where the camp's Save writes and <c>--save X</c> looks first: <c>$XDG_DATA_HOME/goldbox/por-saves/</c> (default
    /// <c>~/.local/share/goldbox/por-saves/</c>). The camp writes engine saves (<c>a.json</c> … <c>j.json</c>,
    /// docs/module-format.md section 15); <c>goldbox-import save-export</c> turns one into the original files for the DOS game.
    /// Original <c>SAVGAMx.DAT</c> files there (from earlier Clients) still load. The game folder is never written.
    /// </summary>
    public static string SavesFolder
    {
        get
        {
            var xdg = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
            var root = string.IsNullOrWhiteSpace(xdg)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share")
                : xdg;
            return Path.Combine(root, "goldbox", "por-saves");
        }
    }

    /// <summary>
    /// Where <c>--game DIR</c> is imported before play (<see cref="Data.Module.Por.PorModuleCache"/>):
    /// <c>$XDG_CACHE_HOME/goldbox/modules/</c> (default <c>~/.cache/goldbox/modules/</c>). The modules there hold the
    /// player's game data, for the player's own use; they are rebuilt from the game folder when it or the Client's build
    /// changes, and an old build's folder of the same game folder is removed once unused for a day.
    /// </summary>
    public static string ModuleCacheFolder
    {
        get
        {
            var xdg = Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
            var root = string.IsNullOrWhiteSpace(xdg)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache")
                : xdg;
            return Path.Combine(root, "goldbox", "modules");
        }
    }

    private static string SettingsPath => Path.Combine(Folder, "client.json");
    private static string BindingsPath => Path.Combine(Folder, "bindings.json");

    public static ClientSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
                return FromJson(File.ReadAllText(SettingsPath));
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"settings not read ({e.Message}); using defaults");
        }
        return new ClientSettings();
    }

    public void Save() => Write(SettingsPath, ToJson());

    /// <summary>The settings file's text (indented JSON).</summary>
    public string ToJson() => JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });

    /// <summary>Settings from the file's text (keys missing in an older file keep their defaults).</summary>
    public static ClientSettings FromJson(string json) =>
        JsonSerializer.Deserialize<ClientSettings>(json) ?? new ClientSettings();

    public static InputBindings LoadBindings()
    {
        try
        {
            return InputBindings.FromJson(File.Exists(BindingsPath) ? File.ReadAllText(BindingsPath) : null);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return InputBindings.Defaults();
        }
    }

    public static void SaveBindings(InputBindings b) => Write(BindingsPath, b.ToJson());

    private static void Write(string path, string text)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"could not save {path}: {e.Message}");
        }
    }
}
