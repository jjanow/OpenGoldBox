#!/usr/bin/env python3
"""SotSB Amiga music fixtures from the program itself: runs Secret of the Silver Blades Amiga v1.0's MX player (disk 1's
`Secret`, hunk 0 +0x4A202 ... +0x4C38E, docs/re/sound.md §10) under unicorn (m68k) and records what it asks of
audio.device on every vertical blank.

Usage: python3 -I sotsb_amiga_music_oracle.py SECRET SECRET.MX OUT.json [TICKS] [--full]
       python3 -I sotsb_amiga_music_oracle.py --coverage SECRET SECRET.MX [TICKS]   driver offsets never run

The hunk file is loaded with every hunk at 0x100000 * (index + 1) and its RELOC32 entries applied. A run is what the
dispatcher (h0:31bb0) does for a track word: the player's init (h0:4AC0A, at start-up), the load of SECRET.MX
(h0:4C094 with a file handle, as the start-up's callback h0:31d46), then select (h0:4B950, the track) and start
(h0:4B852, position 0); then the vertical-blank tick (h0:4B3AE, reached through the VERTB server h0:4C364 and Cause
of h0:4C376) TICKS times (default 6000). The machine is a PAL A500 with Kickstart 1.3: exec version 34 (so the
player never writes DMACON itself, h0:4B20C), VBlankFrequency 50, graphics' DisplayFlags PAL.

Exec, dos and audio.device are stubs: AllocMem from a heap (MEMF_CLEAR honoured), GetMsg / ReplyMsg keep each port's
messages in order, OpenDevice gives the audio unit (channels 0-3). audio.device's BeginIO is recorded, not played:
CMD_WRITE (3) is kept on its channel until a CMD_FLUSH (8) of that channel replies it (with IOERR_ABORTED) - a write's
own end (its cycles played) is not modelled, which the music path does not wait on (every voice release flushes its
channel, h0:4A694). Per tick the JSON holds the requests in order as
"CMD/UNITMASK/FLAGS[/DATA/LENGTH/PERIOD/VOLUME/CYCLES]" (hex; PERIOD / VOLUME "-" without ADIOF_PERVOL; DATA as "i<instrument>+<offset>", the instrument's
sample block, or "0"), "wREG:VALUE" for a custom-chip write (the player's own AUDxPER / AUDxVOL long after a flush), plus "led:0|1" when the player writes CIA-A's LED bit (1 = LED bright, the filter on),
joined by spaces; the file keeps, per run of BLOCK (25) ticks, the first 16 hex digits of the SHA-1 of those ticks'
lines joined by newlines (GoldBox.Core's SotsbAmigaMusicTests computes the same), or the lines with --full. The code
bytes at every entry point are checked first.

The output holds requests only (no samples); it goes in tests/fixtures-private all the same.
"""
import hashlib
import json
import struct
import sys

from unicorn import Uc, UC_ARCH_M68K, UC_MODE_BIG_ENDIAN, UC_HOOK_CODE, UC_HOOK_MEM_WRITE
from unicorn.m68k_const import (UC_CPU_M68K_M68040, UC_M68K_REG_A0, UC_M68K_REG_A1, UC_M68K_REG_A7,
                                UC_M68K_REG_D0, UC_M68K_REG_D1, UC_M68K_REG_D2, UC_M68K_REG_D3, UC_M68K_REG_PC)

BLOCK = 25
SENTINEL = 0x80000
STACK_TOP = 0x7F000
CIA = 0xBFE000
HEAP = 0x400000
HEAP_SIZE = 0x100000
EXEC, DOS, GFX, AUDIO = 0xF0000, 0xF8000, 0xFC000, 0xE8000
STUBS = 0xD0000
VECTORS = 0x80            # library vectors per base (offsets -6 ... -0x300)

# Entry points (hunk 0 offsets) and the code bytes checked there.
CHECKS = [
    (0x4AC0A, '2f0e4ab9'),          # init: move.l a6,-(a7); tst.l ...
    (0x4C094, '206f0004202f0008'),  # load: movea.l 4(a7),a0; move.l 8(a7),d0
    (0x4B950, '202f0004b079'),      # select: move.l 4(a7),d0; cmp.w ...
    (0x4B852, '202f00043f02'),      # start: move.l 4(a7),d0; move.w d2,-(a7)
    (0x4B3AE, '48e73c32554f'),      # tick: movem.l d2-d5/a2-a3/a6,-(a7); subq.w #2,a7
]
# Absolute data the player reads (h1 offsets): SysBase, DOSBase, GfxBase copies.
SYSBASE, DOSBASE, GFXBASE = 0x652BC - 0x5C390, 0x652AC - 0x5C390, 0x5F800 - 0x5C390
# The entry points, the player's code range (hunk 0), h1's linear address, the instruments' first blocks ($60764) and
# the track count ($606D6) as linear addresses: SotSB's. tools/scripts/pod_amiga_music_oracle.py sets PoD's.
INIT, LOAD, SELECT, START, TICK = 0x4AC0A, 0x4C094, 0x4B950, 0x4B852, 0x4B3AE
PLAYER = (0x4A202, 0x4C38E)
H1, SLOTS, COUNT = 0x5C390, 0x60764, 0x606D6


def base(i):
    return 0x100000 * (i + 1)


def load_hunks(data):
    L = lambda o: struct.unpack('>I', data[o:o + 4])[0]
    if L(0) != 0x3F3:
        raise SystemExit('not an AmigaDOS hunk executable')
    o = 4
    while L(o):
        o += 4 + 4 * L(o)
    o += 4
    first, last = L(o + 4), L(o + 8)
    o += 12 + 4 * (last - first + 1)
    hunks, relocs = [], []
    while o + 4 <= len(data):
        t = L(o) & 0x3FFFFFFF
        o += 4
        if t in (0x3E9, 0x3EA):
            n = L(o)
            hunks.append(bytearray(data[o + 4:o + 4 + 4 * n]))
            o += 4 + 4 * n
        elif t == 0x3EB:
            hunks.append(bytearray(4 * L(o)))
            o += 4
        elif t == 0x3EC:
            while True:
                n = L(o)
                o += 4
                if n == 0:
                    break
                tgt = L(o)
                o += 4
                relocs += [(len(hunks) - 1, tgt, L(o + 4 * k)) for k in range(n)]
                o += 4 * n
        elif t == 0x3F2:
            pass
        else:
            raise SystemExit('unhandled hunk type %x' % t)
    for h, tgt, off in relocs:
        v = struct.unpack('>I', hunks[h][off:off + 4])[0] + base(tgt)
        hunks[h][off:off + 4] = struct.pack('>I', v)
    return hunks


class Amiga:
    def __init__(self, program, mx):
        self.hunks = load_hunks(open(program, 'rb').read())
        for off, hexs in CHECKS:
            b = bytes.fromhex(hexs)
            if bytes(self.hunks[0][off:off + len(b)]) != b:
                raise SystemExit('code bytes differ at hunk 0 +0x%X: not SotSB Amiga v1.0' % off)
        self.mx = open(mx, 'rb').read()
        uc = Uc(UC_ARCH_M68K, UC_MODE_BIG_ENDIAN)
        uc.ctl_set_cpu_model(UC_CPU_M68K_M68040)
        uc.mem_map(0, 0x100000)
        for i, b in enumerate(self.hunks):
            uc.mem_map(base(i), 0x100000)       # the hunk header sizes may exceed the data (BSS tails)
            uc.mem_write(base(i), bytes(b))
        uc.mem_map(HEAP, HEAP_SIZE)
        uc.mem_map(CIA, 0x1000)
        uc.mem_map(0xDFF000, 0x1000)
        uc.mem_write(SENTINEL, b'\x4e\x72\x27\x00')
        self.uc = uc
        self.heap = HEAP
        self.allocs = []          # (address, size)
        self.ports = {}           # port address -> [message addresses]
        self.queued = {c: [] for c in range(4)}
        self.fpos = 0
        self.line = []
        self.led = None
        self.handlers = {}
        self._library(EXEC, {0xC6: self.alloc_mem, 0xD2: self.nop, 0xA8: self.nop, 0xAE: self.nop,
                             0xB4: self.cause, 0x1BC: self.open_device, 0x1C2: self.nop, 0x174: self.get_msg,
                             0x17A: self.reply_msg, 0x270: self.copy_mem, 0x144: self.nop})
        self._library(DOS, {0x2A: self.dos_read, 0x42: self.dos_seek, 0x24: self.nop})
        self._library(AUDIO, {0x1E: self.begin_io})
        self._library(GFX, {})
        w = uc.mem_write
        w(EXEC + 0x14, struct.pack('>H', 34))
        w(EXEC + 0x212, bytes([50, 50]))
        w(GFX + 0xCE, struct.pack('>H', 4))
        w(base(1) + SYSBASE, struct.pack('>I', EXEC))
        w(base(1) + DOSBASE, struct.pack('>I', DOS))
        w(base(1) + GFXBASE, struct.pack('>I', GFX))
        uc.mem_write(4, struct.pack('>I', EXEC))
        uc.hook_add(UC_HOOK_CODE, self._stub, begin=STUBS, end=STUBS + 0x4000)
        uc.hook_add(UC_HOOK_MEM_WRITE, self._cia, begin=CIA, end=CIA + 0xFFF)
        uc.hook_add(UC_HOOK_MEM_WRITE, self._custom, begin=0xDFF0A0, end=0xDFF0DF)

    def _library(self, lib, funcs):
        for k in range(1, VECTORS + 1):
            off = 6 * k
            stub = STUBS + 0x1000 * [EXEC, DOS, AUDIO, GFX].index(lib) + 2 * k
            self.uc.mem_write(lib - off, b'\x4e\xf9' + struct.pack('>I', stub))
            self.uc.mem_write(stub, b'\x4e\x75')
            self.handlers[stub] = funcs.get(off, self._missing(lib, off))

    def _missing(self, lib, off):
        def f():
            raise SystemExit('unexpected library call %x -%x' % (lib, off))
        return f

    def _stub(self, uc, addr, _size, _ud):
        self.handlers[addr]()

    def _cia(self, uc, _access, addr, size, value, _ud):
        if addr == CIA + 1:
            led = 0 if value & 2 else 1
            self.line.append('led:%d' % led)
            self.led = led

    def _custom(self, uc, _access, addr, size, value, _ud):
        # h0:4A6C8: after a CMD_FLUSH on audio.device < 37, AUDxPER / AUDxVOL := 1 / 0 by one long write
        self.line.append('w%x:%x' % (addr - 0xDFF000, value & ((1 << 8 * size) - 1)))

    # registers
    def r(self, reg):
        return self.uc.reg_read(reg) & 0xFFFFFFFF

    def set_d0(self, v):
        self.uc.reg_write(UC_M68K_REG_D0, v & 0xFFFFFFFF)

    def L(self, a):
        return struct.unpack('>I', self.uc.mem_read(a, 4))[0]

    def W(self, a):
        return struct.unpack('>H', self.uc.mem_read(a, 2))[0]

    def B(self, a):
        return self.uc.mem_read(a, 1)[0]

    # exec
    def nop(self):
        self.set_d0(0)

    def cause(self):
        raise SystemExit('Cause called: the API wrappers are not used by the oracle')

    def alloc_mem(self):
        size, flags = self.r(UC_M68K_REG_D0), self.r(UC_M68K_REG_D1)
        a = (self.heap + 7) & ~7
        if a + size > HEAP + HEAP_SIZE:
            self.set_d0(0)
            return
        self.heap = a + size
        self.uc.mem_write(a, bytes(size))       # fresh memory is zero (MEMF_CLEAR or not)
        self.allocs.append((a, size))
        self.set_d0(a)

    def open_device(self):
        io = self.r(UC_M68K_REG_A1)
        self.uc.mem_write(io + 0x14, struct.pack('>I', AUDIO))
        self.uc.mem_write(io + 0x18, struct.pack('>I', 0xF))
        self.uc.mem_write(io + 0x1F, b'\0')
        self.uc.mem_write(AUDIO + 0x14, struct.pack('>H', 34))
        self.set_d0(0)

    def get_msg(self):
        q = self.ports.setdefault(self.r(UC_M68K_REG_A0), [])
        self.set_d0(q.pop(0) if q else 0)

    def reply_msg(self):
        m = self.r(UC_M68K_REG_A1)
        self.ports.setdefault(self.L(m + 0xE), []).append(m)

    def copy_mem(self):
        s, d, n = self.r(UC_M68K_REG_A0), self.r(UC_M68K_REG_A1), self.r(UC_M68K_REG_D0)
        self.uc.mem_write(d, bytes(self.uc.mem_read(s, n)))

    # dos (the one file handle: SECRET.MX)
    def dos_read(self):
        buf, n = self.r(UC_M68K_REG_D2), self.r(UC_M68K_REG_D3)
        chunk = self.mx[self.fpos:self.fpos + n]
        self.uc.mem_write(buf, chunk)
        self.fpos += len(chunk)
        self.set_d0(len(chunk))

    def dos_seek(self):
        off, mode = self.r(UC_M68K_REG_D2), self.r(UC_M68K_REG_D3)
        old = self.fpos
        off = off - (1 << 32) if off & 0x80000000 else off
        self.fpos = {0: self.fpos + off, 0xFFFFFFFF: off, 1: len(self.mx) + off}.get(mode, self.fpos + off)
        self.set_d0(old)

    # audio.device
    def where(self, a):
        if a == 0:
            return '0'
        for i, (b, n) in enumerate(self.samples):
            if b <= a < b + n + 1:
                return 'i%d+%x' % (i, a - b)
        for (i, k), (b, n) in self.later.items():  # an instrument's later block (an octave lower, PoD)
            if b <= a < b + n + 1:
                return 'i%db%d+%x' % (i, k, a - b)
        return 'x%x' % a

    def begin_io(self):
        io = self.r(UC_M68K_REG_A1)
        cmd, flags, unit = self.W(io + 0x1C), self.B(io + 0x1E), self.L(io + 0x18)
        self.uc.mem_write(io + 0x1F, b'\0')
        ch = [c for c in range(4) if unit & 1 << c]
        if cmd == 3:
            # period and volume count only with ADIOF_PERVOL (0x10); otherwise they are a reused request's leftovers
            pv = '%x/%x' % (self.W(io + 0x2A), self.W(io + 0x2C)) if flags & 0x10 else '-/-'
            self.line.append('3/%x/%x/%s/%x/%s/%x' % (unit, flags, self.where(self.L(io + 0x22)), self.L(io + 0x26),
                                                      pv, self.W(io + 0x2E)))
            for c in ch:
                self.queued[c].append(io)
        elif cmd == 12:
            self.line.append('c/%x/%x/%x/%x' % (unit, flags, self.W(io + 0x2A), self.W(io + 0x2C)))
        elif cmd == 8:
            self.line.append('8/%x/%x' % (unit, flags))
            for c in ch:
                for m in self.queued[c]:
                    self.uc.mem_write(m + 0x1F, b'\xfe')       # IOERR_ABORTED
                    self.ports.setdefault(self.L(m + 0xE), []).append(m)
                self.queued[c] = []
        elif cmd == 2:
            busy = self.queued[ch[0]][0] if ch and self.queued[ch[0]] else 0
            self.uc.mem_write(io + 0x22, struct.pack('>I', busy))
            self.line.append('2/%x/%x' % (unit, flags))
        else:
            self.line.append('%x/%x/%x' % (cmd, unit, flags))

    def call(self, h0off, args=(), d=None):
        uc = self.uc
        sp = STACK_TOP
        for a in reversed(args):
            sp -= 4
            uc.mem_write(sp, struct.pack('>I', a & 0xFFFFFFFF))
        sp -= 4
        uc.mem_write(sp, struct.pack('>I', SENTINEL))
        uc.reg_write(UC_M68K_REG_A7, sp)
        uc.emu_start(base(0) + h0off, SENTINEL, count=5_000_000)
        return self.r(UC_M68K_REG_D0)

    def start_up(self):
        if self.call(INIT) != 0:
            raise SystemExit('init failed')
        self.fpos = 0
        if self.call(LOAD, (0, 0, 1)) != 1:
            raise SystemExit('SECRET.MX did not load')
        # the instruments' first sample blocks (h0:4BF2C: +4 the data, +8 / +C the two lengths), by slot $60764[i]
        self.samples = []
        self.later = {}
        for i in range(64):
            s = self.L(base(1) + SLOTS - H1 + 4 * i)
            self.samples.append((self.L(s + 4), self.L(s + 8) + self.L(s + 0xC)) if s else (0, -1))
            k = 1  # the block records' next pointers (+0): the later blocks
            while s and self.L(s) and k < 16:
                s = self.L(s)
                self.later[(i, k)] = (self.L(s + 4), self.L(s + 8) + self.L(s + 0xC))
                k += 1

    def play(self, track):
        self.line = []
        if self.call(SELECT, (track,)) != 1:
            raise SystemExit('no track %d' % track)
        if self.call(START, (0,)) != 1:
            raise SystemExit('start failed')
        return ' '.join(self.line)

    def tick(self):
        self.line = []
        self.call(TICK)
        return ' '.join(self.line)


def run(program, mx, ticks):
    res = {'block': BLOCK, 'ticks': ticks, 'tracks': {}}
    a = Amiga(program, mx)
    a.start_up()
    count = a.W(base(1) + COUNT - H1)
    for n in range(count):
        a = Amiga(program, mx)
        a.start_up()
        first = a.play(n)
        res['tracks'][str(n)] = [first] + [a.tick() for _ in range(ticks)]
    return res


def blocks(trace):
    return [hashlib.sha1('\n'.join(trace[i:i + BLOCK]).encode()).hexdigest()[:16] for i in range(0, len(trace), BLOCK)]


def coverage(program, mx, ticks):
    seen = set()
    a = Amiga(program, mx)

    def hook(_uc, addr, _size, _ud):
        seen.add(addr - base(0))
    a.uc.hook_add(UC_HOOK_CODE, hook, begin=base(0) + PLAYER[0], end=base(0) + PLAYER[1])
    a.start_up()
    count = a.W(base(1) + COUNT - H1)
    for n in range(count):
        b = Amiga(program, mx)
        b.uc.hook_add(UC_HOOK_CODE, hook, begin=base(0) + PLAYER[0], end=base(0) + PLAYER[1])
        b.start_up()
        b.play(n)
        for _ in range(ticks):
            b.tick()
    return seen


def main(argv):
    if len(argv) > 3 and argv[1] == '--coverage':
        seen = coverage(argv[2], argv[3], int(argv[4]) if len(argv) > 4 else 6000)
        print(' '.join('%x' % s for s in sorted(seen)))
        return 0
    full = '--full' in argv
    argv = [a for a in argv if a != '--full']
    if len(argv) < 4:
        print(__doc__)
        return 2
    ticks = int(argv[4]) if len(argv) > 4 else 6000
    res = run(argv[1], argv[2], ticks)
    if not full:
        res['tracks'] = {n: blocks(t) for n, t in res['tracks'].items()}
    with open(argv[3], 'w') as f:
        json.dump(res, f, indent=0, sort_keys=True)
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
