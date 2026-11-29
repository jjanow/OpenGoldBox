namespace GoldBox.Client.Play;

/// <summary>
/// QoL SAVE ANYWHERE's word on the area's command line (docs/saves-qol.md): with the option on, <see cref="Word"/> is
/// added after the program's words so the mouse can click it (keyboard F5, pad right stick up: <c>GameAction.SaveAnywhere</c>; also the controls screen's SAVE GAME row).
/// The program's words, their order and hotkeys are untouched; with the option off the line is the program's.
/// </summary>
public static class SaveCommand
{
    public const string Word = "SAVE";

    /// <summary>The command line with the SAVE word when the option is on.</summary>
    public static string[] Line(string[] words, ClientPlayer player) =>
        player.SaveAnywhereOn && words.Sum(w => w.Length + 1) + Word.Length <= 40 ? [.. words, Word] : words;
}
