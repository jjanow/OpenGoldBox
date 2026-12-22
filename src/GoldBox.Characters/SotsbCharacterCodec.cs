using System.Buffers.Binary;
using static GoldBox.Characters.PorCharacterCodec;

namespace GoldBox.Characters;

/// <summary>
/// Secret of the Silver Blades DOS v1.30: the 439-byte creature record (<c>NAME.WHO</c>; docs/re/sotsb-save.md,
/// <c>CreatureLayout.Sotsb</c>), 67-byte items (<c>.STF</c>: PoR's 63 bytes and a contents pointer) and 9-byte effects
/// (<c>.SFX</c>). Curse's fields at SotSB's places (the import <c>tpov_00f8:13c3</c> moves them so:
/// <c>SotsbCurseImport.Fields</c>); the race byte has SotSB's own codes (<see cref="Races"/>); class, gender, alignment,
/// status codes and the level-slot order are Curse's (PoR's). Same rules as <see cref="CotabCharacterCodec"/>: a
/// field is written only where the document differs from the bytes.
/// </summary>
public sealed class SotsbCharacterCodec : ICharacterCodec
{
    public const int RecordSize = 0x1B7, ItemSize = 0x43, MemorizedSlots = 75, SpellCount = 0x75;
    public const string FormatId = "sotsb-dos", TableId = "sotsb";

    /// <summary>SotSB's race codes 0..7 by name (1 elf, 2 half-elf, 3 dwarf, 4 gnome, 5 halfling, 6 human; 7 is what the
    /// import gives Curse's half-orc).</summary>
    public static IReadOnlyList<string> Races { get; } =
    [
        PorCharacterCodec.Races[0], PorCharacterCodec.Races[2], PorCharacterCodec.Races[4], PorCharacterCodec.Races[1],
        PorCharacterCodec.Races[3], PorCharacterCodec.Races[5], PorCharacterCodec.Races[7], PorCharacterCodec.Races[6],
    ];

    /// <summary>The slot runs of the document's 15 slots: cleric 0x132, druid 0x139, magic-user 0x147 (5 each).</summary>
    private static readonly int[] SlotRuns = [0x132, 0x139, 0x147];

    public string Format => FormatId;
    public string Table => TableId;

    public CharacterDocument Decode(NativeCharacter native, string? id = null)
    {
        var r = native.Record;
        if (r.Length != RecordSize)
            throw new FormatException($"a SotSB character record is {RecordSize} bytes, this one {r.Length}");
        var classes = ClassesOf(r[0x6C]).Select(c =>
        {
            int s = Slot(c);
            int former = (sbyte)r[0x118 + s];
            return new ClassLevel { Class = c, Level = (sbyte)r[0x111 + s], FormerLevel = former != 0 ? former : null };
        }).ToList();
        var known = new List<int>();
        for (int i = 1; i <= SpellCount; i++)
            if (r[0x70 + i] != 0)
                known.Add(i);
        var memorized = new List<int>();
        var pending = new List<int>();
        for (int i = 0; i < MemorizedSlots; i++)
        {
            int s = r[0x1E + i];
            if (s != 0)
                (s >= 0x80 ? pending : memorized).Add(s & 0x7F);
        }
        var money = new SortedDictionary<string, int>();
        for (int i = 0; i < 7; i++)
            money[CharacterTerms.Money[i]] = U16(r, 0x103 + 2 * i);
        int npc = r[0xFF];
        return new CharacterDocument
        {
            Id = id ?? Guid.NewGuid().ToString(),
            Name = PorCharacterCodec.Name(r),
            Gender = CharacterTerms.Name(CharacterTerms.Genders, r[0x11F]),
            Race = CharacterTerms.Name(Races, r[0x6B]),
            Alignment = CharacterTerms.Name(CharacterTerms.Alignments, r[0x120]),
            Age = U16(r, 0x6E),
            Abilities = new Abilities
            {
                Str = r[0x11], Int = r[0x13], Wis = r[0x15], Dex = r[0x17], Con = r[0x19], Cha = r[0x1B], StrExc = r[0x1C],
                Original = new Abilities
                {
                    Str = r[0x10], Int = r[0x12], Wis = r[0x14], Dex = r[0x16], Con = r[0x18], Cha = r[0x1A], StrExc = r[0x1D],
                },
            },
            Classes = classes,
            Experience = BinaryPrimitives.ReadUInt32LittleEndian(r.AsSpan(0x12C)),
            HitPoints = new HitPoints { Max = r[0x70], Current = r[0x1B5], Rolled = r[0x131] },
            Drain = r[0xF0] == 0 && r[0xF1] == 0 ? null : new Drain { Levels = r[0xF0], HitPoints = r[0xF1] },
            Money = money,
            Spells = new SpellBook
            {
                Table = TableId, Known = known, Memorized = memorized, Pending = pending,
                Slots = [.. SlotRuns.SelectMany(at => r.AsSpan(at, 5).ToArray()).Select(b => (int)b)],
            },
            Saves = [.. r.AsSpan(0xE8, 5).ToArray().Select(b => (int)b)],
            ThiefSkills = [.. r.AsSpan(0xF3, 8).ToArray().Select(b => (int)b)],
            Thac0Base = 60 - r[0x6A],
            ArmorClassBase = 60 - r[0x129],
            MovementBase = r[0xED],
            Status = CharacterTerms.Name(CharacterTerms.Statuses, r[0x1A6]),
            Npc = npc >= 0x80 ? new NpcInfo { Morale = npc & 0x7F, TreasureShare = r[0x100] & 7 } : null,
            Items = [.. native.Items.Select(DecodeItem)],
            Effects = [.. native.Effects.Select(e => DecodeEffect(e, TableId))],
            Appearance = new Appearance
            {
                PortraitHead = r[0x151], PortraitBody = r[0x152], IconHead = r[0x153], IconBody = r[0x154], IconSize = r[0x156],
                IconColors = [.. r.AsSpan(0x157, 6).ToArray().Select(b => (int)b)],
            },
            Native = new NativeRecord { Format = FormatId, Record = [.. r] },
        };
    }

    /// <summary>A new SotSB record: zero-filled as LoadChar starts, with the in-play byte and a small icon.</summary>
    public static byte[] Template()
    {
        var r = new byte[RecordSize];
        r[0x1A7] = 1;
        r[0x156] = 1;
        return r;
    }

    /// <summary>A 67-byte item: PoR's 63-byte fields, the contents pointer 0x3F..0x42 kept raw.</summary>
    public static CharacterItem DecodeItem(byte[] it)
    {
        if (it.Length != ItemSize)
            throw new FormatException($"a SotSB item record is {ItemSize} bytes, this one {it.Length}");
        return PorCharacterCodec.DecodeItem(it[..PorCharacterCodec.ItemSize], TableId) with { Raw = [.. it] };
    }

    /// <summary>The items the record's count 0x160 counts (<c>tpov_0151:2141</c>): a scroll bundle (type 0x49) is one, the
    /// pieces that follow it in the file (as many as its count +0x39) are its contents.</summary>
    private static int ListedItems(IReadOnlyList<CharacterItem> items)
    {
        int n = 0;
        for (int i = 0; i < items.Count; i++, n++)
            if (items[i].Type == GoldBox.Data.Module.Sotsb.SotsbSaveGame.ContainerType)
                i += items[i].Count;
        return n;
    }

    public static byte[] EncodeItem(CharacterItem item)
    {
        if (item.Table != TableId)
            throw new FormatException($"an item of table {item.Table}; SotSB's item ids are not mapped from it");
        var it = item.Raw is { Length: ItemSize } raw ? [.. raw] : new byte[ItemSize];
        var head = PorCharacterCodec.EncodeItem(item with { Raw = it[..PorCharacterCodec.ItemSize] }, TableId);
        head.CopyTo(it, 0);
        return it;
    }

    public NativeCharacter Encode(CharacterDocument c)
    {
        var r = c.Native is { Format: FormatId, Record.Length: RecordSize } n ? [.. n.Record] : Template();
        var was = Decode(new NativeCharacter(r, [], []), c.Id);
        WriteName(r, c.Name);
        Put(r, 0x11F, Code(CharacterTerms.Genders, c.Gender, r[0x11F]));
        Put(r, 0x6B, Code(Races, c.Race, r[0x6B]));
        Put(r, 0x120, Code(CharacterTerms.Alignments, c.Alignment, r[0x120]));
        PutU16(r, 0x6E, c.Age);
        var a = c.Abilities;
        var o = a.Original ?? a;
        int[] cur = [a.Str, a.Int, a.Wis, a.Dex, a.Con, a.Cha], perm = [o.Str, o.Int, o.Wis, o.Dex, o.Con, o.Cha];
        for (int i = 0; i < 6; i++)
        {
            Put(r, 0x10 + 2 * i, perm[i]);
            Put(r, 0x11 + 2 * i, cur[i]);
        }
        Put(r, 0x1C, a.StrExc);
        Put(r, 0x1D, o.StrExc);
        var names = c.Classes.Select(x => x.Class).ToList();
        if (!was.Classes.Select(x => x.Class).SequenceEqual(names))
            Put(r, 0x6C, ClassCode(names));
        foreach (var cl in c.Classes)
            if (Slot(cl.Class) is int s and >= 0 and < 7)
            {
                Put(r, 0x111 + s, (byte)(sbyte)cl.Level);
                Put(r, 0x118 + s, (byte)(sbyte)(cl.FormerLevel ?? 0));
            }
        if (c.Experience != was.Experience)
            BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(0x12C), (uint)c.Experience);
        PutHp(r, 0x70, c.HitPoints.Max); PutHp(r, 0x1B5, c.HitPoints.Current); PutHp(r, 0x131, c.HitPoints.Rolled); // above 255: 255 (CharacterExport.HpCuts reports it)
        Put(r, 0xF0, c.Drain?.Levels ?? 0); PutHp(r, 0xF1, c.Drain?.HitPoints ?? 0);
        for (int i = 0; i < 7; i++)
            PutU16(r, 0x103 + 2 * i, c.Money.GetValueOrDefault(CharacterTerms.Money[i]));
        if (c.Spells is { } sp)
        {
            if (sp.Table != TableId)
                throw new FormatException($"{c.Name}: spell ids of table {sp.Table}, not SotSB's");
            for (int i = 1; i <= SpellCount; i++)
            {
                bool k = sp.Known.Contains(i);
                if (k != (r[0x70 + i] != 0))
                    r[0x70 + i] = (byte)(k ? 1 : 0);
            }
            if (!was.Spells!.Memorized.SequenceEqual(sp.Memorized) || !was.Spells.Pending.SequenceEqual(sp.Pending))
            {
                var slots = sp.Memorized.Select(x => (byte)x).Concat(sp.Pending.Select(x => (byte)(x | 0x80))).ToArray();
                if (slots.Length > MemorizedSlots)
                    throw new FormatException($"{c.Name}: {slots.Length} memorised spells, SotSB holds {MemorizedSlots}");
                r.AsSpan(0x1E, MemorizedSlots).Clear();
                slots.CopyTo(r, 0x1E);
                CotabCharacterCodec.SortSlots(r.AsSpan(0x1E, MemorizedSlots));
            }
            for (int i = 0; i < 15 && i < sp.Slots.Count; i++)
                Put(r, SlotRuns[i / 5] + i % 5, sp.Slots[i]);
        }
        for (int i = 0; i < 5 && i < c.Saves.Count; i++)
            Put(r, 0xE8 + i, c.Saves[i]);
        for (int i = 0; i < 8 && i < c.ThiefSkills.Count; i++)
            Put(r, 0xF3 + i, c.ThiefSkills[i]);
        Put(r, 0x6A, 60 - c.Thac0Base);
        Put(r, 0x129, 60 - c.ArmorClassBase);
        Put(r, 0xED, c.MovementBase);
        Put(r, 0x1A6, Code(CharacterTerms.Statuses, c.Status, r[0x1A6]));
        if (c.Npc is { } npc)
        {
            if (r[0xFF] < 0x80 || (r[0xFF] & 0x7F) != npc.Morale)
                r[0xFF] = (byte)(0x80 | npc.Morale & 0x7F);
            if ((r[0x100] & 7) != npc.TreasureShare)
                r[0x100] = (byte)(r[0x100] & ~7 | npc.TreasureShare & 7);
        }
        else if (r[0xFF] >= 0x80)
            r[0xFF] = 0;
        if (c.Appearance is { } ap)
        {
            Put(r, 0x151, ap.PortraitHead ?? r[0x151]); Put(r, 0x152, ap.PortraitBody ?? r[0x152]);
            Put(r, 0x153, ap.IconHead); Put(r, 0x154, ap.IconBody); Put(r, 0x156, ap.IconSize);
            for (int i = 0; i < 6 && i < ap.IconColors.Count; i++)
                Put(r, 0x157 + i, ap.IconColors[i]);
        }
        Put(r, 0x160, ListedItems(c.Items));
        return new NativeCharacter(r, [.. c.Items.Select(EncodeItem)],
            [.. c.Effects.Select(e => EncodeEffect(e.Table is PorCharacterCodec.TableId or CotabCharacterCodec.TableId
                ? e with { Table = TableId, Raw = e.Raw } : e, TableId))]);
    }
}
