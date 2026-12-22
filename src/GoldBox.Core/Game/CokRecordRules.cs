using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Champions of Krynn v1.2's small record routines (docs/re/cok-rules.md "Record helpers"), checked against the program
/// under emulation (<c>tools/scripts/cok_record_oracle.py</c>, CokRecordRulesTests). The Dexterity pair is SotSB's
/// code (<see cref="SotsbRecalc.DexAc"/>, <see cref="SotsbRecalc.DexMissile"/>); the rest differ from Curse's ports in
/// a constant or a branch (CoK's human is race 6, Curse's 7; type 0x43 is throwable).
/// </summary>
public static class CokRecordRules
{
    /// <summary>The ITEMS type CoK's throw test accepts whatever its flags (<c>tpov_00e6:30bd</c>; Curse has no such
    /// branch).</summary>
    public const byte ThrowableType = 0x43;

    /// <summary><c>tpov_00e6:1276</c>: the AC adjustment of Dexterity rec 0x17 (SotSB's table).</summary>
    public static sbyte DexAc(byte dex) => SotsbRecalc.DexAc(dex);

    /// <summary><c>tpov_00e6:12f8</c>: the missile (and initiative) adjustment of Dexterity (SotSB's table).</summary>
    public static sbyte DexMissile(byte dex) => SotsbRecalc.DexMissile(dex);

    /// <summary><c>tpov_00e6:2666</c>: true when rec 0x18A is 0 (the side byte; Curse's opposite-side test).</summary>
    public static bool SideZero(KrynnRecord r) => r[CreatureField.Hostile] == 0;

    /// <summary><c>tpov_00e6:3043</c>: a weapon is readied (the pointer rec 0x147, <paramref name="weapon"/>) and its
    /// type's range (ITEMS +0x0C, DS:5892 + 16 × type) is 2 or more.</summary>
    public static bool HasRangedWeapon(byte[]? weapon, BaseItemTable items) =>
        weapon is not null && items[weapon[0x2E], BaseItemTable.Range] >= 2;

    /// <summary><c>tpov_00e6:30bd</c>: a ranged weapon (<see cref="HasRangedWeapon"/>) whose type flags (ITEMS +0x0E)
    /// hold 0x14, or whose type is 0x43 (CoK's extra branch).</summary>
    public static bool HasThrowableWeapon(byte[]? weapon, BaseItemTable items) =>
        HasRangedWeapon(weapon, items)
        && ((items[weapon![0x2E], BaseItemTable.Flags] & 0x14) == 0x14 || weapon[0x2E] == ThrowableType);

    /// <summary><c>tpov_00f7:0e4f</c> (current levels rec 0xF9, <paramref name="levels"/> = <see cref="Levels"/>) and <c>:0df3</c> (old
    /// levels 0x101): for a human (rec 0x5A = 6) the index of the first non-zero of the seven level bytes (0..7), 0x11
    /// when that byte is not above 0 (signed); 0x11 for the other races. Curse's <c>FightSpells.FirstClassCotab</c>
    /// with CoK's human.</summary>
    public static int FirstClass(KrynnRecord r, CreatureField levels)
    {
        if (r[CreatureField.Race] != 6)
            return 0x11;
        int k = 0;
        while (k < 7 && r[levels + k] == 0)
            k++;
        return (sbyte)r[levels + k] < 1 ? 0x11 : k;
    }

    /// <summary>Rec 0xF9: the current levels (<see cref="FirstClass"/>, <c>:0e4f</c>).</summary>
    public static readonly CreatureField Levels = CreatureField.Levels;

    /// <summary>Rec 0x101: the levels before the class change (<see cref="FirstClass"/>, <c>:0df3</c>).</summary>
    public static readonly CreatureField OldLevels = CreatureField.LevelsOld;
}
