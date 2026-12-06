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
                // every id 0x80 and up of Curse's lists runs Curse's own handler (cotab-spells.md §10); the monsters'
                // specials (0x53 … 0x84, entries set by tpov_00c2:658f) need the spells (the fight's, or the camp's
                // CampSpells), reported without either
                if (id is 0x53 or 0x56 or 0x57 or 0x58 or 0x5A or 0x7E or 0x80 or 0x83 or 0x84)
                    Assert.Contains(h.Diagnostics, d => d.Contains("needs the spells") || d.Contains("nil record"));
                else
                    Assert.DoesNotContain(h.Diagnostics, d => d.Contains($"handler {id} (an effect"));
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
        FightRules.EndActions(f.Record(t)); // tpov_00ed:27e4 zeroes byte 3, the initiative: out of reach from then on
        Assert.Equal(0, f.Record(t).InitiativeValue);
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

    private sealed class Distance(int d) : IFightGeometry
    {
        public int DirectionToward(EclCharacter from, EclCharacter to) => 0;
        int IFightGeometry.Distance(EclCharacter a, EclCharacter b) => d;
    }

    /// <summary>A random source that answers the values in turn (Dice(1, n) = value + 1), then 0.</summary>
    private static Func<ushort, ushort> Rolls(params ushort[] v)
    {
        var q = new Queue<ushort>(v);
        return _ => q.Count > 0 ? q.Dequeue() : (ushort)0;
    }

    private static (EffectHandlers H, EclCharacter Target, EclCharacter Current, List<(EclCharacter, EffectEvent, string?)> Seen)
        Rig(Func<ushort, ushort> random)
    {
        var target = CotabPartyOpcodeTests.Member("T");
        var current = CotabPartyOpcodeTests.Member("C");
        var party = new EclParty();
        party.Members.AddRange([current, target]);
        party.CurrentIndex = 0;
        var rules = new EclPartyRules(new EclMemory(profile: EclProfiles.Cotab13) { Party = party }, _ => 0);
        var h = new EffectHandlers(random) { Cotab = true };
        h.AttachTo(rules);
        var seen = new List<(EclCharacter, EffectEvent, string?)>();
        h.Event += (c, e) => seen.Add((c, e, h.EffectText));
        foreach (var c in new[] { target, current })
        {
            c[CreatureField.HpMax] = 30;
            c[CreatureField.Hp] = 20;
            for (int i = 0; i < 5; i++)
                c[CreatureField.Saves + i] = 20; // saves only on a natural 20
        }
        return (h, target, current, seen);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Fire_shield_burns_an_attacker_within_one_square(int distance, bool burns)
    {
        // tpov_0064:2975: the attacker (current) within 1 square takes twice the pending damage as magic, then the cells
        // are put back
        var (h, t, cur, seen) = Rig(_ => 0);
        h.Geometry = new Distance(distance);
        Give(t, 0x8F);
        var f = new FightState { PendingDamage = 5, DamageFlags = 1 };
        h.Trigger(5, t, f);
        Assert.Equal(burns ? 10 : 20, cur[CreatureField.Hp]);
        Assert.Equal(20, t[CreatureField.Hp]);
        Assert.Equal((5, 1), (f.PendingDamage, f.DamageFlags));
        Assert.Equal(burns, seen.Any(x => x.Item2 == EffectEvent.HandlerLine && x.Item3 == EffectTexts.CotabZapped));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void Dispel_evil_sends_away_a_creature_of_bit_0(byte flags, bool gone)
    {
        // tpov_0064:2a19 on its carrier's hit (the carrier is the current character): the one hit (+0x0A) with +0x14B
        // bit 0 fails its save (natural 1 here) and is gone (status 8); 4 and 0x91 leave the carrier
        var (h, t, cur, seen) = Rig(_ => 0);
        Give(cur, 4);
        Give(cur, 0x91);
        t[CreatureField.CreatureTypeFlags] = flags;
        var f = new FightState();
        f.Record(cur).Other = t;
        h.Trigger(2, cur, f);
        Assert.Equal(gone ? 8 : 0, t[CreatureField.Status]);
        Assert.Equal(gone ? 0 : 2, cur.Effects.Count);
        Assert.Same(t, h.Cells.Other);
        Assert.Contains(seen, x => x.Item2 == EffectEvent.HandlerLine &&
            x.Item3 == (gone ? EffectTexts.CotabDispelled : EffectTexts.CotabResistsDispelEvil));
    }

    [Theory]
    [InlineData(4, EffectTexts.CotabRunsAway)]   // 1d100 = 5: runs away (Fear 0x8E for 10 minutes)
    [InlineData(29, EffectTexts.CotabConfused)]  // 30: confused, its actions end
    [InlineData(69, EffectTexts.CotabBerserk)]   // 70: berserk (0x89, param the hostile byte)
    [InlineData(89, EffectTexts.CotabEnraged)]   // 90: enraged
    public void Confusion_by_1d100(ushort roll, string text)
    {
        // tpov_0064:09d9 at a turn with no spell cast (class 21); the save after (type 4, − 2) fails on 1d20 = 1
        var (h, _, cur, seen) = Rig(Rolls(roll, 0));
        Give(cur, 0x23);
        var f = new FightState();
        f.Record(cur).InitiativeValue = 5;
        h.Trigger(0x15, cur, f);
        Assert.Contains(seen, x => x.Item3 == text);
        Assert.Equal(text == EffectTexts.CotabRunsAway, EffectHandlers.FindEffect(cur, 0x23) is null);
        if (text == EffectTexts.CotabRunsAway)
        {
            Assert.Equal(10, EffectHandlers.FindEffect(cur, 0x8E)![1]);
            Assert.Equal(0xB3, cur[CreatureField.Npc]);
            Assert.Equal(1, cur[CreatureField.AutoCombat]);
        }
        if (text == EffectTexts.CotabBerserk)
            Assert.Equal(1, EffectHandlers.FindEffect(cur, 0x89)![1]);
        if (text == EffectTexts.CotabConfused)
            Assert.Equal(0, f.Record(cur).InitiativeValue);
    }

    [Fact]
    public void Confusion_ends_on_a_saved_throw()
    {
        var (h, _, cur, _) = Rig(Rolls(89, 19)); // enraged, then a natural 20
        Give(cur, 0x23);
        h.Trigger(0x15, cur, new FightState());
        Assert.Null(EffectHandlers.FindEffect(cur, 0x23));
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(4, 9)]
    public void Minor_globe_stops_spells_below_level_4(byte level, int damage)
    {
        // tpov_0064:13ca (classes 6 and 9): DS:6FB1 a spell whose level (+1) is below 4 → nothing of it
        var (h, t, _, _) = Rig(_ => 0);
        h.SpellTable = new SpellTable(new Dictionary<int, SpellInfo> { [7] = new(2, level, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0) });
        Give(t, 0x3F);
        h.Cells.Spell = 7;
        var f = new FightState { PendingDamage = 9 };
        h.Trigger(6, t, f);
        Assert.Equal(damage, f.PendingDamage);
        h.Cells.Spell = 0; // no spell: nothing
        f.PendingDamage = 9;
        h.Trigger(6, t, f);
        Assert.Equal(9, f.PendingDamage);
    }

    [Fact]
    public void Curse_heals_a_hot_shielded_creature()
    {
        // Curse's heal tpov_00e3:23d5 has no rot test: its 0x32 is the hot Fire Shield. PoR's 0x2C647 refuses a creature
        // with 0x32 (its rot); Curse's Cure Light Wounds (id 3) heals through the engine's heal, now Curse's.
        var (h, t, _, _) = Rig(_ => 0);
        Give(t, 0x32);
        Assert.True(h.RestoreHitPoints(t, 5, false));
        Assert.Equal(25, t[CreatureField.Hp]);
        Assert.True(h.CotabRestoreHitPoints(t, 10, false));
        Assert.Equal(30, t[CreatureField.Hp]); // at most max HP
        Assert.False(h.CotabRestoreHitPoints(t, 1, true)); // the flag: only below full HP
        var por = new EffectHandlers(_ => 0);
        Assert.False(por.RestoreHitPoints(t, 1, false)); // PoR's rot test
    }

    [Fact]
    public void An_item_power_adds_and_removes_its_effect()
    {
        // tpov_0064:26d3 (0x93, PoR's 128–139 routine): the item's +0x3D effect added (param 255, removal call) and,
        // outside a fight, its handler run; on removal that effect leaves
        var (h, t, _, _) = Rig(_ => 0);
        var item = new byte[EclCharacter.ItemRecordSize];
        item[0x3D] = 0x2A;
        h.CallHandler(0x93, t, item, false);
        Assert.Equal([0x2A, 0, 0, 0xFF, 1], EffectHandlers.FindEffect(t, 0x2A)![..5]);
        h.CallHandler(0x93, t, item, true);
        Assert.Null(EffectHandlers.FindEffect(t, 0x2A));
    }

    [Theory]
    [InlineData(0, 0, 1)]   // the program: a divide error (the sum − 1 divided unsigned); fixed: 1
    [InlineData(1, 0, 1)]
    [InlineData(11, 0, 3)]  // (11 − 1) div 5 + 1
    public void Effect_0x8D_removal_sets_byte_0x191(byte level, byte old, byte want)
    {
        var (h, t, _, _) = Rig(_ => 0);
        t.Record[0x10C] = level;
        t.Record[0x114] = old;
        h.CallHandler(0x8D, t, [0x8D, 0, 0, 0, 1, 0, 0, 0, 0], true);
        Assert.Equal(want, t.Record[0x191]);
        t.Record[0x191] = 0x55;
        h.CallHandler(0x8D, t, [0x8D, 0, 0, 0, 1, 0, 0, 0, 0], false); // only on removal
        Assert.Equal(0x55, t.Record[0x191]);
    }
}
