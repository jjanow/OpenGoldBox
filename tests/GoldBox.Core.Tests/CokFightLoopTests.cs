using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK v1.2's fight loop (<c>tpov_0058:0172</c>, s219 lane B; docs/re/cok-combat.md "The fight's loop"): one slot a
/// creature in the round's order (<c>tpov_0058:02a0</c>), trigger 0x18 before the first round, and the death throes
/// <c>tpov_00db:2375</c> after a turn. On the fixture's fight (<see cref="CokFightFixture"/>); the fight runs only in the
/// fixture until the CoK host is wired.
/// </summary>
public sealed class CokFightLoopTests
{
    [CokFact]
    public void A_round_gives_each_creature_one_turn_at_most()
    {
        var fight = new CokFightFixture(monster: 9, count: 4, seed: 3).Create();
        for (int round = 0; round < 3; round++)
        {
            var turns = new Dictionary<EclCharacter, int>();
            fight.TurnStarted = c => turns[c] = turns.GetValueOrDefault(c) + 1;
            fight.Round(out bool done);
            Assert.All(turns.Values, n => Assert.Equal(1, n));
            if (done)
                break;
        }
    }

    /// <summary>The end of round <c>tpov_0058:0b6d</c> first calls the clock <c>tpov_00af:0549</c>(1, 1): one minute,
    /// the word cell $4BC7 (area block DS:4B28 + 0x18E; cells from $4BC6), so a three-round fight leaves $4BC7 at 3
    /// from 0 (s221 F2; the cell main saw set after the caravan fight).</summary>
    [CokFact]
    public void Each_round_adds_a_minute_to_4BC7()
    {
        var fight = new CokFightFixture(monster: 9, count: 4, seed: 3).Create();
        Assert.Equal((ushort)0x4BC6, Explore.GameClock.First(fight.Memory));
        for (int i = 0; i < Explore.GameClock.Cells; i++)
            fight.Memory.Write((ushort)(0x4BC6 + i), 0);
        int rounds = 0;
        for (bool done = false; !done && rounds < 3;)
        {
            fight.Round(out done);
            rounds++;
        }
        Assert.Equal(rounds, fight.Memory.Read(0x4BC7));
    }

    [CokFact]
    public void Death_throes_hurt_the_neighbours_and_kill_the_creature()
    {
        var f = new CokFightFixture(monster: 4, count: 2, seed: 11);
        var fight = f.Create();
        var map = Assert.IsAssignableFrom<IFightMap>(fight.Geometry);
        var dying = f.Monsters[0];
        var around = map.Search(fight, dying, 1);
        Assert.Same(dying, around[0]);
        var hp = around.Skip(1).ToDictionary(o => o, o => (int)o[FightRules.Hp]);

        Assert.False(fight.QueueCokDeathThroes(dying)); // still in play: nothing
        dying[FightRules.InPlay] = 0;
        Assert.True(fight.QueueCokDeathThroes(dying));
        Assert.Equal(Fight.CokStatusDeathThroes, dying[FightRules.Status]);
        var shown = new List<EclCharacter>();
        fight.CokDeathThroesShown = shown.Add;
        fight.RunCokDeathThroes();

        Assert.Equal([dying], shown);
        Assert.Equal((byte)CreatureStatus.Dead, dying[FightRules.Status]);
        Assert.Empty(fight.CokDeathThroes);
        foreach (var (o, before) in hp)
            Assert.InRange(before - o[FightRules.Hp], 1, 6);
    }

    [CokFact]
    public void The_list_keeps_twenty_creatures()
    {
        var f = new CokFightFixture(monster: 9, count: 1);
        var fight = f.Create();
        var c = f.Monsters[0];
        c[FightRules.InPlay] = 0;
        for (int i = 0; i < 25; i++)
            fight.QueueCokDeathThroes(c);
        Assert.Equal(Fight.CokDeathThroesSlots, fight.CokDeathThroes.Count);
    }
    [CokFact]
    public void The_morale_check_removes_no_effect_at_its_start()
    {
        // tpov_005b:1316: the start's removal tpov_00db:14a2 is an empty routine in CoK (as in SotSB)
        var f = new CokFightFixture(monster: 9, count: 1);
        var fight = f.Create();
        var gob = f.Monsters[0];
        gob.Effects.Clear();
        foreach (byte id in new byte[] { 0x0D, 0x3A, 0x4A, 0x4B, 0x8B, 0x90 })
            gob.Effects.Add([id, 0, 0, 0xFF, 0, 0, 0, 0, 0]);
        fight.Record(gob)[MonsterAi.ForcedFlee] = 1; // forced to flee: nothing else removes an effect
        Assert.False(new MonsterAi([6, 8, 1, 7, 2]).CheckMorale(fight, gob));
        Assert.Equal(new byte[] { 0x0D, 0x3A, 0x4A, 0x4B, 0x8B, 0x90 }, gob.Effects.Select(e => e[0]).ToArray());
    }
}
