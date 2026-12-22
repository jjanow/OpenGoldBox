using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>DKoK v1.10's fight through the ordinary host: the shipped party against monsters LOADMON reads from the shipped
/// MON blocks, COMBAT on the kit (docs/re/dkk-combat.md).</summary>
public sealed class DkkFightTests
{
    private static string Outcome(DkkFightFixture f) => string.Join(";", f.Party.Concat(f.Monsters)
        .Select(c => $"{c.Name} {c.Hp} {c[FightRules.Status]} {c[FightRules.InPlay]}")) + $" r{f.Fought!.State.RoundCounter} {f.Rng.Seed:X8}";

    /// <summary>A seeded fight from a shipped block plays to the end: one side is out, blows did damage, and the same seed gives
    /// the same fight.</summary>
    [DkkTheory]
    [InlineData(26, 4, 1u)]
    [InlineData(67, 2, 7u)]
    [InlineData(1, 6, 3u)]
    public void A_shipped_fight_plays_to_the_end(int monster, int count, uint seed)
    {
        int hits = 0;
        DkkFightFixture Play()
        {
            var f = new DkkFightFixture(seed, 2, (monster, count));
            Assert.Equal(count, f.Monsters.Count);
            f.Starting = fight => fight.State.AttackMessage = m => hits += m.Hit && m.Damage > 0 ? 1 : 0;
            f.Host.Combat();
            return f;
        }
        var first = Play();
        Assert.True(hits > 0);
        Assert.True(first.Fought!.Dkk);
        Assert.Contains(0, first.Fought.State.TeamCount.Take(2).Select(v => (int)v));
        Assert.InRange(first.Fought.State.RoundCounter, 1, 100);
        Assert.Equal(Outcome(first), Outcome(Play()));
    }

    /// <summary>Every shipped monster fights without an exception and to an end.</summary>
    [DkkFact]
    public void Every_shipped_monster_fights_to_the_end()
    {
        int fought = 0;
        for (int id = 1; id < 128; id++)
        {
            var f = new DkkFightFixture((uint)id, 1, (id, 3));
            if (f.Monsters.Count == 0)
                continue;
            string name = f.Monsters[0].Name;
            f.Host.Combat();
            fought++;
            Assert.True(f.Fought!.State.RoundCounter < 100, $"{id} {name}: {f.Fought.State.RoundCounter} rounds");
        }
        Assert.True(fought > 40, $"{fought} monsters");
    }

    /// <summary>The fight's end clears script cell $7F72, the party's movement of the fight (<c>tpov_003b:1318</c>).</summary>
    [DkkFact]
    public void The_end_of_a_fight_clears_the_partys_movement_cell()
    {
        var f = new DkkFightFixture(1, 2, (26, 4));
        f.Memory.Write(CokRecalc.PartyMovementCell, 3);
        f.Host.Combat();
        Assert.NotNull(f.Fought);
        Assert.Equal(0, f.Memory.Read(CokRecalc.PartyMovementCell));
    }

    /// <summary><c>tpov_0089:0230</c>: a creature with type bit 8 only goes down; <c>:28a0</c>: item type 0x42 flies as an arrow.</summary>
    [Fact]
    public void A_creature_of_kind_bit_8_goes_down_without_the_death_words()
    {
        var c = new EclCharacter(new byte[DkkRecord.Size], DkkRecord.Size, CreatureLayout.Dkk);
        Assert.False(Fight.DkkSilentDeath(c));
        c[CreatureField.TypeByte] = 8;
        Assert.True(Fight.DkkSilentDeath(c));
        Assert.Equal(GoldBox.Core.Sound.SoundCue.MissileIn, Fight.CokMissileCue(0x42, dkk: true));
        Assert.Equal(GoldBox.Core.Sound.SoundCue.Miss, Fight.CokMissileCue(0x42));
    }
}
