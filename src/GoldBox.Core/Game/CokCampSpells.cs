using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Champions of Krynn v1.2's Memorize rules (unit <c>tpov_009a</c>, docs/re/cok-camp.md): the slots left per class and
/// level, the moons' additional spells and the marking test. CoK's spell classes in the spell table (DS:31B3, field 0)
/// and the slot bytes record[0x11B + 5·class + level]: 0 cleric (0x11C), 1 druid (0x121), 2 a cleric's special spells
/// (no slot bytes, a count by deity), 3 magic-user (0x12B). Everything else Memorize does is Curse's port
/// (<see cref="CampSpells"/>) on the CoK layout.
/// </summary>
public sealed class CokCampSpells(SpellTable table)
{
    /// <summary>The first slot byte less 1 (record 0x11B + 5·class + level).</summary>
    public const int SlotBase = 0x11B;

    /// <summary>A cleric's special spells (no slot bytes: <see cref="SlotsLeft"/>'s count by deity).</summary>
    public const int SpecialClass = 2;

    /// <summary>The magic-user class, the one the moons give bonus spells to.</summary>
    public const int MageClass = 3;

    /// <summary>The cleric level byte and the deity byte (<c>docs/re/cok-records.md</c>: 4 Mishakal, 6 Reorx) the class-2 count reads.</summary>
    public const int ClericLevelOffset = 0xF9, DeityOffset = 0x5D;

    public SpellTable Table { get; } = table;

    private static int Slots(EclCharacter c) => c.Layout?.Count(CreatureField.SpellsMemorised) ?? 58;

    /// <summary>
    /// <c>tpov_009a:0700</c>(level, class, var count): the spells of a class still free at a level. Class 2 (a cleric's special spells):
    /// 3 for Mishakal (4), 0 for Reorx (6), else 1, when the cleric level (signed) is above 0, less one for every memorised or
    /// pending spell 101..107 (any level); <paramref name="count"/> is not written. Other classes: <paramref name="count"/>
    /// := the memorised or pending spells of that class and level, the answer the slot byte less that count, never below
    /// 0 (the count is capped at the slot byte). A byte, like the program's AL.
    /// </summary>
    /// <returns>Null for class 2 with no cleric level: the program starts from an unset local, and no caller asks
    /// for it.</returns>
    public byte? SlotsLeft(EclCharacter c, int cls, int level, out byte? count)
    {
        count = null;
        int n = Slots(c), first = c.OffsetOf(CreatureField.SpellsMemorised);
        if (cls == SpecialClass)
        {
            if ((sbyte)c[ClericLevelOffset] <= 0)
                return null;
            byte v = c[DeityOffset] switch { 4 => 3, 6 => 0, _ => 1 };
            for (int i = 0; i < n; i++)
            {
                int s = c[first + i] & 0x7F;
                if (s > 100 && s < 0x6C)
                    v--;
            }
            return v;
        }
        byte k = 0;
        for (int i = 0; i < n; i++)
        {
            byte s = c[first + i];
            if (s != 0 && Table[s & 0x7F].Level == level && Table[s & 0x7F].CastClass == cls)
                k++;
        }
        count = k;
        byte slot = c[SlotBase + 5 * (sbyte)cls + (sbyte)level];
        if (slot < k)
            k = slot;
        return (byte)(slot - k);
    }

    /// <summary>
    /// The moons' additional spells (DS:7144, set by <c>tpov_009a:0b24</c> from <c>:0cbb</c>): for a magic-user with a
    /// robe, <see cref="CokMoons.SpellBonus"/> of its moon's phase; then for levels 1..5 every magic-user spell memorised
    /// or pending above the slot byte (record 0x12A + level) is taken from it, and when a level needs more than is left
    /// the bonus is 0 (all of it gone, not only the part used). Bonus spells may be of any level.
    /// </summary>
    public int MoonBonus(EclCharacter c, EclMemory memory)
    {
        if (CokMoons.MoonOf(c) is not { } robe)
            return 0;
        int bonus = CokMoons.SpellBonus(CokMoons.Phase(memory, robe));
        if (bonus == 0)
            return 0;
        for (int level = 1; level <= 5; level++)
        {
            byte slot = c[SlotBase + 5 * MageClass + level];
            SlotsLeft(c, MageClass, level, out byte? count);
            if (slot < count)
            {
                int over = count.Value - slot;
                bonus = bonus < over ? 0 : bonus - over;
            }
        }
        return bonus;
    }

    /// <summary>
    /// <c>tpov_009a:0b24</c>'s answer: whether the Memorize screen has anything to show (Memorize refuses with its
    /// message otherwise, <c>:1098</c>): the special spells' row when the cleric level is above 0 and the deity is not Reorx (6), a slot
    /// byte of class 0, 1 or 3 at levels 1..5, or a moon bonus.
    /// </summary>
    public bool HasSlots(EclCharacter c, EclMemory memory)
    {
        if ((sbyte)c[ClericLevelOffset] > 0 && c[DeityOffset] != 6)
            return true;
        foreach (int cls in (int[])[0, 1, MageClass])
            for (int level = 1; level <= 5; level++)
                if (c[SlotBase + 5 * cls + level] != 0)
                    return true;
        return MoonBonus(c, memory) != 0;
    }

    /// <summary><c>tpov_009a:1098</c>'s test before a spell goes pending: a slot left for its class and level, or a
    /// magic-user spell while a moon bonus is left.</summary>
    public bool CanMark(EclCharacter c, EclMemory memory, int spell)
    {
        var t = Table[spell];
        return SlotsLeft(c, t.CastClass, t.Level, out _) is not (null or 0)
            || (t.CastClass == MageClass && MoonBonus(c, memory) != 0);
    }

    /// <summary>
    /// <c>tpov_009a:1098</c>'s mark: when <see cref="CanMark"/>, the spell + 0x80 goes into the first empty byte from
    /// record 0x1E (the walk is not bounded), then the slots are sorted (<c>:0fb2</c>, read s228: Curse's
    /// <see cref="CampSpells.Sort"/> on the 58 slots).
    /// </summary>
    public bool MarkMemorise(EclCharacter c, EclMemory memory, int spell)
    {
        if (!CanMark(c, memory, spell))
            return false;
        int off = c.OffsetOf(CreatureField.SpellsMemorised);
        while (off < c.Record.Length && c[off] != 0)
            off++;
        if (off >= c.Record.Length)
            return false;
        c[off] = (byte)(spell + 0x80);
        CampSpells.Sort(c);
        return true;
    }
}
