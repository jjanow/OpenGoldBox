#!/usr/bin/env python3
"""Music fixtures from Champions of Krynn v1.2's own five music drivers (MIDI.DAX blocks 1..5; docs/re/sound.md section
13.3): each driver block runs under unicorn as the program runs it (loaded at its own paragraph, called far at offset 0
with AH = 1 and CX = the song's paragraph, then AH = 0 once per timer interrupt, AH = 2 to stop) and every OUT is kept.

Usage: python3 -P -E cok_music_oracle.py COKDIR OUT.json [--full]

Songs: SOUND.DAX block 1 whole (until the driver's playing flag clears, plus 5 ticks), and random songs made here (fixed
seed, nothing of the game's: header channel maps with the rhythm channel, chords past the voices, pitch bends, skipped
events, running status, a loop) which reach the code CoK's one song never does. Port 61h reads back what was written;
the MPU-401 (331h / 330h) is always ready and acknowledges.

Per call the writes are "port:value" (hex) joined by spaces; per run of BLOCK (25) ticks the JSON holds the first 16 hex
digits of the SHA-1 of those lines joined by newlines, or the lines with --full. Each run also holds the start's writes
and the stop's after 60 ticks in the same form. The random songs are in the JSON as hex.
"""
import hashlib
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dax  # noqa: E402
from unicorn import Uc, UC_ARCH_X86, UC_MODE_16, UC_HOOK_INSN, UC_HOOK_INTR  # noqa: E402
from unicorn.x86_const import (UC_X86_INS_IN, UC_X86_INS_OUT, UC_X86_REG_AX, UC_X86_REG_CS, UC_X86_REG_CX,  # noqa: E402
                               UC_X86_REG_DS, UC_X86_REG_IP, UC_X86_REG_SP, UC_X86_REG_SS)

BLOCK = 25
DRV, SONG, STACK, RET = 0x1000, 0x2000, 0x3000, 0x4000
DEVICES = ('cms', 'roland', 'adlib', 'tandy', 'speaker')      # MIDI.DAX block - 1 = DS:577A
FLAG = {'cms': 0x2C0, 'roland': 0x87, 'adlib': 0x349, 'tandy': 0x1F7, 'speaker': 0xE9}


class Driver:
    def __init__(self, code, song):
        self.uc = uc = Uc(UC_ARCH_X86, UC_MODE_16)
        uc.mem_map(0, 0x100000)
        uc.mem_write(DRV * 16, code)
        uc.mem_write(SONG * 16, song)
        self.writes, self.p61, self.fault = [], 0, None
        uc.hook_add(UC_HOOK_INSN, self._out, None, 1, 0, UC_X86_INS_OUT)
        uc.hook_add(UC_HOOK_INSN, self._in, None, 1, 0, UC_X86_INS_IN)
        uc.hook_add(UC_HOOK_INTR, self._intr)

    def _out(self, _uc, port, _size, value, _ud):
        if port == 0x61:
            self.p61 = value & 0xFF
        self.writes.append('%x:%x' % (port, value & 0xFF))

    def _in(self, _uc, port, _size, _ud):
        return {0x61: self.p61, 0x331: 0, 0x330: 0xFE}.get(port, 0xFF)

    def _intr(self, uc, n, _ud):
        self.fault = n
        uc.emu_stop()

    def call(self, ah):
        uc = self.uc
        self.writes = []
        uc.mem_write(STACK * 16 + 0xFF0, RET.to_bytes(2, 'little').join([b'\0\0', b'']))
        for r, v in ((UC_X86_REG_SS, STACK), (UC_X86_REG_SP, 0xFF0), (UC_X86_REG_DS, 0), (UC_X86_REG_AX, ah << 8),
                     (UC_X86_REG_CX, SONG), (UC_X86_REG_CS, DRV)):
            uc.reg_write(r, v)
        uc.emu_start(DRV * 16, RET * 16, count=3000000)
        if self.fault is not None or uc.reg_read(UC_X86_REG_CS) != RET or uc.reg_read(UC_X86_REG_IP) != 0:
            raise RuntimeError('driver call %d ended at %x:%x, interrupt %s' % (
                ah, uc.reg_read(UC_X86_REG_CS), uc.reg_read(UC_X86_REG_IP), self.fault))
        return ' '.join(self.writes)

    def flag(self, name):
        return self.uc.mem_read(DRV * 16 + FLAG[name], 1)[0]


def digest(lines):
    return hashlib.sha1('\n'.join(lines).encode()).hexdigest()[:16]


def random_song(rnd, loop):
    """A header (channels 1..4 and 9) and 700 events."""
    h = bytearray(0x7D)
    h[0] = 0x7D
    ch = [1, 2, 3, 4, 9]
    for i in range(16):
        h[0x02 + i] = 1 if rnd.random() < 0.6 else 0
        h[0x12 + i] = rnd.randrange(128)
    for i in range(9):
        h[0x22 + i] = 9 if i >= 5 and rnd.random() < 0.8 else rnd.choice(ch[:4])
    for i in range(12):
        h[0x2B + i] = 9 if i in (2, 5, 8) and rnd.random() < 0.8 else rnd.choice(ch[:4] + [0xFF])
        h[0x37 + i] = rnd.choice([0xFF, 0, 0, 1])
    for i in range(3):
        h[0x43 + i] = rnd.choice(ch[:4])
        h[0x47 + i] = rnd.choice([0xD0, 0xC4, 0xDC])
    h[0x46] = 9
    h[0x4B] = rnd.choice(ch[:4])
    h[0x4C] = rnd.choice([0xE8, 0xF4])
    out, on, last = bytearray(), [], None
    for c in ch[:4]:
        out += bytes([0xC0 | c, rnd.randrange(10), 0])
    for _ in range(700):
        r = rnd.random()
        if r < 0.40:
            c = rnd.choice(ch)
            n = rnd.choice([0x24, 0x26, 0x2A, 0x36]) if c == 9 else rnd.randrange(36, 84)
            ev = [0x90 | c, n, rnd.randrange(1, 128)]
            on.append((c, n))
        elif r < 0.78 and on:
            c, n = on.pop(rnd.randrange(len(on)))
            ev = [0x90 | c, n, 0] if rnd.random() < 0.3 else [0x80 | c, n, 64]
        elif r < 0.84:
            ev = [0xC0 | rnd.choice(ch), rnd.randrange(10)]
        elif r < 0.92:
            ev = [0xE0 | rnd.choice(ch), rnd.randrange(128), rnd.randrange(0x30, 0x60)]
        elif r < 0.94:
            ev = [0x9F, rnd.randrange(3), 100]                   # the speaker driver's own effects
        else:
            ev = [rnd.choice([0xA0, 0xB0]) | rnd.choice(ch), rnd.randrange(128), rnd.randrange(128)]
        if ev[0] == last and rnd.random() < 0.7:
            out += bytes(ev[1:])
        else:
            out += bytes(ev)
        last = ev[0]
        out.append(rnd.choice([0, 0, 0, 1, 1, 2, 3, 5, 9]))
    out += bytes([0xFC, 0x80 if loop else 0x81])
    if loop:
        out[-3] = 4
    return bytes(h) + bytes(out)


def run(code, song, name, limit, full):
    d = Driver(code, song)
    start, ticks, after = d.call(1), [], 5
    while len(ticks) < limit and after:
        ticks.append(d.call(0))
        after -= d.flag(name) == 0
    s = Driver(code, song)
    s.call(1)
    for _ in range(60):
        s.call(0)
    return {'device': name, 'count': len(ticks), 'start': start if full else digest([start]), 'writes': sum(len(t.split()) for t in ticks),
            'ticks': ticks if full else [digest(ticks[i:i + BLOCK]) for i in range(0, len(ticks), BLOCK)],
            'stop60': s.call(2) if full else digest([s.call(2)])}


def main(argv):
    full = '--full' in argv
    game, out = [a for a in argv if not a.startswith('--')]
    files = {f.upper(): os.path.join(game, f) for f in os.listdir(game)}
    midi = dict(dax.DaxFile(files['MIDI.DAX']).blocks())
    songs = [('title', bytes(dict(dax.DaxFile(files['SOUND.DAX']).blocks())[1]), 20000)]
    rnd = random.Random(1328)
    for k in range(6):
        songs.append(('random%d' % k, random_song(rnd, k == 5), 1500))
    res = {'block': BLOCK, 'songs': {}, 'runs': []}
    for name, song, limit in songs:
        if name != 'title':
            res['songs'][name] = song.hex()
        for i, dev in enumerate(DEVICES):
            r = run(bytes(midi[i + 1]), song, dev, limit, full)
            r['song'] = name
            res['runs'].append(r)
            print(name, dev, r['count'], 'ticks', r['writes'], 'writes', file=sys.stderr)
    with open(out, 'w') as f:
        json.dump(res, f, indent=0, sort_keys=True)


if __name__ == '__main__':
    main(sys.argv[1:])
