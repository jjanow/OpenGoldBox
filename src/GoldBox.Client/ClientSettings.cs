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
    /// The animation speed (<see cref="Play.AnimationSpeed"/>), key <c>"AnimationSpeed"</c>: <c>"slowest"</c> (x3),
    /// <c>"slower"</c> (x2), <c>"normal"</c> (default, the program's timings), <c>"faster"</c> (x0.5), <c>"fastest"</c>
    /// (x0.25) or <c>"instant"</c>. It scales the fixed delays the game speed does not (flights, hit pictures, the attack
    /// pose, steps, picture loops); the game speed itself is the party's, kept in the save. Changed with
    /// <c>--anim-speed</c> or the OPTIONS page's ANIMATION row; an unknown word reads as Normal (the older word
    /// <c>"original"</c> too).
    /// </summary>
    public string AnimationSpeed { get; set; } = "normal";

    /// <summary>The animation speed as a choice (Normal for an unknown word).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Play.AnimationSpeed AnimationSpeedChoice
    {
        get => Play.AnimationTiming.Parse(AnimationSpeed) ?? Play.AnimationSpeed.Normal;
        set => AnimationSpeed = Play.AnimationTiming.Word(value);
    }

    /// <summary>A display preference, off by default: show the 320×200 screen stretched to 4:3 (pixels 1.2 times taller,
    /// as on a CRT). Changed on the OPTIONS page's STRETCH 4:3 row (DISPLAY) or with <c>--stretch</c> / <c>--no-stretch</c>.</summary>
    public bool Stretch43 { get; set; }

    /// <summary>
    /// A player option, on by default (user, s207; OPTIONS page, GENERAL, SKIP PAUSES): Confirm (or a click) ends a
    /// message pause early, and keys pressed during a pause are dropped. Off is the original: a pause cannot be cut
    /// short and a key pressed meanwhile waits for the next key read, which keeps only the last one
    /// (docs/re/view3d.md "Keys while the program is busy").
    /// </summary>
    public bool SkipPauses { get; set; } = true;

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

    /// <summary>Settings from the file's text (keys missing in an older file keep their defaults; keys of removed settings,
    /// such as s207's AfterDefeatMenu, EndingPagesWait, ProgramWord, SaveList, MoreSaveSlots, SaveBackups and Journal,
    /// are ignored; the older value words read as their new names, <see cref="AnimationSpeedChoice"/>,
    /// <see cref="ScalingChoice"/>).</summary>
    public static ClientSettings FromJson(string json)
    {
        var s = JsonSerializer.Deserialize<ClientSettings>(json) ?? new ClientSettings();
        s.AnimationSpeedChoice = s.AnimationSpeedChoice; // the older "original" (and any unknown word) as its new word
        s.ScalingChoice = s.ScalingChoice;
        return s;
    }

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
