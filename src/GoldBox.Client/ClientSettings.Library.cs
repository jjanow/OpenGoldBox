using System.Text.Json.Serialization;
using GoldBox.Data.Games;

namespace GoldBox.Client;

/// <summary>One game of the player's library (<see cref="ClientSettings.Games"/>): its DOS folder, its unpacked Amiga
/// disks (optional) and when it was last started from the main menu.</summary>
public sealed class LibraryGame
{
    /// <summary>The DOS game folder (START.EXE, GAME.OVR, ECL1.DAX …); null: not set up.</summary>
    public string? Folder { get; set; }

    /// <summary>The unpacked Amiga disks for the art overlay (as <c>--amiga</c>); null: DOS art only.</summary>
    public string? AmigaFolder { get; set; }

    /// <summary>The player's PDF of the game's journal (option JOURNAL PAGES, docs/journal.md); null: looked for beside the game.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? JournalPdf { get; set; }

    /// <summary>When the game was last started (UTC); null: never.</summary>
    public DateTime? LastPlayed { get; set; }
}

/// <summary>
/// The game library (backlog step 17, s168): a <see cref="LibraryGame"/> per game id (<see cref="GameProfile.Id"/>:
/// <c>por</c>, <c>cotab</c>, <c>sotsb</c>), the game last played, and the game this run plays. The main menu lists it;
/// <c>--game DIR</c> and ADD A GAME fill it. Settings files from before s168 held one <c>GameDirectory</c> and one
/// <c>AmigaDirectory</c>: <see cref="MigrateLibrary"/> moves them into the library on the first start.
/// </summary>
public sealed partial class ClientSettings
{
    /// <summary>The library, by game id.</summary>
    public Dictionary<string, LibraryGame> Games { get; set; } = new(StringComparer.Ordinal);

    /// <summary>The id of the game last started; the main menu's cursor starts on it and <c>--last</c> starts it.</summary>
    public string? LastGame { get; set; }

    /// <summary>Before s168: the one game folder. Read once by <see cref="MigrateLibrary"/>, then dropped from the file.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? GameDirectory { get; set; }

    /// <summary>Before s168: the one Amiga folder. Read once by <see cref="MigrateLibrary"/>, then dropped from the file.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AmigaDirectory { get; set; }

    /// <summary>The id of the game this run plays (not saved); null at the main menu and for a <c>--module</c> run.</summary>
    [JsonIgnore]
    public string? CurrentGame { get; set; }

    /// <summary>The library entry of <paramref name="id"/>, made when missing.</summary>
    public LibraryGame Entry(string id)
    {
        if (!Games.TryGetValue(id, out var e))
            Games[id] = e = new LibraryGame();
        return e;
    }

    /// <summary>The running game's Amiga folder (the OPTIONS page's AMIGA FOLDER row); null without a running game.</summary>
    [JsonIgnore]
    public string? CurrentAmigaDirectory
    {
        get => CurrentGame is { } id && Games.TryGetValue(id, out var e) ? e.AmigaFolder : null;
        set
        {
            if (CurrentGame is { } id)
                Entry(id).AmigaFolder = value;
        }
    }

    /// <summary>The running game's DOS folder; null without a running game.</summary>
    [JsonIgnore]
    public string? CurrentGameDirectory => CurrentGame is { } id && Games.TryGetValue(id, out var e) ? e.Folder : null;

    /// <summary>The DOS folder of <paramref name="id"/> when it is set and still there; else null.</summary>
    public string? ReadyFolder(string id) =>
        Games.TryGetValue(id, out var e) && e.Folder is { Length: > 0 } f && Directory.Exists(f) ? f : null;

    /// <summary>
    /// Moves a settings file's pre-s168 <see cref="GameDirectory"/> and <see cref="AmigaDirectory"/> into the library:
    /// the game folder under the game it holds (<see cref="GameDetector"/>), the Amiga folder under the game whose
    /// Amiga disks it holds (<paramref name="amigaGame"/>; it may differ from the DOS folder's game). The game folder
    /// becomes the last game played. A folder that is gone or names no game stays where it was, so nothing is lost.
    /// True when anything moved (the caller saves).
    /// </summary>
    public bool MigrateLibrary(Func<string, string?> amigaGame)
    {
        bool moved = false;
        if (GameDirectory is { Length: > 0 } dos && Directory.Exists(dos) && GameDetector.Detect(dos).Game is { Importable: true } g)
        {
            var e = Entry(g.Id);
            e.Folder ??= dos;
            LastGame ??= g.Id;
            GameDirectory = null;
            moved = true;
        }
        if (AmigaDirectory is { Length: > 0 } amiga && Directory.Exists(amiga) && amigaGame(amiga) is { } a)
        {
            Entry(a).AmigaFolder ??= amiga;
            AmigaDirectory = null;
            moved = true;
        }
        return moved;
    }
}
