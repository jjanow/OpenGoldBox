#!/usr/bin/env python3
"""The Dark Queen of Krynn v1.1: the three effect handlers outside her handler unit, run by the program itself (unicorn) on made-up
fights, for GoldBox.Core's DqkFightProgramTests (docs/re/dqk-effects.md).

Usage: python3 -P -E dqk_rays_oracle.py FLAT.EXE GAMEDIR OUT.json.gz [COUNT] [--jobs N]

Kinds, by file offset of DQK.EXE: thrown 0x5485B (effect 91), gaze 0x54986 (effect 124), rays 0x29D31 (effect 117). The scene is
dqk_turn_oracle.py's, with the others moved close. All the rest runs: the computer's pick 0x26CD8 (DS:C6ED), the search and the sight line,
saves, damage, statuses, the bolt and the casts. Trapped: what the two scripts below trap (texts, pictures, waits, the triggers 0x07202),
the effect handlers 0x53775 and the recalculation 0x08AEC; the lines, flights, handlers and recalculations are logged. The output holds
made-up creatures and the program's answers, texts by their offset only.
"""
import gzip
import json
import multiprocessing
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dqk_fight_oracle as F  # noqa: E402
import dqk_turn_oracle as T  # noqa: E402
from unicorn import UC_HOOK_CODE  # noqa: E402
from unicorn.x86_const import UC_X86_REG_CS, UC_X86_REG_IP  # noqa: E402

KINDS = ['thrown', 'gaze', 'rays']
HANDLER = {'thrown': 0x5485B, 'gaze': 0x54986, 'rays': 0x29D31}
QUIET = [0x23C23, 0x24B98, 0x249BF, 0x30F35, 0x3110B]


class Rays(T.Turns):
    def __init__(self, path, folder):
        super().__init__(path, folder)
        for at in QUIET + [0x53775, 0x08AEC]:
            self.uc.hook_add(UC_HOOK_CODE, self.hook, lambda *_: 0, F.linear(at), F.linear(at))
        self.call(0x59F52)                               # the spells' routines and the handlers put in their tables
        self.data = self.r(F.DS * 16, len(self.data))

    def near(self, c, rng):
        """Most of the others within a few squares, on open ground."""
        x, y = c['places'][0]
        for i, p in enumerate(self.recs):
            if i and rng.random() < 0.8:
                r = rng.choice([1, 2, 2, 3, 4, 5])
                for _ in range(20):
                    q = [x + rng.randint(-r, r), y + rng.randint(-r, r)]
                    if q not in [list(v) for v in c['places']]:
                        c['places'][i] = q
                        break
                self.wb(0xC3F1 + 6 * (i + 1), c['places'][i][0], 0, c['places'][i][1], 0)
        clear = {(b + dy) * 50 + a + dx for a, b in c['places'] for dx in (0, 1) for dy in (0, 1)}
        for k in clear:
            self.uc.mem_write(self.arena + 9 + k, b'\x17')
        c['cells'] = [v for v in c['cells'] if v[0] not in clear]
        self.call(0x2A650)

    def text(self, off, seg):
        return off if seg == F.DS else -1

    def run(self, rng, kind):
        c = self.scene(rng, kind)
        me, log = self.recs[0], []
        self.near(c, rng)
        self.wfar(0xC57C, self.take(0xAB2))
        at = F.linear(0x26CD8)
        seg = self.segment(at)
        self.uc.mem_write(F.DS * 16 + 0xC6ED, struct.pack('<2H', at - seg * 16, seg))
        c['round'], c['param'] = rng.choice([0, 1, 1, 1]), rng.choice([0, 1, 2, 3, 4, 200])
        self.wb(0xAE4C, c['round'])
        node = self.take(16)
        self.uc.mem_write(node, bytes([{'thrown': 91, 'gaze': 124, 'rays': 117}[kind], 0, 0, c['param'], 0]))
        self.spy = {
            F.linear(0x0B14E): lambda *a: log.append(['say', self.who(a[0], a[1]), self.text(a[2], a[3])]),
            F.linear(0x24301): lambda *a: log.append(['say', self.who(a[0], a[1]), self.text(a[3], a[4])]) if a[2] & 255 else None,
            F.linear(0x23CAF): lambda *a: log.append(['shot', *(v & 255 for v in a[:4])]),
            F.linear(0x53775): lambda *a: log.append(['handler', a[0] & 255, self.who(a[1], a[2]), a[5] & 255]),
            F.linear(0x08AEC): lambda *a: log.append(['recalc', a[2] & 255, self.who(a[0], a[1])])}
        before = [self.r(p, F.REC) for p in self.recs]
        self.call(HANDLER[kind], me, node)
        c['log'], c['state'] = log, self.state()
        c['node'] = self.r(node + 3)[0]
        c['cellsAfter'] = [self.w(0xBEBD), self.b(0xB2EA), self.b(0xC280)]
        c['changed'], c['effectsAfter'] = [], []
        for p, was in zip(self.recs, before):
            now = self.r(p, F.REC)
            c['changed'].append([[j, now[j]] for j in range(0x44, F.REC) if now[j] != was[j]])
            fx, q = [], self.lfar(p + F.EFFECTS)
            while q:
                fx.append(self.r(q, 5).hex())
                q = self.lfar(q + 5)
            c['effectsAfter'].append(fx)
        c['end'] = self.seed
        return c


def shard(job):
    path, folder, todo = job
    p, out = Rays(path, folder), []
    for kind, i in todo:
        try:
            out.append((kind, i, p.run(random.Random('rays %s %d' % (kind, i)), kind)))
        except Exception as e:  # noqa: BLE001
            out.append((kind, i, {'kind': kind, 'error': '%r at %X' % (e, 16 * p.uc.reg_read(UC_X86_REG_CS) + p.uc.reg_read(UC_X86_REG_IP))}))
    return out


def main(argv):
    n = 3
    if '--jobs' in argv:
        k = argv.index('--jobs')
        n = int(argv[k + 1])
        argv = argv[:k] + argv[k + 2:]
    count = int(argv[3]) if len(argv) > 3 else 200
    todo = [(kind, i) for kind in KINDS for i in range(count)]
    with multiprocessing.Pool(n) as pool:
        got = [c for part in pool.map(shard, [(argv[0], argv[1], todo[k::n]) for k in range(n)]) for c in part]
    got.sort(key=lambda g: (KINDS.index(g[0]), g[1]))
    for kind, i, c in got:
        if 'error' in c:
            print(kind, i, c['error'])
    cases = [c for _, _, c in got]
    with gzip.GzipFile(argv[2], 'w', mtime=0) as f:
        f.write(json.dumps({'program': 'dqk 1.1', 'cases': cases}, separators=(',', ':')).encode())
    print({k: sum(c['kind'] == k and 'error' not in c for c in cases) for k in KINDS})


if __name__ == '__main__':
    main(sys.argv[1:])
