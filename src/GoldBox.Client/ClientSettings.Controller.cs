using GoldBox.Client.Input;

namespace GoldBox.Client;

public sealed partial class ClientSettings
{
    /// <summary>
    /// Option, off = as built (null, AUTO; docs/qol-plan.md "Lane I: PAD", user s80): the pad that drives the game when
    /// several are connected, key <c>"Pad"</c>: <c>{"Name": …, "Identifier": …, "Slot": n}</c> as MonoGame names the
    /// pad (<see cref="PadChoice"/>). Null or an empty name and identifier = AUTO, the first connected pad. When the
    /// pad is not connected the game reads AUTO's pick, and the pad again once it is back (<see cref="PadSelection"/>).
    /// Changed on the OPTIONS page's PAD row (CONTROLLER group).
    /// </summary>
    public PadChoice? Pad { get; set; }

    /// <summary>The choice the game reads: null for AUTO (also for an empty setting).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public PadChoice? PadChoice => Pad is { Empty: false } p ? p : null;

    /// <summary>
    /// A preference, on by default (s207; first added s135, the G6 "Next" item): while the keyboard is the input the
    /// Client draws its own key hints over the program's screens: the list pages' "ARROWS ENTER OK ESC BACK" line, the
    /// menus' "ENTER OK ESC BACK" and "HOME/END: WHO", and the exploring screen's help lines. No original draws them.
    /// The pad's and the mouse's hints are drawn whatever this says (full controller support, s6: the original names no
    /// pad button or click). Changed on the OPTIONS page's KEY HINTS row (CONTROLLER group) or with
    /// <c>--key-hints</c> / <c>--no-key-hints</c>.
    /// </summary>
    public bool KeyHints { get; set; } = true;
}
