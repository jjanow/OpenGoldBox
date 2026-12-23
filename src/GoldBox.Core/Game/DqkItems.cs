using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The Dark Queen of Krynn v1.1's own item rules where they leave Pools of Darkness' (file offsets in DQK.EXE,
/// docs/re/dqk-party.md section 8): Ready's robe and kender refusals, the ring of wizardry, the vault's limit, scroll bundles, the
/// shops' stock and the random scroll. Items are Pools' 63-byte form.
/// </summary>
public static class DqkItems
{
    public const byte MageScroll = 0x27, Hoopak = 0x43, Arrow = 0x1E;

    /// <summary>The race word of a kender.</summary>
    public const int Kender = 5;

    /// <summary>Item effect 0x8C: the wearer turns to stone (0x0AF69).</summary>
    public const byte StatueSpell = 0x8C;

    /// <summary>The vault's places; a bundle takes one for itself and one for each scroll.</summary>
    public const int VaultPlaces = 50;

    private const int SlotMap = 0x0847, Slots = 0x0B96, SlotStride = 0x105, LearnLists = 0x16CE, LearnListSize = 90;

    /// <summary>
    /// 0x5E515's tests between the slot and the ammunition: a mage scroll (type 0x27) needs the robe of its byte +0x35 or a thief of
    /// 10 ("Thief Level Too Low" for a lower thief, "Wrong Magical Order" for others); the hoopak (0x43) is a kender's.
    /// </summary>
    public static ReadyRefusal Refusal(EclCharacter c, byte[] item)
    {
        var refusal = ReadyRefusal.None;
        if (item[PodItems.Type] == MageScroll && !DqkCamp.RobeReads(c, item) && c.PoolsRecord[FightSpells.PodLevels + 6] is < 10 and var thief)
            refusal = thief != 0 ? ReadyRefusal.ThiefLevel : ReadyRefusal.WrongOrder;
        if (item[PodItems.Type] == Hoopak && !IsKender(c))
            refusal = ReadyRefusal.KenderOnly;
        return refusal;
    }

    public static bool IsKender(EclCharacter c) => c.PoolsRecord[0xAD] == Kender;

    /// <summary>The class mask does not count for a kender's hoopak.</summary>
    public static bool AnyClass(EclCharacter c, byte[] item) => item[PodItems.Type] == Hoopak && IsKender(c);

    /// <summary>0x0AF69: a readied item with effect 0x8C keeps its wearer stone.</summary>
    public static bool Statue(EclCharacter c) => c.Items.Any(it => it[0x3D] == StatueSpell && it[PodItems.Readied] != 0);

    /// <summary>
    /// 0x5E2A7 case 1, the ring of wizardry: the mage's level 5 slots are twice the table's while it is on; taken off, the table's,
    /// and his level 5 mage spells beyond them are forgotten. A spell still being learned counts here (its number with bit 7 reads
    /// behind the program's table).
    /// </summary>
    public static void Wizardry(EclCharacter c, bool readied, Func<int, byte> ds)
    {
        PodRecordView r = c.Record;
        int level = Math.Clamp((int)PodRecalc.Level(r, 5), 1, 29), row = c[CreatureField.Robe] == DqkCamp.White ? 7 : 8;
        byte slots = ds(Slots + ds(SlotMap + row) * SlotStride + (level - 1) * 9 + 4);
        r[PodReady.MageFifth] = readied ? (byte)(slots * 2) : slots;
        if (readied)
            return;
        int count = 0;
        for (int k = 0; k < DqkCamp.MemorisedCount; k++)
        {
            int s = r[DqkCamp.Memorised + k] & 0x7F;
            if (s != 0 && ds(PodRecalc.Spells + s * 16) == DqkCamp.MageClass && ds(PodRecalc.Spells + s * 16 + 1) == 5 && ++count > slots)
                r[DqkCamp.Memorised + k] = 0;
        }
    }

    /// <summary>0x5D950: a readied item stays, a scroll with a spell marked to scribe asks first, and so does a bundle that holds one.</summary>
    public static PodItems.LetGo CanLetGo(EclCharacter c, byte[] item)
    {
        var first = PodItems.CanLetGo(item, DqkBundles.Readable(item));
        return first == PodItems.LetGo.Free && DqkBundles.Scrolls(c.Items, item).Any(s => PodItems.CanLetGo(s, true) == PodItems.LetGo.Asks)
            ? PodItems.LetGo.Asks : first;
    }

    /// <summary>0x5DAF1's vault test: the item (a bundle with its scrolls) still fits; <paramref name="stored"/> counts scrolls too.</summary>
    public static bool FitsVault(IReadOnlyList<byte[]> stored, EclCharacter c, byte[] item) =>
        stored.Count + DqkBundles.With(c.Items, item).Count <= VaultPlaces;

    /// <summary>The item with its scrolls as copies for another list, their links cleared.</summary>
    public static List<byte[]> Copies(IReadOnlyList<byte[]> items, byte[] item)
    {
        var copies = DqkBundles.With(items, item).Select(i => i.ToArray()).ToList();
        foreach (var c in copies)
            c.AsSpan(0x2A, 4).Clear();
        return copies;
    }

    /// <summary>0x4C434: half the value, times the amount except for a bundle; no price by the score for ammunition.</summary>
    public static ushort SellPrice(byte[] item)
    {
        int half = (item[PodItems.Value] | item[PodItems.Value + 1] << 8) >> 1;
        return unchecked((ushort)(item[PodItems.Count] > 1 && !DqkBundles.IsBundle(item) ? item[PodItems.Count] * half : half));
    }

    /// <summary>0x4361E, the nine stocks: what each shop puts out, 255 a random scroll.</summary>
    public static IReadOnlyList<byte> Stock(int set) => set switch
    {
        2 => [32, 33, 34, 35, 49, 223],
        3 => [36, 37, 38, 39, 40, 41, 42, 43],
        4 => [5, 9, 1, 11, 15, 20, 61, 86],
        5 => [22, 25, 1, 11, 15, 20, 59, 80],
        6 => [243, 244, 245, 246, 247],
        7 => [250, 250, 255, 255, 255],
        8 => [47, 208, 238, 240, 241],
        9 => [.. Stock(1), .. Stock(2), .. Stock(3)],
        _ => [.. Enumerable.Range(1, 31).Select(i => (byte)i)],
    };

    /// <summary>Whether the mages of robe 1 (White) or 2 (Red) learn a spell: learn list 1 or 2 of DS:16CE.</summary>
    public static bool Learns(int robe, int spell, Func<int, byte> ds)
    {
        for (int i = 0; i < LearnListSize; i++)
            if (ds(LearnLists + LearnListSize * robe + i) == spell)
                return true;
        return false;
    }

    /// <summary>
    /// 0x41D43, item 255 as a template: a White or Red mage scroll (1d2) with three spells, each 1d126 thrown until it is a mage spell
    /// of that robe. Mended: the program asks for the robe of the next spell in its table (docs/re/original-bugs.md); the learn lists say
    /// it here, and the level 1 spells, which its table gives to both robes, are for both.
    /// </summary>
    public static byte[] RandomScroll(Func<int, int> die, Func<int, byte> ds)
    {
        int robe = die(2);
        var t = new byte[17];
        // the template is an item's bytes +0x2E..+0x3E
        (t[0], t[1], t[2], t[3], t[4]) = (MageScroll, 0x66, 0x27, (byte)(0x8A - robe), 1);
        (t[7], t[9], t[12], t[13]) = (robe == DqkCamp.White ? DqkCamp.WhiteScroll : DqkCamp.RedScroll, 1, 3000 & 0xFF, 3000 >> 8);
        (int Class, int Level) Of(int s) => (ds(PodRecalc.Spells + s * 16), ds(PodRecalc.Spells + s * 16 + 1));
        bool Fits(int s) => Of(s) is (DqkCamp.MageClass, var level) && (level == 1 || Learns(robe, s, ds));
        for (int k = 0; k < 3; k++)
        {
            int spell = die(126);
            for (int tries = 0; tries < 10000 && !Fits(spell); tries++)
                spell = die(126);
            t[14 + k] = (byte)spell;
        }
        return t;
    }
}
