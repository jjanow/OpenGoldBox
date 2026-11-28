#!/usr/bin/env python3
"""Picture-loading fixtures from the program itself: runs Pool of Radiance v1.3's picture block read (START 0x4751,
0464:0111) with its decode (0x48E5) and see-through mask (0x4640), the 8X8D tile-block loader (GAME.OVR 0x32270) and
the wall-set loader (GAME.OVR 0x2F6FF) under unicorn (por_emu.py), in EGA (DS:4A1E = 1).

Usage: python3 -I por_picture_oracle.py GAMEDIR OUT.json   (GAMEDIR: the PoR v1.3 files; unicorn 2.x)

Served: the DAX read (START 0802:0716, N by design: the block is read from the game copy with tools/scripts/dax.py
and handed over in a buffer from the emulator's arena), GetMem / FreeMem (0AF8:023F / 0AF8:0254: the arena; every
free is logged with its size), the key-buffer flush 0899:0104 (logged), and the fatal path: its first call, the video
mode restore 0464:00FF, is logged as "fatal" and ends the run (the error line, key and quit that follow are not run).

Groups:
- "blocks": every DAX block of the game copy that is exactly one picture block (header + items), read through 0x4751
  three times into one slot (see-through colour / mask flag 0 / 0, 13 / 1, a third colour / 1), so each read but the
  first frees the previous picture (0x6BD5 runs); one missing block per file (the slot is freed and stays nil).
- "tiles": 0x32270 (block, symbol block) for every picture block of every 8X8D<d> with DS:5376 = d, symbol blocks 0..4 in
  turn, a missing block (fatal) and refused symbol blocks 5, 7, 255 (no read).
- "walls": per disk, a run of 0x2F6FF (slot, set) calls on one machine (the wall buffer DS:6A58 and the symbol slots
  DS:5E3A carry over, as in play; the buffer starts zeroed, as the engine's): every WALLDEF<d> record into every slot 1..3, plus slots 0 and 4 (refused) and a
  missing record (fatal).
Per read the JSON holds the record's header fields, SHA-1 (first 16 hex digits) of its pixel bytes (planes) and of
its mask, the DAX reads asked for, the frees and the flush; per wall-set call also the wall buffer's hash and the
cells DS:6AAE..6ABF. GoldBox.Core.Tests PictureLoadProgramTests builds the same bytes from GoldBox.Data's decoder.
The output holds hashes and header numbers only; it goes in tests/fixtures-private all the same.
"""
import hashlib
import json
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dax  # noqa: E402
from por_emu import Emu, SENT_SEG  # noqa: E402
from unicorn.x86_const import UC_X86_REG_AX, UC_X86_REG_CS, UC_X86_REG_DX, UC_X86_REG_IP  # noqa: E402

PICREAD = (0x0464, 0x0111)
DAXREAD = (0x0802, 0x0716)
GETMEM, FREEMEM = (0x0AF8, 0x023F), (0x0AF8, 0x0254)
FLUSH, VIDEO_RESTORE = (0x0899, 0x0104), (0x0464, 0x00FF)
TILES, WALLS = 0x32270, 0x2F6FF
SLOTS, WALLBUF, WALLCELLS, DISK, MODE = 0x5E3A, 0x6A58, 0x6AAE, 0x5376, 0x4A1E
BIG = 0x80000  # the large arena: pictures up to 320 x 200 need more than por_emu's


def h16(b):
    return hashlib.sha1(bytes(b)).hexdigest()[:16]


class PictureOracle(Emu):
    def __init__(self, gamedir):
        self.gamedir = gamedir
        rd = lambda n: open(os.path.join(gamedir, n), 'rb').read()  # noqa: E731
        super().__init__(rd('START.EXE'), rd('GAME.OVR'))
        self.files = {n.upper(): os.path.join(gamedir, n) for n in os.listdir(gamedir)}
        self.cache = {}
        self.big = BIG
        self.log = []
        self.trap_start(*GETMEM, self._getmem)
        self.trap_start(*FREEMEM, self._freemem)
        self.trap_start(*DAXREAD, self._daxread)
        self.trap_start(*FLUSH, self._flush)
        self.trap_start(*VIDEO_RESTORE, self._fatal)
        self.set_dsb(MODE, 1)

    def galloc(self, n):
        lin = (self.big + 15) & ~15
        self.big = lin + n
        if self.big >= 0xF0000:
            raise MemoryError('large arena full')
        self.wb(lin, bytes(n))
        return lin >> 4, 0

    def reset(self):
        self.big = BIG
        self.reset_heap()

    def _getmem(self, e):
        seg, off = self.galloc(e.arg(0))
        e.pop_ret(2, ax=off)
        self.uc.reg_write(UC_X86_REG_DX, seg)

    def _freemem(self, e):
        self.log.append(('free', e.arg(0)))
        e.pop_ret(6)

    def _flush(self, e):
        self.log.append(('flush',))
        e.pop_ret(0)

    def _fatal(self, e):
        self.log.append(('fatal',))
        self.uc.reg_write(UC_X86_REG_CS, SENT_SEG)
        self.uc.reg_write(UC_X86_REG_IP, 0)

    def pstr(self, seg, off):
        n = self.rb(seg * 16 + off)[0]
        return self.rb(seg * 16 + off + 1, n).decode('latin-1')

    def block(self, name, bid):
        key = name.upper()
        if key not in self.cache:
            p = self.files.get(key)
            self.cache[key] = dict(dax.DaxFile(p).blocks()) if p else {}
        return self.cache[key].get(bid)

    def _daxread(self, e):
        name = self.pstr(e.arg(16), e.arg(14)) + self.pstr(e.arg(12), e.arg(10))
        bid = e.arg(8) & 0xFF
        data = self.block(name, bid)
        self.log.append(('read', name.upper(), bid))
        szp = e.arg(6) * 16 + e.arg(4)
        bufp = e.arg(2) * 16 + e.arg(0)
        if data is None:
            self.wb(szp, struct.pack('<H', 0))
            self.wb(bufp, struct.pack('<HH', 0, 0))
        else:
            seg, off = self.galloc(len(data))
            self.wb(seg * 16, data)
            self.wb(szp, struct.pack('<H', len(data)))
            self.wb(bufp, struct.pack('<HH', off, seg))
        e.pop_ret(0x12)

    def name_ptr(self, s):
        seg, off = self.alloc(len(s) + 1)
        self.wb(seg * 16, bytes([len(s)]) + s.encode('latin-1'))
        return seg, off

    def record(self, ptr_lin):
        """The picture record a slot pointer holds: header fields and hashes, or None when nil."""
        off, seg = struct.unpack('<HH', self.rb(ptr_lin, 4))
        if seg == 0 and off == 0:
            return None
        r = seg * 16 + off
        h, w, x, y, n = struct.unpack('<HHhhB', self.rb(r, 9))
        size = struct.unpack('<H', self.rb(r + 0x11, 2))[0]
        moff, mseg = struct.unpack('<HH', self.rb(r + 0x13, 4))
        out = {'h': h, 'w': w, 'x': x, 'y': y, 'n': n, 'cga': self.rb(r + 9, 8).hex(), 'size': size,
               'data': h16(self.rb(r + 0x17, n * size))}
        if mseg or moff:
            out['mask'] = h16(self.rb(mseg * 16 + moff, n * size // 4))
        return out

    def take_log(self):
        lg, self.log = self.log, []
        return [list(x) for x in lg]


def is_picture(b):
    if len(b) < 17:
        return False
    h, w, _x, _y, n = struct.unpack_from('<HHhhB', b)
    return n > 0 and 17 + n * h * w * 4 == len(b)


def picture_blocks(gamedir):
    for f in sorted(os.listdir(gamedir)):
        if not f.upper().endswith('.DAX'):
            continue
        blocks = list(dax.DaxFile(os.path.join(gamedir, f)).blocks())
        pics = [bid for bid, b in blocks if is_picture(b)]
        if pics:
            ids = {bid for bid, _ in blocks}
            missing = next(i for i in range(255, 0, -1) if i not in ids)
            yield f[:-4], pics, missing


def run_blocks(gamedir):
    o = PictureOracle(gamedir)
    out = []
    for stem, pics, missing in picture_blocks(gamedir):
        for bid in pics + [missing]:
            for colour, flag in ((0, 0), (13, 1), ((bid * 7 + 3) % 16, 1)):
                o.reset()
                slot = o.alloc(4)
                name = o.name_ptr(stem.lower())
                if bid != pics[0] or colour:
                    # a picture already in the slot: the read frees it first (0x6BD5)
                    o.wb(slot[0] * 16, struct.pack('<HH', 0, 0))
                    o.call(PICREAD, [name[0], name[1], pics[0], 1, 13, slot[0], slot[1]])
                    o.take_log()
                o.call(PICREAD, [name[0], name[1], bid, flag, colour, slot[0], slot[1]])
                out.append({'file': stem.upper(), 'block': bid, 'colour': colour, 'flag': flag,
                            'pic': o.record(slot[0] * 16), 'log': o.take_log()})
                if bid == missing:
                    break
    return out


def run_tiles(gamedir):
    o = PictureOracle(gamedir)
    out = []
    for disk in range(1, 9):
        stem = '8X8D%d' % disk
        if stem + '.DAX' not in o.files:
            continue
        blocks = list(dax.DaxFile(o.files[stem + '.DAX']).blocks())
        allids = {bid for bid, _ in blocks}
        # picture blocks only: the font (8X8D1 201) is read by its own routine, never through 0x32270
        ids = [bid for bid, b in blocks if is_picture(b)]
        missing = next(i for i in range(250, 0, -1) if i not in allids)
        calls = [(bid, k % 5) for k, bid in enumerate(ids)] + [(missing, 1), (ids[0], 5), (ids[0], 7), (ids[0], 255)]
        for bid, sym in calls:
            o.reset()
            o.set_dsb(DISK, disk)
            for s in range(5):
                o.set_dsptr(SLOTS + 4 * s, (0, 0))
            o.call(TILES, [bid, sym])
            out.append({'disk': disk, 'block': bid, 'symbol': sym,
                        'pics': [o.record(o.ds(SLOTS + 4 * s)) for s in range(5)], 'log': o.take_log()})
    return out


def run_walls(gamedir):
    out = []
    for disk in range(1, 9):
        stem = 'WALLDEF%d' % disk
        o = PictureOracle(gamedir)
        if stem + '.DAX' not in o.files:
            continue
        recs = list(dax.DaxFile(o.files[stem + '.DAX']).blocks())
        ids = [bid for bid, _ in recs]
        missing = next(i for i in range(250, 0, -1) if i not in ids)
        buf = o.galloc(3 * 780)
        o.set_dsptr(WALLBUF, buf)
        for s in range(5):
            o.set_dsptr(SLOTS + 4 * s, (0, 0))
        o.set_dsb(DISK, disk)
        calls = [(slot, bid) for bid in ids for slot in (1, 2, 3)] + [(0, ids[0]), (4, ids[0]), (2, missing), (1, ids[0])]
        run = []
        for slot, bid in calls:
            o.call(WALLS, [bid, slot])
            run.append({'slot': slot, 'set': bid, 'walls': h16(o.rb(buf[0] * 16, 3 * 780)),
                        'cells': [o.dsw(WALLCELLS + 2 * i) for i in range(8)],
                        'pics': [o.record(o.ds(SLOTS + 4 * s)) for s in range(5)], 'log': o.take_log()})
        out.append({'disk': disk, 'calls': run})
    return out


def main(argv):
    if len(argv) < 3:
        print(__doc__)
        return 2
    res = {'blocks': run_blocks(argv[1]), 'tiles': run_tiles(argv[1]), 'walls': run_walls(argv[1])}
    with open(argv[2], 'w') as f:
        json.dump(res, f, indent=0, sort_keys=True)
    print('blocks', len(res['blocks']), 'tiles', len(res['tiles']),
          'wall calls', sum(len(d['calls']) for d in res['walls']),
          'fatal', sum(1 for g in ('blocks', 'tiles') for r in res[g] if ['fatal'] in r['log'])
          + sum(1 for d in res['walls'] for r in d['calls'] if ['fatal'] in r['log']))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
