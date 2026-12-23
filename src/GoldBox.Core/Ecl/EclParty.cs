namespace GoldBox.Core.Ecl;

/// <summary>
/// One party member as the ECL VM sees it: the creature record (PoR 285 bytes, docs/re/character-format.md; SotSB
/// 439 bytes, <see cref="Profiles.EclProfile.RecordSize"/>) and the
/// 63-byte item records it carries (docs/re/item-format.md). The VM reads and writes record bytes only through the
/// $6B00-area redirection table and the opcodes the spec reads from the program (PARTYSTR, PSURPRISE, FINDITEM).
/// </summary>
public sealed class EclCharacter
{
    public const int RecordSize = 0x11D;
    /// <summary>SotSB's record (docs/re/survey-sotsb.md section 5).</summary>
    public const int SotsbRecordSize = 0x1B7;
    public const int ItemRecordSize = 63;
    /// <summary>Longest name the record holds (Pascal string at offset 0, 16 bytes).</summary>
    public const int MaxNameLength = 15;

    public const int EffectRecordSize = 9;

    public byte[] Record { get; }
    public List<byte[]> Items { get; } = [];
    /// <summary>
    /// The 9-byte effect records (docs/re/item-format.md "Effect record"), in list order. Byte 0 is the effect id;
    /// the encounter menu's speed rule (GAME.OVR 0x9484) tests ids 0x27 and 0x2A.
    /// </summary>
    public List<byte[]> Effects { get; } = [];

    /// <summary>True when an effect with this id is in <see cref="Effects"/> (START.EXE 00BA:2199 walks the list).</summary>
    public bool HasEffect(byte id) => Effects.Any(e => e.Length > 0 && e[0] == id);

    /// <param name="record">Initial bytes (cut or zero-padded to <paramref name="recordSize"/>).</param>
    /// <param name="recordSize">The dialect's record size (<see cref="Profiles.EclProfile.RecordSize"/>).</param>
    /// <param name="layout">Where the game keeps each field; by default the layout for <paramref name="recordSize"/>
    /// (<see cref="CreatureLayout.ForSize"/>; SotSB's leaves out the bytes no routine pins).</param>
    public EclCharacter(byte[]? record = null, int recordSize = RecordSize, CreatureLayout? layout = null)
    {
        Record = new byte[recordSize];
        if (record is not null)
            record.AsSpan(0, Math.Min(record.Length, recordSize)).CopyTo(Record);
        Layout = layout ?? CreatureLayout.ForSize(recordSize);
    }

    /// <summary>The game's record layout (docs/multi-game.md "The plan" 3), or null for a record size no layout has.</summary>
    public CreatureLayout? Layout { get; }

    /// <summary>The record by Pools of Darkness' offsets (<see cref="PodRecordView"/>), writes as through <see cref="this[int]"/>.</summary>
    public PodRecordView Pools => _pools ??= new(Record, this);

    /// <summary>The record by Pools of Darkness' offsets, writes as to the <see cref="Record"/> array.</summary>
    public PodRecordView PoolsRecord => _poolsRecord ??= new(Record);

    private PodRecordView? _pools, _poolsRecord;

    /// <summary>True when the character has the spell in the book, in any game's form (a byte a spell, or Dark Queen's bits).</summary>
    public bool KnowsSpell(int spell) => Record.Length == DqkRecord.Size ? DqkRecord.Knows(Record, spell)
        : spell > 0 && Layout is { } l && spell < l.Count(CreatureField.SpellsKnown) && this[CreatureField.SpellsKnown + spell] != 0;

    /// <summary>Puts the spell in the book or takes it out (<see cref="KnowsSpell"/>).</summary>
    public void SetKnowsSpell(int spell, bool known)
    {
        if (Record.Length == DqkRecord.Size)
            DqkRecord.SetKnown(Record, spell, known);
        else
            this[CreatureField.SpellsKnown + spell] = (byte)(known ? 1 : 0);
    }

    /// <summary>The byte offset of a field in this record's layout.</summary>
    /// <exception cref="CreatureFieldException">No layout, or the layout has no such field.</exception>
    public int OffsetOf(CreatureRef field) =>
        (Layout ?? throw new CreatureFieldException($"no creature layout for a {Record.Length}-byte record ({field})")).Offset(field);

    /// <summary>A record byte by offset: the VM's character view and redirection tables (profile-driven) and raw copies.</summary>
    public byte this[int offset]
    {
        get => Record[offset];
        set
        {
            if (_wide is not null)
                ByteWriteAt(offset);
            Record[offset] = value;
        }
    }

    /// <summary>A record byte by field (<see cref="CreatureField"/>, or <c>field + i</c> for element i).</summary>
    public byte this[CreatureRef field]
    {
        get => Record[OffsetOf(field)];
        set => this[OffsetOf(field)] = value;
    }

    // ---- Wide hit points (backlog step 20, docs/re/wide-hp.md section 3) ----
    // Every Gold Box program keeps current, maximum and rolled HP in one record byte. The engine has no cap
    // (decided s220): a value above 255 lives in this side store and the record byte holds 255 (a saturated
    // mirror), so code still reading the byte sees "at least 255", never a wrapped number.

    /// <summary>PoR's offsets, used when a record has no layout (current, maximum, rolled).</summary>
    private const int PorHp = 0x11B, PorHpMax = 0x32, PorHpRolled = 0xB1, PorDrainHp = 0x75;

    /// <summary>The slot of the drain byte: the HP lost to level drains (PoR to CoK), or the maximum before a drain
    /// (PoD, Death Knights).</summary>
    private const int DrainSlot = 3, Slots = 4;

    /// <summary>Side values above 255, by slot 0 current, 1 maximum, 2 rolled, 3 drain; null when every slot fits its byte.</summary>
    private int?[]? _wide;

    /// <summary>
    /// When set, a byte write at an HP offset while that field holds a wide value throws instead of clearing it (and a
    /// read after a raw <see cref="Record"/> write there throws): a missed site then fails loudly instead of losing hit
    /// points (wide-hp.md section 3, point 2). On by default in Debug builds (tests, development runs), off in Release.
    /// </summary>
    public static bool WideHpGuard { get; set; } = GuardDefault;

#if DEBUG
    private const bool GuardDefault = true;
#else
    private const bool GuardDefault = false;
#endif

    /// <summary>True when any of the HP fields (the drain byte included) holds a value above 255.</summary>
    public bool HasWideHp => _wide is not null && (GetHp(0) > 255 || GetHp(1) > 255 || GetHp(2) > 255
        || (_wide?[DrainSlot] is not null && GetHp(DrainSlot) > 255));

    private int HpOffset(int slot)
    {
        if (slot == DrainSlot)
            return Layout is not { } d ? PorDrainHp : d.Offset(d.Has(CreatureField.HpHighest) ? CreatureField.HpHighest : CreatureField.DrainHp);
        var f = slot switch { 0 => CreatureField.Hp, 1 => CreatureField.HpMax, _ => CreatureField.HpRolled };
        if (Layout is { } l && l.Has(f))
            return l.Offset(f);
        return slot switch { 0 => PorHp, 1 => PorHpMax, _ => PorHpRolled };
    }

    private void ByteWriteAt(int offset)
    {
        for (int slot = 0; slot < Slots; slot++)
        {
            if (_wide![slot] is null || HpOffset(slot) != offset)
                continue;
            if (WideHpGuard)
                throw new InvalidOperationException(
                    $"byte write at HP offset 0x{offset:X} while it holds {_wide[slot]} (use the int HP properties)");
            _wide[slot] = null;
        }
    }

    private int GetHp(int slot)
    {
        int off = HpOffset(slot);
        if (_wide?[slot] is not { } w)
            return Record[off];
        if (Record[off] == 255)
            return w;
        // The byte changed under the side value: a raw write to Record (program-faithful ports write the array). The
        // byte is then the truth, as a byte write through the indexer makes it; under the guard it is a missed site.
        if (WideHpGuard)
            throw new InvalidOperationException(
                $"raw record write at HP offset 0x{off:X} ({Record[off]}) while it held {w} (use the int HP properties)");
        _wide[slot] = null;
        return Record[off];
    }

    private void SetHp(int slot, int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        int off = HpOffset(slot);
        if (value <= 255)
        {
            if (_wide is not null)
                _wide[slot] = null;
            Record[off] = (byte)value;
            return;
        }
        (_wide ??= new int?[Slots])[slot] = value;
        Record[off] = 255;
    }

    /// <summary>Current hit points, with no cap (the record byte holds 255 above 255).</summary>
    public int Hp { get => GetHp(0); set => SetHp(0, value); }

    /// <summary>Maximum hit points, with no cap.</summary>
    public int HpMax { get => GetHp(1); set => SetHp(1, value); }

    /// <summary>The heals' line says "fully" at the most hit points (PoR START 0x2EEA, Death Knights <c>tpov_00cf:2813</c>).</summary>
    public bool FullyHealed => Hp == HpMax;

    /// <summary>Rolled hit points (maximum without Constitution), with no cap.</summary>
    public int HpRolled { get => GetHp(2); set => SetHp(2, value); }

    /// <summary>Hit points lost to level drains and not given back yet (PoR 0x75, Curse 0xE8, SotSB 0xF1, CoK 0xD9), with
    /// no cap. PoD and Death Knights keep <see cref="HpMaxBeforeDrain"/> instead.</summary>
    public int DrainedHp { get => GetHp(DrainSlot); set => SetHp(DrainSlot, value); }

    /// <summary>PoD 0x17A, Death Knights 0x6A: the maximum hit points before a level drain, with no cap.</summary>
    public int HpMaxBeforeDrain { get => GetHp(DrainSlot); set => SetHp(DrainSlot, value); }

    /// <summary>Which HP field (0 current, 1 maximum, 2 rolled) sits at a record offset, or -1 for none.</summary>
    private int HpSlotAt(int offset)
    {
        for (int slot = 0; slot < 3; slot++)
            if (HpOffset(slot) == offset)
                return slot;
        return -1;
    }

    /// <summary>The HP value of the field at <paramref name="offset"/> (wide when set), or null when the offset is
    /// not one of the three HP fields (ECL record windows, wide-hp.md section 3 point 6).</summary>
    public int? HpAt(int offset) => HpSlotAt(offset) is var s and >= 0 ? GetHp(s) : null;

    /// <summary>Sets the HP field at <paramref name="offset"/> through its int property (no wrap); false when the
    /// offset is not one of the three HP fields.</summary>
    public bool SetHpAt(int offset, int value)
    {
        int s = HpSlotAt(offset);
        if (s < 0)
            return false;
        SetHp(s, value);
        return true;
    }

    /// <summary>Copies the three HP fields, wide values included (record copies: monsters, loaders), and the drain value
    /// when it is wide.</summary>
    public void CopyHpFrom(EclCharacter other)
    {
        Hp = other.Hp;
        HpMax = other.HpMax;
        HpRolled = other.HpRolled;
        if (other._wide?[DrainSlot] is not null)
            SetHp(DrainSlot, other.GetHp(DrainSlot));
        else if (_wide is not null)
            _wide[DrainSlot] = null; // the record byte is the value
    }

    public ushort Word(int offset) => (ushort)(Record[offset] | (Record[offset + 1] << 8));

    public void SetWord(int offset, ushort value)
    {
        Record[offset] = (byte)value;
        Record[offset + 1] = (byte)(value >> 8);
    }

    /// <summary>The u16 starting at a field's element (two bytes in a row in every layout: words, coin counts).</summary>
    public ushort Word(CreatureRef field) => Word(OffsetOf(field));

    public void SetWord(CreatureRef field, ushort value) => SetWord(OffsetOf(field), value);

    /// <summary>The u32 starting at a field (experience).</summary>
    public uint DWord(CreatureRef field) =>
        System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(Record.AsSpan(OffsetOf(field), 4));

    public void SetDWord(CreatureRef field, uint value) =>
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(Record.AsSpan(OffsetOf(field), 4), value);

    /// <summary>The name of a raw record (Pascal string at offset 0; Dark Queen a C string at 0x68), as <see cref="Name"/>.</summary>
    public static string NameOf(byte[] record)
    {
        if (record.Length == DqkRecord.Size)
            return DqkRecord.Name(record);
        int n = record.Length == 0 ? 0 : Math.Min(Math.Min((int)record[0], MaxNameLength), record.Length - 1);
        var c = new char[n];
        for (int i = 0; i < n; i++)
            c[i] = (char)record[1 + i];
        return new string(c);
    }

    /// <summary>The name in a sentence or a title: some shipped names end in a space ("GARIN "), which would part it from what follows.</summary>
    public string NameInText => Name.TrimEnd();

    /// <summary>Name: Pascal string at offset 0 (length byte ≤ 15, then the characters, rest zero); Dark Queen: a C string at 0x68.</summary>
    public string Name
    {
        get
        {
            if (Record.Length == DqkRecord.Size)
                return DqkRecord.Name(Record);
            int n = Math.Min((int)Record[0], MaxNameLength);
            var c = new char[n];
            for (int i = 0; i < n; i++)
                c[i] = (char)Record[1 + i];
            return new string(c);
        }
        set
        {
            var s = value.Length > MaxNameLength ? value[..MaxNameLength] : value;
            if (Record.Length == DqkRecord.Size)
            {
                DqkRecord.SetName(Record, s);
                return;
            }
            Array.Clear(Record, 0, 1 + MaxNameLength);
            Record[0] = (byte)s.Length;
            for (int i = 0; i < s.Length; i++)
                Record[1 + i] = (byte)s[i];
        }
    }
}

/// <summary>
/// The party list (DS:5D96) and the current character (DS:5D92). Attach to <see cref="EclMemory.Party"/>; without
/// a party, record reads and the party opcodes fall back to cells / host answers and are logged.
/// </summary>
public sealed class EclParty
{
    public List<EclCharacter> Members { get; } = [];

    /// <summary>
    /// 0-based index of the current character, or -1 for none. The first member is current after a save is loaded
    /// (PoR GAME.OVR 0x1FB99).
    /// </summary>
    public int CurrentIndex { get; set; } = -1;

    public EclCharacter? Current => CurrentIndex >= 0 && CurrentIndex < Members.Count ? Members[CurrentIndex] : null;

    /// <summary>
    /// DS:4436: the character the player had selected, stored each time the area loop reads a command (GAME.OVR 0x40EA,
    /// 0x4188; <see cref="EclVm.CommandRead"/>). EXIT and PROGRAM restore it when <see cref="ChangedByScript"/> is set.
    /// </summary>
    public EclCharacter? Selected { get; set; }

    /// <summary>DS:4430: set by LOADCHAR; EXIT (0xDAC) and PROGRAM (0x3B5C) then restore <see cref="Selected"/> and clear it.</summary>
    public bool ChangedByScript { get; set; }

    /// <summary>Makes <paramref name="c"/> current (by reference); null or a record no longer listed gives no current character.</summary>
    public void SetCurrent(EclCharacter? c) => CurrentIndex = c is null ? -1 : Members.IndexOf(c);
}
