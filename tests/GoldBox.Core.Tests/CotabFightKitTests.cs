using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cotab;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's fight kit (PLAN step 1 G6; docs/re/cotab-program-tables.md section 3 and section 7): the combat map's tables located
/// through their readers, carried by the module as <c>rules/combatMap.json</c>, and the kit built from the rules files
/// of the folder and of the module alike.
/// </summary>
public sealed class CotabFightKitTests
{
    private static readonly Lazy<CotabProgram> Curse = new(() => CotabProgram.Open(new CotabGameDirectory(CotabData.Dir!))!);

    private static (string Dir, PorImportReport Report) Module() =>
        TestImportCache.Import("cotab-module", CotabData.Dir!, importer: (g, o) => CotabImporter.Import(g, o));

    [CotabFact]
    public void The_combat_map_tables_sit_where_their_readers_say()
    {
        Assert.Equal(CombatMapOffsets.Cotab13, Curse.Value.Offsets.CombatMap);
        var c = Curse.Value.Program.Ds;
        var t = PorCombatTables.Load(c, null, CombatMapOffsets.Cotab13); // the direction table checks
        Assert.Null(t.WildMap); // the arena builder tpov_005d:0fc8 reads no wilderness map
        // Terrain 64 and 65 read the icon table's first bytes, as PoR's.
        Assert.Equal(CombatMapOffsets.Cotab13.IconDelta, CombatMapOffsets.Cotab13.Terrain + 64 * CombatTables.TerrainEntrySize);
        if (!PorData.Present)
            return;
        var p = PorProgram.Open(PorData.Open())!.Ds;
        var po = CombatMapOffsets.Por13;
        var co = CombatMapOffsets.Cotab13;
        // The placement tables and the icon footprints of sizes 1–4 are PoR's; the terrain table is Curse's own.
        Assert.Equal(p.Slice(po.RingDir, 0x34 + 60).ToArray(), c.Slice(co.RingDir, 0x34 + 60).ToArray());
        Assert.Equal(p.Slice(po.IconDelta + 8, 32).ToArray(), c.Slice(co.IconDelta + 8, 32).ToArray());
        Assert.NotEqual(p.Slice(po.Terrain, 256).ToArray(), c.Slice(co.Terrain, 256).ToArray());
    }

    [CotabFact]
    public void The_module_and_the_folder_give_the_same_kit()
    {
        var (dir, report) = Module();
        Assert.True(File.Exists(Path.Combine(dir, CombatMapDocument.RelativePath)));
        Assert.DoesNotContain(report.Notes, n => n.Contains("not found in the program"));
        var folder = PorFight.Kit(new CotabGameDirectory(CotabData.Dir!));
        var module = PorFight.Kit(GameModule.Open(dir));
        Assert.NotNull(folder);
        Assert.NotNull(module);
        foreach (var k in new[] { folder, module })
        {
            Assert.Equal(100, k.Spells.Size);
            // Left out until Curse's routines are ported: PoR's shapes would misread Curse's tables.
            Assert.Null(k.Experience);
            Assert.Null(k.LevelTables);
            Assert.Null(k.Names);
            Assert.Null(k.Tables.WildMap);
        }
        Assert.Equal(folder.AiSteps, module.AiSteps);
        Assert.Equal(folder.Tables.Terrain, module.Tables.Terrain);
        Assert.Equal(folder.Tables.RowBand, module.Tables.RowBand);
        Assert.Equal(folder.Tables.IconDeltaBytes, module.Tables.IconDeltaBytes);
        for (int id = 1; id <= 100; id++)
            Assert.Equal(folder.Spells[id], module.Spells[id]);
        // The kit reads the program's bytes: spell 9's casting class (Curse 2), turn undead row 1.
        var ds = Curse.Value.Program.Ds;
        Assert.Equal(ds[0x37DC + 16 * 9], module.Spells[9].CastClass);
        Assert.Equal(ds.Slice(0x2B8 + 6, 30).ToArray(), module.AiSteps.Skip(6).Take(30).ToArray());
        // Row 6's attempt 6 (base + 36) is the ring-direction table's first byte, which rules/combatMap.json owns, so
        // the kit reads the program's byte there.
        Assert.Equal(ds[0x2B8 + 36], module.AiSteps[36]);
        // Terrain 64 and 65 (the wilderness fords) and the arena's own tables (DS:034C steps, DS:0354 classes).
        Assert.Equal(ds.Slice(0x26A4, 66 * 4).ToArray(), module.Tables.Terrain.Take(66 * 4).ToArray());
        Assert.Equal(ds.Slice(0x034C, 8).ToArray(), module.Tables.FeatureSteps);
        Assert.Equal(ds.Slice(0x0354, CombatTables.WildClassCount).ToArray(), module.Tables.WildClass);
        Assert.Equal(FightProgram.Cotab, module.Program);
        // Restoration's experience rows (DS:4293): the folder's are the program's bytes; the module's are rebuilt from
        // rules/experience.json and agree on every longint Restoration reads below level 12 (index 2..12)
        Assert.NotNull(folder.CotabExperienceRows);
        Assert.NotNull(module.CotabExperienceRows);
        for (int c = 0; c < 8; c++)
            for (int l = 2; l <= 12; l++)
            {
                int at = FightSpells.CotabExperienceStride * c + 4 * l;
                Assert.Equal(folder.CotabExperienceRows.AsSpan(at, 4).ToArray(), module.CotabExperienceRows.AsSpan(at, 4).ToArray());
            }
        // With the slot gains (rules/levelStats.json, s117) the module's rows are the program's bytes from class 0's
        // level 2 on: the gains lie in the rows' tails and the next rows' first eight bytes.
        Assert.Equal(folder.CotabExperienceRows.AsSpan(8).ToArray(), module.CotabExperienceRows.AsSpan(8).ToArray());
        // The item handler's magic-user slot rows DS:44AB: the module's are the program's through the experience table
        // (the magic-user's gains, the thief's and the monk's rows); past it only the cells a file owns.
        Assert.NotNull(folder.CotabMageSlotRows);
        Assert.NotNull(module.CotabMageSlotRows);
        Assert.Equal(CotabItemHandler.MageSlotRowsLength, module.CotabMageSlotRows.Length);
        Assert.Equal(folder.CotabMageSlotRows.AsSpan(0, 0x100).ToArray(), module.CotabMageSlotRows.AsSpan(0, 0x100).ToArray());
        Assert.Contains(module.CotabMageSlotRows.Take(66), b => b != 0);
        Assert.True(module.Spells is not null && new FightSpells(module.Spells, new EffectHandlers(_ => 0), _ => 0) { Cotab = true,
            CotabExperienceRows = module.CotabExperienceRows }.CotabModelled(56)); // Restoration runs on a module
    }

    /// <summary>
    /// The class table DS:3EBB (Constitution's hit-point levels: the recalculation tpov_00e3:18d9, the fixed Raise Dead)
    /// travels in rules/levelStats.json's classLevels (s116): the module's kit has the program's 8 bytes, as the folder's.
    /// </summary>
    [CotabFact]
    public void The_module_carries_the_class_table_DS_3EBB()
    {
        var (dir, _) = Module();
        var stats = ModuleJson.Read<LevelStatsDocument>(Path.Combine(dir, LevelStatsDocument.RelativePath));
        Assert.Equal(0x3EBB, stats.ClassLevels!.DsOffset);
        Assert.Equal(new[] { 10, 15, 10, 10, 11, 12, 11, 19 }, stats.ClassLevels.Levels);
        var folder = PorFight.Kit(new CotabGameDirectory(CotabData.Dir!))!;
        var module = PorFight.Kit(GameModule.Open(dir))!;
        Assert.Equal(Curse.Value.Program.Ds.Slice(0x3EBB, 8).ToArray(), module.CotabClassLevels);
        Assert.Equal(folder.CotabClassLevels, module.CotabClassLevels);
        // A file without the table (a module imported before s116) gives none: the branch stays a no-op (rule (b), a module without the table).
        Assert.Null(CotabFight.ClassLevels(stats with { ClassLevels = null }, PorRulesProfiles.Cotab13));
        Assert.Null(CotabFight.ClassLevels(stats with { ClassLevels = stats.ClassLevels with { DsOffset = 0x3EBC } },
            PorRulesProfiles.Cotab13));
    }

    /// <summary>
    /// The item handler's magic-user slot rows DS:44AB (tpov_00af:1b04 kind 1) travel in rules/levelStats.json's
    /// mageSlotRows (s117): the module's kit has the program's 641 bytes, as the folder's, and its Ready runs kind 1.
    /// </summary>
    [CotabFact]
    public void The_module_carries_the_mage_slot_rows_DS_44AB()
    {
        var (dir, _) = Module();
        var stats = ModuleJson.Read<LevelStatsDocument>(Path.Combine(dir, LevelStatsDocument.RelativePath));
        Assert.Equal(0x44AB, stats.MageSlotRows!.DsOffset);
        Assert.Equal(641, stats.MageSlotRows.Bytes.Length);
        var folder = PorFight.Kit(new CotabGameDirectory(CotabData.Dir!))!;
        var module = PorFight.Kit(GameModule.Open(dir))!;
        Assert.Equal(Curse.Value.Program.Ds.Slice(0x44AB, 641).ToArray(), module.CotabMageSlotRows);
        Assert.Equal(folder.CotabMageSlotRows, module.CotabMageSlotRows);
        Assert.Null(CotabFight.MageSlotRows(stats with { MageSlotRows = null }, PorRulesProfiles.Cotab13));
        Assert.Null(CotabFight.MageSlotRows(stats with { MageSlotRows = stats.MageSlotRows with { DsOffset = 0x44AC } },
            PorRulesProfiles.Cotab13));
    }

    /// <summary>The temple's ten heal names travel as text keys Msg.TempleName0..9 (a Curse module has no program).</summary>
    [CotabFact]
    public void The_module_carries_the_temple_names()
    {
        var (dir, _) = Module();
        var text = ModuleJson.Read<TextDocument>(Path.Combine(dir, TextDocument.RelativePath));
        var names = Enumerable.Range(0, 10).Select(k => text.Strings[CotabTextCatalog.TempleKey + k]).ToList();
        Assert.Equal("Cure Blindness", names[0]);
        Assert.Equal("Stone to Flesh", names[9]);
        Assert.All(names, n => Assert.InRange(n.Length, 1, 40));
    }

    [CotabFact]
    public void A_combat_map_file_at_other_offsets_is_refused()
    {
        var set = CotabProgramImport.Decode(Curse.Value);
        var moved = set.CombatMap! with { Terrain = set.CombatMap.Terrain with { DsOffset = PorCombatTables.Terrain } };
        Assert.Throws<RulesTablesException>(() => PorRulesTables.Encode(moved));
    }
}
