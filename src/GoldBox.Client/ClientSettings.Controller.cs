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
}
