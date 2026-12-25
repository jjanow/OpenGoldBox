namespace GoldBox.Data.Module.Patches;

public static partial class ScriptPatches
{
    /// <summary>Gateway to the Savage Frontier v1.2 and v1.00 (docs/community-issues.md GSF-B2).</summary>
    private static ScriptPatch[] Gtsf =>
    [
        // Six guard posts leave four or five fighters and a captain fewer at the bridge, which starts with 22 and 5. Five
        // less six is -1, which the fight took for 255 captains; 27 less all the fallen (31) made the texts speak of a huge
        // force and Vaalgamon stay. The captains are now loaded only while fewer than five have fallen; the rest is counted
        // from 31, with every limit it is held against four higher.
        new()
        {
            Id = "gtsf-loudwater-bridge", Game = "gtsf", Releases = ["1.2"], Block = 15,
            Reason = "with all six guard posts of Loudwater beaten, the count of captains at the bridge fell below zero and filled the fight with them",
            Edits =
            [
                At(0x97E1, "03 01 79 7F 00 00 17", "03 01 3F 4C 00 05 18"),
                At(0x9997, "03 01 79 7F 00 00 17", "03 01 3F 4C 00 05 18"),
                At(0x9C5B, "00 1B", "00 1F"),
                At(0x8A2A, "00 0F", "00 13"),
                At(0x8A7E, "00 08", "00 0C"),
                At(0x8DDB, "00 0E", "00 12"),
                At(0x8E31, "00 08", "00 0C"),
                At(0x96C4, "00 07", "00 0B"),
            ],
        },
        // The same in v1.00, whose fighters were counted down the same way: v1.2 stops them at 22, here they are loaded only while
        // fewer than 22 have fallen.
        new()
        {
            Id = "gtsf-loudwater-bridge-v100", Game = "gtsf", Releases = ["1.0"], Block = 15,
            Reason = "with the guard posts of Loudwater beaten, the counts of fighters and captains at the bridge fell below zero and filled the fight with them",
            Edits =
            [
                At(0x97C4, "03 01 79 7F 00 00 0C 00 FF 00 00 00 FF 17", "03 01 3E 4C 00 16 0C 00 FF 00 00 00 FF 18"),
                At(0x9966, "03 01 79 7F 00 00 0C 00 FF 00 02 00 FF 17", "03 01 3E 4C 00 16 0C 00 FF 00 02 00 FF 18"),
                At(0x97E3, "03 01 79 7F 00 00 17", "03 01 3F 4C 00 05 18"),
                At(0x9985, "03 01 79 7F 00 00 17", "03 01 3F 4C 00 05 18"),
                At(0x9C58, "00 1B", "00 1F"),
                At(0x8A40, "00 0F", "00 13"),
                At(0x8A94, "00 08", "00 0C"),
                At(0x8DF1, "00 0E", "00 12"),
                At(0x8E47, "00 08", "00 0C"),
                At(0x96DA, "00 07", "00 0B"),
            ],
        },
    ];
}
