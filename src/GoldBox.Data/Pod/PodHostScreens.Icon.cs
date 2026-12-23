using GoldBox.Core.Ecl;
using GoldBox.Core.Shell;

namespace GoldBox.Data.Pod;

/// <summary>
/// The icon editor on the host: Create's step after the name and the camp Alter's Icon. Pools of Darkness's
/// <c>tpov_0075:3d36</c> is the same editor as the other games' on its record (docs/re/pod-start-menu.md section 3), so
/// the shell's (<see cref="ShellIcon"/>) runs it.
/// </summary>
public static partial class PodHostScreens
{
    /// <summary>The shell's icon editor on <paramref name="c"/> until its question is answered yes.</summary>
    public static void IconEditor(PodGame g, EclCharacter c)
    {
        if (g.IsDqk)
            ShellFigure.Run(g.Player, c, DqkFigures);
        else
            ShellIcon.Run(g.Player, c);
    }

    /// <summary>The figures of Dark Queen's grid (0x3AA30: seven rows of seven, CBODY 0..48).</summary>
    public const int DqkFigures = 49;
}
