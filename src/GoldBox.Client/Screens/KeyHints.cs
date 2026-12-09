using GoldBox.Client.Input;

namespace GoldBox.Client.Screens;

/// <summary>
/// Option KEY HINTS (<see cref="ClientSettings.KeyHints"/>, decided s135; off = original): whether the Client's hint
/// lines are drawn over the program's screens for the device used last. The pad's and the mouse's always are (the
/// originals name no pad button or click: full controller support, s6); the keyboard's only with the option on.
/// </summary>
public static class KeyHints
{
    /// <summary>The Client's settings (read live, so an OPTIONS change applies at once); null = off.</summary>
    public static ClientSettings? Settings { get; set; }

    /// <summary>The hints for <paramref name="input"/>'s last device are drawn.</summary>
    public static bool Shown(ActionInput input) => Shown(input.LastDevice, Settings);

    /// <summary>The hints for <paramref name="device"/> are drawn under <paramref name="settings"/> (null = off).</summary>
    public static bool Shown(InputDevice device, ClientSettings? settings) =>
        device != InputDevice.Keyboard || settings?.KeyHints == true;
}
