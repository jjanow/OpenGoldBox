using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The Dark Queen of Krynn v1.1's own camp rules where they leave Pools of Darkness' (addresses are file offsets in DQK.EXE,
/// docs/re/dqk-party.md): which spells a member may cast, the slots left with the wisdom and intelligence limits, a cleric's
/// deity spells, the moons' additional spells, the sort of the memorised spells and the scroll lists by robe. Casting class 3 is
/// the deity spells, 4 the item powers. Pools' port calls in here for a Dark Queen member.
/// </summary>
public static class DqkCamp
{
    /// <summary>Pools' memorised offset 0x1E + i is her 0xCE + i; she has 137 of them.</summary>
    public const int Memorised = 0x1E, MemorisedCount = 137;

    public const int DeityClass = 3, MageClass = 2;

    /// <summary>Deity numbers the program tests: 4 gets three special spells, 6 none, the others one.</summary>
    public const int Mishakal = 4, Reorx = 6;

    public const int White = 1, Red = 2;

    /// <summary>The robe bits of a mage scroll's byte +0x35: 0x20 White, 0x10 Red.</summary>
    public const byte WhiteScroll = 0x20, RedScroll = 0x10;

    /// <summary>The global byte of moon k (1 Solinari, 2 Lunitari, 3 Nuitari) is <see cref="MoonGlobal"/> + k: the program's
    /// [B20F] + 0x1F9 + robe, whose first byte is number 1.</summary>
    public const int MoonGlobal = 0x1F8;

    private static readonly CreatureRef Robe = CreatureField.Robe, Deity = CreatureField.Deity;

    private static byte Level(EclCharacter c, int k) => FightSpells.PodClassLevel(c, k);

    /// <summary>
    /// 0x5A311(member, spell, scroll) by casting class: 0 and 3 Wisdom 9 and a cleric level, knight 6 or paladin 9; 1 Wisdom 9 and
    /// ranger 8; 2 Intelligence 9 and a mage level (a human in body armour not in a fight), ranger 9 or, from a scroll, thief 11; 4 never.
    /// </summary>
    public static bool CanCast(int castClass, EclCharacter c, bool scroll, bool inFight)
    {
        PodRecordView r = c.PoolsRecord;
        switch (castClass)
        {
            case 0:
            case DeityClass:
                return r[0x15] >= 9 && (Level(c, 0) != 0 || Level(c, 1) >= 6 || Level(c, 3) >= 9);
            case 1:
                return r[0x15] >= 9 && Level(c, 4) >= 8;
            case MageClass:
                if (r[0x13] <= 8)
                    return false;
                bool armour = r.Word(FightSpells.PodBodyArmour) != 0 || r.Word(FightSpells.PodBodyArmour + 2) != 0;
                return (Level(c, 5) != 0 && (!r.IsHuman || !armour || !inFight)) || Level(c, 4) > 8 || (scroll && Level(c, 6) > 10);
            default:
                return false;
        }
    }

    /// <summary>The seven deity spells the program counts (Pools' other ids in between are item powers of hers).</summary>
    public static bool IsDeitySpell(int id) => (id & 0x7F) is 0x39 or (>= 0x3B and <= 0x40);

    /// <summary>
    /// 0x44AD8(level, class, var count). Class 3: 3, 0 or 1 by the deity for a cleric, less each deity spell memorised or pending;
    /// others as Pools, then the limits: a mage's levels 7, 8 and 9 (and none above) need Intelligence 12, 14, 16, a cleric's 7 needs
    /// Wisdom 17 and 8 and more Wisdom 18. A deity count below 0 or of someone who is no cleric is 0 (the program's is a byte that
    /// wraps, and an unset local).
    /// </summary>
    public static int SlotsLeft(EclCharacter c, int cls, int level, Func<int, int> spellClass, Func<int, int> spellLevel, out int count)
    {
        PodRecordView r = c.PoolsRecord;
        count = 0;
        if (cls == DeityClass)
        {
            if (r[FightSpells.PodLevels] == 0)
                return 0;
            int left = c.Word(c.OffsetOf(Deity)) switch { Mishakal => 3, Reorx => 0, _ => 1 };
            for (int i = 0; i < MemorisedCount; i++)
                if (IsDeitySpell(r[Memorised + i]))
                    left--;
            return Math.Max(0, left);
        }
        for (int i = 0; i < MemorisedCount; i++)
        {
            int s = r[Memorised + i] & 0x7F;
            if (r[Memorised + i] != 0 && spellLevel(s) == level && spellClass(s) == cls)
                count++;
        }
        int slots = r[PodCampMagic.SlotBase + cls * 9 + level];
        return Closed(r, cls, level) ? 0 : Math.Max(0, slots - count);
    }

    private static bool Closed(PodRecordView r, int cls, int level)
    {
        int wisdom = r[0x15], intelligence = r[0x13];
        return cls switch
        {
            MageClass => (intelligence < 12 && level > 6) || (intelligence < 14 && level > 7) || (intelligence < 16 && level > 8)
                || (intelligence < 18 && level > 9),
            0 => (wisdom < 17 && level > 6) || (wisdom < 18 && level > 7),
            _ => false,
        };
    }

    /// <summary>
    /// 0x44EEB: a mage with a robe has one additional spell in his moon's phase 1 and two in phase 2, less the mage spells he has
    /// over the slots of each level; when they are more than the bonus it is 0.
    /// </summary>
    public static int MoonBonus(EclCharacter c, ReadOnlySpan<byte> globals, Func<int, int> spellClass, Func<int, int> spellLevel)
    {
        PodRecordView r = c.PoolsRecord;
        int robe = c[Robe];
        if (r[FightSpells.PodLevels + 5] == 0 || robe is 0 or > 3)
            return 0;
        int bonus = globals[MoonGlobal + robe] is 1 or 2 ? globals[MoonGlobal + robe] : 0;
        for (int level = 1; level <= 9; level++)
        {
            SlotsLeft(c, MageClass, level, spellClass, spellLevel, out int count);
            bonus = Math.Max(0, bonus - Math.Max(0, count - r[PodCampMagic.SlotBase + MageClass * 9 + level]));
        }
        return bonus;
    }

    /// <summary>
    /// The level a spell counts with while it is prepared (0x442C1, 0x065FB): the table's, and for the deity spells, which have none
    /// there, 0x06CC9's: 4 for 0x39, 2 for 0x3B, 3 for 0x3D, else 1.
    /// </summary>
    public static int PreparedLevel(int spell, int tableLevel) =>
        tableLevel != 0 ? tableLevel : spell switch { 0x39 => 4, 0x3B => 2, 0x3D => 3, _ => 1 };

    /// <summary>The deity spells' line of the slot page: any cleric but one of deity 6.</summary>
    public static bool HasDeitySpells(EclCharacter c) =>
        c.PoolsRecord[FightSpells.PodLevels] != 0 && c.Word(c.OffsetOf(Deity)) != Reorx;

    /// <summary>0x45314: ascending by spell, the empty places last (Pools leaves them first).</summary>
    public static void SortMemorised(EclCharacter c)
    {
        PodRecordView r = c.Record;
        for (int i = 0; i < MemorisedCount - 1; i++)
            for (int j = i + 1; j < MemorisedCount; j++)
            {
                byte a = r[Memorised + i], b = r[Memorised + j];
                if (a == 0 || (b != 0 && (b & 0x7F) < (a & 0x7F)))
                    (r[Memorised + i], r[Memorised + j]) = (b, a);
            }
    }

    /// <summary>0x5AD2A's robe test: a White mage reads scrolls with bit 0x20, a Red one those with 0x10, nobody else any.</summary>
    public static bool RobeReads(EclCharacter c, byte[] item) =>
        c[Robe] == White && (item[0x35] & WhiteScroll) != 0 || c[Robe] == Red && (item[0x35] & RedScroll) != 0;

    /// <summary>
    /// The scroll lists: 3 what can be scribed and 6 what is marked over the member's items (0x5AD2A), 2 the scroll
    /// <paramref name="one"/>, 7 the scrolls of the bundle <paramref name="one"/>. 0x5ABAB per scroll: cleric scrolls (item class 12)
    /// not in 3 and 6; read magic (effect 0x10), or a cleric on a cleric scroll, identifies it; then each spell the member may cast
    /// from a scroll (<paramref name="inFight"/>: a human mage in body armour may not, 0x5A311 in mode 5).
    /// </summary>
    public static List<CampSpellRow> Scrolls(int mode, EclCharacter c, byte[]? one, Func<int, int> spellClass, Func<int, int> spellLevel,
        Func<int, int> itemClass, Func<EclCharacter, byte, bool> hasEffect, bool inFight = false)
    {
        var rows = new List<CampSpellRow>();
        int last = 0;
        void Read(byte[] it, bool typed, bool pending)
        {
            bool cleric = itemClass(it[PodScrollLists.Type]) == 12;
            if (typed && cleric)
                return;
            if (hasEffect(c, 0x10) || (cleric && Level(c, 0) != 0))
                it[PodScrollLists.Hidden] &= 0xF8;
            if ((it[PodScrollLists.Hidden] & 7) != 0)
                return;
            for (int k = 0; k < 3; k++)
            {
                byte b = it[PodCampMagic.ScrollBytes + k];
                if ((pending ? b <= 0x80 : b == 0) || !CanCast(spellClass(b & 0x7F), c, scroll: true, inFight))
                    continue;
                int level = spellLevel(b & 0x7F);
                rows.Add(new CampSpellRow(b & 0x7F, b > 0x7F, it, level != last ? level : null));
                last = level;
            }
        }
        switch (mode)
        {
            case 2 when one is not null:
                Read(one, false, false);
                break;
            case 7 when one is not null:
                foreach (var it in DqkBundles.Scrolls(c.Items, one))
                    Read(it, false, false);
                break;
            case 3:
            case 6:
                foreach (var top in DqkBundles.Top(c.Items).ToList())
                    if (DqkBundles.Readable(top) && RobeReads(c, top))
                        foreach (var it in DqkBundles.IsBundle(top) ? DqkBundles.Scrolls(c.Items, top) : [top])
                            Read(it, true, mode == 6);
                break;
        }
        return rows;
    }

    /// <summary>0x5ED25: power 0x40 does nothing under water (0 here).</summary>
    public static byte PowerSpell(byte power, bool underWater) => underWater && power == 0x40 ? (byte)0 : PowerSpell(power);

    /// <summary>0x5ED25: the item powers whose numbers are deity spells or empty places of hers are cast as 127 to 137.</summary>
    public static byte PowerSpell(byte power) => power switch
    {
        57 => 127,
        >= 59 and <= 65 => (byte)(power + 69),
        95 => 135,
        97 => 136,
        99 => 137,
        _ => power,
    };
}

/// <summary>
/// The Dark Queen's scroll bundles (item type 0x49). The program hangs a bundle's scrolls off it; here, as in her saved games read by
/// DqkSave, they stand right behind it in the list, as many as its amount says. Without a bundle every list is its own.
/// </summary>
public static class DqkBundles
{
    public const byte Type = 0x49;

    private const int Amount = PodItems.Count, Weight = 0x37, Words = 0x2F;

    public static bool IsBundle(byte[]? item) => item is not null && item[PodItems.Type] == Type;

    /// <summary>0x59AB7: a mage scroll, a cleric scroll or a bundle.</summary>
    public static bool Readable(byte[]? item) => item is not null && item[PodItems.Type] is 0x27 or 0x28 or Type;

    /// <summary>The items that stand for themselves: the program's list.</summary>
    public static IEnumerable<byte[]> Top(IReadOnlyList<byte[]> items)
    {
        for (int i = 0; i < items.Count; i++)
        {
            yield return items[i];
            if (IsBundle(items[i]))
                i += items[i][Amount];
        }
    }

    /// <summary>The scrolls of <paramref name="bundle"/>.</summary>
    public static List<byte[]> Scrolls(IReadOnlyList<byte[]> items, byte[] bundle)
    {
        var found = new List<byte[]>();
        if (!IsBundle(bundle) || IndexOf(items, bundle) is not (>= 0 and var at))
            return found;
        for (int i = at + 1; i < items.Count && found.Count < bundle[Amount]; i++)
            found.Add(items[i]);
        return found;
    }

    /// <summary>The item with what hangs off it.</summary>
    public static List<byte[]> With(IReadOnlyList<byte[]> items, byte[] item) => [item, .. Scrolls(items, item)];

    /// <summary>0x0AFB2 with a bundle's scrolls: the item and what hangs off it leave the list.</summary>
    public static void Remove(List<byte[]> items, byte[] item)
    {
        int count = With(items, item).Count;
        if (IndexOf(items, item) is >= 0 and var at)
            items.RemoveRange(at, count);
    }

    /// <summary>The same for a member of any game on Pools' screens (a bundle is the Dark Queen's alone).</summary>
    public static void Remove(EclCharacter c, byte[] item)
    {
        if (c.PoolsRecord.IsDqk)
            Remove(c.Items, item);
        else
            c.Items.Remove(item);
    }

    /// <summary>The items a page or a script goes through: all of them but the scrolls in a Dark Queen's bundle.</summary>
    public static List<byte[]> Listed(EclCharacter c) => c.PoolsRecord.IsDqk ? [.. Top(c.Items)] : [.. c.Items];

    /// <summary>
    /// 0x59AEE on a scroll of a bundle: the first scroll with the spell loses it; one whose last spell that was leaves the bundle,
    /// and a bundle of one becomes that scroll.
    /// </summary>
    public static void Spend(List<byte[]> items, byte[] bundle, int spell)
    {
        foreach (var scroll in Scrolls(items, bundle))
        {
            int at = -1;
            for (int k = 0; k < 3; k++)
                if ((scroll[PodCampMagic.ScrollBytes + k] & 0x7F) == spell)
                    at = PodCampMagic.ScrollBytes + k;
            if (at < 0)
                continue;
            scroll[at] = 0;
            if (--scroll[Words] >= 100)
                return;
            Remove(items, scroll);
            bundle[Amount]--;
            if (bundle[Amount] == 1)
                Unwrap(items, bundle);
            return;
        }
    }

    /// <summary>A scribed or cast spell leaves the scroll it was read from, in a bundle or not (<see cref="PodScrolls.Spend"/>).</summary>
    public static void SpendIn(EclCharacter c, byte[] scroll, int spell)
    {
        var bundle = c.PoolsRecord.IsDqk ? c.Items.FirstOrDefault(b => IsBundle(b) && IndexOf(Scrolls(c.Items, b), scroll) >= 0) : null;
        PodScrolls.Spend(c, scroll, spell);
        if (bundle is not null && IndexOf(c.Items, scroll) < 0 && --bundle[Amount] == 1)
            Unwrap(c.Items, bundle);
    }

    private static int IndexOf(IReadOnlyList<byte[]> items, byte[] item)
    {
        for (int i = 0; i < items.Count; i++)
            if (ReferenceEquals(items[i], item))
                return i;
        return -1;
    }

    private static void Unwrap(List<byte[]> items, byte[] bundle)
    {
        if (IndexOf(items, bundle) is >= 0 and var at)
            items.RemoveAt(at);
    }

    private static int Value(byte[] item) => item[PodItems.Value] | item[PodItems.Value + 1] << 8;

    private static byte[] Bundle(byte[] like, List<byte[]> scrolls)
    {
        var b = like.ToArray();
        b[Amount] = b[Words + 1] = b[Weight] = (byte)scrolls.Count;
        b[Weight + 1] = 0;
        int value = scrolls.Sum(Value);
        (b[PodItems.Value], b[PodItems.Value + 1]) = ((byte)value, (byte)(value >> 8));
        return b;
    }

    /// <summary>
    /// 0x5E8C3: half the amount goes to a new item behind this one, not readied. A bundle's scrolls are dealt out, the first half to the new
    /// one, and a part of one is that scroll by itself. False: an amount below 2.
    /// </summary>
    public static bool Halve(List<byte[]> items, byte[] item)
    {
        int half = item[Amount] / 2;
        if (half == 0 || IndexOf(items, item) is not (>= 0 and var at))
            return false;
        if (!IsBundle(item))
        {
            var copy = item.ToArray();
            copy[Amount] = (byte)half;
            copy[PodItems.Readied] = 0;
            item[Amount] -= (byte)half;
            items.Insert(at + 1, copy);
            return true;
        }
        var scrolls = Scrolls(items, item);
        items.RemoveRange(at, scrolls.Count + 1);
        half = Math.Min(half, scrolls.Count);
        List<byte[]> first = scrolls[..half], rest = scrolls[half..], put = [];
        foreach (var part in new[] { rest, first })
        {
            int top = put.Count;
            if (part.Count > 1)
                put.Add(Bundle(item, part));
            put.AddRange(part);
            if (part == first)
                put[top][PodItems.Readied] = 0;
        }
        items.InsertRange(at, put);
        return true;
    }
}
