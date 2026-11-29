namespace GoldBox.Client.Input;

/// <summary>
/// One of MonoGame's pad slots this frame: whether a pad is in it, and its name and identifier as MonoGame gives them
/// (<c>GamePadCapabilities.DisplayName</c> / <c>Identifier</c>; under SDL the controller name and its GUID, which
/// come from the vendor and product: two pads of one model have the same of both).
/// </summary>
public readonly record struct PadInfo(int Slot, bool Connected, string Name, string Identifier);

/// <summary>
/// The pad the player picked on the PAD row (<see cref="ClientSettings.Pad"/>): its name and identifier, and the slot
/// it was in, which only tells apart two connected pads with the same name and identifier.
/// </summary>
public sealed record PadChoice(string Name, string Identifier, int Slot)
{
    /// <summary>No name and no identifier: reads as AUTO (a hand-edited or damaged setting).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Empty => string.IsNullOrEmpty(Name) && string.IsNullOrEmpty(Identifier);

    /// <summary>The choice for a connected pad.</summary>
    public static PadChoice Of(PadInfo pad) => new(pad.Name, pad.Identifier, pad.Slot);

    /// <summary>Same model (name and identifier) as <paramref name="pad"/>.</summary>
    public bool Matches(PadInfo pad) => pad.Name == Name && pad.Identifier == Identifier;
}

/// <summary>
/// Which pad drives the game (the PAD option, docs/qol-plan.md "Lane I: PAD"): a pure rule, read every frame, so a
/// pad that is unplugged gives way at once and one plugged back in is taken again with no step of its own.
/// </summary>
public static class PadSelection
{
    /// <summary>
    /// The slot to read: with no choice (AUTO, the default and the Client as before) the first connected pad, as
    /// <see cref="GoldBoxGame.FirstConnectedPad"/>; with a choice, the connected pad of that name and identifier
    /// (of several such, the one in the remembered slot), or AUTO's pick when it is not connected (also when several
    /// match and none is in that slot: the pads cannot be told apart). Null when no pad is connected.
    /// </summary>
    public static int? Select(IReadOnlyList<PadInfo> pads, PadChoice? choice)
    {
        int? first = null;
        int? only = null;
        int matches = 0;
        foreach (var p in pads)
        {
            if (!p.Connected)
                continue;
            first ??= p.Slot;
            if (choice is null || choice.Empty || !choice.Matches(p))
                continue;
            if (p.Slot == choice.Slot)
                return p.Slot;
            matches++;
            only = p.Slot;
        }
        return matches == 1 ? only : first;
    }

    /// <summary>
    /// The connected pads in slot order, each with its number as the PAD row and the controls screen show it (1 for
    /// the first connected, and so on; not the slot, which can skip after a reconnect).
    /// </summary>
    public static IReadOnlyList<(int Number, PadInfo Pad)> Numbered(IReadOnlyList<PadInfo> pads) =>
        [.. pads.Where(p => p.Connected).OrderBy(p => p.Slot).Select((p, i) => (i + 1, p))];

    /// <summary>A pad's name for the game font: upper case, printable ASCII only, "PAD" when it has none.</summary>
    public static string Label(string name)
    {
        var s = new string([.. name.ToUpperInvariant().Select(c => c is >= ' ' and <= '~' ? c : ' ')]).Trim();
        return s.Length == 0 ? "PAD" : s;
    }

    /// <summary>
    /// The PAD row's value: AUTO, the chosen pad's number and name while it drives the game, or its name and
    /// "(NOT CONNECTED)" while AUTO's pick stands in for it.
    /// </summary>
    public static string Shown(IReadOnlyList<PadInfo> pads, PadChoice? choice)
    {
        if (choice is null || choice.Empty)
            return "AUTO";
        int? slot = Select(pads, choice);
        foreach (var (number, pad) in Numbered(pads))
            if (pad.Slot == slot && choice.Matches(pad))
                return Label(number, pad);
        return Label(choice.Name) + " (NOT CONNECTED)";
    }

    /// <summary>"2 XBOX 360 CONTROLLER": the pad's number and name (<see cref="Numbered"/>).</summary>
    public static string Label(int number, PadInfo pad) => $"{number} {Label(pad.Name)}";
}
