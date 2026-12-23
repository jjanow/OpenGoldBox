using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Pools of Darkness v1.10's rolls in tpov_00e2 (docs/re/pod-spells.md section 6): the saving throw tpov_00e2:12c9.
public sealed partial class EffectHandlers
{
    /// <summary>PoD tpov_00e2:186e(creature, flag), the stat recalculation (lane R's port; the PoD host wires it):
    /// called by the effect removal tpov_00e2:0104 and the spell routines (<see cref="FightSpells.PodRecalc"/>).</summary>
    public Action<int, EclCharacter>? PodRecalculate { get; set; }

    // PoD tpov_00e2:15a0's ids DS:0C6E..0C7D: PodDroppedEffects in EffectHandlers.PodDrop.cs (same 16 ids).

    /// <summary>
    /// PoD tpov_00e2:0000(creature, status, text): the line first (tpov_00ec:1b08); a creature dead, stone or gone (0x1ED
    /// 6, 7, 8) is left; else it takes the status, out of play (0x1EE = 0) with 0 hit points, drops its effects
    /// (<c>:15a0</c>, <see cref="PodDroppedEffects"/>), runs class 0x0D and, still out of play and not status 10, leaves
    /// the map (<c>tpov_0135:0f14</c>); the hold and wait; outside a fight the screen redraw <c>tpov_00ec:07c0</c>. The
    /// same steps as <see cref="InflictStatus"/> with PoD's list.
    /// </summary>
    public void PodInflictStatus(EclCharacter c, byte status, EffectEvent message, string? text = null)
    {
        // the line: tpov_00ec:1b08(creature, text, 10, 0) with the caller's text (its catalogue key in StatusText while
        // the event runs; null: the front end's wording of the event)
        StatusText = text;
        try
        {
            Emit(c, message);
        }
        finally
        {
            StatusText = null;
        }
        if (c.Pools[0x1ED] is 6 or 7 or 8)
            return;
        c.Pools[0x1ED] = status;
        c.Pools[0x1EE] = 0;
        c.Hp = 0;
        RemoveEffectsHp0(c);
        Trigger(FightRules.TriggerHpZero, c, F);
        if (c.Pools[0x1EE] == 0 && c.Pools[0x1ED] != 10)
            LeaveMap?.Invoke(c);
        Emit(c, EffectEvent.StatusDone);
    }

    /// <summary>PoD <c>tpov_00e2:0000</c>'s text while its line's event runs (<see cref="PodInflictStatus"/>): the
    /// catalogue key the front end shows instead of its own wording of the status event; null otherwise.</summary>
    public string? StatusText { get; private set; }

    /// <summary>PoD's rolls of tpov_00e2 (the saving throw's dance test). Set by the PoD kit and the PoD camp.</summary>
    public bool PodRolls { get => _podRolls || Dqk; init => _podRolls = value; }

    private readonly bool _podRolls;

    /// <summary>PoD: the effect of Otto's Irresistible Dance (spell 121's effect byte): its carrier fails every saving
    /// throw (tpov_00e2:12c9).</summary>
    public const byte PodDanceEffect = 0x76;

    /// <summary>
    /// PoD tpov_00e2:12c9(creature, type, modifier): Curse's saving throw (<see cref="SavingThrow"/>: 1d20 into
    /// DS:A7D0, 1 fails, 20 saves, else roll + save bonus 0x1E0 + modifier, DS:A7E6 = type, class 0x0C, saved when the
    /// save byte 0x132 + type ≤ the roll) with one addition after the die: a creature carrying effect 0x76
    /// (<c>tpov_00ec:27c1</c>) has its roll set to 1, so it fails.
    /// </summary>
    private void PodSaveHook(EclCharacter c)
    {
        if (PodRolls && FindEffect(c, PodDanceEffect) is not null)
            Cells.SaveRoll = 1;
    }

    /// <summary>
    /// PoD tpov_00e2:1d19(creature, damage, reduction, saved), non-weapon damage: DS:A7D8 = damage (a word), class 6;
    /// saved: reduction 1 → 0, 2 → halved (signed); not saved: class 0x14. Nothing more when the damage is not above 0
    /// (signed) or the creature is out of play (0x1EE = 0; Curse's has no such test). Else the message, the panel
    /// (<c>tpov_00ec:0c95</c>) and the damage <c>tpov_00ec:2851</c> (<see cref="FightRules.InflictDamage"/>); in a fight
    /// (DS:880C = 5) the combat record's cast allowed (+1) = 0 and a spell it was casting (+0) is lost (its memorised copy
    /// removed, <c>tpov_00ec:0x70</c> stub); now out of play: in a fight its dropped effects (<c>:15a0</c>), class 0x0D
    /// and, still out of play and not status 0x0A, it leaves the map. The holds are machine time.
    /// </summary>
    public void PodNonWeaponDamage(EclCharacter c, ushort damage, byte saveReduction, bool saved)
    {
        // DS:A7D8 is a word (EffectHandlers.PodWord.cs: Core's FightState.PendingDamage holds its low byte)
        SetPodDamage(F, damage);
        Trigger(6, c, F);
        if (saved)
        {
            if (saveReduction == 1)
                SetPodDamage(F, 0);
            else if (saveReduction == 2)
                SetPodDamage(F, (short)PodDamage(F) / 2); // CWD / IDIV: signed, toward 0
        }
        else
            Trigger(0x14, c, F); // read after: the class 0x14 handlers may change DS:A7D8
        ushort dmg = PodDamage(F);
        // the test is a signed word (> 0): a negative damage word (Harm on a creature with fewer hit points than its
        // 1d4, tpov_00bb:3ad0) does nothing
        if ((short)dmg <= 0 || c[InPlay] == 0)
            return;
        PodEffectMessageSound(0); // the message is tpov_00ec:2601(creature, 0, text) at :1eb5, its only flag-0 caller
        Emit(c, EffectEvent.NonWeaponDamage);
        PodInflictDamage(c, dmg, InCombat ? F : null); // PoD tpov_00ec:2851 (a word)
        if (InCombat)
        {
            var rec = F.Record(c);
            rec[CombatRecord.CastAllowed] = 0;
            if (rec[CombatRecord.SpellCast] > 0)
            {
                Emit(c, EffectEvent.CastingLost);
                FightSpells.RemoveSpell(c, rec[CombatRecord.SpellCast], KeepCastSpells);
                rec[CombatRecord.SpellCast] = 0;
                if (Dqk)
                    PodCombatRows.EndActions(rec); // DQK 0x08F04: the turn ends too (0x247E1)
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
            if (c[InPlay] == 0 && c[CreatureField.Status] != 0x0A)
                LeaveMap?.Invoke(c);
        }
        Emit(c, EffectEvent.GoesDownDone);
    }

    /// <summary>PoD DS:A7E9 after <see cref="PodWeaponRoll"/>: the roll was a natural 17 or more and hit.</summary>
    public bool PodWeaponRollHigh { get; private set; }

    /// <summary>
    /// PoD <c>tpov_00e2:112c</c>(bonus, creature), ECL DAMAGE's attack on a party member (s186 lane S3, read from the
    /// program): DS:A7DE = 1d20 (<c>tpov_00e2:1374</c>); 1 or less (signed) misses with DS:A7E9 untouched; DS:A7E9 =
    /// roll above 16; 20 → 100; class 0x10 on the creature (it may change the roll); a hit when the roll is not negative
    /// and the creature's AC 0x1F2 (unsigned) is below roll + <paramref name="bonus"/> (unsigned byte); DS:A7E9 stays set
    /// only on a hit.
    /// </summary>
    public bool PodWeaponRoll(EclCharacter c, byte bonus)
    {
        var f = F;
        f.AttackRoll = (sbyte)Dice(1, 20);
        if (f.AttackRoll <= 1)
            return false;
        bool high = f.AttackRoll > 16;
        if (f.AttackRoll == 20)
            f.AttackRoll = 100;
        Trigger(0x10, c, f);
        bool hit = f.AttackRoll >= 0 && c.Pools[0x1F2] < f.AttackRoll + bonus;
        PodWeaponRollHigh = high && hit;
        return hit;
    }
}
