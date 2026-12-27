using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;
using GoldBox.Data.Games;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>The Dark Queen's sound words at the events of a live fight, against the places her program sends them from (docs/re/sound.md
/// section 16.2).</summary>
[Collection("PodHostScreens")]
public sealed class DqkSoundEventTests
{
    /// <summary>A fight on the shipped save against <paramref name="monster"/>, with the words its sounds become (the hooks as
    /// DqkClientSound sets them).</summary>
    private static void Fought(byte monster, Action<Fight, List<int>> run)
    {
        var g = new PodGame(new DqkGameDirectory(DqkData.Dir!), new PodGameTests.QueuePlayer(), 1);
        g.LoadOriginal(DqkData.Open().Read("SAVGAMA.QSV")!, _ => null, 'A');
        Fought(g, monster, run);
    }

    private static void Fought(PodGame g, byte monster, Action<Fight, List<int>> run)
    {
        var words = new List<int>();
        g.Hooks.Sound = (word, n) => words.Add(word ? n : n + 1);
        g.Hooks.EffectOrAmiga = (_, word) => words.Add(word);
        for (int k = 0; k < 2; k++)
        {
            var m = g.LoadMonster(monster, 1, 8)!;
            g.Memory.Party!.Members.Add(m);
            g.Vm.PodMonsters.Add(m);
        }
        var before = PodHostScreens.RunFight;
        bool ran = false;
        PodHostScreens.RunFight = f =>
        {
            ran = true;
            words.Clear();
            run(f, words);
        };
        try
        {
            PodHostScreens.Fight(g);
        }
        finally
        {
            PodHostScreens.RunFight = before;
        }
        Assert.True(ran);
    }

    private static EclCharacter Member(Fight f) => f.List.First(c => c[FightRules.Hostile] == 0 && c[FightRules.InPlay] != 0);
    private static EclCharacter Foe(Fight f) => f.List.First(c => c[FightRules.Hostile] == 1);

    /// <summary>0x275E8, by the item's type: 13 for the seven arrow types, 7 for 28, 29 and 67, 10 for 2, 3, 6 and every other.</summary>
    [DqkFact]
    public void A_missile_sounds_by_its_type() => Fought(1, (f, words) =>
    {
        for (int type = 0; type < 256; type++)
        {
            var item = new byte[63];
            item[0x2E] = (byte)type;
            words.Clear();
            f.MissileFlightPublic(Member(f), Foe(f), item);
            Assert.Equal([type switch { 4 or 5 or 7 or 12 or 30 or 66 or 74 => 13, 28 or 29 or 67 => 7, _ => 10 }], words);
        }
    });

    /// <summary>0x5B73B: 12 for spell 47, 9 for 51, nothing for 124, 3 for any other; then the burst of 34, 47, 87, 91, 115 and 133
    /// with 12 again (0x249BF).</summary>
    [DqkFact]
    public void A_cast_sounds_by_its_spell() => Fought(1, (f, words) =>
    {
        var spells = (FightSpells)f.Spells!;
        foreach (int spell in (int[])[1, 15, 34, 47, 51, 87, 91, 115, 124, 133])
        {
            words.Clear();
            var (caster, foe) = (Member(f), Foe(f));
            spells.CastNow(f, caster, spell, () =>
            {
                spells.Targets.Clear(); // the routine finds nobody: only the cast itself is heard
                spells.Aim = ((CombatMap)f.Geometry!).Position(foe);
                return true;
            });
            int[] want = spell switch { 47 => [12, 12], 51 => [9], 124 => [], 34 or 87 or 91 or 115 or 133 => [3, 12], _ => [3] };
            Assert.True(want.SequenceEqual(words.Take(want.Length)) && (spell != 124 || !words.Contains(3)),
                $"spell {spell}: {string.Join(' ', words)}");
        }
    });

    /// <summary>0x24301: 5 with an effect's message, 4 with a damage's.</summary>
    [DqkFact]
    public void An_effects_message_and_a_damage_sound_apart() => Fought(1, (f, words) =>
    {
        var fx = (EffectHandlers)f.Effects;
        fx.EffectMessage(Foe(f), EffectTexts.PodGatesIn);
        Assert.Equal([5], words);
        words.Clear();
        Foe(f).Hp = 200;
        fx.PodNonWeaponDamage(Foe(f), 3, 0, false);
        Assert.Equal(4, words[0]);
    });

    /// <summary>The effect add's line (0x0921C), silent when it says nothing or the creature is not touched.</summary>
    [DqkFact]
    public void An_effect_given_with_a_line_sounds() => Fought(1, (f, words) =>
    {
        var fx = (EffectHandlers)f.Effects;
        Assert.True(fx.AddEffectWithMessage(Foe(f), 1, 10, 1, false, 0, false, EffectEvent.EffectGained, EffectTexts.PodGatesIn));
        Assert.Equal([5], words);
        words.Clear();
        Assert.True(fx.AddEffectWithMessage(Foe(f), 4, 10, 1, false, 0, false));
        Assert.False(fx.AddEffectWithMessage(Foe(f), 1, 10, 1, false, 1, true, EffectEvent.EffectGained, EffectTexts.PodGatesIn));
        Assert.Empty(words);
    });

    /// <summary>The spells that send 5 for a line of their own: 37 (0x566B6), 41 (0x5680E), 43 (0x56AAF, effect and item), 131 and 137
    /// (0x57417, 0x5832E). Cure light wounds shows its line without it (0x0B45A).</summary>
    [DqkFact]
    public void The_spells_own_lines_sound() => Fought(1, (f, words) => OwnLines(f, words, [131, 137], 5));

    /// <summary>Pools' program sends its effect 6 (Amiga word 5) at the same places: tpov_00bb:2ec3, :3154, :336a, :3d31 (62), :4e81
    /// (99) and the effect add tpov_00e2:20fc.</summary>
    [PodFact]
    public void Pools_sounds_at_the_same_lines() => Fought(PodGameTests.ShippedA(new PodGameTests.QueuePlayer()), 1, (f, words) =>
    {
        OwnLines(f, words, [62, 99], 5);
        words.Clear();
        Assert.True(((EffectHandlers)f.Effects).AddEffectWithMessage(Foe(f), 1, 10, 1, false, 0, false, EffectEvent.EffectGained,
            EffectTexts.PodGatesIn));
        Assert.Equal([5], words);
    });

    /// <summary>Faerie Fire's targets after the first get a cast's flight each (0x5C0ED).</summary>
    [DqkFact]
    public void Each_further_target_of_a_hold_sounds() => Fought(1, (f, words) =>
    {
        var spells = (FightSpells)f.Spells!;
        var foes = f.List.Where(c => c[FightRules.Hostile] == 1).ToList();
        Assert.True(foes.Count >= 2);
        spells.CastNow(f, Member(f), 79, () =>
        {
            spells.Targets.Clear();
            spells.Targets.AddRange(foes);
            spells.Aim = ((CombatMap)f.Geometry!).Position(foes[^1]);
            return true;
        });
        Assert.Equal(foes.Count, words.Count(w => w == 3));
    });

    /// <summary>The handlers that speak: snakes (0x537B9) and confusion (0x53AEF), whatever it does this time.</summary>
    [DqkFact]
    public void The_handlers_lines_sound() => Fought(1, (f, words) =>
    {
        var fx = (EffectHandlers)f.Effects;
        fx.PodRun(3, Foe(f), [3, 0, 0, 200, 0, 0, 0, 0, 0], false);
        Assert.Equal([5], words);
        for (int k = 0; k < 20; k++)
        {
            words.Clear();
            fx.PodRun(35, Foe(f), null, false);
            Assert.Contains(5, words);
        }
    });

    [DqkFact]
    public void The_fire_shadow_still_sounds_when_removed() => Fought(1, (fight, words) =>
    {
        var c = Foe(fight);
        ((CombatMap)fight.Geometry!).TakeOff(c);
        words.Clear();
        ((EffectHandlers)fight.Effects).CallHandler(133, c, new byte[9], true);
        Assert.Equal(12, words[0]);
    });

    /// <summary>A creature that stands up again (0x093B1) is heard, and so is a draconian that goes off (0x0993F).</summary>
    [DqkFact]
    public void Standing_up_and_a_blast_sound() => Fought(1, (f, words) =>
    {
        var fx = (EffectHandlers)f.Effects;
        Assert.True(fx.CokEnterFight(Foe(f), 20, "CombatMsg.RisesAgain"));
        Assert.Equal([5], words);
        words.Clear();
        fx.DqkWaitingBlasts[1].Add(Foe(f));
        f.DqkBursts();
        Assert.Equal(12, words[0]);
    });

    private sealed class Missing(Fight fight) : PodAttackCalls(fight)
    {
        public override bool Roll(EclCharacter att, EclCharacter def, byte defense) => false;
    }

    /// <summary>Attacks that all miss end with one 10 (0x2652F), those with ammunition with none: the missile was heard.</summary>
    [DqkFact]
    public void A_miss_sounds_once() => Fought(1, (f, words) =>
    {
        var (me, foe) = (Member(f), Foe(f));
        foreach (byte[]? ammo in new[] { null, new byte[63] })
        {
            words.Clear();
            (me[FightRules.AttacksLeft + 1], me[FightRules.AttacksLeft + 2]) = (1, 0);
            f.PodCalls = new Missing(f);
            f.RollAttacksPod(me, foe, false, ammo);
            Assert.Equal(ammo is null ? [10] : [], words);
        }
    });

    /// <summary>What both programs do: <paramref name="heals"/> are the two healing item powers.</summary>
    internal static void OwnLines(Fight f, List<int> words, int[] heals, int word)
    {
        var spells = (FightSpells)f.Spells!;
        var t = Member(f);
        int Heard(int spell)
        {
            words.Clear();
            spells.CastNow(f, t, spell, () =>
            {
                spells.Targets.Clear();
                spells.Targets.Add(t);
                spells.Aim = ((CombatMap)f.Geometry!).Position(t);
                return true;
            });
            return words.Count(w => w == word);
        }
        Assert.Equal(0, Heard(37));
        EffectHandlers.AddEffect(t, 0x21, 10, 1, false);
        Assert.Equal(1, Heard(37));
        t.Effects.Clear();
        EffectHandlers.AddEffect(t, 1, 10, 0, false); // power 0: gone at once or by the roll
        int dispelled = 0;
        for (int k = 0; k < 40 && dispelled == 0; k++)
            dispelled = Heard(41);
        Assert.Equal(1, dispelled);
        EffectHandlers.AddEffect(t, 0x2B, 10, 1, false);
        Assert.Equal(1, Heard(43));
        var cursed = new byte[63];
        cursed[0x36] = 1;
        t.Items.Clear();
        t.Items.Add(cursed);
        Assert.Equal(1, Heard(43));
        t.HpMax = 200;
        foreach (int spell in heals)
        {
            t.Hp = 1;
            Assert.Equal(1, Heard(spell));
        }
        t.Hp = 1;
        Assert.Equal(0, Heard(3));
    }
}
