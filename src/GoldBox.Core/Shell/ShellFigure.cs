using GoldBox.Core.Ecl;

namespace GoldBox.Core.Shell;

/// <summary>
/// The choice of a whole fight figure, Dark Queen of Krynn's in place of <see cref="ShellIcon"/>'s parts and colours
/// (her 0x3B1B1): a grid of all figures with the character's marked, KEEP takes the marked one and EXIT the one before.
/// The program moves the mark with the arrows; ours has NEXT, PREV and DOWN (a row) on the menu line.
/// </summary>
public static class ShellFigure
{
    public const int Columns = 7;

    private static readonly string[] Words = ["NEXT", "PREV", "DOWN", "KEEP", "EXIT"];
    private const string Keys = "NPDKE";

    /// <summary>The choice on <paramref name="c"/> among figures 0 to <paramref name="count"/> - 1.</summary>
    public static void Run(IShellUi ui, EclCharacter c, int count)
    {
        var old = (byte[])c.Record.Clone();
        byte before = (byte)c[CreatureField.IconBody];
        int? lit = 0;
        while (true)
        {
            int at = c[CreatureField.IconBody];
            char k = ui.IconMenu(new ShellIconPage(c, old, Words, Keys) { Lit = lit, Figures = count }) is int i && i >= 0 && i < Keys.Length ? Keys[i] : 'E';
            lit = null;
            switch (k)
            {
                case 'K':
                    return;
                case 'E':
                    c[CreatureField.IconBody] = before;
                    return;
                default:
                    int step = k == 'N' ? 1 : k == 'P' ? count - 1 : Columns;
                    c[CreatureField.IconBody] = (byte)((at + step) % count);
                    break;
            }
        }
    }
}
