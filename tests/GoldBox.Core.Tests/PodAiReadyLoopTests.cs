using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// The PoD AI readying loop (docs/re/original-bugs.md): with a non-thrown ranged weapon and an enemy adjacent,
/// <c>tpov_0062:0c1a</c> readies and leaves going-on set, so the turn calls it again. When the readying keeps the
/// ranged weapon the original loops forever (s211's frozen ally turn); ours ends the creature's actions.
/// </summary>
public class PodAiReadyLoopTests
{
    /// <summary>Calls that keep the readying from changing anything: always ranged, never thrown, an enemy adjacent,
    /// Toggle refused.</summary>
    private sealed class StuckBow(Fight f, EclCharacter enemy) : PodAiCalls(f)
    {
        public int Toggles, Searches;
        public override bool Ranged(EclCharacter c) => true;
        public override bool Thrown(EclCharacter c) => false;
        public override IReadOnlyList<EclCharacter> Near(EclCharacter c, byte range, bool own) => [enemy];
        public override void Toggle(EclCharacter c, byte[]? item) => Toggles++;
        public override bool Search(EclCharacter c, byte range, bool relaxed, bool forceNew, bool own)
        {
            Searches++;
            Fight.Record(c).Other = enemy;
            return true;
        }
        public override void Trigger(EclCharacter c, int trigger) { }
        public override void Recalc(EclCharacter c) { }
        public override byte Distance(EclCharacter c, EclCharacter target) => 1;
    }

    /// <summary>Calls whose attack takes the target out of play without ending the actions, and whose trigger
    /// (0x0E, each move / attack pass) puts it back: every pass answers "not done", so only the turn's cap ends it.</summary>
    private sealed class EndlessAttack(Fight f, EclCharacter enemy) : PodAiCalls(f)
    {
        public int Attacks;
        public override bool Ranged(EclCharacter c) => false;
        public override bool CanTarget(EclCharacter c, EclCharacter target, bool own) => false;
        public override IReadOnlyList<EclCharacter> Near(EclCharacter c, byte range, bool own) => [enemy];
        public override bool Search(EclCharacter c, byte range, bool relaxed, bool forceNew, bool own)
        {
            Fight.Record(c).Other = enemy;
            return true;
        }
        public override void Trigger(EclCharacter c, int trigger) => enemy[0x1EE] = 1;
        public override void Recalc(EclCharacter c) { }
        public override byte Distance(EclCharacter c, EclCharacter target) => 1;
        public override (byte X, byte Y) Square(EclCharacter c) => (0, 0);
        public override byte DirectionToward(EclCharacter c, EclCharacter? target) => 0;
        public override bool Attack(EclCharacter c, EclCharacter target, byte[]? ammo)
        {
            Attacks++;
            target[0x1EE] = 0;
            return false;
        }
    }

    [Fact]
    public void A_turn_that_never_ends_stops_at_the_cap_with_a_diagnostic()
    {
        var (fight, me, enemy) = Setup();
        var calls = new EndlessAttack(fight, enemy);
        var ai = new PodAi(fight, calls, new byte[64], new SpellTable(new Dictionary<int, SpellInfo>(), 0x7F));
        var rec = fight.Record(me);

        var run = Task.Run(() => ai.Turn(me));
        Assert.True(run.Wait(TimeSpan.FromSeconds(20)), "the turn looped");
        run.GetAwaiter().GetResult();
        Assert.InRange(calls.Attacks, 200, 202); // one attack a pass, until the cap
        Assert.Contains(fight.Diagnostics, d => d.Contains("did not end"));
        Assert.Equal(0, rec[PodCombatRecord.ToModel(PodAi.RawInitiative)]);
    }

    private static (Fight Fight, EclCharacter Me, EclCharacter Enemy) Setup()
    {
        var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
        var me = new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod);
        var enemy = new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod);
        foreach (var x in new[] { me, enemy })
        {
            x[0x1EE] = 1; // in play
            x[0x1FC] = 20; // hp
        }
        enemy[0x1EF] = 1; // the other side
        memory.Party.Members.Add(me);
        memory.Party.Members.Add(enemy);
        var tables = new CombatTables(new byte[66 * CombatTables.TerrainEntrySize], new byte[64], new byte[16], new byte[16],
            new byte[4], new byte[8], new byte[8], new byte[60]);
        var rng = new TurboPascalRandom(1);
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * BaseItemTable.Count]), rng.Next,
            new EndActionsController(), new CombatMap(tables))
        { Program = FightProgram.Cotab, Sotsb = true, Pod = true };
        var rec = fight.Record(me);
        rec[PodCombatRecord.ToModel(PodAi.RawInitiative)] = 5;
        rec[PodCombatRecord.ToModel(PodAi.RawMovement)] = 6;
        return (fight, me, enemy);
    }

    [Fact]
    public void A_kept_ranged_weapon_with_an_enemy_adjacent_ends_the_actions()
    {
        var (fight, me, enemy) = Setup();
        var calls = new StuckBow(fight, enemy);
        var ai = new PodAi(fight, calls, new byte[64], new SpellTable(new Dictionary<int, SpellInfo>(), 0x7F));
        var rec = fight.Record(me);

        // The original's 0c1a answers "not done" here and its turn (000f) calls it again, forever.
        var run = Task.Run(() => ai.Turn(me));
        Assert.True(run.Wait(TimeSpan.FromSeconds(20)), "the turn looped");
        run.GetAwaiter().GetResult();
        Assert.InRange(calls.Searches, 2, 4); // the turn reached move / attack, and stopped after the second readying
        Assert.Equal(0, rec[PodCombatRecord.ToModel(PodAi.RawInitiative)]);
        Assert.Equal(0, rec[PodCombatRecord.ToModel(PodAi.RawMovement)]);
    }
}
