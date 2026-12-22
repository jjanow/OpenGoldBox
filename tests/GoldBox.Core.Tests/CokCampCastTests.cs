using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>Casting outside a fight in CoK (<c>tpov_00ba</c>'s cast through <see cref="CampCast"/>): the check for a missing
/// routine refused every CoK variant until s227, so Cure Light Wounds healed nobody and stayed memorised.</summary>
public class CokCampCastTests
{
    private const int CureLight = 3, Potion = 62, PotionTwin = 99;

    private static (CampCast Cast, FightSpells Spells, EclCharacter Me, EclCharacter Hurt) Camp()
    {
        var kit = new CokFightFixture().Kit;
        var party = new EclParty { CurrentIndex = 0 };
        EclCharacter New(string name)
        {
            var c = new EclCharacter(new byte[CreatureLayout.Cok.RecordSize], CreatureLayout.Cok.RecordSize, CreatureLayout.Cok) { Name = name };
            c[CreatureField.InPlay] = 1;
            c[CreatureField.HpMax] = 60;
            c[CreatureField.Hp] = 60;
            c[CreatureField.Levels] = 5; // cleric
            party.Members.Add(c);
            return c;
        }
        var me = New("ME");
        var hurt = New("HURT");
        hurt[CreatureField.Hp] = 5;
        var memory = new EclMemory(profile: EclProfiles.Cok12) { Party = party };
        var fx = new EffectHandlers(_ => 0)
        {
            List = () => party.Members, CurrentCharacter = () => party.Current, InCombat = false, Cotab = true, Cok = true,
        };
        var spells = new FightSpells(kit.Spells, fx, _ => 0) { Globals = memory.SpellGlobals, Cotab = true, Cok = true };
        return (new CampCast(spells, party), spells, me, hurt);
    }

    [CokFact]
    public void Every_spell_has_its_routine()
    {
        var spells = Camp().Spells;
        Assert.Empty(Enumerable.Range(1, 107).Where(id => !spells.ModelledHere(id)));
        Assert.False(spells.ModelledHere(0) || spells.ModelledHere(108));
    }

    [CokFact]
    public void No_camp_castable_spell_is_refused_as_missing()
    {
        for (int id = 1; id <= 107; id++)
        {
            var (cast, spells, me, hurt) = Camp();
            if (spells.Table[id].Target == 0)
                continue;
            bool done = false;
            var outcome = cast.Run(id, true, new CampCast.Hooks { PickMember = _ => hurt }, ref done);
            Assert.True(outcome is CampCast.Outcome.Cast or CampCast.Outcome.NoTarget, $"spell {id}: {outcome}");
        }
    }

    [CokFact]
    public void Cure_light_wounds_heals_the_picked_member_and_is_spent()
    {
        var (cast, spells, me, hurt) = Camp();
        me[FightSpells.Memorised] = CureLight;
        var said = new List<EffectEvent>();
        spells.Event += (_, _, e) => said.Add(e);
        bool done = false;
        Assert.Equal(CampCast.Outcome.Cast, cast.Run(CureLight, true, new CampCast.Hooks { PickMember = _ => hurt }, ref done));
        Assert.InRange(hurt.Hp, 6, 13);
        Assert.Equal(0, me[FightSpells.Memorised]);
        Assert.Equal([EffectEvent.Healed], said);
    }

    /// <summary>The knight's own Bless (105) adds its effect with Bless' line; the silent ids pass an empty string
    /// in the program (28: CS:2876).</summary>
    [CokFact]
    public void Every_effect_a_camp_spell_adds_has_its_line()
    {
        var silent = new SortedSet<int>();
        for (int id = 1; id <= 107; id++)
        {
            var (cast, spells, me, hurt) = Camp();
            if (spells.Table[id].Target == 0)
                continue;
            int spell = id;
            spells.Effects.Event += (_, e) =>
            {
                if (e == EffectEvent.EffectGained && spells.Effects.EffectText is null)
                    silent.Add(spell);
            };
            bool done = false;
            cast.Run(id, true, new CampCast.Hooks { PickMember = _ => hurt }, ref done);
        }
        Assert.Equal([28, 95, 96, 97], silent);
        Assert.Equal(EffectTexts.Blessed, EffectTexts.ForCotabSpell(105, true));
        Assert.Null(EffectTexts.ForCotabSpell(105, false));
        Assert.Equal(EffectTexts.ForSpell(23), EffectTexts.ForCotabSpell(94, false));
    }

    /// <summary>Ids 62 and 99 say their own healed words (GAME.OVR 0x31B64 / 0x32641) as an effect message.</summary>
    [CokTheory]
    [InlineData(Potion)]
    [InlineData(PotionTwin)]
    public void A_healing_potion_says_its_own_words(int spell)
    {
        var (_, spells, me, hurt) = Camp();
        var keys = new List<string?>();
        spells.Effects.Event += (_, _) => keys.Add(spells.Effects.EffectText);
        spells.Event += (_, _, e) => Assert.NotEqual(EffectEvent.Healed, e);
        spells.Targets.Add(hurt);
        spells.Routine(spell, me);
        Assert.InRange(hurt.Hp, 9, 15);
        Assert.Contains(EffectTexts.HealedBy62, keys);
    }
}
