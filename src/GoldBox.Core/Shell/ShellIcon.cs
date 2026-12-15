using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Shell;

/// <summary>
/// The shell's combat icon editor (backlog step 18b, merge step 11; docs/plan/one-engine-survey.md section 2.12):
/// <see cref="IconEditor"/>'s menus (PoR 0x1D1AC, Curse <c>tpov_00a7:3ec6</c>, SotSB <c>tpov_00ef:3dfc</c>; Pools of
/// Darkness's <c>tpov_0075:3d36</c> is the same editor on its record) as menu lines through <see cref="IShellUi"/>:
/// PARTS COLOR-1 COLOR-2 SIZE EXIT; HEAD WEAPON EXIT; the six colour bytes; the other size, KEEP, EXIT; NEXT PREV KEEP
/// EXIT. Escape is EXIT. After the main menu's EXIT the question "IS THIS ICON OK?": yes ends, no starts again from
/// the icon as it is. Creation's last step and Alter's ICON on stacks without their own icon page.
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

    /// <summary>The editor on <paramref name="c"/> until its question is answered yes; <paramref name="show"/> before each
    /// menu (the front end's icon preview; null: none).</summary>
    public static void Run(IShellUi ui, EclCharacter c, Action? show = null)
    {
        var ed = new IconEditor(c);
        while (true)
        {
            show?.Invoke();
            var (words, keys) = Menu(ed);
            var a = ui.MenuLine(null, words, new ShellMenuKeys { Hotkeys = keys });
            char k = a is int i && i >= 0 && i < keys.Length ? keys[i] : '\0';
            if (!ed.Key(k))
                continue;
            show?.Invoke();
            if (ui.YesNo(OkQuestion))
                return;
            ed.Restart();
        }
    }
}
