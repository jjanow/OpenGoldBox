using GoldBox.Client.Input;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client;

/// <summary>The CONTROLLER group's row on the OPTIONS page (docs/qol-plan.md "Lane I: PAD").</summary>
public sealed partial class SettingToggle
{
    /// <summary>
    /// Option <see cref="ClientSettings.Pad"/> (user s80; AUTO = as built): which pad drives the game. The row shows
    /// AUTO or the chosen pad (<see cref="PadSelection.Shown"/>); Confirm opens the <see cref="Screens.PadPickerScreen"/> (a list, so a pad player
    /// can never step themselves out of control), which saves the pick and hands it to <paramref name="apply"/> (the
    /// window's <see cref="GoldBoxGame.PadChoice"/>). <paramref name="pads"/>, <paramref name="state"/> and
    /// <paramref name="active"/> read the window's pads this frame.
    /// </summary>
    public static SettingToggle Pad(ClientSettings settings, Func<IReadOnlyList<PadInfo>> pads, Func<int, GamePadState> state,
        Func<int?> active, Action<PadChoice?>? apply = null, Action? saved = null) =>
        new("PAD",
            w => Fit(PadSelection.Shown(pads(), settings.PadChoice), w),
            (font, host) => new Screens.PadPickerScreen(font, host, pads, state, active, settings.PadChoice, chosen =>
            {
                settings.Pad = chosen;
                apply?.Invoke(chosen);
                (saved ?? settings.Save)();
            }),
            ["WHICH PAD DRIVES THE GAME; AUTO: THE", "FIRST CONNECTED; CONFIRM OPENS A LIST"])
        {
            Explanation = "WHICH CONTROLLER DRIVES THE GAME. AUTO: THE FIRST ONE CONNECTED. CONFIRM OPENS A LIST OF " +
                "THE CONNECTED PADS; A OR START ON ANOTHER PAD PICKS THAT PAD AT ONCE. A CHOSEN PAD THAT IS " +
                "UNPLUGGED GIVES WAY TO AUTO'S PICK UNTIL IT IS BACK. AUTO IS THE DEFAULT. OURS: NO GOLD BOX GAME " +
                "READS A PAD.",
        };

    /// <summary>
    /// QoL <see cref="ClientSettings.KeyHints"/> (decided s135; off = original): OFF (no key hints while the keyboard is
    /// the input, as the originals) or ON (the Client's key hint lines on menus, list pages and the exploring screen).
    /// The pad's and the mouse's hints stay either way. Each change is saved.
    /// </summary>
    public static SettingToggle KeyHints(ClientSettings settings, Action? saved = null) =>
        new("KEY HINTS", ["OFF", "ON"], () => settings.KeyHints ? 1 : 0, i =>
        {
            settings.KeyHints = i != 0;
            (saved ?? settings.Save)();
        },
            ["KEYBOARD: THE CLIENT'S KEY HINT LINES", "ON MENUS AND PAGES (PAD / MOUSE: ALWAYS)"])
        {
            Explanation = "ON: WHILE YOU PLAY WITH THE KEYBOARD, LINES NAMING THE KEYS (\"ENTER OK ESC BACK\", " +
                "\"HOME/END: WHO\", THE EXPLORING SCREEN'S MOVE / SEARCH / CAMP HELP) ARE DRAWN ON MENUS AND PAGES. " +
                "OFF: NONE, AS THE ORIGINAL GAMES. WITH THE PAD OR THE MOUSE THE HINTS FOR THEM ARE ALWAYS SHOWN. " +
                "OFF IS THE ORIGINAL GAME AND THE DEFAULT. OURS.",
        };

    private static string Fit(string s, int n) => s.Length > n ? s[..n] : s;
}
