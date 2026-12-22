using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cok;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK v1.2's fight kit (<see cref="CokFight"/>, s219 lane K; docs/re/cok-program-tables.md section 2): the combat map's
/// tables and the turn-undead table located through their readers in GAME.OVR, the kit from the program and from the
/// decoded rules files alike, and the fields still null. <c>GOLDBOX_COK_DIR</c>; skipped without.
/// </summary>
public sealed class CokFightKitTests
{
    private static readonly Lazy<CokProgram> Krynn = new(() => CokProgram.Open(CokData.Open())!);
    private static readonly Lazy<FightKit> FromProgram = new(() => CokFight.Kit(CokData.Open())!);

    [CokFact]
    public void Tables_are_located_through_their_readers()
    {
        var p = Krynn.Value.Program;
        Assert.Equal(CokFightTables.CombatMap12, CokFightTables.CombatMap(p));
        Assert.Equal(0x0444, CokFightTables.TurnUndeadBase(p));
        Assert.Equal(CokFightTables.CombatMap12, PorRulesProfiles.Cok12.CombatMap);
    }

    [CokFact]
    public void Kit_from_the_program_is_a_cok_kit_on_curse_routines()
    {
        var kit = FromProgram.Value;
        Assert.True(kit.Cok);
        Assert.False(kit.Sotsb);
        Assert.False(kit.Pod);
        Assert.Equal(FightProgram.Cotab, kit.Program);
        Assert.Equal(107, kit.Spells!.Size);
        Assert.Equal(Krynn.Value.Program.Ds.Slice(0x0396, 40).ToArray(), kit.AiSteps);
        // Directions DS:1ED6 (dx, then dy at +9) and the placement tables DS:03BA.. (Curse's DS:02DC.. bytes).
        var ds = Krynn.Value.Program.Ds;
        Assert.Equal(ds.Slice(0x03BA, 16).ToArray(), kit.Tables!.RingDir);
        Assert.Equal(ds.Slice(0x03EE, kit.Tables.RowBand.Length).ToArray(), kit.Tables.RowBand);
        Assert.Equal(ds.Slice(0x0432, CombatTables.WildClassCount).ToArray(), kit.Tables.WildClass);
        Assert.Equal(ds.Slice(0x042A, 8).ToArray(), kit.Tables.FeatureSteps);
    }

    [CokFact]
    public void Turn_undead_table_is_carried_raw_at_13_bytes_a_row()
    {
        var kit = FromProgram.Value;
        Assert.Null(kit.TurnUndead); // Core's table is Curse's 10-byte rows; CoK turns by its own
        var t = kit.CokTurnUndead!;
        Assert.Equal(13 * 13, t.Length);
        sbyte[] Row(int r) => [.. t.AsSpan(13 * r, 13).ToArray().Select(b => (sbyte)b)];
        Assert.Equal(new sbyte[] { 32, 10, 7, 4, 1, 1, 0, 0, -1, -1, -1, -1, -1 }, Row(1));
        Assert.Equal(new sbyte[] { 10, 99, 99, 99, 99, 99, 99, 20, 16, 13, 10, 10, 10 }, Row(11));
        Assert.Equal(10, Row(12)[0]);
        Assert.All(Row(12).Skip(1), v => Assert.Equal(99, v));
    }

    [CokFact]
    public void Kit_from_the_rules_files_matches_the_program()
    {
        var rules = CokProgramImport.Decode(Krynn.Value);
        var kit = CokFight.Kit(rules, FromProgram.Value.Items!)!;
        var prog = FromProgram.Value;
        Assert.True(kit.Cok);
        // The step pattern's row 0 (5 bytes) is not indexed and no file owns it: 0 from the files.
        Assert.Equal(prog.AiSteps!.Skip(5), kit.AiSteps!.Skip(5));
        Assert.Equal(prog.CokTurnUndead, kit.CokTurnUndead);
        Assert.Equal(prog.CokExperienceRows!.Length, kit.CokExperienceRows!.Length);
        var tables = new (string Name, Func<CombatTables, byte[]?> Get)[]
        {
            ("terrain", t => t.Terrain), ("icon cells", t => t.IconDeltaBytes), ("ring dir", t => t.RingDir),
            ("ring start", t => t.RingStart), ("quad dir", t => t.QuadDir), ("start x", t => t.StartQuadX),
            ("start y", t => t.StartQuadY), ("row band", t => t.RowBand), ("feature steps", t => t.FeatureSteps),
            ("wild class", t => t.WildClass),
        };
        foreach (var (name, get) in tables)
            Assert.True(get(prog.Tables!)!.SequenceEqual(get(kit.Tables!)!), name);
        for (int id = 1; id <= 107; id++)
            Assert.Equal(prog.Spells![id], kit.Spells![id]);
        Assert.Equal(prog.CotabClassLevels, kit.CotabClassLevels);
    }

    /// <summary>The kit carries CoK's class table DS:3903 (located through its reader) for <c>tpov_00db:1743</c>, and a
    /// CoK engine's ability recalculation runs CoK's routine (<see cref="CokAbilities"/>) with it.</summary>
    [CokFact]
    public void Kit_carries_cok_class_levels_for_the_ability_recalculation()
    {
        var kit = FromProgram.Value;
        Assert.Equal(CokAbilities.ClassLevelsDs, CokProgram.ClassLevelsBase(Krynn.Value.Program));
        Assert.Equal(CokAbilities.ClassLevels(Krynn.Value.Program.Ds), kit.CotabClassLevels);
        Assert.Equal(new byte[] { 10, 15, 10, 10, 11, 12, 11, 10 }, kit.CotabClassLevels);
    }

    [CokFact]
    public void Curse_shaped_tables_stay_null()
    {
        // CoK has no reader of Curse's DS:44AB (its item handler tpov_00a8:1d96 has no magic-user slot case) and no partner
        // of Curse's Restoration routine (cok-program-tables.md section 2).
        var kit = FromProgram.Value;
        Assert.Null(kit.CotabMageSlotRows);
        Assert.Null(kit.CotabExperienceRows);
        Assert.Equal(10 * FightKit.CokExperienceStride, kit.CokExperienceRows!.Length);
    }

    /// <summary>The fixture's fight (the shipped party against two goblins) starts on CoK's kit and runs one full round
    /// headless, and then to its end.</summary>
    [CokFact]
    public void A_shipped_party_fight_runs_a_round_headless()
    {
        var f = new CokFightFixture();
        var fight = f.Create();
        Assert.True(fight.Cok);
        Assert.Equal(FightProgram.Cotab, fight.Program);
        Assert.Equal(8, fight.List.Count);
        Assert.Equal(1, fight.Run(1));
    }

    /// <summary>Whole fights against each kind of monster on disk 1 run to their end on CoK's kit without a record field
    /// the layout lacks.</summary>
    [CokTheory]
    [InlineData(1, 3, 7u)]
    [InlineData(4, 2, 11u)]
    [InlineData(9, 4, 3u)]
    [InlineData(11, 1, 5u)]
    [InlineData(59, 2, 9u)]
    public void Fixture_fights_run_to_their_end(int monster, int count, uint seed)
    {
        var fight = new CokFightFixture(monster, count, seed: seed).Create();
        int rounds = fight.Run(200);
        Assert.InRange(rounds, 1, 199);
    }

    [Fact]
    public void Rules_of_another_profile_give_no_kit() =>
        Assert.Null(CokFight.Kit(new PorRulesSet(), new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count])));

    /// <summary>A CoK engine's <see cref="EffectHandlers.CotabRecalculate"/> runs <c>tpov_00db:1743</c>
    /// (<see cref="CokAbilities.Recalculate"/>), not Curse's <c>tpov_00e3:18d9</c>: a level-3 class 3 (a warrior to
    /// Curse, not to CoK) with Constitution 17.</summary>
    [Fact]
    public void Cok_engine_recalculates_abilities_with_cok_routine()
    {
        byte[] table = [10, 15, 10, 10, 11, 12, 11, 10];
        EclCharacter Make()
        {
            var c = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
            c[CreatureField.AbilitiesPermanent + 4] = 17;
            c[CreatureField.Levels + 3] = 3;
            return c;
        }
        var viaEngine = Make();
        new EffectHandlers(_ => 0) { Cok = true, Cotab = true, CotabClassLevels = table }.CotabRecalculate(4, viaEngine);
        var viaCok = Make();
        CokAbilities.Recalculate(4, viaCok, table, new EffectHandlers(_ => 0) { Cok = true, Cotab = true });
        Assert.Equal(viaCok.Record, viaEngine.Record);
    }
}
