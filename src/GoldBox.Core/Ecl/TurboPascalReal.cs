namespace GoldBox.Core.Ecl;

/// <summary>
/// A Turbo Pascal 6-byte <c>Real</c> as the run-time library holds it in registers: <see cref="Ax"/> (AL = exponent,
/// biased 0x81 for 1.0, 0 = zero; AH = the lowest mantissa byte), <see cref="Bx"/> (the middle mantissa word),
/// <see cref="Dx"/> (bit 15 = sign, bits 14..0 the top of the mantissa, whose leading 1 is implied). In memory the six
/// bytes are AX, BX, DX little-endian. Every bit is kept, also the mantissa bits of a zero (some routines leave them).
/// </summary>
public readonly record struct Real48(ushort Ax, ushort Bx, ushort Dx)
{
    public byte Exponent => (byte)Ax;

    /// <summary>The value as a double (for reading and tests only; the library never goes through it).</summary>
    public double ToDouble()
    {
        if ((byte)Ax == 0)
            return 0;
        double m = 1.0 + ((((ulong)(Dx & 0x7FFF) << 24) | ((ulong)Bx << 8) | (ulong)(Ax >> 8)) / (double)(1UL << 39));
        double v = m * Math.Pow(2, (byte)Ax - 0x81);
        return (Dx & 0x8000) != 0 ? -v : v;
    }

    public static Real48 FromBytes(ReadOnlySpan<byte> b) =>
        new((ushort)(b[0] | b[1] << 8), (ushort)(b[2] | b[3] << 8), (ushort)(b[4] | b[5] << 8));

    public override string ToString() => $"{Ax:X4}{Bx:X4}{Dx:X4} ({ToDouble():R})";
}

/// <summary>
/// The software <c>Real</c> arithmetic of Curse's run-time library (Turbo Pascal 6.0 System unit, START segment 0x8F7;
/// <c>root:</c> = 0x8F70 + the offset below), ported instruction for instruction so the results match bit for bit:
/// registers, carries and the clobbered operand registers included (callers inside the library rely on them). Checked
/// against the program under unicorn (<c>tools/scripts/cotab_endgame_oracle.py</c>, kind <c>real</c>). The far
/// entries' overflow checks (runtime errors 200 / 205 / 207) throw <see cref="OverflowException"/>.
/// <list type="bullet">
/// <item><c>0e23</c> / <c>0e27</c> sub / add (far <c>1131</c> / <c>112b</c>, root:a0a1 / a09b)</item>
/// <item><c>0eea</c> multiply (far <c>113d</c>, root:a0ad), <c>0fef</c> divide (far <c>1143</c>), <c>1066</c> compare</item>
/// <item><c>1090</c> longint → Real (far <c>1151</c>, root:a0c1), <c>10cf</c> Trunc / Round (far <c>1155</c> / <c>115d</c>)</item>
/// <item><c>119f</c> Int, <c>11f0</c> Frac, <c>1263</c> Cos (root:a1d3), <c>1276</c> Sin (root:a1e6), <c>1582</c> the odd
/// polynomial over the constants at <c>12d7</c>, <c>1600</c> Random as a Real (root:a570)</item>
/// </list>
/// </summary>
public static class TurboPascalReal
{
    /// <summary>The registers the library routines use (AX:BX:DX the first operand / result, CX:SI:DI the second).</summary>
    public struct Regs
    {
        public ushort Ax, Bx, Cx, Dx, Si, Di;
        public bool Cf, Zf;

        public byte Al { readonly get => (byte)Ax; set => Ax = (ushort)((Ax & 0xFF00) | value); }
        public byte Ah { readonly get => (byte)(Ax >> 8); set => Ax = (ushort)((Ax & 0x00FF) | value << 8); }
        public byte Bl { readonly get => (byte)Bx; set => Bx = (ushort)((Bx & 0xFF00) | value); }
        public byte Bh { readonly get => (byte)(Bx >> 8); set => Bx = (ushort)((Bx & 0x00FF) | value << 8); }
        public byte Cl { readonly get => (byte)Cx; set => Cx = (ushort)((Cx & 0xFF00) | value); }
        public byte Ch { readonly get => (byte)(Cx >> 8); set => Cx = (ushort)((Cx & 0x00FF) | value << 8); }
        public byte Dl { readonly get => (byte)Dx; set => Dx = (ushort)((Dx & 0xFF00) | value); }
        public byte Dh { readonly get => (byte)(Dx >> 8); set => Dx = (ushort)((Dx & 0x00FF) | value << 8); }

        public Real48 A { readonly get => new(Ax, Bx, Dx); set { Ax = value.Ax; Bx = value.Bx; Dx = value.Dx; } }
        public Real48 B { readonly get => new(Cx, Si, Di); set { Cx = value.Ax; Si = value.Bx; Di = value.Dx; } }
    }

    // ---- 16-bit helpers with the carry flag ----
    private static ushort Adc(ushort a, ushort b, ref bool cf)
    {
        int r = a + b + (cf ? 1 : 0);
        cf = r > 0xFFFF;
        return (ushort)r;
    }

    private static ushort Sbb(ushort a, ushort b, ref bool cf)
    {
        int r = a - b - (cf ? 1 : 0);
        cf = r < 0;
        return (ushort)r;
    }

    private static byte Sbb8(byte a, byte b, ref bool cf)
    {
        int r = a - b - (cf ? 1 : 0);
        cf = r < 0;
        return (byte)r;
    }

    private static ushort Rcr(ushort v, ref bool cf)
    {
        bool o = (v & 1) != 0;
        v = (ushort)((v >> 1) | (cf ? 0x8000 : 0));
        cf = o;
        return v;
    }

    private static byte Rcr8(byte v, ref bool cf)
    {
        bool o = (v & 1) != 0;
        v = (byte)((v >> 1) | (cf ? 0x80 : 0));
        cf = o;
        return v;
    }

    private static ushort Rcl(ushort v, ref bool cf)
    {
        bool o = (v & 0x8000) != 0;
        v = (ushort)((v << 1) | (cf ? 1 : 0));
        cf = o;
        return v;
    }

    private static void Swap(ref ushort a, ref ushort b) => (a, b) = (b, a);

    // ---- 0e23 / 0e27: A − B, A + B ----

    /// <summary><c>0e23</c>: A := A − B (B's sign flipped in DI, then <see cref="Add"/>).</summary>
    public static void Sub(ref Regs r)
    {
        r.Di ^= 0x8000;
        Add(ref r);
    }

    /// <summary><c>0e27</c>: A := A + B. CF set on overflow.</summary>
    public static void Add(ref Regs r)
    {
        r.Cf = false;
        if (r.Cl == 0)
            return; // or cl,cl; je ea6
        if (r.Al == 0)
        {
            r.Ax = r.Cx; r.Bx = r.Si; r.Dx = r.Di; // ea7
            return;
        }
        if (r.Al > r.Cl)
        {
            Swap(ref r.Cx, ref r.Ax);
            Swap(ref r.Si, ref r.Bx);
            Swap(ref r.Di, ref r.Dx);
        }
        byte d = (byte)(-(byte)(r.Al - r.Cl));
        r.Al = d;
        if (d >= 0x28)
        {
            r.Cf = false;
            r.Ax = r.Cx; r.Bx = r.Si; r.Dx = r.Di;
            return;
        }
        // xchg cl, al
        byte t = r.Cl; r.Cl = r.Al; r.Al = t;
        ushort savedAx = r.Ax;
        ushort bp = (ushort)((r.Dh & 0x80) << 8 | r.Al); // ah = dh & 0x80; bp = ax
        bool differ = ((bp ^ r.Di) & 0x8000) != 0; // xor ax, di; pushf (SF)
        r.Ax = savedAx;
        r.Al = 0;
        r.Dh |= 0x80;
        r.Di |= 0x8000;
        while (r.Cl >= 8)
        {
            r.Al = r.Ah; r.Ah = r.Bl; r.Bl = r.Bh; r.Bh = r.Dl; r.Dl = r.Dh; r.Dh = 0;
            r.Cl -= 8;
        }
        while (r.Cl != 0)
        {
            bool c = (r.Dx & 1) != 0;
            r.Dx >>= 1;
            r.Bx = Rcr(r.Bx, ref c);
            r.Ax = Rcr(r.Ax, ref c);
            r.Cl--;
        }
        bool cf;
        if (!differ)
        {
            cf = false;
            r.Ax = Adc(r.Ax, r.Cx, ref cf);
            r.Bx = Adc(r.Bx, r.Si, ref cf);
            r.Dx = Adc(r.Dx, r.Di, ref cf);
            r.Cx = bp;
            if (cf)
            {
                r.Dx = Rcr(r.Dx, ref cf);
                r.Bx = Rcr(r.Bx, ref cf);
                r.Ax = Rcr(r.Ax, ref cf);
                r.Cl++;
                if (r.Cl == 0)
                {
                    r.Cf = true; // eb4
                    return;
                }
            }
            Round(ref r);
            return;
        }
        // eb6: signs differ
        cf = false;
        r.Ax = Sbb(r.Ax, r.Cx, ref cf);
        r.Bx = Sbb(r.Bx, r.Si, ref cf);
        r.Dx = Sbb(r.Dx, r.Di, ref cf);
        r.Cx = bp;
        if (cf)
        {
            r.Dx = (ushort)~r.Dx;
            r.Bx = (ushort)~r.Bx;
            bool nc = r.Ax != 0; // neg ax: CF = ax != 0
            r.Ax = (ushort)-r.Ax;
            nc = !nc; // cmc
            r.Bx = Adc(r.Bx, 0, ref nc);
            r.Dx = Adc(r.Dx, 0, ref nc);
            r.Ch ^= 0x80;
        }
        r.Di = (ushort)(r.Dx | r.Bx | r.Ax);
        if (r.Di == 0)
        {
            r.Cf = false;
            return; // ea6
        }
        while ((r.Dh & 0x80) == 0)
        {
            bool c = false;
            r.Ax = Rcl(r.Ax, ref c);
            r.Bx = Rcl(r.Bx, ref c);
            r.Dx = Rcl(r.Dx, ref c);
            r.Cl--;
            if (r.Cl == 0)
            {
                Zero(ref r);
                return;
            }
        }
        Round(ref r);
    }

    /// <summary><c>0e94</c>: round on the guard byte AL, then the exponent CL and sign CH into the result.</summary>
    private static void Round(ref Regs r)
    {
        bool cf = false;
        r.Ax = Adc(r.Ax, 0x80, ref cf);
        r.Bx = Adc(r.Bx, 0, ref cf);
        r.Dx = Adc(r.Dx, 0, ref cf);
        if (cf)
        {
            r.Dx = Rcr(r.Dx, ref cf); // eae (CF in = 1)
            r.Cl++;
            if (r.Cl == 0)
            {
                r.Cf = true;
                return;
            }
        }
        r.Al = r.Cl;
        r.Dh &= 0x7F;
        r.Dh |= r.Ch;
        r.Cf = false;
    }

    /// <summary><c>0fe8</c>: zero (AX = BX = DX = 0).</summary>
    private static void Zero(ref Regs r)
    {
        r.Ax = 0; r.Bx = 0; r.Dx = 0;
        r.Cf = false;
    }

    // ---- 0eea: A × B ----

    /// <summary><c>0eea</c>: A := A × B. CF set on overflow.</summary>
    public static void Mul(ref Regs r)
    {
        if (r.Al == 0 || r.Cl == 0)
        {
            Zero(ref r);
            return;
        }
        ushort bp = r.Dx;
        r.Dx ^= r.Di;
        r.Dx &= 0x8000;
        // xchg al, dl
        byte t = r.Al; r.Al = r.Dl; r.Dl = t;
        bool cf = false;
        int s = r.Dl + r.Cl;
        cf = s > 0xFF;
        r.Dl = (byte)s;
        s = r.Dh + r.Al + (cf ? 1 : 0);
        r.Dh = (byte)s;
        r.Cl = r.Al;
        bp |= 0x8000;
        r.Di |= 0x8000;
        ushort exp = r.Dx; // push dx
        // the result words before the xchg: bx (low), ax (mid), dx (high)
        ushort rbx, rax, rdx;
        bool shortA = r.Ah == 0 && r.Bx == 0;
        bool shortB = !shortA && r.Ch == 0 && r.Si == 0;
        if (shortA || shortB)
        {
            if (shortB)
            {
                Swap(ref r.Cx, ref r.Ax);
                Swap(ref r.Si, ref r.Bx);
                Swap(ref r.Di, ref bp);
            }
            // f21: B (di:si:ch) × bp
            uint p = (uint)(bp >> 8) * r.Ch;
            rbx = (ushort)p;
            p = (uint)bp * r.Si;
            cf = false;
            rbx = Adc(rbx, (ushort)p, ref cf);
            ushort pdx = Adc((ushort)(p >> 16), 0, ref cf);
            ushort cx = pdx;
            p = (uint)bp * r.Di;
            cf = false;
            rax = Adc((ushort)p, cx, ref cf);
            rdx = Adc((ushort)(p >> 16), 0, ref cf);
            r.Cx = cx;
        }
        else
        {
            // f40: the stack frame [bp+0] = ax, +2 = bx, +4 = bp, +6 = cx, +8 = si, +0xa = di
            ushort w0 = r.Ax, w2 = r.Bx, w4 = bp, w6 = r.Cx, w8 = r.Si, wa = r.Di;
            ushort si, di, bx, ax, dx;
            uint p = (uint)(byte)(w0 >> 8) * (byte)(w6 >> 8);
            si = (ushort)p;
            di = 0; bx = 0;
            p = (uint)w0 * w8;
            cf = false; si = Adc(si, (ushort)p, ref cf); di = Adc(di, (ushort)(p >> 16), ref cf); bx = Adc(bx, 0, ref cf);
            p = (uint)w2 * w6;
            cf = false; si = Adc(si, (ushort)p, ref cf); di = Adc(di, (ushort)(p >> 16), ref cf); bx = Adc(bx, 0, ref cf);
            si = 0;
            p = (uint)w0 * wa;
            cf = false; di = Adc(di, (ushort)p, ref cf); bx = Adc(bx, (ushort)(p >> 16), ref cf); si = Adc(si, 0, ref cf);
            p = (uint)w2 * w8;
            cf = false; di = Adc(di, (ushort)p, ref cf); bx = Adc(bx, (ushort)(p >> 16), ref cf); si = Adc(si, 0, ref cf);
            p = (uint)w4 * w6;
            cf = false; di = Adc(di, (ushort)p, ref cf); bx = Adc(bx, (ushort)(p >> 16), ref cf); si = Adc(si, 0, ref cf);
            di = 0;
            p = (uint)w2 * wa;
            cf = false; bx = Adc(bx, (ushort)p, ref cf); si = Adc(si, (ushort)(p >> 16), ref cf); di = Adc(di, 0, ref cf);
            p = (uint)w4 * w8;
            cf = false; bx = Adc(bx, (ushort)p, ref cf); si = Adc(si, (ushort)(p >> 16), ref cf); di = Adc(di, 0, ref cf);
            p = (uint)w4 * wa;
            cf = false;
            ax = Adc((ushort)p, si, ref cf);
            dx = Adc((ushort)(p >> 16), di, ref cf);
            rbx = bx; rax = ax; rdx = dx;
            r.Si = si; r.Di = di;
        }
        // fbb: xchg bx, ax; pop cx; pop bp
        r.Ax = rbx; r.Bx = rax; r.Dx = rdx;
        r.Cx = exp;
        if ((r.Dh & 0x80) == 0)
        {
            cf = false;
            r.Ax = Rcl(r.Ax, ref cf);
            r.Bx = Rcl(r.Bx, ref cf);
            r.Dx = Rcl(r.Dx, ref cf);
            r.Cx--;
        }
        r.Cx -= 0x8081;
        Finish(ref r);
    }

    /// <summary><c>0fcd</c>: the multiply's and divide's rounding and exponent check (CX = the biased exponent word).</summary>
    private static void Finish(ref Regs r)
    {
        bool cf = false;
        r.Ax = Adc(r.Ax, 0x80, ref cf);
        r.Bx = Adc(r.Bx, 0, ref cf);
        r.Dx = Adc(r.Dx, 0, ref cf);
        if (cf)
        {
            r.Dx = Rcr(r.Dx, ref cf);
            r.Cx++;
        }
        if ((r.Ch & 0x40) != 0)
        {
            Zero(ref r);
            return;
        }
        r.Cx++;
        r.Al = r.Cl;
        r.Dh ^= r.Ch;
        r.Cf = (r.Ch & 1) != 0;
        r.Ch >>= 1;
    }

    // ---- 0fef: A / B ----

    /// <summary><c>0fef</c>: A := A / B (B ≠ 0, the far entry's check). CF set on overflow.</summary>
    public static void Div(ref Regs r)
    {
        if (r.Al == 0)
        {
            Zero(ref r);
            return;
        }
        ushort bp = r.Dx;
        r.Dx ^= r.Di;
        r.Di |= 0x8000;
        bp |= 0x8000;
        r.Dx &= 0x8000;
        byte t = r.Dl; r.Dl = r.Al; r.Al = t; // xchg dl, al
        bool cf = false;
        r.Dl = Sbb8(r.Dl, r.Cl, ref cf);
        r.Dh = Sbb8(r.Dh, r.Al, ref cf);
        var stack = new Stack<ushort>();
        stack.Push(r.Dx);
        r.Al = 2;
        r.Dx = 1;
        // The mantissa remainder is AH:BX:BP, the divisor CH:SI:DI.
        cf = Below(r, bp);
        bool fromCompare = true;
        while (true)
        {
            if (fromCompare)
            {
                // 101a: jb 1022, else subtract (CF := 0)
                if (!cf)
                {
                    SubMant(ref r, ref bp);
                    cf = false;
                }
            }
            // 1022: rcl dx, 1; jb 1037
            r.Dx = Rcl(r.Dx, ref cf);
            if (cf)
            {
                // 1037
                r.Al--;
                if ((r.Al & 0x80) != 0)
                    break;
                stack.Push(r.Dx);
                r.Dx = 1;
                if (r.Al == 0)
                    r.Dl = 0x40;
            }
            // 1026: shl ah; rcl bx; rcl bp; jae 1010
            bool c = (r.Ah & 0x80) != 0;
            r.Ah = (byte)(r.Ah << 1);
            r.Bx = Rcl(r.Bx, ref c);
            bp = Rcl(bp, ref c);
            if (!c)
            {
                cf = Below(r, bp);
                fromCompare = true;
                continue;
            }
            SubMant(ref r, ref bp);
            cf = false; // clc
            fromCompare = false;
        }
        // 1045
        r.Ax = (ushort)(r.Dx << 6);
        r.Bx = stack.Pop();
        r.Dx = stack.Pop();
        r.Cx = stack.Pop();
        r.Ax = (ushort)~r.Ax;
        r.Bx = (ushort)~r.Bx;
        r.Dx ^= 0xFFFF;
        if ((r.Dx & 0x8000) == 0)
        {
            cf = false;
            r.Ax = Rcl(r.Ax, ref cf);
            r.Bx = Rcl(r.Bx, ref cf);
            r.Dx = Rcl(r.Dx, ref cf);
            r.Cx--;
        }
        r.Cx += 0x8080;
        Finish(ref r);
    }

    /// <summary><c>1010</c>: CF of the compare of AH:BX:BP with CH:SI:DI (BP first, then BX, then AH).</summary>
    private static bool Below(in Regs r, ushort bp) =>
        bp != r.Di ? bp < r.Di : r.Bx != r.Si ? r.Bx < r.Si : r.Ah < r.Ch;

    private static void SubMant(ref Regs r, ref ushort bp)
    {
        bool cf = false;
        r.Ah = Sbb8(r.Ah, r.Ch, ref cf);
        r.Bx = Sbb(r.Bx, r.Si, ref cf);
        bp = Sbb(bp, r.Di, ref cf);
    }

    // ---- 1066: compare ----

    /// <summary><c>1066</c>: compares A with B; CF = A below B, ZF = equal (as the library's callers test them).</summary>
    public static void Compare(ref Regs r)
    {
        if (((r.Dx ^ r.Di) & 0x8000) != 0)
        {
            r.Cf = (r.Dx & 0x8000) != 0;
            r.Zf = false;
            return;
        }
        Cmp(ref r);
        if ((r.Dx & 0x8000) != 0 && !r.Zf)
            r.Cf = !r.Cf;
    }

    private static void Cmp(ref Regs r)
    {
        if (r.Al != r.Cl) { r.Cf = r.Al < r.Cl; r.Zf = false; return; }
        if (r.Al == 0) { r.Cf = false; r.Zf = true; return; }
        if (r.Dx != r.Di) { r.Cf = r.Dx < r.Di; r.Zf = false; return; }
        if (r.Bx != r.Si) { r.Cf = r.Bx < r.Si; r.Zf = false; return; }
        r.Cf = r.Ah < r.Ch;
        r.Zf = r.Ah == r.Ch;
    }

    // ---- 1090: longint → Real ----

    /// <summary><c>1090</c>: DX:AX (a longint) → A.</summary>
    public static void FromLongint(ref Regs r)
    {
        r.Bx = (ushort)(r.Ax | r.Dx);
        if (r.Bx == 0)
            return;
        r.Ch = r.Dh;
        if ((r.Dx & 0x8000) != 0)
        {
            r.Ax = (ushort)~r.Ax;
            r.Dx = (ushort)~r.Dx;
            bool c = false;
            r.Ax = Adc(r.Ax, 1, ref c);
            r.Dx = Adc(r.Dx, 0, ref c);
        }
        r.Bx = r.Ax;
        r.Ax = 0xA0;
        if (r.Dx == 0)
        {
            Swap(ref r.Bx, ref r.Dx);
            r.Al = 0x90;
            if (r.Dh == 0)
            {
                byte t = r.Dl; r.Dl = r.Dh; r.Dh = t;
                r.Al = 0x88;
            }
        }
        while ((r.Dx & 0x8000) == 0)
        {
            r.Al--;
            bool c = false;
            r.Bx = Adc(r.Bx, r.Bx, ref c);
            r.Dx = Adc(r.Dx, r.Dx, ref c);
        }
        if ((r.Ch & 0x80) == 0)
            r.Dh &= 0x7F;
    }

    // ---- 10cf: Trunc / Round ----

    /// <summary><c>10cf</c> (CH = 0 Trunc, 1 Round): A → DX:AX. CF set on overflow.</summary>
    public static void ToLongint(ref Regs r)
    {
        Swap(ref r.Bx, ref r.Ax);
        int c0 = 0x9F - r.Bl;
        if (c0 < 0)
        {
            r.Cl = (byte)c0;
            r.Cf = true;
            return;
        }
        r.Cl = (byte)c0;
        if (r.Cl > 0x1F)
        {
            r.Ax = 0; r.Dx = 0;
            r.Cf = false;
            return;
        }
        r.Cl++;
        r.Bh = r.Dh;
        r.Dh |= 0x80;
        if (r.Cl >= 0x11)
        {
            r.Ax = r.Dx;
            r.Dx = 0;
            r.Cl -= 0x10;
        }
        if (r.Cl >= 9)
        {
            r.Al = r.Ah; r.Ah = r.Dl; r.Dl = r.Dh; r.Dh = 0;
            r.Cl -= 8;
        }
        bool cf = false;
        do
        {
            cf = (r.Dx & 1) != 0;
            r.Dx >>= 1;
            r.Ax = Rcr(r.Ax, ref cf);
            r.Cl--;
        }
        while (r.Cl != 0);
        if (cf && r.Ch != 0)
        {
            bool c = false;
            r.Ax = Adc(r.Ax, 1, ref c);
            r.Dx = Adc(r.Dx, 0, ref c);
            if ((r.Dx & 0x8000) != 0)
            {
                r.Cf = true;
                return;
            }
        }
        if ((r.Bh & 0x80) != 0)
        {
            r.Ax = (ushort)~r.Ax;
            r.Dx = (ushort)~r.Dx;
            bool c = false;
            r.Ax = Adc(r.Ax, 1, ref c);
            r.Dx = Adc(r.Dx, 0, ref c);
        }
        r.Cf = false;
    }

    // ---- 119f / 11f0: Int, Frac ----

    /// <summary><c>119f</c>: A := Int(A) (CX:SI:DI left holding A's words, CL − 0x80).</summary>
    public static void Int(ref Regs r)
    {
        if (r.Al >= 0xA8)
            return;
        r.Cx = r.Ax; r.Si = r.Bx; r.Di = r.Dx;
        r.Ah = 0; r.Bx = 0; r.Dx = 0;
        int c = r.Cl - 0x80;
        r.Cl = (byte)c;
        if (c <= 0)
        {
            r.Al = 0;
            return;
        }
        while (r.Cl >= 0x10)
        {
            r.Ah = r.Bh; r.Bx = r.Dx; r.Dx = 0xFFFF;
            r.Cl -= 0x10;
        }
        if (r.Cl >= 8)
        {
            r.Ah = r.Bl; r.Bl = r.Bh; r.Bh = r.Dl; r.Dl = r.Dh; r.Dh = 0xFF;
            r.Cl -= 8;
        }
        while (r.Cl != 0)
        {
            bool cf = true;
            r.Dx = Rcr(r.Dx, ref cf);
            r.Bx = Rcr(r.Bx, ref cf);
            r.Ah = Rcr8(r.Ah, ref cf);
            r.Cl--;
        }
        r.Dx &= r.Di;
        r.Bx &= r.Si;
        r.Ah &= r.Ch;
    }

    /// <summary><c>11f0</c>: A := A − Int(A).</summary>
    public static void Frac(ref Regs r)
    {
        var a = r.A;
        Int(ref r);
        r.B = r.A;
        r.A = a;
        Sub(ref r);
    }

    // ---- 1263 / 1276: Cos, Sin ----

    private static readonly Real48 TwoPi = new(0x2183, 0xDAA2, 0x490F);
    private static readonly Real48 MinusHalfPi = new(0x2181, 0xDAA2, 0xC90F);

    /// <summary>The seven coefficients at <c>root:a247</c> (START 0x8F70 + 0x12D7), as AX, BX, DX words.</summary>
    private static readonly Real48[] SinCoefficients =
    [
        new(0x9D58, 0x9F39, 0xD73F), new(0x4360, 0x309D, 0x3092), new(0xAA67, 0x283F, 0xD732),
        new(0xB66E, 0x1D2A, 0x38EF), new(0x0D74, 0x00D0, 0xD00D), new(0x887A, 0x8888, 0x0888),
        new(0xAB7E, 0xAAAA, 0xAAAA),
    ];

    /// <summary><c>1263</c>: A := Cos(A) = Sin(π/2 − A).</summary>
    public static void Cos(ref Regs r)
    {
        r.B = MinusHalfPi;
        Add(ref r);
        if (r.Al != 0)
            r.Dh ^= 0x80;
        Sin(ref r);
    }

    /// <summary><c>1276</c>: A := Sin(A).</summary>
    public static void Sin(ref Regs r)
    {
        if (r.Al < 0x6C)
            return;
        r.B = TwoPi;
        ushort dx = r.Dx;
        r.Dh &= 0x7F;
        Compare(ref r);
        r.Dx = dx;
        if (!r.Cf)
        {
            Preserving(ref r, Div);
            var b = r.B;
            Frac(ref r);
            r.B = b;
            Preserving(ref r, Mul);
        }
        if ((r.Dh & 0x80) != 0)
            Preserving(ref r, Add);
        r.Cl--;
        Compare(ref r);
        bool below = r.Cf;
        if (!below)
            Preserving(ref r, Sub);
        r.Cl--;
        Compare(ref r);
        if (!r.Cf)
        {
            r.Cl++;
            r.Dh |= 0x80;
            Add(ref r);
        }
        if (r.Al >= 0x6C)
            Poly(ref r, SinCoefficients);
        if (below)
            return;
        if (r.Al != 0)
            r.Dh ^= 0x80;
    }

    private delegate void Op(ref Regs r);

    /// <summary><c>1177</c> / <c>1181</c> / <c>118b</c> / <c>1195</c>: the operation with CX, SI, DI kept.</summary>
    private static void Preserving(ref Regs r, Op op)
    {
        var b = r.B;
        op(ref r);
        r.B = b;
    }

    /// <summary><c>1582</c>: A := A × (1 + y(c6 + y(c5 + … y·c0))) with y = A² (<c>159b</c> the inner loop).</summary>
    private static void Poly(ref Regs r, Real48[] c)
    {
        var x = r.A;
        r.B = x;
        Mul(ref r);
        var y = r.A;
        r.A = c[0];
        r.B = y;
        Mul(ref r);
        for (int i = 1; i < c.Length; i++)
        {
            r.B = c[i];
            Add(ref r);
            r.B = y;
            Mul(ref r);
        }
        r.B = new Real48(0x0081, 0, 0);
        Add(ref r);
        r.B = x;
        Mul(ref r);
    }

    // ---- 1600: Random as a Real ----

    /// <summary><c>1600</c>: the generator stepped once, the new seed / 2^32 as a Real (exponent 0x80 down).</summary>
    public static Real48 Random(TurboPascalRandom random)
    {
        uint seed = random.NextSeed();
        ushort bx = (ushort)seed, dx = (ushort)(seed >> 16);
        byte al = 0x80;
        int cx = 0x20;
        while (true)
        {
            if ((dx & 0x8000) != 0)
                break;
            bool c = false;
            bx = Rcl(bx, ref c);
            dx = Rcl(dx, ref c);
            al--;
            if (--cx == 0)
            {
                al = 0;
                break;
            }
        }
        dx &= 0x7FFF;
        return new Real48(al, bx, dx);
    }

    // ---- far entries (value style) ----

    public static Real48 Add(Real48 a, Real48 b) => Run(a, b, Add, "add");
    public static Real48 Sub(Real48 a, Real48 b) => Run(a, b, Sub, "sub");
    public static Real48 Mul(Real48 a, Real48 b) => Run(a, b, Mul, "multiply");

    public static Real48 Div(Real48 a, Real48 b)
    {
        if ((byte)b.Ax == 0)
            throw new DivideByZeroException("Real division by zero (runtime error 200)");
        return Run(a, b, Div, "divide");
    }

    public static Real48 Sin(Real48 a) => Run(a, default, Sin, "sin");
    public static Real48 Cos(Real48 a) => Run(a, default, Cos, "cos");

    public static Real48 FromLongint(int v)
    {
        var r = new Regs { Ax = (ushort)v, Dx = (ushort)(v >> 16) };
        FromLongint(ref r);
        return r.A;
    }

    /// <summary><c>1155</c>: Trunc (runtime error 207 on overflow).</summary>
    public static int Trunc(Real48 a) => ToLongint(a, round: false);

    /// <summary><c>115d</c>: Round.</summary>
    public static int Round(Real48 a) => ToLongint(a, round: true);

    private static int ToLongint(Real48 a, bool round)
    {
        var r = new Regs { A = a, Cx = (ushort)(round ? 0x0100 : 0) };
        ToLongint(ref r);
        if (r.Cf)
            throw new OverflowException("Real to longint overflow (runtime error 207)");
        return (int)((uint)r.Dx << 16 | r.Ax);
    }

    private static Real48 Run(Real48 a, Real48 b, Op op, string what)
    {
        var r = new Regs { A = a, B = b };
        op(ref r);
        if (r.Cf)
            throw new OverflowException($"Real {what} overflow (runtime error 205)");
        return r.A;
    }
}
