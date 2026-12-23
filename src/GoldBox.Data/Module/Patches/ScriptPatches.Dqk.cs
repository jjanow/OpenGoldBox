namespace GoldBox.Data.Module.Patches;

public static partial class ScriptPatches
{
    /// <summary>
    /// The Dark Queen of Krynn v1.0: faults v1.1 no longer has (docs/community-issues.md DQK-B1). The edits are ours, made
    /// from what each fault is; v1.1's changes of wording alone are left out.
    /// </summary>
    private static ScriptPatch[] Dqk =>
    [
        DqkPatch("dqk-hawkbluff-lift", 49, "Hawkbluff's lift asked a flag that has nothing to do with the answer, so it could stay shut for good",
            At(0x8691, "12 80 00 02", "01 01 60 AE"),
            // no: leave; clear the text; the book read already: leave; else on to the book
            At(0xAE60, "", "17 01 01 65 A6  12 80 00  02 01 69 A9  03 00 01 01 74 00  16 01 01 65 A6  01 01 9D 86")),
        new()
        {
            Id = "dqk-map38-door", Game = "dqk", Releases = ["1.0"], Target = PatchTarget.Map, Block = 38,
            Reason = "the room at (22,14) had no exit: a door to (22,15)",
            // wall N of (22,15), wall S of (22,14), then the two barriers
            Edits = [At(0x267, "10", "50"), At(0x54C, "10", "50"), At(0xB64, "02", "12"), At(0xB8B, "02", "03")],
        },
        // The spell list has Dispel Magic twice: 41 for mages, 46 for clerics. Each appended routine asks for the second
        // when the first isn't there.
        DqkPatch("dqk-orbs-dispel", 58, "a cleric's Dispel Magic was refused at the glowing orbs",
            At(0x9489, "02 01 28 AC", "02 01 82 AC"),
            At(0xAC82, "", "02 01 28 AC  16 13  09 00 2E 01 BF 00  01 01 28 AC")),
        DqkPatch("dqk-door-dispel", 59, "a cleric's Dispel Magic was refused at the sealed door",
            At(0x9B9F, "02 01 D9 AB", "02 01 2E AC"),
            At(0xAC2E, "", "02 01 D9 AB  16 13  03 01 BF 00 00 29  17 13  09 00 2E 01 BF 00  01 01 D9 AB")),
        DqkPatch("dqk-coffer-dispel", 61, "a cleric's Dispel Magic was refused at the gnomes' containers",
            At(0x9EB9, "02 01 2B AB", "02 01 80 AB"),
            At(0xAB80, "", "02 01 2B AB  16 13  09 00 2E 01 BF 00  01 01 2B AB")),
        DqkPatch("dqk-coffer-member", 61, "what is in the container took a member other than the one who opened it",
            At(0xA1DE, "0A 01 C8 00", "29 29 29 29")),
        DqkPatch("dqk-guarded-square", 43, "the party could walk past the coffin's guards from the other side",
            At(0x98A8, "14 01 CB 00", "01 01 3D 9D"),
            // Two rooms print the same text (but for a comma); the second now borrows the first's, which frees the space for the check.
            At(0x9987, "C0 9B", "2F 9D"),
            At(0x9C0D, "09", "13"),
            At(0x9D27, "09 00 00 01 39 00 12 80 44",
                "02 01 C0 9B  01 01 74 9D" +
                "02 01 C0 9B  09 00 41 01 BF 00  01 01 13 9C" +
                "14 01 CB 00 00 0E 01 11 00 00 00  16 01 01 5C 9D  14 01 CB 00 00 00 01 11 00 00 01  01 01 B3 98" +
                "09 00 25 01 BF 00  02 01 2B AE  17 00  09 00 FF 01 03 00  00", "4911A306")),
        DqkPatch("dqk-new-aurim-count", 27, "a count another area left behind made the elves' questions end too soon",
            At(0x8F7C, "02 01 41 A8", "02 01 B6 A9"),
            At(0xA9B6, "", "09 00 00 01 B5 00  01 01 41 A8")),
        DqkPatch("dqk-visit-flag", 51, "a flag of an earlier visit was left standing",
            At(0x92E1, "09 00 04 01", "01 01 58 AA"),
            At(0xAA58, "", "09 00 04 01 A3 00  02 01 0F A6  01 01 E7 92")),
        DqkPatch("dqk-anthela-experience", 54, "100 experience came at each entry, not for the answer",
            At(0x99A0, "41 00 01 00 64 1D", "29 29 29 29 29 29"),
            At(0x9BD7, "03 01 BF 00", "01 01 30 AE"),
            At(0xAE30, "", "41 00 01 00 64  1D  03 01 BF 00 00 01  01 01 DD 9B")),
        DqkPatch("dqk-dragon-numbers", 5, "the second kind of enemy in two overland fights came in the first kind's numbers",
            At(0x8DF5, "04 00 06 01", "01 01 46 AE"),
            At(0x8E1D, "0B 00 53 01 C1 00", "0B 00 53 01 C2 00"),
            At(0x8ED0, "04 00 07 01", "01 01 62 AE"),
            At(0x8EF8, "0B 00 53 01 C1 00", "0B 00 53 01 C2 00"),
            At(0xAE46, "",
                "04 00 06 01 C1 00 01 C1 00  08 00 04 01 C2 00  04 00 03 01 C2 00 01 C2 00  01 01 FE 8D" +
                "04 00 07 01 C1 00 01 C1 00  08 00 04 01 C2 00  04 00 02 01 C2 00 01 C2 00  01 01 D9 8E")),
        DqkPatch("dqk-overland-monster", 5, "three overland fights had a monster of another place",
            At(0x9082, "0B 00 3A 01 C2 00 00 3A", "0B 00 2A 01 C2 00 00 2A"),
            At(0x9175, "0B 00 3A 01 C1 00 00 3A", "0B 00 2A 01 C1 00 00 2A"),
            At(0x927A, "0B 00 3A 01 C1 00 00 3A", "0B 00 2A 01 C1 00 00 2A")),
        DqkPatch("dqk-steps-10", 10, "chance fights came every 20 steps, not 30",
            At(0x84DD, "03 01 B9 00 00 14", "03 01 B9 00 00 1E")),
        DqkPatch("dqk-steps-42", 42, "chance fights came every 40 steps, not 60",
            At(0x8208, "03 01 B1 00 00 28", "03 01 B1 00 00 3C")),
        DqkPatch("dqk-steps-43", 43, "chance fights came every 40 steps, not 60",
            At(0x82EA, "03 01 B1 00 00 28", "03 01 B1 00 00 3C")),
        // $001A: not 0 forbids the area map
        DqkPatch("dqk-map-10", 10, "the area map was refused where it should show",
            At(0x8039, "09 00 01 01 1A 00", "09 00 00 01 1A 00")),
        DqkPatch("dqk-map-18", 18, "the area map stayed refused after another area",
            At(0x801C, "09 00 00 01", "01 01 54 9C"),
            At(0x9C54, "", "09 00 00 01 11 00  09 00 00 01 1A 00  01 01 22 80")),
        DqkPatch("dqk-map-26", 26, "the area map is not for this area; v1.1 refuses it",
            At(0x8033, "09 00 00 01 1A 00", "09 00 01 01 1A 00")),
        DqkPatch("dqk-directions", 35, "an order sent the party up the stairs instead of down",
            At(0x904B, "55 04 D4 04 94 93", "10 F5 CE 80 E3 D7")),
    ];

    private static ScriptPatch DqkPatch(string id, int block, string reason, params PatchEdit[] edits) =>
        new() { Id = id, Game = "dqk", Releases = ["1.0"], Block = block, Reason = reason, Edits = edits };
}
