#!/usr/bin/env python3
"""The introduction GAME.OVR 0x6FB (logo, title with the lightning, credits page 0x2DA, the waits 0xD4) from the
program itself, under unicorn (por_emu.py), for GoldBox.Client's IntroProgramTests (start-menu.md §1a).

Usage: python3 -I por_intro_oracle.py GAMEDIR OUT.json.gz

A simulated clock: every GetTime (START 0x7CCF's Dos.GetTime, START 0xA3C2, trapped) moves it on by one pass of the
loops (1 / 40 ms, the engine's Intro.PassesPerMillisecond) and answers h:m:s.hundredths of the case's start time plus
the clock; Delay START 0xA69C (trapped) moves it on by its milliseconds. KeyPressed START 0xA6FD (trapped) answers 1
from the case's key time on; the flush START 0x8A94 runs as it is (it never reads). Random START 0xC140 (trapped)
answers from a generator of the case and logs n and the value. Picture load START 0x4751, draw START 0x5F91, free
START 0x6BD5 and the palette register START 0x704D are trapped and logged with the clock. The credits page draws
through the EGA model of por_textdraw_oracle.py (windows, frames' symbols GAME.OVR 0x32392 logged, strings); its
cells are logged once, at its wait. Cases: no key, keys at several times, DS:49D1 = 0 (logo only), and a start at
h:10:57 with a key at 30 s (the GetTime minute slip of 0x7CCF holds the logo until the key). Nothing from the game is stored but the credit page's cells.
"""
import gzip
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_textdraw_oracle import Oracle, PAGE0, PAGE1  # noqa: E402

INTRO = 0x6FB
PASS_MS = 1 / 40
LOAD, SHOW, FREE, PALETTE, RANDOM = 0x4751, 0x5F91, 0x6BD5, 0x704D, 0xC140
DOSGETTIME, DELAY, KEYPRESSED = 0xA3C2, 0xA69C, 0xA6FD
GETKEY = 0x89E9


class Intro(Oracle):
    def __init__(self, gamedir, rng):
        super().__init__(gamedir, rng)
        e = self.e
        e._trap(DOSGETTIME, self._clock)
        e._trap(DELAY, self._wait)
        e._trap(KEYPRESSED, self._kp)
        e._trap(RANDOM, self._random)
        e._trap(LOAD, self._load)
        e._trap(SHOW, lambda e: self._log(e, 'show', 8))
        e._trap(FREE, lambda e: self._log(e, 'free', 4))
        e._trap(PALETTE, self._palette)
        e.traps[GETKEY] = None

    def _log(self, e, what, n):
        self.log.append([what, round(self.t, 3)])
        e.pop_ret(n)

    def _load(self, e):
        block = e.arg(8) & 0xFF
        e.wb(e.arg(2) * 16 + e.arg(0), struct.pack('<HH', 0x10 * block, 0x1234))
        self.log.append(['load', round(self.t, 3), block])
        e.pop_ret(14)

    def _palette(self, e):
        self.log.append(['palette', round(self.t, 3), e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        e.pop_ret(4)

    def _random(self, e):
        n = e.arg(0)
        v = self.rng.randrange(n) if n else 0
        self.randoms.append([n, v])
        e.pop_ret(2, v)

    def _wait(self, e):
        ms = e.arg(0)
        self.log.append(['delay', round(self.t, 3), ms])
        self.t += ms
        e.pop_ret(2)

    def _kp(self, e):
        self.kp_calls += 1
        if self.key is not None and self.t >= self.key:
            if not self.key_seen:
                self.key_seen = True
                self.log.append(['key', round(self.t, 3)])
            e.pop_ret(0, 1)
        else:
            e.pop_ret(0, 0)

    def _clock(self, e):
        self.t += PASS_MS
        total = self.start + int(self.t // 10)  # hundredths since midnight
        h, rest = divmod(total, 360000)
        m, rest = divmod(rest, 6000)
        s, hs = divmod(rest, 100)
        ptrs = [(e.arg(4 * k + 2), e.arg(4 * k)) for k in range(4)]
        for (seg, off), v in zip(ptrs, (hs, s, m, h % 24)):
            e.wb(seg * 16 + off, struct.pack('<H', v))
        self.gettimes += 1
        e.pop_ret(16)

    def run_intro(self, seed, key, full, start):
        e = self.e
        self.rng = random.Random(seed)
        self.t = 0.0
        self.key = key
        self.key_seen = False
        self.start = start
        self.log, self.randoms, self.events = [], [], []
        self.kp_calls = self.gettimes = 0
        self.credits = None
        e.set_dsb(0x4A1E, 1)
        e.set_dsw(0x4A16, PAGE0)
        e.set_dsw(0x4A18, PAGE1)
        e.set_dsb(0x4A1A, 1)
        e.set_dsb(0x49D1, 1 if full else 0)
        self.seq = {2: 0xF}
        self.gc = {5: 0, 8: 0xFF}
        self.fill(seed & 15)
        # The credits page is the only drawing: log its cells when its wait (the last 0xD4) starts, i.e. at the end.
        e.call(INTRO, (), limit=2_000_000_000)
        cells, same, beyond = self.written()
        return {'seed': seed & 15, 'key': key, 'full': full, 'start': start, 'end': round(self.t, 3),
                'log': self.log, 'randoms': self.randoms, 'cells': cells, 'pages': same, 'events': self.events,
                'gettimes': self.gettimes}


def main(argv):
    if len(argv) != 3:
        print(__doc__, file=sys.stderr)
        return 2
    o = Intro(argv[1], random.Random(6402))
    out = {'font': o.font.hex(), 'pass_ms': PASS_MS, 'cases': []}
    base = 10 * 360000  # 10:00:00.00
    plans = [(None, True, base), (None, True, base + 3 * 6000), (None, False, base), (1200.0, False, base),
             (1000.0, True, base), (4999.0, True, base), (6500.0, True, base), (9800.0, True, base),
             (12000.0, True, base), (15500.0, True, base), (30000.0, True, base + 10 * 6000 + 57 * 100)]
    for k, (key, full, start) in enumerate(plans):
        r = o.run_intro(1000 + k, key, full, start)
        out['cases'].append(r)
        print(k, key, full, 'end %.1f ms' % r['end'], 'flashes', sum(1 for x in r['log'] if x[0] == 'palette' and x[3] == 15),
              'gettimes', r['gettimes'], 'cells', len(r['cells']), file=sys.stderr)
    data = gzip.compress(json.dumps(out, separators=(',', ':')).encode(), 9, mtime=0)
    with open(argv[2], 'wb') as f:
        f.write(data)
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
