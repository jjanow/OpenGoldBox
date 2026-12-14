#!/usr/bin/env python3
"""Pools of Darkness v1.10: the flight picture, the burst and their helpers run by the program itself (por_emu.py,
unicorn), for GoldBox.Core's PodFlightPictureProgramTests (lane D, s185).

Usage (inputs are untrusted data: run it from outside the game folder with ``python3 -P -E``):
    pod_flight_picture_oracle.py GAMEDIR OUT.json [N]

- 'composes': root:3d50(slot) in VGA (DS:8834 = 2) with root:3ba2, the scratch alloc root:35d4, the mirror root:263c,
  the free root:36b3 and FillChar as they are (GetMem root:848f hands out arena memory, FreeMem root:5c00 returns):
  made-up 24 x 24 (sometimes shorter) poses in DS:9DC4 + 8 * slot, some with masks, and a 4-item DS:AEE0 (with or
  without a mask). Out: DS:AEE0's pixels, mask and see-through byte.
- 'frees': tpov_013e:0101(slot) with root:36b3 as it is: which poses were freed (FreeMem logged) and the table after.
- 'clamps': tpov_00ec:1eb8(var x, var y) (a nested procedure: any link word) on signed words.
- 'bursts': tpov_00ec:3b46(rings, set, sound) (pushed in that order) with the Real library and Random as they are (RandSeed DS:7DD8 from the
  case); trapped and logged: the view tpov_0135:0a4d, the sound root:5a00, the frame load tpov_00ec:1cbc, the draw
  root:24f0 (column, row, item, flags) and the flush root:2d2d. Out: the log and RandSeed after.
Nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

from unicorn.x86_const import UC_X86_REG_AX, UC_X86_REG_DX  # noqa: E402

U_EC, U_013E, U_0135 = 212638, 261479, 255221   # GAME.OVR offsets of the units
COMPOSE, FREESLOT, CLAMP, BURST = (0, 0x3D50), U_013E + 0x101, U_EC + 0x1EB8, U_EC + 0x3B46
GETMEM, FREEMEM = 0x848F, 0x5C00
VIEW, SOUND, FRAME, DRAW, FLUSH = U_0135 + 0xA4D, 0x5A00, U_EC + 0x1CBC, 0x24F0, 0x2D2D
VIDEO, TABLE, AEE0, SEED, AE5B = 0x8834, 0x9DC4, 0xAEE0, 0x7DD8, 0xAE5B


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
        e.trap_start(0, GETMEM, self.getmem)
        e.trap_start(0, FREEMEM, self.freemem)
        e.trap_ovr(VIEW, lambda em: self.ret(em, 8, ['view', em.arg(6) & 0xFF, em.arg(4) & 0xFF, em.arg(2) & 0xFF,
                                                     em.arg(0) & 0xFF]))
        e.trap_start(0, SOUND, lambda em: self.ret(em, 2, ['sound', em.arg(0)]))
        e.trap_ovr(FRAME, lambda em: self.ret(em, 8, ['frame', em.arg(6) & 0xFF, em.arg(4) & 0xFF, em.arg(2) & 0xFF,
                                                      em.arg(0) & 0xFF]))
        # pushed: column, row, item, flags, picture (far), screen (far)
        e.trap_start(0, DRAW, lambda em: self.ret(em, 0x10, ['draw', self.sw(em.arg(14)), self.sw(em.arg(12)),
                                                             em.arg(10) & 0xFF, em.arg(8) & 0xFF]))
        e.trap_start(0, FLUSH, lambda em: self.ret(em, 0, ['flush']))

    @staticmethod
    def sw(v):
        return v - 0x10000 if v & 0x8000 else v

    def ret(self, em, n, entry):
        self.log.append(entry)
        em.pop_ret(n)

    def getmem(self, em):
        n = em.arg(0)
        seg, off = em.alloc(n + 16)
        em.wb(seg * 16, b'\xee' * n)
        em.uc.reg_write(UC_X86_REG_AX, off)
        em.uc.reg_write(UC_X86_REG_DX, seg)
        em.pop_ret(2)

    def freemem(self, em):
        self.log.append(['freemem', em.arg(0)])
        em.pop_ret(6)

    def picture(self, rng, rows, w8, items, see, mask):
        e = self.e
        size = rows * w8 * 8
        seg, off = e.alloc(0x1B + size * items + 576)  # zeros after: a short pose's item is read on past its end
        hdr = bytearray(0x1B)
        struct.pack_into('<HH', hdr, 0, rows, w8)
        struct.pack_into('<H', hdr, 8, items)
        for j in range(10, 0x12):
            hdr[j] = rng.randrange(256)
        struct.pack_into('<HH', hdr, 0x12, size, size * items + 0x1B)
        hdr[0x16] = see
        data = bytes(rng.randrange(256) for _ in range(size * items))
        m = None
        if mask:
            mseg, _ = e.alloc(size * items + 576)
            m = bytes(rng.randrange(256) for _ in range(size * items))
            e.wb(mseg * 16, m)
            struct.pack_into('<HH', hdr, 0x17, 0, mseg)
        e.wb(seg * 16 + off, hdr + data)
        return (seg, off), data, m

    def compose(self, rng):
        e = self.e
        e.reset_heap()
        e.set_dsb(VIDEO, 2)
        slot = rng.randrange(0, 0x20)
        poses = []
        for pose in range(2):
            rows = 24 if rng.random() < 0.7 else rng.randrange(1, 25)
            see = rng.randrange(256)
            ptr, data, m = self.picture(rng, rows, 3, 1, see, rng.random() < 0.3)
            e.set_dsptr(TABLE + 8 * slot + 4 * pose, ptr)
            poses.append(dict(rows=rows, seeThrough=see, data=data.hex(), mask=m.hex() if m else None))
        dmask = rng.random() < 0.5
        dptr, ddata, dm = self.picture(rng, 24, 3, 4, rng.randrange(256), dmask)
        e.set_dsptr(AEE0, dptr)
        see0 = e.rb(dptr[0] * 16 + dptr[1] + 0x16)[0]
        self.log = []
        e.call(COMPOSE, (slot,))
        seg, off = dptr
        out = dict(data=e.rb(seg * 16 + off + 0x1B, 4 * 576).hex(), seeThrough=e.rb(seg * 16 + off + 0x16)[0])
        if dm:
            mo, ms = struct.unpack('<HH', e.rb(seg * 16 + off + 0x17, 4))
            out['mask'] = e.rb(ms * 16 + mo, 4 * 576).hex()
        return dict(slot=slot, poses=poses, before=ddata.hex(), beforeMask=dm.hex() if dm else None,
                    beforeSeeThrough=see0, out=out, log=self.log)

    def free(self, rng):
        e = self.e
        e.reset_heap()
        slot = rng.randrange(0, 0x20)
        have = []
        for pose in range(2):
            ptr = (0, 0)
            if rng.random() < 0.7:
                ptr, _, _ = self.picture(rng, 24, 3, 1, 8, rng.random() < 0.3)
            e.set_dsptr(TABLE + 8 * slot + 4 * pose, ptr)
            have.append(ptr != (0, 0))
        self.log = []
        e.call(FREESLOT, (slot,))
        after = [e.dsptr(TABLE + 8 * slot + 4 * p) != (0, 0) for p in range(2)]
        return dict(slot=slot, have=have, after=after, log=self.log)

    def clamp(self, rng):
        e = self.e
        e.reset_heap()
        x = rng.choice([rng.randrange(-5, 60), rng.randrange(0x10000), 0, 0x31, 0x32, -1, 0x18, 0x19])
        y = rng.choice([rng.randrange(-5, 30), rng.randrange(0x10000), 0, 0x18, 0x19, -1, 0x31])
        seg, _ = e.alloc(16)
        e.wb(seg * 16, struct.pack('<HH', x & 0xFFFF, y & 0xFFFF))
        e.call(CLAMP, (seg, 0, seg, 2, 0x1234))
        gx, gy = struct.unpack('<hh', e.rb(seg * 16, 4))
        return dict(x=self.sw(x & 0xFFFF), y=self.sw(y & 0xFFFF), outX=gx, outY=gy)

    def burst(self, rng):
        e = self.e
        e.reset_heap()
        x = rng.choice([rng.randrange(50), 0, 1, 2, 3, 0x2E, 0x2F, 0x31, rng.randrange(256)])
        y = rng.choice([rng.randrange(25), 0, 1, 2, 3, 0x15, 0x16, 0x18, rng.randrange(256)])
        rings = rng.choice([0, 1, 1, 2, 3, 4, 85])  # 85: 85 * 3 + 1 wraps to 0
        sound, pset = rng.randrange(256), rng.randrange(256)
        seed = rng.randrange(1 << 32)
        e.set_dsb(AE5B, x)
        e.set_dsb(AE5B + 1, y)
        e.set_dsw(SEED, seed & 0xFFFF)
        e.set_dsw(SEED + 2, seed >> 16)
        self.log = []
        e.call(BURST, (rings, pset, sound))  # pushed: rings, set, sound
        return dict(x=x, y=y, rings=rings, sound=sound, set=pset, seed=seed, log=self.log,
                    seedAfter=e.dsw(SEED) | e.dsw(SEED + 2) << 16)


def main(argv):
    game, out = argv[1], argv[2]
    n = int(argv[3]) if len(argv) > 3 else 200
    o = Oracle(game)
    rng = random.Random(0x3D50)
    doc = dict(program='PoD v1.10 GAME.EXE / GAME.OVR',
               composes=[o.compose(rng) for _ in range(n)],
               frees=[o.free(rng) for _ in range(n)],
               clamps=[o.clamp(rng) for _ in range(n)],
               bursts=[o.burst(rng) for _ in range(min(n, 60))])  # about 3 s each (the Real library)
    with open(out, 'w') as f:
        json.dump(doc, f, separators=(',', ':'))
    print({k: len(v) for k, v in doc.items() if isinstance(v, list)},
          'draws', sum(sum(1 for l in b['log'] if l[0] == 'draw') for b in doc['bursts']))


if __name__ == '__main__':
    main(sys.argv)
