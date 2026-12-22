#!/usr/bin/env python3
"""CoK v1.2's breath and cone routines run under emulation (cok_oracle.py) on made-up combat maps, for
CokEffectsD7Tests (s221 lane D7; docs/re/cok-effects.md section 2):

    python3 -P -E cok_effects_d7_oracle.py [GAMEDIR] OUT.json

Each trial lays a random arena (DS:6A2E, cells from +7, 50 x 25) and 2..8 zeroed 0x199-byte records (record 0 the
current creature DS:6096, slot 1) in the slots DS:623F (x, y, -, size) with their pointers DS:68D1; the grid is
built by tpov_0116:0375. Records get a side (+0x18A) and a maximum HP byte (+0x62). Kinds:
- cone: tpov_00ba:1903(caster x, y, aim x, y, width, length) run for real (path, sight walk tpov_0111:03f1, the grid
  probe, the area search tpov_0111:08d8 for width 0xFF): out the list DS:6FEA (record indices).
- 4eea (id 84 poison breath), 5227 (id 90 cone breath), 50cf (id 85 lightning breath), 4dc2 (id 78 thrown fireball):
  the handler (cell, node) with the round DS:714B; the pick CALLF [DS:6E3A](spell, ai, var done) answered from the
  case (done, the list DS:6FEA, the aim DS:710F / 7110, DS:742E = done); the cone runs for real; trapped and logged
  in order: the line tpov_00e6:1883, the save tpov_00db:113a (answered), the damage :1db7, the end of actions
  tpov_00e6:2964, the dice :1261 (per-die values from the case), the resolution tpov_00ba:1071, the bolt hit :39bb
  and bolt :3a6f (with DS:6B31), the removal tpov_00db:01e9; display calls do nothing. The direction
  tpov_00e6:34e9 runs for real and the turn tpov_0116:0ad8 (redraw all, mode, direction, creature: it stores the direction
  in the combat record's +9) is trapped and kept as "turn" (creature, direction, mode, redraw all; null = no turn, s232).
  Out: the calls, the node's
  count byte, DS:6B31, DS:6B39.
The sight walk's range is a word the cone never sets (its frame's BP - 0x78): the emulator's stack fill 0xEEEE, no
limit. Nothing from the game is stored but the texts the handlers print.
- fear (s226): tpov_00ba:44ed (id 84 Fear, no arguments) with the aim DS:710F / 7110; the cone 1903(6, 3) and the
  duration tpov_00ba:0f78 run for real; every record gets a combat record (+0x183, random bytes) and random bytes
  +0xE7 / +0x18B; the save :113a (answered), the add with its message tpov_00db:20f7 (logged: creature, the words)
  and the line :1883 are trapped. Out: the calls, the list, and per record +0xE7, +0x18B and the combat record's
  +0x0A..+0x0D and +0x10. Its own rng (Random(2226)) after the other trials, so those stay as they were.
- 546e (s226): tpov_00ba:546e, the breath of ids 6, 83 and 104 (node byte 0 = the id, the count byte 3 from 0..7),
  as the handlers above; its own rng (Random(2227)) after the fear trials.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu, REC  # noqa: E402

UBA, UDB, UE6, U116 = 0x2DC0B, 0x33FAB, 0x365A6, 0x3F310
REBUILD = 0x3F685
ARENA_PTR, SLOTS, PTRS, CUR = 0x6A2E, 0x623F, 0x68D1, 0x6096
TCOUNT, AIMX, AIMY, DONE, ROUND, PICK = 0x6FEA, 0x710F, 0x7110, 0x742E, 0x714B, 0x6E3A
ELEMENT, MULTI = 0x6B31, 0x6B39
TERRAINS = [23] * 14 + [0, 0x1C, 0x1D, 0x1E, 0x1F, 1, 5, 10, 26, 27, 30, 31, 36, 40, 50]
HANDLERS = {'4eea': 0x24, '5227': 0x3D, '50cf': 0x33, '4dc2': 0x2F}


def retf_bytes(ovr, off):
    from capstone import Cs, CS_ARCH_X86, CS_MODE_16
    for ins in Cs(CS_ARCH_X86, CS_MODE_16).disasm(ovr[off:off + 0x1000], off):
        if ins.mnemonic == 'retf':
            return int(ins.op_str, 16) if ins.op_str else 0
    raise ValueError('no retf at %#x' % off)


def pstr(e, seg, off):
    lin = seg * 16 + off
    return e.rb(lin + 1, e.rb(lin)[0]).decode('latin-1')


class Oracle:
    def __init__(self, game):
        game = game or os.environ.get('GOLDBOX_COK_DIR')
        self.e = CokEmu(game)
        with open(os.path.join(game, 'GAME.OVR'), 'rb') as f:
            self.ovr = f.read()
        traps = {UE6 + 0x1883: 'line', UDB + 0x113A: 'save', UDB + 0x1DB7: 'damage', UE6 + 0x2964: 'end',
                 UDB + 0x1261: 'dice', UBA + 0x1071: 'resolve', UBA + 0x39BB: 'hit', UBA + 0x3A6F: 'bolt',
                 UDB + 0x01E9: 'remove', UE6 + 0x0AF6: None, U116 + 0x0AD8: 'turn',
                 UE6 + 0x1B5B: None, UE6 + 0x1BA6: None, U116 + 0x096B: None, UDB + 0x20F7: 'addmsg'}
        for off, name in traps.items():
            self.e.trap_ovr(off, self.make(name, retf_bytes(self.ovr, off)))
        self.case = None

    def who(self, seg, off):
        return self.ptrs.index((seg, off)) if (seg, off) in self.ptrs else -1

    def make(self, name, nbytes):
        def trap(e):
            w = [e.arg(k) for k in range(0, nbytes, 2)]  # Ghidra's order: the last pushed first; far = off, seg
            ret = 0
            if name == 'line':
                self.calls.append(['line', self.who(w[5], w[4]), pstr(e, w[3], w[2]), w[1] & 0xFF, w[0] & 0xFF])
            elif name == 'save':
                ret = self.saves.pop(0) if self.saves else 0
                self.calls.append(['save', self.who(w[3], w[2]), w[1] & 0xFF, w[0] & 0xFF, ret])
            elif name == 'damage':
                self.calls.append(['damage', self.who(w[4], w[3]), w[2] & 0xFF, w[1] & 0xFF, w[0] & 0xFF])
            elif name == 'turn':
                self.turn = [self.who(w[4], w[3]), w[2] & 0xFF, w[1] & 0xFF, w[0] & 0xFF]
            elif name == 'end':
                self.calls.append(['end', self.who(w[1], w[0])])
            elif name == 'dice':
                sides, count = w[0] & 0xFF, w[1] & 0xFF
                dice = [self.rng.randint(1, sides) for _ in range(count)]
                self.calls.append(['dice', count, sides, dice])
                ret = sum(dice) & 0xFFFF
            elif name == 'resolve':
                self.calls.append(['resolve', e.dsb(ELEMENT)] + [x & 0xFF for x in w[2:]])
            elif name in ('hit', 'bolt'):
                self.calls.append([name, e.dsb(ELEMENT)] + [x & 0xFF for x in (w[2:] if name == 'hit' else w)])
            elif name == 'addmsg':
                # creature (far), id, minutes, param, on-remove, save negates, saved, text (far)
                self.calls.append(['addmsg', self.who(w[9], w[8]), w[7] & 0xFF, w[6], w[5] & 0xFF, w[4] & 0xFF,
                                   w[3] & 0xFF, w[2] & 0xFF, pstr(e, w[1], w[0])])
            elif name == 'remove':
                self.calls.append(['remove', self.who(w[4], w[3]), w[2] & 0xFF, w[1], w[0]])
            e.pop_ret(nbytes, ret)
        return trap

    def pick(self, e):
        w = [e.arg(k) for k in range(0, 8, 2)]
        done, listed, aim = self.case['pick']
        e.wb(w[1] * 16 + w[0], bytes([done]))
        e.set_dsb(DONE, done)
        e.set_dsb(TCOUNT, len(listed))
        for k, i in enumerate(listed, 1):
            e.wb(e.ds(TCOUNT + 1 + 4 * (k - 1)), struct.pack('<HH', self.ptrs[i][1], self.ptrs[i][0]))
        e.set_dsb(AIMX, aim[0] & 0xFF)
        e.set_dsb(AIMY, aim[1] & 0xFF)
        self.calls.append(['pick', w[3] & 0xFF, w[2] & 0xFF])
        e.pop_ret(8, 0)

    def lay(self, rng):
        """The arena, the records and their slots."""
        e = self.e
        n = rng.randrange(2, 9)
        recs = [bytearray(REC) for _ in range(n)]
        side = rng.randrange(2)
        for k, r in enumerate(recs):
            r[0x18A] = side if k == 0 else rng.choice([side, 1 - side, 1 - side])
            r[0x62] = rng.randrange(1, 120)
            r[0x189] = 1
        ptrs = e.place([bytes(r) for r in recs], current=0)
        self.stub = e.alloc(16)  # the pick's far address DS:6E3A (a retf, trapped)
        e.wb(self.stub[0] * 16, b'\xcb')
        e._trap(self.stub[0] * 16, self.pick)
        arena = e.alloc(0x4E9)
        e.set_dsptr(ARENA_PTR, arena)
        obst = rng.choice([0.0, 0.05, 0.15, 0.3])
        cells = bytearray(rng.choice(TERRAINS) if rng.random() < obst else 23 for _ in range(1250))
        e.wb(arena[0] * 16 + arena[1] + 7, bytes(cells))
        cx, cy = rng.randrange(1, 49), rng.randrange(1, 24)
        places = [(cx, cy, 1)]
        taken = {(cx, cy)}
        spread = rng.choice([3, 5, 8])
        for _ in range(1, n):
            for _t in range(200):
                x, y = cx + rng.randint(-spread, spread), cy + rng.randint(-spread, spread)
                if 0 <= x < 50 and 0 <= y < 25 and (x, y) not in taken:
                    break
            taken.add((x, y))
            big = rng.random() >= 0.85 and x < 49 and y < 24
            places.append((x, y, rng.choice([2, 3, 4]) if big else 1))
        for k, ((x, y, size), rp) in enumerate(zip(places, ptrs), 1):
            e.wb(e.ds(SLOTS + 4 * k), bytes([x & 0xFF, y & 0xFF, k, size]))
            e.wb(e.ds(PTRS + 4 * k), struct.pack('<HH', rp[1], rp[0]))
        e.set_dsb(SLOTS + 3, n + 1)
        e.wb(e.ds(SLOTS + 4 * (n + 1)), bytes(4))
        e.wb(e.ds(PTRS + 4 * (n + 1)), bytes(4))
        e.call(REBUILD)
        self.ptrs = ptrs
        aim = (cx + rng.randint(-spread - 2, spread + 2), cy + rng.randint(-spread - 2, spread + 2))
        if rng.random() < 0.5 and n > 1:
            j = rng.randrange(1, n)
            aim = places[j][:2]
        aim = (max(0, min(49, aim[0])), max(0, min(24, aim[1])))
        return dict(recs=[bytes(r).hex() for r in recs], cells=bytes(cells).hex(), places=[list(p) for p in places],
                    aim=list(aim))

    def listed(self):
        e = self.e
        out = []
        for k in range(e.dsb(TCOUNT)):
            off, seg = struct.unpack('<HH', e.rb(e.ds(TCOUNT + 1 + 4 * k), 4))
            out.append(self.who(seg, off))
        return out

    def trial(self, rng, kind):
        e = self.e
        self.rng = rng
        self.calls, self.turn = [], None
        t = self.lay(rng)
        t['kind'] = kind
        (cx, cy, _), (ax, ay) = t['places'][0], t['aim']
        if kind == 'fear':
            return self.fear(rng, t)
        if kind == 'cone':
            length, width = rng.choice([1, 2, 3, 3, 4, 6, 6, 8]), rng.choice([1, 1, 2, 3, 0xFF, 0xFF])
            t['length'], t['width'] = length, width
            e.set_dsb(TCOUNT, 0)
            e.run(UBA + 0x1903, args=[cx, cy, ax, ay, width, length], limit=50_000_000)
            t['out'] = dict(listed=self.listed())
            return t
        n = len(t['places'])
        others = list(range(1, n))
        rng.shuffle(others)
        listed = others[:rng.randint(0 if rng.random() < 0.1 else 1, len(others))]
        done = 0 if rng.random() < 0.12 else 1
        self.case = dict(pick=(done, listed, (ax, ay)))
        t['pick'] = [done, listed]
        self.saves = [rng.randrange(2) for _ in range(10)]
        t['saves'] = self.saves[:]
        rnd = rng.choice([0, 0, 1, 2])
        count = rng.choice([0, 1, 2, 3, 3, 7])
        e.set_dsb(ROUND, rnd)
        e.set_dsb(ELEMENT, 0x55)
        e.set_dsb(MULTI, 0)
        e.set_dsb(DONE, 0x77)
        t['round'], t['count'] = rnd, count
        e.set_dsptr(PICK, self.stub)
        nid = rng.choice([6, 0x53, 0x68]) if kind == '546e' else 0
        if kind == '546e':
            count = rng.choice([0, 1, 2, 3, 3, 4, 7])
            t['count'], t['nid'] = count, nid
        node, _ = e.alloc(16)
        e.wb(node * 16, bytes([nid, 0, 0, count]))
        cell, _ = e.alloc(4)
        e.wb(cell * 16, struct.pack('<HH', self.ptrs[0][1], self.ptrs[0][0]))
        e.run(UBA + int(kind, 16), args=[cell, 0, node, 0, 0], limit=50_000_000)
        t['out'] = dict(calls=self.calls, count=e.rb(node * 16 + 3)[0], element=e.dsb(ELEMENT), multi=e.dsb(MULTI),
                        listed=self.listed(), turn=self.turn)
        return t


FEAR_ID = 84


def fear_trial(o, rng, t):
    """tpov_00ba:44ed on the laid arena (see the module notes)."""
    e = o.e
    o.saves = [rng.randrange(2) for _ in range(10)]
    t['saves'] = o.saves[:]
    combat = []
    for k, (seg, off) in enumerate(o.ptrs):
        cs, co = e.alloc(0x20)
        cb = bytes(rng.randrange(256) for _ in range(0x16))
        e.wb(cs * 16 + co, cb)
        e.wb(seg * 16 + off + 0x183, struct.pack('<HH', co, cs))
        npc, auto = rng.choice([rng.randrange(0x80), rng.randrange(0x80, 0x100)]), rng.choice([0, 0, 1, 2])
        e.wb(seg * 16 + off + 0xE7, bytes([npc]))
        e.wb(seg * 16 + off + 0x18B, bytes([auto]))
        combat.append((cs, co))
        t.setdefault('combat', []).append(cb.hex())
        t.setdefault('npc', []).append(npc)
        t.setdefault('auto', []).append(auto)
    e.set_dsb(AIMX, t['aim'][0])
    e.set_dsb(AIMY, t['aim'][1])
    e.set_dsb(TCOUNT, 0)
    e.run(UBA + 0x44ED, limit=50_000_000)
    after = []
    for (seg, off), (cs, co) in zip(o.ptrs, combat):
        cb = e.rb(cs * 16 + co, 0x16)
        after.append([e.rb(seg * 16 + off + 0xE7, 1)[0], e.rb(seg * 16 + off + 0x18B, 1)[0], cb[0x0A:0x0E].hex(), cb[0x10]])
    t['out'] = dict(calls=o.calls, listed=o.listed(), after=after)
    return t


Oracle.fear = lambda self, rng, t: fear_trial(self, rng, t)


def main():
    args = sys.argv[1:]
    out = args.pop()
    o = Oracle(args[0] if args else None)
    rng = random.Random(2217)
    trials = [o.trial(rng, 'cone') for _ in range(300)]
    for kind in HANDLERS:
        trials += [o.trial(rng, kind) for _ in range(80)]
    rng = random.Random(2226)
    trials += [o.trial(rng, 'fear') for _ in range(300)]
    rng = random.Random(2227)
    trials += [o.trial(rng, '546e') for _ in range(240)]
    with open(out, 'w') as f:
        json.dump(dict(source='cok_effects_d7_oracle.py', trials=trials), f, separators=(',', ':'))
    for kind in ['cone'] + list(HANDLERS) + ['fear', '546e']:
        ts = [t for t in trials if t['kind'] == kind]
        print(kind, len(ts), 'trials,', sum(1 for t in ts if t['out']['listed']), 'with a list,',
              sum(1 for t in ts if any(c[0] == 'damage' for c in t['out'].get('calls', []))), 'with damage')


if __name__ == '__main__':
    main()
