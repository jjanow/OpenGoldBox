#!/usr/bin/env python3
"""Pools of Darkness v1.10: run the start-up, reset, view-redraw and party-marker routines under unicorn
(docs/re/pod-explore.md sections 8-10).

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages,
so run with python3 -P -E):
    pod_startup_oracle.py GAMEDIR [N] > startup.json

Routines (GAME.OVR offsets of the units from the ledger):
  start    tpov_0079:01d1: the start values (every drawing, file, mouse and sound routine stubbed and logged; GetMem
           returns fresh zeroed memory; FillChar runs).
  reset    tpov_0079:08a7: the new-game reset after the area loop (tpov_0108:167d stubbed).
  redraw   tpov_010e:0000: the view redraw's choice (tpov_012a:0737, tpov_0111:0b1c / :0baf, root:3b54 logged).
  frame    root:11ce(frame): an animation frame composed into the picture DS:AA59 + 0x1B (root:1160 unpacks a
           delta frame with root:125f and XORs it with the base frame by root:1237; the base frame is moved as it is;
           root:5c00, the FreeMem, logged). Frames: DS:AA35 (far pointers), packed sizes DS:AA1F, base DS:AA31.
  picture  tpov_0040:07db(v): ECL PICTURE (tpov_0111:01f1 / :00a8 / :0b1c / :0baf, tpov_00ff:0000 and root:36b3 logged;
           the view redraw tpov_010e:0000 runs).
  refresh  tpov_0055:16b9: CALL 1 (tpov_012a:06bc / :05b9 return made-up bytes; tpov_00ec:301c logged).
  skip     tpov_0055:1464: the IF skip on each opcode 0-255 (the operand loader tpov_0055:0000(n) logged, else PC + 1).
  text     tpov_0055:0b27(slot 1, n): n packed bytes after DS:880A unpacked into string slot 1 (DS:B16E) with the
           character map tpov_0055:058b.
  members  tpov_00aa:2f7b(scan): the member keys on a list of 1-6 members (DS:9CF2, next at +0x1E3), the current DS:9CEE,
           the mouse's pick DS:C5C4 / C5C5 / DS:9CF6.
  marker   tpov_00ff:0000 and :00cc: the party marker drawn / erased on the overland (root:28f4 grab, root:23f4
           compose, root:2b1b put logged with their arguments in push order).

State per case: the DS variables the routines write (DSVARS) and the global area at DS:87F8 hold random bytes
before the call; the output is their values after it and the logged calls. Nothing from the game is stored: the
states are random, the output is the program's answers.
"""
import hashlib
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu, STACKSEG  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

T00AA = 0x23891
T0079, T010E, T00FF, T012A, T0111, T0108, T0040, T0055, T00EC = (0x19F35, 0x3B877, 0x37F6B, 0x3C671, 0x3B914, 0x39419,
                                                                 0x246, 0x65EB, 0x36EBA - 0x301C)
START, RESET, REDRAW, MARK, UNMARK = T0079 + 0x1D1, T0079 + 0x8A7, T010E, T00FF, T00FF + 0xCC
GLOBAL, SCRIPT, FRAME = 0x400, 0x1E00, 0x1E40

# (DS offset, size) of every variable tpov_0079:01d1 / :08a7 write outside the heap blocks (decompiled s176)
DSVARS = [(a, 1) for a in (
    0x880C, 0x880D, 0x880E, 0x880F, 0x8810, 0x8811, 0x8812, 0x8814, 0x8815, 0x92A6, 0x92AA, 0x92BF, 0x92C0, 0x92C1,
    0x92CA, 0x94D4, 0x94D5, 0x9CFE, 0xA9F2, 0xA9F3, 0xA9F4, 0xA9F5, 0xA9F6, 0xA9F7, 0xAA08, 0xAAC3, 0xAACC, 0xAAD5,
    0xAAD6, 0xAADB, 0xAADE, 0xAAE3, 0xAAE5, 0xAB36, 0xAB37, 0xAB38, 0xAE64, 0xAE7D, 0xAE80, 0xAE86, 0xAE87, 0xAEE7,
    0xAEE9, 0xAEF0, 0xB012, 0xB013, 0xC581, 0xC582, 0xC583, 0xC584, 0xC586, 0xC58A, 0xC58C, 0xC590, 0xC591, 0xC593,
    0xC5C3, 0xC5C5, 0xC612, 0xC613, 0xC614, 0xC615, 0xD924, 0xFB7A)] + [
    (0x880A, 2), (0x9CE6, 4), (0x9CEA, 4), (0x9CEE, 4), (0x9CF2, 4), (0xA7CA, 4), (0xAAD7, 4), (0xA9F8, 4),
    (0xA9FC, 12), (0x9DA8, 12), (0x9DC0, 4), (0x9DC4, 0x130), (0xAA16, 0x1F), (0xAA35, 0x28), (0xAA5D, 0x24),
    (0xAA81, 0x42), (0xC616, 8), (0x884E, 0xA8), (0x88F6, 0x150), (0x8A46, 0x150), (0x8B96, 0x150),
    (0xD92A, 0x21F6)]

# the view's flags the picture, refresh and redraw cases set and read
VIEWVARS = ('ae7e', 'd91e', 'c584', 'c586', 'c588', 'c589', 'c58b', 'c56e', 'c56f', 'aa08', '880f', 'c615', 'a9f6', 'a9f7')

# tpov_0079:01d1's far calls that draw, load, sound or probe the machine: (seg, off) -> (name, argument bytes)
START_STUBS = {
    (0x1C3, 0x1E9D): ('root:3acd', 8), (0x1C3, 0x1F24): ('root:3b54', 8), (0x1C3, 0x19A4): ('root:35d4', 12),
    (0x1C3, 0x352): ('root:1f82', 10), (0x825, 0x161E): ('root:986e', 0), (0x6DD, 0): ('root:6dd0', 0),
    (0x6DD, 0x107): ('root:6ed7', 8), (0x6DD, 0xC9): ('root:6e99', 4), (0x6DD, 0x72): ('root:6e42', 12),
    (0x6DD, 0x30): ('root:6e00', 0), (0x47F, 0x17C): ('root:496c', 0), (0x47F, 0xF64): ('root:5754', 0),
    (0x17E, 0x25): ('tpov_017e:004b', 4), (0x825, 0xA6F): ('root:8cbf', 8), (0x5C3, 0x336): ('root:5f66', 10),
    (0x825, 0x17E7): ('root:9a37', 6), (0x825, 0x18D2): ('root:9b22', 14), (0x825, 0x1868): ('root:9ab8', 4),
    (0xBB, 0x52): ('tpov_00bb:init', 0), (0x7C, 0x25): ('tpov_007c:init', 0)}


def packed_value(b):
    """A variable's bytes as hex; a long one as 'fill:XX:N' when every byte is XX, else its SHA-1 (it only has to
    differ between cases)."""
    if len(b) <= 0x200:
        return b.hex()
    if len(set(b)) == 1:
        return 'fill:%02x:%d' % (b[0], len(b))
    return 'sha1:' + hashlib.sha1(b).hexdigest()


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise ValueError('not PoD v1.10 (DS %#x)' % e.dseg)
        self.calls = []
        for (seg, off), (name, n) in START_STUBS.items():
            e.trap_start(seg, off, self._stub(name, n))
        e.trap_start(0x825, 0x23F, self._getmem)
        # tpov_0079:0024 / :0121 (ITEM0.DAX, ZOUNDS.DAX loads) are near calls inside the unit
        e.trap_ovr(T0079 + 0x24, self._stub('tpov_0079:0024', 0))
        e.trap_ovr(T0079 + 0x121, self._stub('tpov_0079:0121', 0))
        e.trap_ovr(T0108 + 0x167D, self._stub('tpov_0108:167d', 0))
        e.trap_start(0, 0x5C00, self._stub('root:5c00', 6))
        e.trap_ovr(T012A + 0x737, self._stub('tpov_012a:0737', 6))
        e.trap_ovr(T0111 + 0xB1C, self._stub('tpov_0111:0b1c', 2))
        e.trap_ovr(T0111 + 0xBAF, self._stub('tpov_0111:0baf', 0))
        e.trap_ovr(T0111 + 0x1F1, self._stub('tpov_0111:01f1', 8))
        e.trap_ovr(T0111 + 0xA8, self._stub('tpov_0111:00a8', 8))
        e.trap_ovr(T00EC + 0x301C, self._stub('tpov_00ec:301c', 0))
        e.trap_ovr(T012A + 0x6BC, self._stub('tpov_012a:06bc', 4, 0x5E))
        e.trap_ovr(T012A + 0x5B9, self._stub('tpov_012a:05b9', 6, 0x3C))
        e.trap_start(0x1C3, 0x1A83, self._stub('root:36b3', 4))
        for off, name, n in ((0x28F4, 'root:28f4', 8), (0x23F4, 'root:23f4', 16), (0x2B1B, 'root:2b1b', 8)):
            e.trap_start(0, off, self._stub(name, n))

    def _stub(self, name, n, ax=0):
        def f(e):
            # the arguments in push order (the first pushed is the deepest word)
            words = [e.arg(k) for k in range(n - 2, -2, -2)] if n else []
            self.calls.append([name] + words)
            e.pop_ret(n, ax)
        return f

    def _getmem(self, e):
        size = e.arg(0)
        seg, off = e.alloc(size)
        self.calls.append(['GetMem', size])
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(2, off)

    def setup(self, c):
        e = self.e
        e.reset_heap()
        self.calls = []
        rng = random.Random(c['seed'])
        for a, n in DSVARS:
            e.wb(e.ds(a), bytes(rng.randrange(256) for _ in range(n)))
        g = e.alloc(GLOBAL)
        e.wb(g[0] * 16, bytes(rng.randrange(256) for _ in range(GLOBAL)))
        e.set_dsptr(0x87F8, g)
        s = e.alloc(SCRIPT)
        e.wb(s[0] * 16, bytes(rng.randrange(256) for _ in range(SCRIPT)))
        e.set_dsptr(0x87FC, s)
        self.g, self.s = g, s
        # the marker's buffers as distinct made-up pointers, so the log names them: DS:9DB8 (the cell under the
        # marker), DS:9DBC (the composed cell), DS:C5A1 (the cursor picture)
        for a, p in ((0x9DB8, (0x1111, 0x22)), (0x9DBC, (0x3333, 0x44)), (0xC5A1, (0x5555, 0x66))):
            e.set_dsptr(a, p)
        for k, v in c.get('ds', {}).items():
            e.set_dsb(int(k, 16), v)
        for k, v in c.get('g', {}).items():
            e.wb(g[0] * 16 + int(k, 16), [v])

    def run(self, c):
        e = self.e
        self.setup(c)
        if c['routine'] == 'frame':
            return self.frame(c)
        if c['routine'] == 'skip':
            out = []
            e.trap_ovr(T0055, self._stub('tpov_0055:0000', 2))
            for op in range(256):
                self.calls = []
                e.set_dsw(0x880A, 0x8010)
                e.wb(self.s[0] * 16 + 0x10, [op])
                e.call(T0055 + 0x1464)
                out.append([self.calls[0][1] if self.calls else 0, e.dsw(0x880A) - 0x8010, e.dsb(0xB025)])
            e.traps.pop(e.unit_linear(T0055)[0])
            return {'skips': out}
        if c['routine'] == 'text':
            # the run-time library's string routines run for real here (the start-up's stubs are taken off)
            saved = {a: e.traps.pop(a) for a in [sg * 16 + off for sg, off in START_STUBS] if a in e.traps}
            try:
                return self.text(c)
            finally:
                e.traps.update(saved)
        if c['routine'] == 'members':
            return self.members(c)
        if c['routine'] == 'picture':
            e.call(T0040 + 0x7DB, [c['v']])
        elif c['routine'] == 'refresh':
            e.call(T0055 + 0x16B9)
        else:
            e.call({'start': START, 'reset': RESET, 'redraw': REDRAW, 'marker': MARK, 'unmark': UNMARK}[c['routine']])
        r = {'calls': self.calls}
        if c['routine'] in ('start', 'reset'):
            g = e.dsptr(0x87F8)
            s = e.dsptr(0x87FC)
            r['globals'] = e.rb(g[0] * 16 + g[1], GLOBAL).hex()
            sb = e.rb(s[0] * 16 + s[1], SCRIPT)
            r['script_zero'] = not any(sb)
            r['ds'] = {'%04x' % a: packed_value(e.rb(e.ds(a), n)) for a, n in DSVARS}
        else:
            r['ds'] = {k: e.dsb(int(k, 16)) for k in VIEWVARS}
            r['tables'] = [e.rb(e.ds(a), 4).hex() for a in (0x884E, 0x88F6, 0x8A46, 0x8B96)]
        return r

    def text(self, c):
        e = self.e
        packed = bytes.fromhex(c['packed'])
        e.set_dsw(0x880A, 0x8010)
        e.wb(self.s[0] * 16 + 0x11, packed)
        e.wb(e.ds(0xB16E), b'\x05JUNK!')
        e.call(T0055 + 0xB27, [len(packed), 1])
        n = e.dsb(0xB16E)
        return {'text': e.rb(e.ds(0xB16F), n).hex(), 'pc': e.dsw(0x880A) - 0x8010}

    def members(self, c):
        e = self.e
        recs = [e.alloc(0x1FE) for _ in range(c['n'])]
        for i, r in enumerate(recs):
            nxt = recs[i + 1] if i + 1 < len(recs) else (0, 0)
            e.wb(r[0] * 16 + 0x1E3, struct.pack('<HH', nxt[1], nxt[0]))
        e.set_dsptr(0x9CF2, recs[0] if recs else (0, 0))
        e.set_dsptr(0x9CEE, recs[c['cur']] if recs else (0, 0))
        e.set_dsptr(0x9CF6, recs[c['click']] if c['click'] is not None else (0, 0))
        e.set_dsb(0xC5C4, c['mouse'])
        e.set_dsb(0xC5C5, c['pick'])
        e.call(T00AA + 0x2F7B, [c['scan']])
        cur = e.dsptr(0x9CEE)
        return {'cur': recs.index(cur) if cur in recs else -1, 'click_left': e.dsptr(0x9CF6) != (0, 0)}

    def frame(self, c):
        e = self.e
        frames = [bytes.fromhex(f) for f in c['frames']]
        for k, f in enumerate(frames):
            p = e.alloc(len(f))
            e.wb(p[0] * 16, f)
            e.set_dsptr(0xAA35 + 4 * k, p)
            e.set_dsw(0xAA1F + 2 * k, len(f))
        e.set_dsb(0xAA31, c['base'])
        pic = e.alloc(0x1B + FRAME)
        e.set_dsptr(0xAA59, pic)
        e.call((0, 0x11CE), [c['frame']])
        return {'calls': self.calls, 'pixels': e.rb(pic[0] * 16 + 0x1B, FRAME).hex()}


def packed(rng, n):
    """A random run-length stream (root:125f's: c < 0x80 copies c + 1 bytes, else 257 - c of the next byte) that unpacks
    to exactly n bytes."""
    out = bytearray()
    left = n
    while left:
        if rng.random() < 0.5:
            k = min(left, rng.randrange(1, 129))
            out += bytes([k - 1]) + bytes(rng.randrange(256) for _ in range(k))
        else:
            k = min(left, rng.randrange(2, 130))
            if k < 2:
                out += bytes([0, rng.randrange(256)])
            else:
                out += bytes([257 - k, rng.randrange(256)])
        left -= k
    return bytes(out)


def case(rng, routine):
    c = {'routine': routine, 'seed': rng.randrange(1 << 30)}
    if routine == 'redraw':
        c['ds'] = {'8814': rng.choice([0, 0, 0, 1, rng.randrange(256)]), 'ae7e': rng.choice([0, 1, rng.randrange(256)]),
                   '880c': rng.choice([4, 4, 3, 2, 1, rng.randrange(256)]), 'd91e': rng.choice([0, 1, rng.randrange(256)]),
                   'a9f3': rng.randrange(16), 'a9f4': rng.randrange(16), 'a9f5': rng.randrange(8)}
        c['g'] = {'21': rng.choice([0, 1, 1, rng.randrange(256)]), '23': rng.choice([0, 0, 1, rng.randrange(256)]),
                  '39': rng.randrange(256)}
    elif routine in ('picture', 'refresh'):
        c['v'] = rng.choice([0xFF, 0xFF, rng.randrange(0xF0, 0xFF), rng.randrange(0xF0)])
        c['ds'] = {k: rng.choice([0, 0, 1]) for k in ('c584', 'c586', 'c588', 'c589', 'c58b', 'ae7e', 'd91e', 'c56e', 'c56f')}
        c['ds'].update({'8814': rng.choice([0, 0, 0, 1]), '880c': rng.choice([4, 4, 3, 2]), '880d': rng.choice([4, 3, 0]),
                        'aa08': rng.randrange(256), '880f': rng.choice([0, 0x55]), 'c615': 0x77,
                        'a9f3': rng.randrange(16), 'a9f4': rng.randrange(16), 'a9f5': rng.randrange(8)})
        c['g'] = {'21': rng.choice([0, 1]), '23': rng.choice([0, 1]), '39': rng.randrange(5)}
    elif routine in ('marker', 'unmark'):
        c['g'] = {'24': rng.choice([rng.randrange(38), 0, 37, 255]), '25': rng.choice([rng.randrange(15), 0, 14, 255])}
    elif routine == 'frame':
        nf = rng.randrange(2, 5)
        c['base'] = rng.randrange(nf)
        c['frame'] = rng.randrange(nf)
        c['frames'] = [(bytes(rng.randrange(256) for _ in range(FRAME)) if k == c['base'] else packed(rng, FRAME)).hex()
                       for k in range(nf)]
    elif routine == 'members':
        c['n'] = rng.randrange(1, 7)
        c['cur'] = rng.randrange(c['n'])
        c['scan'] = rng.choice([0x48, 0x50, 0x48, 0x50, rng.randrange(256)])
        c['mouse'], c['pick'] = rng.choice([0, 1]), rng.choice([0, 1])
        c['click'] = rng.choice([None, rng.randrange(c['n'])])
    elif routine == 'text':
        n = rng.choice([1, 2, 3, 4, 5, 6, rng.randrange(1, 40), rng.randrange(1, 256)])
        c['packed'] = bytes(rng.choice([0, rng.randrange(256)]) if rng.random() < 0.2 else rng.randrange(256)
                            for _ in range(n)).hex()
    elif routine == 'start':
        c['ds'] = {'c5c4': rng.choice([0, 1]), 'c60c': rng.choice([0, 1]), '8834': rng.choice([0, 1, 2])}
    return c


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 100
    o = Oracle(sys.argv[1])
    rng = random.Random(1761)
    out = []
    for routine, k in (('start', max(n // 5, 4)), ('reset', max(n // 5, 4)), ('redraw', n), ('marker', n // 2), ('unmark', n // 2), ('frame', max(n // 10, 4)),
                       ('picture', n), ('refresh', n // 2), ('skip', 1), ('text', n), ('members', n)):
        for _ in range(k):
            c = case(rng, routine)
            c['result'] = o.run(c)
            out.append(c)
    json.dump({'cases': out}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
