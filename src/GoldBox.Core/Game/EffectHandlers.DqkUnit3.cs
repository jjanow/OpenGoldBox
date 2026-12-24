using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Dark Queen's handlers 171 to 215 and the breaths and rays of class 14 (docs/re/dqk-effects.md sections 3 and 4).
public sealed partial class DqkEffects
{
    private bool RunLate(byte id, EclCharacter c, byte[] node, bool removed)
    {
        var r = c.Record;
        switch (id)
        {
            case 171: // the mummies' fear, once: the first one takes the effect from all
                foreach (var t in more.Everybody)
                {
                    Calls.RemoveEffect(t, 171, null);
                    if (t.Record[InPlay] == 0 || t.Record[Side] != EnemySide(c))
                        continue;
                    int modifier = (more.SideCount(t.Record[Side]) >= 6 ? 1 : 0) + (t.Record[Race] == 6 ? 2 : 0);
                    byte saved = Bit(Calls.Save(t, 0, (byte)modifier));
                    Calls.AddEffectText(t, Hold, Calls.Dice(1, 4), 12, 0, 1, saved, T("84b9"));
                }
                return true;
            case 172: // the rot goes on
                if (cells.Lock != 0)
                    return true;
                Calls.Message(c, T("84d0"), 10, 1);
                if (r[Cha] > 3)
                    r[Cha] -= 2;
                if (r[Cha] < 3)
                    r[Cha] = 3;
                if (node[3] / 32 > 1)
                {
                    node[3] -= 32;
                    AddAgain(c, 172, node[3], 0xA8C0);
                }
                else
                    Calls.CombatLine(c, 8, T("84d8"));
                return true;
            case 173: // lightning feeds it, above its maximum too; the program rolls 1d8 and gives 8 (original-bugs.md)
                if (!Element(4))
                    return true;
                Stop(0);
                byte grown = Calls.Dice(1, 8);
                c.Hp += Faithful ? 8 : grown;
                return true;
            case 174:
                if (!Element(3))
                    return true;
                cells.Damage = Calls.Save(c, 4, 0) && more.SpellSave(cells.Spell) != 0 ? (short)0 : (short)(cells.Damage / 2);
                return true;
            case 175:
                cells.Damage /= 2;
                return true;
            case 176:
                Seizes(c, "84e7");
                return true;
            case 177:
                if (node[3] == 0)
                    Calls.CombatLine(c, 6, T("84f2"));
                else
                    node[3]--;
                return true;
            case 178:
                if (!more.HasCombat(c))
                    return true;
                cells.CombatOf(c)[MovementLeft] = 0;
                if (more.CountingPlayer)
                    cells.SetCell(0xA7D3, 0);
                return true;
            case 179: Holds(c, node, removed); return true;
            case 180 or 202: ConeBreath(id, c, node); return true;
            case 181:
                if (more.SideCount(1) > 0 && Calls.Heal(c, 1, 1))
                    Calls.HealedMessage(c);
                return true;
            case 182: SporeBurst(c); return true;
            case 184:
                if (Other(c) is { } breathed && !Has(breathed, 0x4C))
                {
                    Calls.AddEffect(breathed, 185, 0x5A0, 0xFF, 1);
                    Calls.Message(breathed, T("84ad"), 10, 1);
                }
                Calls.AddEffect(c, 194, 0, 0xFF, 1);
                Calls.CombatLine(c, 6, T("830d"));
                return true;
            case 185:
                if (removed)
                    Calls.CombatLine(c, 6, T("8507"));
                return true;
            case 186: EatsArmour(c); return true;
            case 187:
                if (cells.Current is { } striker && Sticks(striker,
                        () => Calls.Distance(c, striker) <= 1 && cells.Damage != 0 && cells.Damage % 3 == 0) is { } stuck)
                    Loses(striker, stuck);
                return true;
            case 192:
                if (Element(2))
                    cells.Damage += (short)(cells.Damage / 5);
                return true;
            case 193: // no blow hurts it: every plus is below 255
                var blow = Weapon(cells.Current);
                if (blow is not null ? blow[ItemPlus] < 0xFF : true)
                    if (blow is not null || cells.Current is not { } monk || monk.Record[Race] != 7 || monk.Record[Level] < 1)
                        cells.Damage = 0;
                if (Weapon(cells.Current) is null && !Element(8))
                    cells.Damage = 0;
                return true;
            case 195:
                foreach (var t in more.Everybody)
                    if (Has(t, 195) && !Has(c, 203))
                        Calls.AddEffect(c, 203, 0xFF, 4, 0);
                return true;
            case 196: GreenFire(c); return true;
            case 197:
                if (cells.Current is { } near && Calls.Distance(c, near) <= 1 && (Weapon(near) is not { } w || w[ItemPlus] == 0))
                    cells.Damage = 0;
                return true;
            case 198: DisintegratingRay(c, node); return true;
            case 199: // 3d6 is rolled for nothing: the hold is always 10, as with every hit of this kind (original-bugs.md)
                if (cells.CombatOf(c).Target is { } poisoned && !Calls.Save(poisoned, 4, 0xFC))
                {
                    Calls.Dice(3, 6);
                    ParalysingHit(c, 0);
                }
                return true;
            case 200: // the Dragonlance
                if (cells.Mode == 5 && cells.CombatOf(c).Target is { } dragon && (dragon.Record[TypeC8] & 0x80) != 0)
                    cells.Damage = (short)Math.Min(c.Hp, short.MaxValue);
                return true;
            case 201: SetsAlight(c); return true;
            case 203: StoneBreath(c, node); return true;
            case 204: CloudBreath(id, c, node); return true;
            case 205:
                if (Element(1))
                {
                    cells.Damage = (short)(cells.Damage / 5 * 4);
                    cells.SaveRoll += 4;
                }
                return true;
            case 206:
                if (cells.CombatOf(c).Target is { } crippled && !Calls.Save(crippled, 0, 0))
                {
                    Calls.Message(crippled, T("85e2"), 10, 1);
                    Calls.RemoveEffect(crippled, 207, null);
                    Calls.AddEffect(crippled, 207, Calls.Dice(1, 4), 0xFF, 0);
                }
                return true;
            case 207:
                if (removed)
                    Calls.RemoveEffect(c, 207, null);
                else
                    cells.AttackRoll--;
                return true;
            case 208:
                if (Calls.Dice(1, 10) <= 4)
                    Seizes(c, "85f8");
                return true;
            case 209: BlindingGaze(c); return true;
            case 211: // its 1d6 more comes after the damage was taken: it hurts nobody (original-bugs.md)
                if (Other(c) is { } stung && !Calls.Save(stung, 0, 0))
                {
                    cells.Damage += Calls.Dice(1, 6);
                    Calls.AddEffectText(stung, Hold, Calls.Dice(3, 6), 12, 0, 1, 0, T("830e"));
                }
                return true;
            case 212: // runs on the creature the anemone's record names
                if (cells.Current is not { } hitter)
                    return true;
                cells.Other = hitter;
                if (cells.CombatOf(hitter).Target is not { } anemone || Calls.Distance(anemone, hitter) > 1 || cells.Damage > 15)
                    return true;
                Calls.Message(hitter, T("863d"), 10, 1);
                byte before = cells.ElementMask;
                cells.ElementMask = 0; // acid is 0x100, a bit only the message of the damage reads
                Calls.Damage(hitter, Calls.Dice2(3, 4), 0, 0);
                cells.ElementMask = before;
                return true;
            case 214: LanceAgainstDragon(c); return true;
            case 215:
                if (AddAgain(c, 215, node[3], 0x3840) && Calls.Heal(c, 1, 1))
                    Calls.HealedMessage(c);
                return true;
        }
        return EffectHandlers.DqkFlags.Contains(id);
    }

    /// <summary>0x51765 (176) and 0x5291D (208): the second hit of the first form holds the other.</summary>
    private void Seizes(EclCharacter c, string text)
    {
        if (cells.CombatOf(c).Target is not { } t || HitsMade != 2 || t.Record[InPlay] == 0 || Has(t, 178) || Has(t, 177) || Has(t, 0x96))
            return;
        Calls.Message(c, Named(text, t), 12, 1);
        Calls.AddEffect(t, 178, 0, more.Index(t), 0);
        Calls.CallHandler(178, t, null, 0);
        Calls.AddEffect(t, 177, 0, Calls.Dice(2, 4), 0);
        Calls.AddEffect(c, 179, 0, more.Index(t), 1);
    }

    /// <summary>0x518DD.</summary>
    private void Holds(EclCharacter c, byte[] node, bool removed)
    {
        var held = cells.Other = more.Combatant(node[3]);
        bool over = removed || c.Record[InPlay] == 0 || held is null || held.Record[InPlay] == 0;
        if (over)
        {
            if (held is not null)
            {
                Calls.RemoveEffect(held, 178, null);
                cells.CombatOf(held)[MovementLeft] = more.MovementCount(held);
                Calls.RemoveEffect(held, 177, null);
                if (removed && c.Record[InPlay] != 0)
                    return;
            }
            node[4] = 0; // the program clears it only with a held creature; without one the removal would run this handler for ever
            Calls.RemoveEffect(c, 179, node);
            return;
        }
        var r = c.Record;
        r[Attacks] = 2;
        r[Attacks + 1] = 0;
        r[Dice] = 2;
        r[Sides] = 8;
        more.Attack(c, held!);
        Calls.EndActions(c);
        if (held!.Record[InPlay] != 0)
            return;
        Calls.RemoveEffect(c, 179, null);
        Calls.RemoveEffect(held, 178, null);
        Calls.RemoveEffect(held, 177, null);
    }

    /// <summary>0x51A6A.</summary>
    private void SporeBurst(EclCharacter c)
    {
        if (!Has(c, 194))
        {
            Calls.Message(c, T("84fd"), 10, 1);
            foreach (var t in more.Near(c, 2, 0).Skip(1).ToList())
            {
                if (t is null)
                    continue;
                byte saved = Bit(Calls.Save(t, 2, 0));
                if (!Has(t, 183))
                    Calls.Damage(t, Calls.Dice2(6, 6), 2, saved);
            }
            c.Record[InPlay] = 0;
            c.Record[Status] = 6;
            more.LeaveMap(c);
        }
        more.DeathBlasts();
    }

    /// <summary>0x51CC6: the pudding eats what is worn on the body.</summary>
    private void EatsArmour(EclCharacter c)
    {
        if (Other(c) is not { } t)
            return;
        bool any = false;
        foreach (var item in t.Items.ToList())
        {
            if (item[ItemReadied] == 0 || TypeByte(item, 0) != 2)
                continue;
            any = true;
            int floor = item[ItemType] is 0x23 or 0x24 or 0x26 ? -1 : 0;
            if ((sbyte)item[ItemPlus] > floor)
            {
                item[ItemPlus]--;
                Calls.Message(c, Named("8519", t, tail: true), 10, 1);
            }
            else
            {
                Calls.Message(c, Named("8532", t, tail: true), 10, 1);
                Calls.RemoveItem(t, item);
                if (Faithful)
                    break; // the program follows the link 0x0AFB2 has just cleared
            }
        }
        if (any)
            cells.Damage = 0;
    }

    /// <summary>0x522EC: burns until the carrier is dead or healed to the maximum.</summary>
    private void GreenFire(EclCharacter c)
    {
        var r = c.Record;
        if (r[Status] is 4 or 5)
            r[Status] = 6;
        if (c.Hp <= 0 || c.Hp >= c.HpMax || cells.Lock != 0)
            return;
        byte again = (byte)(cells.Mode == 5 ? 1 : 10);
        if (!more.Resting)
        {
            cells.ElementMask = 1;
            Calls.Damage(c, Calls.Dice2(1, 8), 0, 0);
            if (cells.Damage != 0 && r[Status] != 3)
            {
                if (c.Hp != 0)
                    Calls.Message(c, T("8590"), 10, 1);
                else
                {
                    if (r[Status] is 4 or 5)
                        r[Status] = 6;
                    if (cells.Mode == 5)
                        Calls.Message(c, T("8575"), 10, 1);
                    else
                        Calls.CombatLine(c, 6, T("8575"));
                }
            }
        }
        if (c.Hp != 0)
            AddAgain(c, 196, 0xFF, again);
    }

    /// <summary>0x52703.</summary>
    private void SetsAlight(EclCharacter c)
    {
        if (cells.CombatOf(c).Target is not { } t || Calls.Save(t, 4, 0))
            return;
        if (!Has(t, 196))
            Calls.AddEffect(t, 196, 1, 0, 1);
        if (cells.Damage != 0)
            Calls.Message(t, T(t.Hp > 0 ? "8590" : "85c7"), 10, 1);
    }

    /// <summary>0x545D4: the lance's bearer strikes a dragon, or a dragon strikes at him.</summary>
    private void LanceAgainstDragon(EclCharacter c)
    {
        if (cells.Mode != 5)
            return;
        if (!ReferenceEquals(c, cells.Current))
        {
            if (cells.Current is { } attacker && (attacker.Record[TypeC8] & 0x80) != 0)
                cells.AttackRoll += 3;
            return;
        }
        if (cells.CombatOf(c).Target is not { } dragon || (dragon.Record[TypeC8] & 0x80) == 0)
            return;
        if (Has(dragon, 0x54))
            cells.Damage += 6;
        else
        {
            int dice = Calls.Dice2(3, 12);
            cells.Damage = (short)(dice + (sbyte)Calls.StrengthBonus(c) + 6);
        }
    }

    // ---- section 4: the breaths and rays -------------------------------------------------------------------------

    /// <summary>The aim as spell 23 and the cone; false when nobody is there or one of its own side stands in it.</summary>
    private bool AimCone(EclCharacter c, byte width, byte length)
    {
        if (!more.Pick(0x17))
            return false;
        more.Cone(c, width, length);
        byte enemy = EnemySide(c);
        return more.Targets.Count > 0 && more.Targets.All(t => t is null || t.Record[Side] == enemy);
    }

    /// <summary>0x54A51: 83, 84, 85, 96, 180 and Baldric's 202. The program's 202 looks cold half the time but paralyses all the same
    /// (original-bugs.md).</summary>
    private void ConeBreath(byte id, EclCharacter c, byte[] node)
    {
        cells.MultiTarget = 1;
        if (cells.CellAE8D == 0 || node[3] > 3)
            node[3] = 3;
        if (node[3] > 0)
        {
            int damage = Math.Min(c.HpMax, short.MaxValue);
            byte width = 3, length = 9;
            string word = "8753";
            switch (id)
            {
                case 83:
                    cells.ElementMask = 0x21;
                    damage = Calls.Dice2(24, 10) + 12;
                    break;
                case 84:
                    cells.ElementMask = 0x21;
                    break;
                case 202 when more.Random(2) == 1:
                    (width, length, word) = (4, 5, "8758");
                    break;
                case 85 or 202:
                    cells.ElementMask = 0x22;
                    (width, length, word) = (3, 7, "8762");
                    break;
                case 96:
                    cells.ElementMask = 0x20;
                    (width, length, word) = (1, 6, "8767");
                    break;
                default:
                    cells.ElementMask = 0x60;
                    (width, length, word) = (1, 8, "876c");
                    break;
            }
            if (AimCone(c, width, length))
            {
                Calls.Message(c, T("8772", word), 10, 1);
                more.Fly(c);
                Calls.Panel(c);
                foreach (var t in more.Targets.ToList())
                {
                    if (t is null)
                        continue;
                    byte saved = Bit(Calls.Save(t, 3, 0));
                    if (id == 202)
                        Calls.AddEffectText(t, Hold, 10, 12, 0, 1, saved, T("877e"));
                    else
                        Calls.Damage(t, (ushort)damage, 2, saved);
                }
                node[3]--;
                Calls.EndActions(c);
            }
        }
        cells.MultiTarget = 0;
    }

    /// <summary>0x5466F: 90 and the sea dragon's steam (204); its own side is hit too.</summary>
    private void CloudBreath(byte id, EclCharacter c, byte[] node)
    {
        cells.MultiTarget = 1;
        if (cells.CellAE8D == 0)
            node[3] = 3;
        if (node[3] > 0 && more.Pick(0x82))
        {
            more.Cone(c, 0xFF, 3);
            if (more.Targets.Count > 0)
            {
                cells.ElementMask = 0x20;
                Calls.Message(c, T(id == 204 ? "871b" : "872a"), 10, 1);
                more.Fly(c);
                Calls.Panel(c);
                foreach (var t in more.Targets.ToList())
                    if (t is not null)
                    {
                        byte saved = Bit(Calls.Save(t, 3, 0));
                        Calls.Damage(t, (ushort)Math.Min(c.HpMax, short.MaxValue), 2, saved);
                    }
                node[3]--;
                Calls.EndActions(c);
            }
        }
        cells.MultiTarget = 0;
    }

    /// <summary>0x52472 (198): once in six rounds; the save changes nothing.</summary>
    private void DisintegratingRay(EclCharacter c, byte[] node)
    {
        if (cells.CellAE8D % 6 == 0 || node[3] > 1)
            node[3] = 1;
        if (node[3] == 0)
            return;
        cells.MultiTarget = 1;
        cells.ElementMask = 0;
        if (AimCone(c, 1, 13))
        {
            Calls.Message(c, T("85aa"), 10, 1);
            more.Fly(c);
            Calls.Panel(c);
            foreach (var t in more.Targets.ToList())
            {
                if (t is null)
                    continue;
                byte saved = Bit(Calls.Save(t, 3, 0));
                Calls.Damage(t, Calls.Dice2(4, 4), 0, saved);
                if (t.Hp == 0)
                    Calls.CombatLine(t, 8, T("85b6"));
            }
            node[3]--;
            Calls.EndActions(c);
        }
        cells.MultiTarget = 0;
    }

    /// <summary>0x520EB (203), the gorgon.</summary>
    private void StoneBreath(EclCharacter c, byte[] node)
    {
        if (node[3] == 0)
            return;
        node[3]--;
        cells.MultiTarget = 1;
        cells.ElementMask = 0;
        if (AimCone(c, 2, 6))
        {
            Calls.Message(c, T("8548"), 10, 1);
            more.Fly(c);
            Calls.Panel(c);
            foreach (var t in more.Targets.ToList())
                if (t is not null && !Calls.Save(t, 1, 0))
                    Calls.CombatLine(t, 7, T("8551"));
            Calls.EndActions(c);
        }
        cells.MultiTarget = 0;
    }

    /// <summary>0x52A7C (209), the eye of the deep.</summary>
    private void BlindingGaze(EclCharacter c)
    {
        cells.MultiTarget = 1;
        cells.ElementMask = 0;
        if (AimCone(c, 2, 3))
        {
            Calls.Message(c, T("8606"), 10, 1);
            more.Fly(c);
            Calls.Panel(c);
            foreach (var t in more.Targets.ToList())
            {
                if (t is null)
                    continue;
                byte saved = Bit(Calls.Save(t, 0, 0));
                Calls.AddEffectText(t, Hold, Calls.Dice(2, 4), 0xFF, 0, 1, saved, T("860c"));
            }
            Calls.EndActions(c);
        }
        cells.MultiTarget = 0;
    }
}
