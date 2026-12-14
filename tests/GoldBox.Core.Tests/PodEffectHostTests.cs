using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's handler unit tpov_007c on the live engine (<see cref="EffectHandlers.PodRun"/> with its host
/// <c>PodHost</c>, s186 lane S3): the calls out and inputs PodEffectHandlerTests answers from the program's log reach
/// the game's ports: the status tpov_00e2:0000, the spell loss tpov_00ec:186d, the Strength bonus tpov_00ec:1712, the
/// dice count DS:A7D6 (tpov_00e2:13bf), the readied weapon and item table, the level drain's tables and tpov_00aa:36ba.
/// </summary>
public class PodEffectHostTests
{
    private static EclCharacter Creature()
    {
        var r = new byte[0x1FE];
        r[0x151 + 2] = 2; // fighter 2
        r[0xB2] = 20;
        r[0x17C] = 20;
        r[0x1FC] = 20;
        r[0x1EE] = 1;     // in play
        for (int i = 0; i < 5; i++)
            r[0x132 + i] = 19;
        return new EclCharacter(r, 0x1FE, CreatureLayout.Pod);
    }

    /// <summary>An engine on PoD's handler unit whose dice all roll 1, the carrier's combat record pointing at
    /// <paramref name="other"/>, in a fight (DS:880C = 5).</summary>
    private static (EffectHandlers Fx, PodEffects Unit) Engine(EclCharacter other, byte[]? ds = null, FightState? state = null)
    {
        var fx = new EffectHandlers(_ => 0) { Cotab = true, PodRolls = true };
        if (ds is not null)
            fx.PodRecalcs = new PodRecalc(ds);
        var unit = fx.UsePodEngine();
        unit.Mode = 5;
        unit.CombatOf = _ => new PodCombat(new byte[0x16]) { Target = other };
        fx.PodUseFightState(state ?? new FightState());
        return (fx, unit);
    }

    /// <summary>Id 0x75 (the table's tpov_00a1:4c33, the eye rays, outside tpov_007c) reaches the rays' host
    /// (EffectHandlers.PodRays.cs) instead of "not ported"; with no fight attached the host says what it lacks.</summary>
    [Fact]
    public void Handler_0x75_runs_the_eye_rays_host_tpov_00a1_4c33()
    {
        var (fx, _) = Engine(Creature());
        fx.PodRun(0x75, Creature(), null, false);
        Assert.DoesNotContain(fx.Diagnostics, d => d.Contains("not ported") || d.Contains("no PoD handler"));
        Assert.Contains(fx.Diagnostics, d => d.Contains("eye rays (id 0x75)"));
    }

    [Fact]
    public void A_handlers_combat_line_sets_the_status_tpov_00e2_0000()
    {
        var other = Creature();
        var (fx, _) = Engine(other);
        fx.PodRun(0x41, Creature(), null, false); // PoD tpov_007c:178e: the other fails its save (1d20 = 1)
        Assert.Equal(7, other[0x1ED]);
        Assert.Equal(0, other[0x1EE]);
        Assert.Equal(0, other[0x1FC]);
        Assert.DoesNotContain(fx.Diagnostics, d => d.Contains("no host yet"));
    }

    [Fact]
    public void The_lost_spell_handler_forgets_it_tpov_00ec_186d()
    {
        var c = Creature();
        c[0x1E] = 5;
        var fx = new EffectHandlers(_ => 0) { Cotab = true, PodRolls = true };
        var unit = fx.UsePodEngine();
        unit.Mode = 5;
        var rec = new PodCombat(new byte[0x16]);
        rec.Bytes[0] = 5; // casting spell 5
        unit.CombatOf = _ => rec;
        fx.PodRun(0x15, c, null, false); // PoD tpov_007c:0542
        Assert.Equal(0x85, c[0x1E]);     // kept pending (bit 7), as tpov_00ec:186d
        Assert.Equal(0, rec.Bytes[0]);
        Assert.DoesNotContain(fx.Diagnostics, d => d.Contains("tpov_00ec:186d"));
    }

    [Fact]
    public void The_strength_handler_adds_the_strength_bonus_and_feeds_the_dice_count()
    {
        var c = Creature();
        c[0x11] = 18;
        c[0x1C] = 100; // 18/00 (current Strength 0x11, exceptional 0x1C)
        var other = Creature();
        other[0x1A5] = 1;
        var (fx, unit) = Engine(other);
        fx.PodRun(0x4B, c, null, false); // PoD tpov_007c:1bba: Strength bonus + 6d6 (tpov_00e2:13bf)
        Assert.Equal(6 + PodRecalc.StrDamage(c.Record), unit.Damage);
        Assert.NotEqual(0, PodRecalc.StrDamage(c.Record));
        Assert.Equal(6, unit.Cell(0xA7D6));
        Assert.DoesNotContain(fx.Diagnostics, d => d.Contains("tpov_00ec:1712"));
    }

    [Fact]
    public void A_missile_handler_sees_the_readied_weapon_and_the_item_table()
    {
        var ds = new byte[0x10000];
        ds[PodRecalc.ItemTable + 16 * 3 + 0] = 0;  // type 3: the weapon slot
        ds[PodRecalc.ItemTable + 16 * 3 + 7] = 1;  // DS:94DD + 16·3: below 2
        var cur = Creature();
        var it = new byte[0x3F];
        it[0x2E] = 3;
        it[CombatRules.ItemEquipped] = 1;
        cur.Items.Add(it);
        var state = new FightState { PendingDamage = 10 };
        var (fx, unit) = Engine(Creature(), ds, state);
        fx.CurrentCharacter = () => cur;
        fx.PodRun(0x42, Creature(), null, false); // PoD tpov_007c:17f2 with tpov_007c:0f85
        Assert.Equal(5, state.PendingDamage); // halved
        Assert.Same(it, unit.WeaponOf(cur));
        Assert.Equal(1, unit.ItemTable![3 * 16]);
    }

    [Fact]
    public void The_level_drain_lowers_a_level_with_the_programs_tables_tpov_007c_24f9()
    {
        var ds = new byte[0x10000];
        ds[PodTraining.Experience + 2 * 0x12D + 2 * 4] = 0x40; // fighter level 2 at 0x40
        ds[PodTraining.ClassBits + 2] = 4;
        var other = Creature();
        var (fx, unit) = Engine(other, ds);
        fx.PodRun(0x65, Creature(), null, false); // PoD tpov_007c:2827: one level
        Assert.Equal(1, other[0x151 + 2]);
        Assert.Equal(0x20, other[0x172]);       // halfway between levels 1 and 2
        Assert.Equal(2, other[0x15F + 2]);       // the old level kept
        Assert.NotNull(unit.XpTable);
        Assert.DoesNotContain(fx.Diagnostics, d => d.Contains("no host yet"));
    }

    /// <summary>ECL DAMAGE's attack PoD tpov_00e2:112c: 1d20 (1 misses), a hit when AC 0x1F2 &lt; roll + bonus, DS:A7E9
    /// for a hit on 17 or more, 20 counts 100.</summary>
    [Theory]
    [InlineData(0, 20, 5, false, false)]   // 1: a miss
    [InlineData(15, 20, 5, true, false)]   // 16 + 5 > 20
    [InlineData(15, 21, 5, false, false)]  // 16 + 5 = 21: not below
    [InlineData(16, 21, 5, true, true)]    // 17: high
    [InlineData(19, 120, 0, false, false)] // 20 → 100, AC 120 not below
    [InlineData(19, 99, 0, true, true)]
    public void Ecl_damage_attack_is_tpov_00e2_112c(int rand, int ac, int bonus, bool hit, bool high)
    {
        var fx = new EffectHandlers(_ => (ushort)rand) { Cotab = true, PodRolls = true };
        var c = Creature();
        c[0x1F2] = (byte)ac;
        Assert.Equal(hit, fx.PodWeaponRoll(c, (byte)bonus));
        Assert.Equal(high, fx.PodWeaponRollHigh);
    }

    /// <summary>Handlers 0x32 (fire, DS:A7E7) and 0x36 (cold, DS:94D5, an original bug fixed: the save too) double the
    /// damage only when the last saving throw (tpov_00e2:12c9) failed.</summary>
    [Theory]
    [InlineData(0x32, 1, 0, 20)]
    [InlineData(0x32, 1, 1, 10)]
    [InlineData(0x36, 2, 0, 20)]
    [InlineData(0x36, 2, 1, 10)]
    public void Fire_and_cold_double_after_a_failed_save(int id, int element, int saved, int want)
    {
        var state = new FightState { PendingDamage = 10, DamageFlags = (byte)element };
        var (fx, _) = Engine(Creature(), null, state);
        fx.Cells.SaveSucceeded = (byte)saved;
        fx.PodRun((byte)id, Creature(), null, false); // PoD tpov_007c:1237 / :126e
        Assert.Equal(want, state.PendingDamage);
    }

    [Fact]
    public void Handler_0x74_reads_the_phase_1_attacks_made_DS_AED7()
    {
        var state = new FightState();
        state.AttacksMade[1] = 1; // 1d10
        var (fx, unit) = Engine(Creature(), null, state);
        fx.PodRun(0x74, Creature(), null, false); // PoD tpov_007c:2ee2
        Assert.Equal(1, unit.CellAED7);
        Assert.Equal(4 + 1, unit.Damage); // Strength 0: bonus 0, + 4 + 1d10 (1)
    }

    /// <summary>A call out of the unit that runs handlers again sees the unit's cells: handler 0x6C (tpov_007c:2a92)
    /// sets element 9 and the dice count 2 (tpov_00e2:13bf) before the damage, so the target's class 6 handler 0x3D
    /// (tpov_007c:15b8, element bit 0) lowers it per die; with the engine's stale cells (element 0) it would not.</summary>
    [Fact]
    public void Nested_handlers_see_the_units_cells()
    {
        int Loss(bool withResist)
        {
            var t = Creature();
            t[0xB2] = t[0x1FC] = 50;
            if (withResist)
                t.Effects.Add([0x3D, 10, 0, 0, 0, 0, 0, 0, 0]);
            var fx = new EffectHandlers(_ => 2) { Cotab = true, PodRolls = true }; // each die 3, the save 3: failed
            var unit = fx.UsePodEngine();
            unit.Mode = 5;
            unit.CombatOf = _ => new PodCombat(new byte[0x16]) { Target = t };
            fx.PodUseFightState(new FightState());
            fx.PodRun(0x6C, Creature(), null, false);
            return 50 - t[0x1FC];
        }
        Assert.Equal(6, Loss(false));
        Assert.True(Loss(true) < 6, $"loss {Loss(true)}");
    }

    [Fact]
    public void Handler_0x59_reads_the_round_counter_DS_AE8D()
    {
        var state = new FightState { RoundCounter = 3 };
        var (fx, unit) = Engine(Creature(), null, state);
        var node = new byte[9];
        node[3] = 0x25;
        fx.PodRun(0x59, Creature(), node, false); // PoD tpov_007c:2003: counter set → bit 4 marked, attack roll 0xFF
        Assert.Equal(3, unit.CellAE8D);
        Assert.Equal(0x35, node[3]);
    }
}
