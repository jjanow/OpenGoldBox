using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Curse of the Azure Bonds v1.3: the spell routines of ids 65 and up (tpov_00c2:414a … :57f1, the routine table DS:72BA
// built by tpov_00c2:658f; docs/re/cotab-spells.md section 8 and section 14). Each was read in the cotab13 project (the arguments
// from the push sequences) and confirmed under emulation (cotab_spell_oracle.py, kind "highroutine";
// CotabHighSpellTests). Dimension Door and Cloud Kill are in FightSpells.CotabMap.cs.
public sealed partial class FightSpells
{
    /// <summary>[Test seam] Run Curse's routines the program's way where Core fixes an original bug (Neutralize
    /// Poison's lock, Entangle's duration; docs/re/original-bugs.md).</summary>
    internal bool CotabAsProgram { get; set; }

    /// <summary>
    /// [Input hook] Fire Shield's letter menu <c>tpov_0104:03d8</c> for a player-run caster (+0x198 = 0): question 0 the
    /// kind (H hot, C cold, other: question 1), question 1 whether to give up (Y ends the cast with no shield). Unset: H.
    /// </summary>
    public Func<EclCharacter, int, char>? CotabMenu { get; set; }

    /// <summary>VM $4BE6 (word [DS:4FB2] + 0x1CC; PoR's $49E6): 0 outdoors, the only place Entangle takes (tpov_00c2:46bb).</summary>
    public const ushort CotabOutdoorCell = 0x4BE6;

    /// <summary>The routines of ids 65 and up Core runs (<see cref="CotabHighRoutine"/>).</summary>
    private static bool CotabHigh(ushort r) => r is 0x414A or 0x4185 or 0x41DA or 0x42D0 or 0x435A or 0x43F0 or 0x4431
        or 0x4479 or 0x44DA or 0x451A or 0x45FD or 0x46BB or 0x4777 or 0x47A4 or 0x47DC or 0x486D or 0x4C42 or 0x4DF6
        or 0x4F0B or 0x4F4E or 0x55F2 or 0x569E or 0x56CC or 0x56FA or 0x57F1 or 0x4AE2 or 0x5550 or 0x5727 or 0x4931 or 0x4F95;

    /// <summary>Curse's routine <paramref name="r"/> of ids 65 and up; false when it is not one of them.</summary>
    private bool CotabHighRoutine(ushort r, int spell, EclCharacter caster)
    {
        switch (r)
        {
            case 0x414A: // 65 (item power): 2d4 + 2 (count to DS:6FB2), element 8
                CotabDamage(spell, caster, 2, 4, 2, 8);
                return true;
            case 0x4185: // 66 Cause Serious Wounds: 2d8 + 1, element 8
                CotabDamage(spell, caster, 2, 8, 1, 8);
                return true;
            case 0x4431: // 72 Cause Critical Wounds: 3d8 + 3, element 8
                CotabDamage(spell, caster, 3, 8, 3, 8);
                return true;
            case 0x44DA: // 74 Flame Strike: 6d8, element 9
                CotabDamage(spell, caster, 6, 8, 0, 9);
                return true;
            case 0x4F0B: // 87 Ice Storm: 3d10, element 10
                CotabDamage(spell, caster, 3, 10, 0, 10);
                return true;
            case 0x47A4 or 0x4F4E or 0x569E or 0x56CC or 0x56FA: // 80, 88, 95, 96, 97: the plain resolution
                Resolve(spell, 0, false, 0, 0, caster);
                return true;
            case 0x43F0: // 71 Cure Critical Wounds
                if (Targets.Count != 0)
                    CotabHealFirst(spell, Dice(3, 8) + 3);
                return true;
            case 0x57F1: // 99 (item power): no count test
                CotabHealFirst(spell, Dice(2, 4) + 2);
                return true;
            case 0x41DA:
                CotabNeutralizePoison(spell);
                return true;
            case 0x42D0:
                CotabPoison(spell, caster);
                return true;
            case 0x435A:
                CotabSticksToSnakes(spell, caster);
                return true;
            case 0x4479:
                CotabDispelEvil(spell, caster);
                return true;
            case 0x451A:
                CotabRaiseDead(spell);
                return true;
            case 0x45FD:
                CotabSlayLiving(spell);
                return true;
            case 0x46BB:
                CotabEntangle(spell);
                return true;
            case 0x4777: // 79 Faerie Fire
                CotabHoldTargets(spell, 0);
                return true;
            case 0x47DC: // 81 Charm Monsters
                CotabCharmMonsters(spell);
                return true;
            case 0x486D:
                CotabConfusion(spell);
                return true;
            case 0x4C42:
                CotabFireShield(spell);
                return true;
            case 0x4DF6:
                CotabFumble(spell, caster);
                return true;
            case 0x55F2:
                CotabFeeblemind(spell, caster);
                return true;
            case 0x4AE2:
                CotabFear(spell);
                return true;
            case 0x5550:
                CotabConeOfCold(spell, caster);
                return true;
            case 0x5727:
                Cotab98(spell);
                return true;
            case 0x4931:
                CotabDimensionDoor(spell, caster);
                return true;
            case 0x4F95:
                CotabCloudKill(spell, caster);
                return true;
        }
        return false;
    }

    /// <summary>n d sides (<c>tpov_00e3:13cc</c>: the count to DS:6FB2) + bonus as a byte, then the resolution with that
    /// damage and element (strength 0, removal off).</summary>
    private void CotabDamage(int spell, EclCharacter caster, int n, int sides, int bonus, byte element)
    {
        F.DamageDice = (byte)n;
        byte d = (byte)(Dice((byte)n, (byte)sides) + bonus);
        Resolve(spell, 0, false, d, element, caster);
    }

    /// <summary>The heal <c>tpov_00e3:23d5</c>(flag 0, amount, first target) and, when it took, its message (71:
    /// <c>tpov_00ed:24f7</c>, 99: <c>:218a</c>). The dice are drawn even with no target.</summary>
    private void CotabHealFirst(int spell, int amount)
    {
        if (First is not { } t || !Effects.CotabRestoreHitPoints(t, (byte)amount, false))
            return;
        if (spell == 99)
            CotabHealedMessage(t, spell);
        else
            Event?.Invoke(t, spell, EffectEvent.Healed);
    }

    /// <summary>The potions' own healed line (ids 62 and 99) as an effect message: Curse <c>tpov_00ed:218a</c> with GAME.OVR
    /// 0x3206D / 0x3379C, CoK <c>tpov_00e6:009d</c> with 0x31B64 / 0x32641 (one wording, one key), SotSB its own line.</summary>
    private void CotabHealedMessage(EclCharacter c, int spell) =>
        Effects.EffectMessage(c, Sotsb ? SpellText(spell)! : EffectTexts.HealedBy62);

    /// <summary>
    /// tpov_00c2:41da Neutralize Poison, on DS:744F (no count test): status 1 → the first target slot is cleared and
    /// nothing else. Else without poison 0x37 the "not poisoned" message. Poisoned: HP 0 → 1; DS:6FB6 = 1, the first
    /// record of 0x37, 0x16 and 0x0F removed (<c>tpov_00e3:010a</c>), DS:6FB6 = 0; the cured message; in play 1, status 0.
    /// <b>Original bug, fixed</b> (the temple's and PoR's s51 fix): handler 0x16 can kill on a second 0x37 record and
    /// clears the lock itself, so every record of each goes, the lock set again before each
    /// (<see cref="TempleRules.CurePoison"/>).
    /// </summary>
    private void CotabNeutralizePoison(int spell)
    {
        if (First is not { } t)
            return;
        if (t[CreatureField.Status] == 1)
        {
            Targets[0] = null;
            return;
        }
        if (EffectHandlers.FindEffect(t, 0x37) is null)
        {
            Event?.Invoke(t, spell, EffectEvent.Unaffected);
            return;
        }
        if (t.Hp == 0)
            t.Hp = 1;
        if (CotabAsProgram)
        {
            Effects.Cells.Lock = 1;
            Effects.RemoveEffect(t, 0x37);
            Effects.RemoveEffect(t, 0x16);
            Effects.RemoveEffect(t, 0x0F);
            Effects.Cells.Lock = 0;
        }
        else
            TempleRules.CurePoison(t, Effects);
        Event?.Invoke(t, spell, EffectEvent.SpellEffectRemoved);
        t[CreatureField.InPlay] = 1;
        t[CreatureField.Status] = 0;
    }

    /// <summary>
    /// tpov_00c2:42d0 Poison: the resolution with element 8 and no damage; then DS:6FAD = 0x40 and the immunities (trigger
    /// class 9) of the current character's last target (its combat record +0x0A); when DS:6FAD is still 0x40, handler
    /// 0x40 (the poisonous touch, PoR's 64) on the current character, with a record the program leaves unset (the
    /// handler does not read it).
    /// </summary>
    private void CotabPoison(int spell, EclCharacter caster)
    {
        Resolve(spell, 0, false, 0, 8, caster);
        var cur = Current ?? caster;
        var other = F.Record(cur).Other;
        Effects.Cells.PendingEffect = 0x40;
        if (other is not null)
            Effects.Trigger(9, other, F);
        // else: original bug, fixed (docs/re/original-bugs.md "Curse: Poison with no last target"): the program runs
        // the class on a nil record
        if (Effects.Cells.PendingEffect == 0x40)
            Effects.CallHandler(0x40, cur, null, false);
    }

    /// <summary>
    /// tpov_00c2:435a Sticks to Snakes, on DS:744F: a level byte +0xE5 (signed) below 6 → the resolution with strength =
    /// the casting level and element 8 (no damage), then, when the target carries effect 3, its handler with that record;
    /// else the "unaffected" message.
    /// </summary>
    private void CotabSticksToSnakes(int spell, EclCharacter caster)
    {
        if (First is not { } t)
            return;
        if ((sbyte)t[CreatureField.LevelHighest] < 6)
        {
            Resolve(spell, CasterLevel(spell), false, 0, 8, caster);
            if (EffectHandlers.FindEffect(t, 3) is { } node)
                Effects.CallHandler(3, t, node, false);
        }
        else
            Event?.Invoke(t, spell, EffectEvent.Unaffected);
    }

    /// <summary>tpov_00c2:4479 Dispel Evil: effect 4 on the current character (<c>tpov_00e3:22e1</c>: the spell's
    /// duration, param 0, no removal call, no save, no text), then the plain resolution.</summary>
    private void CotabDispelEvil(int spell, EclCharacter caster)
    {
        var cur = Current ?? caster;
        Effects.AddEffectWithMessage(cur, 4, Duration(0x49), 0, false, 0, false);
        Resolve(spell, 0, false, 0, 0, caster);
    }

    /// <summary>
    /// tpov_00c2:451a Raise Dead, on DS:744F: dead (status 6) or 1, a permanent Constitution +0x18 above 0 and not an elf
    /// (race 2): DS:6FB6 = 1, 0x20 and 0x37 removed, DS:6FB6 = 0; status 0, in play 1; the <b>permanent</b> Constitution
    /// − 1 and Constitution recalculated (<c>tpov_00e3:18d9(4)</c>: current Constitution, max HP by Curse's rule and HP
    /// follow); HP 1; the raised message. Unlike the temple (cotab-shops.md section 4) the spell lowers the permanent score and
    /// rebuilds max HP by the recalculation, so neither of the temple's Raise Dead bugs is here.
    /// </summary>
    private void CotabRaiseDead(int spell)
    {
        if (First is not { } t)
            return;
        if (t[CreatureField.Status] is not (6 or 1) || t[CreatureField.AbilitiesPermanent + 4] == 0 || t[CreatureField.Race] == 2)
            return;
        bool poisoned = Gtsf && EffectHandlers.FindEffect(t, 0x37) is not null;
        if (Gtsf)
            GtsfTakeOff(t, 0x20, 0x37, 0x16, 0x0F); // tpov_00d3:4988
        else
        {
            Effects.Cells.Lock = 1;
            Effects.RemoveEffect(t, 0x20);
            Effects.RemoveEffect(t, 0x37);
            Effects.Cells.Lock = 0;
        }
        t[CreatureField.Status] = 0;
        t[CreatureField.InPlay] = 1;
        if (!poisoned) // Gateway: who died of poison keeps the point of Constitution
        {
            t[CreatureField.AbilitiesPermanent + 4]--;
            Effects.CotabRecalculate(4, t);
        }
        t.Hp = 1;
        Event?.Invoke(t, spell, EffectEvent.Revived);
    }

    /// <summary>
    /// tpov_00c2:45fd Slay Living, on DS:744F: DS:6FAF = 0x40, DS:6FAE = 0x43, the target's immunities (class 9);
    /// DS:6FAE cleared → the "unaffected" message. Else a saving throw (type 4): failed → it dies (<c>tpov_00e3:0014</c>,
    /// status 6); saved → DS:6FAF = 8 and 2d8 + 1 (count to DS:6FB2) damage (<c>tpov_00e3:1fba</c>, no save).
    /// </summary>
    private void CotabSlayLiving(int spell)
    {
        if (First is not { } t)
            return;
        F.DamageFlags = 0x40;
        F.PendingDamage = 0x43;
        Effects.Trigger(9, t, F);
        if (F.PendingDamage == 0)
        {
            Event?.Invoke(t, spell, EffectEvent.Unaffected);
            return;
        }
        if (!Effects.SavingThrow(t, 4, 0))
            Effects.InflictStatus(t, 6, EffectEvent.FallsDead);
        else
        {
            F.DamageFlags = 8;
            F.DamageDice = 2;
            byte d = (byte)(Dice(2, 8) + 1);
            Effects.NonWeaponDamage(t, d, 0, false);
        }
    }

    /// <summary>
    /// tpov_00c2:46bb Entangle: outdoors only (VM $4BE6 = 0); each target saves (type 4) and gets effect 0x88
    /// (<c>tpov_00e3:22e1</c>, param 0, no removal call, a save negates). The program asks the duration of "spell" 0x88,
    /// the effect id, past the end of the table (DS:37DC + 16 × 0x88 = DS:405C: casting class 6, duration 6 + 3 per
    /// level): 24 minutes for a caster with no casting class (the level 6 rule), else 6 + 3 × a level the casting-level
    /// routine leaves unset (stack residue, rule (b); 771 minutes under emulation). <b>Original bug, fixed:</b> the duration
    /// is Entangle's own (spell 78: 10 minutes).
    /// </summary>
    private void CotabEntangle(int spell)
    {
        if (_fight is { } f && f.Memory.Read(CotabOutdoorCell) != 0)
            return;
        if (_fight is null)
            Diag("(b) a host without that part (play wires it): Entangle's outdoor test needs the area cell $4BE6; taken as indoors");
        int n = Targets.Count;
        for (int i = 0; i < n; i++)
        {
            if (Targets[i] is not { } t)
                continue;
            bool saved = Effects.SavingThrow(t, 4, 0);
            ushort minutes = CotabAsProgram
                ? (ushort)(6 + 3 * CotabCasterLevel(Current, 6, UsingItem))
                : Duration(spell);
            Effects.AddEffectWithMessage(t, 0x88, minutes, 0, false, 1, saved, EffectEvent.EffectGained,
                SpellText(spell));
        }
    }

    /// <summary>tpov_00c2:47dc Charm Monsters: <see cref="CotabHoldTargets"/> (<c>:1b24</c>), then each target carrying a charm (0x0B) runs
    /// its handler with that record.</summary>
    private void CotabCharmMonsters(int spell)
    {
        CotabHoldTargets(spell, 0);
        for (int i = 0; i < Targets.Count; i++)
            if (Targets[i] is { } t && EffectHandlers.FindEffect(t, 0x0B) is { } node)
                Effects.CallHandler(0x0B, t, node, false);
    }

    /// <summary>tpov_00c2:486d Confusion: 2d8 (<c>tpov_00e3:1381</c>) caps the target count DS:744E; each target saves
    /// (type 4) and gets 0x23 for the spell's duration (param 0, no removal call, a save negates).</summary>
    private void CotabConfusion(int spell)
    {
        int cap = Dice(2, 8);
        if (cap < Targets.Count)
            Targets.RemoveRange(cap, Targets.Count - cap);
        for (int i = 0; i < Targets.Count; i++)
        {
            if (Targets[i] is not { } t)
                continue;
            bool saved = Effects.SavingThrow(t, 4, 0);
            Effects.AddEffectWithMessage(t, 0x23, Duration(0x52), 0, false, 1, saved, EffectEvent.EffectGained,
                SpellText(spell));
        }
    }

    /// <summary>
    /// tpov_00c2:4c42 Fire Shield, on the current character, until done: a player-run caster (+0x198 = 0) picks from the
    /// letter menu <c>tpov_0104:03d8</c> (<see cref="CotabMenu"/>), others by 1d10 (≤ 5 cold, else hot). Hot: effect 0x32;
    /// cold: 0x36; either then 0x8F (SotSB's :4bc9 and CoK's tpov_00ba:464d: 0x70); each for the spell's duration (param 0, no removal call, no save). Another letter:
    /// the second menu, whose Y ends the cast with no shield.
    /// </summary>
    private void CotabFireShield(int spell)
    {
        if (Current is not { } c)
            return;
        while (true)
        {
            char k = c[CreatureField.AutoCombat] == 0 ? CotabMenu?.Invoke(c, 0) ?? 'H'
                : Dkk ? Dice(1, 2) == 1 ? 'H' : 'C' // tpov_00a3:468f: 1d2, 1 hot
                : Dice(1, 10) <= 5 ? 'C' : 'H';
            if (k is 'H' or 'C')
            {
                Effects.AddEffectWithMessage(c, k == 'H' ? (byte)0x32 : (byte)0x36, Duration(0x55), 0, false, 0, false,
                    EffectEvent.EffectGained, SpellText(spell));
                Effects.AddEffectWithMessage(c, Sotsb || Cok ? (byte)0x70 : (byte)0x8F, Duration(0x55), 0, false, 0, false); // SotSB tpov_0113:4bc9, CoK tpov_00ba:464d: 0x70
                return;
            }
            if ((CotabMenu?.Invoke(c, 1) ?? 'Y') == 'Y')
                return;
        }
    }

    /// <summary>
    /// tpov_00c2:4df6 Fumble, on DS:744F: DS:6FAF = 0x40; a failed saving throw (type 4) gives 0x1B, a saved one 0x2A
    /// (Slow), each for the spell's duration (param 0, no removal call, no save), and when it is there its handler runs
    /// with a nil record; then the resolution with removal on.
    /// </summary>
    private void CotabFumble(int spell, EclCharacter caster)
    {
        if (First is not { } t)
        {
            // No target: the program saves, adds and searches on the nil DS:744F (CoK DS:6FEB) all the same (low
            // memory, rule (b): skipped), then still runs the resolution (CoK tpov_00ba:4801 under emulation, s222 S1)
            Resolve(spell, 0, true, 0, 0, caster);
            return;
        }
        F.DamageFlags = 0x40;
        byte id = Effects.SavingThrow(t, 4, 0) ? (byte)0x2A : (byte)0x1B;
        Effects.AddEffectWithMessage(t, id, Duration(0x56), 0, false, 0, false, EffectEvent.EffectGained,
            id == 0x2A && !Sotsb && !Pod ? EffectTexts.Slowed : SpellText(spell));
        if (EffectHandlers.FindEffect(t, id) is not null)
            Effects.CallHandler(id, t, null, false);
        Resolve(spell, 0, true, 0, 0, caster);
    }

    /// <summary>
    /// tpov_00c2:55f2 Feeblemind, on DS:744F: its save against spells +0xE3 is changed for the resolution by its class
    /// byte +0x75 (0 → −1, 5 → +4, else +2) and put back after; the plain resolution; when the target carries
    /// 0x44 its handler runs with a nil record. Death Knights (<c>tpov_00a3:4a04</c>) gives its own 0x3D in play
    /// (<see cref="EffectHandlers.DkkFeeblemindAsProgram"/>).
    /// </summary>
    private void CotabFeeblemind(int spell, EclCharacter caster)
    {
        if (First is not { } t)
            return;
        var save = CreatureField.Saves + 4;
        byte kept = t[save];
        t[save] = t[CreatureField.Class] switch
        {
            0 => (byte)(kept - 1),
            5 => (byte)(kept + 4),
            _ => (byte)(kept + 2),
        };
        Resolve(spell, 0, false, 0, 0, caster);
        byte effect = Dkk && !Effects.DkkFeeblemindAsProgram ? EffectHandlers.DkkFeeblemindEffect : (byte)0x44;
        if (EffectHandlers.FindEffect(t, effect) is not null)
            Effects.CallHandler(effect, t, null, false);
        t[save] = kept;
    }
}
