using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's camp spell bookkeeping (the camp unit tpov_006b, GAME.OVR 0xDCC8; docs/re/pod-camp.md
/// "Magic"): preparation time, Memorize's No, the scroll marks, the slots left, the slot sort and the rest for
/// preparation. The spell table comes as two lookups: the class list byte DS:651A + 16 · id and the level byte
/// DS:651B + 16 · id. PoD's record: memorised bytes 0x1E..0xAA (141), preparation hours 0xAB, in play 0x1EE, the spell
/// slots 0x17C + 9 · class + level (cleric 0x17D, druid 0x186, magic-user 0x18F), item scroll bytes 0x3C..0x3E.
/// </summary>
public sealed class PodCampMagic(Func<int, int> spellClass, Func<int, int> spellLevel)
{
    public Func<int, int> SpellClass { get; } = spellClass;
    public Func<int, int> SpellLevel { get; } = spellLevel;

    /// <summary>PoD <c>tpov_00bb:6c36</c>(item): a readable item (scroll).</summary>
    public Func<byte[], bool> Readable { get; init; } = _ => false;

    public const int MemorisedBase = 0x1E, MemorisedLast = 0x8C, PrepHours = 0xAB, InPlay = 0x1EE, SlotBase = 0x17C,
        ScrollBytes = 0x3C;

    /// <summary>
    /// PoD <c>tpov_006b:0000</c>(member): the memorised bytes above 0x7F count only when record 0x1EE (in play) is set:
    /// their levels summed (a byte) and the highest kept; the readable items' scroll bytes above 0x7F the same (bytes
    /// added mod 256; Dark Queen adds words and gives the deity spells a level, <see cref="DqkCamp.PreparedLevel"/>). Preparation hours (record 0xAB) := 6 when either highest level is above 2, else 4 when either sum
    /// is above 0, else 0. Returns hours · 60 + 15 · the memorised sum + 15 · the scroll sum (minutes).
    /// </summary>
    public int PrepMinutes(EclCharacter c)
    {
        byte hiMem = 0, hiScroll = 0;
        int sumMem = 0, sumScroll = 0;
        PodRecordView r = c.Record;
        for (int i = 0; i <= MemorisedLast; i++)
        {
            byte s = r[MemorisedBase + i];
            if (s > 0x7F && r[InPlay] != 0)
            {
                byte l = (byte)SpellLevel(s & 0x7F);
                if (r.IsDqk)
                    l = (byte)DqkCamp.PreparedLevel(s & 0x7F, l);
                if (l > hiMem)
                    hiMem = l;
                sumMem += l;
            }
        }
        foreach (var it in c.Items)
        {
            if (!Readable(it))
                continue;
            for (int k = 0; k < 3; k++)
            {
                byte b = it[ScrollBytes + k];
                if (b <= 0x7F)
                    continue;
                byte l = (byte)SpellLevel(b & 0x7F);
                if (l > hiScroll)
                    hiScroll = l;
                sumScroll += l;
            }
        }
        if (!r.IsDqk) // Pools adds in a byte; Dark Queen's 0x442C1 in a word
            (sumMem, sumScroll) = ((byte)sumMem, (byte)sumScroll);
        byte hours = 0;
        if (sumMem != 0 || sumScroll != 0)
            hours = 4;
        if (hiMem > 2 || hiScroll > 2)
            hours = 6;
        r[PrepHours] = hours;
        return (ushort)(hours * 60 + sumMem * 15 + sumScroll * 15);
    }

    /// <summary>PoD <c>tpov_006b:0165</c>(member): every pending memorised byte (above 0x7F) := 0 and the preparation hours := 0.</summary>
    public static void ClearPending(EclCharacter c)
    {
        PodRecordView r = c.Record;
        for (int i = 0; i <= MemorisedLast; i++)
            if (r[MemorisedBase + i] > 0x7F)
                r[MemorisedBase + i] = 0;
        r[PrepHours] = 0;
    }

    /// <summary>PoD <c>tpov_006b:01a9</c>(member): bit 7 cleared on the three scroll bytes of every readable item.</summary>
    public void ClearScrollMarks(EclCharacter c)
    {
        foreach (var it in c.Items)
            if (Readable(it))
                for (int k = 0; k < 3; k++)
                    it[ScrollBytes + k] &= 0x7F;
    }

    /// <summary>
    /// PoD <c>tpov_006b:025f</c>(var count, class, level) on the current character: count := the memorised bytes that
    /// are not 0 whose spell has that level and class (pending ones too); returns the slots (record 0x17C + 9 · class +
    /// level) less the count, the count capped at the slots.
    /// </summary>
    public int SlotsLeft(EclCharacter c, int cls, int level, out int count)
    {
        PodRecordView r = c.Record;
        if (r.IsDqk)
            return DqkCamp.SlotsLeft(c, cls, level, SpellClass, SpellLevel, out count);
        byte n = 0;
        for (int i = 0; i <= MemorisedLast; i++)
        {
            byte s = r[MemorisedBase + i];
            if (s != 0 && SpellLevel(s & 0x7F) == level && SpellClass(s & 0x7F) == cls)
                n++;
        }
        count = n;
        byte slots = r[SlotBase + (sbyte)cls * 9 + level];
        if (n > slots)
            n = slots;
        return slots - n;
    }

    /// <summary>
    /// PoD <c>tpov_006b:086a</c> on the current character: the memorised bytes sorted by spell id (bit 7 ignored): for
    /// i = 0..0x8B, each j = i..0x8C with a smaller id than position i swaps with it (an exchange sort; equal ids keep
    /// their order of arrival).
    /// </summary>
    public static void SortMemorised(EclCharacter c)
    {
        PodRecordView r = c.Record;
        if (r.IsDqk)
        {
            DqkCamp.SortMemorised(c);
            return;
        }
        for (int i = 0; i <= 0x8B; i++)
            for (int j = i; j <= MemorisedLast; j++)
                if ((r[MemorisedBase + j] & 0x7F) < (r[MemorisedBase + i] & 0x7F))
                    (r[MemorisedBase + i], r[MemorisedBase + j]) = (r[MemorisedBase + j], r[MemorisedBase + i]);
    }

    /// <summary>
    /// PoD <c>tpov_006b:07c0</c>(var interrupted): the longest preparation (<see cref="PrepMinutes"/> over the party,
    /// which also sets each member's hours) becomes the rest time: hours = m div 60, ten minutes = (m mod 60) div 10,
    /// minutes = m mod 10 (the other words as they were); the rest with display (<see cref="PodCampRest.Run"/>); the
    /// rest time cleared (14 bytes) and the screen redrawn (<c>tpov_00ec:301c</c>, the caller's). Returns interrupted.
    /// </summary>
    public bool RestForPreparation(PodCampRest rest, ICampRestUi ui)
    {
        int most = 0;
        foreach (var c in rest.Memory.Party?.Members ?? [])
            most = Math.Max(most, PrepMinutes(c));
        var t = rest.State.RestTime;
        t[CampTime.Hours] = (ushort)(most / 60);
        t[CampTime.TenMinutes] = (ushort)(most % 60 / 10);
        t[CampTime.Minutes] = (ushort)(most % 10);
        bool interrupted = rest.Run(ui, display: true);
        Array.Clear(t);
        return interrupted;
    }
}
