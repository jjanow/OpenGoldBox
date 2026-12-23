using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Curse of the Azure Bonds v1.3's ability recalculation <c>tpov_00e3:18d9(ability, creature)</c> with its nested
/// helpers <c>:1771</c> (keep the better Strength) and <c>:17be</c> (Constitution's hit points per class level): the
/// current byte of one ability (Curse 0x11 + 2·i) from the permanent one (0x10 + 2·i), the readied items with a
/// special kind (0x3E above 0x80, readied 0x34) and some effects. Called by the spells Enlarge, Reduce, Friends,
/// Strength and others, by the effect removal <c>tpov_00e3:010a</c> (effects 0x0E → 5; 0x0C, 0x26, 0x92 → 0), by the
/// item screens' ready / unready <c>tpov_00af:1b04</c> and the temple (docs/re/cotab-spells.md "Abilities").
/// </summary>
public static class CotabAbilities
{
    private const int Str = 0, Int = 1, Wis = 2, Dex = 3, Con = 4, Cha = 5;

    /// <summary>DS:3EBB, 8 bytes by class (cleric, druid, fighter, paladin, ranger, magic-user, thief, monk): the
    /// level from which the class gains no more Constitution hit points (v1.3: 10 15 10 10 11 12 11 19).</summary>
    public const int ClassLevelsDs = 0x3EBB, ClassLevelsLength = 8;

    /// <summary>The class table from Curse's data segment (<see cref="ClassLevelsDs"/>); null when too short. For callers
    /// outside a fight (the temple, the shop) as well as <c>PorFight.Kit</c>.</summary>
    public static byte[]? ClassLevels(ReadOnlySpan<byte> ds) =>
        ds.Length >= ClassLevelsDs + ClassLevelsLength ? ds.Slice(ClassLevelsDs, ClassLevelsLength).ToArray() : null;

    /// <summary>
    /// tpov_00e3:18d9. <paramref name="nameLevels"/> is the program's 8-byte table DS:3EBB (by class), which only the
    /// Constitution branch reads; without it (a module imported without the table) that branch does nothing (rule (b)). <paramref name="effects"/> adds and removes
    /// the Constitution branch's effect 0x3E (null: not touched; only table and test runs pass none, rule (b)).
    /// </summary>
    public static void Recalculate(int ability, EclCharacter c, byte[]? nameLevels = null,
        EffectHandlers? effects = null)
    {
        byte cur = c[CreatureField.AbilitiesPermanent + ability];          // bp-1
        byte cand = 0, candExc = 0;                                        // bp-2, bp-4
        byte curExc = c[CreatureField.StrengthExceptionalPermanent];       // bp-3
        byte fixedTo = 0xFF;                                               // bp-0x11
        void Better()                                                      // :1771
        {
            if (cand > cur || (cand == 0x12 && candExc > curExc))
            {
                cur = cand;
                curExc = candExc;
            }
        }
        byte Perm(int i) => c[CreatureField.AbilitiesPermanent + i];
        foreach (var it in c.Items)
        {
            if (it[0x3E] <= 0x80 || it[0x34] == 0)
                continue;
            int kind = it[0x3E] & 0x7F;
            byte power = it[0x3D];
            switch (ability)
            {
                case Str:
                    if (kind == 5)
                    {
                        switch (power)
                        {
                            case 0: cand = 0x12; candExc = 100; break;
                            case >= 1 and <= 6: cand = (byte)(0x12 + power); break;
                        }
                    }
                    else if (kind == 8)
                    {
                        if (Perm(Str) < 0x12 && power == 0)
                        {
                            cand = (byte)(Perm(Str) + 1);
                            candExc = 0;
                        }
                    }
                    else if (kind == 0x0D)
                        fixedTo = 3;
                    Better();
                    break;
                case Con:
                    if (kind == 6)
                        cur++;
                    else if (kind == 8 && Perm(Con) < 0x12 && power == 4)
                        cur++;
                    break;
                case Int:
                    if (kind == 8)
                    {
                        if (Perm(Int) < 0x12 && power == 1)
                            cur++;
                    }
                    else if (kind == 0x0C)
                        fixedTo = 7;
                    else if (kind == 0x0D)
                        fixedTo = 3;
                    break;
                case Wis:
                    if (kind == 8 && power == 2 && Perm(Wis) < 0x12)
                        cur++;
                    break;
                case Dex:
                    if (kind == 2)
                    {
                        byte d = Perm(Dex);
                        cur += d < 7 ? (byte)4 : d <= 0x0D ? (byte)2 : (byte)1;
                    }
                    else if (kind == 8)
                    {
                        if (Perm(Dex) < 0x12 && power == 3)
                            cur++;
                    }
                    else if (kind == 10)
                        cur -= 2;
                    break;
                case Cha:
                    if (kind == 6)
                        cur--;
                    else if (kind == 8 && Perm(Cha) < 0x12 && power == 5)
                        cur++;
                    break;
            }
        }
        switch (ability)
        {
            case Str:
            {
                if (EffectHandlers.FindEffect(c, 0x26) is { } s26)
                {
                    (cand, candExc) = EffectHandlers.StrengthFromCode(s26[3]);
                    if (cur <= 0x12 && curExc < 100)
                    {
                        cand = (byte)(cand + cur);
                        if (cand > 0x12)
                        {
                            bool warrior = (sbyte)c[CreatureField.Levels + 2] > 0 || (sbyte)c[CreatureField.LevelsOld + 2] > 0 ||
                                           (sbyte)c[CreatureField.Levels + 3] > 0 || (sbyte)c[CreatureField.LevelsOld + 3] > 0 ||
                                           (sbyte)c[CreatureField.Levels + 4] > 0 || (sbyte)c[CreatureField.LevelsOld + 4] > 0;
                            if (warrior)
                            {
                                // the current exceptional byte (0x1C), not the permanent one the routine started from
                                candExc = (byte)(c[CreatureField.StrengthExceptional] + (cand - 0x12) * 10);
                                if (candExc > 100)
                                    candExc = 100;
                            }
                            cand = 0x12;
                        }
                    }
                    Better();
                }
                foreach (byte id in new byte[] { 0x92, 0x0C })
                    if (EffectHandlers.FindEffect(c, id) is { } n)
                    {
                        (cand, candExc) = EffectHandlers.StrengthFromCode(n[3]);
                        Better();
                    }
                if (fixedTo == 0xFF)
                {
                    c[CreatureField.Abilities + Str] = cur;
                    c[CreatureField.StrengthExceptional] = curExc;
                }
                else
                {
                    c[CreatureField.Abilities + Str] = fixedTo;
                    c[CreatureField.StrengthExceptional] = 0;
                }
                break;
            }
            case Con:
                RecalculateConstitution(c, cur, nameLevels, effects);
                break;
            case Int or Wis:
                if (EffectHandlers.FindEffect(c, 0x44) is not null && fixedTo > 7)
                    fixedTo = 3;
                c[CreatureField.Abilities + ability] = fixedTo == 0xFF ? cur : fixedTo;
                break;
            case Dex:
                c[CreatureField.Abilities + Dex] = fixedTo == 0xFF ? cur : fixedTo;
                break;
            case Cha:
                if (EffectHandlers.FindEffect(c, 0x0E) is { } f)
                    cur = (byte)(cur + f[3]);
                c[CreatureField.Abilities + Cha] = cur;
                break;
        }
    }

    /// <summary>
    /// 18d9's Constitution branch: the maximum HP (Curse 0x78) = rolled HP (0x12C) + the bonus :17be adds up over every
    /// class (old levels +0x111 whole; current levels +0x109 capped at DS:3EBB, above the level at the class change
    /// +0xE6), divided by the number of classes with a current level; the current HP (0x1A4) follow the change (down to
    /// 0). Then the Constitution byte, and effect 0x3E removed below 20 or added (60 minutes, 255, removal on) at 20 and
    /// above when missing. With no class level the program divides by zero (a run-time error; rule (b), a
    /// degenerate record): nothing changes here.
    /// </summary>
    private static void RecalculateConstitution(EclCharacter c, byte con, byte[]? nameLevels, EffectHandlers? effects)
    {
        if (ConstitutionHitPoints(c, con, nameLevels) is not { } acc)
            return;
        // The program sums in bytes (a maximum past 255 wraps); the engine's HP have no cap (wide-hp.md section 3).
        // The oracle tests (effects.HealWrapsAsProgram) keep the program's byte sums.
        if (effects?.HealWrapsAsProgram == true)
        {
            byte b0 = c[CreatureField.HpMax], a0 = (byte)(c[CreatureField.HpRolled] + acc);
            c[CreatureField.HpMax] = a0;
            if (a0 > b0)
                c[CreatureField.Hp] = (byte)(c[CreatureField.Hp] + (a0 - b0));
            if (a0 < b0)
                c[CreatureField.Hp] = c[CreatureField.Hp] > b0 - a0 ? (byte)(c[CreatureField.Hp] - (b0 - a0)) : (byte)0;
        }
        else
        {
            // By the difference between the two Constitutions, not rebuilt from the rolled HP: a multi-class character's
            // maximum was rounded at each level, so the program's rebuild changes it for good when a girdle is worn once
            // (original bug, fixed s235).
            int before = c.HpMax;
            int after = Math.Max(1, before + acc - (ConstitutionHitPoints(c, c[CreatureField.Abilities + Con], nameLevels) ?? acc));
            c.HpMax = after;
            if (after != before)
                c.Hp = Math.Max(0, c.Hp + (after - before));
        }
        c[CreatureField.Abilities + Con] = con;
        if (effects is null)
            return;
        if (con < 0x14)
            effects.RemoveEffect(c, 0x3E);
        else if (EffectHandlers.FindEffect(c, 0x3E) is null)
            EffectHandlers.AddEffect(c, 0x3E, 0x3C, 0xFF, true);
    }

    /// <summary>
    /// 18d9's Constitution hit points at <paramref name="con"/>: the bonus <c>:17be</c> adds up over every class (old
    /// levels +0x111 whole; current levels +0x109 capped at DS:3EBB, above the level at the class change +0xE6), a byte,
    /// divided by the number of classes with a current level (the maximum HP is the rolled HP 0x12C plus this). Null
    /// without the class table or with no class level (the program divides by zero there; rule (b), a degenerate record). The temple's fixed Raise
    /// Dead takes the difference between two Constitutions (<see cref="CotabVenues"/>).
    /// </summary>
    public static byte? ConstitutionHitPoints(EclCharacter c, byte con, byte[]? nameLevels)
    {
        if (nameLevels is not { Length: >= 8 })
            return null;
        byte acc = 0;
        int classes = 0;
        byte atChange = c[CreatureField.LevelAtChange];
        void Add(byte n, int cls)                                         // :17be
        {
            if (nameLevels[cls] <= n)
                n = (byte)(nameLevels[cls] - 1);
            if (cls == 4 && (atChange == 0 || c[CreatureField.LevelsOld + 4] == atChange))
                n++;
            if (cls is 2 or 3 or 4)
            {
                if (con is >= 0x0F and <= 0x13)
                    acc += (byte)((con - 0x0E) * n);
                else if (con == 0x14)
                    acc += (byte)(n * 5);
                else if (con is >= 0x15 and <= 0x17)
                    acc += (byte)(n * 6);
                else if (con is >= 0x18 and <= 0x19)
                    acc += (byte)(n * 7);
            }
            else if (con > 0x0F)
                acc += (byte)(n * 2);
            else if (con == 0x0F)
                acc += n;
        }
        for (int i = 0; i < 8; i++)
        {
            byte old = c[CreatureField.LevelsOld + i];
            if (old != 0)
                Add(old, i);
            byte n = c[CreatureField.Levels + i];
            if (n != 0)
                classes++;
            if (nameLevels[i] < n)
                n = nameLevels[i];
            if (n > atChange)
                Add((byte)(n - atChange), i);
        }
        return classes == 0 ? null : (byte)(acc / classes);
    }
}
