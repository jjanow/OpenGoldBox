using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The handler texts of CoK's own effect handlers (group D1, docs/re/cok-effects.md section 2): each a Pascal string of
/// unit <c>tpov_0065</c> at the CS offset named (<c>CokTextCatalog</c>); the Client has its own words for a module without them.
/// </summary>
public static class CokEffectTexts
{
    public const string GoesMad = "EffectMsg.CokGoesMad", // CS:04B8 (handler 13)
        NewForm = "EffectMsg.CokNewForm", // CS:0BB4 (handler 32)
        Immolates = "EffectMsg.CokImmolates", // CS:15C3 (handler 48)
        Explodes = "EffectMsg.CokExplodes", // CS:18A4 (handler 60)
        Stunned = "EffectMsg.CokStunned", // CS:18AE (handler 60)
        Zapped = "EffectMsg.CokZapped", // CS:1C47 (handler 66)
        LosesWeapon = "EffectMsg.CokLosesWeapon", // CS:1DB4 (handler 67)
        Reflects = "EffectMsg.CokReflects", // CS:2391 (handler 71)
        BreathesPoison = "EffectMsg.CokBreathesPoison", // tpov_00ba CS:4EDA (handler 84)
        ThrowsFireball = "EffectMsg.CokThrowsFireball", // tpov_00ba CS:4DAF (handler 78)
        Breathes = "EffectMsg.CokBreathes", // tpov_00ba CS:5464, the cone breaths' start (handlers 6, 83 and 104)
        WordCold = "EffectMsg.CokWordCold", // tpov_00ba CS:545A
        WordFire = "EffectMsg.CokWordFire", // tpov_00ba CS:545F
        BreathesCold = Breathes + "+" + WordCold, // two strings, joined as SotsbEffectTexts.Join
        BreathesFire = Breathes + "+" + WordFire;

    /// <summary>Every key of this group.</summary>
    public static readonly IReadOnlyList<string> All = [GoesMad, NewForm, Immolates, Explodes, Stunned, Zapped, LosesWeapon, Reflects,
        BreathesPoison, ThrowsFireball, Breathes, WordCold, WordFire];
}

// CoK's own effect handlers of group D1 (table DS:6B94, ids below 70; docs/re/cok-effects.md sections 2 and 4), read
// from the cok12 decompilation (s220 lane D1). The calls out, CoK -> Curse -> here: tpov_00db:1285 AddEffect,
// :01e9 RemoveEffect, :1db7 NonWeaponDamage, :113a SavingThrow, :1216 Dice, :1261 DamageDiceRoll, :00eb InflictStatus,
// :22b7 the entry into the fight (CokEnterFight), :2375 RunCokDeathThroes; tpov_00e6:2888 the distance, :2964
// EndActions, :1883 the message line (CotabLine), :14b5 / :1412 CokRecalc.StrDamage / StrHit, :12f8
// SotsbRecalc.DexMissile; tpov_0111:08d8 the area search (CombatMap.Search); tpov_0124:093e a debug print (nothing).
public sealed partial class EffectHandlers
{
    /// <summary>The readied weapon's item record (CoK record +0x147, a far pointer; the item's byte 0x32 is its plus).
    /// <c>FightKit</c> sets it from <see cref="CokRecalc.Equipment"/>; unset, no weapon.</summary>
    public Func<EclCharacter, byte[]?>? CokWeapon { get; set; }

    /// <summary>[Test seam] Replaces the area search <c>tpov_0111:08d8</c>(x, y, range 1, cone 0xFF, icon size) around a
    /// creature (the creature first). Unset: the fight's combat map (<see cref="CombatMap.Search"/>).</summary>
    internal Func<EclCharacter, IReadOnlyList<EclCharacter>>? CokAround { get; set; }

    /// <summary>
    /// Group D1's hook in <see cref="CokDispatch"/>: null when the id's routine is not one of this file's; true when it
    /// was settled here.
    /// </summary>
    private bool? CokD1(byte id, EclCharacter c, byte[]? node, bool removed)
    {
        switch (CokHandlers[id - 1].Routine)
        {
            case 0x00653881: // ids 5, 19, 24, 92: an empty routine (RETF 0Ah)
                return true;
            case 0x00650208:
                CokWeaponBlow(c);
                return true;
            case 0x006504C2:
                CokGoesMad(c, node);
                return true;
            case 0x00650BC9:
                CokNewForm(c);
                return true;
            case 0x006515CD:
                CokImmolates(c);
                return true;
            case 0x006517EA:
                if (removed)
                    CokFormEnds(c);
                return true;
            case 0x006518B9:
                if (removed)
                    CokExplodes(c);
                return true;
            case 0x00651C54:
                CokZaps(c);
                return true;
            case 0x00651F97:
                CokDeathThroes(c);
                return true;
            case 0x00651DC5:
                CokLosesWeapon(c);
                return true;
            case 0x006523A4:
                CokReflects(c);
                return true;
            case 0x00652665: // id 73: Curse's 0x49 (tpov_0064:16d2), the same code on CoK's cells (DS:6B31, 6B30, 6B2F)
                if ((F.DamageFlags & 0x20) != 0)
                {
                    Nullify(0); // tpov_0065:009b(0)
                    CotabLine(c, EffectTexts.CotabUnaffected, 10, true); // CS:2657 "is unaffected", row 10, pause
                }
                return true;
            case 0x006526A5:
                CokDispelChance();
                return true;
            case 0x006526BF:
                CokDragonBane(c);
                return true;
            default:
                return null;
        }
    }

    /// <summary>
    /// <c>tpov_0065:0208</c> (id 7), the blow of a weapon-wielding creature: the plus of the readied weapon (item byte
    /// 0x32), the distance to the combat record's other creature (record +0x183, its +0x0A); THAC0 0x18C := base 0x59;
    /// next to it (distance below 2) the damage cell DS:6B30 := plus + 1d6 + Strength damage + 2 and THAC0 + Strength
    /// to-hit, else plus + 1d4 + 1 and THAC0 + the Dexterity missile adjustment. The program reads Strength's damage
    /// bonus before the die.
    /// </summary>
    private void CokWeaponBlow(EclCharacter c)
    {
        // No weapon: the program adds a stack byte it never set (original bug, docs/re/original-bugs.md); 0 here.
        byte plus = CokWeapon?.Invoke(c) is { Length: > 0x32 } w ? w[0x32] : (byte)0;
        var other = F.Record(c).Other;
        int distance;
        if (other is null || Geometry is null)
        {
            // a nil other creature: the program measures to a nil record (garbage); taken as far here
            Diag("CoK handler 7 (tpov_0065:0208) without an other creature or geometry: the far branch");
            distance = 0xFF;
        }
        else
            distance = (byte)Geometry.Distance(c, other);
        c[CreatureField.Thac0] = c[CreatureField.Thac0Base];
        if (distance < 2)
        {
            sbyte str = CokRecalc.StrDamage(c);
            byte die = DamageDiceRoll(1, 6);
            F.PendingDamage = (byte)(plus + die + str + 2);
            c[CreatureField.Thac0] = (byte)(c[CreatureField.Thac0] + CokRecalc.StrHit(c));
        }
        else
        {
            byte die = DamageDiceRoll(1, 4);
            F.PendingDamage = (byte)(plus + die + 1);
            c[CreatureField.Thac0] = (byte)(c[CreatureField.Thac0] + SotsbRecalc.DexMissile(c[CreatureField.Abilities + 3]));
        }
    }

    /// <summary>
    /// <c>tpov_00db:22b7</c>(creature, hit points, text), CoK's entry into the fight (Curse's <c>tpov_00e3:24c7</c>): the
    /// creature put back on its square (<c>tpov_0116:10f3</c>(c, x, y, 1); outside a fight always taken;
    /// <see cref="PutBackOnSquare"/>); refused → false. Else status 0, in play 1, HP := <paramref name="hp"/>, its icon
    /// drawn in a fight (presentation), the effect message (<c>tpov_00e6:228c</c>(c, 1, text)) and the sides counted
    /// (<c>tpov_00e6:268a</c>); true.
    /// </summary>
    internal bool CokEnterFight(EclCharacter c, int hp, string key)
    {
        if (!PutBackOnSquare(c))
            return false;
        c[Status] = 0;
        c[InPlay] = 1;
        c.Hp = hp;
        if (PodRolls)
            PodEffectMessageSound(1); // the Dark Queen's 0x093B1
        CotabEffectMessage(c, key);
        FightRules.CountTeams(List?.Invoke() ?? [], F);
        return true;
    }

    /// <summary>
    /// <c>tpov_0065:04c2</c> (id 13), on any call: a creature not well (status ≠ 0) gets status 0 and in play 1, then
    /// enters the fight with 20 HP, "goes mad!" (CS:04B8); when it does: effects 0x20, 0x30, 0x39 (permanent, param
    /// 0xFF) and 0x3A (6 minutes, param 0xFF, removal runs its handler), this effect (0x0D, the node given) removed, and
    /// the memorised spells (58 bytes from +0x1E) cleared. The status and in-play bytes stay set when the square is
    /// refused (as the program does).
    /// </summary>
    private void CokGoesMad(EclCharacter c, byte[]? node)
    {
        if (c[Status] == 0)
            return;
        c[Status] = 0;
        c[InPlay] = 1;
        if (!CokEnterFight(c, 20, CokEffectTexts.GoesMad))
            return;
        AddEffect(c, 0x20, 0, 0xFF, false);
        AddEffect(c, 0x30, 0, 0xFF, false);
        AddEffect(c, 0x39, 0, 0xFF, false);
        AddEffect(c, 0x3A, 6, 0xFF, true);
        RemoveEffect(c, 0x0D, node);
        Array.Clear(c.Record, c.OffsetOf(CreatureField.SpellsMemorised), CokSpellLists.Slots(KrynnRecord.LayoutOf(c)));
    }

    /// <summary>
    /// <c>tpov_0065:0bc9</c> (id 32), on any call: as <see cref="CokGoesMad"/>'s opening ("Arises in a new form",
    /// CS:0BB4, 20 HP); when it enters: effects 0x3B (permanent), 0x3C (3 minutes) and 0x42 (permanent), all param 0xFF,
    /// then effects 0x20, 4, 0x30, 0x39 and 0x3A removed (the first of each id).
    /// </summary>
    private void CokNewForm(EclCharacter c)
    {
        if (c[Status] == 0)
            return;
        c[Status] = 0;
        c[InPlay] = 1;
        if (!CokEnterFight(c, 20, CokEffectTexts.NewForm))
            return;
        AddEffect(c, 0x3B, 0, 0xFF, false);
        AddEffect(c, 0x3C, 3, 0xFF, false);
        AddEffect(c, 0x42, 0, 0xFF, false);
        foreach (byte id in (ReadOnlySpan<byte>)[0x20, 0x04, 0x30, 0x39, 0x3A])
            RemoveEffect(c, id);
    }

    /// <summary>
    /// <c>tpov_0065:17ea</c> (id 58), on removal only: effects 0x3B (permanent) and 0x3C (3 minutes, removal runs its
    /// handler), param 0xFF; then effects 4, 0x20, 0x30 and 0x39 removed.
    /// </summary>
    private void CokFormEnds(EclCharacter c)
    {
        AddEffect(c, 0x3B, 0, 0xFF, false);
        AddEffect(c, 0x3C, 3, 0xFF, true);
        foreach (byte id in (ReadOnlySpan<byte>)[0x04, 0x20, 0x30, 0x39])
            RemoveEffect(c, id);
    }

    /// <summary>The creatures around <paramref name="c"/> (<c>tpov_0111:08d8</c>, range 1; the creature first), or null
    /// (with a diagnostic) when there is no combat map.</summary>
    private IReadOnlyList<EclCharacter>? CokAroundOf(EclCharacter c, byte id)
    {
        if (CokAround is { } f)
            return f(c);
        if (Map is { } m && _attached is { } fight && m.OnMap(c))
            return m.Search(fight, c, 1);
        Diag($"(b) a host without that part (play wires it): CoK handler {id}'s area search needs the combat map; skipped");
        return null;
    }

    /// <summary>
    /// <c>tpov_0065:15cd</c> (id 48), on any call: the list around the creature, "immolates" (CS:15C3, row 10, pause),
    /// then every listed creature but the first (the burning one) still in play (+0x189) takes 1d6
    /// (<c>tpov_00db:1db7</c>, no save). The list is copied before the damage.
    /// </summary>
    private void CokImmolates(EclCharacter c)
    {
        if (CokAroundOf(c, 48) is not { } around)
            return;
        var listed = around.ToList();
        D4Line(c, CokEffectTexts.Immolates, true);
        for (int i = 1; i < listed.Count; i++)
            if (listed[i][InPlay] != 0)
                D4Damage(listed[i], DamageDiceRoll(1, 6), false);
    }

    /// <summary>
    /// <c>tpov_0065:18b9</c> (id 60), on removal only: the list around the creature, then the creature goes with status
    /// 8 and "explodes!" (CS:18A4, <c>tpov_00db:00eb</c>); every listed creature but the first still in play takes 3d6
    /// (no save), then a save of type 4 (modifier 0): failed, "is stunned" (CS:18AE, row 10, pause) and effect 0x6A
    /// (permanent, param 0xFF). Then the death throes run (<c>tpov_00db:2375</c>).
    /// </summary>
    private void CokExplodes(EclCharacter c)
    {
        var listed = CokAroundOf(c, 60)?.ToList();
        CokD4Trace?.Invoke("status", c, [8, CokEffectTexts.Explodes]);
        EffectText = CokEffectTexts.Explodes;
        try
        {
            InflictStatus(c, 8, EffectEvent.HandlerLine);
        }
        finally
        {
            EffectText = null;
        }
        if (listed is not null)
            for (int i = 1; i < listed.Count; i++)
            {
                var o = listed[i];
                if (o[InPlay] == 0)
                    continue;
                D4Damage(o, DamageDiceRoll(3, 6), false);
                if (!D4Save(o, 4, 0))
                {
                    D4Line(o, CokEffectTexts.Stunned, true);
                    CokD4Trace?.Invoke("adds", o, [0x6A, 0, 0xFF, false]);
                    AddEffect(o, 0x6A, 0, 0xFF, false);
                }
            }
        CokD4Trace?.Invoke("throes", null, []);
        if (_attached is { } fight)
            fight.RunCokDeathThroes();
        else
            Diag("(b) a host without that part (play wires it): CoK handler 60's death throes need the fight; skipped");
    }

    /// <summary>
    /// <c>tpov_0065:1c54</c> (id 66), on any call: the list around the creature; the first listed from the second on
    /// whose hostile byte (+0x18A) differs from the creature's gets "gets zapped!" (CS:1C47, row 10, pause) and 2d6 (no
    /// save), and the creature's actions end (<c>tpov_00e6:2964</c>). None: nothing.
    /// </summary>
    private void CokZaps(EclCharacter c)
    {
        if (CokAroundOf(c, 66) is not { } around)
            return;
        var o = around.Skip(1).FirstOrDefault(t => t[Hostile] != c[Hostile]);
        if (o is null)
            return;
        D4Line(o, CokEffectTexts.Zapped, true);
        D4Damage(o, DamageDiceRoll(2, 6), false);
        D4End(c);
    }

    /// <summary>
    /// <c>tpov_0065:1f97</c> (id 68), on any call: a creature out of play (+0x189 = 0) gets status 10 and a slot in the
    /// death-throes list (DS:6B95, <see cref="Fight.QueueCokDeathThroes"/>), and effect 0x44 is removed from it.
    /// </summary>
    private void CokDeathThroes(EclCharacter c)
    {
        if (c[InPlay] != 0)
            return;
        if (_attached is { } fight)
            fight.QueueCokDeathThroes(c);
        else
        {
            c[Status] = Fight.CokStatusDeathThroes;
            Diag("(b) a host without that part (play wires it): CoK handler 68's death-throes list needs the fight");
        }
        RemoveEffect(c, 0x44);
    }

    /// <summary>The equipment slots CoK keeps on the record (+0x147 + 4·k, k = 0 the readied weapon, 11 and 12 the
    /// ammunition slots +0x173 / +0x177), the live array (a handler that clears +0x147 clears slot 0). <c>FightKit</c>
    /// sets it from <see cref="CokRecalc.Equipment"/>; unset: <see cref="CokWeapon"/> alone, no ammunition.</summary>
    public Func<EclCharacter, byte[]?[]>? CokEquipment { get; set; }

    /// <summary>DS:6B96: set while the death throes run (<c>tpov_00db:2375</c> stores 1 at <c>:237d</c>, 0 at <c>:2509</c>;
    /// the fight start and two more places clear it). Only handler 67 reads it (<c>tpov_0065:1e24</c>).</summary>
    internal bool CokInDeathThroes { get; set; }

    /// <summary>
    /// <c>tpov_0065:13a9</c>(record): the weapon a blow is made with: nil without a readied weapon (+0x147); else
    /// <c>tpov_00e6:3111</c>'s pick by the weapon type's item-table byte 14 (DS:5894 + 16·type): bit 0x10 the weapon
    /// itself, with bit 8 bit 0x01 the ammunition slot +0x173 and bit 0x80 the slot +0x177 (the later wins); none
    /// picked: the weapon.
    /// </summary>
    internal byte[]? CokMissileOf(EclCharacter a)
    {
        var eq = CokEquipment?.Invoke(a);
        var w = eq is not null ? eq[0] : CokWeapon?.Invoke(a);
        if (w is null)
            return null;
        byte flags = Items is { } t ? t[w[0x2E], 14] : (byte)0;
        byte[]? r = null;
        if ((flags & 0x10) != 0)
            r = w;
        if ((flags & 8) != 0 && eq is not null)
        {
            if ((flags & 1) != 0)
                r = eq[11];
            if ((flags & 0x80) != 0)
                r = eq[12];
        }
        return r ?? w;
    }

    /// <summary>
    /// <c>tpov_0065:1dc5</c> (id 67), the creature disarms the one striking it (the current character DS:6096, not
    /// the carrier): its blow weapon (<see cref="CokMissileOf"/>), then 1d20 (always rolled); the roll at least the
    /// striker's Dexterity (+0x17) − 3 (signed), no spell being cast (DS:6B33), a weapon whose +0x36 is 0, not in the
    /// death throes (DS:6B96) and the two at distance 1 (<c>tpov_00e6:2888</c>): "loses his weapon" (CS:1DB4, row 10,
    /// pause) on the striker. Unless the weapon's type +0x2E is 6 with +0x31 = 'y': the ready / unready routine
    /// <c>tpov_00a8:1ea7</c> on it (<see cref="CokItems.Unready"/>), a copy of its 0x3F bytes goes to the end of the
    /// held-items list DS:609E with the striker as owner (<see cref="EncounterState.CokHeldItems"/>, given back after
    /// the fight by <c>tpov_0047:185f</c>), the item is unlinked (<c>tpov_00e6:1697</c>) and +0x147 := nil; then the
    /// striker's panel (<c>tpov_00e6:0af6</c>, display only).
    /// </summary>
    private void CokLosesWeapon(EclCharacter c)
    {
        var a = Current;
        var w = a is null ? null : CokMissileOf(a);
        int roll = Dice(1, 20);
        if (a is null)
        {
            Diag("(b) degenerate: CoK handler 67 with no current character reads 0000:0017; nothing done");
            return;
        }
        if (roll < a[CreatureField.Abilities + 3] - 3 || Cells.Spell != 0 || w is null || w[0x36] != 0 || CokInDeathThroes)
            return;
        if (Geometry is null)
        {
            Diag("(b) a host without that part (play wires it): CoK handler 67's distance needs the combat map; skipped");
            return;
        }
        if (Geometry.Distance(c, a) != 1)
            return;
        CokD4Trace?.Invoke("line", a, [CokEffectTexts.LosesWeapon, 10, true]);
        CotabLine(a, CokEffectTexts.LosesWeapon, 10, true);
        if (w[0x2E] == 6 && w[0x31] == 0x79)
            return;
        CokD4Trace?.Invoke("unready", a, [w]);
        if (!CokD8UnreadyTraced)
            CokItems.Unready(a, w, (readied, item) => CokItems.Handler(a, readied, item, new CokItemCalls(this)));
        if (_attached is { } fight)
            fight.Encounter.CokHeldItems.Add((a, (byte[])w.Clone()));
        else
            Diag("(b) a host without that part (play wires it): CoK handler 67's held-items list needs the fight; the weapon is lost");
        CokD4Trace?.Invoke("unlink", a, [w]);
        a.Items.Remove(w);
        if (CokEquipment?.Invoke(a) is { } eq)
            eq[0] = null; // +0x147 := nil
        else
            Diag("(b) a host without that part (play wires it): CoK handler 67 has no equipment slots to clear");
    }

    /// <summary>
    /// <c>tpov_0065:23a4</c> (id 71), spell turning: 1d10 (always rolled); with 1 and the spell's table byte 6
    /// (DS:31B9 + 16·DS:6B33, <see cref="SpellInfo.Area"/>) below 8, or that byte above 14: "reflects the spell"
    /// (CS:2391, row 10, no pause) on the carrier, the aim DS:710F / DS:7110 := the caster's (DS:6096) square, every
    /// entry of the target list (DS:6FEA count, far pointers from DS:6FEB) that is the carrier becomes the caster, the
    /// moving picture made (<c>tpov_00e6:1b5b</c>(0x12): cell 0x12 = COMSPR 5, as the cast's; not a sound) and its flight
    /// <c>tpov_00e6:1ba6</c>(0x1E, 1, carrier square, first target's square), one frame, 30 ms. No cue word is pushed here
    /// or in either routine: a reflected spell is silent in the program (docs/re/sound.md section 13.5). The program then sets its caller's creature variable to the
    /// caster (the handler's record is a var parameter): the rest of the class and the caller's damage or effect land
    /// on the caster (<see cref="CokSetVar"/>, EffectHandlers.CokS4.cs).
    /// </summary>
    private void CokReflects(EclCharacter c)
    {
        int roll = Dice(1, 10);
        byte area = SpellTable is { } t ? t[Cells.Spell].Area : (byte)0;
        if (!((roll == 1 && area < 8) || area > 14))
            return;
        var a = Current;
        CokD4Trace?.Invoke("line", c, [CokEffectTexts.Reflects, 10, false]);
        CotabLine(c, CokEffectTexts.Reflects, 10, false);
        if (_attached is not { Spells: FightSpells s } || a is null)
        {
            Diag("(b) a host without that part (play wires it): CoK handler 71's target list needs the fight's spells; skipped");
            return;
        }
        if (Map is { } m)
            s.Aim = m.Position(a);
        for (int i = 0; i < s.Targets.Count; i++)
            if (ReferenceEquals(s.Targets[i], c))
                s.Targets[i] = a;
        CokD4Trace?.Invoke("sound", c, [0x12]); // the oracle's name for the picture call 1b5b(0x12); it makes no sound
        CotabFly(c, s.Targets.Count > 0 ? s.Targets[0] : null, (fx, fy, tx, ty) => FlightAnimation.Ray(FlightAnimation.SpellBlock, fx, fy, tx, ty));
        CokSetVar(a); // tpov_0065:24d0: *var = DS:6096 (the caster)
    }

    /// <summary>[Test seam] Handler 67's ready / unready call (<c>tpov_00a8:1ea7</c>) is only traced, as the oracle
    /// traps it (cok_effects_d8_oracle.py).</summary>
    internal bool CokD8UnreadyTraced { get; set; }

    /// <summary>
    /// <c>tpov_0065:26a5</c> (id 74): on 1d20 = 1 the spell routine table's entry 41 (<c>CALLF [DS:6EDE]</c>, no
    /// arguments; DS:6E3A + 4·41 = <c>tpov_00ba:320f</c>, Dispel Magic) runs on the spell state as it stands. Curse's
    /// 0x4A, which Core ran before, is an empty routine.
    /// </summary>
    private void CokDispelChance()
    {
        if (Dice(1, 20) != 1)
            return;
        if (_attached is { Spells: FightSpells s })
            s.CokDispelFromEffect();
        else
            Diag("(b) a host without that part (play wires it): CoK handler 74's Dispel Magic needs the fight's spells; skipped");
    }

    /// <summary>
    /// <c>tpov_0065:26bf</c> (id 75): DS:6B3F := the other creature of the carrier's combat record (+0x183 → +0x0A);
    /// when its +0x140 bit 0 is set: damage DS:6B30 := 1d12 × 3 + 4 + the carrier's Strength damage
    /// (<c>tpov_00e6:14b5</c>, <see cref="CokRecalc.StrDamage"/>, read first; a byte) and the attack roll DS:6B3B + 2.
    /// Curse's 0x4B tests the creature type (= 3) and PoR's Strength table instead.
    /// </summary>
    private void CokDragonBane(EclCharacter c)
    {
        var o = F.Record(c).Other;
        Cells.Other = o;
        if (o is null)
        {
            Diag("(b) degenerate: CoK handler 75 with no other creature reads 0000:0140; nothing done");
            return;
        }
        if ((o[CreatureField.TypeByte] & 1) == 0)
            return;
        sbyte bonus = CokRecalc.StrDamage(c);
        F.PendingDamage = (byte)(Dice(1, 12) * 3 + 4 + bonus);
        F.AttackRoll += 2;
    }
}
