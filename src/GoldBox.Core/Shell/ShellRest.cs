using GoldBox.Core.Game;

namespace GoldBox.Core.Shell;

/// <summary>
/// The shell's rest (backlog step 18b, merge step 2; docs/plan/one-engine-survey.md section 2.5): the rest-time menu
/// REST DAYS HOURS MINS ADD SUBTRACT EXIT on <see cref="RestTimeMenu"/>, asked through <see cref="IShellUi"/> on every
/// game. The rest itself stays the game's rule: PoR's, Curse's and SotSB's <see cref="CampRest"/>, Pools of Darkness's
/// <see cref="PodCampRest"/>; each calls <see cref="ICampRestUi.ChooseRestTime"/>, which the front ends answer here.
/// </summary>
public static class ShellRest
{
    /// <summary>The menu's words in order, each one's role (the order of every game's line: PoR DOS 0x244A5 "Rest daYs
    /// Hours Mins Inc Dec Exit", the Amiga's, Curse's CS:070A and PoD's "Rest Days Hours Mins Add Subtract Exit").</summary>
    public static readonly RestTimeMenu.Key[] Roles =
    [
        RestTimeMenu.Key.Rest, RestTimeMenu.Key.Days, RestTimeMenu.Key.Hours, RestTimeMenu.Key.Minutes,
        RestTimeMenu.Key.Inc, RestTimeMenu.Key.Dec, RestTimeMenu.Key.Exit,
    ];

    /// <summary>The 1992 games' words (Curse's and PoD's line), for a module that brings none.</summary>
    public static readonly IReadOnlyList<string> Words = ["Rest", "Days", "Hours", "Mins", "Add", "Subtract", "Exit"];

    /// <summary>The answers of Left and Right (no word's index), and the words Up and Down answer (Add, Subtract).</summary>
    public const int LeftAnswer = -30, RightAnswer = -31, Up = 4, Down = 5;

    /// <summary>
    /// The rest-time menu until Rest or Exit: <paramref name="show"/> draws the rest time with the highlighted word
    /// (<see cref="RestTimeMenu.Selected"/>) before each pick and once more after the last; the words' roles go by
    /// position (<see cref="Roles"/>; fewer than seven words: <see cref="Words"/>). Up adds, Down subtracts, Left and
    /// Right move the highlighted word, Confirm rests; Escape (null) or a word past the roles leaves. True: rest.
    /// </summary>
    public static bool ChooseRestTime(IShellUi ui, RestTimeMenu menu, Action<int> show, IReadOnlyList<string>? words = null,
        string? hotkeys = null)
    {
        if (words is null || words.Count != Roles.Length)
            words = Words;
        var keys = new ShellMenuKeys(Up: Up, Down: Down, Left: LeftAnswer, Right: RightAnswer, Confirm: 0) { Hotkeys = hotkeys };
        while (true)
        {
            show(menu.Selected);
            var key = Key(ui.MenuLine(null, words, keys));
            if (menu.Press(key) is { } rest)
            {
                // The line stays as the menu left it, its word lit, until the rest shows it again.
                show(menu.Selected);
                return rest;
            }
        }
    }

    /// <summary>A menu answer's key: a word's role, Left / Right, or Exit (null and anything else).</summary>
    public static RestTimeMenu.Key Key(int? answer) => answer switch
    {
        LeftAnswer => RestTimeMenu.Key.Left,
        RightAnswer => RestTimeMenu.Key.Right,
        int i when i >= 0 && i < Roles.Length => Roles[i],
        _ => RestTimeMenu.Key.Exit,
    };
}
