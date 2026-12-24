using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Dark Queen's handlers 128 to 170 (docs/re/dqk-effects.md section 3): Death Knights' under new numbers, the sea, the draconians'
// second forms and deaths.
public sealed partial class DqkEffects
{
    private bool RunKrynn(byte id, EclCharacter c, byte[] node, bool removed)
    {
        var r = c.Record;
        switch (id)
        {
            case 129:
                if (cells.Mode == 5 && !removed && cells.CombatOf(c).Target is { } bitten && !Calls.Save(bitten, 1, 0))
                    Calls.AddEffectText(bitten, 130, 3, 0, 0, 0, 0, T("422b"));
                return true;
            case 130:
                Calls.EndActions(c);
                return true;
            case 131: BowAndBlade(c); return true;
            case 132 or 155:
                ParalysingHit(c, 0);
                return true;
            case 133: // the fire shadow: everybody beside it, both sides; the burst draws its random numbers before the damage
                more.Burst(c, 1, 0x17); // hers 0x19
                foreach (var t in more.Near(c, 1, 0).Skip(1))
                    if (t is not null)
                    {
                        cells.ElementMask = 1;
                        Calls.Damage(t, Calls.Dice2(1, 6), 0, 0);
                    }
                return true;
            case 134:
                if (Element(2))
                    cells.Damage = (short)(cells.Damage << 1);
                return true;
            case 135:
                if (!Element(1))
                    return true;
                if (Element(8))
                {
                    Calls.Message(c, T("4221"), 10, 1);
                    c.Hp = Math.Min(c.HpMax, c.Hp + cells.Damage);
                }
                Stop(0);
                return true;
            case 136: // berserk for good
                if (removed)
                {
                    if (r[Npc] == 0xB3)
                        r[Npc] = r[Auto] = 0;
                    r[Side] = r[Side + 1] = 0;
                    return true;
                }
                r[Auto] = 1;
                r[Npc] = r[Npc] <= 0x7F || r[Npc] == 0xB3 ? (byte)0xB3 : (byte)0xB2;
                if (cells.Mode != 5)
                    return true;
                TurnOnNearest(c, true);
                Calls.Message(c, T("4214"), 10, 1);
                return true;
            case 137: // stench: the program marks the carrier, not who failed the save (original-bugs.md)
                Calls.Message(c, T("41ff"), 10, 0);
                foreach (var t in more.Near(c, 1, 0).Skip(1))
                    if (t is not null && t.Record[Side] != r[Side] && !Calls.Save(t, 4, 0) && !Has(t, 0x76))
                    {
                        Calls.EffectMessage(t, 1, T("41f6"));
                        Calls.AddEffect(Faithful ? c : t, 148, 0, 0xFF, 0);
                    }
                return true;
            case 138:
                Stop(0x23);
                return true;
            case 139:
                PoisonHit(c, -2);
                return true;
            case 140:
                return true;
            case 141:
                Stop(11);
                Stop(0x35);
                return true;
            case 142:
                Stop(Hold);
                return true;
            case 143:
                Stop(0x37);
                Stop(Hold);
                if (cells.SaveType == 0) // DS:C2EB, the save category (written at 0x08621): against poison
                    cells.SaveRoll = 100;
                return true;
            case 145:
                if (cells.Mode == 5 && cells.CombatOf(c).Target is { } marked && (marked.Record[TypeC8] & 4) != 0)
                    cells.Damage += 3;
                return true;
            case 147: // disruption
                if (cells.Mode != 5 || removed || cells.CombatOf(c).Target is not { } undead)
                    return true;
                if ((undead.Record[TypeC7] & 0x20) != 0)
                    cells.Damage = (short)(cells.Damage << 1);
                else if (Has(undead, 0xC6) && Calls.Dice(1, 2) == 1 || undead.Record[UndeadWord] != 0 || undead.Record[UndeadWord + 1] != 0)
                    Calls.CombatLine(undead, 8, T("41e9"));
                return true;
            case 148:
                cells.AttackRoll -= 2;
                return true;
        }
        return id is 128 or 144 or 146;
    }

    /// <summary>0x543D8: beside its victim 1d6 and Strength, farther 1d4; the plus of the readied weapon (none: 0, where the
    /// program adds a byte it never set).</summary>
    private void BowAndBlade(EclCharacter c)
    {
        if (cells.Mode != 5)
            return;
        byte raw = cells.WeaponOf(c)?[ItemPlus] ?? 0;
        int plus = Faithful ? raw : (sbyte)raw; // the program adds a -1 as 255 (0x5445B, original-bugs.md)
        int distance = cells.CombatOf(c).Target is { } t ? Calls.Distance(c, t) : 0xFF;
        c.Record[Thac0] = c.Record[Thac0Base];
        if (distance < 2)
        {
            int die = Calls.Dice2(1, 6);
            cells.Damage = (short)(die + (sbyte)Calls.StrengthBonus(c) + plus + 2);
            c.Record[Thac0] += (byte)more.StrengthToHit(c);
        }
        else
        {
            cells.Damage = (short)(Calls.Dice2(1, 4) + plus + 1);
            c.Record[Thac0] += (byte)more.MissileToHit(c);
        }
    }

    private bool RunOwn(byte id, EclCharacter c, byte[] node, bool removed)
    {
        var r = c.Record;
        switch (id)
        {
            case 149: // under water
                if (Has(c, 0x96) || Weapon(cells.Current) is not { } wet)
                    return true;
                if (cells.WeaponOf(c) is { } own && TypeByte(own, 0x0C) > 1)
                    cells.Damage = 0;
                else if (TypeByte(wet, 7) != 0)
                    cells.Damage = Math.Min(cells.Damage, (short)((sbyte)r[DamageBonus] + 1));
                return true;
            case 151: AurakTurn(c, node); return true;
            case 152: // the aurak goes mad
                if (!Rises(c, "843d"))
                    return true;
                Calls.AddEffect(c, 160, 0, 0xFF, 0);
                Calls.AddEffect(c, 161, 0, 0xFF, 0);
                Calls.AddEffect(c, 162, 0, 0xFF, 0);
                Calls.AddEffect(c, 163, 6, 0xFF, 1);
                Calls.RemoveEffect(c, 152, node);
                Array.Clear(r, Memorised, 0x89);
                return true;
            case 153: // the baaz: the weapon sticks
                if (cells.Current is { } killer && Sticks(killer, first: null) is { } stuck && Calls.Distance(killer, c) == 1)
                    Loses(killer, stuck);
                return true;
            case 154 or 188 or 189:
                if (r[InPlay] != 0)
                    return true;
                r[Status] = 10;
                more.QueueDeathBlast(id, c);
                Calls.RemoveEffect(c, id, null);
                return true;
            case 156: Dissolves(c); return true;
            case 158:
                Stop(Hold);
                return true;
            case 160: // "arises in a new form"; 163 has a mark, so taking it off runs it
                if (!Rises(c, "846d"))
                    return true;
                Calls.AddEffect(c, 165, 0, 0xFF, 0);
                Calls.AddEffect(c, 210, 0, 0xFF, 0);
                Calls.AddEffect(c, 166, 3, 0xFF, 0);
                Calls.AddEffect(c, 167, 0, 0xFF, 0);
                foreach (byte old in (ReadOnlySpan<byte>)[160, 151, 161, 162, 163])
                    Calls.RemoveEffect(c, old, null);
                return true;
            case 161: // fire round it, for its enemies
                var burnt = more.Near(c, 1, 0).Skip(1).ToList();
                Calls.Message(c, T("8481"), 10, 1);
                foreach (var t in burnt)
                {
                    if (t is null || t.Record[InPlay] == 0)
                        continue;
                    cells.ElementMask = 1;
                    if (t.Record[Side] == EnemySide(c))
                        Calls.Damage(t, Calls.Dice2(1, 6), 0, 0);
                }
                return true;
            case 162:
                cells.AttackRoll += 2;
                r[Ac] += 2;
                r[AcRear] += 2;
                return true;
            case 163:
                if (!removed)
                    return true;
                Calls.AddEffect(c, 165, 0, 0xFF, 0);
                Calls.AddEffect(c, 166, 3, 0xFF, 1);
                Calls.AddEffect(c, 213, 0, 0xFF, 0);
                foreach (byte old in (ReadOnlySpan<byte>)[151, 160, 161, 162])
                    Calls.RemoveEffect(c, old, null);
                return true;
            case 165:
                Stop(0);
                return true;
            case 166: Explodes(c, removed); return true;
            case 167: Zaps(c); return true;
            case 168:
                if (Element(1) && Element(8))
                    cells.Damage += cells.Cell(0xA7D6);
                return true;
            case 169:
                if (Weapon(cells.Current) is { } plain && (sbyte)plain[ItemPlus] > 0)
                    cells.Damage /= 2;
                return true;
            case 170: // mummy rot
                if (Other(c) is not { } sick || Has(sick, 0x32) || Has(sick, 0xD7))
                    return true;
                Calls.AddEffect(sick, 0xD7, 0x3840, 0xFF, 1);
                Calls.AddEffect(sick, 0xAC, 0xA8C0, (byte)((Calls.Dice(1, 6) << 5) + 0x1F), 1);
                Calls.Message(sick, T("84ad"), 10, 1);
                return true;
        }
        return RunLate(id, c, node, removed);
    }

    /// <summary>The fallen carrier stands up with 20 hit points when its square is free. Status and in-play stay set when it isn't, as
    /// in the program.</summary>
    private bool Rises(EclCharacter c, string text)
    {
        if (c.Record[Status] == 0)
            return false;
        c.Record[Status] = 0;
        c.Record[InPlay] = 1;
        return more.StandUp(c, 20, T(text));
    }

    /// <summary>0x5042D: the aurak's breath and bolts. No class of the program runs it; here class 14 does
    /// (<see cref="EffectHandlers.DqkAuraksAsProgram"/>, original-bugs.md).</summary>
    private void AurakTurn(EclCharacter c, byte[] node)
    {
        if (cells.CellAE8D == 0)
            node[3] = 3;
        if (Calls.Dice(1, 100) > 75)
            return;
        if (node[3] != 0 && Calls.Dice(1, 100) <= 25)
        {
            var t = more.Near(c, 1, 1).Skip(1).LastOrDefault(t => t is not null && t.Record[Side] != c.Record[Side]);
            if (t is not null)
            {
                Calls.Message(c, T("8412"), 10, 1);
                if (Calls.Save(t, 3, 0))
                    Calls.Damage(t, 10, 0, 1);
                else
                {
                    Calls.Damage(t, 20, 0, 0);
                    Calls.AddEffectText(t, 0x21, 0, 0, 0, 0, 0, T("841c"));
                    Calls.EndActions(c);
                }
                node[3]--;
                return;
            }
        }
        bool fired = false;
        for (int shots = 0; shots < 2;)
        {
            if (!more.Pick(0x82) || more.Targets.Count == 0 || more.Targets[0] is not { } t)
                break;
            shots++;
            Calls.Message(c, T("8427"), 10, 1);
            more.Fly(c);
            Calls.Damage(t, (ushort)(Calls.Dice2(1, 8) + 2), 0, 0);
            if (t.Record[InPlay] != 0 && shots == 1)
            {
                Calls.Damage(t, (ushort)(Calls.Dice2(1, 8) + 2), 0, 0);
                shots++;
            }
            fired = true;
        }
        if (fired)
            Calls.EndActions(c);
    }

    /// <summary>153 and 187: the weapon that can stick in the carrier; the roll comes after the look for the weapon.</summary>
    private byte[]? Sticks(EclCharacter a, Func<bool>? first)
    {
        if (first is not null && !first())
            return null;
        var w = Weapon(a);
        return Calls.Dice(1, 20) >= a.Record[Dex] - 3 && cells.Spell == 0 && w is not null && w[ItemCursed] == 0 && !more.InDeathBlast ? w : null;
    }

    private void Loses(EclCharacter a, byte[] w)
    {
        Calls.Message(a, T("8447"), 10, 1);
        if (Is(w, 6, 0x79))
            return;
        more.LoseWeapon(a, w);
        Calls.Panel(a);
    }

    /// <summary>0x50BC8: acid on its square and round it.</summary>
    private void Dissolves(EclCharacter c)
    {
        byte x = Calls.MapX(c), y = Calls.MapY(c);
        if (c.Hp > 0 && c.Record[InPlay] != 0)
            return;
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                bool pool = more.Random(2) == 1 || dx == 0 && dy == 0;
                int px = x + dx, py = y + dy;
                if (pool && px is >= 0 and <= 0x31 && py is >= 0 and <= 0x18 && more.PlainFloor(px, py))
                    more.AcidPool(px, py, c);
            }
        Calls.Message(c, T("8458"), 10, 0);
    }

    /// <summary>0x5100F, when the last form ends.</summary>
    private void Explodes(EclCharacter c, bool removed)
    {
        bool strong = Has(c, 0xBF);
        if (!removed)
            return;
        var near = more.Near(c, 1, 0).Skip(1).ToList();
        Calls.CombatLine(c, 8, T("848b"));
        foreach (var t in near)
        {
            if (t is null || t.Record[InPlay] == 0)
                continue;
            Calls.Damage(t, strong ? Calls.Dice2(16, 8) : Calls.Dice2(3, 6), 0, 0);
            if (Calls.Save(t, 4, 0) || Has(t, 152) || Has(t, 160) || Has(t, 166))
                continue;
            Calls.Message(t, T("8495"), 10, 1);
            if (!Has(t, 0x35))
                Calls.AddEffect(t, 0x35, 0, 0xFF, 0);
        }
        more.DeathBlasts();
    }

    /// <summary>0x512D1: the first enemy beside it.</summary>
    private void Zaps(EclCharacter c)
    {
        if (more.Near(c, 1, 0).Skip(1).FirstOrDefault(t => t is not null && t.Record[Side] != c.Record[Side]) is not { } t)
            return;
        Calls.Message(t, T("84a0"), 10, 1);
        Calls.Damage(t, Has(c, 0xBF) ? Calls.Dice2(8, 8) : Calls.Dice2(2, 6), 0, 0);
        Calls.EndActions(c);
    }
}
