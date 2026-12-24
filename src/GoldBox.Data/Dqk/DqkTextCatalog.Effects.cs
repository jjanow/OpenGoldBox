using System.Globalization;
using GoldBox.Core.Game;

namespace GoldBox.Data.Dqk;

// The lines of the effect handlers, named by their place in the data segment (DqkEffects), and Pools' handler lines (PodEffectTexts) under
// the same words of Dark Queen's program for the ids whose routine is Pools'.
public static partial class DqkTextCatalog
{
    /// <summary>A Pools handler's line → where Dark Queen's program has it (+ characters to skip: "is weakened" is two strings in
    /// Pools).</summary>
    public static readonly IReadOnlyDictionary<string, (int Place, int Skip)> PodHandlerLines = new Dictionary<string, (int, int)>
    {
        ["tpov_007c:0000"] = (0x830E, 0), ["tpov_007c:0162"] = (0x865C, 0), ["tpov_007c:05f7"] = (0x8322, 0), ["tpov_007c:067d"] = (0x8333, 0),
        ["tpov_007c:08f5"] = (0x8341, 0), ["tpov_007c:0a05"] = (0x867A, 0), ["tpov_007c:0ac9"] = (0x8686, 0), ["tpov_007c:0ad6"] = (0x8693, 0),
        ["tpov_007c:0c1c"] = (0x86A7, 0), ["tpov_007c:0c26"] = (0x86B1, 0), ["tpov_007c:0c32"] = (0x86BD, 0), ["tpov_007c:0c3f"] = (0x86CA, 0),
        ["tpov_007c:0e56"] = (0x834F, 0), ["tpov_007c:0f02"] = (0x8354, 0), ["tpov_007c:1053"] = (0x835E, 3), ["tpov_007c:133b"] = (0x8380, 0),
        ["tpov_007c:16a1"] = (0x86D5, 0), ["tpov_007c:177b"] = (0x86DF, 0), ["tpov_007c:1890"] = (0x86F2, 0), ["tpov_007c:18a0"] = (0x8702, 0),
        ["tpov_007c:19ed"] = (0x836A, 0), ["tpov_007c:19f6"] = (0x8393, 0), ["tpov_007c:1c35"] = (0x86BD, 0), ["tpov_007c:1f49"] = (0x83B3, 0),
        ["tpov_007c:21fc"] = (0x83BC, 0), ["tpov_007c:24bf"] = (0x83C9, 0), ["tpov_007c:24cc"] = (0x83D6, 0), ["tpov_007c:24e0"] = (0x83E9, 0),
        ["tpov_007c:2b6d"] = (0x8401, 0), ["tpov_007c:2c68"] = (0x8304, 0), ["tpov_007c:2e72"] = (0x870F, 0),
        ["tpov_00bb:651d"] = (0x872A, 0), ["tpov_00bb:6715"] = (0x873A, 0), ["tpov_00bb:6b5e"] = (0x874D, 0), ["tpov_00bb:685b"] = (0x8753, 0), ["tpov_00bb:6860"] = (0x8762, 0),
        ["tpov_00bb:6865"] = (0x8767, 0), ["tpov_00bb:686a"] = (0x8772, 0), ["ds:4025"] = (0x8674, 0), ["ds:488b"] = (0x6BAC, 0),
        ["ds:407c"] = (0x452B, 0), ["ds:5127"] = (0x6D11, 0),
    };

    private static void ReadEffectLines(byte[] exe, DqkRelease release, Dictionary<string, string> texts)
    {
        foreach (string place in DqkEffects.Lines)
        {
            var dot = place.Split('.');
            string text = LineAt(exe, release, int.Parse(dot[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture));
            int hole = text.IndexOf("%s", StringComparison.Ordinal); // the name or the word is the key's next piece, ".1" what follows it
            texts[PodEffectTexts.Key("dqk:" + place)] = dot.Length > 1 ? text[(hole + 2)..] : hole < 0 ? text : text[..hole];
        }
        foreach (var (key, (place, skip)) in PodHandlerLines)
        {
            string text = LineAt(exe, release, place)[skip..];
            int hole = text.IndexOf("%s", StringComparison.Ordinal);
            texts[PodEffectTexts.Key(key)] = hole < 0 ? text : text[..hole];
        }
    }
}
