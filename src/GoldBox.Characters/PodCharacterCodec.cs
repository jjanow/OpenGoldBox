using System.Buffers.Binary;
using static GoldBox.Characters.PorCharacterCodec;

namespace GoldBox.Characters;

/// <summary>
/// Pools of Darkness DOS v1.10: the 510-byte creature record (<c>CHRDATxn.SAV</c>, the roster's <c>NAME.SAV</c>;
/// docs/re/pod-records.md section 1, <c>CreatureLayout.Pod</c>), 63-byte items (<c>.THG</c>, PoR's layout) and 9-byte
/// effects (<c>.EFX</c>); docs/re/pod-characters.md section 1. SotSB's fields at PoD's places (the import PoD
/// <c>tpov_006e:10ba</c> moves them so: <c>PodSotsbImport.Moves</c>); the race byte has PoD's codes
/// (<see cref="Races"/>); class, gender, alignment, status codes and the level-slot order are PoR's. Money is three
/// words: platinum, gems, jewelry. Same rules as the other codecs: a field is written only where the document differs
/// from the bytes, so Encode(Decode(x)) == x.
/// </summary>
public sealed class PodCharacterCodec : ICharacterCodec
{
    public const int RecordSize = 0x1FE, MemorizedSlots = 141, SpellCount = 0x75;
    public const string FormatId = "pod-dos", TableId = "pod";

    /// <summary>PoD's race codes 0..6 (DS:103D: elf, half-elf, dwarf, gnome, halfling, human, monster; SotSB's less 1).</summary>
    public static IReadOnlyList<string> Races { get; } =
        ["elf", "half-elf", "dwarf", "gnome", "halfling", "human", "monster"];

    /// <summary>The money words 0x14B, 0x14D, 0x14F: platinum, gems, jewelry (PoD <c>tpov_004f:02d6</c>).</summary>
    public static IReadOnlyList<string> MoneyKinds { get; } = ["platinum", "gems", "jewelry"];

    /// <summary>The slot runs of the document's 19 slots: cleric 0x17D (7), druid 0x186 (5), magic-user 0x18F (7).</summary>
    private static readonly (int At, int Count)[] SlotRuns = [(0x17D, 7), (0x186, 5), (0x18F, 7)];

    public string Format => FormatId;
    public string Table => TableId;

    public CharacterDocument Decode(NativeCharacter native, string? id = null)
    {
        var r = native.Record;
        if (r.Length != RecordSize)
            throw new FormatException($"a PoD character record is {RecordSize} bytes, this one {r.Length}");
        var classes = ClassesOf(r[0xAE]).Select(c =>
        {
            int s = Slot(c);
            int former = (sbyte)r[0x158 + s];
            return new ClassLevel { Class = c, Level = (sbyte)r[0x151 + s], FormerLevel = former != 0 ? former : null };
        }).ToList();
        var known = new List<int>();
        for (int i = 1; i <= SpellCount; i++)
            if (r[0xB2 + i] != 0)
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
        for (int i = 0; i < 3; i++)
            money[MoneyKinds[i]] = U16(r, 0x14B + 2 * i);
        int npc = r[0x147];
        return new CharacterDocument
        {
            Id = id ?? Guid.NewGuid().ToString(),
            Name = PorCharacterCodec.Name(r),
            Gender = CharacterTerms.Name(CharacterTerms.Genders, r[0x166]),
            Race = CharacterTerms.Name(Races, r[0xAD]),
            Alignment = CharacterTerms.Name(CharacterTerms.Alignments, r[0x167]),
            Age = U16(r, 0xB0),
            Abilities = new Abilities
            {
                Str = r[0x11], Int = r[0x13], Wis = r[0x15], Dex = r[0x17], Con = r[0x19], Cha = r[0x1B], StrExc = r[0x1C],
                Original = new Abilities
                {
                    Str = r[0x10], Int = r[0x12], Wis = r[0x14], Dex = r[0x16], Con = r[0x18], Cha = r[0x1A], StrExc = r[0x1D],
                },
            },
            Classes = classes,
            Experience = BinaryPrimitives.ReadUInt32LittleEndian(r.AsSpan(0x172)),
            HitPoints = new HitPoints { Max = r[0xB2], Current = r[0x1FC], Rolled = r[0x17C] },
            Money = money,
            Spells = new SpellBook
            {
                Table = TableId, Known = known, Memorized = memorized, Pending = pending,
                Slots = [.. SlotRuns.SelectMany(s => r.AsSpan(s.At, s.Count).ToArray()).Select(b => (int)b)],
            },
            Saves = [.. r.AsSpan(0x132, 5).ToArray().Select(b => (int)b)],
            ThiefSkills = [.. r.AsSpan(0x13B, 8).ToArray().Select(b => (int)b)],
            Thac0Base = 60 - r[0xAC],
            ArmorClassBase = 60 - r[0x170],
            MovementBase = r[0x137],
            Status = CharacterTerms.Name(CharacterTerms.Statuses, r[0x1ED]),
            Npc = npc >= 0x80 ? new NpcInfo { Morale = npc & 0x7F, TreasureShare = r[0x148] & 7 } : null,
            Items = [.. native.Items.Select(DecodeItem)],
            Effects = [.. native.Effects.Select(e => DecodeEffect(e, TableId))],
            Appearance = new Appearance
            {
                IconHead = r[0x19A], IconBody = r[0x19B], IconSize = r[0x19D],
                IconColors = [.. r.AsSpan(0x19E, 6).ToArray().Select(b => (int)b)],
            },
            Native = new NativeRecord { Format = FormatId, Record = [.. r] },
        };
    }

    /// <summary>A new PoD record: zero-filled as the loader starts (PoD <c>tpov_006e:1226</c>), with the in-play byte
    /// and a small icon.</summary>
    public static byte[] Template()
    {
        var r = new byte[RecordSize];
        r[0x1EE] = 1;
        r[0x19D] = 1;
        return r;
    }

    public static CharacterItem DecodeItem(byte[] it)
    {
        if (it.Length != ItemSize)
            throw new FormatException($"a PoD item record is {ItemSize} bytes, this one {it.Length}");
        return PorCharacterCodec.DecodeItem(it, TableId);
    }

    public static byte[] EncodeItem(CharacterItem item)
    {
        if (item.Table != TableId)
            throw new FormatException($"an item of table {item.Table}; PoD's item ids are not mapped from it");
        return PorCharacterCodec.EncodeItem(item, TableId);
    }

    public NativeCharacter Encode(CharacterDocument c)
    {
        var r = c.Native is { Format: FormatId, Record.Length: RecordSize } n ? [.. n.Record] : Template();
        var was = Decode(new NativeCharacter(r, [], []), c.Id);
        WriteName(r, c.Name);
        Put(r, 0x166, Code(CharacterTerms.Genders, c.Gender, r[0x166]));
        Put(r, 0xAD, Code(Races, c.Race, r[0xAD]));
        Put(r, 0x167, Code(CharacterTerms.Alignments, c.Alignment, r[0x167]));
        PutU16(r, 0xB0, c.Age);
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
            Put(r, 0xAE, ClassCode(names));
        foreach (var cl in c.Classes)
            if (Slot(cl.Class) is int s and >= 0 and < 7)
            {
                Put(r, 0x151 + s, (byte)(sbyte)cl.Level);
                Put(r, 0x158 + s, (byte)(sbyte)(cl.FormerLevel ?? 0));
            }
        if (c.Experience != was.Experience)
            BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(0x172), (uint)c.Experience);
        PutHp(r, 0xB2, c.HitPoints.Max); PutHp(r, 0x1FC, c.HitPoints.Current); PutHp(r, 0x17C, c.HitPoints.Rolled); // above 255: 255 (CharacterExport.HpCuts reports it)
        for (int i = 0; i < 3; i++)
            PutU16(r, 0x14B + 2 * i, c.Money.GetValueOrDefault(MoneyKinds[i]));
        if (c.Spells is { } sp)
        {
            if (sp.Table != TableId)
                throw new FormatException($"{c.Name}: spell ids of table {sp.Table}, not PoD's");
            for (int i = 1; i <= SpellCount; i++)
            {
                bool k = sp.Known.Contains(i);
                if (k != (r[0xB2 + i] != 0))
                    r[0xB2 + i] = (byte)(k ? 1 : 0);
            }
            if (!was.Spells!.Memorized.SequenceEqual(sp.Memorized) || !was.Spells.Pending.SequenceEqual(sp.Pending))
            {
                var slots = sp.Memorized.Select(x => (byte)x).Concat(sp.Pending.Select(x => (byte)(x | 0x80))).ToArray();
                if (slots.Length > MemorizedSlots)
                    throw new FormatException($"{c.Name}: {slots.Length} memorised spells, PoD holds {MemorizedSlots}");
                r.AsSpan(0x1E, MemorizedSlots).Clear();
                slots.CopyTo(r, 0x1E);
                CotabCharacterCodec.SortSlots(r.AsSpan(0x1E, MemorizedSlots));
            }
            int k2 = 0;
            foreach (var (at, count) in SlotRuns)
                for (int i = 0; i < count; i++, k2++)
                    if (k2 < sp.Slots.Count)
                        Put(r, at + i, sp.Slots[k2]);
        }
        for (int i = 0; i < 5 && i < c.Saves.Count; i++)
            Put(r, 0x132 + i, c.Saves[i]);
        for (int i = 0; i < 8 && i < c.ThiefSkills.Count; i++)
            Put(r, 0x13B + i, c.ThiefSkills[i]);
        Put(r, 0xAC, 60 - c.Thac0Base);
        Put(r, 0x170, 60 - c.ArmorClassBase);
        Put(r, 0x137, c.MovementBase);
        Put(r, 0x1ED, Code(CharacterTerms.Statuses, c.Status, r[0x1ED]));
        if (c.Npc is { } npc)
        {
            if (r[0x147] < 0x80 || (r[0x147] & 0x7F) != npc.Morale)
                r[0x147] = (byte)(0x80 | npc.Morale & 0x7F);
            if ((r[0x148] & 7) != npc.TreasureShare)
                r[0x148] = (byte)(r[0x148] & ~7 | npc.TreasureShare & 7);
        }
        else if (r[0x147] >= 0x80)
            r[0x147] = 0;
        if (c.Appearance is { } ap)
        {
            Put(r, 0x19A, ap.IconHead); Put(r, 0x19B, ap.IconBody); Put(r, 0x19D, ap.IconSize);
            for (int i = 0; i < 6 && i < ap.IconColors.Count; i++)
                Put(r, 0x19E + i, ap.IconColors[i]);
        }
        Put(r, 0x1A6, c.Items.Count);
        return new NativeCharacter(r, [.. c.Items.Select(EncodeItem)],
            [.. c.Effects.Select(e => EncodeEffect(e.Table is PorCharacterCodec.TableId or CotabCharacterCodec.TableId
                or SotsbCharacterCodec.TableId ? e with { Table = TableId, Raw = e.Raw } : e, TableId))]);
    }
}
