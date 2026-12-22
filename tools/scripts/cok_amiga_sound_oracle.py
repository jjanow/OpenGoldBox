#!/usr/bin/env python3
"""Champions of Krynn Amiga v1.0 sound fixtures from the program itself (docs/re/sound.md section 14): runs `game`'s
"SoundX" unit (hunk 43, the loader and the sound words) and its interrupt player (hunk 94) under unicorn (m68k) on disk
one's own Sound files, and records what they ask of audio.device on every vertical blank.

Usage: python3 -P cok_amiga_sound_oracle.py DISK_ONE OUT.json [--full]

All hunks are loaded at 0x100000 + their running offset with the RELOC32 entries applied. A run is what the program does:
the unit's data init (h43:1bc), the opening (h43:584), then sound words (h43:190e, one word argument) before given ticks;
a tick is the soft interrupt h94:16 with A1 = the player's block (the VERTB server h94:6 only calls Cause on it).
Exec, dos and audio.device are stubs at their library vectors; h28:5fa (open a file, asking for its disk) opens the file.
audio.device's BeginIO is recorded and the request replied at once: the player never looks at a request's end, it only
takes a free request from the reply port (16 of them; the stub fails if the port runs dry).

Per tick the lines hold the requests in order as CMD/UNITMASK/FLAGS (ADCMD_FINISH, 11), .../PERIOD/VOLUME
(ADCMD_PERVOL, 12) or .../DATA/LENGTH/PERIOD/VOLUME/CYCLES (CMD_WRITE, 3), numbers in hex, DATA as "<sample>+<offset>",
joined by spaces. The file keeps, per run of BLOCK (25) ticks, the first 16 hex digits of the SHA-1 of those ticks' lines
joined by newlines (CokAmigaSoundTests computes the same), or the lines with --full. No samples are in the output.
"""
import hashlib
import json
import os
import struct
import sys

from unicorn import Uc, UC_ARCH_M68K, UC_MODE_BIG_ENDIAN, UC_HOOK_CODE
from unicorn.m68k_const import (UC_CPU_M68K_M68000, UC_M68K_REG_A0, UC_M68K_REG_A1, UC_M68K_REG_A7, UC_M68K_REG_D0,
                                UC_M68K_REG_D1, UC_M68K_REG_D2, UC_M68K_REG_D3, UC_M68K_REG_PC)

BLOCK = 25
SENTINEL, STACK_TOP = 0x8000, 0x7F000
EXEC, DOS, AUDIO = 0x90000, 0xA0000, 0xB0000
CODE, HEAP, HEAP_SIZE = 0x100000, 0x400000, 0x200000
INIT, OPEN, WORD, TICK = (43, 0x1BC), (43, 0x584), (43, 0x190E), (94, 0x16)
CHECKS = [(INIT, '2f0c287afff8'), (OPEN, '2f0c287afc30'), (WORD, '2f0c287ae8a6'), (TICK, '48e700042a49')]
BLOCKPTR = (43, 0x92 - 0x8A)      # the player's block (0x6B0 bytes)
DOSLIB, OPENFILE = 2, (28, 0x5FA) # the hunk whose first long is DOSBase; the open that asks for its disk
PROGRAM = None                    # the program's file when it is not the disk's own `game`

# (name, sound words {tick: [words]}, ticks). "song" is the title's; the others start as the program does after the
# title (254, 253) unless they begin with "cold" (no song played: the clock runs at 1 a tick).
RUNS = [('song', {0: [23]}, None)]
RUNS += [(f'word{w}', {0: [254, 253, w]}, 400) for w in range(2, 23)]
RUNS += [(f'cold{w}', {0: [253, w]}, 400) for w in (2, 3, 10, 14, 20, 22)]
RUNS += [
    ('afterSong', {0: [23], 40: [254, 253], 41: [10], 60: [14], 61: [16], 62: [17], 63: [18], 64: [19]}, 500),
    ('steal', {0: [253, 7], 3: [4], 5: [5], 7: [13], 9: [21], 11: [2], 13: [17], 14: [14], 15: [22], 16: [8]}, 700),
    ('sameTick', {0: [253, 14, 14], 10: [14], 12: [14, 17], 13: [14], 40: [3, 7, 14, 17, 20], 90: [2, 2], 91: [2]}, 500),
    ('offOn', {0: [253, 7], 20: [0], 30: [7], 40: [1], 50: [7], 60: [255], 70: [7, 255], 80: [3, 255, 14]}, 400),
    ('songStop', {0: [23], 100: [255], 150: [23], 200: [3], 230: [23], 330: [0]}, 500),
]


def load(path):
    d = open(path, 'rb').read()
    p = 4
    out = []

    def u():
        nonlocal p
        v = struct.unpack_from('>I', d, p)[0]
        p += 4
        return v
    if d[:4] != b'\0\0\3\xf3':
        raise SystemExit('not an AmigaDOS hunk executable')
    u()
    n = u()
    p += 8 + 4 * n
    while p < len(d):
        t = u() & 0x3FFFFFFF
        if t in (0x3E9, 0x3EA):
            k = (u() & 0x3FFFFFFF) * 4
            out.append((bytearray(d[p:p + k]), []))
            p += k
        elif t == 0x3EB:
            out.append((bytearray(4 * u()), []))
        elif t == 0x3EC:
            while c := u():
                h = u()
                for _ in range(c):
                    out[-1][1].append((u(), h))
        elif t == 0x3F0:
            while c := u():
                p += 4 * (c & 0xFFFFFF) + 4
        elif t != 0x3F2:
            raise SystemExit(f'hunk type {t:x}')
    return out


class Machine:
    def __init__(self, disk):
        drawer = next(os.path.join(disk, d) for d in os.listdir(disk) if d.upper() == 'SOUND')
        self.files = {f.upper(): os.path.join(drawer, f) for f in os.listdir(drawer)}
        hunks = load(PROGRAM or os.path.join(disk, 'game'))
        self.base, at = [], CODE
        for b, _ in hunks:
            self.base.append(at)
            at += (len(b) + 15) & ~15
        mu = self.mu = Uc(UC_ARCH_M68K, UC_MODE_BIG_ENDIAN)
        mu.ctl_set_cpu_model(UC_CPU_M68K_M68000)
        mu.mem_map(0, 0xC0000)
        mu.mem_map(CODE, 0x100000)
        mu.mem_map(HEAP, HEAP_SIZE)
        for i, (b, rel) in enumerate(hunks):
            for o, h in rel:
                struct.pack_into('>I', b, o, (struct.unpack_from('>I', b, o)[0] + self.base[h]) & 0xFFFFFFFF)
            mu.mem_write(self.base[i], bytes(b))
        for a, code in CHECKS:
            if self.read(self.at(a), len(code) // 2).hex() != code:
                raise SystemExit(f'h{a[0]}:{a[1]:x} is not the program read: {self.read(self.at(a), 6).hex()}')
        self.w32(4, EXEC)
        self.w32(self.base[DOSLIB], DOS)
        self.stubs = {EXEC - 0xC6: self.alloc, EXEC - 0xD2: self.nop, EXEC - 0xA8: self.nop, EXEC - 0xAE: self.nop,
                      EXEC - 0x78: self.nop, EXEC - 0x7E: self.nop, EXEC - 0x174: self.getmsg, EXEC - 0x17A: self.reply,
                      EXEC - 0x1BC: self.opendevice, DOS - 0x1E: self.dosopen, DOS - 0x24: self.nop,
                      DOS - 0x2A: self.dosread, DOS - 0x42: self.dosseek, AUDIO - 0x1E: self.beginio}
        for a in self.stubs:
            mu.mem_write(a, b'\x4e\x75')
        self.openfile = self.at(OPENFILE)
        mu.mem_write(self.openfile, b'\x20\x5f\x4f\xef\x00\x12\x4e\xd0')  # movea.l (a7)+,a0; lea $12(a7),a7; jmp (a0)
        self.heap, self.handles, self.ports, self.log = HEAP, {}, {}, []
        self.samples = {}
        mu.hook_add(UC_HOOK_CODE, self.hook)

    def at(self, a):
        return self.base[a[0]] + a[1]

    def read(self, a, n):
        return bytes(self.mu.mem_read(a, n))

    def u32(self, a):
        return struct.unpack('>I', self.read(a, 4))[0]

    def u16(self, a):
        return struct.unpack('>H', self.read(a, 2))[0]

    def w32(self, a, v):
        self.mu.mem_write(a, struct.pack('>I', v & 0xFFFFFFFF))

    def hook(self, mu, pc, size, _):
        if pc < CODE and pc in self.stubs:
            r = self.stubs[pc](*(mu.reg_read(x) for x in (UC_M68K_REG_D0, UC_M68K_REG_D1, UC_M68K_REG_D2, UC_M68K_REG_D3,
                                                         UC_M68K_REG_A0, UC_M68K_REG_A1)))
            if r is not None:
                mu.reg_write(UC_M68K_REG_D0, r & 0xFFFFFFFF)
        elif pc == self.openfile:
            sp = mu.reg_read(UC_M68K_REG_A7)
            self.w32(self.u32(sp + 4), self.open(self.u32(sp + 0x10)))
            mu.reg_write(UC_M68K_REG_D0, 1)
        elif pc < CODE and pc != SENTINEL:
            raise SystemExit(f'call to an unknown vector {pc:x}')

    # Exec and dos
    def nop(self, *_):
        return None

    def alloc(self, d0, *_):
        a = self.heap
        self.heap += (d0 + 7) & ~7
        if self.heap > HEAP + HEAP_SIZE:
            raise SystemExit('heap full')
        self.mu.mem_write(a, bytes((d0 + 7) & ~7))
        return a

    def getmsg(self, d0, d1, d2, d3, a0, a1):
        q = self.ports.get(a0, [])
        if not q:
            raise SystemExit('the reply port ran dry')
        return q.pop(0)

    def reply(self, d0, d1, d2, d3, a0, a1):
        self.ports.setdefault(self.u32(a1 + 0xE), []).append(a1)

    def opendevice(self, d0, d1, d2, d3, a0, a1):
        self.w32(a1 + 0x14, AUDIO)
        return 0

    def name(self, a):
        s = b''
        while (c := self.read(a, 1)) != b'\0':
            s += c
            a += 1
        return s.decode('latin1')

    def open(self, a):
        n = self.name(a).upper()
        f = self.files.get(n[6:]) if n.startswith('SOUND/') else None
        if f is None:
            return 0
        h = 0x1000 + 4 * len(self.handles)
        self.handles[h] = [open(f, 'rb').read(), 0]
        return h

    def dosopen(self, d0, d1, *_):
        return self.open(d1)

    def dosread(self, d0, d1, d2, d3, *_):
        f = self.handles[d1]
        b = f[0][f[1]:f[1] + d3]
        self.mu.mem_write(d2, b)
        f[1] += len(b)
        return len(b)

    def dosseek(self, d0, d1, d2, d3, *_):
        f = self.handles[d1]
        old = f[1]
        d2 -= (d2 & 0x80000000) << 1
        new = {0xFFFFFFFF: 0, 0: old, 1: len(f[0])}[d3] + d2
        if not 0 <= new <= len(f[0]):
            return -1
        f[1] = new
        return old

    # audio.device
    def beginio(self, d0, d1, d2, d3, a0, a1):
        cmd, flags = self.u16(a1 + 0x1C), self.read(a1 + 0x1E, 1)[0]
        s = f'{cmd:x}/{self.u32(a1 + 0x18):x}/{flags:x}'
        if cmd == 3:
            s += f'/{self.sample(self.u32(a1 + 0x22))}/{self.u32(a1 + 0x26):x}'
        if cmd in (3, 12):
            s += f'/{self.u16(a1 + 0x2A):x}/{self.u16(a1 + 0x2C):x}'
        if cmd == 3:
            s += f'/{self.u16(a1 + 0x2E):x}'
        self.log.append(s)
        self.reply(d0, d1, d2, d3, a0, a1)

    def sample(self, a):
        b = self.u32(self.at(BLOCKPTR))
        for head in (b + 0x6A0, b + 0x6A4):
            n = self.u32(head)
            while n:
                if self.read(n + 0xE, 1)[0] & 4:
                    x = self.u32(n + 6)
                    start, size = self.u32(x + 0x18), self.u32(x + 0x14)
                    if start <= a < start + size:
                        return f'{self.name(self.u32(n + 0xA)).upper()}+{a - start:x}'
                n = self.u32(n)
        raise SystemExit(f'{a:x} is in no sample')

    def call(self, a, words=(), a1=0):
        sp = STACK_TOP
        for w in words:
            sp -= 2
            self.mu.mem_write(sp, struct.pack('>H', w))
        sp -= 4
        self.w32(sp, SENTINEL)
        self.mu.reg_write(UC_M68K_REG_A7, sp)
        self.mu.reg_write(UC_M68K_REG_A1, a1)
        self.mu.emu_start(self.at(a), SENTINEL, timeout=20_000_000)
        if self.mu.reg_read(UC_M68K_REG_PC) != SENTINEL:
            raise SystemExit(f'h{a[0]}:{a[1]:x} did not return')

    def tick(self):
        self.log = []
        self.call(TICK, a1=self.u32(self.at(BLOCKPTR)))
        return ' '.join(self.log)

    def busy(self):
        b = self.u32(self.at(BLOCKPTR))
        return self.u32(b + 0x6A0) or any(self.u32(b + 0x94 + 4 * c) for c in range(4))


def main():
    full = '--full' in sys.argv
    disk, out = [a for a in sys.argv[1:] if a != '--full']
    res = []
    for name, words, ticks in RUNS:
        m = Machine(disk)
        m.call(INIT)
        m.call(OPEN)
        lines = []
        for t in range(ticks or 20000):
            for w in words.get(t, []):
                m.call(WORD, [w])
            lines.append(m.tick())
            if ticks is None and not m.busy():
                break
        b = [hashlib.sha1('\n'.join(lines[i:i + BLOCK]).encode()).hexdigest()[:16] for i in range(0, len(lines), BLOCK)]
        res.append({'name': name, 'words': {str(t): w for t, w in words.items()}, 'ticks': len(lines),
                    'requests': sum(len(x.split()) for x in lines), 'lines' if full else 'blocks': lines if full else b})
        print(f'{name}: {len(lines)} ticks, {res[-1]["requests"]} requests, last at '
              f'{max((i for i, x in enumerate(lines) if x), default=-1)}')
    json.dump({'block': BLOCK, 'runs': res}, open(out, 'w'), indent=None if full else 1)


if __name__ == '__main__':
    main()
