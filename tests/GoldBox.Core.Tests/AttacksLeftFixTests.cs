using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// 0x1351E (attacks left after a View / Items visit) once the creature has attacked this round (combat record +8 = 1).
/// The original can leave 0x113 at the raw base rate 0xA1, giving more attacks than were left; fixed for everyone
/// (user, s86; docs/re/original-bugs.md). Each case states the original's value and the fixed one. The +8 = 0 path is
/// the oracle-backed one (FightMenuCaptureTests, the AI weapon cases) and is unchanged.
/// </summary>
public class AttacksLeftFixTests
{
    private const byte Sword = 5, LongBow = 43, Arrows = 0x49;

    private static BaseItemTable Items()
    {
        var t = new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]);
        t.Set(Sword, BaseItemTable.Slot, 0);
        t.Set(Sword, 1, 1);
        t.Set(Sword, BaseItemTable.Range, 0);
        t.Set(LongBow, BaseItemTable.Slot, 0);
        t.Set(LongBow, 1, 2);
        t.Set(LongBow, BaseItemTable.RateOfFire, 4);
        t.Set(LongBow, BaseItemTable.Range, 22);
        t.Set(LongBow, BaseItemTable.Flags, 0x0B);
        t.Set(Arrows, BaseItemTable.Slot, 10);
        return t;
    }

    private static byte[] Item(byte type, bool readied, byte count = 1)
    {
        var it = new byte[EclCharacter.ItemRecordSize];
        it[0x2E] = type;
        it[0x34] = (byte)(readied ? 1 : 0);
        it[0x39] = count;
        return it;
    }

    /// <summary>A fighter with base rate 0xA1 = 3 (3/2 attacks) and <paramref name="left"/> attacks left.</summary>
    private static (EclCharacter C, CombatRecord Rec, FightState Fight) Fighter(byte left, bool attacked, byte round, params byte[][] items)
    {
        var c = new EclCharacter { Name = "F" };
        c[FightRules.InPlay] = 1;
        c[FightRules.BaseAttacksPrimary] = 3;
        c[CreatureField.Attacks] = left;
        foreach (var it in items)
            c.Items.Add(it);
        var fight = new FightState { RoundCounter = round };
        var rec = fight.Record(c);
        rec[CombatRecord.MadeAttack] = (byte)(attacked ? 1 : 0);
        return (c, rec, fight);
    }

    private static byte Recalc(EclCharacter c, CombatRecord rec, FightState fight)
    {
        FightRules.RecalcAttacksLeft(c, rec, Items(), fight, NoFightEffects.Instance);
        return c[CreatureField.Attacks];
    }

    [Fact]
    public void Melee_kill_with_the_first_swing_then_View_keeps_the_one_attack_left()
    {
        // Odd round: 3/2 → 2 attacks; the first swing killed, 1 left. Original: 2 ≥ 2 × 1 → 0x113 = 0xA1 = 3. Fixed: 1.
        var (c, rec, fight) = Fighter(1, attacked: true, round: 1, Item(Sword, true));
        Assert.Equal(1, Recalc(c, rec, fight));
    }

    [Fact]
    public void Melee_to_bow_swap_after_attacking_gives_no_extra_shots()
    {
        // Sword swung once (kill), 1 left; swap to the long bow (rate of fire 4 → 2) with 10 arrows.
        // Original: ranged, 2 ≥ 1 → 0x113 = 0xA1 = 3. Fixed: 1.
        var (c, rec, fight) = Fighter(1, attacked: true, round: 1, Item(Sword, false), Item(LongBow, true), Item(Arrows, true, 10));
        Assert.Equal(1, Recalc(c, rec, fight));
    }

    [Fact]
    public void Bow_to_melee_swap_after_shooting_gives_no_extra_swings()
    {
        // The bow's first arrow killed, 1 left; swap to the sword with 0xA1 = 4 (2/1), even round → 2 attacks.
        // Original: 2 ≥ 2 × 1 → 0x113 = 0xA1 = 4. Fixed: 1.
        var (c, rec, fight) = Fighter(1, attacked: true, round: 0, Item(Sword, true), Item(LongBow, false), Item(Arrows, true, 10));
        c[FightRules.BaseAttacksPrimary] = 4;
        Assert.Equal(1, Recalc(c, rec, fight));
    }

    [Fact]
    public void Ammo_clamp_still_applies_and_cannot_be_beaten_by_the_visit()
    {
        // One arrow, 1 attack left. Original: clamp → 1, 1 ≥ 1 and ranged → 0x113 = 0xA1 = 3. Fixed: 1.
        var (c, rec, fight) = Fighter(1, attacked: true, round: 1, Item(LongBow, true), Item(Arrows, true, 1));
        Assert.Equal(1, Recalc(c, rec, fight));
        // Two left, one arrow: the clamp lowers it (1 < 2; original and fixed both 1).
        (c, rec, fight) = Fighter(2, attacked: true, round: 1, Item(LongBow, true), Item(Arrows, true, 1));
        Assert.Equal(1, Recalc(c, rec, fight));
    }

    [Fact]
    public void A_visit_can_still_lower_the_count()
    {
        // 2 left, swap to a weapon worth fewer: sword at 0xA1 = 2 on an even round → 1 (original and fixed: 1).
        var (c, rec, fight) = Fighter(2, attacked: true, round: 0, Item(Sword, true));
        c[FightRules.BaseAttacksPrimary] = 2;
        Assert.Equal(1, Recalc(c, rec, fight));
    }

    [Fact]
    public void A_base_rate_below_the_attacks_left_is_not_taken_either()
    {
        // A dart-like weapon at a rate of 12 halves (6 attacks; PoR's darts are 6, doubled by a trigger-0x12 effect),
        // its own ammunition (20), 0xA1 = 2; one dart
        // thrown, 5 left. Original: ranged, 6 ≥ 5 → 0x113 = 0xA1 = 2 (a View visit takes 3 attacks away). Fixed: 5.
        const byte dart = 9;
        var items = Items();
        items.Set(dart, BaseItemTable.Slot, 0);
        items.Set(dart, 1, 1);
        items.Set(dart, BaseItemTable.RateOfFire, 12);
        items.Set(dart, BaseItemTable.Range, 6);
        items.Set(dart, BaseItemTable.Flags, 0x10);
        var (c, rec, fight) = Fighter(5, attacked: true, round: 0, Item(dart, true, 20));
        c[FightRules.BaseAttacksPrimary] = 2;
        FightRules.RecalcAttacksLeft(c, rec, items, fight, NoFightEffects.Instance);
        Assert.Equal(5, c[CreatureField.Attacks]);
    }

    [Fact]
    public void Before_the_first_attack_the_new_weapon_gets_its_full_count()
    {
        // +8 = 0 is unchanged: 1 left on entry, the bow gives its own 2 (original and fixed).
        var (c, rec, fight) = Fighter(1, attacked: false, round: 1, Item(LongBow, true), Item(Arrows, true, 10));
        Assert.Equal(2, Recalc(c, rec, fight));
        (c, rec, fight) = Fighter(0, attacked: false, round: 1, Item(Sword, true));
        Assert.Equal(2, Recalc(c, rec, fight));
    }
}
