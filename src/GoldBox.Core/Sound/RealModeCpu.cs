namespace GoldBox.Core.Sound;

/// <summary>A driver did something <see cref="RealModeCpu"/> does not allow: an opcode outside the 8086 subset, an address
/// outside its memory, or no return within the budget.</summary>
public sealed class RealModeFault(string message) : Exception(message);

/// <summary>
/// A small 8086 for far-called sound drivers that a module carries whole (docs/re/sound.md section 16): registers, flags and a
/// private memory, IN and OUT to an <see cref="ISoundPorts"/>. No interrupts, no DOS, no BIOS: anything of the kind is a
/// <see cref="RealModeFault"/>. Checked instruction by instruction against an independent emulator (<c>RealModeCpuTests</c>).
/// Not thread-safe.
/// </summary>
public sealed class RealModeCpu(int memorySize, ISoundPorts ports)
{
    public const int AX = 0, CX = 1, DX = 2, BX = 3, SP = 4, BP = 5, SI = 6, DI = 7;
    public const int ES = 0, CS = 1, SS = 2, DS = 3;

    /// <summary>The flag word's bits.</summary>
    public const int Carry = 1, Parity = 4, Adjust = 0x10, Zero = 0x40, Sign = 0x80, Trap = 0x100, Interrupt = 0x200,
        Direction = 0x400, Overflow = 0x800;

    private const int FlagMask = Carry | Parity | Adjust | Zero | Sign | Trap | Interrupt | Direction | Overflow;

    // A far return to this address ends a call: outside any memory a driver may have.
    private const ushort ReturnSegment = 0xFFFF, ReturnOffset = 0;

    public byte[] Memory { get; } = new byte[memorySize];
    public ushort[] Registers { get; } = new ushort[8];
    public ushort[] Segments { get; } = new ushort[4];
    public ushort Ip { get; set; }

    private int _flags;

    /// <summary>The flag word as PUSHF stores it (bit 1 set, the unused bits clear).</summary>
    public ushort Flags { get => (ushort)(_flags | 2); set => _flags = value & FlagMask; }

    /// <summary>Calls the routine at <paramref name="segment"/>:<paramref name="offset"/> with C arguments and runs it to its far
    /// return; gives DX:AX. More than <paramref name="budget"/> instructions are a fault.</summary>
    public uint CallFar(ushort segment, ushort offset, int budget, params ReadOnlySpan<ushort> arguments)
    {
        ushort sp = Registers[SP];
        for (int i = arguments.Length - 1; i >= 0; i--)
            Push(arguments[i]);
        Push(ReturnSegment);
        Push(ReturnOffset);
        Segments[CS] = segment;
        Ip = offset;
        while (Segments[CS] != ReturnSegment || Ip != ReturnOffset)
        {
            if (budget-- <= 0)
                throw new RealModeFault($"no return from {segment:X4}:{offset:X4}, at {Segments[CS]:X4}:{Ip:X4}");
            Step();
        }
        Registers[SP] = sp;
        return (uint)(Registers[DX] << 16 | Registers[AX]);
    }

    private int Linear(int segment, int offset)
    {
        int a = Segments[segment] * 16 + (offset & 0xFFFF);
        return a < Memory.Length ? a : throw new RealModeFault($"address {Segments[segment]:X4}:{offset & 0xFFFF:X4} at {Segments[CS]:X4}:{Ip:X4}");
    }

    private int Read(int segment, int offset, bool word) =>
        word ? Memory[Linear(segment, offset)] | Memory[Linear(segment, offset + 1)] << 8 : Memory[Linear(segment, offset)];

    private void Write(int segment, int offset, bool word, int value)
    {
        Memory[Linear(segment, offset)] = (byte)value;
        if (word)
            Memory[Linear(segment, offset + 1)] = (byte)(value >> 8);
    }

    private int Fetch8()
    {
        int b = Memory[Linear(CS, Ip)];
        Ip++;
        return b;
    }

    private int Fetch16() => Fetch8() | Fetch8() << 8;
    private int FetchSigned() => (sbyte)Fetch8();
    private int Immediate(bool word) => word ? Fetch16() : Fetch8();

    private void Push(int value)
    {
        Registers[SP] -= 2;
        Write(SS, Registers[SP], true, value);
    }

    private ushort Pop()
    {
        int v = Read(SS, Registers[SP], true);
        Registers[SP] += 2;
        return (ushort)v;
    }

    private int Register(int n, bool word) => word ? Registers[n] : n < 4 ? Registers[n] & 0xFF : Registers[n - 4] >> 8;

    private void Register(int n, bool word, int value)
    {
        if (word)
            Registers[n] = (ushort)value;
        else if (n < 4)
            Registers[n] = (ushort)(Registers[n] & 0xFF00 | value & 0xFF);
        else
            Registers[n - 4] = (ushort)(Registers[n - 4] & 0xFF | (value & 0xFF) << 8);
    }

    // The instruction's operand byte, decoded.
    private int _mod, _reg, _rm, _offset, _segment, _override;

    private void Operand()
    {
        int b = Fetch8();
        _mod = b >> 6;
        _reg = b >> 3 & 7;
        _rm = b & 7;
        if (_mod == 3)
            return;
        var r = Registers;
        _segment = _rm is 2 or 3 || _rm == 6 && _mod != 0 ? SS : DS;
        _offset = _rm switch
        {
            0 => r[BX] + r[SI],
            1 => r[BX] + r[DI],
            2 => r[BP] + r[SI],
            3 => r[BP] + r[DI],
            4 => r[SI],
            5 => r[DI],
            6 => _mod == 0 ? Fetch16() : r[BP],
            _ => r[BX],
        };
        _offset += _mod == 1 ? FetchSigned() : _mod == 2 ? Fetch16() : 0;
        if (_override >= 0)
            _segment = _override;
    }

    private int Rm(bool word) => _mod == 3 ? Register(_rm, word) : Read(_segment, _offset, word);

    private void Rm(bool word, int value)
    {
        if (_mod == 3)
            Register(_rm, word, value);
        else
            Write(_segment, _offset, word, value);
    }

    private bool Flag(int bit) => (_flags & bit) != 0;
    private void Flag(int bit, bool on) => _flags = on ? _flags | bit : _flags & ~bit;

    /// <summary>Zero, sign and parity of a result.</summary>
    private int Result(int value, bool word)
    {
        value &= word ? 0xFFFF : 0xFF;
        Flag(Zero, value == 0);
        Flag(Sign, (value & (word ? 0x8000 : 0x80)) != 0);
        Flag(Parity, (System.Numerics.BitOperations.PopCount((uint)value & 0xFF) & 1) == 0);
        return value;
    }

    private int Add(int a, int b, int carry, bool word)
    {
        int s = a + b + carry, sign = word ? 0x8000 : 0x80;
        Flag(Carry, s > (word ? 0xFFFF : 0xFF));
        Flag(Adjust, ((a ^ b ^ s) & 0x10) != 0);
        Flag(Overflow, ((a ^ s) & (b ^ s) & sign) != 0);
        return Result(s, word);
    }

    private int Subtract(int a, int b, int borrow, bool word)
    {
        int s = a - b - borrow, sign = word ? 0x8000 : 0x80;
        Flag(Carry, s < 0);
        Flag(Adjust, ((a ^ b ^ s) & 0x10) != 0);
        Flag(Overflow, ((a ^ b) & (a ^ s) & sign) != 0);
        return Result(s, word);
    }

    private int Logic(int value, bool word)
    {
        _flags &= ~(Carry | Overflow | Adjust);
        return Result(value, word);
    }

    /// <summary>ADD, OR, ADC, SBB, AND, SUB, XOR, CMP by number; CMP's result is not stored by the callers.</summary>
    private int Arithmetic(int operation, int a, int b, bool word) => operation switch
    {
        0 => Add(a, b, 0, word),
        1 => Logic(a | b, word),
        2 => Add(a, b, _flags & Carry, word),
        3 => Subtract(a, b, _flags & Carry, word),
        4 => Logic(a & b, word),
        6 => Logic(a ^ b, word),
        _ => Subtract(a, b, 0, word),
    };

    private int Count(int value, int by, bool word)
    {
        bool carry = Flag(Carry); // INC and DEC keep it
        int s = by > 0 ? Add(value, 1, 0, word) : Subtract(value, 1, 0, word);
        Flag(Carry, carry);
        return s;
    }

    private int Shift(int operation, int value, int count, bool word)
    {
        int bits = word ? 16 : 8, top = 1 << bits - 1, mask = (1 << bits) - 1;
        for (; count > 0; count--)
        {
            int before = value;
            bool carry = Flag(Carry), high = (value & top) != 0, low = (value & 1) != 0;
            switch (operation)
            {
                case 0: value = value << 1 | (high ? 1 : 0); Flag(Carry, high); break;
                case 1: value = value >> 1 | (low ? top : 0); Flag(Carry, low); break;
                case 2: value = value << 1 | (carry ? 1 : 0); Flag(Carry, high); break;
                case 3: value = value >> 1 | (carry ? top : 0); Flag(Carry, low); break;
                case 5: value >>= 1; Flag(Carry, low); break;
                case 7: value = value >> 1 | before & top; Flag(Carry, low); break;
                default: value <<= 1; Flag(Carry, high); break;
            }
            value &= mask;
            Flag(Overflow, operation is 0 or 2 or 4 or 6 ? (value & top) != 0 != Flag(Carry) : ((value ^ value << 1) & top) != 0);
            if (operation == 5)
                Flag(Overflow, (before & top) != 0);
            else if (operation == 7)
                Flag(Overflow, false);
            if (operation >= 4)
            {
                Flag(Adjust, false);
                Result(value, word);
            }
        }
        return value;
    }

    private bool Condition(int n)
    {
        bool c = (n >> 1) switch
        {
            0 => Flag(Overflow),
            1 => Flag(Carry),
            2 => Flag(Zero),
            3 => Flag(Carry) || Flag(Zero),
            4 => Flag(Sign),
            5 => Flag(Parity),
            6 => Flag(Sign) != Flag(Overflow),
            _ => Flag(Zero) || Flag(Sign) != Flag(Overflow),
        };
        return c != ((n & 1) != 0);
    }

    private RealModeFault Bad(int opcode, int at) => new($"opcode {opcode:X2} at {Segments[CS]:X4}:{at:X4}");

    /// <summary>One instruction, its prefixes and repeats included.</summary>
    public void Step()
    {
        int at = Ip, repeat = 0;
        _override = -1;
        int op = Fetch8();
        for (; ; op = Fetch8())
        {
            if (op is 0x26 or 0x2E or 0x36 or 0x3E)
                _override = op >> 3 & 3;
            else if (op is 0xF2 or 0xF3)
                repeat = op;
            else
                break;
        }
        bool word = (op & 1) != 0;
        var r = Registers;
        if (op < 0x40 && (op & 7) < 6)
        {
            int operation = op >> 3, a, b;
            if ((op & 7) >= 4)
            {
                a = Register(AX, word);
                b = Immediate(word);
                int s = Arithmetic(operation, a, b, word);
                if (operation != 7)
                    Register(AX, word, s);
                return;
            }
            Operand();
            bool toRegister = (op & 2) != 0;
            a = toRegister ? Register(_reg, word) : Rm(word);
            b = toRegister ? Rm(word) : Register(_reg, word);
            int result = Arithmetic(operation, a, b, word);
            if (operation == 7)
                return;
            if (toRegister)
                Register(_reg, word, result);
            else
                Rm(word, result);
            return;
        }
        switch (op)
        {
            case 0x06 or 0x0E or 0x16 or 0x1E: Push(Segments[op >> 3]); break;
            case 0x07 or 0x17 or 0x1F: Segments[op >> 3] = Pop(); break;
            case >= 0x40 and < 0x48: r[op & 7] = (ushort)Count(r[op & 7], 1, true); break;
            case >= 0x48 and < 0x50: r[op & 7] = (ushort)Count(r[op & 7], -1, true); break;
            case >= 0x50 and < 0x58: Push(r[op & 7]); break;
            case >= 0x58 and < 0x60: r[op & 7] = Pop(); break;
            case >= 0x70 and < 0x80:
            {
                int by = FetchSigned();
                if (Condition(op & 15))
                    Ip = (ushort)(Ip + by);
                break;
            }
            case >= 0x80 and < 0x84:
            {
                Operand();
                int b = op == 0x81 ? Fetch16() : op == 0x83 ? FetchSigned() & 0xFFFF : Fetch8();
                int s = Arithmetic(_reg, Rm(word), b, word);
                if (_reg != 7)
                    Rm(word, s);
                break;
            }
            case 0x84 or 0x85: Operand(); Logic(Rm(word) & Register(_reg, word), word); break;
            case 0x86 or 0x87:
            {
                Operand();
                int v = Rm(word);
                Rm(word, Register(_reg, word));
                Register(_reg, word, v);
                break;
            }
            case 0x88 or 0x89: Operand(); Rm(word, Register(_reg, word)); break;
            case 0x8A or 0x8B: Operand(); Register(_reg, word, Rm(word)); break;
            case 0x8C: Operand(); Rm(true, Segments[_reg & 3]); break;
            case 0x8E: Operand(); Segments[_reg & 3] = (ushort)Rm(true); break;
            case 0x8D:
                Operand();
                if (_mod == 3)
                    throw Bad(op, at);
                r[_reg] = (ushort)_offset;
                break;
            case 0x8F: Operand(); Rm(true, Pop()); break;
            case >= 0x90 and < 0x98: (r[AX], r[op & 7]) = (r[op & 7], r[AX]); break;
            case 0x98: r[AX] = (ushort)(sbyte)r[AX]; break;
            case 0x99: r[DX] = (ushort)((r[AX] & 0x8000) != 0 ? 0xFFFF : 0); break;
            case 0x9C: Push(Flags); break;
            case 0x9D: Flags = Pop(); break;
            case >= 0xA0 and < 0xA4:
            {
                int o = Fetch16(), s = _override >= 0 ? _override : DS;
                if (op < 0xA2)
                    Register(AX, word, Read(s, o, word));
                else
                    Write(s, o, word, Register(AX, word));
                break;
            }
            case >= 0xA4 and < 0xA8 or >= 0xAA and < 0xB0: Text(op, repeat, word); break;
            case 0xA8 or 0xA9: Logic(Register(AX, word) & Immediate(word), word); break;
            case >= 0xB0 and < 0xB8: Register(op & 7, false, Fetch8()); break;
            case >= 0xB8 and < 0xC0: r[op & 7] = (ushort)Fetch16(); break;
            case 0xC2 or 0xC3 or 0xCA or 0xCB:
            {
                int drop = word ? 0 : Fetch16();
                Ip = Pop();
                if (op >= 0xCA)
                    Segments[CS] = Pop();
                r[SP] = (ushort)(r[SP] + drop);
                break;
            }
            case 0xC4 or 0xC5:
                Operand();
                if (_mod == 3)
                    throw Bad(op, at);
                ushort low = (ushort)Read(_segment, _offset, true); // before the segment it may be read through changes
                Segments[op == 0xC4 ? ES : DS] = (ushort)Read(_segment, _offset + 2, true);
                r[_reg] = low;
                break;
            case 0xC6 or 0xC7: Operand(); Rm(word, Immediate(word)); break;
            case 0xCF:
                Ip = Pop();
                Segments[CS] = Pop();
                Flags = Pop();
                break;
            case >= 0xD0 and < 0xD4: Operand(); Rm(word, Shift(_reg, Rm(word), op < 0xD2 ? 1 : r[CX] & 0xFF, word)); break;
            case 0xD7: Register(AX, false, Read(_override >= 0 ? _override : DS, r[BX] + (r[AX] & 0xFF), false)); break;
            case 0xE0 or 0xE1 or 0xE2:
            {
                int by = FetchSigned();
                r[CX]--;
                if (r[CX] != 0 && (op == 0xE2 || Flag(Zero) == (op == 0xE1)))
                    Ip = (ushort)(Ip + by);
                break;
            }
            case 0xE3:
            {
                int by = FetchSigned();
                if (r[CX] == 0)
                    Ip = (ushort)(Ip + by);
                break;
            }
            case 0xE4: Register(AX, false, ports.In(Fetch8())); break;
            case 0xEC: Register(AX, false, ports.In(r[DX])); break;
            case 0xE6: ports.Out(Fetch8(), (byte)r[AX]); break;
            case 0xEE: ports.Out(r[DX], (byte)r[AX]); break;
            case 0xE8:
            {
                int by = Fetch16();
                Push(Ip);
                Ip = (ushort)(Ip + by);
                break;
            }
            case 0xE9: { int by = Fetch16(); Ip = (ushort)(Ip + by); break; }
            case 0xEB: { int by = FetchSigned(); Ip = (ushort)(Ip + by); break; }
            case 0xF5: Flag(Carry, !Flag(Carry)); break;
            case 0xF6 or 0xF7: Operand(); Multiply(word, op, at); break;
            case 0xF8 or 0xF9: Flag(Carry, word); break;
            case 0xFA or 0xFB: Flag(Interrupt, word); break; // nothing interrupts a call
            case 0xFC or 0xFD: Flag(Direction, word); break;
            case 0xFE or 0xFF:
                Operand();
                if (_reg < 2)
                    Rm(word, Count(Rm(word), _reg == 0 ? 1 : -1, word));
                else
                    Indirect(op, at);
                break;
            default: throw Bad(op, at);
        }
    }

    private void Indirect(int op, int at)
    {
        if (op == 0xFE || _reg == 7 || _reg is 3 or 5 && _mod == 3)
            throw Bad(op, at);
        int target = Rm(true);
        if (_reg == 6)
        {
            Push(target);
            return;
        }
        int segment = _reg is 3 or 5 ? Read(_segment, _offset + 2, true) : Segments[CS];
        if (_reg == 3)
            Push(Segments[CS]);
        if (_reg is 2 or 3)
            Push(Ip);
        Segments[CS] = (ushort)segment;
        Ip = (ushort)target;
    }

    private void Multiply(bool word, int op, int at)
    {
        var r = Registers;
        int v = Rm(word);
        switch (_reg)
        {
            case 0: Logic(v & Immediate(word), word); break;
            case 2: Rm(word, ~v); break;
            case 3: Rm(word, Subtract(0, v, 0, word)); break;
            case 4:
            {
                uint p = (uint)Register(AX, word) * (uint)v;
                r[AX] = (ushort)p;
                if (word)
                    r[DX] = (ushort)(p >> 16);
                bool over = p >> (word ? 16 : 8) != 0;
                Flag(Carry, over);
                Flag(Overflow, over);
                break;
            }
            case 5:
            {
                int p = word ? (short)r[AX] * (short)v : (sbyte)r[AX] * (sbyte)v;
                r[AX] = (ushort)p;
                if (word)
                    r[DX] = (ushort)(p >> 16);
                bool over = p != (word ? (short)p : (sbyte)p);
                Flag(Carry, over);
                Flag(Overflow, over);
                break;
            }
            case 6 or 7 when v != 0:
            {
                bool signed = _reg == 7;
                uint n = word ? (uint)(r[DX] << 16 | r[AX]) : r[AX];
                long a = !signed ? n : word ? (int)n : (short)n, b = !signed ? v : word ? (short)v : (sbyte)v;
                long q = a / b, rest = a % b;
                if (signed ? q != (word ? (short)q : (sbyte)q) : q > (word ? 0xFFFF : 0xFF))
                    throw new RealModeFault($"divide overflow at {Segments[CS]:X4}:{at:X4}");
                if (word)
                    (r[AX], r[DX]) = ((ushort)q, (ushort)rest);
                else
                    r[AX] = (ushort)((byte)q | (byte)rest << 8);
                break;
            }
            default: throw _reg == 1 ? Bad(op, at) : new RealModeFault($"divide by zero at {Segments[CS]:X4}:{at:X4}");
        }
    }

    /// <summary>MOVS, CMPS, STOS, LODS and SCAS, with their repeat.</summary>
    private void Text(int op, int repeat, bool word)
    {
        var r = Registers;
        int step = (word ? 2 : 1) * (Flag(Direction) ? -1 : 1), source = _override >= 0 ? _override : DS;
        while (repeat == 0 || r[CX] != 0)
        {
            bool compares = false;
            switch (op & 0xFE)
            {
                case 0xA4: Write(ES, r[DI], word, Read(source, r[SI], word)); break;
                case 0xA6: Subtract(Read(source, r[SI], word), Read(ES, r[DI], word), 0, word); compares = true; break;
                case 0xAA: Write(ES, r[DI], word, Register(AX, word)); break;
                case 0xAC: Register(AX, word, Read(source, r[SI], word)); break;
                default: Subtract(Register(AX, word), Read(ES, r[DI], word), 0, word); compares = true; break;
            }
            if ((op & 0xFE) is 0xA4 or 0xA6 or 0xAC)
                r[SI] = (ushort)(r[SI] + step);
            if ((op & 0xFE) != 0xAC)
                r[DI] = (ushort)(r[DI] + step);
            if (repeat == 0)
                return;
            r[CX]--;
            if (compares && Flag(Zero) != (repeat == 0xF3))
                return;
        }
    }
}
