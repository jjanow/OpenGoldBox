using GoldBox.Core.Ecl.Profiles;

namespace GoldBox.Core.Ecl;

/// <summary>
/// Pools of Darkness's VM memory (docs/re/pod-ecl.md section 1): the 1,024-byte global area at $0001–$0400 (byte n at
/// VM n + 1), the current character's 510-byte record at $0401–$0800 and the script at $8000–$9DFF, all bytes. Each
/// access is 1 byte for a type byte below 2, else a little-endian word (overlapping); the type is the one the handler
/// passes (<see cref="ReadTyped"/>, <see cref="WriteTyped"/>). Any other address reads 0 and ignores writes. The
/// program variables the special cells reach are properties here: DS:A9F3–A9F7 are <see cref="Position"/> (x, y,
/// facing, wall ahead, event byte), DS:880C / 880D <see cref="GameMode"/> / <see cref="PreviousGameMode"/>.
/// </summary>
public sealed partial class EclMemory
{
    /// <summary>Size of PoD's global area (DS:87F8).</summary>
    public const int PodGlobalSize = 0x400;

    private readonly bool _pod;
    /// <summary>The global area plus the byte a word access at $0400 touches (a heap neighbour in the program: machine artifact, s193).</summary>
    private readonly byte[] _podGlobals = [];

    /// <summary>PoD's global area (byte n = VM n + 1); empty for the other dialects.</summary>
    public Span<byte> PodGlobals => _pod ? _podGlobals.AsSpan(0, PodGlobalSize) : Span<byte>.Empty;

    /// <summary>PoD DS:A9F2, cleared by the $001A and $0022 writes (a $001A write with it set redraws the view): the Area view toggle (pod-explore.md section 3, mode 4).</summary>
    public byte PodA9F2 { get; set; }

    /// <summary>PoD DS:A9F8: the loaded wall-set block (LOADFILES; a $0022 write of 0 forgets it).</summary>
    public ushort PodWallSet { get; set; }

    /// <summary>PoD DS:82E6..: the effect countdown's per-member flags (<c>tpov_00b2:0000</c>), kept across calls in game
    /// mode 2 only (<see cref="Explore.PodExplore.CountDownEffects"/>).</summary>
    public bool[]? PodEffectFlags { get; set; }

    /// <summary>PoD: the game's camp state (rest time, DS:82E6's flags as one store): set by the game host, the clock
    /// <c>tpov_00b2:02e7</c> then runs as <see cref="Game.PodClock.Advance"/> on it (docs/re/pod-explore.md "Host wiring").</summary>
    public Game.CampState? PodCamp { get; set; }

    /// <summary>PoD DS:9CFE: a clock carry passed a year (set by <c>tpov_00b2:01e9</c>); the after-fight ageing test reads
    /// it and clears it at its end (tpov_005f:06fe := 0); the start-up and the reset clear it (tpov_0079:076c / :0a4c := 0,
    /// <see cref="Game.PodStart.Apply"/>); tpov_00b2:02a1 := 1 is the clock carry (s215 W3).</summary>
    public bool PodYearCarried
    {
        get => SotsbAgeChanged.Value != 0; // one cell with the ageing's flag (PoD tpov_005f:03e1 reads it; s176 merge)
        set => SotsbAgeChanged.Value = (byte)(value ? 1 : 0);
    }

    /// <summary>PoD DS:C589: the "moved" flag the $0011 / $0034 / $0035 writes and CALL 2 set; CALL 1 tests and clears it.</summary>
    public byte PodMoved { get; set; }

    /// <summary>
    /// The square and facing on PoD's position line (<c>tpov_00ec:301c</c>) while a script's writes to them ($0011, $0034,
    /// $0035, CALL 2) are not drawn yet; null when the line shows the live position. The program draws the line only at
    /// fixed points (callers of <c>:301c</c>: LOADFILES, CALL 1's redraw, the command routine <c>tpov_0068:0214</c>, the
    /// camp, the start menu, the redraw <c>tpov_00ec:2ed1</c> that ends COMBAT); PICTURE, PRINTCLR, SETUPMON and WAITKEY
    /// do not. DOSBox-X s190: block 75's 8B53 sets facing W before Xoham's page; the line keeps "8,8 S" as COMBAT drew it.
    /// </summary>
    public (byte X, byte Y, byte Facing)? PodLineHeld { get; private set; }

    /// <summary>A position write the line does not show yet: the line as drawn is kept (<see cref="PodLineHeld"/>).</summary>
    public void PodLineHold() => PodLineHeld ??= (Position.X, Position.Y, Position.Facing);

    /// <summary>The program drew the position line (<c>tpov_00ec:301c</c>): it shows the live position again.</summary>
    public void PodLineDrawn() => PodLineHeld = null;

    /// <summary>
    /// A program routine the PoD memory calls (the oracle's names, tools/scripts/pod_vm_memory_oracle.py): "redraw"
    /// (<c>tpov_010e:0000</c>), "tpov_017e:004b" (v, 2) (the picture-set load), "root:3acd" / "root:3b54" (palette),
    /// "tpov_00ec:2ed1", and "effect_test" (member index, 5) for the $0010 walk.
    /// </summary>
    public event Action<string, int[]>? PodRoutine;

    private void PodCall(string name, params int[] args) => PodRoutine?.Invoke(name, args);

    /// <summary>The program's region classifier <c>tpov_0055:05b3</c> (OVR 0x6B9E): 0 globals, 1 record window, 2 script, 4 none.
    /// Dark Queen's (0x40637) is the same with a longer script area.</summary>
    public int PodRegionClass(ushort a) => a switch
    {
        >= 0x0001 and <= 0x0400 => 0,
        >= 0x0401 and <= 0x0800 => 1,
        >= 0x8000 when a - 0x8000 < _script.Length => 2,
        _ => 4,
    };

    private byte[]? PodRecord(ushort a)
    {
        var c = Party?.Current;
        if (c is null)
            Diag($"(b) ${a:X4}: the record window has no current character (the program has no nil check): 0 / nothing");
        return c?.Record;
    }

    private ushort? PodCell(ushort a) => PodRegionClass(a) switch
    {
        0 => _podGlobals[a - 1],
        1 when _dqk => DqkWindowRead(a),
        1 => PodRecord(a) is { } r && a - 0x401 < r.Length ? r[a - 0x401] : null,
        2 => _script[a - 0x8000],
        _ => null,
    };

    /// <summary>
    /// The reader <c>tpov_0055:0929</c> (OVR 0x6F14), pushed (address, type): the special cells first (sections 1.3), which
    /// ignore the width; then 1 or 2 bytes of the region; 0 for any other address.
    /// </summary>
    public ushort ReadTyped(ushort a, byte type)
    {
        if (_dkk)
            return DkkRead(a, type);
        if (!_pod)
            return Read(a);
        bool word = type >= 2;
        switch (PodRegionClass(a))
        {
            case 0:
                switch (a)
                {
                    // The current member's place. Two scripts keep it to come back to who was picked, but nothing in the program ever sets it, so
                    // the stone at the queen's bell always flew by the first member's dexterity (docs/re/original-bugs.md).
                    case 0x000D when _dqk: return (ushort)Math.Max(Party?.CurrentIndex ?? 0, 0);
                    case 0x0010:
                    {
                        // Some list member has effect 5 (tpov_00ec:27c1, the routine 0x3F uses); the walk stops at the first hit.
                        if (Party is { } p)
                            for (int i = 0; i < p.Members.Count; i++)
                            {
                                PodCall("effect_test", i, 5);
                                if (p.Members[i].HasEffect(5))
                                    return 1;
                            }
                        return 0;
                    }
                    case 0x0011: return (ushort)(_podGlobals[0x21] != 0 ? Position.Facing >> 1 : Position.Facing);
                    case 0x0023: return Position.Facing;
                    case 0x002D: return Position.EventByte;   // DS:A9F7 (tpov_012a:06bc): the event byte
                    case 0x0032: return Position.WallAhead;   // DS:A9F6 (tpov_012a:05b9)
                    case 0x0034: return (ushort)(sbyte)Position.X;
                    case 0x0035: return (ushort)(sbyte)Position.Y;
                    case 0x003D when _dqk: return (ushort)(DqkBackdropBits?.Invoke((sbyte)Position.X, (sbyte)Position.Y) ?? 0); // 0x610E7
                }
                if (word && a == 0x0400)
                    Diag("(b) word read at $0400 touches one byte past the global area (a heap neighbour)");
                return word ? (ushort)(_podGlobals[a - 1] | (_podGlobals[a] << 8)) : HpByteRead(a, _podGlobals[a - 1]);
            case 1 when _dqk:
                return DqkWindowRead(a);
            case 1:
            {
                // tpov_0055:05ff (OVR 0x6BEA): the record copied to a stack buffer, 1 or 2 bytes from offset a − $401.
                int off = a - 0x401;
                if (off + (word ? 2 : 1) > Profile.RecordSize)
                {
                    Diag($"(b) record-window read at ${a:X4} reads past the 510-byte record (stack residue), using {Policy.UndefinedValue}");
                    return Policy.UndefinedValue;
                }
                if (PodRecord(a) is not { } r)
                    return 0;
                // A byte read of an HP field gives the int property (wide HP, docs/re/wide-hp.md section 3 point 6).
                if (!word && Party?.Current?.HpAt(off) is { } hp)
                    return HpRead(hp);
                return word ? (ushort)(r[off] | (r[off + 1] << 8)) : r[off];
            }
            case 2:
            {
                int off = a - 0x8000;
                byte hi = 0;
                if (word)
                {
                    if (off + 1 < _script.Length)
                        hi = _script[off + 1];
                    else
                        Diag("(b) word read at $9DFF touches one byte past the script buffer: 0 used");
                }
                return word ? (ushort)(_script[off] | (hi << 8)) : HpByteRead(a, _script[off]);
            }
            default:
                return 0; // the reader zeroes its result first (OVR 0x6F38)
        }
    }

    /// <summary>
    /// The writer <c>tpov_0055:0766</c> (OVR 0x6D51), pushed (address, value, type): globals run their special case
    /// (section 1.4) and then always store the value (1 or 2 bytes); the record window goes through the whitelist
    /// (section 1.6, width fixed per field); the script stores 1 or 2 bytes; anything else is ignored.
    /// </summary>
    public void WriteTyped(ushort a, ushort value, byte type)
    {
        if (_dkk)
        {
            DkkWrite(a, value, type);
            return;
        }
        if (!_pod)
        {
            Write(a, value);
            return;
        }
        bool word = type >= 2;
        switch (PodRegionClass(a))
        {
            case 0:
                PodGlobalWrite(a, value, word);
                return;
            case 1:
                if (_dqk)
                    DqkWindowWrite(a, value);
                else
                    PodRecordWrite(a, value);
                return;
            case 2:
            {
                int off = a - 0x8000;
                PodStore(_script, off, word ? (byte)value : HpByte(value), "script", a);
                if (!word)
                    TrackByteStore(a, value);
                if (word)
                {
                    if (off + 1 < _script.Length)
                        PodStore(_script, off + 1, (byte)(value >> 8), "script", (ushort)(a + 1));
                    else
                        Diag("(b) word write at $9DFF: the high byte lands one past the script buffer; dropped");
                }
                return;
            }
            default:
                Diag($"write ${a:X4} = {value} outside every PoD region ignored");
                return;
        }
    }

    private void PodGlobalWrite(ushort a, ushort value, bool word)
    {
        int g(int n) => _podGlobals[n];
        switch (a)
        {
            case 0x0011:
            {
                // Reduced mod 4 by repeated − 4; facing 0/2/4/6; the cell gets the reduced value too.
                value = (ushort)(value % 4);
                PodLineHold();
                Position.Facing = (byte)(value * 2);
                PodMoved = 1;
                break;
            }
            case 0x001A:
                if (PodA9F2 != 0 && value != 0)
                {
                    PodA9F2 = 0;
                    PodCall("redraw");
                }
                break;
            case 0x0022:
                if (value != g(0x21))
                {
                    PodA9F2 = 0;
                    PreviousGameMode = GameMode;
                    if (value == 0)
                    {
                        GameMode = 3;
                        if (!_dqk) // Dark Queen's writer 0x41F93 keeps the loaded wall set
                            PodWallSet = 0;
                    }
                    else
                        GameMode = 4;
                }
                break;
            case 0x0034:
                PodLineHold();
                Position.X = (byte)value;
                PodMoved = 1;
                break;
            case 0x0035:
                PodLineHold();
                Position.Y = (byte)value;
                PodMoved = 1;
                break;
            case 0x003A:
                if (value != g(0x39) && value < (_dqk ? 7 : 5))
                {
                    PodCall("tpov_017e:004b", value == 4 ? 0 : value, 2);
                    PodCall("root:3acd");
                    PodCall("root:3b54");
                    _podGlobals[0x39] = (byte)value;
                    PodCall("tpov_00ec:2ed1");
                }
                break;
        }
        // A byte store of a value from an HP read above 255 saturates (wide HP, EclMemory.WideHp.cs: block 75 $882A).
        PodStore(_podGlobals, a - 1, word ? (byte)value : HpByte(value), "globals", a);
        if (!word)
            TrackByteStore(a, value);
        if (word)
        {
            if (a == 0x0400)
                Diag("(b) word write at $0400: the high byte lands one past the global area");
            PodStore(_podGlobals, a, (byte)(value >> 8), "globals", (ushort)(a + 1));
        }
    }

    /// <summary>The record-window whitelist <c>tpov_0055:0654</c> (OVR 0x6C3F; section 1.6): fixed widths, other offsets ignored.</summary>
    private void PodRecordWrite(ushort a, ushort value)
    {
        int off = a - 0x401;
        bool listed = off is >= 0x1E and <= 0xAA or 0xB0 or 0x137 or >= 0x14B and <= 0x150 or 0x167 or 0x170 or 0x1EB
            or 0x1ED or 0x1EF or 0x1FC;
        if (!listed)
        {
            Diag($"record-window write ${a:X4} (record offset 0x{off:X}) is not on the whitelist: ignored");
            return;
        }
        if (PodRecord(a) is not { } r)
            return;
        switch (off)
        {
            case 0xB0:
                PodStore(r, 0xB0, (byte)value, "record", a);
                PodStore(r, 0xB1, (byte)(value >> 8), "record", (ushort)(a + 1));
                return;
            case >= 0x14B and <= 0x150:
            {
                // The three money words: index (addr − $54C) >> 1, so an odd address lands on the word below.
                int w = 0x14B + ((off - 0x14B) >> 1) * 2;
                PodStore(r, w, (byte)value, "record", (ushort)(0x401 + w));
                PodStore(r, w + 1, (byte)(value >> 8), "record", (ushort)(0x402 + w));
                return;
            }
            case 0x1ED:
                PodStore(r, 0x1ED, (byte)value, "record", a);
                PodStore(r, 0x1EE, (byte)((byte)value == 0 ? 1 : 0), "record", (ushort)(a + 1));
                return;
            case 0x1FC when Party?.Current is { } c:
            {
                // HP: the whole word through the int property (wide HP; the program keeps the low byte).
                int old = c.Hp;
                c.Hp = value;
                Written?.Invoke(new EclMemoryWrite(a, "record", HpCell(old), value));
                return;
            }
            default:
                PodStore(r, off, HpByte(value), "record", a);
                return;
        }
    }

    private void PodStore(byte[] buffer, int index, byte value, string region, ushort a)
    {
        byte old = buffer[index];
        buffer[index] = value;
        _wideHpBytes.Remove(a);
        Written?.Invoke(new EclMemoryWrite(a, region, old, value));
    }

    /// <summary>A byte stored straight into the global area or the script (the program writing its buffers directly).</summary>
    private bool PodStoreRaw(ushort a, ushort value)
    {
        switch (PodRegionClass(a))
        {
            case 0: PodStore(_podGlobals, a - 1, (byte)value, "globals", a); return true;
            case 2: PodStore(_script, a - 0x8000, (byte)value, "script", a); return true;
            default: return false;
        }
    }

    /// <summary>
    /// Text from VM memory, the loader's type-0x81 operand (<c>tpov_0055:0cd7</c>): globals and script give the bytes up
    /// to a 0 (at most 255 kept); the record window only at $0401, the name; anything else the empty text.
    /// </summary>
    private string PodReadText(ushort a)
    {
        var sb = new System.Text.StringBuilder();
        switch (PodRegionClass(a))
        {
            case 0:
            case 2:
            {
                bool globals = a < 0x8000;
                // The index is a byte: without a 0 in 256 bytes the program loops for ever (machine artifact, s193); cut at 256 here.
                for (int i = 0; i < 256; i++)
                {
                    int at = (globals ? a - 1 : a - 0x8000) + i;
                    var buf = globals ? _podGlobals : _script;
                    if (at >= buf.Length)
                    {
                        Diag($"(b) text at ${a:X4} runs past its buffer");
                        break;
                    }
                    byte c = buf[at];
                    if (c == 0)
                        return sb.ToString();
                    if (sb.Length < 255)
                        sb.Append((char)c);
                }
                Diag($"text at ${a:X4} has no terminator within 256 bytes (the program would loop)");
                return sb.ToString();
            }
            case 1:
                if (a != 0x401)
                    return "";
                if (PodRecord(a) is not { } r)
                    return "";
                if (_dqk)
                    return DqkRecord.Name(r);
                for (int i = 0; i < r[0] && 1 + i < r.Length; i++)
                    sb.Append((char)r[1 + i]);
                return sb.ToString();
            default:
                return "";
        }
    }

    /// <summary>
    /// SAVE of a text (<c>tpov_0055:0a94</c>): globals get the characters and a 0 after them; $0401 sets the current
    /// character's name (string[15]); any other address (the script included) gets nothing.
    /// </summary>
    private void PodWriteText(ushort a, string text)
    {
        switch (PodRegionClass(a))
        {
            case 0:
                for (int i = 0; i <= text.Length; i++)
                {
                    int at = a - 1 + i;
                    if (at >= _podGlobals.Length)
                    {
                        Diag($"(b) text stored at ${a:X4} runs past the global area: the rest is dropped");
                        return;
                    }
                    PodStore(_podGlobals, at, i < text.Length ? (byte)text[i] : (byte)0, "globals", (ushort)(a + i));
                }
                return;
            case 1 when a == 0x401 && _dqk:
                if (Party?.Current is { } named)
                {
                    named.Name = text;
                    Written?.Invoke(new EclMemoryWrite(a, "record", 0, (ushort)named.Name.Length));
                }
                else
                    PodRecord(a);
                return;
            case 1 when a == 0x401:
                if (PodRecord(a) is { } r)
                {
                    // A Pascal string[15] assignment: the length byte and the characters; the bytes after them stay.
                    int n = Math.Min(text.Length, EclCharacter.MaxNameLength);
                    PodStore(r, 0, (byte)n, "record", a);
                    for (int i = 0; i < n; i++)
                        PodStore(r, 1 + i, (byte)text[i], "record", (ushort)(a + 1 + i));
                }
                return;
            default:
                Diag($"text store to ${a:X4}: the PoD writer stores text only in the globals and at $0401");
                return;
        }
    }
}
