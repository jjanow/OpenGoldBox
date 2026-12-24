using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>Where Gateway's spell routines are not Curse's (docs/re/gtsf-fight.md "Spells"), on the player's files.</summary>
public class GtsfSpellTests
{
    private sealed record Set(PorGame Game, Fight Fight, FightSpells Spells, EffectHandlers Effects, EclCharacter Caster, EclCharacter Foe)
    {
        public readonly List<EffectEvent> Said = [];
    }

    private static Set New(Action<PorGame>? before = null, uint seed = 1)
    {
        var (g, kit) = GtsfGame.New(seed: seed);
        g.Memory.Write(g.Memory.Profile.Cells.ViewFlag, 0);
        before?.Invoke(g);
        var id = Enumerable.Range(1, 254).First(i => GtsfData.Open().Monster(2, (byte)i) is not null);
        g.Encounter.LoadMonster((ushort)id, 4, 0);
        var f = kit.Create(g.Memory, g.Encounter.State, g.Rng.Next, GtsfGame.Area(g));
        var sp = (FightSpells)f.Spells!;
        sp.Bind(f);
        var s = new Set(g, f, sp, (EffectHandlers)f.Effects, f.List.First(c => c[FightRules.Hostile] == 0), f.List.First(c => c[FightRules.Hostile] != 0));
        sp.Event += (_, _, e) => s.Said.Add(e);
        s.Effects.Event += (_, e) => s.Said.Add(e);
        return s;
    }

    private static void Cast(Set s, int spell, params EclCharacter[] targets)
    {
        s.Spells.Targets.Clear();
        s.Spells.Targets.AddRange(targets);
        s.Effects.Cells.Spell = (byte)spell;
        s.Spells.Routine(spell, s.Caster);
    }

    private static void Put(EclCharacter c, byte id) => c.Effects.Add([id, 10, 0, 0, 0, 0, 0, 0, 0]);
    private static int Count(EclCharacter c, byte id) => c.Effects.Count(e => e[0] == id);

    [GtsfFact]
    public void A_fireball_under_water_does_nothing()
    {
        var s = New(g => g.Memory.Cells4900[Fight.GtsfWaterCell - 0x4B00] = 1);
        int hp = s.Foe.Hp;
        Cast(s, 0x2F, s.Foe);
        Assert.Equal(hp, s.Foe.Hp);
        Assert.Equal([EffectEvent.PlainLine], s.Said);
    }

    [GtsfFact]
    public void Raising_who_died_of_poison_costs_no_constitution()
    {
        foreach (bool poison in new[] { false, true })
        {
            var s = New();
            var t = s.Fight.List.Last(c => c[FightRules.Hostile] == 0);
            t[CreatureField.Race] = 7;
            t[CreatureField.Status] = 6;
            t[CreatureField.InPlay] = 0;
            t.Hp = 0;
            byte con = t[CreatureField.AbilitiesPermanent + 4];
            if (poison)
                Put(t, 0x37);
            Put(t, 0x16);
            Put(t, 0x0F);
            Cast(s, 0x4B, t);
            Assert.Equal(0, t[CreatureField.Status]);
            Assert.Equal(1, t.Hp);
            Assert.Equal(poison ? con : con - 1, t[CreatureField.AbilitiesPermanent + 4]);
            Assert.Equal(0, Count(t, 0x37) + Count(t, 0x16) + Count(t, 0x0F));
        }
    }

    [GtsfFact]
    public void Under_the_lock_every_record_of_an_effect_goes()
    {
        var s = New();
        Put(s.Foe, 0x0F);
        Put(s.Foe, 0x0F);
        s.Effects.Cells.Lock = 1;
        s.Effects.RemoveEffect(s.Foe, 0x0F);
        s.Effects.Cells.Lock = 0;
        Assert.Equal(0, Count(s.Foe, 0x0F));
    }

    /// <summary>What the mummy's disease took of Strength comes back with the cure, the exceptional part too.</summary>
    [GtsfFact]
    public void Curing_the_disease_gives_the_strength_back()
    {
        var s = New();
        var t = s.Caster;
        t[CreatureField.AbilitiesPermanent] = 18;
        t[CreatureField.StrengthExceptionalPermanent] = 76;
        t[CreatureField.Abilities] = 12;
        Put(t, 0x2B);
        Put(t, 0x2C);
        Cast(s, 0x27, t);
        Assert.Equal(0, Count(t, 0x2B) + Count(t, 0x2C));
        Assert.Equal(18, t[CreatureField.Abilities]);
        Assert.Equal(76, t[CreatureField.StrengthExceptional]);
    }

    /// <summary><c>tpov_00d3:0000</c>: only a mage's level (or a high ranger's) opens the mage's spells.</summary>
    [Theory]
    [InlineData(5, 0, 7, 0, false, true)]
    [InlineData(0, 0, 7, 0, false, false)]
    [InlineData(0, 9, 4, 1, true, true)]
    [InlineData(0, 8, 4, 1, true, false)]
    [InlineData(5, 0, 7, 1, true, false)]
    [InlineData(5, 0, 7, 1, false, true)]
    [InlineData(5, 0, 1, 1, true, true)]
    public void Who_casts_a_mages_spell(int mage, int ranger, int race, int armour, bool fight, bool can)
    {
        var c = new EclCharacter(new byte[0x1A6], 0x1A6, CreatureLayout.Cotab);
        c[CreatureField.Abilities + 1] = 16;
        c[CreatureField.Levels + 5] = (byte)mage;
        c[CreatureField.Levels + 4] = (byte)ranger;
        c[CreatureField.Race] = (byte)race;
        c.SetWord(c.OffsetOf(CreatureField.ReadiedPointers) + 8, (ushort)armour);
        Assert.Equal(can, FightSpells.CotabCanCast(2, c, fight, gtsf: true));
    }

    [Theory]
    [InlineData(1, 0, 12, true)]
    [InlineData(0, 0, 12, false)]
    [InlineData(1, 0, 11, false)]
    public void Who_reads_a_clerics_scroll(int cleric, int old, int itemClass, bool reads)
    {
        var c = new EclCharacter(new byte[0x1A6], 0x1A6, CreatureLayout.Cotab);
        c[CreatureField.Levels] = (byte)cleric;
        c[CreatureField.LevelsOld] = (byte)old;
        Assert.Equal(reads, CotabSpellLists.Identifies(c, itemClass, gtsf: true));
    }
}
