using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>Text keys of CoK's own handlers of group D4 (the front end words them; the program's are cited).</summary>
public static class CokD4Texts
{
    public const string Stench = "EffectMsg.CokStench", // tpov_0065 CS:2B3E (handler 79)
        Terrified = "EffectMsg.CokTerrified", // tpov_0065 CS:24E7 / CS:3025 (handlers 72, 82)
        Afraid = "EffectMsg.CokAfraid", // tpov_0065 CS:3032 (handler 82)
        EnergyBolt = "EffectMsg.CokEnergyBolt"; // tpov_00ba CS:4AA2 (handler 4)

    /// <summary>Every key of this group.</summary>
    public static readonly IReadOnlyList<string> All = [Stench, Terrified, Afraid, EnergyBolt];
}

// CoK v1.2's effect handlers of group D4 (s221 lane D4; docs/re/cok-effects.md section 2), read from the cok12
// decompilation and disassembly. Handler arguments (var c, node, removed). The calls out: tpov_00db:20f7 the effect add
// with its message (AddEffectWithMessage; pushed creature, id, minutes, param, on-remove, save negates, saved, text),
// :1285 AddEffect, :113a SavingThrow, :1db7 NonWeaponDamage, :1216 Dice, :1261 DamageDiceRoll; tpov_00e6:2447
// FindEffect, :1883 the line (CotabLine), :228c the effect message (CotabEffectMessage), :2964 EndActions,
// :1b5b / :1ba6 the flight; tpov_0111:08d8 the area search (CombatMap.Search). Oracle:
// tools/scripts/cok_effects_d4_oracle.py (CokEffectsD4Tests).
public sealed partial class EffectHandlers
{
    /// <summary>
    /// The program's way for <c>tpov_0065:2b5f</c> (id 79): the stench's effect 0x76 goes on the carrier (once per
    /// affected creature) instead of the creature that failed its save. Null/false: the fix. Oracle tests only.
    /// </summary>
    public bool CokFaithfulStenchOnCarrier { get; init; }

    /// <summary>[Test seam] The calls out of this file's handlers, in order (name, creature, arguments), for the oracle
    /// test: "save", "damage", "add" (tpov_00db:20f7), "add1285", "line", "message", "end", "pick".</summary>
    internal Action<string, EclCharacter?, object[]>? CokD4Trace { get; set; }

    /// <summary>[Test seam] Replaces the pick <c>CALLF [DS:6E3A]</c>(spell, ai 1, var done) of id 4: the target
    /// (DS:6FEB) and the done flag (DS:742E).</summary>
    internal Func<int, (EclCharacter? Target, bool Done)>? CokPick { get; set; }

    /// <summary>[Test seam] The damage (tpov_00db:1db7) is only traced, as the oracle traps it.</summary>
    internal bool CokD4DamageTraced { get; set; }

    private bool D4Save(EclCharacter t, int type, int bonus)
    {
        bool saved = SavingThrow(t, type, bonus);
        CokD4Trace?.Invoke("save", t, [type, bonus, saved]);
        return saved;
    }

    private void D4Damage(EclCharacter t, int damage, bool saved)
    {
        CokD4Trace?.Invoke("damage", t, [(int)damage, 0, saved]);
        if (!CokD4DamageTraced)
            NonWeaponDamage(t, damage, 0, saved);
    }

    private void D4Add(EclCharacter t, byte id, byte param, bool onRemove, byte negates, string text)
    {
        CokD4Trace?.Invoke("add", t, [(int)id, 0, (int)param, onRemove, (int)negates, false, text]);
        AddEffectWithMessage(t, id, 0, param, onRemove, negates, false, null, text);
    }

    private void D4Line(EclCharacter c, string key, bool pause)
    {
        CokD4Trace?.Invoke("line", c, [key, 10, pause]);
        CotabLine(c, key, 10, pause);
    }

    private void D4End(EclCharacter c)
    {
        CokD4Trace?.Invoke("end", c, []);
        FightRules.EndActions(F.Record(c));
    }

    /// <summary>[Test seam] Replaces the far search <c>tpov_0111:08d8</c>(x, y, range 0xFF, cone 0xFF, icon size) of
    /// berserk (id 77): the listed creatures, the creature first. Unset: the combat map's.</summary>
    internal Func<EclCharacter, IReadOnlyList<EclCharacter>>? CokFar { get; set; }

    /// <summary>Group D4's hook in <see cref="CokDispatch"/>: true when <paramref name="routine"/> is one of this
    /// file's (then it ran).</summary>
    private bool CokD4(uint routine, EclCharacter c, byte[]? node, bool removed)
    {
        switch (routine)
        {
            case 0x006524F4: // tpov_0065:24f4 (id 72)
                CokTerrify(c);
                return true;
            case 0x006529D5: // tpov_0065:29d5 (id 77), CoK's berserk (Curse 0x4D's variant)
                CokBerserk(c, removed);
                return true;
            case 0x00652B5F: // tpov_0065:2b5f (id 79)
                CokStench(c);
                return true;
            case 0x0065303C: // tpov_0065:303c (id 82)
                CokFrighten(c);
                return true;
            case 0x00BA4AB8: // tpov_00ba:4ab8 (id 4)
                CokBlindOrBolt(c, node);
                return true;
            case 0x00652037: // tpov_0065:2037 (id 70), the acid pool (EffectHandlers.CokD5.cs)
                CokAcidPool(c);
                return true;
            case 0x00652CAD: // tpov_0065:2cad (id 80), the pool going (Curse's 0x5B not run)
                CokAcidGone(c, node);
                return true;
            case 0x0065272A: // tpov_0065:272a (id 76), the reinforcements gated in (EffectHandlers.CokD6.cs)
                CokGateIn(c);
                return true;
            default:
                return false;
        }
    }

    /// <summary>The panic both fear handlers give a creature that now carries 0x6F: auto-combat +0x18B = 1, an NPC byte
    /// below 0x80 becomes 0xB3, the combat record's other creature (+0x0A) cleared and its byte +0x10 = 1.</summary>
    private void CokPanics(EclCharacter t)
    {
        t[CreatureField.AutoCombat] = 1;
        if (t[Npc] < 0x80)
            t[Npc] = 0xB3;
        var rec = F.Record(t);
        rec.Other = null;
        rec[CombatRecord.Turned] = 1;
    }

    /// <summary>
    /// <c>tpov_0065:24f4</c> (id 72), on any call: the list around the creature (range 1, its icon size); each listed
    /// creature from the second on that is on the other side (+0x18A), carries no 0x5C and fails a save of type 4
    /// (modifier 0) gets 0x6F through the effect add <c>tpov_00db:20f7</c> (permanent, parameter 0, on-remove set,
    /// save negates 1, not saved) with "is terrified" (CS:24E7); carrying 0x6F then, it panics (<see cref="CokPanics"/>).
    /// </summary>
    private void CokTerrify(EclCharacter c)
    {
        if (CokAroundOf(c, 72) is not { } around)
            return;
        foreach (var t in around.Skip(1).ToList())
        {
            if (t[Hostile] == c[Hostile] || FindEffect(t, 0x5C) is not null || D4Save(t, 4, 0))
                continue;
            D4Add(t, 0x6F, 0, true, 1, CokD4Texts.Terrified);
            if (FindEffect(t, 0x6F) is not null)
                CokPanics(t);
        }
    }

    /// <summary>
    /// <c>tpov_0065:303c</c> (id 82), on any call: every creature of the list (DS:609A, in order) on the other side
    /// (+0x18A) carrying none of 0x5C, 0x6F and 0x77: one whose level byte +0xD6 (signed) is 0..3 gets 0x6F through
    /// <c>tpov_00db:20f7</c> (permanent, parameter 0xFF, on-remove set, save negates 1, not saved) with "is terrified"
    /// (CS:3025) and, carrying it then, panics (<see cref="CokPanics"/>); any other that fails a save of type 4
    /// (modifier 0) gets 0x77 the same way with "is afraid" (CS:3032).
    /// </summary>
    private void CokFrighten(EclCharacter c)
    {
        foreach (var t in List().ToList())
        {
            if (t[Hostile] == c[Hostile] || FindEffect(t, 0x5C) is not null || FindEffect(t, 0x6F) is not null
                || FindEffect(t, 0x77) is not null)
                continue;
            sbyte level = (sbyte)t[CreatureField.LevelHighest];
            if (level is >= 0 and <= 3)
            {
                D4Add(t, 0x6F, 0xFF, true, 1, CokD4Texts.Terrified);
                if (FindEffect(t, 0x6F) is not null)
                    CokPanics(t);
            }
            else if (!D4Save(t, 4, 0))
                D4Add(t, 0x77, 0xFF, true, 1, CokD4Texts.Afraid);
        }
    }

    /// <summary>
    /// <c>tpov_0065:2b5f</c> (id 79), on any call: "emits an evil stench" (CS:2B3E, row 10, no pause); the list around
    /// the creature (range 1, its icon size); each listed creature from the second on that is on the other side, fails
    /// a save of type 4 (modifier 0) and carries no 0x76 gets the effect message "is affected" (CS:2B53,
    /// <c>tpov_00e6:228c</c>) and 0x76 (<c>tpov_00db:1285</c>, permanent, parameter 0xFF; 0x76 is handler 118, the
    /// attack roll − 2). The program adds it to the carrier, not to that creature: an original bug, fixed
    /// (docs/re/original-bugs.md; <see cref="CokFaithfulStenchOnCarrier"/> keeps it for the oracle).
    /// </summary>
    private void CokStench(EclCharacter c)
    {
        D4Line(c, CokD4Texts.Stench, false);
        if (CokAroundOf(c, 79) is not { } around)
            return;
        byte stench = 0x76;
        foreach (var t in around.Skip(1).ToList())
        {
            if (t[Hostile] == c[Hostile] || D4Save(t, 4, 0) || FindEffect(t, stench) is not null)
                continue;
            CokD4Trace?.Invoke("message", t, [EffectTexts.Affected]);
            CotabEffectMessage(t, EffectTexts.Affected);
            var to = CokFaithfulStenchOnCarrier ? c : t;
            CokD4Trace?.Invoke("add1285", to, [stench, 0, 0xFF, false]);
            AddEffect(to, stench, 0, 0xFF, false);
        }
    }

    /// <summary>
    /// <c>tpov_0065:29d5</c> (id 77), CoK's berserk. Not removed: auto-combat +0x18B = 1, the NPC byte → 0xB3 (below
    /// 0x80 or 0xB3) or 0xB2; in a fight (DS:4B49 = 5) the record's other creature = the second of the far list around
    /// the creature (range and cone 0xFF, its icon size; entry DS:6A36), the record's cast allowed +1 = 0, hostile =
    /// that creature's XOR 1 (unconditional in the program: a nil one reads 0000:018A, skipped here), "goes berserk"
    /// (CS:29C8, row 10, pause). Removed: an NPC byte 0xB3 → 0 and auto-combat 0, then hostile 0 (Curse's 0x4D leaves
    /// auto-combat).
    /// </summary>
    private void CokBerserk(EclCharacter c, bool removed)
    {
        if (removed)
        {
            if (c[Npc] == 0xB3)
            {
                c[Npc] = 0;
                c[CreatureField.AutoCombat] = 0;
            }
            c[Hostile] = 0;
            return;
        }
        c[CreatureField.AutoCombat] = 1;
        c[Npc] = c[Npc] < 0x80 || c[Npc] == 0xB3 ? (byte)0xB3 : (byte)0xB2;
        if (!InCombat)
            return;
        var rec = F.Record(c);
        rec.Other = null;
        EclCharacter? other;
        if (CokFar is { } far)
        {
            var listed = far(c);
            other = listed.Count > 1 ? listed[1] : null;
        }
        else if (Geometry is CombatMap map && map.OnMap(c))
            other = map.SecondListed(c);
        else
        {
            Diag("(b) a host without that part (play wires it): CoK handler 77 needs the combat map (tpov_0111:08d8); skipped");
            return;
        }
        rec.Other = other;
        rec[CombatRecord.CastAllowed] = 0;
        if (other is not null)
            c[Hostile] = (byte)(other[Hostile] ^ 1);
        else
            Diag("(b) degenerate: CoK handler 77 with no second listed creature reads 0000:018A; hostile kept");
        D4Line(c, EffectTexts.CotabGoesBerzerk, true);
    }

    /// <summary>
    /// <c>tpov_00ba:4ab8</c> (id 4), each turn: at round 0 (DS:714B) the record's byte +3 = 3 (blindings left). 1d100
    /// above 75: nothing. Else with blindings left and a second 1d100 of 25 or less: the list around the creature (range
    /// 1, cone 0xFF, size 1 whatever its icon); the last listed from the second on on the other side is the victim.
    /// Found: "Breathes!" (CS:4A8D, row 10, pause) on the breather; the victim saves (type 3, modifier 0): failed, 20
    /// damage (<c>tpov_00db:1db7</c>, not saved), then 0x21 through <c>tpov_00db:20f7</c> (permanent, parameter 0, no
    /// save test) with "is blinded" (CS:4A97) and the breather's actions end; saved, 10 damage (saved). Blindings − 1.
    /// No victim (or no try): up to two energy bolts. The pick (DS:6E3A, spell 0x3D, ai 1); no target (DS:6FEB) or not
    /// done (DS:742E): stop. Else "Fires An Energy Bolt!" (CS:4AA2, row 10, pause), the flight (cell 0x12, 1 frame,
    /// 30 ms) to the target, 1d8 + 2 (not saved); a first bolt whose target is still in play (+0x189) gets a second
    /// 1d8 + 2 and the loop ends; else the loop picks again. Any bolt: the breather's actions end.
    /// </summary>
    private void CokBlindOrBolt(EclCharacter c, byte[]? node)
    {
        if (node is not { Length: > 3 })
        {
            Diag("(b) degenerate: CoK handler 4 with a nil record reads 0000:0003; nothing done");
            return;
        }
        if (F.RoundCounter == 0)
            node[3] = 3;
        if (Dice(1, 100) > 0x4B)
            return;
        bool breathed = false;
        if (node[3] != 0 && Dice(1, 100) <= 0x19)
        {
            IReadOnlyList<EclCharacter>? around = null;
            if (CokAround is { } f)
                around = f(c);
            else if (Geometry is CombatMap map && map.OnMap(c))
                around = map.Search(c, 1, 0xFF, 1);
            else
                Diag("(b) a host without that part (play wires it): CoK handler 4's area search needs the combat map; skipped");
            EclCharacter? victim = null;
            if (around is not null)
                foreach (var t in around.Skip(1).ToList())
                    if (t[Hostile] != c[Hostile])
                        victim = t;
            if (victim is not null)
            {
                D4Line(c, EffectTexts.CotabBreathes, true);
                breathed = true;
                if (!D4Save(victim, 3, 0))
                {
                    D4Damage(victim, 0x14, false);
                    D4Add(victim, 0x21, 0, false, 0, EffectTexts.Blind);
                    D4End(c);
                }
                else
                    D4Damage(victim, 10, true);
                node[3]--;
            }
        }
        if (breathed)
            return;
        (Fight? fight, FightSpells? spells) = (null, null);
        if (CokPick is null)
        {
            if (CotabSpecialFight(4) is not var (f, sp))
                return;
            (fight, spells) = (f, sp);
        }
        bool hit = false;
        int pass = 0;
        do
        {
            CokD4Trace?.Invoke("pick", null, [0x3D, 1]);
            EclCharacter? target;
            bool done;
            if (CokPick is { } pick)
                (target, done) = pick(0x3D);
            else
            {
                done = CotabSpecialPick(fight, spells!, 0x3D);
                target = spells!.Targets.Count > 0 ? spells.Targets[0] : null;
            }
            if (target is null || !done)
            {
                pass = 2;
                continue;
            }
            pass++;
            D4Line(c, CokD4Texts.EnergyBolt, true);
            CotabFly(c, target, (fx, fy, tx, ty) => FlightAnimation.Ray(FlightAnimation.SpellBlock, fx, fy, tx, ty));
            D4Damage(target, (byte)(DamageDiceRoll(1, 8) + 2), false);
            if (target[InPlay] != 0 && pass == 1)
            {
                D4Damage(target, (byte)(DamageDiceRoll(1, 8) + 2), false);
                pass++;
            }
            hit = true;
        } while (pass < 2);
        if (hit)
            D4End(c);
    }
}
