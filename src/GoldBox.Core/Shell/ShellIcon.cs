using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Shell;

/// <summary>
/// The shell's combat icon editor (backlog step 18b, merge step 11; docs/plan/one-engine-survey.md section 2.12):
/// <see cref="IconEditor"/>'s menus (PoR 0x1D1AC, Curse <c>tpov_00a7:3ec6</c>, SotSB <c>tpov_00ef:3dfc</c>; Pools of
/// Darkness's <c>tpov_0075:3d36</c> is the same editor on its record) as menu lines through <see cref="IShellUi"/>:
/// PARTS COLOR-1 COLOR-2 SIZE EXIT; HEAD WEAPON EXIT; the six colour bytes; the other size, KEEP, EXIT; NEXT PREV KEEP
/// EXIT. Escape is EXIT. After the main menu's EXIT the question "IS THIS ICON OK? ": yes ends, no starts again from
/// the icon as it is. Creation's last step and the camp Alter's ICON, for every game.
/// </summary>
public static class ShellIcon
{
    /// <summary>The words and hotkeys (<see cref="IconEditor.Key"/>) of a menu.</summary>
    public static (IReadOnlyList<string> Words, string Keys) Menu(IconEditor ed) => ed.State switch
    {
        IconEditor.Menu.Parts => (["HEAD", "WEAPON", "EXIT"], "HWE"),
        IconEditor.Menu.Colours => (["BODY", "ARM", "LEG", ed.HighNibble ? "FACE" : "HAIR", "SHIELD", "WEAPON", "EXIT"],
            ed.HighNibble ? "BALFSWE" : "BALHSWE"),
        IconEditor.Menu.Size => ([ed.OffersSmall ? "SMALL" : "LARGE", "KEEP", "EXIT"], ed.OffersSmall ? "SKE" : "LKE"),
        IconEditor.Menu.Step => (["NEXT", "PREV", "KEEP", "EXIT"], "NPKE"),
        _ => (["PARTS", "COLOR-1", "COLOR-2", "SIZE", "EXIT"], "P12SE"),
    };

    public const string OkQuestion = "IS THIS ICON OK?";

    /// <summary>The editor on <paramref name="c"/> until its question is answered yes. The page shows the icon as it was
    /// when the editor (or its last round) began and as it is now.</summary>
    public static void Run(IShellUi ui, EclCharacter c)
    {
        var ed = new IconEditor(c);
        var old = (byte[])c.Record.Clone();
        IconEditor.Menu? shown = null;
        while (true)
        {
            var (words, keys) = Menu(ed);
            var page = new ShellIconPage(c, old, words, keys) { Lit = ed.State == shown ? null : 0 };
            shown = ed.State;
            char k = ui.IconMenu(page) is int i && i >= 0 && i < keys.Length ? keys[i] : '\0';
            if (!ed.Key(k))
                continue;
            if (ui.IconQuestion(page, OkQuestion))
                return;
            ed.Restart();
            shown = null;
            old = (byte[])c.Record.Clone();
        }
    }
}

/// <summary>The icon editor's page: the character as it is now, its record when the round began, the menu's words and their
/// hotkeys.</summary>
public sealed record ShellIconPage(EclCharacter Character, byte[] OldRecord, IReadOnlyList<string> Words, string Hotkeys)
{
    /// <summary>The word to light (another menu has opened), or null: as it was.</summary>
    public int? Lit { get; init; }

    /// <summary>The page is a grid of this many whole figures (<see cref="ShellFigure"/>); 0: the old and the new icon.</summary>
    public int Figures { get; init; }
}
