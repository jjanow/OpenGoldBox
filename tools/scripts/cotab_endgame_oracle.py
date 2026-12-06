#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: the end game's fireworks (tpov_00ac:0000..:0b75) and the Turbo Pascal Real routines
they use, run by the program itself (por_emu.py, unicorn), for GoldBox.Core's CotabFireworksProgramTests and
TurboPascalRealTests (docs/re/cotab-ecl.md §5b "The end game").

Usage (run with ``python3 -I``; needs unicorn 2.x; inputs are untrusted data):
    cotab_endgame_oracle.py GAMEDIR OUT.json [N]
    cotab_endgame_oracle.py GAMEDIR --intr          the instruction count of one Intr call (the fireworks' pace)

Kinds (N scales the case counts, default 1):
- real: the System unit's Real entries (START segment 0x8F7): add 112b, sub 1131, mul 113d, div 1143, compare 114d,
  longint -> Real 1151, Trunc 1155, Round 115d, Int 119f, Frac 11f0, Cos 1263, Sin 1276, Random 1600; the registers
  in (AX BX DX = A, CX SI DI = B) and out (AX BX CX DX SI DI, CF, ZF), or 'error' (a runtime error).
- setup: tpov_00ac:00b8(x, y, vx, vy, @sizes) on a buffer prefilled with 0xEE at DS:4AE6; out: the buffer (0xAC8),
  DS:4AEA..4AF9, RandSeed, the pixel log.
- path: :085e(draw, steps, @x, @y, @vx, @vy) (DS:4AFF..4B05); out: the four words, the log, RandSeed.
- sparks: :00b8 then :079b (the spark steps :04f7 and the put-back) on the same buffer; out: the log, buffer, seed.
- loop: :09f4 whole (GetMem / FreeMem trapped), seeded so that a burst comes within ~40000 draws; KeyPressed answers
  false until the case's burst count, then true with the case's key (ReadKey; a 0 key reads again later).
- recolour: root:3853(frame, random, 0, @to, @from), the PIC frame recolour of the spirit ($4CFF), on made-up frames
  in each video layout; out: the frame data, DS:7761, RandSeed.
Every kind runs with the video byte DS:5000 = 0, 1, 2. The screen is a 320 x 200 surface of colours 0..15 given by
surface(x, y, s) below (the same formula in the C# test). The log: ['put', x, y, c], ['get', x, y, c],
['pal', reg, value], ['delay', ms], ['key?', answer], ['key', k]. RandSeed is DS:47F0.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import (UC_X86_REG_AX, UC_X86_REG_BX, UC_X86_REG_CX, UC_X86_REG_DX,  # noqa: E402
                               UC_X86_REG_SI, UC_X86_REG_DI, UC_X86_REG_EFLAGS)

U_AC = 0x2593F
SETUP, STEPS, PATH, LOOP = U_AC + 0x00B8, U_AC + 0x079B, U_AC + 0x085E, U_AC + 0x09F4
SYS = 0x8F7
REAL = {'add': 0x112B, 'sub': 0x1131, 'mul': 0x113D, 'div': 0x1143, 'cmp': 0x114D, 'long': 0x1151,
        'trunc': 0x1155, 'round': 0x115D, 'int': 0x119F, 'frac': 0x11F0, 'cos': 0x1263, 'sin': 0x1276,
        'random': 0x1600}
INTR, DELAY, KEYPRESSED, READKEY, GETMEM, FREEMEM = 0x813B, 0x868C, 0x86EB, 0x86FD, 0x91AF, 0x91C4
SEED, VIDEO, BUF, LIFE, KEY = 0x47F0, 0x5000, 0x4AE6, 0x4AEA, 0x4AFA
SIZES, PX, PY, PVX, PVY = 0x4AFB, 0x4AFF, 0x4B01, 0x4B03, 0x4B05
BUFSIZE = 0xAC8


def surface(x, y, s):
    """The test screen's colour at (x, y) for surface seed s (also in CotabFireworksProgramTests)."""
    v = (x * 7 + y * 13 + s * 5 + ((x * y + s) >> 3)) & 0xFFFF
    return (v ^ (v >> 4)) & 15


class EndOracle:
    def __init__(self, gamedir):
        def find(name):
            for f in os.listdir(gamedir):
                if f.upper() == name:
                    return os.path.join(gamedir, f)
            raise FileNotFoundError(name)
        with open(find('START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find('GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        self.log = []
        self.s = 0
        self.screen = {}
        self.keys = []
        self.bursts_before_key = 0
        e.trap_start(0, INTR, self._intr)
        e.trap_start(0, DELAY, self._delay)
        e.trap_start(0, KEYPRESSED, self._keypressed)
        e.trap_start(0, READKEY, self._readkey)
        e.trap_start(0, GETMEM, self._getmem)
        e.trap_start(0, FREEMEM, self._freemem)
        self.stub = e.alloc(64)
        self.heap_mark = e.heap

    # ---- traps ----
    def pixel(self, x, y):
        if (x, y) in self.screen:
            return self.screen[(x, y)]
        return surface(x, y, self.s) if 0 <= x < 320 and 0 <= y < 200 else 0

    def _intr(self, em):
        n = em.arg(4) & 0xFF
        off, seg = em.arg(0), em.arg(2)
        lin = seg * 16 + off
        ax, bx, cx, dx = struct.unpack('<4H', em.rb(lin, 8))
        if n != 0x10:
            raise RuntimeError('Intr %#x' % n)
        ah, al = ax >> 8, ax & 0xFF
        if ah == 0x0C:
            self.screen[(cx, dx)] = al
            self.log.append(['put', cx, dx, al])
        elif ah == 0x0D:
            c = self.pixel(cx, dx)
            self.log.append(['get', cx, dx, c])
            em.wb(lin, bytes([c]))
        elif ah == 0x10 and al == 0:
            self.log.append(['pal', bx & 0xFF, bx >> 8])
        else:
            raise RuntimeError('int 10h ax=%04x' % ax)
        em.pop_ret(6)

    def _delay(self, em):
        self.log.append(['delay', em.arg(0)])
        em.pop_ret(2)

    def _keypressed(self, em):
        a = 1 if self.bursts_before_key <= 0 and self.keys else 0
        self.bursts_before_key -= 1
        self.log.append(['key?', a])
        em.pop_ret(0, a)

    def _readkey(self, em):
        k = self.keys.pop(0)
        self.log.append(['key', k])
        em.pop_ret(0, k)

    def _getmem(self, em):
        size = em.arg(0)
        seg, off = em.alloc(max(size, 1))
        em.wb(seg * 16 + off, b'\xee' * size)
        self.log.append(['getmem', size])
        em.pop_ret(2, off)
        em.uc.reg_write(UC_X86_REG_DX, seg)

    def _freemem(self, em):
        self.log.append(['freemem', em.arg(0)])
        em.pop_ret(6)

    # ---- helpers ----
    def fresh(self, seed, video, s):
        e = self.e
        e.heap = self.heap_mark
        e.set_dsw(SEED, seed & 0xFFFF)
        e.set_dsw(SEED + 2, seed >> 16)
        e.set_dsb(VIDEO, video)
        self.log = []
        self.screen = {}
        self.s = s

    def seed(self):
        return self.e.dsw(SEED) | self.e.dsw(SEED + 2) << 16

    def real(self, op, a, b):
        """A far Real entry with AX BX DX = a, CX SI DI = b; returns the registers and flags after, or None."""
        e = self.e
        seg, _ = self.stub
        # fixed code (unicorn keeps translated blocks, so the code is never rewritten), the operands as data at +0x40
        code = b''.join(b'\x2e' + op + struct.pack('<H', 0x40 + 2 * i) for i, op in enumerate(
            (b'\xa1', b'\x8b\x1e', b'\x8b\x16', b'\x8b\x0e', b'\x8b\x36', b'\x8b\x3e')))
        code += b'\x2e\xff\x1e\x4c\x00\xcb'
        e.wb(seg * 16, code)
        e.wb(seg * 16 + 0x40, struct.pack('<6H', *(a + b)) + struct.pack('<HH', REAL[op], SYS))
        try:
            e.call((seg, 0), limit=200000)
        except Exception:
            return None
        uc = e.uc
        fl = uc.reg_read(UC_X86_REG_EFLAGS)
        return [uc.reg_read(r) for r in (UC_X86_REG_AX, UC_X86_REG_BX, UC_X86_REG_DX, UC_X86_REG_CX, UC_X86_REG_SI,
                                         UC_X86_REG_DI)] + [fl & 1, (fl >> 6) & 1]

    def buffer(self):
        e = self.e
        seg, off = e.dsptr(BUF)
        return e.rb(seg * 16 + off, BUFSIZE)

    def set_buffer(self):
        e = self.e
        seg, off = e.alloc(BUFSIZE)
        e.wb(seg * 16, b'\xee' * BUFSIZE)
        e.set_dsptr(BUF, (seg, off))


def rand_real(rng):
    k = rng.random()
    if k < 0.05:
        return [0, rng.randrange(65536), rng.randrange(65536)]  # a zero with mantissa bits
    if k < 0.15:
        exp = rng.choice([1, 2, 0x28, 0x58, 0x6B, 0x6C, 0xA7, 0xA8, 0xC0, 0xFE, 0xFF])
    elif k < 0.75:
        exp = 0x81 + rng.randrange(-12, 14)
    else:
        exp = rng.randrange(1, 256)
    lo = rng.choice([0, 0, rng.randrange(256)])
    mid = rng.choice([0, rng.randrange(65536), rng.randrange(65536)])
    hi = rng.randrange(65536)
    return [exp | lo << 8, mid, hi]


def long_real(rng, o):
    v = rng.choice([rng.randrange(-100, 100), rng.randrange(-2 ** 31, 2 ** 31), rng.randrange(-70000, 70000)])
    r = o.real('long', [v & 0xFFFF, 0, (v >> 16) & 0xFFFF], [0, 0, 0])
    return [r[0], r[1], r[2]]


def make_real(o, rng, scale):
    cases = []
    two = ['add', 'sub', 'mul', 'div', 'cmp']
    for _ in range(300 * scale):
        op = rng.choice(two)
        a = rand_real(rng) if rng.random() < 0.7 else long_real(rng, o)
        if rng.random() < 0.3:
            b = list(a)
            b[2] ^= rng.choice([0, 0x8000])
            if rng.random() < 0.5:
                b[0] = (b[0] & 0xFF00) | max(1, min(255, (a[0] & 0xFF) + rng.randrange(-45, 46)))
        else:
            b = rand_real(rng)
        if op == 'div' and b[0] & 0xFF == 0:
            b[0] |= 0x81
        cases.append({'op': op, 'a': a, 'b': b})
    for _ in range(80 * scale):
        v = rng.choice([rng.randrange(-100, 100), rng.randrange(-2 ** 31, 2 ** 31), rng.randrange(-70000, 70000),
                        rng.choice([0, -1, 1, -2 ** 31, 2 ** 31 - 1, 65535, 65536, -65536, 255, 256])])
        cases.append({'op': 'long', 'a': [v & 0xFFFF, 0, (v >> 16) & 0xFFFF], 'b': [0, 0, 0]})
    for op in ('trunc', 'round', 'int', 'frac'):
        for _ in range(80 * scale):
            a = rand_real(rng)
            if op in ('trunc', 'round') and rng.random() < 0.7:
                a[0] = (a[0] & 0xFF00) | (0x81 + rng.randrange(-3, 31))
            cases.append({'op': op, 'a': a, 'b': [rng.randrange(65536) & 0x00FF, 0, 0]})
    k = (0x83 | 0xDC << 8, 0xCF80, 0x490F)  # :00b8's angle constant (cx = 0xdc83, si = 0xcf80, di = 0x490f)
    for op in ('sin', 'cos'):
        for _ in range(200 * scale):
            t = rng.random()
            if t < 0.5:
                # the burst's angles: Random * the constant
                r = o.real('mul', o.real('random', [0, 0, 0], [0, 0, 0])[:3], list(k))
                a = r[:3]
            elif t < 0.8:
                a = rand_real(rng)
                a[0] = (a[0] & 0xFF00) | (0x81 + rng.randrange(-30, 8))
            else:
                a = rand_real(rng)
            cases.append({'op': op, 'a': a, 'b': [0, 0, 0]})
    for _ in range(100 * scale):
        cases.append({'op': 'random', 'seed': rng.choice([rng.randrange(2 ** 32), rng.randrange(256),
                                                          rng.randrange(2 ** 32) & 0xFFFF0000])})
    out = []
    for c in cases:
        if c['op'] == 'random':
            o.fresh(c['seed'], 0, 0)
            r = o.real('random', [0, 0, 0], [0, 0, 0])
            c['out'] = r[:3]
            c['seedAfter'] = o.seed()
        else:
            r = o.real(c['op'], c['a'], c['b'])
            c['out'] = r if r is not None else 'error'
        out.append(c)
    return out


def burst_seed(rng, limit=40000):
    """A seed whose Random(10000) gives 0 within limit draws (09f4's burst)."""
    while True:
        s0 = s = rng.randrange(2 ** 32)
        for i in range(limit):
            s = (s * 0x08088405 + 1) & 0xFFFFFFFF
            if (s >> 16) % 10000 == 0:
                return s0, i + 1


def make_setup(o, rng, scale, kind):
    cases = []
    for video in (0, 1, 2):
        for _ in range(20 * scale):
            seed = rng.randrange(2 ** 32)
            s = rng.randrange(65536)
            x, y = rng.randrange(60, 170), rng.randrange(10, 75)
            vx, vy = rng.randrange(30, 60), rng.randrange(-4, 16)
            sizes = [rng.choice([1, rng.randrange(2, 7)]) for _ in range(3)]
            o.fresh(seed, video, s)
            o.set_buffer()
            e = o.e
            e.wb(e.ds(SIZES), bytes(sizes))
            args = [x, y, vx, vy, e.dseg, SIZES]
            e.call(SETUP, args)
            c = {'video': video, 'seed': seed, 'surface': s, 'x': x, 'y': y, 'vx': vx, 'vy': vy, 'sizes': sizes}
            if kind == 'sparks':
                c['afterSetup'] = o.buffer().hex()
                e.call(STEPS, args)
            c['buffer'] = o.buffer().hex()
            c['cells'] = e.rb(e.ds(LIFE), 16).hex()
            c['seedAfter'] = o.seed()
            c['log'] = o.log
            cases.append(c)
    return cases


def make_path(o, rng, scale):
    cases = []
    for video in (0, 1, 2):
        for _ in range(20 * scale):
            seed = rng.randrange(2 ** 32)
            s = rng.randrange(65536)
            draw = rng.choice([0, 1])
            if rng.random() < 0.6:
                x = y = 0x41
                vx, vy, steps = rng.randrange(35, 55), -rng.randrange(50, 55), 0x3C
            else:
                x, y = rng.randrange(0, 200), rng.randrange(-10, 90)
                vx, vy, steps = rng.randrange(-60, 60), rng.randrange(-80, 20), rng.choice([0, 1, 2, 30, 60, 70])
            o.fresh(seed, video, s)
            e = o.e
            for a, v in ((PX, x), (PY, y), (PVX, vx), (PVY, vy)):
                e.set_dsw(a, v)
            d = e.dseg
            e.call(PATH, [d, PX, d, PY, d, PVX, d, PVY, steps, draw])
            cases.append({'video': video, 'seed': seed, 'surface': s, 'draw': draw, 'steps': steps, 'x': x, 'y': y,
                          'vx': vx, 'vy': vy,
                          'out': [struct.unpack('<h', struct.pack('<H', e.dsw(a)))[0] for a in (PX, PY, PVX, PVY)],
                          'seedAfter': o.seed(), 'log': o.log})
    return cases


def make_loop(o, rng, scale):
    cases = []
    for video in (0, 1, 2):
        for i in range(4 * scale):
            seed, first = burst_seed(rng)
            s = rng.randrange(65536)
            o.fresh(seed, video, s)
            o.bursts_before_key = rng.choice([0, 0, 1])
            o.keys = [rng.choice([0x20, 0x0D, 0x1B, 0x41])] if i % 3 else [0, 0x48, 0x0D]
            keys = list(o.keys)
            bk = o.bursts_before_key
            e = o.e
            e.call(LOOP, [], limit=2_000_000_000)
            cases.append({'video': video, 'seed': seed, 'surface': s, 'keys': keys, 'burstsBeforeKey': bk,
                          'firstBurst': first, 'key': e.dsb(KEY), 'seedAfter': o.seed(), 'log': o.log})
            o.keys = []
    return cases


RECOLOUR = 0x3853


def make_recolour(o, rng, scale):
    """root:3853(frame, random, 0, @to, @from) on a made-up one-frame picture (header +0 rows, +2 width in 8-pixel
    units, +8 frames = 1, +9 the CGA nibble map, +0x11 the frame size, data at +0x17)."""
    cases = []
    e = o.e
    for video in (0, 1, 2):
        for _ in range(12 * scale):
            seed = rng.randrange(2 ** 32)
            rows, width = rng.randrange(1, 12), rng.randrange(1, 12)
            size = rows * width * (2 if video == 0 else 4)
            data = bytes(rng.choice([rng.randrange(256), 0, 0xFF, 0x55, 0xAA, 0x0F, 0xF0]) for _ in range(size))
            cmap = bytes(rng.randrange(256) for _ in range(8))
            spirit = rng.random() < 0.6
            frm = list(range(16)) if spirit else [rng.randrange(16) for _ in range(16)]
            to = [12, 12, 12, 12, 4, 5, 6, 7, 12, 12, 10, 12, 12, 12, 14, 12] if spirit else [rng.randrange(16) for _ in range(16)]
            rand = 1 if spirit or rng.random() < 0.7 else 0
            o.fresh(seed, video, 0)
            pseg, poff = e.alloc(0x17 + size)
            hdr = struct.pack('<HH', rows, width) + bytes(4) + bytes([1]) + cmap + struct.pack('<HHH', size, 0, 0)
            e.wb(pseg * 16, hdr + data)
            tseg, toff = e.alloc(32)
            e.wb(tseg * 16, bytes(to) + bytes(frm))
            e.set_dsb(0x7761, 0x99)
            e.call((0, RECOLOUR), [tseg, 16, tseg, 0, 0, rand, pseg, poff])
            cases.append({'video': video, 'seed': seed, 'rows': rows, 'width': width, 'map': cmap.hex(), 'from': frm,
                          'to': to, 'random': rand, 'data': data.hex(), 'out': e.rb(pseg * 16 + 0x17, size).hex(),
                          'header': e.rb(pseg * 16, 0x17).hex(), 'ds7761': e.dsb(0x7761), 'seedAfter': o.seed()})
    return cases


def count_intr(gamedir):
    """Instructions of one Intr call (root:813b), the handler being a single IRET. Intr pushes its own segment and
    offset 0x45 as the handler's return frame, so it must be entered through the Dos unit's segment (paragraph 0x813,
    offset 0x0B): called as 0000:813B the frame names 0000:0045 and the run goes astray (s122)."""
    from unicorn import UC_HOOK_CODE
    with open(next(os.path.join(gamedir, f) for f in os.listdir(gamedir) if f.upper() == 'START.EXE'), 'rb') as f:
        exe = f.read()
    with open(next(os.path.join(gamedir, f) for f in os.listdir(gamedir) if f.upper() == 'GAME.OVR'), 'rb') as f:
        ovr = f.read()
    e = Emu(exe, ovr)
    seg, _ = e.alloc(16)
    e.wb(seg * 16, b'\xcf')                                   # the handler: IRET
    e.wb(0x10 * 4, struct.pack('<HH', 0, seg))
    rseg, _ = e.alloc(32)
    e.wb(rseg * 16, struct.pack('<10H', 0x0C05, 0, 10, 20, 0, 0, 0, 0, 0, 0))
    n = [0]

    def step(_uc, _addr, _size, _ud):
        n[0] += 1
    e.uc.hook_add(UC_HOOK_CODE, step)
    e.call((INTR >> 4, INTR & 15), args=(0x10, rseg, 0), limit=5000)
    return n[0] - 2                                            # without the IRET and the sentinel's HLT


def main(argv):
    if len(argv) == 3 and argv[2] == '--intr':
        print('Intr root:813b: %d instructions (the handler an IRET, not counted)' % count_intr(argv[1]))
        return 0
    if len(argv) not in (3, 4):
        print(__doc__)
        return 2
    o = EndOracle(argv[1])
    scale = int(argv[3]) if len(argv) == 4 else 1
    rng = random.Random(20261204)
    out = {'source': 'GAME.OVR / START.EXE v1.3 run under unicorn (tools/scripts/cotab_endgame_oracle.py)'}
    out['real'] = make_real(o, rng, scale)
    out['setup'] = make_setup(o, rng, scale, 'setup')
    out['sparks'] = make_setup(o, rng, scale, 'sparks')
    out['path'] = make_path(o, rng, scale)
    out['loop'] = make_loop(o, rng, scale)
    out['recolour'] = make_recolour(o, rng, scale)
    with open(argv[2], 'w') as f:
        json.dump(out, f, separators=(',', ':'))
        f.write('\n')
    print(', '.join('%s %d' % (k, len(v)) for k, v in out.items() if isinstance(v, list)))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
