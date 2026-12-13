using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's AI step test <c>tpov_0062:05e2</c> with its square scan <c>tpov_0135:0d94</c> and the slot grid
/// <c>tpov_0135:04f4</c> (docs/re/pod-combat.md section 4) against the program run under emulation
/// (<c>tools/scripts/pod_step_oracle.py</c>, private fixture <c>pod/program-v1.10/step.json</c>): the direction, the
/// answer and the edge flag of <see cref="MonsterAi.CanStepPod"/> on the same arena, slots and records.
/// </summary>
public class PodStepProgramTests
{
    private const int Rec = 0x1FE;
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "step.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class StepFactAttribute : FactAttribute
    {
        public StepFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture pod/program-v1.10/step.json";
            else if (!PodData.Present)
                Skip = PodData.SkipReason;
        }
    }

    private static int I(JsonElement e, string name) => e.GetProperty(name).GetInt32();

    [StepFact]
    public void The_step_test_matches_PoD_tpov_0062_05e2()
    {
        var program = PodProgram.Open(PodData.Dir!)!;
        var tables = PodFight.Tables(program.Program.Ds, fromProgram: true);
        var steps = program.Program.Ds.Slice(program.Offsets.AiSteps!.Value, 40).ToArray();
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, yes = 0, edges = 0, specials = 0, skipped = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var b = new byte[Rec];
            b[MonsterAi.PodCrossBits] = (byte)I(k, "b1a5");
            var c = new EclCharacter(b, Rec, CreatureLayout.Pod) { Name = "C" };
            foreach (var e in k.GetProperty("effects").EnumerateArray())
                c.Effects.Add([(byte)e.GetInt32(), 0, 0, 0, 0, 0, 0, 0, 0]);
            var map = new CombatMap(tables);
            Convert.FromHexString(k.GetProperty("arena").GetString()!).CopyTo(map.Arena.Bytes, CombatArena.HeaderSize);
            var slots = k.GetProperty("slots").EnumerateArray().Select(s => s.EnumerateArray().Select(v => v.GetInt32()).ToArray()).ToList();
            // The program's slot grid (tpov_0135:04f4) has no bounds check: a footprint cell past the arena's last row
            // lands on the slot pointer table after the grid (DS:A587 on) and corrupts it. Not copied (original-bugs.md
            // "PoD slot grid past the arena"): such cases are left out.
            if (slots.Any(s => s[2] > 0 && Enumerable.Range(0, tables.IconCellCount).Any(i =>
                    tables.IconCell(s[2], i, out int dx, out int dy) && (s[1] + dy) * CombatArena.Width + s[0] + dx >= CombatArena.Width * CombatArena.Height)))
            {
                skipped++;
                continue;
            }
            var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
            memory.Party.Members.Add(c);
            for (int s = 0; s < slots.Count; s++)
            {
                var who = s == 0 ? c : new EclCharacter(new byte[Rec], Rec, CreatureLayout.Pod) { Name = $"O{s}" };
                map.SetSlotCreature(s + 1, who);
                map.SetSlotPosition(s + 1, slots[s][0], slots[s][1]);
                map.SetSlotSize(s + 1, slots[s][2]);
            }
            map.SlotCount = slots.Count;
            map.Rebuild();
            var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), m => 0,
                new FightKit.AllQuickController(new MonsterAi(steps)), map) { Sotsb = true, Pod = true, Program = FightProgram.Cotab };
            var rec = fight.Record(c);
            rec[CombatRecord.Movement] = (byte)I(k, "movement");
            rec[MonsterAi.ForcedFlee] = (byte)I(k, "flee");
            rec[MonsterAi.StepRow] = (byte)I(k, "row");
            int attempt = I(k, "attempt"), baseDir = I(k, "basedir");
            int dir = (steps[I(k, "row") * 5 + attempt] + baseDir) % 8;
            if (dir != I(k, "dir"))
                fails.Add($"case {n}: direction {dir}, program {I(k, "dir")}");
            var probe = map.ProbePod(c, dir);
            bool got = new MonsterAi(steps).CanStepCotab(fight, c, attempt, baseDir, out bool edge);
            bool want = I(k, "result") != 0, wantEdge = I(k, "edge") != 0;
            if (got != want || edge != wantEdge)
                fails.Add($"case {n}: {got} edge {edge}, program {want} edge {wantEdge} (special {probe.Special:X2}, terrain {probe.Terrain:X2}, slot {probe.Slot})");
            yes += want ? 1 : 0;
            edges += wantEdge ? 1 : 0;
            specials += k.GetProperty("asked").GetArrayLength() > 0 ? 1 : 0;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences in {n} cases:\n" + string.Join("\n", fails.Take(25)));
        Assert.True(n - skipped >= 1000 && yes > 200 && edges > 100 && specials > 20,
            $"{n} cases ({skipped} past the arena left out), {yes} yes, {edges} edge, {specials} special");
    }
}
