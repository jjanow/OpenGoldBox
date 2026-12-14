using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Data.Pod;

/// <summary>
/// The icon editor PoD <c>tpov_0075:3d36</c> (lane M2's <see cref="PodIconEditor"/>, docs/re/pod-start-menu.md section 3)
/// on the host (s176 lane W3): Create's step after the name and the camp Alter's Icon (word 3). Each menu is the state's
/// line DS:3191 + 0x2E·state (<c>PartyMsg.IconMenu1..5</c>) restricted to <see cref="PodIconEditor.Words"/>, through
/// <see cref="IPodPlayer.KeyMenu"/> (an extended answer is ignored, Escape included, as the program); main's Exit asks
/// DS:1D4E (<c>PartyMsg.IconOk</c>, Yes / No, default Yes): Yes ends, No starts again from the record. The preview
/// (PoD <c>tpov_0075:3a62</c> / <c>:3b04</c>, <see cref="PodIconPreview"/>) is not drawn by the Client yet [?].
/// </summary>
public static partial class PodHostScreens
{
    /// <summary>The editor's default lines (word 0.. of each state) for a module without the catalogue.</summary>
    private static readonly string[][] IconLines =
    [
        [],
        ["Parts", "1st-color", "2nd-color", "Size", "Exit"],
        ["Head", "Weapon", "Exit"],
        ["Weapon", "Body", "Hair", "Face", "Shield", "Arm", "Leg", "Exit"],
        ["Small", "Large", "Keep", "Exit"],
        ["Next", "Prev", "Keep", "Exit"],
    ];

    /// <summary>PoD <c>tpov_0075:3d36</c> on <paramref name="c"/> until its question is answered Yes.</summary>
    public static void IconEditor(PodGame g, EclCharacter c)
    {
        var p = g.Player;
        var ed = new PodIconEditor(c);
        while (true)
        {
            while (!ed.Done)
            {
                int k = (int)ed.State;
                var line = Text(g, $"PartyMsg.IconMenu{k}", "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (line.Length < IconLines[k].Length)
                    line = IconLines[k];
                var shown = ed.Words;
                var (a, ext) = p.KeyMenu(null, shown.Select(i => i < line.Length ? line[i] : i.ToString()).ToList());
                ed.Key(ext ? a : shown[Math.Clamp(a, 0, shown.Count - 1)], ext);
            }
            if (YesNo(g, Text(g, "PartyMsg.IconOk", "Is this icon ok? "), 0)) // tpov_0075:4385: DS:5362, Yes lit
                return;
            ed.Restart();
        }
    }
}
