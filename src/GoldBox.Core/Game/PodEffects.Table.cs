using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// PoD's effect handler table (docs/re/pod-effects.md section 1), read off the program under emulation
// (tools/scripts/pod_handler_oracle.py, PodEffectHandlerTests).
public sealed partial class PodEffects
{
    /// <summary>
    /// PoD DS:A7E6 + 4·id after the builder tpov_007c:32f6: each id's handler, as its tpov_007c offset (four hex digits)
    /// or a full unit:offset outside the unit (id 0x75: tpov_00a1:4c33, the combat unit). Ids 0x53, 0x54, 0x55, 0x5A,
    /// 0x5B, 0x60 and 0x7C stay nil after this builder (SotSB's spell-table builder sets two such ids: the PoD
    /// spell unit's builder tpov_00bb:6dfb is lane E's; <c>[?]</c> until it is run); ids above 0x7F are nil.
    /// </summary>
    public static readonly IReadOnlyDictionary<int, string> Table = new Dictionary<int, string>
    {
        [0x01] = "0128", [0x02] = "013e", [0x03] = "017a", [0x04] = "020f", [0x05] = "328d", [0x06] = "0230",
        [0x07] = "0244", [0x08] = "027e", [0x09] = "02b9", [0x0A] = "02f4", [0x0B] = "031b", [0x0C] = "03ff",
        [0x0D] = "0406", [0x0E] = "0424", [0x0F] = "042b", [0x10] = "04b3", [0x11] = "04ba", [0x12] = "04f1",
        [0x13] = "328d", [0x14] = "051b", [0x15] = "0542", [0x16] = "060d", [0x17] = "068b", [0x18] = "328d",
        [0x19] = "0886", [0x1A] = "08b6", [0x1B] = "00f5", [0x1C] = "0903", [0x1D] = "09e5", [0x1E] = "0a11",
        [0x1F] = "00f5", [0x20] = "0aea", [0x21] = "0bb2", [0x22] = "0be1", [0x23] = "0c4a", [0x24] = "0e16",
        [0x25] = "0e2d", [0x26] = "03ff", [0x27] = "0e5b", [0x28] = "0ed5", [0x29] = "0fee", [0x2A] = "1030",
        [0x2B] = "105c", [0x2C] = "10f1", [0x2D] = "027e", [0x2E] = "02b9", [0x2F] = "119e", [0x30] = "11c1",
        [0x31] = "11e4", [0x32] = "1237", [0x33] = "00f5", [0x34] = "00f5", [0x35] = "00f5", [0x36] = "126e",
        [0x37] = "12a5", [0x38] = "12ac", [0x39] = "12f6", [0x3A] = "134e", [0x3B] = "152f", [0x3C] = "15aa",
        [0x3D] = "15b8", [0x3E] = "161f", [0x3F] = "1672", [0x40] = "1760", [0x41] = "178e", [0x42] = "17f2",
        [0x43] = "1841", [0x44] = "18ad", [0x45] = "19aa", [0x46] = "1a05", [0x47] = "1b4e", [0x48] = "1b7a",
        [0x49] = "1b81", [0x4A] = "1ba0", [0x4B] = "1bba", [0x4C] = "1c1f", [0x4D] = "1c42", [0x4E] = "1da3",
        [0x4F] = "1db6", [0x50] = "1ec3", [0x51] = "1f06", [0x52] = "1f52", [0x56] = "1fa3", [0x57] = "328d",
        [0x58] = "1fbe", [0x59] = "2003", [0x5C] = "2054", [0x5D] = "206a", [0x5E] = "2078", [0x5F] = "2100",
        [0x61] = "212c", [0x62] = "21ad", [0x63] = "21cc", [0x64] = "2209", [0x65] = "2827", [0x66] = "284f",
        [0x67] = "2877", [0x68] = "2885", [0x69] = "28ea", [0x6A] = "295c", [0x6B] = "297a", [0x6C] = "2a92",
        [0x6D] = "328d", [0x6E] = "2af7", [0x6F] = "2b2a", [0x70] = "2b79", [0x71] = "2c10", [0x72] = "2c72",
        [0x73] = "2e7e", [0x74] = "2ee2", [0x75] = "tpov_00a1:4c33", [0x76] = "30df", [0x77] = "30fe",
        [0x78] = "319d", [0x79] = "31bc", [0x7A] = "3221", [0x7B] = "3240", [0x7D] = "326a", [0x7E] = "3278",
        [0x7F] = "3294",
    };

    /// <summary>The PoD handlers that are empty routines (<c>push bp / mov bp,sp / pop bp / retf 0Ah</c>), each run
    /// by its ids' oracle cases with nothing changed:
    /// PoD tpov_007c:328d (ids 5, 0x13, 0x18, 0x57, 0x6D);
    /// PoD tpov_007c:03ff (0x0C, 0x26);
    /// PoD tpov_007c:0424 (0x0E);
    /// PoD tpov_007c:04b3 (0x10);
    /// PoD tpov_007c:12a5 (0x37);
    /// PoD tpov_007c:152f (0x3B);
    /// PoD tpov_007c:1b7a (0x48).
    /// PoD tpov_007c:3913, the unit's last routine, is empty too (the unit's init; no table entry).</summary>
    public static readonly string[] EmptyRoutines = ["328d", "03ff", "0424", "04b3", "12a5", "152f", "1b7a"];

    // The trigger classes (tpov_00e2:04dd), the per-id trigger :026d with its aura set and magic resistance :0406 are
    // lane E's port (tpov_00e2); pod_handler_oracle.py still records them ("classes", "auraSet") for its tests.
}
