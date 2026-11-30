#!/usr/bin/env python3
"""DOS text-cell drawing, row-24 messages and the timing helpers from the program itself: START routines run under
unicorn (por_emu.py) with a small EGA model, for GoldBox.Client's TextDrawProgramTests (view3d.md "Font").

Usage: python3 -I por_textdraw_oracle.py GAMEDIR OUT.json[.gz]   (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

EGA model: DS:4A1E = 1 (EGA), the shown page DS:4A16 = A000 and the draw page DS:4A18 = A200 (DS:4A1A = 1, the page
0x7147 restores). OUT to the sequencer (3C4/3C5: map mask) and graphics controller (3CE/3CF: set/reset, enable,
rotate/function, mode, bit mask) are tracked; every byte written to A000:0000-A3FF:000F goes to four plane buffers:
write mode 0 stores the byte in the planes the map mask enables, write mode 2 stores 0xFF / 0 by the byte's colour
bit (the only modes these routines use; any other register state stops the run). Before each case both pages are
filled with a pattern (pixel (x, y) = (7x + 13y + seed) mod 16) so a transparent draw would show. A case logs every
8 x 8 cell of page 0 it wrote (64 pixel indices) and whether page 1 got the same bytes.

The font (DS:5E20) is made up here: 256 random glyphs, glyph 32 blank (as the game's own space); it is stored in the
fixture. Frame symbols: Put8x8Symbol GAME.OVR 0x32392 is trapped and logged (column, row, symbol). Delay START 0xA69C
and GetKey START 0x89E9 are trapped and logged; at each Delay the row-24 cells are logged too. GetTime START 0x7CCF's
DOS call (Dos.GetTime, START 0xA3C2) is answered from the case's h, m, s, hundredths. KeyPressed START 0xA6FD and
ReadKey START 0xA70F answer from a key script for the key poll START 0x8AB2 (GetKey 0x89E9 runs as it is; its
ParamStr START 0xC63C is trapped to an empty string, its cue START 0x8BBC / 0x8C5B trapped).
Nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn import UC_HOOK_INSN, UC_HOOK_MEM_WRITE  # noqa: E402
from unicorn.x86_const import (UC_X86_INS_OUT, UC_X86_INS_IN, UC_X86_REG_AX, UC_X86_REG_DX)  # noqa: E402

GLYPH = (0x709, 0x1DF)       # 0x726F
BLANK = (0x709, 0x5EB)       # 0x767B
STRING = (0x709, 0x626)      # 0x76B6
KEYLINE = (0x709, 0xBF5)     # 0x7C85
GETTIME = (0x709, 0xC3F)     # 0x7CCF
TIMEDLINE = (0x709, 0xD68)   # 0x7DF8
SPEEDDELAY = (0x709, 0xDBE)  # 0x7E4E
CLEARBOX = (0x709, 0xDD3)    # 0x7E63
FRAME = (0x3F1, 0x000)       # 0x3F10
BLANKBOX = (0x3F1, 0x137)    # 0x4047
WINDOW = (0x3F1, 0x2E8)      # 0x41F8
ROWMSG = (0xBA, 0x1693)      # 0x2233
KEYPOLL = (0x899, 0x122)     # 0x8AB2
PUTSYM = 0x32392             # GAME.OVR
DELAY = 0xA69C
GETKEY = 0x89E9
DOSGETTIME = 0xA3C2
KEYPRESSED = 0xA6FD
READKEY = 0xA70F
PARAMSTR = 0xC63C
CUE = 0x8BBC
CUE2 = 0x8C5B
PAGE0, PAGE1 = 0xA000, 0xA200
PAGEBYTES = 0x2000


class Stop(Exception):
    pass


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


class Oracle:
    def __init__(self, gamedir, rng):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        font = bytearray(rng.randrange(256) for _ in range(256 * 8))
        font[32 * 8:33 * 8] = bytes(8)
        self.font = bytes(font)
        seg, _ = e.alloc(len(font))
        e.wb(seg * 16, self.font)
        e.set_dsptr(0x5E20, (seg, 0))
        self.text = e.alloc(0x200)
        self.planes = [bytearray(0x4000) for _ in range(4)]
        self._fills = {}
        self.touched = set()
        self.seq = {}
        self.gc = {}
        self.seq_idx = 0
        self.gc_idx = 0
        self.events = []
        self.clock = (0, 0, 0, 0)
        self.keys = []
        uc = e.uc
        uc.hook_add(UC_HOOK_INSN, self._out, None, 1, 0, UC_X86_INS_OUT)
        uc.hook_add(UC_HOOK_INSN, self._in, None, 1, 0, UC_X86_INS_IN)
        uc.hook_add(UC_HOOK_MEM_WRITE, self._mem, begin=PAGE0 * 16, end=PAGE0 * 16 + 0x4000 - 1)
        e.trap_ovr(PUTSYM, self._sym)
        e._trap(DELAY, self._delay)
        e._trap(GETKEY, self._getkey)
        e._trap(DOSGETTIME, self._gettime)
        self.getkey_trapped = True

    # ---- EGA ----
    def _out(self, uc, port, size, value, _ud):
        v = value & 0xFF
        if port == 0x3C4:
            self.seq_idx = v
        elif port == 0x3C5:
            self.seq[self.seq_idx] = v
        elif port == 0x3CE:
            self.gc_idx = v
        elif port == 0x3CF:
            self.gc[self.gc_idx] = v
        else:
            raise RuntimeError('OUT %x' % port)

    def _in(self, uc, port, size, _ud):
        raise RuntimeError('IN %x' % port)

    def _mem(self, uc, _access, addr, size, value, _ud):
        mode = self.gc.get(5, 0) & 3
        if self.gc.get(8, 0xFF) != 0xFF or self.gc.get(3, 0) != 0 or (mode == 0 and self.gc.get(1, 0) != 0):
            raise RuntimeError('EGA state not modelled: %r' % self.gc)
        mask = self.seq.get(2, 0xF)
        for k in range(size):
            off = addr + k - PAGE0 * 16
            b = (value >> (8 * k)) & 0xFF
            for p in range(4):
                if mask & (1 << p):
                    if mode == 0:
                        self.planes[p][off] = b
                    elif mode == 2:
                        self.planes[p][off] = 0xFF if b & (1 << p) else 0
                    else:
                        raise RuntimeError('write mode %d' % mode)
            self.touched.add(off)

    def fill(self, seed):
        cached = self._fills.get(seed)
        if cached:
            for p in range(4):
                self.planes[p][:] = cached[p]
            self.touched = set()
            return
        for page in (0, PAGEBYTES):
            for y in range(200):
                for xb in range(40):
                    bits = [0, 0, 0, 0]
                    for i in range(8):
                        c = (7 * (xb * 8 + i) + 13 * y + seed) & 15
                        for p in range(4):
                            if c & (1 << p):
                                bits[p] |= 0x80 >> i
                    for p in range(4):
                        self.planes[p][page + y * 40 + xb] = bits[p]
        self._fills[seed] = [bytes(b) for b in self.planes]
        self.touched = set()

    def pixel(self, page, x, y):
        off = page + y * 40 + x // 8
        bit = 0x80 >> (x % 8)
        return sum(1 << p for p in range(4) if self.planes[p][off] & bit)

    def cell(self, col, row, page=0):
        return bytes(self.pixel(page, col * 8 + i, row * 8 + j) for j in range(8) for i in range(8)).hex()

    def written(self):
        """Cells of page 0 written (col, row, pixels), page 1 equal, writes past the screen."""
        cells = set()
        beyond = 0
        p1 = set()
        for off in self.touched:
            o = off
            if o >= PAGEBYTES:
                p1.add(o - PAGEBYTES)
                continue
            if o >= 8000:
                beyond += 1
                continue
            y, xb = divmod(o, 40)
            cells.add((xb, y // 8))
        out = [[c, r, self.cell(c, r)] for c, r in sorted(cells, key=lambda t: (t[1], t[0]))]
        same = all(self.cell(c, r, 0) == self.cell(c, r, PAGEBYTES) for c, r in cells) and \
            set(o for o in self.touched if o < PAGEBYTES) == p1
        return out, same, beyond

    # ---- traps ----
    def _sym(self, e):
        self.events.append(['s', e.arg(8) & 0xFF, e.arg(6) & 0xFF, e.arg(4), e.arg(2), e.arg(0)])
        e.pop_ret(10)

    def _delay(self, e):
        row = [self.cell(c, 24) for c in range(40)]
        self.events.append(['d', e.arg(0), row])
        e.pop_ret(2)

    def _getkey(self, e):
        self.events.append(['k'])
        e.pop_ret(0, 13)

    def _gettime(self, e):
        # Dos.GetTime(var hour, minute, second, sec100: word): the last parameter nearest.
        h, m, s, hs = self.clock
        ptrs = [(e.arg(4 * k + 2), e.arg(4 * k)) for k in range(4)]  # (seg, off): sec100, second, minute, hour
        for (seg, off), v in zip(ptrs, (hs, s, m, h)):
            e.wb(seg * 16 + off, struct.pack('<H', v))
        e.pop_ret(16)

    def pstr(self, s):
        seg, off = self.text
        self.e.wb(seg * 16 + off, bytes([len(s)]) + s)
        return seg, off

    def run(self, where, args, seed, speed=3):
        e = self.e
        e.set_dsb(0x4A1E, 1)
        e.set_dsw(0x4A16, PAGE0)
        e.set_dsw(0x4A18, PAGE1)
        e.set_dsb(0x4A1A, 1)
        e.set_dsb(0x49E2, speed)
        self.seq = {2: 0xF}
        self.gc = {5: 0, 8: 0xFF}
        self.fill(seed)
        self.events = []
        try:
            e.call(where, args, limit=5_000_000)
            error = None
        except RuntimeError as x:
            error = str(x)
        cells, same, beyond = self.written()
        return {'seed': seed, 'cells': cells, 'pages': same, 'beyond': beyond, 'events': self.events, 'error': error}


def text(rng, n, low=0x20, high=0x7E):
    return bytes(rng.randint(low, high) for _ in range(n))


def main(argv):
    if len(argv) != 3:
        print(__doc__, file=sys.stderr)
        return 2
    rng = random.Random(6401)
    o = Oracle(argv[1], rng)
    out = {'font': o.font.hex()}

    glyph = []
    for k in range(700):
        if k < 512:
            ch, flag = k // 2, 1 - k % 2
            col, row, count = rng.randint(0, 39), rng.randint(0, 24), 1
        else:
            ch, flag = rng.randrange(256), rng.randint(0, 1)
            col, row, count = rng.randint(0, 45), rng.randint(0, 30), rng.choice([0, 1, 2, 3, 5, 9])
            if k % 5 == 0:  # counts that run past column 39 (the column is tested at entry only)
                col, row, count = rng.randint(34, 39), rng.randint(0, 23), rng.randint(3, 9)
        colour = rng.randint(0, 15)
        args = [col, row, colour, count, ch, flag]
        glyph.append(dict(o.run(GLYPH, tuple(args), rng.randrange(16)), args=args))
    out['glyph'] = glyph

    strings = []
    for k in range(300):
        col = rng.choice([rng.randint(0, 39), rng.randint(0, 45)])
        row = rng.choice([rng.randint(0, 24), rng.randint(0, 45)])
        n = rng.choice([0, 1, rng.randint(1, 40), rng.randint(1, 80)])
        s = text(rng, n, 0, 255) if k % 4 == 0 else text(rng, n)
        colour = rng.randint(0, 15)
        seg, off = o.pstr(s)
        strings.append(dict(o.run(STRING, (col, row, colour, seg, off), rng.randrange(16)),
                            args=[col, row, colour], text=s.hex()))
    out['string'] = strings

    blanks = []
    for k in range(150):
        col, row = rng.randint(0, 41), rng.randint(0, 26)
        count = rng.randint(0, 40 - min(col, 39)) if k % 6 else rng.randint(0, 45)
        args = [col, row, rng.randint(0, 15), count]
        blanks.append(dict(o.run(BLANK, tuple(args), rng.randrange(16)), args=args))
    out['blank'] = blanks

    boxes = []
    for k in range(240):
        x0, y0 = rng.randint(0, 39), rng.randint(0, 24)
        x1, y1 = rng.randint(x0, 39), rng.randint(y0, 24)
        where = BLANKBOX if k % 2 == 0 else CLEARBOX
        boxes.append(dict(o.run(where, (x0, y0, x1, y1), rng.randrange(16)), args=[x0, y0, x1, y1],
                          routine='4047' if k % 2 == 0 else '7E63'))
    out['box'] = boxes

    frames = []
    for k in range(200):
        x0, y0 = rng.randint(0, 39), rng.randint(0, 24)
        x1, y1 = rng.randint(x0, 39), rng.randint(y0, 24)
        style = 0 if k % 8 else rng.randint(1, 3)
        frames.append(dict(o.run(FRAME, (x0, y0, x1, y1, style), rng.randrange(16)), args=[x0, y0, x1, y1, style]))
    out['frame'] = frames

    windows = []
    for k in range(200):
        x0, y0 = rng.randint(1, 30), rng.randint(1, 20)
        x1, y1 = rng.randint(x0, 38), rng.randint(y0, 23)
        n = rng.choice([0, 0, rng.randint(1, x1 - x0 + 1), rng.randint(1, 45)])
        s = text(rng, n)
        colour = rng.randint(0, 15)
        seg, off = o.pstr(s)
        windows.append(dict(o.run(WINDOW, (x0, y0, x1, y1, 0, colour, seg, off), rng.randrange(16)),
                            args=[x0, y0, x1, y1, 0, colour], text=s.hex()))
    out['window'] = windows

    lines = []
    for k in range(240):
        kind = ('7C85', '7DF8', '2233')[k % 3]
        n = rng.choice([0, rng.randint(1, 40), rng.randint(30, 60)])
        s = text(rng, n)
        colour = rng.randint(0, 15)
        speed = rng.randint(0, 9) if k % 10 else rng.randint(10, 255)
        seg, off = o.pstr(s)
        args = {'7C85': (colour, seg, off), '7DF8': (seg, off, colour), '2233': (seg, off)}[kind]
        where = {'7C85': KEYLINE, '7DF8': TIMEDLINE, '2233': ROWMSG}[kind]
        lines.append(dict(o.run(where, args, rng.randrange(16), speed), routine=kind, text=s.hex(),
                          colour=colour, speed=speed))
    out['line'] = lines

    speeds = []
    for sp in range(256):
        r = o.run(SPEEDDELAY, (), 0, sp)
        speeds.append([sp, [ev[1] for ev in r['events'] if ev[0] == 'd'], len(r['cells'])])
    out['speed'] = speeds

    clock = []
    for k in range(24 * 60 + 400):
        if k < 24 * 60:
            h, m = divmod(k, 60)
            s, hs = rng.randint(0, 59), rng.randint(0, 99)
        else:
            h, m, s, hs = rng.randint(0, 23), rng.randint(0, 59), rng.randint(0, 59), rng.randint(0, 99)
        o.clock = (h, m, s, hs)
        o.e.uc.reg_write(UC_X86_REG_DX, 0)
        ax, dx = o.e.call(GETTIME)
        clock.append([h, m, s, hs, ax | dx << 16])
    out['clock'] = clock

    # The key poll: KeyPressed / ReadKey from a script, GetKey 0x89E9 run (not trapped).
    o.e.traps[GETKEY] = None
    polls = []
    state = {}

    def kp(e):
        e.pop_ret(0, 1 if state['keys'] else 0)

    def rk(e):
        state['read'] += 1
        e.pop_ret(0, state['keys'].pop(0))

    def ps(e):
        # ParamStr(1): an empty string into the caller's buffer
        seg, off = e.arg(4), e.arg(2)
        e.wb(seg * 16 + off, b'\x00')
        e.pop_ret(2)

    def cue(e):
        state['cues'].append(e.arg(0))
        e.pop_ret(2)

    o.e._trap(KEYPRESSED, kp)
    o.e._trap(READKEY, rk)
    o.e._trap(PARAMSTR, ps)
    o.e._trap(CUE, cue)
    o.e._trap(CUE2, lambda e: (state['cues'].append(-1), e.pop_ret(0)))
    for k in range(200):
        keys = [rng.choice([0x0D, 0x20, 0x41, 0x61, 0x13, 0x1B, 0x00, 0x48]) for _ in range(rng.randint(0, 3))]
        sound = rng.choice([0, 1, 2])
        state.update(keys=list(keys), read=0, cues=[])
        o.e.set_dsb(0x5372, sound)
        o.e.set_dsb(0x5373, rng.choice([0, 1]))
        o.e.call(KEYPOLL, ())
        polls.append({'keys': keys, 'sound': sound, 'read': state['read'], 'left': state['keys'],
                      'sound_after': o.e.dsb(0x5372), 'cues': state['cues']})
    out['poll'] = polls

    data = json.dumps(out, separators=(',', ':')).encode()
    if argv[2].endswith('.gz'):
        import gzip
        data = gzip.compress(data, 9, mtime=0)
    with open(argv[2], 'wb') as f:
        f.write(data)
    print({k: len(v) for k, v in out.items() if isinstance(v, list)})
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
