using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// SotSB's effect handlers read last (s156, lane X; docs/re/sotsb-party.md section 6): 0x17 (Spiritual Hammer's item). Matched
// under emulation: tools/scripts/sotsb_handler_oracle.py --late (handlers_late.json), SotsbLateHandlerTests.
public sealed partial class EffectHandlers
{
    /// <summary>[Test seam] Handler 0x17 as the program runs it: the new hammer is never readied
    /// (<see cref="SotsbSpiritualHammer"/>'s original bug).</summary>
    internal bool SotsbHammerAsProgram { get; set; }

    /// <summary><c>tpov_0145:13e9</c>'s list DS:0A9A (14 ids): the first record of each leaves a creature that goes out of
    /// play in a fight; then with berserk 0x4D on it and 0xFF = 0xB3 its side 0x1A8 := 0 (Curse's rule).</summary>
    public static readonly byte[] SotsbDroppedEffects =
        [0x03, 0x0B, 0x15, 0x17, 0x1B, 0x1E, 0x1F, 0x33, 0x34, 0x35, 0x5B, 0x6A, 0x6B, 0x6F];

    /// <summary>
    /// SotSB's non-weapon damage <c>tpov_0145:1d84(saved, reduction, damage, creature)</c>, read s156 against Curse's
    /// <c>tpov_00e3:1fba</c> and matched under emulation (<c>sotsb_handler_oracle.py --late</c> "damage", 1200 cases):
    /// DS:87D4 = damage, class 6; not saved → class 0x14; saved: reduction 1 → 0, 2 → half. Then, unlike Curse's,
    /// <b>nothing more unless the damage is not 0 and the creature is in play</b> (0x1A7). The message
    /// (<c>tpov_0151:270f</c>), the damage <c>tpov_0151:2953</c> (Curse's / PoR's, <see cref="FightRules.InflictDamage"/>);
    /// in a fight cast allowed (+1) := 0 and a spell being cast (+0) is lost (the line, <c>tpov_0151:149f</c>(spell,
    /// creature)), then the whole combat-record clear <c>tpov_0151:2dec</c> (+3, +0, +7, +6; Curse clears +0 only). Out
    /// of play: the line (dying or not); in a fight the effect drop <c>tpov_0145:13e9</c> (<see cref="SotsbDroppedEffects"/>),
    /// class 0x0D and, still out of play <b>with a status other than 10</b>, the map removal <c>tpov_018b:0deb</c>;
    /// otherwise the pause.
    /// </summary>
    private void SotsbNonWeaponDamage(EclCharacter c, int damage, byte saveReduction, bool saved)
    {
        F.PendingDamage = damage;
        Trigger(6, c, F);
        if (!saved)
            Trigger(0x14, c, F);
        else if (saveReduction == 1)
            F.PendingDamage = 0;
        else if (saveReduction == 2)
            F.PendingDamage = F.DamageCell(F.PendingDamage >> 1);
        if (F.PendingDamage == 0 || c[InPlay] == 0)
            return;
        Emit(c, EffectEvent.NonWeaponDamage);
        FightRules.InflictDamage(c, F.PendingDamage, InCombat ? F : null);
        if (InCombat)
        {
            var rec = F.Record(c);
            rec[CombatRecord.CastAllowed] = 0;
            if (rec[CombatRecord.SpellCast] != 0)
            {
                Emit(c, EffectEvent.CastingLost);
                SpellLost?.Invoke(c, rec[CombatRecord.SpellCast]);
                SotsbClearCombat(c);
            }
        }
        if (c[InPlay] != 0)
        {
            Emit(c, EffectEvent.DamageDone);
            return;
        }
        Emit(c, EffectEvent.GoesDown);
        if (InCombat)
        {
            RemoveEffectsHp0(c);
            Trigger(FightRules.TriggerHpZero, c, F);
            if (c[InPlay] == 0 && c[Status] != 10)
                LeaveMap?.Invoke(c);
        }
        Emit(c, EffectEvent.GoesDownDone);
    }

    /// <summary>The handlers of this file; false for any other id.</summary>
    private bool SotsbLateHandler(byte id, EclCharacter c, byte[]? node, bool removed)
    {
        switch (id)
        {
            case 0x17:
                SotsbSpiritualHammer(c, removed);
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Handler 0x17 <c>tpov_00a4:080a</c>, Spiritual Hammer's item: the first item of type 6 with +0x31 = 0x79 (the
    /// hammer) is looked for. Removed: it leaves the list (<c>tpov_0151:151b</c>). Not removed, none there and the
    /// count 0x160 below 16: a new item (type 6, +0x30 = 6, +0x31 = 0x79, +0x32 = 1, power 0x17, kind 0x80) is
    /// appended (<c>tpov_0151:164e</c>, the count left to the recalculation), and when the creature's weapon slot
    /// (record 0x165) is empty the hammer is readied (Ready <c>tpov_0100:1c0f</c> with DS:7D38 the creature, then
    /// +0x34 := 1 whatever Ready said); the line "gains " + "an item" (row 10, with the pause). Last the stat
    /// recalculation (<c>tpov_0151:2141</c>). <b>Original bug, fixed:</b> the second walk, after the add, moves past the
    /// match before its test ends the loop, so it stops on the item after the hammer, which the add put last: nil, and
    /// the hammer is never readied (400 oracle cases: Ready never runs). Here the hammer is readied (+0x34 := 1, the
    /// program's own write; Ready itself is not run, so its item handler does not add a second 0x17 record through the
    /// item-effect routine <c>tpov_00a4:3908</c>) (docs/re/original-bugs.md; <see cref="SotsbHammerAsProgram"/>).
    /// </summary>
    private void SotsbSpiritualHammer(EclCharacter c, bool removed)
    {
        var x = SotsbCalls;
        var item = c.Items.FirstOrDefault(i => i[0x2E] == 6 && i[0x31] == 0x79);
        if (removed && item is not null)
            c.Items.Remove(item);
        if (!removed && item is null && c[CreatureField.ItemCount] < 0x10)
        {
            var it = new byte[SotsbItems.RecordSize];
            it[0x2E] = 6;
            it[0x30] = 6;
            it[0x31] = 0x79;
            it[0x32] = 1;
            it[0x3D] = 0x17;
            it[0x3E] = 0x80;
            bool weaponFree = Items is null || FightRules.Equipment(c, Items)[FightRules.SlotWeapon] is null;
            c.Items.Add(it);
            if (!SotsbHammerAsProgram && weaponFree)
                it[ItemCommands.Readied] = 1;
            x.Line(c, SotsbEffectTexts.GainsItem17, 10, true);
        }
        x.Recalculate(c);
    }
}
