using GoldBox.Core.Ecl.Profiles;

namespace GoldBox.Core.Ecl;

// Death Knights' $7C00 view (docs/re/dkk-ecl.md section 2: reader tpov_0041:073a, writer tpov_0041:0a9a) on the current
// character's joined record (CreatureLayout.Dkk); checked by tools/scripts/dkk_ecl_oracle.py.
public sealed partial class EclMemory
{
    /// <summary>
    /// Whether a member has the caster part: the far pointer rec 0xC2 is set (<see cref="DkkRecord.HasCaster"/>; the
    /// loaders and Create give it to every class but 2, 6 and 0x0E). Without it the program reads 0 and drops the write.
    /// </summary>
    public static bool DkkHasCasterPart(EclCharacter c) => DkkRecord.HasCaster(c.Record);

    /// <summary>The class bits of $7CEB: the level byte (1 or more, signed) and the bit it adds.</summary>
    private static readonly (int Level, int Bit)[] DkkClassBits =
        [(0x4A, 1), (0x45, 2), (0x4B, 4), (0x47, 8), (0x4C, 0x10), (0x48, 0x40), (0x49, 0x80)];

    /// <summary>The view's value at an address, or null where the reader takes the cell.</summary>
    private ushort? DkkViewRead(ushort a)
    {
        int k = a - _view.Start;
        bool listed = k is <= 0x0F or (>= 0x14 and <= 0x6B) or 0x71 or 0x72 or 0x74 or 0x76 or (>= 0x9A and <= 0x9F)
            or (>= 0xA5 and <= 0xAC) or 0xB8 or 0xBB or 0xBC or 0xBF or (>= 0xC3 and <= 0xC8) or 0xD3 or 0xD6 or 0xD8
            or 0xEB or 0x100 or (>= 0x10E and <= 0x110) or 0x119 or 0x11A or 0x2B1 or 0x2B4;
        if (!listed)
            return null;
        if (k is 0x2B1 or 0x2B4) // tpov_0041:06d4: members passed before the current one
            return Party is { } p ? (byte)(p.Current is not null ? p.CurrentIndex : p.Members.Count) : null;
        if (CurrentCharacter(a) is not { } c)
            return null; // the program has no nil test
        switch (k)
        {
            case <= 0x0F:
                // The name byte, copied with the size byte rec 0x29 as its length: a word for a size above 1 (dkk-ecl.md
                // section 2; more than 2 overruns the routine's own local, no value change).
                return c[0x29] switch { 0 => 0, 1 => c[k + 1], _ => c.Word(k + 1) };
            case <= 0x1A: return c[0x11 + 2 * (k - 0x14)];
            case <= 0x64: return DkkHasCasterPart(c) ? c[CreatureLayout.DkkCasterPart + k - 0x1B] : (ushort)0;
            case <= 0x6B: return c[0x10 + 2 * (k - 0x65)];
            case >= 0x9A and <= 0x9E: return c[0x2A + k - 0x9A];
            case >= 0xA5 and <= 0xAC: return c[k - 0x73];
            case >= 0xC3 and <= 0xC8: return c.Word(0x3F + ((k - 0xC3) >> 1) * 2);
            case 0xEB:
            {
                int bits = 0;
                foreach (var (level, bit) in DkkClassBits)
                    if ((sbyte)c[level] > 0)
                        bits += bit;
                return (ushort)bits;
            }
        }
        return k switch
        {
            0x71 => c[0x1F],
            0x72 => (ushort)(sbyte)c[0x20],
            0x74 => c.Word(0x26),
            0x76 => HpRead(c.HpMax), // rec 0x28 (wide HP)
            0x9F => c[0xD7],
            0xB8 => c[0x3E],
            0xBB => c[0x24],
            0xBC => (ushort)(sbyte)c[0x23],
            0xBF => c[0x22],
            0xD3 => c[0xC1],
            0xD6 => (ushort)(sbyte)c[0x55],
            0xD8 => (ushort)(sbyte)c[0x56],
            0x100 => (ushort)(c[0xC8] == 0 ? 0x80 : 1),
            0x119 => HpRead(c.Hp), // rec 0xD6 (wide HP)
            0x11A => c[0xD7],
            _ => c[k - 0x10E + 0xCB], // 0x10E-0x110: to-hit, AC, rear AC
        };
    }

    /// <summary>The writer's cases, after the cell is stored; they take the whole value whatever the operand type.</summary>
    private void DkkViewWrite(ushort a, ushort value)
    {
        int k = a - _view.Start;
        switch (k)
        {
            case 0:
                Ds84D3 = true; // DS:DB61 := 1. Its partner DS:DB60 is never set: LOADCHAR's removal is dead code
                return;
            case 0x312: // root:6a7f, Champions' rule
                PreviousDisk = Disk;
                Disk = (byte)(((value & 0xFF) + 1) >> 1);
                return;
        }
        if (k is not ((>= 0x1B and <= 0x64) or 0xB8 or (>= 0xC3 and <= 0xC8) or 0x100 or 0x10C or 0x119))
            return;
        if (CurrentCharacter(a) is not { } c)
            return;
        switch (k)
        {
            case <= 0x64:
                if (DkkHasCasterPart(c))
                    SetRecordByte(c, a, CreatureLayout.DkkCasterPart + k - 0x1B, (byte)value);
                return;
            case 0xB8:
                SetRecordByte(c, a, 0x3E, (byte)value);
                return;
            case <= 0xC8:
                SetRecordWord(c, a, 0x3F + ((k - 0xC3) >> 1) * 2, value);
                return;
            case 0x100:
                if (value == 1)
                {
                    SetRecordByte(c, a, 0xC7, 0);
                    SetRecordByte(c, a, 0xC8, 1);
                }
                return;
            case 0x10C:
                if (value is 0 or 0x80 or 0x81)
                {
                    SetRecordByte(c, a, 0xC9, (byte)(value == 0x81 ? 1 : 0));
                    SetRecordByte(c, a, 0xCA, (byte)(value == 0 ? 0 : 1));
                }
                return;
            default: // 0x119
                SetRecordCell(c, a, 0xD6, value); // the whole word (wide HP; the program keeps the low byte)
                return;
        }
    }
}
