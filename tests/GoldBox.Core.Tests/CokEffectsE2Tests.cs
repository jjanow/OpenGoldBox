using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK v1.2's E2 variants and the heal ported by lane s221-D: Charm Person <c>tpov_00ba:20f8</c> on CoK's layout, the
/// heal <c>tpov_00db:21ea</c> on the int HP properties (its byte wrap fixed) and Slow Poison on a dying character.
/// </summary>
public class CokEffectsE2Tests
{
    private const int Rec = 0x199;

    private static EclCharacter Make() => new(new byte[Rec], Rec, CreatureLayout.Cok);

    private static (EffectHandlers Fx, FightSpells Spells) Kit()
    {
        var fx = new EffectHandlers(_ => 0) { Cotab = true, Cok = true };
        var spells = new FightSpells(new SpellTable(new Dictionary<int, SpellInfo>()), fx, _ => 0) { Cotab = true, Cok = true };
        return (fx, spells);
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(0, 2)]
    [InlineData(0x80, 1)]
    public void Charm_person_leaves_a_typed_or_large_target_unaffected(byte typeFlags, byte size)
    {
        var (_, sp) = Kit();
        var t = Make();
        t[CreatureField.CreatureTypeFlags] = typeFlags;
        t[CreatureField.Size] = size;
        sp.Targets.Add(t);
        var events = new List<EffectEvent>();
        sp.Event += (_, _, e) => events.Add(e);
        sp.Routine(10, Make());
        Assert.Equal([EffectEvent.Unaffected], events);
        Assert.Empty(t.Effects);
    }

    [Fact]
    public void Charm_person_without_a_target_does_nothing()
    {
        var (_, sp) = Kit();
        var events = new List<EffectEvent>();
        sp.Event += (_, _, e) => events.Add(e);
        sp.Routine(106, Make());
        Assert.Empty(events);
    }

    [Fact]
    public void Heal_caps_at_max_hp_on_the_int_properties()
    {
        var (fx, _) = Kit();
        var c = Make();
        c.HpMax = 300;
        c.Hp = 250;
        Assert.True(fx.RestoreHitPoints(c, 30, false));
        Assert.Equal(280, c.Hp); // the program's byte add wraps to 24 (original bug)
        Assert.True(fx.CotabRestoreHitPoints(c, 200, false));
        Assert.Equal(300, c.Hp);
    }

    [Fact]
    public void Heal_with_the_flag_needs_hp_below_max()
    {
        var (fx, _) = Kit();
        var c = Make();
        c.HpMax = 10;
        c.Hp = 10;
        Assert.False(fx.RestoreHitPoints(c, 5, true));
        Assert.True(fx.RestoreHitPoints(c, 5, false));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(6)]
    public void Heal_skips_a_status_outside_the_set(byte status)
    {
        var (fx, _) = Kit();
        var c = Make();
        c.HpMax = 10;
        c[CreatureField.Status] = status;
        Assert.False(fx.RestoreHitPoints(c, 5, false));
        Assert.Equal(0, c.Hp);
    }

    [Theory]
    [InlineData(false, 0, 1)] // outside a fight: unconscious set up again in place (no handler 0x4E)
    [InlineData(true, 4, 0)] // in a fight: unconscious stays out of play
    public void Heal_out_of_play_wakes_a_dying_character_outside_a_fight(bool inCombat, byte status, byte inPlay)
    {
        var (fx, _) = Kit();
        fx.InCombat = inCombat;
        var c = Make();
        c.HpMax = 10;
        c[CreatureField.Status] = 5;
        c[CreatureField.InPlay] = 0;
        Assert.True(fx.RestoreHitPoints(c, 3, false));
        Assert.Equal(3, c.Hp);
        Assert.Equal(status, c[CreatureField.Status]);
        Assert.Equal(inPlay, c[CreatureField.InPlay]);
    }
}
