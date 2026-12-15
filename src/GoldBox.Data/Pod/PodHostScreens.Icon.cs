using GoldBox.Core.Ecl;
using GoldBox.Core.Shell;

namespace GoldBox.Data.Pod;

/// <summary>
/// The icon editor on the host: Create's step after the name and the camp Alter's Icon. Pools of Darkness's
/// <c>tpov_0075:3d36</c> is the same editor as the other games' on its record (docs/re/pod-start-menu.md section 3), so
/// the shell's (<see cref="ShellIcon"/>, backlog step 18b merge step 11) runs it; the preview (PoD <c>tpov_0075:3a62</c>
/// / <c>:3b04</c>) is not drawn by the Client yet [?].
/// </summary>
public static partial class PodHostScreens
{
    /// <summary>The shell's icon editor on <paramref name="c"/> until its question is answered yes.</summary>
    public static void IconEditor(PodGame g, EclCharacter c) => ShellIcon.Run(g.Player, c);
}
