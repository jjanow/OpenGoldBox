using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's effect handlers behind DAMAGE's triggers (tpov_00e3:0414, classes 12 and 16; table tpov_0064:2ad8):
/// the five that changed from PoR's (20, 25, 37, 47, 48) and the three new ones (4, 50, 54) on the 422-byte record.
/// </summary>
public class CotabEffectHandlerTests
{
    private static (EffectHandlers H, EclCharacter Target, EclCharacter Current) Rig()
    {
        var target = CotabPartyOpcodeTests.Member("T");
        var current = CotabPartyOpcodeTests.Member("C");
        var party = new EclParty();
        party.Members.AddRange([current, target]);
        party.CurrentIndex = 0;
        var rules = new EclPartyRules(new EclMemory(profile: EclProfiles.Cotab13) { Party = party }, _ => 0);
        var h = new EffectHandlers(_ => 0) { Cotab = true };
        h.AttachTo(rules);
        return (h, target, current);
    }

    private static void Give(EclCharacter c, byte id) => c.Effects.Add([id, 0, 0, 0, 0, 0, 0, 0, 0]);

    [Fact]
    public void Every_class_12_and_16_id_runs_on_the_Curse_record()
    {
        foreach (var cls in new[] { 12, 16 })
            foreach (var id in EffectHandlers.CotabClasses[cls])
            {
                var (h, t, _) = Rig();
                Give(t, id);
                h.Trigger(cls, t, new FightState());
                Assert.DoesNotContain(h.Diagnostics, d => d.Contains("not modelled"));
            }
    }

    [Fact]
    public void The_VM_wires_the_Curse_handlers_for_DAMAGE()
    {
        var vm = new EclVm(new EclMemory(profile: EclProfiles.Cotab13), new ScriptedEclHost());
        Assert.True(vm.Effects.Cotab);
        Assert.NotNull(vm.PartyRules.CotabEffectTrigger);
        Assert.Null(vm.PartyRules.EffectTrigger);
    }

    [Fact]
    public void Every_listed_id_runs_on_an_effect_record()
    {
        // ids 0x80 and up are PoR's item handlers (they read an item's +0x3D): on Curse's 9-byte effect records they
        // are reported and skipped
        foreach (var (cls, ids) in EffectHandlers.CotabClasses)
            foreach (var id in ids)
            {
                var (h, t, _) = Rig();
                Give(t, id);
                h.Trigger(cls, t, new FightState());
                if (id >= 0x80 && id != 0x88) // 0x88: Curse's Entangle handler tpov_0064:27cc, ported (cotab-spells.md §10)
                    Assert.Contains(h.Diagnostics, d => d.Contains($"handler {id}"));
            }
    }

    [Fact]
    public void Classes_without_a_list_run_nothing()
    {
        // tpov_00e3:0414 has lists for classes 1..0x17 only (PoR's class 0 runs 0x7E; Curse's none)
        var (h, t, _) = Rig();
        Give(t, 0x7E);
        Give(t, 0x8A);
        var f = new FightState { PendingDamage = 8, TargetBlocked = 0 };
        h.Trigger(0, t, f);
        h.Trigger(0x18, t, f);
        Assert.Equal(8, f.PendingDamage);
        Assert.Equal(0, f.TargetBlocked);
        Assert.Empty(h.Diagnostics);
        Assert.Equal([0x8A], EffectHandlers.CotabClasses[0x16]);
    }

    [Theory]
    [InlineData(0x32, 2, 1, 2 + 10, 8)]  // 50: cold → save + 2
    [InlineData(0x32, 1, 0, 10, 16)]     // 50: fire, failed save → damage × 2
    [InlineData(0x32, 1, 1, 10, 8)]      // 50: fire, saved → nothing
    [InlineData(0x36, 1, 0, 2 + 10, 8)]  // 54: fire → save + 2
    [InlineData(0x36, 2, 0, 10, 16)]     // 54: cold, failed save → damage × 2 (the program's DS:5D0B test fixed)
    [InlineData(0x36, 2, 1, 10, 8)]      // 54: cold, saved → nothing
    [InlineData(0x14, 1, 0, 3 + 10, 4)]  // 20 Resist Fire: halved, save + 3
    public void Save_class_elements(byte id, byte element, byte saved, int saveRoll, int damage)
    {
        var (h, t, _) = Rig();
        Give(t, id);
        h.Cells.SaveRoll = 10;
        h.Cells.SaveSucceeded = saved;
        var f = new FightState { DamageFlags = element, PendingDamage = 8 };
        h.Trigger(12, t, f);
        Assert.Equal(saveRoll, h.Cells.SaveRoll);
        Assert.Equal(damage, f.PendingDamage);
    }

    [Fact]
    public void Effect_4_takes_7_off_against_the_0x14B_bit()
    {
        var (h, t, cur) = Rig();
        Give(t, 4);
        var f = new FightState { AttackRoll = 10 };
        h.Trigger(16, t, f);
        Assert.Equal(10, f.AttackRoll);
        cur[CreatureField.CreatureTypeFlags] = 1;
        h.Trigger(16, t, f);
        Assert.Equal(3, f.AttackRoll);
    }

    [Fact]
    public void Invisibility_takes_4_off_only_when_not_seen()
    {
        var (h, t, cur) = Rig();
        Give(t, 0x19);
        var f = new FightState { AttackRoll = 10 };
        Give(cur, 0x18); // sees invisible
        h.Trigger(16, t, f);
        Assert.Equal(10, f.AttackRoll); // PoR would take 4 off here
        Assert.Equal(0, f.TargetBlocked);
        cur.Effects.Clear();
        h.Trigger(16, t, f);
        Assert.Equal(6, f.AttackRoll);
        Assert.Equal(1, f.TargetBlocked);
    }

    [Fact]
    public void Blink_blocks_at_combat_record_byte_3_zero()
    {
        var (h, t, _) = Rig();
        Give(t, 0x25);
        var f = new FightState { AttackRoll = 10 };
        f.Record(t).InitiativeValue = 5;
        h.Trigger(16, t, f);
        Assert.Equal(10, f.AttackRoll);
        f.Record(t).InitiativeValue = 0;
        h.Trigger(16, t, f);
        Assert.Equal(-1, f.AttackRoll);
        Assert.Equal(1, f.TargetBlocked);
    }

    [Theory]
    [InlineData(0x2F, 2, 2, 6)]
    [InlineData(0x2F, 10, 0x82, 6)]
    [InlineData(0x2F, 1, 2, 10)]
    [InlineData(0x30, 1, 0x82, 6)]
    [InlineData(0x30, 1, 1, 10)]
    [InlineData(0x30, 2, 2, 10)]
    public void Size_and_type_defences(byte id, byte type, byte size, int attack)
    {
        var (h, t, cur) = Rig();
        Give(t, id);
        cur[CreatureField.CreatureType] = type;
        cur[CreatureField.Size] = size;
        var f = new FightState { AttackRoll = 10 };
        h.Trigger(16, t, f);
        Assert.Equal(attack, f.AttackRoll);
    }
}
