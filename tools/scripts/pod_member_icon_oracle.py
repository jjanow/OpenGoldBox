#!/usr/bin/env python3
"""Pools of Darkness v1.10: the picture recolour root:3051 and the party member's combat icon build tpov_006e:07ff
(with its merge tpov_006e:0723) run by the program itself (por_emu.py, unicorn), for GoldBox.Core's
PodMemberIconProgramTests (docs/re/pod-art.md section 10, docs/re/pod-combat.md section 7).

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    python3 -P -E pod_member_icon_oracle.py GAMEDIR OUT.json.gz [CASES]

- 'recolour': root:3051(picture, random, index, to, from) on made-up pictures (1..3 items, 1..3 groups of 8 pixels a
  row, 1..24 rows) in the three video modes DS:8834 = 0 (planar, 4 bytes a group), 1 (two pixels a byte), 2 (VGA, a
  byte a pixel); the maps are random, near-identity or identity; the item index -2..3; random on or off with a random
  RandSeed (DS:7DD8). The picture's whole data after the call, DS:B16D (0xA5 before) and RandSeed after are kept.
- 'build': tpov_006e:07ff(flag) on a made-up record at DS:9CEE (head 0x19A, body 0x19B, slot 0x19C, size 0x19D,
  colours 0x19E..0x1A3): the icon loader tpov_013e:0182 (stub 013e:002f) is trapped and puts made-up pictures in the
  slot's two poses (DS:9DC4 + 8 * slot, + 4), with masks in modes 0 / 1; the slot free tpov_013e:0101 (stub 013e:002a)
  and the key flush root:6a11 are trapped and logged. The merge and the recolour run. The body slot's two pictures
  (data and mask) after the call are kept.
GetMem (root:848f) hands out arena memory filled with 0xEE (so what the program zeroes shows); FreeMem's wrapper
root:5c00 returns. The tables DS:09B5 (size letters), DS:6DDD (colour pairs) and DS:3DBC (plane masks) are dumped.
Nothing from the game is stored but those table bytes.
"""
import gzip
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

from unicorn.x86_const import UC_X86_REG_AX, UC_X86_REG_DX  # noqa: E402

UNIT_006E = 0x11048 - 0x7FF          # GAME.OVR offset of tpov_006e
BUILD = UNIT_006E + 0x7FF
RECOLOUR, GETMEM, FREEMEM, FLUSH = 0x3051, 0x848F, 0x5C00, 0x6A11
LOAD_STUB, FREE_STUB = (0x13E, 0x2F), (0x13E, 0x2A)
RANDSEED, VIDEO, CUR, B16D, TABLE = 0x7DD8, 0x8834, 0x9CEE, 0xB16D, 0x9DC4


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class Oracle:
    def __init__(self, game):
        e = self.e = Emu(open(find(game, 'GAME.EXE'), 'rb').read(), open(find(game, 'GAME.OVR'), 'rb').read())
        if e.dseg != 0x9E7:
            raise SystemExit('not PoD v1.10 (data segment %#x)' % e.dseg)
        self.log = []
        self.pics = {}
        e.trap_start(0, GETMEM, self.getmem)
        e.trap_start(0, FREEMEM, Emu.ret(6))
        e.trap_start(0, FLUSH, self.flush)
        e.trap_start(*LOAD_STUB, self.load)
        e.trap_start(*FREE_STUB, self.free)

    def getmem(self, em):
        n = em.arg(0)
        seg, off = em.alloc(n + 16)
        em.wb(seg * 16, b'\xee' * n)
        em.uc.reg_write(UC_X86_REG_AX, off)
        em.uc.reg_write(UC_X86_REG_DX, seg)
        em.pop_ret(2)

    def flush(self, em):
        self.log.append(['flush'])
        em.pop_ret(0)

    def free(self, em):
        slot = em.arg(0) & 0xFF
        self.log.append(['free', slot])
        em.set_dsptr(TABLE + 8 * slot, (0, 0))
        em.set_dsptr(TABLE + 8 * slot + 4, (0, 0))
        em.pop_ret(2)

    def picture(self, h, w8, items, see, mode, rng):
        k = 8 if mode == 2 else 4
        size = h * w8 * k
        seg, off = self.e.alloc(0x1B + size * items)
        hdr = bytearray(0x1B)
        struct.pack_into('<HH', hdr, 0, h, w8)
        struct.pack_into('<H', hdr, 8, items)
        for j in range(10, 0x12):
            hdr[j] = rng.randrange(256)
        struct.pack_into('<HH', hdr, 0x12, size, size * items + 0x1B)
        hdr[0x16] = see
        if mode == 2:
            data = bytes(rng.randrange(16) if rng.random() < 0.85 else rng.randrange(256) for _ in range(size * items))
        else:
            data = bytes(rng.randrange(256) for _ in range(size * items))
        mask = None
        if mode != 2:
            mseg, _ = self.e.alloc(size * items)
            mask = bytes(rng.randrange(256) for _ in range(size * items))
            self.e.wb(mseg * 16, mask)
            struct.pack_into('<HH', hdr, 0x17, 0, mseg)
        self.e.wb(seg * 16 + off, hdr + data)
        return (seg, off), data, mask

    def load(self, em):
        # pushed: name (far), block, slot
        slot, block = em.arg(0) & 0xFF, em.arg(2) & 0xFF
        lin = em.arg(6) * 16 + em.arg(4)
        name = em.rb(lin + 1, em.rb(lin)[0]).decode('latin-1')
        self.log.append(['load', name, block, slot])
        head = name.startswith('CHEAD')
        for pose in range(2):
            h = self.rng.choice([8, 10]) if head else 24
            see = 8 if self.rng.random() < 0.8 else self.rng.randrange(16)
            ptr, data, mask = self.picture(h, 3, 1, see, self.mode, self.rng)
            em.set_dsptr(TABLE + 8 * slot + 4 * pose, ptr)
            self.pics['%s.%d' % ('head' if head else 'body', pose)] = dict(
                rows=h, seeThrough=see, data=data.hex(), mask=mask.hex() if mask else None)
        em.pop_ret(8)

    def recolour_case(self, rng):
        e = self.e
        e.reset_heap()
        mode = rng.randrange(3)
        e.set_dsb(VIDEO, mode)
        items, w8, h = rng.randrange(1, 4), rng.randrange(1, 4), rng.randrange(1, 25)
        see = rng.choice([0, 8, rng.randrange(256)])
        (seg, off), data, _ = self.picture(h, w8, items, see, mode, rng)
        kind = rng.randrange(3)
        frm = list(range(16)) if kind else [rng.randrange(16) for _ in range(16)]
        to = list(frm)
        for _ in range(rng.randrange(1, 8) if kind < 2 else 0):
            to[rng.randrange(16)] = rng.randrange(16)
        if kind == 0:
            to = [rng.randrange(16) for _ in range(16)]
        index = rng.randrange(-2, items)
        rnd = rng.random() < 0.4
        seed = rng.randrange(1 << 32)
        e.set_dsw(RANDSEED, seed & 0xFFFF)
        e.set_dsw(RANDSEED + 2, seed >> 16)
        e.set_dsb(B16D, 0xA5)
        fseg, _ = e.alloc(16)
        tseg, _ = e.alloc(16)
        e.wb(fseg * 16, bytes(frm))
        e.wb(tseg * 16, bytes(to))
        # pushed: from (far), to (far), index, random, picture (far)
        e.call((0, RECOLOUR), (fseg, 0, tseg, 0, index, int(rnd), seg, off))
        k = 8 if mode == 2 else 4
        after = e.rb(seg * 16 + off + 0x1B, h * w8 * k * items)
        return dict(mode=mode, rows=h, w8=w8, items=items, seeThrough=see, index=index, random=rnd, seed=seed,
                    frm=frm, to=to, data=data.hex(), after=after.hex(), b16d=e.dsb(B16D),
                    seedAfter=e.dsw(RANDSEED) | e.dsw(RANDSEED + 2) << 16)

    def build_case(self, rng):
        e = self.e
        e.reset_heap()
        self.rng = rng
        self.mode = rng.choice([2, 2, 2, 0, 1])
        e.set_dsb(VIDEO, self.mode)
        rseg, _ = e.alloc(0x1FE)
        rec = bytearray(rng.randrange(256) for _ in range(0x1FE))
        rec[0x19C] = rng.randrange(0, 11)
        rec[0x19D] = rng.choice([0, 1, 2, 2, 1, rng.randrange(256)])
        e.wb(rseg * 16, rec)
        e.set_dsptr(CUR, (rseg, 0))
        flag = rng.choice([0, 1, 1, 1, rng.randrange(256)])
        self.log, self.pics = [], {}
        e.call(BUILD, (flag,))
        slot = rec[0x19C]
        out = {}
        for pose in range(2):
            seg, off = e.dsptr(TABLE + 8 * slot + 4 * pose)
            h, w8 = struct.unpack('<HH', e.rb(seg * 16 + off, 4))
            size = struct.unpack('<H', e.rb(seg * 16 + off + 0x12, 2))[0]
            mo, ms = struct.unpack('<HH', e.rb(seg * 16 + off + 0x17, 4))
            out[str(pose)] = dict(data=e.rb(seg * 16 + off + 0x1B, size).hex(),
                                  mask=e.rb(ms * 16 + mo, size).hex() if (mo or ms) else None)
        return dict(mode=self.mode, flag=flag, record=rec[0x19A:0x1A4].hex(), log=self.log, pictures=self.pics,
                    body=out)


def main(argv):
    game, out = argv[1], argv[2]
    n = int(argv[3]) if len(argv) > 3 else 400
    o = Oracle(game)
    rng = random.Random(3051)
    recolours = [o.recolour_case(rng) for _ in range(n)]
    builds = [o.build_case(rng) for _ in range(n // 2)]
    tables = dict(sizeLetters=o.e.rb(o.e.ds(0x9B5), 4).hex(), pairs=o.e.rb(o.e.ds(0x6DDD), 8).hex(),
                  planes=o.e.rb(o.e.ds(0x3DBC), 4).hex())
    with gzip.open(out, 'wt') as f:
        json.dump(dict(program='PoD v1.10 GAME.EXE / GAME.OVR', tables=tables, recolours=recolours, builds=builds), f,
                  separators=(',', ':'))
    print(len(recolours), 'recolours,', len(builds), 'builds; tables', tables)


if __name__ == '__main__':
    main(sys.argv)
