using System.Buffers.Binary;
using GoldBox.Core.Ecl;
using static GoldBox.Characters.PorCharacterCodec;

namespace GoldBox.Characters;

/// <summary>
/// The Krynn games' character codec, one for Champions of Krynn (<see cref="CokCharacterCodec"/>), Death Knights
/// (<see cref="DkkCharacterCodec"/>) and The Dark Queen (<see cref="DqkCharacterCodec"/>): every field by the game's <see cref="CreatureLayout"/>, a field the game's record lacks left out.
/// The terms are Champions' (<see cref="CokCharacterCodec.Races"/> and the others). A field is written only where the document differs
/// from the bytes, so Encode(Decode(x)) == x.
/// </summary>
public abstract class KrynnCharacterCodec(CreatureLayout layout, string game) : ICharacterCodec
{
    public abstract string Format { get; }
    public abstract string Table { get; }

    /// <summary>A new record of the game: zero-filled but for what its create routine gives.</summary>
    protected abstract byte[] NewRecord();

    /// <summary>The last step of an encode (a record of two parts settles its second one).</summary>
    protected virtual void Finish(byte[] record, CharacterDocument character)
    {
    }

    /// <summary>The base classes of the record's class code, and back.</summary>
    protected virtual IReadOnlyList<string> ClassesOf(int code) => CokCharacterCodec.ClassesOf(code);
    protected virtual byte ClassCode(IReadOnlyCollection<string> classes) => CokCharacterCodec.ClassCode(classes);

    /// <summary>The place of a class in the record's level lists, or -1.</summary>
    protected virtual int LevelSlot(string cls) => CokCharacterCodec.Slot(cls);

    protected virtual string NameIn(byte[] record) => PorCharacterCodec.Name(record);
    protected virtual void PutName(byte[] record, string name) => WriteName(record, name);

    /// <summary>What the record's item count says.</summary>
    protected virtual int ItemCount(CharacterDocument c) => c.Items.Count;

    /// <summary>The highest spell id the record can know.</summary>
    protected virtual int SpellCount => layout.Count(CreatureField.SpellsKnown) - 1;
    protected virtual bool Knows(byte[] record, int spell) => record[At(CreatureField.SpellsKnown + spell)] != 0;
    protected virtual void SetKnown(byte[] record, int spell, bool known) => record[At(CreatureField.SpellsKnown + spell)] = (byte)(known ? 1 : 0);

    private int RecordSize => layout.RecordSize;
    private int MemorizedSlots => layout.Count(CreatureField.SpellsMemorised);
    private int At(CreatureRef f) => layout.Offset(f);

    /// <summary>The document's slot lists: cleric, druid, magic-user (the knight's are the cleric's; the third list of the record, which no
    /// class fills, rides in the native record).</summary>
    private static readonly CreatureField[] SlotLists = [CreatureField.ClericSlots, CreatureField.DruidSlots, CreatureField.MageSlots];

    /// <summary>The money words the record has, by kind.</summary>
    private IEnumerable<(string Kind, int At)> Money()
    {
        if (layout.Has(CreatureField.SmallCoins))
            for (int i = 0; i < 4; i++)
                yield return (CokCharacterCodec.MoneyKinds[i], At(CreatureField.SmallCoins + 2 * i));
        yield return (CokCharacterCodec.MoneyKinds[4], At(CreatureField.Steel));
        yield return (CokCharacterCodec.MoneyKinds[5], At(CreatureField.Gems));
        yield return (CokCharacterCodec.MoneyKinds[6], At(CreatureField.Jewelry));
    }

    private CharacterItem ItemOf(byte[] it) => it.Length == ItemSize ? PorCharacterCodec.DecodeItem(it, Table)
        : throw new FormatException($"{game}'s item record is {ItemSize} bytes, this one {it.Length}");

    private byte[] ItemBytes(CharacterItem item) => item.Table == Table ? PorCharacterCodec.EncodeItem(item, Table)
        : throw new FormatException($"an item of table {item.Table}; {game}'s item ids are not mapped from it");

    public CharacterDocument Decode(NativeCharacter native, string? id = null)
    {
        var r = native.Record;
        if (r.Length != RecordSize)
            throw new FormatException($"{game}'s character record is {RecordSize} bytes, this one {r.Length}");
        var classes = ClassesOf(r[At(CreatureField.Class)]).Select(c =>
        {
            int s = LevelSlot(c);
            int former = (sbyte)r[At(CreatureField.LevelsOld + s)];
            return new ClassLevel { Class = c, Level = (sbyte)r[At(CreatureField.Levels + s)], FormerLevel = former != 0 ? former : null };
        }).ToList();
        var known = new List<int>();
        for (int i = 1; i <= SpellCount; i++)
            if (Knows(r, i))
                known.Add(i);
        var memorized = new List<int>();
        var pending = new List<int>();
        for (int i = 0; i < MemorizedSlots; i++)
        {
            int s = r[At(CreatureField.SpellsMemorised + i)];
            if (s != 0)
                (s >= 0x80 ? pending : memorized).Add(s & 0x7F);
        }
        var money = new SortedDictionary<string, int>();
        foreach (var (kind, at) in Money())
            money[kind] = U16(r, at);
        Abilities Ability(CreatureField six, CreatureField exceptional) => new()
        {
            Str = r[At(six)], Int = r[At(six + 1)], Wis = r[At(six + 2)], Dex = r[At(six + 3)], Con = r[At(six + 4)], Cha = r[At(six + 5)],
            StrExc = r[At(exceptional)],
        };
        int? Portrait(CreatureField f) => layout.Has(f) ? r[At(f)] : null;
        int npc = r[At(CreatureField.Npc)];
        return new CharacterDocument
        {
            Id = id ?? Guid.NewGuid().ToString(),
            Name = NameIn(r),
            Gender = CharacterTerms.Name(CharacterTerms.Genders, r[At(CreatureField.Gender)]),
            Race = CharacterTerms.Name(CokCharacterCodec.Races, r[At(CreatureField.Race)]),
            Alignment = CharacterTerms.Name(CharacterTerms.Alignments, r[At(CreatureField.Alignment)]),
            Age = U16(r, At(CreatureField.Age)),
            Abilities = Ability(CreatureField.Abilities, CreatureField.StrengthExceptional) with
            {
                Original = Ability(CreatureField.AbilitiesPermanent, CreatureField.StrengthExceptionalPermanent),
            },
            Classes = classes,
            Experience = BinaryPrimitives.ReadUInt32LittleEndian(r.AsSpan(At(CreatureField.Experience))),
            HitPoints = new HitPoints { Max = r[At(CreatureField.HpMax)], Current = r[At(CreatureField.Hp)], Rolled = r[At(CreatureField.HpRolled)] },
            Drain = !layout.Has(CreatureField.DrainLevels) || r[At(CreatureField.DrainLevels)] == 0 && r[At(CreatureField.DrainHp)] == 0 ? null
                : new Drain { Levels = r[At(CreatureField.DrainLevels)], HitPoints = r[At(CreatureField.DrainHp)] },
            Money = money,
            Spells = new SpellBook
            {
                Table = Table, Known = known, Memorized = memorized, Pending = pending,
                Slots = [.. SlotLists.SelectMany(f => r.AsSpan(At(f), layout.Count(f)).ToArray()).Select(b => (int)b)],
            },
            Saves = [.. r.AsSpan(At(CreatureField.Saves), 5).ToArray().Select(b => (int)b)],
            ThiefSkills = [.. r.AsSpan(At(CreatureField.ThiefSkills), 8).ToArray().Select(b => (int)b)],
            Thac0Base = 60 - r[At(CreatureField.Thac0Base)],
            ArmorClassBase = 60 - r[At(CreatureField.AcBase)],
            MovementBase = r[At(CreatureField.MovementBase)],
            Status = CharacterTerms.Name(CharacterTerms.Statuses, r[At(CreatureField.Status)]),
            Npc = npc >= 0x80 ? new NpcInfo
            {
                Morale = npc & 0x7F,
                TreasureShare = layout.Has(CreatureField.TreasureShare) ? r[At(CreatureField.TreasureShare)] & 7 : 0,
            } : null,
            Items = [.. native.Items.Select(i => ItemOf(i))],
            Effects = [.. native.Effects.Select(e => DecodeEffect(e, Table))],
            Appearance = new Appearance
            {
                PortraitHead = Portrait(CreatureField.PortraitHead), PortraitBody = Portrait(CreatureField.PortraitBody),
                IconHead = Portrait(CreatureField.IconHead) ?? 0, IconBody = r[At(CreatureField.IconBody)],
                IconSize = Portrait(CreatureField.IconSize) ?? 0,
                IconColors = layout.Has(CreatureField.IconColours) ? [.. r.AsSpan(At(CreatureField.IconColours), 6).ToArray().Select(b => (int)b)] : [],
            },
            Krynn = r[At(CreatureField.KnightOrder)] == 0 && r[At(CreatureField.Deity)] == 0 && r[At(CreatureField.Robe)] == 0
                ? null : new KrynnInfo
            {
                Order = CokCharacterCodec.Term(CharacterTerms.KnightOrders, r[At(CreatureField.KnightOrder)]),
                Deity = CokCharacterCodec.Term(CharacterTerms.Deities, r[At(CreatureField.Deity)]),
                Robe = CokCharacterCodec.Term(CharacterTerms.Robes, r[At(CreatureField.Robe)]),
            },
            MagicResistance = r[At(CreatureField.MagicResistance)] != 0 ? r[At(CreatureField.MagicResistance)] : null,
            Native = new NativeRecord { Format = Format, Record = [.. r] },
        };
    }

    public NativeCharacter Encode(CharacterDocument c)
    {
        var r = c.Native is { } n && n.Format == Format && n.Record.Length == RecordSize ? [.. n.Record] : NewRecord();
        var was = Decode(new NativeCharacter(r, [], []), c.Id);
        PutName(r, c.Name);
        Put(r, At(CreatureField.Gender), Code(CharacterTerms.Genders, c.Gender, r[At(CreatureField.Gender)]));
        Put(r, At(CreatureField.Race), Code(CokCharacterCodec.Races, c.Race, r[At(CreatureField.Race)]));
        Put(r, At(CreatureField.Alignment), Code(CharacterTerms.Alignments, c.Alignment, r[At(CreatureField.Alignment)]));
        PutU16(r, At(CreatureField.Age), c.Age);
        var a = c.Abilities;
        var o = a.Original ?? a;
        int[] cur = [a.Str, a.Int, a.Wis, a.Dex, a.Con, a.Cha], perm = [o.Str, o.Int, o.Wis, o.Dex, o.Con, o.Cha];
        for (int i = 0; i < 6; i++)
        {
            Put(r, At(CreatureField.AbilitiesPermanent + i), perm[i]);
            Put(r, At(CreatureField.Abilities + i), cur[i]);
        }
        Put(r, At(CreatureField.StrengthExceptional), a.StrExc);
        Put(r, At(CreatureField.StrengthExceptionalPermanent), o.StrExc);
        var names = c.Classes.Select(x => x.Class).ToList();
        if (!was.Classes.Select(x => x.Class).SequenceEqual(names))
            Put(r, At(CreatureField.Class), ClassCode(names));
        foreach (var cl in c.Classes)
            if (LevelSlot(cl.Class) is int s and >= 0)
            {
                Put(r, At(CreatureField.Levels + s), (byte)(sbyte)cl.Level);
                Put(r, At(CreatureField.LevelsOld + s), (byte)(sbyte)(cl.FormerLevel ?? 0));
            }
        if (c.Experience != was.Experience)
            BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(At(CreatureField.Experience)), (uint)c.Experience);
        // above 255: 255 (CharacterExport.HpCuts reports it)
        PutHp(r, At(CreatureField.HpMax), c.HitPoints.Max);
        PutHp(r, At(CreatureField.Hp), c.HitPoints.Current);
        PutHp(r, At(CreatureField.HpRolled), c.HitPoints.Rolled);
        if (layout.Has(CreatureField.DrainLevels))
        {
            Put(r, At(CreatureField.DrainLevels), c.Drain?.Levels ?? 0);
            PutHp(r, At(CreatureField.DrainHp), c.Drain?.HitPoints ?? 0);
        }
        Put(r, At(CreatureField.KnightOrder), CokCharacterCodec.TermCode(CharacterTerms.KnightOrders, c.Krynn?.Order, "knightly order", game));
        Put(r, At(CreatureField.Deity), CokCharacterCodec.TermCode(CharacterTerms.Deities, c.Krynn?.Deity, "deity", game));
        Put(r, At(CreatureField.Robe), CokCharacterCodec.TermCode(CharacterTerms.Robes, c.Krynn?.Robe, "mage's robe", game));
        Put(r, At(CreatureField.MagicResistance), c.MagicResistance ?? 0);
        foreach (var (kind, at) in Money())
            PutU16(r, at, c.Money.GetValueOrDefault(kind));
        if (c.Spells is { } sp)
        {
            if (sp.Table != Table)
                throw new FormatException($"{c.Name}: spell ids of table {sp.Table}, not {game}'s");
            for (int i = 1; i <= SpellCount; i++)
            {
                bool k = sp.Known.Contains(i);
                if (k != Knows(r, i))
                    SetKnown(r, i, k);
            }
            if (!was.Spells!.Memorized.SequenceEqual(sp.Memorized) || !was.Spells.Pending.SequenceEqual(sp.Pending))
            {
                var slots = sp.Memorized.Select(x => (byte)x).Concat(sp.Pending.Select(x => (byte)(x | 0x80))).ToArray();
                if (slots.Length > MemorizedSlots)
                    throw new FormatException($"{c.Name}: {slots.Length} memorised spells, {game} holds {MemorizedSlots}");
                r.AsSpan(At(CreatureField.SpellsMemorised), MemorizedSlots).Clear();
                slots.CopyTo(r, At(CreatureField.SpellsMemorised));
                // tpov_009a:0fb2: Curse's sort over the memorised slots
                CotabCharacterCodec.SortSlots(r.AsSpan(At(CreatureField.SpellsMemorised), MemorizedSlots));
            }
            int k2 = 0;
            foreach (var list in SlotLists)
                for (int i = 0; i < layout.Count(list); i++, k2++)
                    if (k2 < sp.Slots.Count)
                        Put(r, At(list + i), sp.Slots[k2]);
        }
        for (int i = 0; i < 5 && i < c.Saves.Count; i++)
            Put(r, At(CreatureField.Saves + i), c.Saves[i]);
        for (int i = 0; i < 8 && i < c.ThiefSkills.Count; i++)
            Put(r, At(CreatureField.ThiefSkills + i), c.ThiefSkills[i]);
        Put(r, At(CreatureField.Thac0Base), 60 - c.Thac0Base);
        Put(r, At(CreatureField.AcBase), 60 - c.ArmorClassBase);
        Put(r, At(CreatureField.MovementBase), c.MovementBase);
        Put(r, At(CreatureField.Status), Code(CharacterTerms.Statuses, c.Status, r[At(CreatureField.Status)]));
        if (c.Npc is { } npc)
        {
            if (r[At(CreatureField.Npc)] < 0x80 || (r[At(CreatureField.Npc)] & 0x7F) != npc.Morale)
                r[At(CreatureField.Npc)] = (byte)(0x80 | npc.Morale & 0x7F);
            if (layout.Has(CreatureField.TreasureShare) && At(CreatureField.TreasureShare) is var share && (r[share] & 7) != npc.TreasureShare)
                r[share] = (byte)(r[share] & ~7 | npc.TreasureShare & 7);
        }
        else if (r[At(CreatureField.Npc)] >= 0x80)
            r[At(CreatureField.Npc)] = 0;
        if (c.Appearance is { } ap)
        {
            if (layout.Has(CreatureField.PortraitHead))
            {
                Put(r, At(CreatureField.PortraitHead), ap.PortraitHead ?? r[At(CreatureField.PortraitHead)]);
                Put(r, At(CreatureField.PortraitBody), ap.PortraitBody ?? r[At(CreatureField.PortraitBody)]);
            }
            Put(r, At(CreatureField.IconBody), ap.IconBody);
            if (layout.Has(CreatureField.IconHead))
                Put(r, At(CreatureField.IconHead), ap.IconHead);
            if (layout.Has(CreatureField.IconSize))
                Put(r, At(CreatureField.IconSize), ap.IconSize);
            for (int i = 0; i < 6 && i < ap.IconColors.Count && layout.Has(CreatureField.IconColours); i++)
                Put(r, At(CreatureField.IconColours + i), ap.IconColors[i]);
        }
        Put(r, At(CreatureField.ItemCount), ItemCount(c));
        Finish(r, c);
        return new NativeCharacter(r, [.. c.Items.Select(ItemBytes)],
            [.. c.Effects.Select(e => e.Table == Table ? PorCharacterCodec.EncodeEffect(e, Table)
                : throw new FormatException($"{c.Name}: an effect of table {e.Table}; {game}'s effect ids are not mapped from it"))]);
    }
}
