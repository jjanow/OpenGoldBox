using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// CoK v1.2's effect handlers of group D2 (docs/re/cok-effects.md section 4, "D2"): the higher ids of tpov_0065 and
// their helpers. Each is read from CoK's own routine (cok12 Ghidra project); the DS cells are Curse's moved by
// −0x47E (DS:6B2E save roll … DS:6B44 save result, EffectCells / FightState). Handler arguments as Curse's (Pascal):
// (var c, node, removed). The oracle is tools/scripts/cok_effects_d2_oracle.py (CokEffectsD2Tests).
public sealed partial class EffectHandlers
{
    /// <summary>
    /// The D2 handlers, run by <see cref="CokDispatch"/> before its kind switch: true when <paramref name="routine"/>
    /// is one of them (then it ran); false leaves the entry to the table's kind (Curse's port or a stub).
    /// </summary>
    /// <summary>
    /// The program's way for <c>tpov_0065:32a8</c> (id 94): a Constitution below 4 or above 20 adds this byte (the
    /// unset local's stack residue; 0xEE under the oracle) instead of the fixed 0 / 5. Null: the fix. Oracle tests only.
    /// </summary>
    public byte? CokFaithfulConResidue { get; init; }

    /// <summary>
    /// The program's way for <c>tpov_0065:3643</c> (id 110): a level sum below 0 is a divide error (thrown as
    /// <see cref="DivideByZeroException"/>) instead of the signed quotient. Oracle tests only.
    /// </summary>
    public bool CokFaithfulLevelDivide { get; init; }

    private bool CokD2(uint routine, EclCharacter c, byte[]? node, bool removed)
    {
        switch (routine)
        {
            case 0x0065363C: // tpov_0065:363c (id 109): empty
            case 0x006537E8: // tpov_0065:37e8 (id 116): empty
            case 0x00653258: // tpov_0065:3258 (id 91): empty (Curse's 0x5D did work; CoK's does none)
            case 0x00653449: // tpov_0065:3449 (id 102): empty
                return true;
            case 0x0065386A: // tpov_0065:386a (id 118): attack roll DS:6B3B − 2
                F.AttackRoll -= 2;
                return true;
            case 0x00653876: // tpov_0065:3876 (id 119): attack roll DS:6B3B − 1
                F.AttackRoll -= 1;
                return true;
            case 0x006537FC: // tpov_0065:37fc (id 117)
                CokDisrupt(c);
                return true;
            case 0x00653009: // tpov_0065:3009 (id 81): damage DS:6B30 = 0, then :000d(c, 100 minutes)
                F.PendingDamage = 0;
                ParalysingHit(c, 100);
                return true;
            case 0x006531BC: // tpov_0065:31bc (id 86): :1b55(c, −2)
                CokPoisonAttack(c, unchecked((sbyte)0xFE));
                return true;
            case 0x006531CF: // tpov_0065:31cf (id 87): :1b55(c, 1)
                CokPoisonAttack(c, 1);
                return true;
            case 0x006531E2: // tpov_0065:31e2 (id 88): DS:6B3F = the other creature (+0x0A); its race +0x5A above 1
                             // (signed) → :000d(c, 100 minutes)
            {
                var o = CotabOther(c);
                if (o is null)
                    Diag("(b) degenerate: CoK handler 88 with no other creature reads 0000:005A; nothing done");
                else if ((sbyte)o[CreatureField.Race] > 1)
                    ParalysingHit(c, 100);
                return true;
            }
            case 0x0065325F: // tpov_0065:325f (id 93): PoR's 94 on CoK's item table (DS:588D = base byte 7)
                if (Current is { } a93 && MissileOf(a93) is { } w93 && Items is { } it93 && (it93[w93[0x2E], 7] & 0x81) != 0)
                    F.PendingDamage >>= 1;
                return true;
            case 0x006532A8: // tpov_0065:32a8 (id 94): save types 4, 2 and 0 → save + 1..5 by Constitution (+0x19)
                if (Cells.SaveType is 4 or 2 or 0)
                    Cells.SaveRoll = (byte)(Cells.SaveRoll + (CokFaithfulConResidue is { } res && c[CreatureField.Abilities + 4] is < 4 or > 20
                        ? res : CokConSaveBonus(c)));
                return true;
            case 0x006533A7: // tpov_0065:33a7 (id 100): PoR's 115 (base byte 7 = 0 or bit 0 → damage halved)
                if (Current is { } a100 && MissileOf(a100) is { } w100 && Items is { } it100)
                {
                    byte f = it100[w100[0x2E], 7];
                    if (f == 0 || (f & 1) != 0)
                        F.PendingDamage >>= 1;
                }
                return true;
            case 0x00653406: // tpov_0065:3406 (id 101): the current character's weapon (+0x147) of type 0x36 →
                             // damage = 1d6 + 1 (tpov_00db:1261, the dice count to DS:6B34)
                if (Current is { } a101 && WeaponOf(a101) is { } w101 && w101[0x2E] == 0x36)
                    F.PendingDamage = (byte)(DamageDiceRoll(1, 6) + 1);
                return true;
            case 0x00653450: // tpov_0065:3450 (id 103): PoR's 119: no missile/weapon or plus 0, and the current
                             // character's +0x5A below 7 or +0xD6 below 4 (signed) → damage 0
            {
                if (Current is not { } a103)
                    return true;
                var w = MissileOf(a103);
                if ((w is null || w[0x32] == 0) && ((sbyte)a103[CreatureField.Race] < 7 || (sbyte)a103[CreatureField.LevelHighest] < 4))
                    F.PendingDamage = 0;
                return true;
            }
            case 0x0065349C: // tpov_0065:349c (id 105): Curse's 0x86 with +0xFD: DS:6B3F = the other creature; its
                             // +0x13F bit 3 → damage + the signed byte +0xFD
                if (CotabOther(c) is { } o105 && (o105[CreatureField.CreatureTypeFlags] & 8) != 0)
                    F.PendingDamage = (byte)(F.PendingDamage + (sbyte)c[CreatureField.Levels + 4]);
                return true;
            case 0x006534DB: // tpov_0065:34db (id 106): the creature's actions end (tpov_00e6:2964, Curse's
                             // tpov_00ed:27e4); Curse's 0x88 zeroed the movement instead
                FightRules.EndActions(F.Record(c));
                return true;
            case 0x006534F9: // tpov_0065:34f9 (id 107): Curse's berserk tpov_0064:27e0 on the CoK layout (the search
                             // tpov_0111:08d8 is Curse's tpov_011c:08d8)
                CotabBerserk(c, node, removed);
                return true;
            case 0x00653619: // tpov_0065:3619 (id 108): Invisibility 0x19 (255 minutes, param 255, no removal call)
                AddEffect(c, 0x19, 0xFF, 0xFF, false);
                return true;
            case 0x00653643: // tpov_0065:3643 (id 110): on removal +0x5F = (level +0x100 + level +0x108 × second
                             // class active − 1) div 5 + 1 (Curse's 0x8D on the CoK layout). The program divides DX:AX
                             // unsigned after a sign extension: a sum below 0 is a divide error. Original bug, fixed:
                             // the signed quotient (docs/re/original-bugs.md)
                if (removed)
                {
                    short v = (short)((sbyte)c[CreatureField.Levels + 7] + (short)((sbyte)c[CreatureField.LevelsOld + 7] * EclMemory.CokSecondClassActive(c)) - 1);
                    if (v < 0 && CokFaithfulLevelDivide)
                        throw new DivideByZeroException("tpov_0065:3643: divide error (level sum below 0)");
                    c[CreatureField.CureDiseaseUses] = (byte)(v / 5 + 1);
                }
                return true;
            case 0x00653692: // tpov_0065:3692 (id 111): Curse's 0x8E on the CoK layout (fear's removal)
                if (removed)
                {
                    if (c[CreatureField.Npc] == 0xB3)
                    {
                        c[CreatureField.Npc] = 0;
                        c[CreatureField.AutoCombat] = 0;
                    }
                    F.Record(c)[CombatRecord.Turned] = 0;
                }
                return true;
            case 0x006536E1: // tpov_0065:36e1 (id 112): Curse's Fire Shield 0x8F (CS:36D5 "gets zapped", Curse's
                             // CotabZapped wording; distance tpov_00e6:2888, damage tpov_00db:1db7)
                CotabFireShield(c);
                return true;
            case 0x0065376F: // tpov_0065:376f (id 114): the other creature's +0x140 bit 0 → damage = the carrier's HP
            {
                var o = F.Record(c).Other;
                if (o is null)
                    Diag("(b) degenerate: CoK handler 114 with no other creature reads 0000:0140; nothing done");
                else if ((o[CreatureField.TypeByte] & 1) != 0)
                    // tpov_0065:37a2-37a7: MOV AL,[DI+0x197]; MOV [0x6B30],AL: the HP byte into the byte damage cell
                    // (handler 115 then adds 3 to it as a byte). A carrier with HP above 255 deals the saturated byte, 255
                    // (docs/re/wide-hp.md section 3 point 2); a wider hit needs a word damage cell for the whole fight.
                    F.PendingDamage = (byte)Math.Min(c.Hp, 255);
                return true;
            }
            case 0x006537B0: // tpov_0065:37b0 (id 115): the other creature's +0x13F bit 5 → damage + 3
            {
                var o = F.Record(c).Other;
                if (o is null)
                    Diag("(b) degenerate: CoK handler 115 with no other creature reads 0000:013F; nothing done");
                else if ((o[CreatureField.CreatureTypeFlags] & 0x20) != 0)
                    F.PendingDamage = (byte)(F.PendingDamage + 3);
                return true;
            }
            case 0x00BA4EEA: // tpov_00ba:4eea (id 84): the poison breath
                CokPoisonBreath(c, node);
                return true;
            case 0x00BA4DC2: // tpov_00ba:4dc2 (id 78): the thrown fireball (Curse's acid spit 0x56 before s221)
                CokThrownFireball(c);
                return true;
            case 0x00BA50CF: // tpov_00ba:50cf (id 85): the lightning breath, CoK's own count and aim
                CokLightningBreath(c, node);
                return true;
            case 0x00BA5227: // tpov_00ba:5227 (id 90): Curse's acid cone tpov_00c2:5d24 on CoK's layout (element 0x30,
                             // spell 0x3D, cone :1903 length 6 width 1 = Curse's :17cf, side byte +0x18A, max HP +0x62)
                CotabConeBreath(c, node, 0x30, 6, 1, enemiesOnly: true, EffectTexts.CotabBreathesAcid);
                return true;
            case 0x00BA546E: // tpov_00ba:546e (ids 6, 83, 104): the cold and fire breaths, CoK's own count and cones
                CokConeBreath(c, node);
                return true;
            case 0x00653888: // tpov_0065:3888 (id 120): an item's power, its effect at node +0x3D
                CokItemPower(c, node, removed);
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// <c>tpov_0065:37fc</c> (id 117): in a fight (DS:4B49 = 5), against an other creature (+0x0A) with +0x13F bit 1:
    /// undead index +0xDA 0 → damage DS:6B30 doubled; else "is disrupted" (CS:37EF) and it is gone (status 8,
    /// <c>tpov_00db:00eb</c>, Curse's <c>tpov_00e3:0014</c>).
    /// </summary>
    private void CokDisrupt(EclCharacter c)
    {
        if (!InCombat)
            return;
        var o = F.Record(c).Other;
        if (o is null)
        {
            Diag("(b) degenerate: CoK handler 117 with no other creature reads 0000:013F; nothing done");
            return;
        }
        if ((o[CreatureField.CreatureTypeFlags] & 2) == 0)
            return;
        if (o[CreatureField.UndeadTurnIndex] == 0)
            F.PendingDamage = (byte)(F.PendingDamage << 1);
        else
            CotabDies(o, 8, CokDisrupted);
    }

    /// <summary>
    /// <c>tpov_0065:1b55</c>(c, modifier): PoR's poison attack (0x101A0) with CoK's effect 0x74 on the other creature
    /// (DS:6B3F = +0x0A): a negative modifier becomes 0, else the effect's param (+3) is added (a byte). The other
    /// creature failing its save (type 0, tpov_00db:113a): "is Poisoned" (CS:1B3F, row 10), poisoned 0x37 (minutes 0,
    /// param 255) and "is killed" (CS:1B4B, status 6).
    /// </summary>
    private void CokPoisonAttack(EclCharacter c, sbyte modifier)
    {
        var other = F.Record(c).Other;
        Cells.Other = other;
        if (other is null)
        {
            Diag("(b) degenerate: CoK tpov_0065:1b55 with no other creature reads 0000:xxxx; nothing done");
            return;
        }
        if (FindEffect(other, 0x74) is { } n74)
            modifier = modifier < 0 ? (sbyte)0 : unchecked((sbyte)(byte)(modifier + n74[3]));
        if (SavingThrow(other, 0, modifier))
            return;
        if (Dkk && (other[CreatureField.TypeByte] & 8) != 0)
            return; // DKoK's test after the save: no poison for these
        Emit(other, EffectEvent.Poisoned);
        AddEffect(other, 0x37, 0, 0xFF, false);
        InflictStatus(other, 6, EffectEvent.PoisonKilled);
    }

    /// <summary>
    /// <c>tpov_0065:1330</c>(c, chance): CoK's missile dodge (PoR 0xFC07): the current character with a weapon (+0x147)
    /// at a distance above 1 (<c>tpov_00e6:2888</c>) and 1d100 ≤ <paramref name="chance"/>: "Avoids it" (CS:1326,
    /// row 10, pause), damage 0, attack roll 0xFF, DS:6B3C − 1. Same code as <see cref="DodgeMissile"/>.
    /// </summary>
    internal void CokDodgeMissile(EclCharacter c, byte chance) => DodgeMissile(c, chance);

    /// <summary>
    /// <c>tpov_0065:00ba</c>(c, id, param, minutes): the effect added with "removal runs the handler" unless the lock
    /// DS:6B38 is set; true when added (Curse's 0xEC7A, <see cref="AddEffectIfNoLock"/>).
    /// </summary>
    internal bool CokAddEffectIfNoLock(EclCharacter c, byte id, byte param, ushort minutes) =>
        AddEffectIfNoLock(c, id, param, minutes);

    /// <summary>
    /// <c>tpov_0065:32a8</c>'s Constitution (+0x19) bonus: 4–6 → 1, 7–10 → 2, 11–13 → 3, 14–17 → 4, 18–20 → 5.
    /// Outside those the program adds an unset local (stack residue). Original bug, fixed as PoR's (s50): below 4 → 0,
    /// above 20 → 5 (docs/re/original-bugs.md).
    /// </summary>
    private static int CokConSaveBonus(EclCharacter c) => c[CreatureField.Abilities + 4] switch
    {
        >= 4 and <= 6 => 1,
        >= 7 and <= 10 => 2,
        >= 11 and <= 13 => 3,
        >= 14 and <= 17 => 4,
        >= 18 => 5,
        _ => 0,
    };

    /// <summary>
    /// <c>tpov_0065:3888</c> (id 120): DS:713C = 0 (it only told tpov_00db:01a8 to run this handler, which Core's callers do directly); not removed: the item's effect
    /// (node +0x3D) added (minutes 0, param 255, removal call), with no handler run (Curse's 0x93 runs it outside a
    /// fight); removed: that effect removed (<c>tpov_00db:01e9</c>, Curse's <c>tpov_00e3:010a</c>).
    /// </summary>
    private void CokItemPower(EclCharacter c, byte[]? node, bool removed)
    {
        if (node is not { Length: >= 0x3E })
        {
            Diag("(b) degenerate: CoK handler 120 with no item record reads 0000:003D; nothing done");
            return;
        }
        byte e = node[0x3D];
        if (!removed)
            AddEffect(c, e, 0, 0xFF, true);
        else
            RemoveEffect(c, e);
    }

    /// <summary>
    /// <c>tpov_00ba:4eea</c> (id 84), the poison breath (CS:4EDA "breathes poison"; PoD's 0x5A, Curse's acid cone
    /// <c>tpov_00c2:5d24</c> without its side test): in the first round (DS:714B = 0) the count (node +3) := 3; 0 →
    /// nothing. The breather's square is read, the pick (spell 0x24, ai 1); picked → the cone <c>:1903</c>(length 3,
    /// width 0xFF) (<see cref="FightSpells.CokCone"/>); with a target (DS:6FEA): DS:6B31 = 0x20, the line (row 10,
    /// pause), the breather turned to the first target (<see cref="KrynnFaceTarget"/>), the flight (cell 0x12, 1 frame, 30 ms) to it; each
    /// target saves (type 3) and takes the breather's maximum hit points (the byte +0x62), halved when saved
    /// (<c>tpov_00db:1db7</c>); the count − 1; the actions end (<c>tpov_00e6:2964</c>). DS:6B39 is not touched.
    /// </summary>
    private void CokPoisonBreath(EclCharacter c, byte[]? node)
    {
        if (node is not { Length: > 3 })
        {
            Diag("(b) degenerate: CoK handler 84 with a nil record reads 0000:0003; nothing done");
            return;
        }
        if (F.RoundCounter == 0)
            node[3] = 3;
        if (node[3] == 0)
            return;
        if (CotabSpecialFight(84) is not var (f, s))
            return;
        var map = Geometry as CombatMap;
        var origin = map is not null && map.OnMap(c) ? map.Position(c) : ((int X, int Y)?)null;
        if (!BreathPick(f, s, 0x24))
            return;
        if (origin is not { } o0)
        {
            Diag("(b) a host without that part (play wires it): CoK's poison breath needs the combat map; skipped");
            return;
        }
        s.CokCone(3, 0xFF, o0);
        if (s.Targets.Count == 0)
            return;
        F.DamageFlags = 0x20;
        D4Line(c, CokEffectTexts.BreathesPoison, true);
        KrynnFaceTarget(f, s, c);
        CotabFly(c, s.Targets[0], (fx, fy, tx, ty) => FlightAnimation.Ray(FlightAnimation.SpellBlock, fx, fy, tx, ty));
        foreach (var t in s.Targets.ToList())
        {
            if (t is null)
                continue;
            BreathDamage(t, (byte)c.HpMax, D4Save(t, 3, 0)); // the program passes the byte +0x62
        }
        node[3]--;
        D4End(c);
    }

    /// <summary>
    /// <c>tpov_00ba:546e</c> (ids 6, 83 and 104 by the node's byte 0), the cone breaths: in the first round (DS:714B = 0)
    /// or with a count (node +3) above 3 the count := 1 for id 6, else 3; 0 → nothing. Ids 6 and 83 ("breathes" CS:5464
    /// + "cold" CS:545A): DS:6B31 = 0x22, the cone length 8 (id 6) or 7 (id 83); id 104 ("Fire" CS:545F): 0x21,
    /// length 9; width 3. The breather's square is read, the pick (spell 0x3D, ai 1); picked → the cone
    /// <c>:1903</c>(length, 3); any listed target whose side (+0x18A) is not the breather's enemy side
    /// (<c>tpov_00e6:2666</c>) clears the pick (Curse's acid test, here for every id). Picked with a target: the line
    /// (row 10, pause), the breather turned, the flight (cell 0x12, 1 frame, 30 ms) to the first target; each target
    /// saves (type 3) and takes the breather's maximum HP byte (+0x62), halved when saved; the count − 1; the actions
    /// end. Curse's fire breath <c>tpov_00c2:5f04</c> (length 9, no side test, count 3) is what ran before s226.
    /// </summary>
    private void CokConeBreath(EclCharacter c, byte[]? node)
    {
        if (node is not { Length: > 3 })
        {
            Diag("(b) degenerate: CoK's breath tpov_00ba:546e with a nil record reads 0000:0003; nothing done");
            return;
        }
        byte id = node[0];
        if (F.RoundCounter == 0 || node[3] > 3)
            node[3] = id == 6 ? (byte)1 : (byte)3;
        if (node[3] == 0)
            return;
        (byte element, int length, string key) = id switch
        {
            6 => ((byte)0x22, 8, CokEffectTexts.BreathesCold),
            0x53 => ((byte)0x22, 7, CokEffectTexts.BreathesCold),
            0x68 => ((byte)0x21, 9, CokEffectTexts.BreathesFire),
            _ => ((byte)0, 0, ""),
        };
        if (length == 0)
        {
            Diag($"(b) degenerate: CoK's breath tpov_00ba:546e on node id {id}: the cone and text are stack bytes never set; nothing done");
            return;
        }
        ConeBreath(c, node, element, length, 3, 0x3D, key);
    }

    /// <summary>The breath once its count is known, for both Krynn games: the element, the cone, the spell whose range the
    /// pick reads (CoK 0x3D, DKoK 0x24) and the line.</summary>
    private void ConeBreath(EclCharacter c, byte[] node, byte element, int length, int width, byte pickSpell, string key)
    {
        F.DamageFlags = element;
        if (CotabSpecialFight(node[0]) is not var (f, s))
            return;
        var map = Geometry as CombatMap;
        var origin = map is not null && map.OnMap(c) ? map.Position(c) : ((int X, int Y)?)null;
        bool done = BreathPick(f, s, pickSpell);
        if (!done)
            return;
        if (origin is not { } o0)
        {
            Diag("(b) a host without that part (play wires it): CoK's breath tpov_00ba:546e needs the combat map; skipped");
            return;
        }
        s.CokCone(length, width, o0);
        byte side = FightSearch.EnemySide(c);
        foreach (var t in s.Targets)
            if (t is null || t[Hostile] != side)
                done = false;
        if (!done || s.Targets.Count == 0)
            return;
        D4Line(c, key, true);
        KrynnFaceTarget(f, s, c);
        CotabFly(c, s.Targets[0], (fx, fy, tx, ty) => FlightAnimation.Ray(FlightAnimation.SpellBlock, fx, fy, tx, ty));
        foreach (var t in s.Targets.ToList())
        {
            if (t is null)
                continue;
            BreathDamage(t, (byte)c.HpMax, D4Save(t, 3, 0)); // the byte +0x62
        }
        node[3]--;
        D4End(c);
    }

    /// <summary>[Test seam] The breath handlers' pick <c>CALLF [DS:6E3A]</c>(spell, ai 1, var done) (spells, spell) →
    /// done: the oracle answers it from the case (the list DS:6FEA, the aim DS:710F / 7110).</summary>
    internal Func<FightSpells, int, bool>? CokBreathPick { get; set; }

    private bool BreathPick(Fight? f, FightSpells s, int spell)
    {
        CokD4Trace?.Invoke("pick", null, [spell, 1]);
        return CokBreathPick is { } pick ? pick(s, spell) : CotabSpecialPick(f, s, spell);
    }

    /// <summary>The damage <c>tpov_00db:1db7</c>(saved, reduction 2 = halved when saved, damage, target), traced.</summary>
    private void BreathDamage(EclCharacter t, byte damage, bool saved)
    {
        CokD4Trace?.Invoke("damage", t, [(int)damage, 2, saved]);
        if (!CokD4DamageTraced)
            NonWeaponDamage(t, damage, 2, saved);
    }

    /// <summary>
    /// <c>tpov_00ba:50cf</c> (id 85), CoK's lightning breath (CS:50C5 "Breathes!"), Curse's <c>tpov_00c2:5a5d</c>
    /// (<see cref="CotabLightningBreath"/>) reworked: in the first round (DS:714B = 0) the count (node +3) := 3; 0 →
    /// nothing (Curse: a 50 % skip after the first round and the count only below 0xFE). DS:6B31 = 0x24; the breather's
    /// square, the pick (spell 0x33, ai 1, done DS:742E); not picked → nothing more. Picked: the line (row 10, pause;
    /// Curse printed it before the pick), the breather turned to the first target (<see cref="KrynnFaceTarget"/>), the flight (cell 0x13, 4
    /// frames, 50 ms) to the aim DS:710F / 7110 as picked (Curse moved the aim next to the breather first and removed
    /// its invisibility; CoK does neither), the bolt hit <c>:39bb</c> on the aim and the bolt <c>:3a6f</c> (length 10, no
    /// bonus), both save type 3 and damage the byte +0x62 (maximum HP); the count − 1; the actions end.
    /// </summary>
    private void CokLightningBreath(EclCharacter c, byte[]? node)
    {
        if (node is not { Length: > 3 })
        {
            Diag("(b) degenerate: CoK handler 85 with a nil record reads 0000:0003; nothing done");
            return;
        }
        if (F.RoundCounter == 0)
            node[3] = 3;
        if (node[3] == 0)
            return;
        F.DamageFlags = 0x24;
        if (CotabSpecialFight(85) is not var (f, s))
            return;
        var map = Geometry as CombatMap;
        if (!CotabArenaNil && (map is null || !map.OnMap(c)))
        {
            Diag("(b) a host without that part (play wires it): CoK's lightning breath needs the combat map; skipped");
            return;
        }
        if (!BreathPick(f, s, 0x33))
            return;
        D4Line(c, EffectTexts.CotabBreathes, true);
        if (CotabArenaNil)
            return; // outside a fight the flight reads the nil arena: stopped there (fixed, as Curse's)
        KrynnFaceTarget(f, s, c);
        var (px, py) = map!.Position(c);
        F.Flight?.Invoke(FlightAnimation.Bolt(px, py, (sbyte)(byte)s.Aim.X, (sbyte)(byte)s.Aim.Y));
        bool rebound = false;
        byte hp = (byte)c.HpMax; // the program passes the byte +0x62
        CokD4Trace?.Invoke("hit", null, [(int)F.DamageFlags, 0, 3, (int)hp, s.Aim.Y, s.Aim.X]);
        if (!CokD4DamageTraced)
            s.CotabBoltHit(ref rebound, 0, 3, hp, s.Aim.X, s.Aim.Y);
        CokD4Trace?.Invoke("bolt", null, [(int)F.DamageFlags, 0, 3, (int)hp, 10]);
        if (!CokD4DamageTraced)
            s.CotabBolt(false, 3, hp, 10);
        node[3]--;
        D4End(c);
    }

    /// <summary>
    /// <c>tpov_00ba:4dc2</c> (id 78), the thrown fireball (CS:4DAF "throws a fireball"): DS:6B39 = 1 (left set); the
    /// pick (spell 0x2F, ai 1); picked → DS:6B33 = 0x2F, the view redrawn on the thrower (display), the line (row 10,
    /// pause), the flight (cell 0x12, 1 frame, 30 ms) to the first target (DS:6FEB), the resolution
    /// <c>:1071</c>(spell 0x2F, strength 0, no removal, damage 15d6 (<c>tpov_00db:1261</c>, the count to DS:6B34),
    /// element 9) (<see cref="FightSpells.Resolve"/>), then the effect 0x4E removed (<c>tpov_00db:01e9</c>). Not picked:
    /// nothing more (the effect stays). Before s221 Core ran Curse's acid spit 0x56 here.
    /// </summary>
    private void CokThrownFireball(EclCharacter c)
    {
        Cells.MultiTarget = 1;
        if (CotabSpecialFight(78) is not var (f, s))
            return;
        if (!BreathPick(f, s, 0x2F))
            return;
        D4Line(c, CokEffectTexts.ThrowsFireball, true);
        if (s.Targets.Count > 0)
            CotabFly(c, s.Targets[0], (fx, fy, tx, ty) => FlightAnimation.Ray(FlightAnimation.SpellBlock, fx, fy, tx, ty));
        byte damage = DamageDiceRoll(15, 6);
        CokD4Trace?.Invoke("resolve", null, [(int)F.DamageFlags, 9, (int)damage, 0, 0, 0x2F]);
        if (!CokD4DamageTraced)
            s.Resolve(0x2F, 0, false, damage, 9, c);
        CokD4Trace?.Invoke("remove", c, [0x4E]);
        RemoveEffect(c, 0x4E);
    }

    /// <summary>CoK's handler text "is disrupted" (tpov_0065 CS:37EF).</summary>
    public const string CokDisrupted = "EffectMsg.CokDisrupted";
}
