using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using Xunit.Abstractions;

namespace GoldBox.Core.Tests;

/// <summary>
/// The computer casts in a fight made by the kit, nothing stubbed: CokAiProgramTests compares the AI's choices with the
/// cast itself trapped, so this covers the rest of the path (<see cref="MonsterAi.CastSpell"/>,
/// <see cref="FightSpells.CastAuto"/>, the postponed slot, <see cref="FightSpells.ContinueCastingAuto"/>).
/// </summary>
public class CokAiCastsTests(ITestOutputHelper output)
{
    /// <summary>Bozaks with the spells of their own records cast them, and the spell is used up.</summary>
    [CokFact]
    public void Bozaks_cast_their_own_spells()
    {
        int casts = 0, used = 0;
        for (uint seed = 1; seed <= 8; seed++)
        {
            var x = new CokFightFixture(monster: 4, count: 3, seed: seed);
            var fight = x.Create();
            int Slots() => x.Monsters.Sum(m => Enumerable.Range(1, FightSpells.SlotCount(m) - 1).Count(i => m[0x1E + i] is > 0 and < 0x80));
            int before = Slots();
            Assert.True(before > 0, "the Bozak has no spells");
            var spells = Assert.IsType<FightSpells>(fight.Spells);
            int here = 0;
            spells.Event += (c, spell, e) =>
            {
                if (e == EffectEvent.SpellCast && x.Monsters.Contains(c))
                    here++;
            };
            bool done = false;
            for (int round = 0; round < 6 && !done; round++)
                fight.Round(out done);
            output.WriteLine($"seed {seed}: {here} cast, slots {before} -> {Slots()}");
            casts += here;
            used += before - Slots();
        }
        Assert.True(casts > 0, "no Bozak cast in eight fights");
        Assert.True(used >= casts, $"{casts} cast, {used} slots used");
    }
}
