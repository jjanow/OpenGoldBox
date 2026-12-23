using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Champions of Krynn v1.2's ability recalculation <c>tpov_00db:1743(ability, creature)</c> with its nested helpers
/// <c>:15db</c> (keep the better Strength), <c>:1543</c> (a Strength code, <see cref="EffectHandlers.StrengthFromCode"/>)
/// and <c>:1628</c> (Constitution's hit points per class level): SotSB's <c>tpov_0145:16c0</c>
/// (<see cref="SotsbAbilities"/>) on CoK's 409-byte record, with these differences (docs/re/cok-items.md section 10):
/// effect 0x71 gives the Strength of its code (as 0x26 and 0x0C do); Intelligence and Wisdom (1, 2) are worked out
/// and never written in the program (it has no store for them, so the item bonuses of kinds 8, 0x0C and 0x0D to those
/// two do nothing): an original bug, fixed here (they are stored as Dexterity is; docs/re/original-bugs.md, CoK
/// ability recount), the program's way under <c>asProgram</c> (the oracle test); Constitution walks eight classes with the table DS:3903 and
/// counts classes 2, 4 and 7 as warriors (Strength's exceptional rule reads the same three); its sum starts at 0 and
/// effect 0x3E is added only when missing (SotSB's two bugs are not in CoK).
/// Called by the item handler <c>tpov_0065:3888</c>'s kinds (<see cref="CokItemCalls"/>) and the temple
/// (<see cref="CokTemple"/>). Oracle: tools/scripts/cok_effects_oracle.py.
/// </summary>
public static class CokAbilities
{
    private const int Str = 0, Int = 1, Wis = 2, Dex = 3, Con = 4, Cha = 5;

    /// <summary>DS:3903, 8 bytes by class: the level from which the class gains no more Constitution hit points.</summary>
    public const int ClassLevelsDs = 0x3903, ClassLevelsLength = 8;

    /// <summary>The class table from the program's data segment (<see cref="KrynnTables.DiceCap"/>); null when too short.</summary>
    public static byte[]? ClassLevels(ReadOnlySpan<byte> ds, KrynnTables? tables = null)
    {
        int at = (tables ?? KrynnTables.Cok).DiceCap;
        return ds.Length >= at + ClassLevelsLength ? ds.Slice(at, ClassLevelsLength).ToArray() : null;
    }

    /// <summary>The classes whose levels make a warrior for Strength and take the larger Constitution bonus.</summary>
    private static bool Warrior(int cls, bool dkk) => cls is 2 or 4 or 7 || dkk && cls == 3;

    /// <summary>DKoK's <c>tpov_00c5:16d8</c>: the same routine, but the paladin is a warrior too and old levels count
    /// nowhere (docs/re/dkk-effects.md).</summary>
    private static bool IsDkk(EclCharacter c) => c.Layout == CreatureLayout.Dkk;

    /// <summary>
    /// <c>tpov_00db:1743</c>. <paramref name="classLevels"/> is the program's table DS:3903 (by class), which only the
    /// Constitution branch reads; without it (a module imported without the table) that branch does nothing (rule
    /// (b)). <paramref name="effects"/> adds and removes the Constitution branch's effect 0x3E (null: not touched).
    /// Abilities past 5 change nothing (the routine has no branch for them). <paramref name="asProgram"/> keeps the
    /// program's way (the oracle test): Intelligence and Wisdom not stored, hit points as record bytes that wrap past 255.
    /// </summary>
    public static void Recalculate(int ability, EclCharacter c, byte[]? classLevels = null, EffectHandlers? effects = null,
        bool asProgram = false)
    {
        if (ability is < 0 or > 5)
            return;
        bool dkk = c.Layout == CreatureLayout.Dkk;                         // tpov_00c5:16d8: no second class
        byte cur = c[CreatureField.AbilitiesPermanent + ability];          // bp-1
        byte cand = 0, candExc = 0;                                        // bp-2, bp-4
        byte curExc = c[CreatureField.StrengthExceptionalPermanent];       // bp-3
        byte fixedTo = 0xFF;                                               // bp-0x11

        void Better()                                                      // :15db
        {
            if (cand > cur || (cand == 0x12 && candExc > curExc))
            {
                cur = cand;
                curExc = candExc;
            }
        }

        void FromCode(byte[] node) => (cand, candExc) = EffectHandlers.StrengthFromCode(node[3]); // :1543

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
                    if (kind == 3)
                    {
                        cand = 0x12;
                        candExc = 100;
                    }
                    else if (kind == 5)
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
                    Better(); // after every readied magic item, with the last candidate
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
                    FromCode(s26);
                    if (cur < 0x13 && curExc < 100)
                    {
                        cand = (byte)(cand + cur);
                        if (cand > 0x12)
                        {
                            bool warrior = false;
                            for (int k = 0; k < ClassLevelsLength; k++)
                                if (Warrior(k, IsDkk(c)) && ((sbyte)c[CreatureField.Levels + k] > 0 || !IsDkk(c) && (sbyte)c[CreatureField.LevelsOld + k] > 0))
                                    warrior = true;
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
                if (EffectHandlers.FindEffect(c, 0x71) is { } s71)
                {
                    FromCode(s71);
                    Better();
                }
                if (EffectHandlers.FindEffect(c, 0x0C) is { } s0c)
                {
                    FromCode(s0c);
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
                RecalculateConstitution(c, cur, classLevels, effects, asProgram || effects?.HealWrapsAsProgram == true);
                break;
            case Int or Wis:
                // The program works these out and never stores them (original bug); stored as Dexterity is.
                if (!asProgram)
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
    /// 1743's Constitution branch: the maximum HP (0x62) = rolled HP (0x11B) + <see cref="ConstitutionHitPoints"/>; the
    /// current HP (0x197) follow the change (down to 0). The program keeps both in record bytes, so a sum past 255
    /// wraps there (<c>asProgram</c>); otherwise they are the int HP (<see cref="EclCharacter.HpMax"/>, no cap). Then the Constitution byte, and effect 0x3E removed below 20 or added (60 minutes, 255, removal on) at 20
    /// and above when missing. With no class level the program divides by zero (a run-time error; rule (b), a
    /// degenerate record): nothing changes here.
    /// </summary>
    private static void RecalculateConstitution(EclCharacter c, byte con, byte[]? classLevels, EffectHandlers? effects,
        bool asProgram)
    {
        if (ConstitutionHitPoints(c, con, classLevels, asProgram) is not { } acc)
            return;
        if (asProgram)
        {
            byte before = c[CreatureField.HpMax];
            byte after = (byte)(c[CreatureField.HpRolled] + acc);
            c[CreatureField.HpMax] = after;
            if (after > before)
                c[CreatureField.Hp] = (byte)(c[CreatureField.Hp] + (after - before));
            if (after < before)
                c[CreatureField.Hp] = c[CreatureField.Hp] > before - after ? (byte)(c[CreatureField.Hp] - (before - after)) : (byte)0;
        }
        else
        {
            // By the difference between the two Constitutions, not rebuilt from the rolled HP: a multi-class character's
            // maximum was rounded at each level, so the program's rebuild changes it for good when a girdle is worn once
            // (original bug, fixed s235).
            int before = c.HpMax;
            int after = Math.Max(1, before + acc - (ConstitutionHitPoints(c, c[CreatureField.Abilities + Con], classLevels) ?? acc));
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
    /// 1743's Constitution hit points at <paramref name="con"/>: the bonus <c>:1628</c> adds up (a byte from 0) over the
    /// eight classes (old levels +0x101 whole; current levels +0xF9 capped at DS:3903, above the level at the class
    /// change +0xD7), divided by the number of classes with a current level. Per level: classes 2, 4, 7 take Con − 14
    /// at 15..19, 5 at 20, 6 at 21..23, 7 at 24..25 (nothing above); the others 2 above 15, 1 at 15. A count reaching
    /// DS:3903 counts DS:3903 − 1; class 4 takes one more when no class change was made or its old level is the level
    /// at the change. Null without the class table or with no class level (the program divides by zero there). The
    /// temple's fixed Raise Dead takes the difference between two Constitutions (<see cref="CokTemple"/>). The program
    /// sums in a byte (<paramref name="asProgram"/>); otherwise the sum is an int (no wrap).
    /// </summary>
    public static int? ConstitutionHitPoints(EclCharacter c, byte con, byte[]? classLevels, bool asProgram = false)
    {
        if (classLevels is not { Length: >= ClassLevelsLength })
            return null;
        int acc = 0;
        int classes = 0;
        bool dkk = IsDkk(c);
        byte atChange = dkk ? (byte)0 : new KrynnRecord(c.Record).OrZero(CreatureField.LevelAtChange);

        void Add(byte n, int cls)                                         // :1628
        {
            if (classLevels[cls] <= n)
                n = (byte)(classLevels[cls] - 1);
            if (cls == 4 && (atChange == 0 || c[CreatureField.LevelsOld + 4] == atChange))
                n++;
            if (Warrior(cls, dkk))
            {
                if (con is >= 0x0F and <= 0x13)
                    acc += (con - 0x0E) * n;
                else if (con == 0x14)
                    acc += n * 5;
                else if (con is >= 0x15 and <= 0x17)
                    acc += n * 6;
                else if (con is >= 0x18 and <= 0x19)
                    acc += n * 7;
            }
            else if (con > 0x0F)
                acc += n * 2;
            else if (con == 0x0F)
                acc += n;
            if (asProgram)
                acc &= 0xFF; // the program's byte sum
        }

        for (int i = 0; i < ClassLevelsLength; i++)
        {
            byte old = c[CreatureField.LevelsOld + i];
            if (old != 0 && !dkk)
                Add(old, i);
            byte n = c[CreatureField.Levels + i];
            if (n != 0)
                classes++;
            if (classLevels[i] < n)
                n = classLevels[i];
            if (n > atChange)
                Add((byte)(n - atChange), i);
        }
        return classes == 0 ? null : acc / classes;
    }
}
