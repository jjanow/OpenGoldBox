using GoldBox.Core.Ecl.Profiles;

namespace GoldBox.Core.Ecl;

/// <summary>
/// The Dark Queen of Krynn's part of the VM memory (docs/re/dqk-ecl.md sections 1-2): Pools of Darkness' model
/// (<c>EclMemory.Pod.cs</c>) with a longer script area, one more special cell and a record window that maps Pools' offsets,
/// field by field, to the 414-byte record.
/// </summary>
public sealed partial class EclMemory
{
    private readonly bool _dqk;

    /// <summary>What $003D reads (0x40C72, the stub 0x1D99:148B to 0x610E7): the two backdrop bits of the party's square on the
    /// loaded map (<see cref="Explore.AreaMap.BackdropBits"/>), 0 without a map. The host sets it with each map.</summary>
    public Func<int, int, int>? DqkBackdropBits { get; set; }

    /// <summary>The loaded map's own size (its first two bytes), where CALL 2 wraps.</summary>
    public (int Width, int Height) DqkMapSize { get; set; } = (16, 16);

    /// <summary>The window read 0x406CD: the field's own width whatever the operand's type; 0 for an offset it does not list.</summary>
    private ushort DqkWindowRead(ushort a)
    {
        if (PodRecord(a) is not { } r)
            return 0;
        ushort W(int at) => (ushort)(r[at] | r[at + 1] << 8);
        int off = a - 0x401;
        switch (off)
        {
            case 0xB2: return HpRead(Party!.Current!.HpMax);
            case 0x1FC: return HpRead(Party!.Current!.Hp);
            case >= 0x10 and <= 0x1D: return r[0x78 + off - 0x10];
            case >= 0x1E and <= 0xAA: return r[0xCE + off - 0x1E];
            case 0xAD: return W(0x58);
            case 0xAE: return W(0x5A);
            case 0xB0 or 0xB1: return W(0x52);
            case 0xC8: return r[0x19A];
            case 0xC9: return W(0x19B);
            case 0xCA: return r[0x19D];
            case 0x137: return r[0x90];
            case >= 0x13B and <= 0x142: return r[0x93 + off - 0x13B];
            case >= 0x14B and <= 0x150: return W(0x4C + ((off - 0x14B) & ~1));
            case >= 0x151 and <= 0x15E: return r[0xA5 + off - 0x151];
            case 0x166: return W(0x60);
            case 0x167: return W(0x62);
            case 0x170: return r[0xBB];
            case 0x1EB: return r[0xCC];
            case 0x1ED: return W(0x64);
            case 0x1EF: return W(0x66);
            default: return 0;
        }
    }

    /// <summary>
    /// The window write 0x41E1E. The memorised spells: 0 or 0xFF on a filled slot that is not marked sets the mark (bit 0x80,
    /// the slot stays), on any other slot stores 0; anything else is stored. A status write sets "in play" from it. Other offsets: nothing.
    /// </summary>
    private void DqkWindowWrite(ushort a, ushort value)
    {
        int off = a - 0x401;
        bool listed = off is >= 0x1E and <= 0xAA or 0xB0 or 0x137 or >= 0x14B and <= 0x150 or 0x167 or 0x170 or 0x1EB
            or 0x1ED or 0x1EF or 0x1FC;
        if (!listed)
        {
            Diag($"record-window write ${a:X4} (window offset 0x{off:X}) is not on the list: ignored");
            return;
        }
        if (PodRecord(a) is not { } r)
            return;
        void Word(int at)
        {
            PodStore(r, at, (byte)value, "record", a);
            PodStore(r, at + 1, (byte)(value >> 8), "record", a);
        }
        switch (off)
        {
            case 0xB0: Word(0x52); return;
            case 0x137: PodStore(r, 0x90, (byte)value, "record", a); return;
            case >= 0x14B and <= 0x150: Word(0x4C + ((off - 0x14B) & ~1)); return;
            case 0x167: Word(0x62); return;
            case 0x170: PodStore(r, 0xBB, (byte)value, "record", a); return;
            case 0x1EB: PodStore(r, 0xCC, (byte)value, "record", a); return;
            case 0x1ED:
                Word(0x64);
                PodStore(r, 0x18B, (byte)(value == 0 ? 1 : 0), "record", a);
                return;
            case 0x1EF: Word(0x66); return;
            case 0x1FC:
            {
                var c = Party!.Current!;
                int old = c.Hp;
                c.Hp = value;
                Written?.Invoke(new EclMemoryWrite(a, "record", HpCell(old), value));
                return;
            }
            default:
            {
                int at = 0xCE + off - 0x1E;
                byte v = (byte)value;
                if (value == 0xFF)
                    value = v = 0; // then the test below: 255 marks a filled slot too
                if (value == 0 && r[at] != 0 && (r[at] & 0x80) == 0)
                    v = (byte)(r[at] | 0x80);
                PodStore(r, at, v, "record", a);
                return;
            }
        }
    }
}
