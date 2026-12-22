using System.Buffers.Binary;
using System.Text;

namespace GoldBox.Characters;

/// <summary>
/// Pool of Radiance DOS (v1.1–1.3): the 285-byte creature record, 63-byte items, 9-byte effects
/// (docs/re/character-format.md, item-format.md). Decode reads every field the canonical document has; Encode writes a
/// field only where the document's value differs from what the bytes already say, so a round trip is byte-exact and
/// stored bytes the document reads loosely (a known-spell byte of 2, the level slots of classes the class code does
/// not name) stay as they were. A <c>por-amiga</c> document (a transfer back from the Amiga game) starts from its record
/// moved over (<see cref="PorAmigaLayout.ToDos"/>), which needs the Amiga program's icon pair bytes.
/// </summary>
public sealed class PorCharacterCodec(byte[]? amigaIconPairs = null) : ICharacterCodec
{
    public const int RecordSize = 0x11D, ItemSize = 63, EffectSize = 9, SpellCount = 56, MemorizedSlots = 21;
    public const string FormatId = "por-dos", TableId = "por";

    public string Format => FormatId;
    public string Table => TableId;

    /// <summary>The race codes 0..7.</summary>
    public static IReadOnlyList<string> Races { get; } = [.. CharacterTerms.Races.Take(8)];

    /// <summary>The level slots 0x96..0x9D.</summary>
    public static IReadOnlyList<string> LevelSlots { get; } = [.. CharacterTerms.Classes.Take(8)];

    /// <summary>Class codes 0..17 (record 0x2F) as the base classes they name, in level-slot order.</summary>
    public static IReadOnlyList<string[]> ClassCodes { get; } =
    [
        ["cleric"], ["druid"], ["fighter"], ["paladin"], ["ranger"], ["magic-user"], ["thief"], ["monk"],
        ["cleric", "fighter"], ["cleric", "fighter", "magic-user"], ["cleric", "ranger"], ["cleric", "magic-user"],
        ["cleric", "thief"], ["fighter", "magic-user"], ["fighter", "thief"], ["fighter", "magic-user", "thief"],
        ["magic-user", "thief"], [],
    ];

    /// <summary>Class code 17: a monster (no player class).</summary>
    public const int MonsterClass = 17;

    /// <summary>The bytes a new player character starts from: icon colours <c>91 A2 B3 C4 E6 F7</c>, treasure share 1,
    /// in play, as every shipped PoR character has (character-format.md).</summary>
    public static byte[] Template()
    {
        var r = new byte[RecordSize];
        byte[] colours = [0x91, 0xA2, 0xB3, 0xC4, 0xE6, 0xF7];
        colours.CopyTo(r, 0xC1);
        r[0x85] = 1;
        r[0x10D] = 1;
        r[0xC0] = 1;
        return r;
    }

    public CharacterDocument Decode(NativeCharacter native, string? id = null)
    {
        var r = native.Record;
        if (r.Length != RecordSize)
            throw new FormatException($"a PoR character record is {RecordSize} bytes, this one {r.Length}");
        int cls = r[0x2F];
        var classes = ClassesOf(cls).Select(c => new ClassLevel { Class = c, Level = (sbyte)r[0x96 + Slot(c)] }).ToList();
        var known = new List<int>();
        for (int i = 1; i <= SpellCount; i++)
            if (r[0x32 + i] != 0)
                known.Add(i);
        var memorized = new List<int>();
        var pending = new List<int>();
        for (int i = 0; i < MemorizedSlots; i++)
        {
            int s = r[0x17 + i];
            if (s == 0)
                continue;
            (s >= 0x80 ? pending : memorized).Add(s & 0x7F);
        }
        var money = new SortedDictionary<string, int>();
        for (int i = 0; i < 7; i++)
            money[CharacterTerms.Money[i]] = U16(r, 0x88 + 2 * i);
        int npc = r[0x84];
        return new CharacterDocument
        {
            Id = id ?? Guid.NewGuid().ToString(),
            Name = Name(r),
            Gender = CharacterTerms.Name(CharacterTerms.Genders, r[0x9E]),
            Race = CharacterTerms.Name(Races, r[0x2E]),
            Alignment = CharacterTerms.Name(CharacterTerms.Alignments, r[0xA0]),
            Age = U16(r, 0x30),
            Abilities = new Abilities
            {
                Str = r[0x10], Int = r[0x11], Wis = r[0x12], Dex = r[0x13], Con = r[0x14], Cha = r[0x15], StrExc = r[0x16],
            },
            Classes = classes,
            Experience = BinaryPrimitives.ReadUInt32LittleEndian(r.AsSpan(0xAC)),
            HitPoints = new HitPoints { Max = r[0x32], Current = r[0x11B], Rolled = r[0xB1] },
            Drain = r[0x74] == 0 && r[0x75] == 0 ? null : new Drain { Levels = r[0x74], HitPoints = r[0x75] },
            Money = money,
            Spells = new SpellBook
            {
                Table = TableId, Known = known, Memorized = memorized, Pending = pending,
                Slots = [.. r.AsSpan(0xB2, 6).ToArray().Select(b => (int)b)],
            },
            Saves = [.. r.AsSpan(0x6D, 5).ToArray().Select(b => (int)b)],
            ThiefSkills = [.. r.AsSpan(0x77, 8).ToArray().Select(b => (int)b)],
            Thac0Base = 60 - r[0x2D],
            ArmorClassBase = 60 - r[0xA9],
            MovementBase = r[0x72],
            Status = CharacterTerms.Name(CharacterTerms.Statuses, r[0x10C]),
            Npc = npc >= 0x80 ? new NpcInfo { Morale = npc & 0x7F, TreasureShare = r[0x85] & 7 } : null,
            Items = [.. native.Items.Select(DecodeItem)],
            Effects = [.. native.Effects.Select(DecodeEffect)],
            Appearance = new Appearance
            {
                PortraitHead = r[0xBB], PortraitBody = r[0xBC], IconHead = r[0xBD], IconBody = r[0xBE], IconSize = r[0xC0],
                IconColors = [.. r.AsSpan(0xC1, 6).ToArray().Select(b => (int)b)],
            },
            Native = new NativeRecord { Format = FormatId, Record = [.. r] },
        };
    }

    public NativeCharacter Encode(CharacterDocument c)
    {
        byte[] r;
        if (c.Native is { Format: FormatId, Record.Length: RecordSize } n)
            r = [.. n.Record];
        else if (c.Native is { Format: PorAmigaCharacterCodec.FormatId, Record.Length: PorAmigaLayout.RecordSize } am)
        {
            var pairs = amigaIconPairs ?? throw new FormatException(
                "an Amiga character for the DOS game needs the player's Pool of Radiance Amiga program (its icon colours): give its folder");
            r = PorAmigaLayout.ToDos(am.Record, pairs);
            if (c.Appearance is { IconColors.Count: 6 } amAp)
                c = c with { Appearance = amAp with { IconColors = [.. PorAmigaLayout.DosColoursOf([.. amAp.IconColors.Select(x => (byte)x)], pairs).Select(x => (int)x)] } };
        }
        else
            r = Template();
        var was = Decode(new NativeCharacter(r, [], []), c.Id);
        WriteName(r, c.Name);
        Put(r, 0x9E, Code(CharacterTerms.Genders, c.Gender, r[0x9E]));
        Put(r, 0x2E, Code(Races, c.Race, r[0x2E]));
        Put(r, 0xA0, Code(CharacterTerms.Alignments, c.Alignment, r[0xA0]));
        PutU16(r, 0x30, c.Age);
        var a = c.Abilities;
        Put(r, 0x10, a.Str); Put(r, 0x11, a.Int); Put(r, 0x12, a.Wis); Put(r, 0x13, a.Dex); Put(r, 0x14, a.Con);
        Put(r, 0x15, a.Cha); Put(r, 0x16, a.StrExc);
        // the class code: kept when it already names the same classes (17 and the unused combos included)
        var names = c.Classes.Select(x => x.Class).ToList();
        if (!was.Classes.Select(x => x.Class).SequenceEqual(names))
            Put(r, 0x2F, ClassCode(names));
        foreach (var cl in c.Classes)
            if (Slot(cl.Class) is int s and >= 0)
                Put(r, 0x96 + s, (byte)(sbyte)cl.Level);
        if (c.Experience != was.Experience)
            BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(0xAC), (uint)c.Experience);
        PutHp(r, 0x32, c.HitPoints.Max); PutHp(r, 0x11B, c.HitPoints.Current); PutHp(r, 0xB1, c.HitPoints.Rolled); // above 255: 255 (CharacterExport.HpCuts reports it)
        Put(r, 0x74, c.Drain?.Levels ?? 0); PutHp(r, 0x75, c.Drain?.HitPoints ?? 0);
        for (int i = 0; i < 7; i++)
            PutU16(r, 0x88 + 2 * i, c.Money.GetValueOrDefault(CharacterTerms.Money[i]));
        if (c.Spells is { } sp)
        {
            for (int i = 1; i <= SpellCount; i++)
            {
                bool k = sp.Known.Contains(i);
                if (k != (r[0x32 + i] != 0))
                    r[0x32 + i] = (byte)(k ? 1 : 0);
            }
            if (!was.Spells!.Memorized.SequenceEqual(sp.Memorized) || !was.Spells.Pending.SequenceEqual(sp.Pending))
            {
                var slots = sp.Memorized.Select(x => (byte)x).Concat(sp.Pending.Select(x => (byte)(x | 0x80))).ToArray();
                if (slots.Length > MemorizedSlots)
                    throw new FormatException($"{c.Name}: {slots.Length} memorised spells, PoR holds {MemorizedSlots}");
                r.AsSpan(0x17, MemorizedSlots).Clear();
                slots.CopyTo(r, 0x17);
            }
            for (int i = 0; i < 6 && i < sp.Slots.Count; i++)
                Put(r, 0xB2 + i, sp.Slots[i]);
        }
        for (int i = 0; i < 5 && i < c.Saves.Count; i++)
            Put(r, 0x6D + i, c.Saves[i]);
        for (int i = 0; i < 8 && i < c.ThiefSkills.Count; i++)
            Put(r, 0x77 + i, c.ThiefSkills[i]);
        Put(r, 0x2D, 60 - c.Thac0Base);
        Put(r, 0xA9, 60 - c.ArmorClassBase);
        Put(r, 0x72, c.MovementBase);
        Put(r, 0x10C, Code(CharacterTerms.Statuses, c.Status, r[0x10C]));
        if (c.Npc is { } npc)
        {
            if (r[0x84] < 0x80 || (r[0x84] & 0x7F) != npc.Morale)
                r[0x84] = (byte)(0x80 | npc.Morale & 0x7F);
            if ((r[0x85] & 7) != npc.TreasureShare)
                r[0x85] = (byte)(r[0x85] & ~7 | npc.TreasureShare & 7);
        }
        else if (r[0x84] >= 0x80)
            r[0x84] = 0;
        if (c.Appearance is { } ap)
        {
            Put(r, 0xBB, ap.PortraitHead ?? r[0xBB]); Put(r, 0xBC, ap.PortraitBody ?? r[0xBC]);
            Put(r, 0xBD, ap.IconHead); Put(r, 0xBE, ap.IconBody); Put(r, 0xC0, ap.IconSize);
            for (int i = 0; i < 6 && i < ap.IconColors.Count; i++)
                Put(r, 0xC1 + i, ap.IconColors[i]);
        }
        Put(r, 0xC7, c.Items.Count);
        return new NativeCharacter(r, [.. c.Items.Select(EncodeItem)], [.. c.Effects.Select(EncodeEffect)]);
    }

    public static CharacterItem DecodeItem(byte[] it) => DecodeItem(it, TableId);

    /// <summary>A 63-byte item record (PoR's layout; Curse's is the same) of the item table <paramref name="table"/>.</summary>
    public static CharacterItem DecodeItem(byte[] it, string table)
    {
        if (it.Length != ItemSize)
            throw new FormatException($"a PoR item record is {ItemSize} bytes, this one {it.Length}");
        return new CharacterItem
        {
            Table = table, Type = it[0x2E], NameWords = [it[0x2F], it[0x30], it[0x31]], Plus = (sbyte)it[0x32],
            SaveBonus = (sbyte)it[0x33], Readied = it[0x34] != 0, HiddenMask = it[0x35], Cursed = it[0x36] != 0,
            Weight = U16(it, 0x37), Count = it[0x39], Value = U16(it, 0x3A), Props = [it[0x3C], it[0x3D], it[0x3E]],
            Raw = [.. it],
        };
    }

    /// <summary>The item over its raw bytes (a PoR record) or a blank one. The 41-byte name cache of a blank record
    /// stays empty: the engine names items itself (ItemNames), and so does the DOS game, which rewrites the cache
    /// whenever it shows the item (DOSBox-X s80, docs/character-format.md section 9).</summary>
    public static byte[] EncodeItem(CharacterItem item) => EncodeItem(item, TableId);

    public static byte[] EncodeItem(CharacterItem item, string table)
    {
        var it = item.Raw is { Length: ItemSize } && item.Table == table ? [.. item.Raw]
            : item.Raw is { Length: PorAmigaLayout.ItemSize } && item.Table == table && table == TableId ? PorAmigaLayout.ItemToDos(item.Raw)
            : new byte[ItemSize];
        var was = DecodeItem(it, table);
        Put(it, 0x2E, item.Type);
        for (int i = 0; i < 3 && i < item.NameWords.Count; i++)
            Put(it, 0x2F + i, item.NameWords[i]);
        Put(it, 0x32, (byte)(sbyte)item.Plus); Put(it, 0x33, (byte)(sbyte)item.SaveBonus);
        if (item.Readied != was.Readied)
            it[0x34] = (byte)(item.Readied ? 1 : 0);
        Put(it, 0x35, item.HiddenMask);
        if (item.Cursed != was.Cursed)
            it[0x36] = (byte)(item.Cursed ? 1 : 0);
        PutU16(it, 0x37, item.Weight); Put(it, 0x39, item.Count); PutU16(it, 0x3A, item.Value);
        for (int i = 0; i < 3 && i < item.Props.Count; i++)
            Put(it, 0x3C + i, item.Props[i]);
        return it;
    }

    public static CharacterEffect DecodeEffect(byte[] e) => DecodeEffect(e, TableId);

    public static CharacterEffect DecodeEffect(byte[] e, string table)
    {
        if (e.Length != EffectSize)
            throw new FormatException($"a PoR effect record is {EffectSize} bytes, this one {e.Length}");
        return new CharacterEffect
        {
            Table = table, Id = e[0], Minutes = U16(e, 1), Param = e[3], RemoveCallsHandler = e[4] != 0, Raw = [.. e],
        };
    }

    public static byte[] EncodeEffect(CharacterEffect effect) => EncodeEffect(effect, TableId);

    public static byte[] EncodeEffect(CharacterEffect effect, string table)
    {
        var e = effect.Raw is { Length: EffectSize } && effect.Table == table ? [.. effect.Raw]
            : effect.Raw is { Length: PorAmigaLayout.EffectSize } && effect.Table == table && table == TableId ? PorAmigaLayout.EffectToDos(effect.Raw)
            : new byte[EffectSize];
        Put(e, 0, effect.Id);
        PutU16(e, 1, effect.Minutes);
        Put(e, 3, effect.Param);
        if (effect.RemoveCallsHandler != (e[4] != 0))
            e[4] = (byte)(effect.RemoveCallsHandler ? 1 : 0);
        return e;
    }

    public static IReadOnlyList<string> ClassesOf(int code) =>
        code >= 0 && code < ClassCodes.Count ? ClassCodes[code] : [];

    /// <summary>The class code naming exactly these classes (in any order); 17 for none.</summary>
    public static byte ClassCode(IReadOnlyCollection<string> classes)
    {
        if (classes.Count == 0)
            return MonsterClass;
        for (int i = 0; i < MonsterClass; i++)
            if (ClassCodes[i].Length == classes.Count && ClassCodes[i].All(classes.Contains))
                return (byte)i;
        throw new FormatException($"PoR has no class code for {string.Join("/", classes)}");
    }

    internal static int Slot(string cls)
    {
        for (int i = 0; i < LevelSlots.Count; i++)
            if (LevelSlots[i] == cls)
                return i;
        return -1;
    }

    public static string Name(byte[] r)
    {
        int n = Math.Min((int)r[0], 15);
        return Encoding.Latin1.GetString(r, 1, n);
    }

    internal static void WriteName(byte[] r, string name)
    {
        if (Name(r) == name)
            return;
        var b = Encoding.Latin1.GetBytes(name.Length > 15 ? name[..15] : name);
        r.AsSpan(0, 16).Clear();
        r[0] = (byte)b.Length;
        b.CopyTo(r, 1);
    }

    internal static int Code(IReadOnlyList<string> terms, string? name, int keep)
    {
        int c = CharacterTerms.Code(terms, name);
        return c < 0 ? keep : c;
    }

    internal static int U16(byte[] b, int o) => BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(o));

    internal static void Put(byte[] b, int o, int v)
    {
        if (v is < -128 or > 255)
            throw new FormatException($"value {v} does not fit the byte at 0x{o:X}");
        if (b[o] != (byte)v)
            b[o] = (byte)v;
    }

    /// <summary>An HP byte: the games keep HP in one byte, so a value above 255 (wide HP, docs/re/wide-hp.md) is written
    /// as 255; <see cref="CharacterExport.HpCuts"/> names every such cut in the export report (decided s220).</summary>
    internal static void PutHp(byte[] b, int o, int v) => Put(b, o, Math.Min(v, 255));

    internal static void PutU16(byte[] b, int o, int v)
    {
        if (v is < 0 or > 0xFFFF)
            throw new FormatException($"value {v} does not fit the word at 0x{o:X}");
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(o), (ushort)v);
    }
}
