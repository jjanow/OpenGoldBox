namespace GoldBox.Client.Play;

// Death Knights of Krynn's text opcodes: what EncounterHost leaves to the player.
public sealed partial class ClientPlayer
{
    /// <summary>
    /// WAITKEY (0x1D, 1024 times in the scripts) for a module without the program's "Press button" line, which
    /// <see cref="GoldBox.Core.Game.EncounterHost.WaitKey"/> shows as a one-entry menu. The text stays (<c>tpov_002f:1b5f</c>).
    /// </summary>
    public void WaitKey() => runner.Ask(new KeyRequest(Resources.Texts[Msg.PressAnyKey]));

    /// <summary>CLEARTEXT (0x23, <c>tpov_002f:2859</c>): the text window cleared, the cursor at its start; the journal's next message starts.</summary>
    public void ClearTextWindow()
    {
        Text.Clear();
        Journal.NewMessage();
    }
}
