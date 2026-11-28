#!/usr/bin/env python3
"""The explore routines run by the program itself (por_emu.py, unicorn), for GoldBox.Core's ExploreProgramTests
(docs/re/ecl-format.md "Steps, doors and script switches", geo-format.md "Barriers", "Wilderness (overland)").

Usage: python3 -I por_explore_oracle.py GAMEDIR OUT.json        (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

Each case is a made-up 16 x 16 map (four planes at DS:6A5C), the party's square and facing (DS:6AAD-6AAF), the
current block DS:84DC (0 and 10 read off-map squares as 0), the VM zones ($4900 at DS:49D2, $6B00 at DS:49D6) with the
clock, Search mode $6DCA and the overland cells, the door-menu flags DS:6DDE-6DE0 and RandSeed. Then one of:
- forward: the forward key 0x16D58 (the map accessors run as they are);
- move: the move 0x16E06 (the accessors, FillChar and the clock 0x241A1 with its effect timeout run as they are; the
  step sound START 08AE:00DC trapped and logged);
- seal: 0x166CB(x, y, facing) on the barrier plane (facings 0..7);
- overland: the overland step 0x16EE3 on the program's own DS:3648 table, view mode DS:49FA 2-4, $49C3/$49C4 and
  $4AA2 (the clock runs; the river message START 0709:0D68 trapped and logged).
Out: the position, wall-ahead and event bytes, $6DD5, the flags, the clock, the overland cells and the barrier plane.
The overland table is the program's, so the output goes in tests/fixtures-private.

Ledger entry. Roots: 0x16D58, 0x16E06, 0x166CB, 0x16EE3. Trapped: S:8BBC (START 08AE:00DC sound), S:7DF8 (START
0709:0D68 message). Everything else they reach runs (0x2EC47, 0x2EC16, 0x2ED72, 0x2EE71, 0x241A1, 0x23DCC, the
library's FillChar).
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

FORWARD, MOVE, SEAL, OVERLAND = 0x16D58, 0x16E06, 0x166CB, 0x16EE3
SOUND = (0x8AE, 0xDC)          # START: plays the sound DS:2628 / DS:2622 (retf 2)
MESSAGE = (0x709, 0xD68)       # START: the message line (string, colour; retf 6)
WILD = 0x3648                  # DS: the overland tiles, 44 x 36
CLOCK = 0x49C6                 # VM: the seven clock cells


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


class Explore:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        self.log = []
        e.trap_start(*SOUND, lambda em: (self.log.append('sound %d' % em.arg(0)), em.pop_ret(2)))
        e.trap_start(*MESSAGE, lambda em: (self.log.append('message %d' % (em.arg(0) & 0xFF)), em.pop_ret(6)))

    def fresh(self):
        e = self.e
        e.reset_heap()
        self.zone0 = e.alloc(0x800)
        e.set_dsptr(0x49D2, self.zone0)
        self.zone1 = e.alloc(0x800)
        e.set_dsptr(0x49D6, self.zone1)
        self.map = e.alloc(0x400)
        e.set_dsptr(0x6A5C, self.map)
        e.set_dsptr(0x5D96, (0, 0))
        e.set_dsptr(0x5D92, (0, 0))
        e.wb(e.ds(0x471E), bytes(72))
        self.log = []

    @staticmethod
    def lin(p):
        return p[0] * 16 + p[1]

    def cell_off(self, a):
        if 0x4900 <= a < 0x4D00:
            return self.lin(self.zone0) + 2 * (a - 0x4900)
        if 0x6B00 <= a < 0x6F00:
            return self.lin(self.zone1) + 2 * (a - 0x6B00)
        raise KeyError(hex(a))

    def cell(self, a):
        return struct.unpack('<H', self.e.rb(self.cell_off(a), 2))[0]

    def set_cell(self, a, v):
        self.e.wb(self.cell_off(a), struct.pack('<H', v & 0xFFFF))

    def planes(self):
        return self.e.rb(self.lin(self.map), 0x400)


def make_map(rnd):
    b = bytearray(0x400)
    for i in range(256):
        b[i] = rnd.choice([0, 0, rnd.randrange(256), rnd.randrange(16) << 4, rnd.randrange(16)])
        b[256 + i] = rnd.choice([0, 0, rnd.randrange(256), rnd.randrange(16) << 4, rnd.randrange(16)])
        b[512 + i] = rnd.choice([0, 0, rnd.randrange(256)])
        b[768 + i] = rnd.randrange(256)
    return bytes(b)


def main():
    if len(sys.argv) != 3:
        print(__doc__)
        return 2
    gamedir, out = sys.argv[1], sys.argv[2]
    x = Explore(gamedir)
    e = x.e
    rnd = random.Random(20261128)
    wild = e.rb(e.ds(WILD), 44 * 36)
    columns = [e.dsb(0x3C76 + m) for m in range(8)]
    cases = []
    plan = ['forward'] * 500 + ['move'] * 500 + ['seal'] * 300 + ['overland'] * 600
    for kind in plan:
        x.fresh()
        planes = make_map(rnd)
        e.wb(x.lin(x.map), planes)
        script = rnd.choice([0, 10, 1, 5, 25, rnd.randrange(30)])
        e.set_dsb(0x84DC, script)
        edge = rnd.random() < 0.5
        px = rnd.choice([0, 15]) if edge else rnd.randrange(16)
        py = rnd.choice([0, 15]) if edge and rnd.random() < 0.6 else rnd.randrange(16)
        facing = rnd.choice([0, 2, 4, 6])
        e.set_dsb(0x6AAD, px)
        e.set_dsb(0x6AAE, py)
        e.set_dsb(0x6AAF, facing)
        e.set_dsb(0x6AB0, rnd.randrange(256))
        e.set_dsb(0x6AB1, rnd.randrange(256))
        flags = [rnd.randrange(2) for _ in range(3)]
        e.wb(e.ds(0x6DDE), bytes(flags))
        clock = [rnd.randrange(10), rnd.randrange(10), rnd.randrange(6), rnd.randrange(24), rnd.randrange(30),
                 rnd.randrange(12), rnd.randrange(300)]
        for i, v in enumerate(clock):
            x.set_cell(CLOCK + i, v)
        search = rnd.choice([0, 1, 2, 3])
        x.set_cell(0x6DCA, search)
        edgecell = rnd.choice([0, 1, 7])
        x.set_cell(0x6DD5, edgecell)
        seed = rnd.randrange(1 << 32)
        e.set_randseed(seed)
        case = {'kind': kind, 'planes': planes.hex(), 'script': script, 'x': px, 'y': py, 'facing': facing,
                'wall': e.dsb(0x6AB0), 'event': e.dsb(0x6AB1), 'flags': flags, 'clock': clock, 'search': search,
                'edge': edgecell, 'seed': seed}
        if kind == 'forward':
            e.call(FORWARD)
        elif kind == 'move':
            e.call(MOVE)
        elif kind == 'seal':
            sx, sy, sf = rnd.randrange(16), rnd.randrange(16), rnd.randrange(8)
            case.update(sx=sx, sy=sy, sf=sf)
            e.call(SEAL, (sx, sy, sf))
        else:
            mode = rnd.choice([2, 3, 4])
            e.set_dsb(0x49FA, mode)
            facing = rnd.choice([0, 2, 4, 6, 0, 2, 4, 6, 1, 3, 5, 7])
            e.set_dsb(0x6AAF, facing)
            ox = rnd.choice([rnd.randrange(16), 0, 15, rnd.randrange(-2, 18) & 0xFFFF, rnd.randrange(65536)])
            oy = rnd.choice([rnd.randrange(36), 0, 35, rnd.randrange(-2, 38) & 0xFFFF, rnd.randrange(65536)])
            if rnd.random() < 0.3:
                # a target square on a river tile (0x66-0x6C, 0x72), so the river branch is reached often
                dx = [0, 1, 1, 1, 0, -1, -1, -1][facing]
                dy = [-1, -1, 0, 1, 1, 1, 0, -1][facing]
                spots = [(tx - dx, ty - dy) for ty in range(36) for tx in range(16)
                         if 0x66 <= wild[ty * 44 + tx + columns[mode]] <= 0x6C or wild[ty * 44 + tx + columns[mode]] == 0x72]
                if spots:
                    ox, oy = rnd.choice(spots)
                    ox, oy = ox & 0xFFFF, oy & 0xFFFF
            river = rnd.choice([0, 0, 1, 255])
            x.set_cell(0x49C3, ox)
            x.set_cell(0x49C4, oy)
            x.set_cell(0x4AA2, river)
            case.update(facing=facing, mode=mode, column=columns[mode], ox=ox, oy=oy, river=river)
            e.call(OVERLAND)
            case.update(oxAfter=x.cell(0x49C3), oyAfter=x.cell(0x49C4))
        case.update(xAfter=e.dsb(0x6AAD), yAfter=e.dsb(0x6AAE), facingAfter=e.dsb(0x6AAF), wallAfter=e.dsb(0x6AB0),
                    eventAfter=e.dsb(0x6AB1), edgeAfter=x.cell(0x6DD5),
                    flagsAfter=list(e.rb(e.ds(0x6DDE), 3)), clockAfter=[x.cell(CLOCK + i) for i in range(7)],
                    barrierAfter=x.planes()[768:].hex(), seedAfter=e.randseed(), log=x.log)
        cases.append(case)
    with open(out, 'w') as f:
        json.dump({'source': 'GAME.OVR v1.3 0x16D58 / 0x16E06 / 0x166CB / 0x16EE3 under unicorn '
                             '(tools/scripts/por_explore_oracle.py)',
                   'wild': wild.hex(), 'cases': cases}, f, indent=0)
    print('%d cases' % len(cases))
    return 0


if __name__ == '__main__':
    sys.exit(main())
