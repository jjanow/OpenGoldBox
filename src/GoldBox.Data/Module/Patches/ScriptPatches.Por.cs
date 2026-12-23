namespace GoldBox.Data.Module.Patches;

public static partial class ScriptPatches
{
    // $6DC7 after a fight: 0 won, 128 lost, 129 fled. $4A00-$4A1F are cleared on entering an area; the two flags that
    // must last ($4A7A, $4A7B) are cells no script uses (the FAQ's flag list has them as unused too).
    /// <summary>
    /// Pool of Radiance v1.3: script mistakes players have listed (docs/community-issues.md POR-B1), each confirmed in the
    /// script. The edits are ours.
    /// </summary>
    private static ScriptPatch[] Por =>
    [
        // The count of fights is raised by one routine: it now leaves the event when the party fled. Where the event was
        // marked as done before the call, the two change places.
        PorPatch("por-slums-fled", 20, "fleeing a set fight in the Slums counted as winning it",
            At(0xB69C, "03 01 BB 4A 00 FE 1B 13 04 00 01 01 BB 4A 01 BB 4A 03 01 BB 4A 00 19 18 13 09 00 FE 01 BB 4A 13",
                "03 01 C7 6D 00 81 16 00  03 01 BB 4A 00 18 16 09 00 FE 01 BB 4A 18 04 00 01 01 BB 4A 01 BB 4A 13"),
            At(0x9E6D, "09 00 FF 01 CA 4A 02 01 9C B6", "02 01 9C B6 09 00 FF 01 CA 4A"),
            At(0xA084, "09 00 FF 01 04 4A", "09 00 00 01 CB 6D"), // $4A81 alone closes this scene
            At(0xA0B8, "09 00 FF 01 81 4A 02 01 9C B6", "02 01 9C B6 09 00 FF 01 81 4A"),
            At(0xAA81, "09 00 FA 01 CE 4A 02 01 9C B6", "02 01 9C B6 09 00 FA 01 CE 4A"),
            At(0xABF8, "09 00 FF 01 D0 4A 02 01 9C B6", "02 01 9C B6 09 00 FF 01 D0 4A")),
        PorPatch("por-plaza-fled", 18, "fleeing a chance fight in Podol Plaza counted as winning it",
            At(0x9DEE, "02 01 0C 9E", "02 01 94 B2"),
            At(0xB294, "", "03 01 C7 6D 00 80 19 13  01 01 0C 9E")),
        PorPatch("por-plaza-rest", 18, "how safe a rest in Podol Plaza is was worked out, then overwritten",
            At(0x991B, "02 01 53 99", "01 01 A0 B2"),
            At(0xB2A0, "", "09 00 01 01 D2 6D  09 00 63 01 D3 6D  01 01 2B 99")),
        PorPatch("por-plaza-buccaneer", 18, "the buccaneer beaten in the duel was back in the next tavern fight",
            At(0xAA1A, "02 01 1D B2", "02 01 B0 B2"),
            At(0xAAA6, "0B 00 29 00", "01 01 BA B2"),
            At(0xB2B0, "", "09 00 01 01 7A 4A  01 01 1D B2  03 01 7A 4A 00 01 17 0B 00 29 00 01 00 10  01 01 AD AA")),
        // The step that starts a chance fight no longer counts it (it adds 0, and "cleared" comes at the same count as
        // before); the end of each of the five fights does.
        PorPatch("por-textile-fled", 2, "fleeing a chance fight in the Textile House counted as winning it",
            At(0x9A65, "04 00 01 01 E4 4A", "04 00 00 01 E4 4A"),
            At(0x9A6E, "14 01 E4 4A 00 0A", "14 01 E4 4A 00 09"),
            At(0x9AEB, "03 01 C7 6D", "01 01 18 B1"),
            At(0x9B30, "03 01 C7 6D", "01 01 18 B1"),
            At(0x9B85, "03 01 C7 6D", "01 01 18 B1"),
            At(0x9BD6, "03 01 C7 6D", "01 01 18 B1"),
            At(0x9C1B, "03 01 C7 6D", "01 01 18 B1"),
            At(0xB118, "", "03 01 C7 6D 00 80 19 01 01 FB 9C  14 01 82 6E 00 16 01 75 4A 00 00 16 00" +
                "04 00 01 01 E4 4A 01 E4 4A  00")),
        PorPatch("por-textile-chest", 2, "the chest could be opened, and its treasure taken, once for each visit",
            At(0xA9B5, "09 00 01 01 17 4A", "09 00 01 01 7B 4A"),
            At(0xAE7C, "03 01 17 4A 00 01", "03 01 7B 4A 00 01"),
            At(0xAF06, "09 00 01 01 17 4A", "09 00 01 01 7B 4A")),
        PorPatch("por-wealthy-edge", 24, "going south off the Wealthy Area at (4,15) stopped the game",
            // The way there is looked up before the step is made; 255 is no way.
            At(0x994D, "2D 01 1E C0 09 00 FF 01 C9 6D 2A 01 A8 99 01 82 6E 01 79 6E",
                "09 00 FF 01 C9 6D 2A 01 A8 99 01 82 6E 01 79 6E 01 01 E6 B6"),
            At(0xB6E6, "", "03 01 79 6E 00 FF 16 00  2D 01 1E C0  01 01 61 99")),
        PorPatch("por-kovel-ambush", 14, "the ambush in Kovel Mansion was miscounted once 13 thieves were dead",
            // 12 thieves of the first kind and 9 of the second, five at a time: never more than five of the second, and
            // none of the first when only the second is left.
            At(0xAAEA, "01 01 10 AB", "01 01 A2 B5"),
            At(0xAB00, "01 01 10 AB", "01 01 B3 B5"),
            At(0xB5A2, "", "03 01 7A 6E 00 05 1A 01 01 10 AB  09 00 05 01 7A 6E  09 00 00 01 7B 6E  01 01 10 AB")),
        PorPatch("por-graveyard-treasure", 10, "two tombs of the graveyard had each other's treasure",
            At(0xA3E1, "00 1A", "00 1D"), At(0xAD26, "00 1D", "00 1A")),
        PorPatch("por-lizard-word", 16, "a wrong word to the old lizardman always brought the first place's fight",
            At(0x9A64, "2B 01 81 6E", "2B 01 80 6E")), // the "press return" answer overwrote the place's number
        PorPatch("por-lizard-count", 16, "giant lizards killed above were not missing from those below",
            At(0x99AD, "05 01 5E 4A", "05 01 5F 4A")),
        PorPatch("por-false-tyranthraxus", 5, "the impostor gave in to a weak party and fought a strong one",
            At(0xA9E8, "03 01 82 6E 00 55 1B", "03 01 82 6E 00 55 18")),
        PorPatch("por-gate-towers", 9, "both towers' guards fought at the gate, though one tower's were dead",
            At(0xB120, "0B 00 18 00", "01 01 DD B1"),
            At(0xB1DD, "", "2F 01 77 4A 00 0C 01 82 6E 17 01 01 04 B2" +
                "0B 00 18 00 02 00 0E  0B 00 35 00 02 00 0B  0B 00 47 00 06 00 47  01 01 35 B1" +
                "2F 01 77 4A 00 08 01 82 6E  16 0B 00 18 00 01 00 0E  17 0B 00 59 00 01 00 0E" +
                "0B 00 35 00 01 00 0B  0B 00 47 00 03 00 47  01 01 35 B1")),
        PorPatch("por-tyranthraxus-flag", 7, "Tyranthraxus could be fought again: his defeat was noted in the wrong place",
            At(0xA81B, "30 01 6D 4A 00 10 01 72 4A", "30 01 6D 4A 00 10 01 6D 4A")),
    ];

    private static ScriptPatch PorPatch(string id, int block, string reason, params PatchEdit[] edits) =>
        new() { Id = id, Game = "por", Releases = ["1.3"], Block = block, Reason = reason, Edits = edits };
}
