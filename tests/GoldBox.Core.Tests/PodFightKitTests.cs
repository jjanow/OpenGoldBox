using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Pod;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>PoD v1.10's fight kit (docs/re/pod-combat.md section 1): the combat map tables found through their readers
/// (PoD <c>tpov_0065</c>, <c>tpov_005f:13c3</c>, <c>tpov_0135:0029</c>), the kit from the folder and from its rules files.</summary>
public class PodFightKitTests
{
    private static PodProgram Program() => PodProgram.Open(PodData.Dir!) ?? throw new InvalidOperationException("no GAME.EXE");

    private static BaseItemTable Items() =>
        BaseItemTable.FromItemsFile(File.ReadAllBytes(Directory.EnumerateFiles(PodData.Dir!)
            .First(f => Path.GetFileName(f).Equals("ITEMS", StringComparison.OrdinalIgnoreCase))));

    [Fact]
    public void The_combat_record_map_drops_the_sweep_budget()
    {
        // PoD tpov_0065:0f66 allocates 0x16 bytes; raw +4 = ours +4, raw +5 = ours +6 (movement), raw +0x15 = ours +0x16
        Assert.Equal(CombatRecord.AttackPhase, PodCombatRecord.ToModel(4));
        Assert.Equal(CombatRecord.Movement, PodCombatRecord.ToModel(5));
        Assert.Equal(CombatRecord.Facing, PodCombatRecord.ToModel(8));
        Assert.Equal(CombatRecord.NotParty, PodCombatRecord.ToModel(0x12));
        Assert.Equal(CombatRecord.SotsbMayCast, PodCombatRecord.ToModel(0x15));
        Assert.Equal(-1, PodCombatRecord.ToRaw(CombatRecord.SweepBudget));
        var rec = new CombatRecord();
        var raw = Enumerable.Range(1, PodCombatRecord.Size).Select(i => (byte)i).ToArray();
        PodCombatRecord.Load(rec, raw);
        Assert.Equal(raw, PodCombatRecord.Raw(rec));
        Assert.Equal(0, rec[CombatRecord.SweepBudget]);
    }

    [PodFact]
    public void The_combat_map_tables_are_found_through_their_readers()
    {
        Assert.Equal(CombatMapOffsets.Pod110, Program().Offsets.CombatMap);
    }

    [PodFact]
    public void The_kit_is_built_from_the_folder_and_from_the_rules_files_alike()
    {
        var p = Program();
        var items = Items();
        var fromFolder = PodFight.Kit(p, items)!;
        var fromRules = PodFight.Kit(PodProgramImport.Decode(p), items)!;
        foreach (var k in new[] { fromFolder, fromRules })
        {
            Assert.True(k.Pod);
            Assert.True(k.Sotsb);
            Assert.Equal(FightProgram.Cotab, k.Program);
        }
        Assert.Equal(fromFolder.Tables.Terrain, fromRules.Tables.Terrain);
        Assert.Equal(fromFolder.Tables.IconDeltaBytes, fromRules.Tables.IconDeltaBytes); // 6 cells a size (size 0's row: terrain 67..69)
        Assert.Equal(fromFolder.Tables.RingDir, fromRules.Tables.RingDir);
        Assert.Equal(fromFolder.Tables.RowBand, fromRules.Tables.RowBand);
        Assert.Equal(fromFolder.Tables.WildClass, fromRules.Tables.WildClass);
        Assert.Equal(fromFolder.AiSteps.Skip(6).Take(30), fromRules.AiSteps.Skip(6).Take(30)); // rows 1..6 (b + 5r + 1)
        Assert.Equal(fromFolder.SotsbSpellBytes![16..], fromRules.SotsbSpellBytes![16..]); // ids 1..126 (id 0 is no file's)
        // terrain 1: impassable (cost 0xFF), as SotSB's; 70 entries (67 + icon size 0's row); the outdoor ground 0x45
        Assert.Equal(0xFF, fromFolder.Tables.Cost(1));
        Assert.Equal(70 * CombatTables.TerrainEntrySize, fromFolder.Tables.Terrain.Length);
        Assert.Equal(fromFolder.Tables.IconDeltaBytes[8..12], fromFolder.Tables.Terrain[(0x45 * 4)..(0x46 * 4)]);
    }

    [PodFact]
    public void The_kit_icon_cells_and_the_map_table_route_give_the_same_cells()
    {
        // two routes to PoD tpov_0135:0000: the kit's CombatTables (DS:3FC6, 12 bytes a size) and a map given the table
        // itself (CombatMap.PodIconCells, PodCombatGeometry.IconCell); sizes 0..5 (what the program's icons take)
        var kit = PodFight.Kit(Program(), Items())!;
        var table = kit.Tables.IconDeltaBytes.AsSpan(0, 72).ToArray();
        var byKit = new CombatMap(kit.Tables) { Pod = true };
        var byTable = new CombatMap(kit.Tables) { PodIconCells = table };
        Assert.Equal(PodCombatGeometry.MaxCells, byKit.IconCells);
        Assert.Equal(PodCombatGeometry.MaxCells, byTable.IconCells);
        for (int size = 0; size <= 5; size++)
            for (int k = 0; k < PodCombatGeometry.MaxCells; k++)
            {
                bool a = byKit.IconCell(size, k, out int ax, out int ay);
                bool b = byTable.IconCell(size, k, out int bx, out int by);
                Assert.Equal(b, a);
                if (a)
                    Assert.Equal((bx, by), (ax, ay));
            }
    }
}
