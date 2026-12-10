using GoldBox.Client.Input;
using GoldBox.Core.Explore;

namespace GoldBox.Client.Screens;

/// <summary>
/// The first start (no game folder set, or the set one cannot be played): not a screen of the original. It says what
/// is wrong (<paramref name="problem"/>) and lets the player pick their Pool of Radiance or Curse of the Azure Bonds (DOS) folder with the folder
/// picker (<see cref="FolderPickerScreen"/>) by keyboard, mouse or pad. A folder without START.EXE and GAME.OVR is
/// refused here; one with them goes to <paramref name="use"/> (the Client saves it and starts again, which imports it).
/// Cancel or QUIT closes the window. There is no game font yet, so it draws with the readable font
/// (<see cref="Font"/>).
/// </summary>
public sealed class SetupScreen(IScreenHost host, string problem, string start, Action<string> use) : IScreen
{
    private const int FirstChoiceRow = 18;
    private static readonly string[] Choices = ["CHOOSE THE GAME FOLDER", "QUIT"];

    private int _selected;
    private string _note = "";

    /// <summary>A font with no game glyphs: the readable font's characters, plus '_' and '\' for folder names.</summary>
    public static TextFont Font { get; } = MakeFont();

    private static TextFont MakeFont()
    {
        var glyphs = new byte[64 * 8];
        // '\' (0x5C, glyph 28) and '_' (0x5F, glyph 31): not in the readable font, both common in folder names.
        byte[] backslash = [0xC0, 0x60, 0x30, 0x18, 0x0C, 0x06, 0x00, 0x00];
        backslash.CopyTo(glyphs, 28 * 8);
        glyphs[31 * 8 + 7] = 0xFE;
        return new TextFont(glyphs) { Readable = ReadableFont.Instance };
    }

    /// <summary>Whether <paramref name="dir"/> holds the two program files of Pool of Radiance for DOS (any case).</summary>
    public static bool LooksLikeGame(string dir)
    {
        try
        {
            var names = Directory.EnumerateFiles(dir).Select(f => Path.GetFileName(f).ToUpperInvariant()).ToHashSet();
            return names.Contains("START.EXE") && names.Contains("GAME.OVR");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return false;
        }
    }

    /// <summary>The note under the choices (tests).</summary>
    internal string Note => _note;

    private void Pick(string? dir)
    {
        if (dir is null)
            return;
        if (!LooksLikeGame(dir))
        {
            _note = "NO START.EXE AND GAME.OVR IN " + FolderBrowser.Shorten(dir, 14);
            return;
        }
        // Pool of Radiance and Curse of the Azure Bonds play from their folders (PLAN step 1 G9); another Gold Box game's
        // folder (Silver Blades) has the same two files: name it instead of failing later.
        if (GoldBox.Data.Games.GameDetector.Detect(dir).Game is { } other && other != GoldBox.Data.Games.GameProfiles.Por
            && other != GoldBox.Data.Games.GameProfiles.Cotab)
        {
            _note = "THAT IS " + other.Title.ToUpperInvariant() + ", NOT PLAYABLE YET";
            return;
        }
        _note = "";
        use(dir);
    }

    private void Do()
    {
        if (_selected == 0)
            host.Push(new FolderPickerScreen(Font, host, start, Pick, "GAME (DOS) FOLDER", defaultLabel: null,
                writable: false, newFolder: false));
        else
            host.Quit();
    }

    public GameAction? MapClick(ScreenClick click)
    {
        if (click.Right)
            return GameAction.Cancel;
        int i = click.Y / 8 - FirstChoiceRow;
        if (i >= 0 && i < Choices.Length)
        {
            _selected = i;
            return GameAction.Confirm;
        }
        return null;
    }

    public void Hover(int x, int y)
    {
        int i = y / 8 - FirstChoiceRow;
        if (i >= 0 && i < Choices.Length)
            _selected = i;
    }

    public void Update(ActionInput input)
    {
        if (input.Pressed(GameAction.Cancel))
        {
            host.Quit();
            return;
        }
        if (input.Pressed(GameAction.MenuUp) || input.Pressed(GameAction.MenuDown))
            _selected = (_selected + 1) % Choices.Length;
        if (input.Pressed(GameAction.Confirm))
            Do();
    }

    /// <summary><paramref name="text"/> cut into lines of at most <paramref name="width"/> characters at spaces.</summary>
    internal static List<string> Wrap(string text, int width)
    {
        var lines = new List<string>();
        var line = "";
        foreach (var word in text.ToUpperInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var w = word;
            while (w.Length > width)
            {
                if (line.Length > 0)
                {
                    lines.Add(line);
                    line = "";
                }
                lines.Add(w[..width]);
                w = w[width..];
            }
            if (line.Length == 0)
                line = w;
            else if (line.Length + 1 + w.Length <= width)
                line += " " + w;
            else
            {
                lines.Add(line);
                line = w;
            }
        }
        if (line.Length > 0)
            lines.Add(line);
        return lines;
    }

    public void Draw(IndexedFrame f, ActionInput input)
    {
        f.Clear(0);
        Chrome.Box(f, 0, 0, 39, 24);
        Chrome.Text(f, Font, 2, 1, "OPENGOLDBOX", Chrome.White);
        int row = 3;
        foreach (var l in Wrap(problem, 36).Take(5))
            Chrome.Text(f, Font, 2, row++, l, Chrome.LightRed);
        row++;
        foreach (var l in Wrap("Choose the folder of your Pool of Radiance (v1.3) or Curse of the Azure Bonds for DOS: the one that holds START.EXE "
                     + "and GAME.OVR. It is imported once on the next start; nothing in it is changed.", 36))
            Chrome.Text(f, Font, 2, row++, l, Chrome.Green);
        for (int i = 0; i < Choices.Length; i++)
        {
            Chrome.Text(f, Font, 3, FirstChoiceRow + i, Choices[i], i == _selected ? Chrome.White : Chrome.Green);
            if (i == _selected)
                Chrome.Text(f, Font, 1, FirstChoiceRow + i, ">", Chrome.Yellow);
        }
        if (_note.Length > 0)
            foreach (var (l, i) in Wrap(_note, 36).Take(2).Select((l, i) => (l, i)))
                Chrome.Text(f, Font, 2, 21 + i, l, Chrome.Yellow);
    }
}
