#!/usr/bin/env python3
"""CoK v1.2: the camp's Alter entries run whole by the program (cok_oracle.py, unicorn) on random parties and key
scripts, for CokCampAlterProgramTests (lane s227 K).

    python3 -P -E cok_campalter_oracle.py [GAMEDIR] OUT.json [N]

Routines, all real: Order tpov_009a:1fc1 with its moves :1cea / :1e42 and the member pick tpov_00a8:3334, Drop :2126 with
the removal tpov_00a4:3b0a, the level menu :2272 (the word at [DS:4B28] + 1000 = VM $4CF4), Speed :2384 (DS:4B38). Also
the moves alone. Trapped: the menu tpov_00fd:03e2 (scripted keys: each is logged with its extended flag; letters not on
the line the routine built are skipped, as the menu routine waits on), the yes/no tpov_00fd:177f (scripted), the member
message tpov_00e6:1883 (logged by which of the unit's texts it shows and its pause flag), halt 0:6140 (the quit), and
the drawing tpov_00e6:07ba / :196a, 0:5563, 0:1a66, FreeMem 0:a6b4 (silent). Nothing from the game is stored: records
are random bytes, the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu, NEXT, HEAD, CUR  # noqa: E402
from cok_temple_oracle import U00A8, U00E6, U00FD  # noqa: E402
from por_emu import Emu  # noqa: E402

U009A = 0x1A66E
UP, DOWN, ORDER, DROP, LEVEL, SPEED = 0x1CEA, 0x1E42, 0x1FC1, 0x2126, 0x2272, 0x2384
AREA_PTR, VIEW_PTR, SPEED_DS, COUNT = 0x4B28, 0x4B2C, 0x4B38, 0x67C
TEXTS = {0x20C6: 'gone', 0x20E5: 'farewell', 0x20F7: 'other', 0x210C: 'relief', 0x1FAF: 'selected'}
POINTERS = [(0xE3, 4), (0x143, 4), (0x147, 0x34), (0x17F, 4), (0x183, 4)]


class Oracle:
    def __init__(self, game):
        self.e = e = CokEmu(game)
        raw = open(os.path.join(game or os.environ['GOLDBOX_COK_DIR'], 'GAME.OVR'), 'rb').read()
        self.texts = {raw[U009A + o + 1:U009A + o + 1 + raw[U009A + o]]: n for o, n in TEXTS.items()}
        e.trap_ovr(U00FD + 0x03E2, self._menu)
        e.trap_ovr(U00FD + 0x177F, self._yesno)
        e.trap_ovr(U00E6 + 0x1883, self._member)
        e.trap_ovr(U00E6 + 0x07BA, Emu.ret(4))
        e.trap_ovr(U00E6 + 0x196A, Emu.ret(0))
        e.trap_start(0, 0x5563, Emu.ret(12))
        e.trap_start(0, 0x1A66, Emu.ret(8))
        e.trap_start(0, 0xA6B4, Emu.ret(6))
        e.trap_start(0, 0x6140, self._quit)

    def _far(self, k):
        return self.e.arg(k + 2) * 16 + self.e.arg(k)      # k: bytes above the return address

    def _pstr(self, lin):
        n = self.e.rb(lin)[0]
        return self.e.rb(lin + 1, n)

    def _menu(self, e):
        # (ext far, 1, 1, 15, 10, 13, line far, prompt far): pushed from the prompt down: the line at byte 14, the extended flag at 0
        line = self._pstr(self._far(14))
        hot = {c for c in line if 0x41 <= c <= 0x5A}
        while self.keys:
            key, ext = self.keys.pop(0)
            if ext or key == 0 or key in hot:
                break
        else:
            self.starved = True
            key, ext = 0, 0      # Escape: the routine's 0
        self.log.append(['key', key, ext])
        e.wb(self._far(0), [ext])
        e.pop_ret(22, key)

    def _yesno(self, e):
        a = self.answers.pop(0) if self.answers else 'N'
        self.log.append(['yesno', a])
        e.pop_ret(10, ord(a))

    def _member(self, e):
        # (record far, text far, colour, pause)
        self.log.append(['say', self.texts.get(self._pstr(self._far(4)), '?'), e.arg(0) & 0xFF])
        e.pop_ret(12)

    def _quit(self, e):
        self.log.append(['quit'])
        e.uc.emu_stop()

    def state(self):
        e, out = self.e, []
        p = e.dsptr(HEAD)
        while p != (0, 0) and len(out) < 9:
            out.append(e.ptrs.index(p))
            off, seg = struct.unpack('<HH', e.rb(p[0] * 16 + p[1] + NEXT, 4))
            p = (seg, off)
        cur = e.dsptr(CUR)
        return dict(order=out, current=e.ptrs.index(cur) if cur in e.ptrs else -1, speed=e.dsb(SPEED_DS),
                    level=struct.unpack('<H', e.rb(self.area + 1000, 2))[0], count=e.rb(self.view + COUNT)[0])

    def run(self, kind, rng):
        e = self.e
        n = rng.choice([1, 2, 3, 4, 5, 6, 7, 8])
        if kind == 'drop' and rng.random() < 0.15:
            n = 1
        recs = []
        for _ in range(n):
            r = bytearray(rng.randrange(256) for _ in range(0x199))
            for off, m in POINTERS:
                r[off:off + m] = bytes(m)
            r[0x189] = rng.choice([0, 1, 1, 0x80])
            recs.append(bytes(r))
        e.place(recs, current=rng.randrange(n))
        area, view = e.alloc(0x800), e.alloc(0x800)
        self.area, self.view = area[0] * 16, view[0] * 16
        e.set_dsptr(AREA_PTR, area)
        e.set_dsptr(VIEW_PTR, view)
        e.wb(self.area + 1000, struct.pack('<H', rng.randrange(1, 6)))
        e.wb(self.view + COUNT, [n])
        e.set_dsb(SPEED_DS, rng.randrange(10))
        letters = dict(order='SSPPPE', speed='FFSSE', level='NSVAC').get(kind, '')
        keys = []
        for _ in range(rng.randrange(1, 14)):
            keys.append([rng.choice([0x48, 0x50, 0x48, 0x50, 0x47, 0x4F, 0x3B]), 1] if letters and rng.random() < 0.55
                        else [ord(rng.choice(letters)) if letters else 0, 0])
        self.keys, self.log, self.starved = [list(k) for k in keys], [], False
        self.answers = [rng.choice('YYN')]
        t = dict(kind=kind, play=[r[0x189] for r in recs], start=self.state())
        entry = dict(up=UP, down=DOWN, order=ORDER, drop=DROP, level=LEVEL, speed=SPEED)[kind]
        try:
            e.call(U009A + entry)
        except RuntimeError:
            if ['quit'] not in self.log:
                raise
        t.update(end=self.state(), log=self.log)
        return t


def main():
    a = sys.argv[1:]
    n = int(a.pop()) if a and a[-1].isdigit() else 900
    out = a.pop()
    rng = random.Random(0x1FC1)
    o = Oracle(a[0] if a else None)
    trials = [o.run(('up', 'down', 'order', 'drop', 'level', 'speed')[k % 6], rng) for k in range(n)]
    with open(out, 'w') as f:
        json.dump(dict(source='cok_campalter_oracle.py', trials=trials), f, separators=(',', ':'))
    print(len(trials), 'trials')


if __name__ == '__main__':
    main()
