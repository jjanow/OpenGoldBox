using System.Buffers.Binary;
using static GoldBox.Characters.PorCharacterCodec;

namespace GoldBox.Characters;

/// <summary>
/// Champions of Krynn DOS v1.2: the 409-byte creature record (<c>CHRDATxn.SAV</c>, the roster's <c>NAME.WHO</c>;
/// docs/re/cok-records.md, <c>CreatureLayout.Cok</c>), 63-byte items (<c>.STF</c>, PoR's layout) and 9-byte effects
/// (<c>.SFX</c>). Gender, alignment and status codes are PoR's; races, the class code 7 and the level slot 7 (knight),
/// the money words and the knight's order, the deity and the mage's robe are Krynn's (<see cref="KrynnInfo"/>). Same
/// rules as the other codecs: a field is written only where the document differs from the bytes, so
/// Encode(Decode(x)) == x; what the document has no field for (cure uses, study countdown, level at the last class
/// change) rides in the native record.
/// </summary>
public sealed class CokCharacterCodec : ICharacterCodec
{
    public const int RecordSize = 0x199, MemorizedSlots = 58, SpellCount = 0x6B;
    public const string FormatId = "cok-dos", TableId = "cok";

    /// <summary>The race codes 0..7 (names DS:1140).</summary>
    public static IReadOnlyList<string> Races { get; } =
        ["silvanesti-elf", "qualinesti-elf", "half-elf", "mountain-dwarf", "hill-dwarf", "kender", "human", "monster"];

    /// <summary>The level slots 0xF9..0x100: PoR's with the knight in the monk's place.</summary>
    public static IReadOnlyList<string> LevelSlots { get; } =
        ["cleric", "druid", "fighter", "paladin", "ranger", "magic-user", "thief", "knight"];

    /// <summary>The seven money words from 0xEB.</summary>
    public static IReadOnlyList<string> MoneyKinds { get; } =
        ["silver", "copper", "bronze", "platinum", "steel", "gems", "jewelry"];

    /// <summary>The slot runs of the document's 15 slots, five levels each: cleric 0x11C, druid 0x121, magic-user
    /// 0x12B (the knight's row is not stored apart).</summary>
    private static readonly (int At, int Count)[] SlotRuns = [(0x11C, 5), (0x121, 5), (0x12B, 5)];

    /// <summary>The base classes of class code 0..17 (record 0x5B): PoR's, code 7 the knight.</summary>
    public static IReadOnlyList<string> ClassesOf(int code) => code == 7 ? ["knight"] : PorCharacterCodec.ClassesOf(code);

    /// <summary>The class code naming exactly these classes; 17 for none.</summary>
    public static byte ClassCode(IReadOnlyCollection<string> classes) =>
        classes.Count == 1 && classes.Contains("knight") ? (byte)7
        : classes.Contains("monk") ? throw new FormatException("Champions of Krynn has no monks")
        : PorCharacterCodec.ClassCode(classes);

    private static int Slot(string cls)
    {
        for (int i = 0; i < LevelSlots.Count; i++)
            if (LevelSlots[i] == cls)
                return i;
        return -1;
    }

    /// <summary>A one-based term (0 = none: null).</summary>
    private static string? Term(IReadOnlyList<string> terms, int code) =>
        code == 0 ? null : code <= terms.Count ? terms[code - 1] : $"code-{code}";

    /// <summary>The one-based code of a term or <c>code-N</c>; null = 0.</summary>
    private static int TermCode(IReadOnlyList<string> terms, string? name, string what)
    {
        if (name is null)
            return 0;
        for (int i = 0; i < terms.Count; i++)
            if (terms[i] == name)
                return i + 1;
        int c = CharacterTerms.Code([], name);
        return c is >= 0 and <= 255 ? c : throw new FormatException($"'{name}' is no {what} of Champions of Krynn");
    }

    public string Format => FormatId;
    public string Table => TableId;

    public CharacterDocument Decode(NativeCharacter native, string? id = null)
    {
        var r = native.Record;
        if (r.Length != RecordSize)
            throw new FormatException($"a CoK character record is {RecordSize} bytes, this one {r.Length}");
        var classes = ClassesOf(r[0x5B]).Select(c =>
        {
            int s = Slot(c);
            int former = (sbyte)r[0x101 + s];
            return new ClassLevel { Class = c, Level = (sbyte)r[0xF9 + s], FormerLevel = former != 0 ? former : null };
        }).ToList();
        var known = new List<int>();
        for (int i = 1; i <= SpellCount; i++)
            if (r[0x62 + i] != 0)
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
        for (int i = 0; i < MoneyKinds.Count; i++)
            money[MoneyKinds[i]] = U16(r, 0xEB + 2 * i);
        int npc = r[0xE7];
        return new CharacterDocument
        {
            Id = id ?? Guid.NewGuid().ToString(),
            Name = PorCharacterCodec.Name(r),
            Gender = CharacterTerms.Name(CharacterTerms.Genders, r[0x109]),
            Race = CharacterTerms.Name(Races, r[0x5A]),
            Alignment = CharacterTerms.Name(CharacterTerms.Alignments, r[0x10A]),
            Age = U16(r, 0x60),
            Abilities = new Abilities
            {
                Str = r[0x11], Int = r[0x13], Wis = r[0x15], Dex = r[0x17], Con = r[0x19], Cha = r[0x1B], StrExc = r[0x1C],
                Original = new Abilities
                {
                    Str = r[0x10], Int = r[0x12], Wis = r[0x14], Dex = r[0x16], Con = r[0x18], Cha = r[0x1A], StrExc = r[0x1D],
                },
            },
            Classes = classes,
            Experience = BinaryPrimitives.ReadUInt32LittleEndian(r.AsSpan(0x116)),
            HitPoints = new HitPoints { Max = r[0x62], Current = r[0x197], Rolled = r[0x11B] },
            Drain = r[0xD8] == 0 && r[0xD9] == 0 ? null : new Drain { Levels = r[0xD8], HitPoints = r[0xD9] },
            Money = money,
            Spells = new SpellBook
            {
                Table = TableId, Known = known, Memorized = memorized, Pending = pending,
                Slots = [.. SlotRuns.SelectMany(s => r.AsSpan(s.At, s.Count).ToArray()).Select(b => (int)b)],
            },
            Saves = [.. r.AsSpan(0xD0, 5).ToArray().Select(b => (int)b)],
            ThiefSkills = [.. r.AsSpan(0xDB, 8).ToArray().Select(b => (int)b)],
            Thac0Base = 60 - r[0x59],
            ArmorClassBase = 60 - r[0x113],
            MovementBase = r[0xD5],
            Status = CharacterTerms.Name(CharacterTerms.Statuses, r[0x188]),
            Npc = npc >= 0x80 ? new NpcInfo { Morale = npc & 0x7F, TreasureShare = r[0xE8] & 7 } : null,
            Items = [.. native.Items.Select(DecodeItem)],
            Effects = [.. native.Effects.Select(e => DecodeEffect(e, TableId))],
            Appearance = new Appearance
            {
                PortraitHead = r[0x133], PortraitBody = r[0x134], IconHead = r[0x135], IconBody = r[0x136], IconSize = r[0x138],
                IconColors = [.. r.AsSpan(0x139, 6).ToArray().Select(b => (int)b)],
            },
            Krynn = r[0x5C] == 0 && r[0x5D] == 0 && r[0x5E] == 0 ? null : new KrynnInfo
            {
                Order = Term(CharacterTerms.KnightOrders, r[0x5C]), Deity = Term(CharacterTerms.Deities, r[0x5D]),
                Robe = Term(CharacterTerms.Robes, r[0x5E]),
            },
            MagicResistance = r[0x187] != 0 ? r[0x187] : null,
            Native = new NativeRecord { Format = FormatId, Record = [.. r] },
        };
    }

    /// <summary>A new CoK record: zero-filled, with the in-play byte and the icon size create gives.</summary>
    public static byte[] Template()
    {
        var r = new byte[RecordSize];
        r[0x189] = 1;
        r[0x138] = 1;
        return r;
    }

    public static CharacterItem DecodeItem(byte[] it)
    {
        if (it.Length != ItemSize)
            throw new FormatException($"a CoK item record is {ItemSize} bytes, this one {it.Length}");
        return PorCharacterCodec.DecodeItem(it, TableId);
    }

    public static byte[] EncodeItem(CharacterItem item)
    {
        if (item.Table != TableId)
            throw new FormatException($"an item of table {item.Table}; Champions of Krynn's item ids are not mapped from it");
        return PorCharacterCodec.EncodeItem(item, TableId);
    }

    public NativeCharacter Encode(CharacterDocument c)
    {
        var r = c.Native is { Format: FormatId, Record.Length: RecordSize } n ? [.. n.Record] : Template();
        var was = Decode(new NativeCharacter(r, [], []), c.Id);
        WriteName(r, c.Name);
        Put(r, 0x109, Code(CharacterTerms.Genders, c.Gender, r[0x109]));
        Put(r, 0x5A, Code(Races, c.Race, r[0x5A]));
        Put(r, 0x10A, Code(CharacterTerms.Alignments, c.Alignment, r[0x10A]));
        PutU16(r, 0x60, c.Age);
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
            Put(r, 0x5B, ClassCode(names));
        foreach (var cl in c.Classes)
            if (Slot(cl.Class) is int s and >= 0)
            {
                Put(r, 0xF9 + s, (byte)(sbyte)cl.Level);
                Put(r, 0x101 + s, (byte)(sbyte)(cl.FormerLevel ?? 0));
            }
        if (c.Experience != was.Experience)
            BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(0x116), (uint)c.Experience);
        PutHp(r, 0x62, c.HitPoints.Max); PutHp(r, 0x197, c.HitPoints.Current); PutHp(r, 0x11B, c.HitPoints.Rolled); // above 255: 255 (CharacterExport.HpCuts reports it)
        Put(r, 0xD8, c.Drain?.Levels ?? 0); Put(r, 0xD9, c.Drain?.HitPoints ?? 0);
        Put(r, 0x5C, TermCode(CharacterTerms.KnightOrders, c.Krynn?.Order, "knightly order"));
        Put(r, 0x5D, TermCode(CharacterTerms.Deities, c.Krynn?.Deity, "deity"));
        Put(r, 0x5E, TermCode(CharacterTerms.Robes, c.Krynn?.Robe, "mage's robe"));
        Put(r, 0x187, c.MagicResistance ?? 0);
        for (int i = 0; i < MoneyKinds.Count; i++)
            PutU16(r, 0xEB + 2 * i, c.Money.GetValueOrDefault(MoneyKinds[i]));
        if (c.Spells is { } sp)
        {
            if (sp.Table != TableId)
                throw new FormatException($"{c.Name}: spell ids of table {sp.Table}, not Champions of Krynn's");
            for (int i = 1; i <= SpellCount; i++)
            {
                bool k = sp.Known.Contains(i);
                if (k != (r[0x62 + i] != 0))
                    r[0x62 + i] = (byte)(k ? 1 : 0);
            }
            if (!was.Spells!.Memorized.SequenceEqual(sp.Memorized) || !was.Spells.Pending.SequenceEqual(sp.Pending))
            {
                var slots = sp.Memorized.Select(x => (byte)x).Concat(sp.Pending.Select(x => (byte)(x | 0x80))).ToArray();
                if (slots.Length > MemorizedSlots)
                    throw new FormatException($"{c.Name}: {slots.Length} memorised spells, CoK holds {MemorizedSlots}");
                r.AsSpan(0x1E, MemorizedSlots).Clear();
                slots.CopyTo(r, 0x1E);
                // CoK tpov_009a:0fb2: Curse's sort over the 58 bytes
                CotabCharacterCodec.SortSlots(r.AsSpan(0x1E, MemorizedSlots));
            }
            int k2 = 0;
            foreach (var (at, count) in SlotRuns)
                for (int i = 0; i < count; i++, k2++)
                    if (k2 < sp.Slots.Count)
                        Put(r, at + i, sp.Slots[k2]);
        }
        for (int i = 0; i < 5 && i < c.Saves.Count; i++)
            Put(r, 0xD0 + i, c.Saves[i]);
        for (int i = 0; i < 8 && i < c.ThiefSkills.Count; i++)
            Put(r, 0xDB + i, c.ThiefSkills[i]);
        Put(r, 0x59, 60 - c.Thac0Base);
        Put(r, 0x113, 60 - c.ArmorClassBase);
        Put(r, 0xD5, c.MovementBase);
        Put(r, 0x188, Code(CharacterTerms.Statuses, c.Status, r[0x188]));
        if (c.Npc is { } npc)
        {
            if (r[0xE7] < 0x80 || (r[0xE7] & 0x7F) != npc.Morale)
                r[0xE7] = (byte)(0x80 | npc.Morale & 0x7F);
            if ((r[0xE8] & 7) != npc.TreasureShare)
                r[0xE8] = (byte)(r[0xE8] & ~7 | npc.TreasureShare & 7);
        }
        else if (r[0xE7] >= 0x80)
            r[0xE7] = 0;
        if (c.Appearance is { } ap)
        {
            Put(r, 0x133, ap.PortraitHead ?? r[0x133]); Put(r, 0x134, ap.PortraitBody ?? r[0x134]);
            Put(r, 0x135, ap.IconHead); Put(r, 0x136, ap.IconBody); Put(r, 0x138, ap.IconSize);
            for (int i = 0; i < 6 && i < ap.IconColors.Count; i++)
                Put(r, 0x139 + i, ap.IconColors[i]);
        }
        Put(r, 0x142, c.Items.Count);
        return new NativeCharacter(r, [.. c.Items.Select(EncodeItem)],
            [.. c.Effects.Select(e => e.Table == TableId ? EncodeEffect(e, TableId)
                : throw new FormatException($"{c.Name}: an effect of table {e.Table}; Champions of Krynn's effect ids are not mapped from it"))]);
    }
}
