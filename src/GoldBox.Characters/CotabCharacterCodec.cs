using System.Buffers.Binary;
using static GoldBox.Characters.PorCharacterCodec;

namespace GoldBox.Characters;

/// <summary>
/// Curse of the Azure Bonds DOS v1.3: the 422-byte creature record, with PoR's 63-byte items (<c>.SWG</c>) and 9-byte
/// effects (<c>.FX</c>) (docs/re/cotab-character-format.md). Same rules as <see cref="PorCharacterCodec"/>: a field is
/// written only where the document differs from the bytes. The abilities are pairs: the document's
/// <see cref="Abilities"/> are the current values (what the screens show), <see cref="Abilities.Original"/> the
/// permanent ones. Race, class, gender, alignment, status codes and the level-slot order are PoR's.
/// </summary>
public sealed class CotabCharacterCodec : ICharacterCodec
{
    public const int RecordSize = 0x1A6, MemorizedSlots = 84, SpellCount = 100;

    /// <summary>
    /// The memorised slots as the program's Memorize leaves them (<c>tpov_009d:086f</c>, run after every pick): an
    /// exchange sort on the byte without bit 7, i = 0..82, j = i..83, swapped when slot j is below slot i, so the empty
    /// slots come first and the spells follow by id. The slots are one flat list (record 0x1E + i, i = 0..83; 0 empty,
    /// the spell id, bit 7 = being memorised): no ranges per class or level, those come from the spell table. A changed
    /// list is written this way because two readers start at slot 1 (the fight's AI <c>tpov_005a:060b</c>, the script
    /// command SPELL): a spell in slot 0 is never found by them, and after the sort slot 0 is only used when all 84 are.
    /// </summary>
    public static void SortSlots(Span<byte> slots)
    {
        for (int i = 0; i < slots.Length - 1; i++)
            for (int j = i; j < slots.Length; j++)
                if ((slots[j] & 0x7F) < (slots[i] & 0x7F))
                    (slots[i], slots[j]) = (slots[j], slots[i]);
    }
    public const string FormatId = "cotab-dos", TableId = "cotab";

    public string Format => FormatId;
    public string Table => TableId;

    public CharacterDocument Decode(NativeCharacter native, string? id = null)
    {
        var r = native.Record;
        if (r.Length != RecordSize)
            throw new FormatException($"a Curse character record is {RecordSize} bytes, this one {r.Length}");
        var classes = ClassesOf(r[0x75]).Select(c =>
        {
            int s = Slot(c);
            int former = (sbyte)r[0x111 + s];
            return new ClassLevel { Class = c, Level = (sbyte)r[0x109 + s], FormerLevel = former != 0 ? former : null };
        }).ToList();
        var known = new List<int>();
        for (int i = 1; i <= SpellCount; i++)
            if (r[0x78 + i] != 0)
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
            money[CharacterTerms.Money[i]] = U16(r, 0xFB + 2 * i);
        int npc = r[0xF7];
        return new CharacterDocument
        {
            Id = id ?? Guid.NewGuid().ToString(),
            Name = PorCharacterCodec.Name(r),
            Gender = CharacterTerms.Name(CharacterTerms.Genders, r[0x119]),
            Race = CharacterTerms.Name(Races, r[0x74]),
            Alignment = CharacterTerms.Name(CharacterTerms.Alignments, r[0x11B]),
            Age = U16(r, 0x76),
            Abilities = new Abilities
            {
                Str = r[0x11], Int = r[0x13], Wis = r[0x15], Dex = r[0x17], Con = r[0x19], Cha = r[0x1B], StrExc = r[0x1C],
                Original = new Abilities
                {
                    Str = r[0x10], Int = r[0x12], Wis = r[0x14], Dex = r[0x16], Con = r[0x18], Cha = r[0x1A], StrExc = r[0x1D],
                },
            },
            Classes = classes,
            Experience = BinaryPrimitives.ReadUInt32LittleEndian(r.AsSpan(0x127)),
            HitPoints = new HitPoints { Max = r[0x78], Current = r[0x1A4], Rolled = r[0x12C] },
            Drain = r[0xE7] == 0 && r[0xE8] == 0 ? null : new Drain { Levels = r[0xE7], HitPoints = r[0xE8] },
            Money = money,
            Spells = new SpellBook
            {
                Table = TableId, Known = known, Memorized = memorized, Pending = pending,
                Slots = [.. r.AsSpan(0x12D, 15).ToArray().Select(b => (int)b)],
            },
            Saves = [.. r.AsSpan(0xDF, 5).ToArray().Select(b => (int)b)],
            ThiefSkills = [.. r.AsSpan(0xEA, 8).ToArray().Select(b => (int)b)],
            Thac0Base = 60 - r[0x73],
            ArmorClassBase = 60 - r[0x124],
            MovementBase = r[0xE4],
            Status = CharacterTerms.Name(CharacterTerms.Statuses, r[0x195]),
            Npc = npc >= 0x80 ? new NpcInfo { Morale = npc & 0x7F, TreasureShare = r[0xF8] & 7 } : null,
            Items = [.. native.Items.Select(i => DecodeItem(i, TableId))],
            Effects = [.. native.Effects.Select(e => DecodeEffect(e, TableId))],
            Appearance = new Appearance
            {
                PortraitHead = r[0x13F], PortraitBody = r[0x140], IconHead = r[0x141], IconBody = r[0x142], IconSize = r[0x144],
                IconColors = [.. r.AsSpan(0x145, 6).ToArray().Select(b => (int)b)],
            },
            Native = new NativeRecord { Format = FormatId, Record = [.. r] },
        };
    }

    /// <summary>A new Curse record: zero-filled as the program's LoadChar starts (cotab-por-import.md), with the
    /// in-play byte and a small icon.</summary>
    public static byte[] Template()
    {
        var r = new byte[RecordSize];
        r[0x196] = 1;
        r[0x144] = 1;
        return r;
    }

    public NativeCharacter Encode(CharacterDocument c)
    {
        var r = c.Native is { Format: FormatId, Record.Length: RecordSize } n ? [.. n.Record] : Template();
        var was = Decode(new NativeCharacter(r, [], []), c.Id);
        WriteName(r, c.Name);
        Put(r, 0x119, Code(CharacterTerms.Genders, c.Gender, r[0x119]));
        Put(r, 0x74, Code(Races, c.Race, r[0x74]));
        Put(r, 0x11B, Code(CharacterTerms.Alignments, c.Alignment, r[0x11B]));
        PutU16(r, 0x76, c.Age);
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
            Put(r, 0x75, ClassCode(names));
        foreach (var cl in c.Classes)
            if (Slot(cl.Class) is int s and >= 0)
            {
                Put(r, 0x109 + s, (byte)(sbyte)cl.Level);
                Put(r, 0x111 + s, (byte)(sbyte)(cl.FormerLevel ?? 0));
            }
        if (c.Experience != was.Experience)
            BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(0x127), (uint)c.Experience);
        PutHp(r, 0x78, c.HitPoints.Max); PutHp(r, 0x1A4, c.HitPoints.Current); PutHp(r, 0x12C, c.HitPoints.Rolled); // above 255: 255 (CharacterExport.HpCuts reports it)
        Put(r, 0xE7, c.Drain?.Levels ?? 0); PutHp(r, 0xE8, c.Drain?.HitPoints ?? 0);
        for (int i = 0; i < 7; i++)
            PutU16(r, 0xFB + 2 * i, c.Money.GetValueOrDefault(CharacterTerms.Money[i]));
        if (c.Spells is { } sp)
        {
            if (sp.Table != TableId && sp.Table != PorCharacterCodec.TableId)
                throw new FormatException($"{c.Name}: spell ids of table {sp.Table}, not Curse's");
            for (int i = 1; i <= SpellCount; i++)
            {
                bool k = sp.Known.Contains(i);
                if (k != (r[0x78 + i] != 0))
                    r[0x78 + i] = (byte)(k ? 1 : 0);
            }
            if (!was.Spells!.Memorized.SequenceEqual(sp.Memorized) || !was.Spells.Pending.SequenceEqual(sp.Pending))
            {
                var slots = sp.Memorized.Select(x => (byte)x).Concat(sp.Pending.Select(x => (byte)(x | 0x80))).ToArray();
                if (slots.Length > MemorizedSlots)
                    throw new FormatException($"{c.Name}: {slots.Length} memorised spells, Curse holds {MemorizedSlots}");
                r.AsSpan(0x1E, MemorizedSlots).Clear();
                slots.CopyTo(r, 0x1E);
                SortSlots(r.AsSpan(0x1E, MemorizedSlots));
            }
            if (sp.Table == TableId)
                for (int i = 0; i < 15 && i < sp.Slots.Count; i++)
                    Put(r, 0x12D + i, sp.Slots[i]);
        }
        for (int i = 0; i < 5 && i < c.Saves.Count; i++)
            Put(r, 0xDF + i, c.Saves[i]);
        for (int i = 0; i < 8 && i < c.ThiefSkills.Count; i++)
            Put(r, 0xEA + i, c.ThiefSkills[i]);
        Put(r, 0x73, 60 - c.Thac0Base);
        Put(r, 0x124, 60 - c.ArmorClassBase);
        Put(r, 0xE4, c.MovementBase);
        Put(r, 0x195, Code(CharacterTerms.Statuses, c.Status, r[0x195]));
        if (c.Npc is { } npc)
        {
            if (r[0xF7] < 0x80 || (r[0xF7] & 0x7F) != npc.Morale)
                r[0xF7] = (byte)(0x80 | npc.Morale & 0x7F);
            if ((r[0xF8] & 7) != npc.TreasureShare)
                r[0xF8] = (byte)(r[0xF8] & ~7 | npc.TreasureShare & 7);
        }
        else if (r[0xF7] >= 0x80)
            r[0xF7] = 0;
        if (c.Appearance is { } ap)
        {
            Put(r, 0x13F, ap.PortraitHead ?? r[0x13F]); Put(r, 0x140, ap.PortraitBody ?? r[0x140]);
            Put(r, 0x141, ap.IconHead); Put(r, 0x142, ap.IconBody); Put(r, 0x144, ap.IconSize);
            for (int i = 0; i < 6 && i < ap.IconColors.Count; i++)
                Put(r, 0x145 + i, ap.IconColors[i]);
        }
        Put(r, 0x14C, c.Items.Count);
        foreach (var it in c.Items)
            if (it.Table != TableId)
                throw new FormatException($"{c.Name}: an item of table {it.Table}; Curse's item ids are not mapped from it");
        // effect ids are PoR's numbering in Curse too (cotab-character-format.md "Enumerations")
        return new NativeCharacter(r, [.. c.Items.Select(i => EncodeItem(i, TableId))],
            [.. c.Effects.Select(e => EncodeEffect(e.Table == PorCharacterCodec.TableId ? e with { Table = TableId, Raw = e.Raw } : e, TableId))]);
    }
}
