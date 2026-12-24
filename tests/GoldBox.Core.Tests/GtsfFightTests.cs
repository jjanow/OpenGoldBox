using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Gtsf;
using GoldBox.Data.Por;
using Xunit.Abstractions;

namespace GoldBox.Core.Tests;

/// <summary>Gateway's fight (docs/re/gtsf-fight.md) on the player's files, headless, with the six characters the game ships.</summary>
public class GtsfFightTests(ITestOutputHelper output)
{
    /// <summary>The first monster blocks of a disk that hold a record.</summary>
    private static IEnumerable<int> Monsters(int disk) =>
        Enumerable.Range(1, 254).Where(id => GtsfData.Open().Monster(disk, (byte)id) is not null);

    private static Fight Start(PorGame g, FightKit kit) => kit.Create(g.Memory, g.Encounter.State, g.Rng.Next, GtsfGame.Area(g));

    private static void Cell(PorGame g, ushort cell, int value) => g.Memory.Cells4900[cell - 0x4B00] = (ushort)value;
    private static int Cell(PorGame g, ushort cell) => g.Memory.Cells4900[cell - 0x4B00];

    [GtsfFact]
    public void The_module_and_the_folder_give_the_same_kit()
    {
        var game = GtsfData.Open();
        var dir = TestImportCache.Import("gtsf-module", game.Root, importer: (g, o) => GtsfImporter.Import(g, o)).Dir;
        var folder = PorFight.Kit(game)!;
        var module = PorFight.Kit(GameModule.OpenContent(dir))!;
        foreach (var k in new[] { folder, module })
        {
            Assert.True(k.Gtsf);
            Assert.NotNull(k.CotabMageSlotRows);
            Assert.NotNull(k.CotabClassLevels);
            Assert.NotNull(k.CotabExperienceRows);
        }
        Assert.Equal(folder.AiSteps, module.AiSteps);
        Assert.Equal(folder.Tables.Terrain, module.Tables.Terrain);
        Assert.Equal(folder.CotabMageSlotRows, module.CotabMageSlotRows);
        Assert.Equal(folder.CotabClassLevels, module.CotabClassLevels);
        Assert.Equal(folder.CotabExperienceRows, module.CotabExperienceRows);
        Assert.Equal(folder.Spells.Size, module.Spells.Size);
        for (int id = 1; id <= folder.Spells.Size; id++)
            Assert.Equal(folder.Spells[id], module.Spells[id]);
    }

    private static IEnumerable<string> Said(Fight fight, PorGame g) =>
        fight.Diagnostics.Concat(g.Vm.Diagnostics).Concat(((EffectHandlers)fight.Effects).Diagnostics)
            .Concat(((FightSpells)fight.Spells!).Diagnostics)
            .Where(d => !d.StartsWith("(b) degenerate", StringComparison.Ordinal)).Distinct();

    /// <summary>A fight against four of disk 2's first monster, nothing run yet.</summary>
    private static (PorGame Game, Fight Fight) Small(Action<PorGame>? before = null)
    {
        var (g, kit) = GtsfGame.New();
        g.Memory.Write(g.Memory.Profile.Cells.ViewFlag, 0);
        before?.Invoke(g);
        g.Encounter.LoadMonster((ushort)Monsters(2).First(), 4, 0);
        return (g, Start(g, g.Kit!));
    }

    private static void RemoveEnemies(Fight fight)
    {
        foreach (var c in fight.List.Where(c => c[FightRules.Hostile] != 0).ToList())
            fight.OwnMoves!.PutOutOfPlay(fight, c, CreatureStatus.Dead);
    }

    /// <summary>$4D01 = 1: the fight goes on with no enemy left; the first who gets away ends it, his side in $4CF9.</summary>
    [GtsfFact]
    public void A_special_fight_ends_when_somebody_gets_away()
    {
        var (g, fight) = Small(g =>
        {
            Cell(g, Fight.GtsfSpecialCell, 1);
            Cell(g, Fight.GtsfCentreXCell, 25);
            Cell(g, Fight.GtsfCentreYCell, 12);
            Cell(g, Fight.GtsfEnemiesLeftCell, 9);
        });
        Assert.Equal(0, Cell(g, Fight.GtsfEnemiesLeftCell));
        RemoveEnemies(fight);
        fight.EndOfRound(out bool done);
        Assert.False(done);
        Assert.True(fight.GtsfFleesUnasked);
        var c = fight.List.First(c => c[FightRules.Hostile] == 0);
        fight.GtsfFleeDirection = Facing.West;
        Assert.True(fight.OwnMoves!.Flee(fight, c));
        Assert.Equal((byte)CreatureStatus.Fled, c[CombatRules.Status]);
        Assert.Equal(Facing.West, Cell(g, Fight.GtsfFledSideCell));
        fight.EndOfRound(out done);
        Assert.True(done);
        Assert.Equal(0, Cell(g, Fight.GtsfEnemiesLeftCell));
    }

    /// <summary>An ordinary fight ends with its last enemy; one that got away is counted in $4D03.</summary>
    [GtsfFact]
    public void An_enemy_who_gets_away_is_counted()
    {
        var (g, fight) = Small();
        var first = fight.List.First(c => c[FightRules.Hostile] != 0);
        foreach (var c in fight.List.Where(c => c[FightRules.Hostile] == 0))
            fight.OwnMoves!.PutOutOfPlay(fight, c, CreatureStatus.Unconscious);
        Assert.True(fight.OwnMoves!.Flee(fight, first));
        Assert.Equal(1, Cell(g, Fight.GtsfEnemiesLeftCell));
        RemoveEnemies(fight);
        fight.EndOfRound(out bool done);
        Assert.True(done);
    }

    /// <summary>$4CF7: no missile under water; the fight's end clears it.</summary>
    [GtsfFact]
    public void Under_water_no_missile_flies()
    {
        var (g, fight) = Small(g => Cell(g, Fight.GtsfWaterCell, 1));
        Assert.True(fight.GtsfUnderWater);
        Assert.True(fight.State.NoMissiles());
        foreach (var c in fight.List)
            c[CombatRules.AutoCombat] = 1;
        fight.Run(200);
        Assert.Equal(0, Cell(g, Fight.GtsfWaterCell));
        Assert.Empty(Said(fight, g));
    }

    /// <summary>A paladin turns as a cleric two levels lower, above level 2.</summary>
    [Theory]
    [InlineData(5, 0, true, 5)]
    [InlineData(0, 2, false, null)]
    [InlineData(0, 3, true, 1)]
    [InlineData(0, 9, true, 7)]
    [InlineData(5, 8, true, 6)]
    [InlineData(5, 7, true, 5)]
    [InlineData(9, 0, true, 9)]
    [InlineData(14, 0, true, 10)]
    public void The_turning_level(int cleric, int paladin, bool turns, int? column)
    {
        var c = new EclCharacter(new byte[0x1A6], 0x1A6, CreatureLayout.Cotab);
        c[TurnUndead.ClericLevel] = (byte)cleric;
        c[TurnUndead.ClericLevel + 3] = (byte)paladin;
        Assert.Equal(turns, TurnUndead.TurnsGtsf(c));
        Assert.Equal(column, TurnUndead.ColumnGtsf(c));
    }

    /// <summary>The cast spell stays in the list, marked for the next rest (<c>tpov_00fe:19d3</c>).</summary>
    [GtsfFact]
    public void A_cast_spell_stays_marked_for_the_next_rest()
    {
        var (_, fight) = Small();
        Assert.True(fight.State.KeepCastSpells());
        Assert.True(((EffectHandlers)fight.Effects).KeepCastSpells);
    }

    /// <summary>Under $4CFA = 1 no share, summary or loot; the serving item (type 0x14) never outlasts a fight.</summary>
    [GtsfTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void After_the_fight(bool noResults)
    {
        var runner = new RecordingCombatRunner();
        var (g, kit) = GtsfGame.New(runner);
        g.Memory.Write(g.Memory.Profile.Cells.ViewFlag, 0);
        Cell(g, Fight.GtsfNoResultsCell, noResults ? 1 : 0);
        var serving = new byte[0x3F];
        (serving[0x2E], serving[0x30], serving[0x31]) = (0x14, 0x14, 0xF3);
        var owner = g.Memory.Party!.Members[0];
        int own = owner.Items.Count;
        owner.Items.Add(serving);
        foreach (var c in g.Memory.Party.Members)
            c.HpMax = c.Hp = 200;
        g.Encounter.LoadMonster((ushort)Monsters(2).First(), 1, 0);
        var enemy = g.Encounter.State.Monsters.Single();
        enemy.Hp = 1;
        g.Encounter.FightBuilder = state => kit.Create(g.Memory, state, g.Rng.Next, GtsfGame.Area(g));
        g.Encounter.Combat();
        Assert.Equal(!noResults, runner.Calls.Any(c => c.StartsWith("Loot", StringComparison.Ordinal)));
        Assert.DoesNotContain("PartyDestroyed", runner.Calls);
        Assert.Equal(own, owner.Items.Count);
        Assert.Equal(6, g.Memory.Party.Members.Count);
    }

    /// <summary>Every monster of every disk fights the party to an end, played by the computer on both sides, and no routine is
    /// reported missing.</summary>
    [GtsfTheory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void Every_monster_fights_to_an_end(int disk)
    {
        var said = new SortedDictionary<string, int>();
        var failed = new List<string>();
        foreach (int id in Monsters(disk))
        {
            var (g, kit) = GtsfGame.New(seed: (uint)(id * 7 + disk), disk: (byte)disk);
            foreach (var c in g.Memory.Party!.Members)
                c[CombatRules.AutoCombat] = 1;
            g.Memory.Write(g.Memory.Profile.Cells.ViewFlag, 0);
            g.Encounter.LoadMonster((ushort)id, 4, 0);
            try
            {
                var fight = Start(g, kit);
                int rounds = fight.Run(200);
                if (rounds >= 200)
                    failed.Add($"{disk}/{id}: {rounds} rounds");
                foreach (var d in Said(fight, g))
                    said[d] = said.GetValueOrDefault(d) + 1;
            }
            catch (Exception e)
            {
                failed.Add($"{disk}/{id}: {e.GetType().Name} {e.Message} {e.StackTrace?.Split('\n').FirstOrDefault()}");
            }
        }
        foreach (var (d, n) in said)
            output.WriteLine($"{n} x {d}");
        Assert.True(failed.Count == 0, string.Join('\n', failed));
        Assert.True(said.Count == 0, string.Join('\n', said.Select(p => $"{p.Value} x {p.Key}")));
    }
}
