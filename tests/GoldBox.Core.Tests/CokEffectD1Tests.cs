using System.Reflection;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's own effect handlers of group D1 (s220, <c>EffectHandlers.CokD1.cs</c>, docs/re/cok-effects.md section 2), each
/// against its reading of the cok12 decompilation (the readings are in the method summaries). Dice: every die rolls 1.
/// </summary>
public class CokEffectD1Tests
{
    private static EffectHandlers Fx(FightState? f = null)
    {
        var fx = new EffectHandlers(_ => 0) { Cotab = true, Cok = true, CanRevive = _ => true };
        typeof(EffectHandlers).GetField("_fight", BindingFlags.NonPublic | BindingFlags.Instance)!
            .SetValue(fx, f ?? new FightState());
        return fx;
    }

    private static EclCharacter C(byte hostile = 0, byte inPlay = 1, byte hp = 30)
    {
        var c = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
        c[0x18A] = hostile;
        c[0x189] = inPlay;
        c[0x197] = hp;
        return c;
    }

    private static byte[] Give(EclCharacter c, byte id) => EffectHandlers.AddEffect(c, id, 0, 0, false);

    private static byte[] Ids(EclCharacter c) => c.Effects.Select(e => e[0]).ToArray();

    [Theory]
    [InlineData(5)]
    [InlineData(19)]
    [InlineData(24)]
    [InlineData(92)]
    public void Empty_routine_does_nothing(byte id)
    {
        var fx = Fx();
        var c = C();
        var before = c.Record.ToArray();
        fx.CallHandler(id, c, null, false);
        Assert.Equal(before, c.Record);
        Assert.Empty(fx.Diagnostics);
    }

    [Fact]
    public void Death_throes_marks_an_out_of_play_creature_and_drops_effect_0x44()
    {
        var fx = Fx();
        var c = C(inPlay: 0);
        Give(c, 0x44);
        fx.CallHandler(68, c, null, false);
        Assert.Equal(Fight.CokStatusDeathThroes, c[0x188]);
        Assert.Empty(c.Effects);

        var live = C();
        Give(live, 0x44);
        fx.CallHandler(68, live, null, false);
        Assert.Equal(0, live[0x188]);
        Assert.Equal([0x44], Ids(live));
    }

    [Fact]
    public void Goes_mad_revives_with_20_hp_and_its_effects()
    {
        var fx = Fx();
        var c = C(inPlay: 0, hp: 0);
        c[0x188] = 5;
        var node = Give(c, 0x0D);
        c[0x1E] = 7;
        c[0x1E + 0x39] = 7;
        fx.CallHandler(13, c, node, false);
        Assert.Equal(0, c[0x188]);
        Assert.Equal(1, c[0x189]);
        Assert.Equal(20, c[0x197]);
        Assert.Equal([0x20, 0x30, 0x39, 0x3A], Ids(c));
        Assert.Equal(6, c.Effects[3][1]); // 6 minutes
        Assert.Equal(0, c[0x1E]);
        Assert.Equal(0, c[0x1E + 0x39]);

        var well = C();
        Give(well, 0x0D);
        fx.CallHandler(13, well, null, false);
        Assert.Equal([0x0D], Ids(well));
    }

    [Fact]
    public void Goes_mad_keeps_status_bytes_when_the_square_is_refused()
    {
        var fx = Fx();
        fx.CanRevive = _ => false;
        var c = C(inPlay: 0, hp: 0);
        c[0x188] = 5;
        Give(c, 0x0D);
        fx.CallHandler(13, c, null, false);
        Assert.Equal(0, c[0x188]);
        Assert.Equal(1, c[0x189]);
        Assert.Equal(0, c[0x197]);
        Assert.Equal([0x0D], Ids(c));
    }

    [Fact]
    public void New_form_swaps_the_effects()
    {
        var fx = Fx();
        var c = C(inPlay: 0, hp: 0);
        c[0x188] = 5;
        foreach (byte id in new byte[] { 0x20, 0x04, 0x30, 0x39, 0x3A, 0x11 })
            Give(c, id);
        fx.CallHandler(32, c, null, false);
        Assert.Equal(20, c[0x197]);
        Assert.Equal([0x11, 0x3B, 0x3C, 0x42], Ids(c));
    }

    [Fact]
    public void Form_ends_only_on_removal()
    {
        var fx = Fx();
        var c = C();
        foreach (byte id in new byte[] { 0x04, 0x20, 0x30, 0x39 })
            Give(c, id);
        fx.CallHandler(58, c, null, false);
        Assert.Equal([0x04, 0x20, 0x30, 0x39], Ids(c));
        fx.CallHandler(58, c, null, true);
        Assert.Equal([0x3B, 0x3C], Ids(c));
        Assert.Equal(1, c.Effects[1][4]); // 0x3C's removal runs its handler
    }

    [Fact]
    public void Immolation_burns_the_listed_creatures_in_play()
    {
        var fx = Fx();
        var c = C();
        var a = C(hostile: 1);
        var down = C(inPlay: 0, hp: 9);
        fx.CokAround = _ => [c, a, down];
        fx.CallHandler(48, c, null, false);
        Assert.Equal(30, c[0x197]);
        Assert.Equal(29, a[0x197]);
        Assert.Equal(9, down[0x197]);
    }

    [Fact]
    public void Zap_hits_the_first_listed_of_the_other_side_and_ends_the_actions()
    {
        var f = new FightState();
        var fx = Fx(f);
        var c = C();
        var friend = C();
        var foe1 = C(hostile: 1);
        var foe2 = C(hostile: 1);
        fx.CokAround = _ => [c, friend, foe1, foe2];
        f.Record(c)[CombatRecord.Movement] = 3;
        fx.CallHandler(66, c, null, false);
        Assert.Equal(30, friend[0x197]);
        Assert.Equal(28, foe1[0x197]);
        Assert.Equal(30, foe2[0x197]);
        Assert.Equal(0, f.Record(c)[CombatRecord.Movement]);
    }

    [Fact]
    public void Explosion_takes_the_creature_and_hurts_the_listed()
    {
        var fx = Fx();
        var c = C();
        var a = C(hostile: 1);
        fx.CokAround = _ => [c, a];
        fx.CallHandler(60, c, null, false);
        Assert.Equal(1, c[0x189]); // not on a call without removal
        fx.CallHandler(60, c, null, true);
        Assert.Equal(8, c[0x188]);
        Assert.Equal(0, c[0x189]);
        Assert.Equal(27, a[0x197]); // 3d6 at 1 each
    }

    private sealed class Near(int distance) : IFightGeometry
    {
        public int DirectionToward(EclCharacter from, EclCharacter to) => 0;
        public int Distance(EclCharacter a, EclCharacter b) => distance;
    }

    [Theory]
    [InlineData(1, 2 + 1 + 0 + 2, 40)]      // next to it: plus + 1d6 + Str damage (0) + 2, THAC0 base + Str hit (0)
    [InlineData(3, 2 + 1 + 1, 40 + 2)]      // further: plus + 1d4 + 1, THAC0 base + Dex 17's missile bonus
    public void Weapon_blow_sets_damage_and_thac0(int distance, int damage, int thac0)
    {
        var f = new FightState();
        var fx = Fx(f);
        var c = C();
        c[0x59] = 40;
        c[0x17] = 17;
        var weapon = new byte[0x3F];
        weapon[0x32] = 2;
        fx.CokWeapon = _ => weapon;
        fx.Geometry = new Near(distance);
        f.Record(c).Other = C(hostile: 1);
        fx.CallHandler(7, c, null, false);
        Assert.Equal(damage, f.PendingDamage);
        Assert.Equal(thac0, c[0x18C]);
    }
}
