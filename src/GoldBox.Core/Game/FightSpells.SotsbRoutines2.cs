using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// SotSB's spell routines read in round 4 (s156, lane V3; docs/re/sotsb-spells.md section 14), each ported from the program
// and confirmed by sotsb_cast_oracle.py's routine cases (SotsbSpellProgramTests).
public sealed partial class FightSpells
{
    /// <summary>The routines of this file (tpov_0113 offsets), run by <see cref="SotsbOwnRoutine"/>.</summary>
    private static readonly HashSet<ushort> SotsbOwn2 = [0x209E, 0x20D1, 0x21AF, 0x22F6, 0x23DC, 0x24C8, 0x47FB,
        0x2773, 0x2857, 0x3F02, 0x43E1, 0x447E, 0x45B5, 0x4722, 0x48F9, 0x4A63, 0x4D7C,
        0x5499, 0x5549, 0x56FF, 0x58E5, 0x5A11, 0x5A7C, 0x5CD8, 0x6038, 0x60ED];

    /// <summary><c>tpov_0145:1211</c>(sides, count): DS:87D9 (the damage dice) := count, then the dice.</summary>
    private byte SotsbDamageDice(int count, int sides)
    {
        F.DamageDice = (byte)count;
        return Dice(count, sides);
    }

    /// <summary>The routines of <see cref="SotsbOwn2"/>; false for any other.</summary>
    private bool SotsbOwnRoutine2(ushort r, int spell, EclCharacter caster)
    {
        if (!SotsbOwn2.Contains(r))
            return false;
        var t = Targets.Count > 0 ? Targets[0] : null; // DS:8C67, read whatever the count
        switch (r)
        {
            case 0x209E: // 9: the resolution with element 9 and "damage" the casting level of id 9
                Resolve(spell, 0, false, CasterLevel(9), 9, caster);
                break;
            case 0x20D1: // 10
                SotsbCharm(t, spell, caster, 0x15E);
                break;
            case 0x56FF: // 96: 10's routine with bit 1 of +0x15D
                SotsbCharm(t, spell, caster, 0x15D);
                break;
            case 0x5499: // 92
                SotsbConeOfCold(spell, caster);
                break;
            case 0x5549: // 93
                if (t is not null)
                    SotsbFeeblemind(t, spell, caster);
                break;
            case 0x58E5: // 110
                SotsbPowerWordKill(spell);
                break;
            case 0x5A11 or 0x5CD8: // 111 (status 6), 114 (status 7)
                if (t is not null)
                    SotsbSaveOrStatus(t, r == 0x5A11 ? (byte)6 : (byte)7);
                break;
            case 0x5A7C: // 112: the resolution (nothing extra)
                Resolve(spell, 0, false, 0, 0, caster);
                break;
            case 0x6038: // 116
                SotsbOwnSideNotEngaged(spell, caster);
                break;
            case 0x60ED: // 117
                if (t is not null)
                    SotsbByHitPoints(t);
                break;
            case 0x21AF: // 12
                if (t is not null)
                    SotsbEnlarge(t, spell);
                break;
            case 0x22F6: // 13: a failed save (type 4) ends the target's first 0x0C (Strength recalculated, the line)
                if (t is not null && Targets.Count != 0 && !Effects.SavingThrow(t, 4, 0) &&
                    EffectHandlers.FindEffect(t, 0x0C) is not null)
                {
                    Effects.RemoveEffect(t, 0x0C);
                    SotsbAbility(0, t);
                    SotsbSay(t, spell, SotsbEffectTexts.Reduced13); // tpov_0151:173f(1, 10, CS:22E5)
                }
                break;
            case 0x23DC: // 15: n = (casting level + 1) ÷ 2; n + n d4, element 8
            {
                byte n = (byte)((byte)(CasterLevel(spell) + 1) / 2);
                byte d = (byte)(n + SotsbDamageDice(n, 4));
                Resolve(spell, 0, false, d, 8, caster);
                break;
            }
            case 0x24C8: // 21
                SotsbSleep(spell, caster);
                break;
            case 0x47FB: // 78: an empty routine (Curse's 78 is Entangle)
                break;
            case 0x2773: // 27
                SotsbPartyByHitPoints(spell, caster);
                break;
            case 0x2857: // 28: the resolution (removal on), then handler 0x17 on DS:8C67 with a nil record
                Resolve(spell, 0, true, 0, 0, caster);
                if (t is not null)
                    Effects.CallHandler(0x17, t, null, false);
                break;
            case 0x3F02: // 56
                if (t is not null)
                    SotsbHarm(t, spell);
                break;
            case 0x45B5: // 73: DS:87DD = 0, DS:87D5 = 0x40; the current creature gets effect 4 for the duration of
                         // 0x49 (tpov_0145:20c8, no text); then the resolution (nothing extra)
            {
                Effects.Cells.MultiTarget = 0;
                F.DamageFlags = 0x40;
                ushort minutes = Duration(0x49);
                Effects.SotsbAddEffectWithMessage(Current ?? caster, 4, minutes, 0, false, false, false, null);
                Resolve(spell, 0, false, 0, 0, caster);
                break;
            }
            case 0x4722: // 76
                if (t is not null)
                    SotsbSlay(t, spell);
                break;
            case 0x48F9: // 82: at most 2d8 targets; each saves (type 4) and gets effect 0x23 for the duration of 0x52, a
                         // save negating it (tpov_0145:20c8)
            {
                byte most = Dice(2, 8);
                if (most < Targets.Count)
                    Targets.RemoveRange(most, Targets.Count - most);
                foreach (var tg in Targets.ToList())
                {
                    if (tg is null)
                        continue;
                    bool saved = Effects.SavingThrow(tg, 4, 0);
                    ushort minutes = Duration(0x52);
                    Effects.SotsbAddEffectWithMessage(tg, 0x23, minutes, 0, false, saved, true, null);
                }
                break;
            }
            case 0x4A63: // 84
                SotsbFear(spell, caster);
                break;
            case 0x4D7C: // 86
                if (t is not null)
                    SotsbBefuddle(t, spell, caster);
                break;
            case 0x43E1: // 68
                SotsbGazeBack(spell, caster);
                break;
            case 0x447E: // 70
                if (t is not null)
                {
                    if ((sbyte)t[0xEE] < 6)
                    {
                        SotsbSay(Current ?? caster, spell, SotsbEffectTexts.SticksToSnakes70); // tpov_0151:173f(1, 10, CS:4452)
                        Resolve(spell, CasterLevel(spell), false, 0, 8, caster);
                        if (EffectHandlers.FindEffect(t, 3) is { } rec3)
                            Effects.CallHandler(3, t, rec3, false);
                    }
                    else
                        SotsbSay(t, spell, SotsbEffectTexts.SmashesFlat70); // tpov_0113:4510: tpov_0151:173f(1, 10, CS:446C) for DS:8C67
                }
                break;
        }
        return true;
    }

    /// <summary>[Test seam] Spell 56 as the program does it: the damage HP − 1d4 a byte (a target with fewer hit points
    /// than the roll takes the wrapped number and dies; <see cref="SotsbHarm"/>).</summary>
    internal bool SotsbHarmAsProgram { get; set; }

    /// <summary>
    /// <c>tpov_0113:2773</c> (27): the budget DS:64D8 = the current creature's hit points +0x1B5; the target list is
    /// rebuilt from the party list DS:7D3C (link +0x19D): each member with bit 4 of +0x15D, in play, without effect 0x33
    /// and whose hit points fit what is left (≤) spends them and is listed. Then the resolution (nothing extra).
    /// </summary>
    private void SotsbPartyByHitPoints(int spell, EclCharacter caster)
    {
        byte budget = (Current ?? caster)[0x1B5];
        Targets.Clear();
        foreach (var m in (IReadOnlyList<EclCharacter>?)_fight?.List ?? SotsbMemory?.Party.Members ?? [])
        {
            if ((m[0x15D] & 0x10) == 0 || m[0x1A7] == 0)
                continue;
            if (EffectHandlers.FindEffect(m, 0x33) is null && m[0x1B5] <= budget)
            {
                budget -= m[0x1B5];
                Targets.Add(m);
            }
        }
        Resolve(spell, 0, false, 0, 0, caster);
    }

    /// <summary>
    /// <c>tpov_0113:3f02</c> (56) on DS:8C67: DS:87D5 = 8; effect 0x22 (no minutes, param 0) through
    /// <c>tpov_0145:20c8</c> (no text); the line (DS:1B4D + DS:2733); then non-weapon damage <c>tpov_0145:1d84</c>(not
    /// saved, no reduction) of its hit points − 1d4 (<c>tpov_0145:11c6(4, 1)</c>), leaving it 1d4. <b>Original bug,
    /// fixed:</b> the difference is a byte, so a target with fewer hit points than the roll takes the wrapped number and
    /// dies; the engine takes nothing then (docs/re/original-bugs.md "SotSB: spell 56 kills a creature with few hit
    /// points").
    /// </summary>
    private void SotsbHarm(EclCharacter t, int spell)
    {
        F.DamageFlags = 8;
        Effects.SotsbAddEffectWithMessage(t, 0x22, 0, 0, false, false, false, null);
        SotsbSay(t, spell, SotsbEffectTexts.Diseased56); // tpov_0151:173f(1, 10, DS:1B4D + DS:2733)
        byte roll = Dice(1, 4);
        byte hp = t[0x1B5];
        byte d = SotsbHarmAsProgram || hp >= roll ? (byte)(hp - roll) : (byte)0;
        Effects.NonWeaponDamage(t, d, 0, false);
    }

    /// <summary>
    /// <c>tpov_0113:4722</c> (76) on DS:8C67: DS:87D5 = 0x40, DS:87D4 = 0xFF, the target's class 9
    /// (<c>tpov_0145:0466</c>); bit 3 of +0x15E → DS:87D4 = 0. DS:87D4 = 0: the line "unaffected". Else a save (type 4):
    /// failed → status 6 with its line (<c>tpov_0145:0000</c>); made → DS:87D5 = 8 and non-weapon damage 2d8 + 1
    /// (<c>tpov_0145:1211(8, 2)</c>, not saved, no reduction).
    /// </summary>
    private void SotsbSlay(EclCharacter t, int spell)
    {
        F.DamageFlags = 0x40;
        F.PendingDamage = 0xFF;
        Effects.Trigger(9, t, F);
        if ((t[0x15E] & 8) != 0)
            F.PendingDamage = 0;
        if (F.PendingDamage == 0)
        {
            Event?.Invoke(t, spell, EffectEvent.Unaffected);
            return;
        }
        if (!Effects.SavingThrow(t, 4, 0))
        {
            Effects.SotsbCalls.Status(t, 6, string.Empty); // tpov_0145:0000(DS:1B4D + CS:471C, 6, t)
            return;
        }
        F.DamageFlags = 8;
        byte d = (byte)(SotsbDamageDice(2, 8) + 1);
        Effects.NonWeaponDamage(t, d, 0, false);
    }

    /// <summary>
    /// <c>tpov_0113:4a63</c> (84): the cone <c>tpov_0113:1910</c>(6, 3) from the current creature's square towards the
    /// aim; each target saves (type 4): failed → effect 0x6F for the duration of 0x54, removal on (tpov_0145:20c8, a
    /// save negating it), then its combat record +0x10 := 1, +0x1A9 := 1, +0xFF below 0x80 → 0xB3, the combat
    /// record's other creature (+0x0A) nil; made → the line "unaffected". Without a fight the cone lists nobody.
    /// </summary>
    private void SotsbFear(int spell, EclCharacter caster)
    {
        var cur = Current ?? caster;
        if (_fight is not { } f)
        {
            Diag("(b) a host without that part (play wires it): spell 84's cone needs the fight; skipped");
            return;
        }
        foreach (var tg in SotsbCone(f, cur, 6, 3))
        {
            bool saved = Effects.SavingThrow(tg, 4, 0);
            if (saved)
            {
                Event?.Invoke(tg, spell, EffectEvent.Unaffected);
                continue;
            }
            ushort minutes = Duration(0x54);
            Effects.SotsbAddEffectWithMessage(tg, 0x6F, minutes, 0, true, false, true, null);
            var rec = f.State.Record(tg);
            rec[0x10] = 1;
            tg[0x1A9] = 1;
            if (tg[0xFF] < 0x80)
                tg[0xFF] = 0xB3;
            rec.Other = null;
        }
    }

    /// <summary>
    /// <c>tpov_0113:4d7c</c> (86) on DS:8C67: DS:87D5 = 0x40; a save (type 4): failed → effect 0x1B, made → effect 0x2A,
    /// either for the duration of 0x56 (tpov_0145:20c8), then the target's first record of that id runs its handler
    /// with a nil record; then the resolution (removal on, nothing else).
    /// </summary>
    private void SotsbBefuddle(EclCharacter t, int spell, EclCharacter caster)
    {
        F.DamageFlags = 0x40;
        byte id = Effects.SavingThrow(t, 4, 0) ? (byte)0x2A : (byte)0x1B;
        ushort minutes = Duration(0x56);
        Effects.SotsbAddEffectWithMessage(t, id, minutes, 0, false, false, false, null);
        if (EffectHandlers.FindEffect(t, id) is not null)
            Effects.CallHandler(id, t, null, false);
        Resolve(spell, 0, true, 0, 0, caster);
    }

    /// <summary>
    /// <c>tpov_0113:5499</c> (92): n = (casting level + 1) ÷ 2, at least 1; the cone <c>tpov_0113:1910</c>(n, 2) from
    /// the current creature's square; level + level d4 (<c>tpov_0145:1211</c>), element 10, the resolution (Curse's
    /// Cone of Cold <c>tpov_00c2:5550</c>). Without a fight the cone lists nobody.
    /// </summary>
    private void SotsbConeOfCold(int spell, EclCharacter caster)
    {
        byte lvl = CasterLevel(spell);
        byte n = (byte)((lvl + 1) / 2);
        if (n == 0)
            n = 1;
        if (_fight is { } f)
            SotsbCone(f, Current ?? caster, n, 2);
        else
            Targets.Clear();
        byte d = (byte)(lvl + SotsbDamageDice(lvl, 4));
        Resolve(spell, 0, false, d, 10, caster);
    }

    /// <summary>
    /// <c>tpov_0113:5549</c> (93) on DS:8C67: its +0xEC is kept; by +0x6C: 0, 8 or 12 → +0xEC − 1; 4 → + 1 at level
    /// +0xEE 8, + 2 above 8; 3 → + 4 above level 8; 5, 13, 15, 16 → + 4 for race +0x6B 6, else + 2; 9, 10, 11 → + 2; any
    /// other: no resolution. Then (the listed cases) the resolution (nothing extra); the target's first 0x44 record runs
    /// handler 0x44 with a nil record, or without one the line; +0xEC is put back. For 0, 8 and 12 the program's
    /// flag is an unset local (rule (b) stack residue; under the oracle not 0): the resolution runs.
    /// </summary>
    private void SotsbFeeblemind(EclCharacter t, int spell, EclCharacter caster)
    {
        byte keep = t[0xEC];
        sbyte lv = (sbyte)t[0xEE];
        bool resolve = true;
        switch (t[0x6C])
        {
            case 0 or 8 or 12:
                t[0xEC]--;
                break;
            case 4:
                if (lv == 8)
                    t[0xEC]++;
                if (lv > 8)
                    t[0xEC] += 2;
                break;
            case 3:
                if (lv > 8)
                    t[0xEC] += 4;
                break;
            case 5 or 13 or 15 or 16:
                t[0xEC] += (byte)(t[0x6B] == 6 ? 4 : 2);
                break;
            case 9 or 10 or 11:
                t[0xEC] += 2;
                break;
            default:
                resolve = false;
                break;
        }
        if (resolve)
            Resolve(spell, 0, false, 0, 0, caster);
        if (EffectHandlers.FindEffect(t, 0x44) is null)
            Event?.Invoke(t, spell, EffectEvent.Unaffected); // tpov_0151:173f(1, 10, DS:1B4D + CS:553E)
        else
            Effects.CallHandler(0x44, t, null, false);
        t[0xEC] = keep;
    }

    /// <summary>
    /// <c>tpov_0113:58e5</c> (110): DS:87DD = 1, DS:87D5 = 0x40; the budget 4d20 × 2 (a byte); each target in order
    /// costs by its level +0xEE (signed): 0 → 1, 1 → 2, 2–3 → 8, 4–5 → 16, 6 → 16 (+0x70 below 0x34) or 20, 7–8 → 20,
    /// else 0xA2; without bit 3 of +0x15E and within what is left it is spent and the target dies (status 6 with its
    /// line, <c>tpov_0145:0000</c>), else its slot is nil.
    /// </summary>
    private void SotsbPowerWordKill(int spell)
    {
        Effects.Cells.MultiTarget = 1;
        F.DamageFlags = 0x40;
        byte budget = (byte)(Dice(4, 0x14) << 1);
        for (int i = 0; i < Targets.Count; i++)
        {
            if (Targets[i] is not { } t)
                continue; // (b) degenerate: the program reads through a nil pointer; Core skips the empty slot
            sbyte lv = (sbyte)t[0xEE];
            byte cost = lv switch
            {
                0 => 1,
                1 => 2,
                2 or 3 => 8,
                4 or 5 => 0x10,
                6 => t[0x70] < 0x34 ? (byte)0x10 : (byte)0x14,
                7 or 8 => 0x14,
                _ => 0xA2,
            };
            if ((t[0x15E] & 8) == 0 && cost <= budget)
            {
                budget -= cost;
                Effects.SotsbCalls.Status(t, 6, string.Empty); // tpov_0145:0000(CS:58DA, 6, t)
            }
            else
                Targets[i] = null;
        }
    }

    /// <summary>
    /// <c>tpov_0113:43e1</c> (68): the resolution (element 8, nothing extra); then DS:87D3 = 0x40 and class 9 on the
    /// creature in the current creature's combat record +0x0A (<c>tpov_0145:0466</c>); still 0x40 → handler 0x40 on the
    /// current creature (<c>tpov_0145:0423</c>; its record argument is a stack residue the handler does not read).
    /// With no creature there (or outside a fight) the program runs class 9 through a nil pointer (rule (b) degenerate);
    /// Core skips it.
    /// </summary>
    private void SotsbGazeBack(int spell, EclCharacter caster)
    {
        Resolve(spell, 0, false, 0, 8, caster);
        var cur = Current ?? caster;
        Effects.Cells.PendingEffect = 0x40;
        if (_fight?.State.Record(cur).Other is { } other)
            Effects.Trigger(9, other, F);
        if (Effects.Cells.PendingEffect == 0x40)
            Effects.CallHandler(0x40, cur, null, false);
    }

    /// <summary>
    /// <c>tpov_0113:5a11</c> (111) / <c>:5cd8</c> (114) on DS:8C67: DS:87D5 = 0x40, DS:87D4 = 0xFF, the target's class 9;
    /// DS:87D4 still not 0 and a failed save (type 4) → <paramref name="status"/> with its line (<c>tpov_0145:0000</c>).
    /// </summary>
    private void SotsbSaveOrStatus(EclCharacter t, byte status)
    {
        F.DamageFlags = 0x40;
        F.PendingDamage = 0xFF;
        Effects.Trigger(9, t, F);
        if (F.PendingDamage != 0 && !Effects.SavingThrow(t, 4, 0))
            Effects.SotsbCalls.Status(t, status, string.Empty);
    }

    /// <summary>
    /// <c>tpov_0113:6038</c> (116): DS:87DD = 1; a target of another side (+0x1A8) than the current creature's, or in a
    /// fight (DS:67E7 = 5) one with an enemy next to it (<c>tpov_0151:2b70(1, t)</c>), leaves the list (its slot nil);
    /// then the resolution (nothing extra).
    /// </summary>
    private void SotsbOwnSideNotEngaged(int spell, EclCharacter caster)
    {
        Effects.Cells.MultiTarget = 1;
        var cur = Current ?? caster;
        for (int i = 0; i < Targets.Count; i++)
        {
            if (Targets[i] is not { } t)
                continue; // (b) degenerate: the program reads through a nil pointer; Core skips the empty slot
            if (t[0x1A8] != cur[0x1A8])
                Targets[i] = null;
            else if (InCombat && _fight?.Geometry is CombatMap map && map.CountTargets(t, 1) != 0)
                Targets[i] = null;
        }
        Resolve(spell, 0, false, 0, 0, caster);
    }

    /// <summary>
    /// <c>tpov_0113:60ed</c> (117) on DS:8C67: minutes by its hit points +0x1B5: 1–30 → 4d4, 31–60 → 2d4, 61–90 → 1d4,
    /// else 0; then (<c>tpov_0145:20c8</c>) the spell table's effect of 117 (DS:4BF7) for those minutes, param the casting
    /// level of 117, its save byte (DS:4BF5) as the negation flag, not saved.
    /// </summary>
    private void SotsbByHitPoints(EclCharacter t)
    {
        byte hp = t[0x1B5];
        byte minutes = hp switch
        {
            >= 1 and <= 30 => Dice(4, 4),
            >= 31 and <= 60 => Dice(2, 4),
            >= 61 and <= 90 => Dice(1, 4),
            _ => 0,
        };
        var info = Table[0x75];
        Effects.SotsbAddEffectWithMessage(t, info.Effect, minutes, CasterLevel(0x75), false, false, info.Save != 0, null);
    }

    /// <summary>
    /// <c>tpov_0113:20d1</c> (10; 96 <c>:56ff</c> the same with +0x15D) on DS:8C67: nil → nothing. Race +0x6B
    /// (signed) below 7 or bit 1 of <paramref name="flags"/> (+0x15E): the
    /// resolution (element 0, damage 0, removal on, strength = the current creature's side +0x1A8 × 0x80 + the casting
    /// level, a byte), then the target's first 0x0B record runs its handler (<c>tpov_0151:28c8</c>,
    /// <c>tpov_0145:0423</c>). Else the line "unaffected".
    /// </summary>
    private void SotsbCharm(EclCharacter? t, int spell, EclCharacter caster, int flags)
    {
        if (t is null)
            return;
        if ((sbyte)t[0x6B] < 7 || (t[flags] & 2) != 0)
        {
            var cur = Current ?? caster;
            byte strength = (byte)((sbyte)cur[0x1A8] * 0x80 + CasterLevel(spell));
            Resolve(spell, strength, true, 0, 0, caster);
            if (EffectHandlers.FindEffect(t, 0x0B) is { } rec)
                Effects.CallHandler(0x0B, t, rec, false);
        }
        else
            Event?.Invoke(t, spell, EffectEvent.Unaffected);
    }

    /// <summary>
    /// <c>tpov_0113:21af</c> (12) on DS:8C67: the Strength by the casting level (1 → 18/00, 2 → 18/01, 3 → 18/51,
    /// 4 → 18/76, 5 → 18/91, 6 → 18/100, 7 → 19, 8 → 20, 9 → 21, 10 or 11 → 22, else 23; DS:64D8 / 64D9); not raised
    /// (<see cref="SotsbRaises"/>) → the line "unaffected"; raised → effect 0x0C for the duration with the code
    /// (<see cref="EffectHandlers.StrengthCode"/>) through <c>tpov_0145:20c8</c>, then Strength recalculated.
    /// </summary>
    private void SotsbEnlarge(EclCharacter t, int spell)
    {
        byte str = 0x12, exc = 0;
        switch (CasterLevel(spell))
        {
            case 1: exc = 0; break;
            case 2: exc = 1; break;
            case 3: exc = 0x33; break;
            case 4: exc = 0x4C; break;
            case 5: exc = 0x5B; break;
            case 6: exc = 100; break;
            case 7: str = 0x13; break;
            case 8: str = 0x14; break;
            case 9: str = 0x15; break;
            case 10 or 11: str = 0x16; break;
            default: str = 0x17; break;
        }
        if (!SotsbRaises(t, str, exc))
        {
            Event?.Invoke(t, spell, EffectEvent.Unaffected);
            return;
        }
        ushort minutes = Duration(spell);
        Effects.SotsbAddEffectWithMessage(t, 0x0C, minutes, EffectHandlers.StrengthCode(str, exc), false, false, false,
            null);
        SotsbAbility(0, t);
    }

    /// <summary>
    /// <c>tpov_0113:24c8</c> (21): DS:87DD = 1; the budget 4d4 (<c>tpov_0145:11c6(4, 4)</c>, DS:64D8); each target in
    /// order costs by its level +0xEE (signed): 0 or 1 → 1, 2 → 2, 3 → 4, 4 → 6, 5 → 10 (race +0x6B 0) or 20, else 20
    /// (below 0: 20); a target with status 1, effect 0x35 or a cost above what is left leaves the list (its slot nil),
    /// else the cost is spent. Then the resolution (nothing extra).
    /// </summary>
    private void SotsbSleep(int spell, EclCharacter caster)
    {
        Effects.Cells.MultiTarget = 1;
        byte budget = Dice(4, 4);
        for (int i = 0; i < Targets.Count; i++)
        {
            if (Targets[i] is not { } t)
                continue; // (b) degenerate: the program reads through a nil pointer; Core skips the empty slot
            sbyte lv = (sbyte)t[0xEE];
            byte cost = lv switch
            {
                0 or 1 => 1,
                2 => 2,
                3 => 4,
                4 => 6,
                5 => t[0x6B] == 0 ? (byte)10 : (byte)20,
                _ => 20,
            };
            if (t[0x1A6] == 1 || EffectHandlers.FindEffect(t, 0x35) is not null || budget < cost)
                Targets[i] = null;
            else
                budget -= cost;
        }
        Resolve(spell, 0, false, 0, 0, caster);
    }
}
