using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Data.Cotab.Dosbox;

/// <summary>
/// How to replay each Curse golden trace of <c>tests/fixtures-private/cotab/dosbox-v1.3/</c> (its README lists the
/// boots and keys). Holds no game data: only which inputs the player gave and where the party stood after a step.
/// Facings: 0 N, 2 E, 4 S, 6 W.
/// </summary>
public static class CotabGoldenTraces
{
    public static IReadOnlyList<CotabTraceScenario> All { get; } =
    [
        // Boot 1: Load A, Begin Adventuring; the start script (1 on disk 2) waits twice at "press Return".
        new("start_load", "Load A, B (begin), Return, Return", "SAVGAMA.DAT",
            [new AnswersAction(0, 0), new LoadSaveAction("SAVGAMA.DAT")],
            ["trace_start_load/trace.txt"]),
        // Then Up into the wall (refused, both vectors run), E (camp: vector 2), Escape, Down (turn W), Up to 6,13.
        new("start_walk", "then Up (refused), E, Escape, Down, Up (6,13 W: the inn)", "SAVGAMA.DAT",
            [new AnswersAction(0, 0), new LoadSaveAction("SAVGAMA.DAT"), new CotabStepAction(7, 13, 2),
             new RunVectorAction(2), new CotabTurnAction(6), new CotabStepAction(6, 13, 6)],
            ["trace_start_load/trace.txt", "trace_start_walk/trace.txt"]),
        // Test saves (cotab_test_save.py; fixture saves/): the area loop uses the saved script when $4BF2 ≠ 0.
        // B: script 1 at 1,2 S; Up onto the general store (event 0x82): YES, the shop (TREASURE, COMBAT), Exit, Return.
        new("shop", "Load B, Up (1,3), Y, E (leave the shop), Return", "SAVGAMB.DAT",
            [new AnswersAction(0, 0), new LoadSaveAction("SAVGAMB.DAT"), new CotabStepAction(1, 3, 4)],
            ["trace_shop/trace.txt"]),
        // C: script 3 (the sewers) at 3,15 S, $4C2A = 1: Up into the edge wall (refused; vector 1 rolls RANDOM).
        new("refused_edge", "Load C, Up (refused at 3,15 S)", "SAVGAMC.DAT",
            [new LoadSaveAction("SAVGAMC.DAT"), new CotabStepAction(3, 15, 4)],
            ["trace_refused_edge/trace.txt"]),
        // J: as C with vector 0 at $8238 (block 3's own SAVE #1 → $7F12; NEWECL 80): the step changes to disk 1,
        // the overland script 80 runs; Enter City (guards bar the way), Return, back at the overland menu.
        new("disk_change", "Load J, Up (vector 0 = $8238: disk 1, script 80), E (enter city), Return", "SAVGAMJ.DAT",
            [new AnswersAction(0, 0), new LoadSaveAction("SAVGAMJ.DAT"), new CotabStepAction(3, 15, 4)],
            ["trace_disk_change/trace.txt"]),
        // D: script 16 (disk 3) at 10,3 S; Up, Up (10,5), E (camp: vector 2), Escape.
        new("dungeon", "Load D, Up, Up (10,5 S), E, Escape", "SAVGAMD.DAT",
            [new LoadSaveAction("SAVGAMD.DAT"), new CotabStepAction(10, 4, 4), new CotabStepAction(10, 5, 4),
             new RunVectorAction(2)],
            ["trace_dungeon/trace.txt"]),
        // Map-less scripts, entered by a real NEWECL: vector 0 points at the NEWECL of the script that leads there.
        // E: script 17 (disk 3), vector 0 = $8DC9 (NEWECL 18): script 18's vectors 4, 0, 1.
        new("mapless_18", "Load E, Up (NEWECL 18)", "SAVGAME.DAT",
            [new LoadSaveAction("SAVGAME.DAT"), new CotabStepAction(7, 7, 0)],
            ["trace_m18/trace.txt"]),
        // F: script 32 (disk 4), vector 0 = $8245 (NEWECL 33).
        new("mapless_33", "Load F, Up (NEWECL 33)", "SAVGAMF.DAT",
            [new LoadSaveAction("SAVGAMF.DAT"), new CotabStepAction(7, 7, 0)],
            ["trace_m33/trace.txt"]),
        // G: script 32, vector 0 = $9A5C (SAVE #1 → $4CE4; NEWECL 35): the tavern's drink menu, N (nothing), the
        // arena question, N; script 35 goes back to 32 (NEWECL 32), whose vectors 4, 0 and 1 run.
        new("mapless_35", "Load G, Up (NEWECL 35), N (nothing), N (no gamble)", "SAVGAMG.DAT",
            [new AnswersAction(4, 1), new LoadSaveAction("SAVGAMG.DAT"), new CotabStepAction(7, 7, 0)],
            ["trace_m35/trace.txt"]),
        // H: script 49 (disk 5), vector 0 = $84A6 (NEWECL 48): LOADCHAR over the party, FINDITEM, DESTROY ITEMS,
        // then disk 1 and NEWECL 80 (the overland), waiting at its menu.
        new("mapless_48", "Load H, Up (NEWECL 48, then 80 on disk 1)", "SAVGAMH.DAT",
            [new LoadSaveAction("SAVGAMH.DAT"), new CotabStepAction(7, 7, 0)],
            ["trace_m48/trace.txt"]),
        // I: script 1 at 1,2 S with vector 0 = $9DD0 (test code: CLRMON; LOADMON 4, 2, 4; COMBAT; EXIT). The fight
        // (Q × 6, N at "continue battle", Return, E, N at the treasure question) is program code; then the step to
        // 1,3 and vector 1 (the general store's question).
        new("combat", "Load I, Up (fight: Q×6, N, Return, E, N)", "SAVGAMI.DAT",
            [new LoadSaveAction("SAVGAMI.DAT"), new CotabStepAction(1, 3, 4)],
            ["trace_combat/trace.txt"]),
    ];

    public static CotabTraceScenario? Find(string name) => All.FirstOrDefault(s => s.Name == name);

    /// <summary>Finds <c>tests/fixtures-private/cotab/dosbox-v1.3</c> above <paramref name="start"/>, or null.</summary>
    public static string? FindFixtures(string start)
    {
        for (var d = new DirectoryInfo(start); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cotab", "dosbox-v1.3");
            if (Directory.Exists(p))
                return p;
        }
        return null;
    }
}
