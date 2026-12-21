#!/usr/bin/env python3
"""Champions of Krynn v1.2: the ECL VM core of tpov_004e run by the program itself (por_emu.py, unicorn) on made-up
states, for CokEclVmProgramTests (docs/re/cok-ecl.md section 2).

Usage: python3 -P cok_ecl_vm_oracle.py GAMEDIR OUT.json   (GAMEDIR: the CoK v1.2 files; unicorn 2.x is in the user
site-packages here, so -P rather than -I)

Routines (GAME.OVR offset = 0x8A41 + the tpov_004e offset):
  classify  :0718 region class of an address (0 $4B00, 1 $7C00, 2 $7A00, 3 script, 4 special)
  read      :0fca the reader on regions 0, 2, 3 and the defined special addresses (region 1 is cok_view_oracle.py's)
  write     :0e06 the writer: the stored cell and the program bytes it sets (DS:8852 sky, DS:4B49 / 4B4A game mode,
            DS:8834 / 8836 / 8838, DS:8850 position redraw, DS:6D85-6D87 position, DS:72D0 / 72D1 colours, DS:884F)
  fetch     :0168 the operand value fetch (types 0, 1, 2, 3, 0x81) after the loader :0032(1) read the operand from
            the script (so :06cc and the loader's type-0x81 text read :14fc run too)
  text      :14fc a type-0x81 text read from regions 0, 2 and 3
  skip      :1e74 the IF-false skip of one instruction: its operand loader :0032 with packed texts (:1354, :06f0);
            the new PC and the decoded text slots DS:7330 + slot * 0x100
  gosub     :1b63 GOSUB push (System GetMem START 0000:a69f trapped to a private arena): saved PC and new PC
  compare   the COMPARE handler tpov_003e:011d (GAME.OVR 0x96C + 0x11D): two operands, then the number compare
            :1afd or (either operand a text) the string compare :1a27; the flags DS:72E0-72E5
  init      :01e8 script init: the vectors, PC and the cells / program bytes it sets, with DS:4B52 (a save loading)
            0 or 1
  savetext  :1138 SAVE of a text (addr, Pascal string): the region array by class, or the name at $7C00
  view      :04a9 the view distance (COMBAT's cap on $7EC1), the wall reader tpov_010b:06a2 trapped
  speed     :1f8b fastest and slowest movement over the list at DS:609A (ENCMENU's PartySpeed)
  step      :1bed CALL $C01E one square forward (the map readers tpov_010b:0034 / :002a trapped), x, y and DS:8850

Region arrays: words at DS:4B28 (0x400 cells), DS:4B2C (0x400), DS:4B30 (0x200); script bytes at DS:4B34 (0x1E00);
PC DS:4B43. Cases that leave a value undefined (special reads with no case, type 0 or 0x80 fetches with a stale high
byte) are not made. The seed is fixed. Nothing from the game is stored: the states are random and the output is the
program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

BASE = 0x8A41
CLASSIFY, FETCH, LOADER, READER, WRITER = (BASE + o for o in (0x718, 0x168, 0x32, 0xFCA, 0xE06))
TEXT, SKIP, GOSUB, INIT = (BASE + o for o in (0x14FC, 0x1E74, 0x1B63, 0x1E8))
COMPARE = 0x96C + 0x11D
SAVETEXT = BASE + 0x1138
PC = 0x4B43
TYPES, LO, HI = 0x736D, 0x73ED, 0x73AD
SIZES = {0x4B28: 0x800, 0x4B2C: 0x800, 0x4B30: 0x400, 0x4B34: 0x1E00}
BYTES = ['8852', '4B49', '4B4A', '8850', '6D85', '6D86', '6D87', '6D88', '6D89', '72D0', '72D1', '884F', '72EB']
WORDS = ['8834', '8836', '8838', '4B39', '4B3B', '4B3D', '4B3F', '4B41', '4B43']
SPECIAL_READS = [0xB1, 0xFB, 0xFC, 0x33D, 0xC04B, 0xC04C, 0xC04D, 0xC04E, 0xC04F]
SPECIAL_WRITES = [0x3DE, 0xB8, 0xB9, 0xFB, 0xFC, 0xB1, 0xC04B, 0xC04C, 0xC04D, 0xC059, 0xC05F, 0xD022, 0x1234,
                  0xBF67, 0xBF68, 0xC04A, 0xC04E, 0xC050]


def getmem(e):
    seg, off = e.alloc(e.arg(0))
    e.uc.reg_write(UC_X86_REG_DX, seg)
    e.pop_ret(2, off)


class Vm:
    def __init__(self, game):
        self.e = e = Emu(open(os.path.join(game, 'START.EXE'), 'rb').read(),
                         open(os.path.join(game, 'GAME.OVR'), 'rb').read())
        e.trap_start(0, 0xA69F, getmem)

    def setup(self):
        e = self.e
        e.reset_heap()
        self.buf = {}
        for p, n in SIZES.items():
            seg, off = e.alloc(n)
            e.wb(seg * 16 + off, bytes(n))
            e.set_dsptr(p, (seg, off))
            self.buf[p] = seg * 16 + off
        for k in BYTES:
            e.set_dsb(int(k, 16), 0)
        for k in WORDS:
            e.set_dsw(int(k, 16), 0)
        for a in (0x72D8, 0x72DA, 0x72DC, 0x72DE):
            e.set_dsw(a, 0)

    def lin(self, a):
        """Linear address of the cell for VM address a (regions 0, 2, 3)."""
        if 0x4B00 <= a <= 0x4EFF:
            return self.buf[0x4B28] + (a - 0x4B00) * 2, 2
        if 0x7A00 <= a <= 0x7BFF:
            return self.buf[0x4B30] + (a - 0x7A00) * 2, 2
        if 0x8000 <= a <= 0x9DFF:
            return self.buf[0x4B34] + a - 0x8000, 1
        return None, 0

    def store(self, a, v):
        at, n = self.lin(a)
        self.e.wb(at, struct.pack('<H', v) if n == 2 else bytes([v & 0xFF]))

    def cell(self, a):
        at, n = self.lin(a)
        b = self.e.rb(at, n)
        return b[0] | (b[1] << 8 if n == 2 else 0)

    def prog(self):
        e = self.e
        out = {k: e.dsb(int(k, 16)) for k in BYTES}
        out.update({k: e.dsw(int(k, 16)) for k in WORDS})
        return out

    def position(self, st):
        e = self.e
        for k, a in (('x', 0x6D85), ('y', 0x6D86), ('facing', 0x6D87), ('wall', 0x6D88), ('event', 0x6D89)):
            e.set_dsb(a, st[k])
        self.store(0x4BE6, st['viewflag'])
        e.set_dsb(0x4B49, st['mode'])
        e.set_dsb(0x4B4A, st['prev'])

    def strings(self, n):
        out = []
        for s in range(1, n + 1):
            b = self.e.rb(self.e.ds(0x7330 + s * 0x100), 0x100)
            out.append(b[1:1 + b[0]].hex())
        return out


def addr(rng):
    r = rng.random()
    if r < 0.3:
        return rng.choice([0x4B00, 0x4EFF, 0x4BE6, 0x4BEA, 0x4BFD, 0x4BFE, rng.randrange(0x4B00, 0x4F00)])
    if r < 0.45:
        return rng.choice([0x7A00, 0x7BFF, rng.randrange(0x7A00, 0x7C00)])
    if r < 0.6:
        return rng.choice([0x8000, 0x9DFF, rng.randrange(0x8000, 0x9E00)])
    return None


def state(rng):
    return dict(x=rng.randrange(256), y=rng.randrange(256), facing=rng.choice([0, 2, 4, 6]), wall=rng.randrange(256),
                event=rng.randrange(256), viewflag=rng.choice([0, 0, 1, 2, 0x100]), mode=rng.choice([0, 3, 4, 7]),
                prev=rng.choice([0, 3, 4, 9]))


def main(game, out):
    vm = Vm(game)
    e = vm.e
    rng = random.Random(221001)
    res = {'program': 'CoK v1.2 GAME.OVR', 'base': BASE}

    # classify
    pts = [0, 0xB1, 0x4AFF, 0x4B00, 0x4EFF, 0x4F00, 0x79FF, 0x7A00, 0x7BFF, 0x7C00, 0x7FFF, 0x8000, 0x9DFF, 0x9E00,
           0xC04B, 0xFFFF] + [rng.randrange(0x10000) for _ in range(80)]
    vm.setup()
    res['classify'] = [[a, e.call(CLASSIFY, [a])[0] & 0xFF] for a in pts]

    # read
    reads = []
    for i in range(300):
        a = addr(rng) if i % 4 else rng.choice(SPECIAL_READS)
        if a is None:
            a = rng.choice(SPECIAL_READS)
        st = state(rng)
        vm.setup()
        v = rng.randrange(0x10000) if rng.random() < 0.7 else rng.choice([0, 1, 0xFF, 0x100, 0x8000])
        if a != 0x4BE6 and vm.lin(a)[0] is not None:
            vm.store(a, v)
        vm.position(st)
        if a == 0x4BE6:
            v = st['viewflag']
        reads.append(dict(addr=a, cell=v, state=st, value=e.call(READER, [a])[0]))
    res['read'] = reads

    # write
    writes = []
    for i in range(400):
        a = addr(rng)
        if a is None or i % 3 == 0:
            a = rng.choice(SPECIAL_WRITES)
        if i < 40:
            a = 0x4BE6
        v = rng.choice([0, 1, 2, 3, 4, 5, 7, 0xFF, 0x100, 0x1234, 0xFFFF, rng.randrange(0x10000)])
        st = state(rng)
        vm.setup()
        vm.position(st)
        e.call(WRITER, [a, v])
        w = dict(addr=a, value=v, state=st, prog=vm.prog())
        if vm.lin(a)[0] is not None:
            w['cell'] = vm.cell(a)
        writes.append(w)
    res['write'] = writes

    # fetch: an operand at $8100 loaded by :0032(1), then :0168(1)
    fetch = []
    for i in range(300):
        t = rng.choice([0, 1, 2, 3, 0x81])
        st = state(rng)
        vm.setup()
        vm.position(st)
        a = addr(rng) if t in (1, 3) else rng.randrange(0x10000)
        if a is None:
            a = rng.choice(SPECIAL_READS)
        cell = None
        if t in (1, 3) and a != 0x4BE6 and vm.lin(a)[0] is not None:
            cell = rng.randrange(0x10000)
            vm.store(a, cell)
        if t == 0x81:
            a = rng.choice([0x4B20, 0x7A10, 0x8200])
            cell = [rng.randrange(0x21, 0x7F) for _ in range(rng.randrange(0, 6))] + [0]
            for j, c in enumerate(cell):
                vm.store(a + j, c | (rng.choice([0, 0x100]) if c else 0))
            cell = [vm.cell(a + j) for j in range(len(cell))]
        if t == 0:
            a &= 0xFF
        code = bytes([0x99, t, a & 0xFF, a >> 8])
        e.wb(vm.buf[0x4B34] + 0x100, code)
        e.set_dsw(PC, 0x8100)
        e.call(LOADER, [1])
        value = e.call(FETCH, [1])[0]
        f = dict(type=t, operand=a, cell=cell, state=st, value=value, pc=e.dsw(PC))
        if t == 0x81:
            f['text'] = vm.strings(1)[0]
        fetch.append(f)
    res['fetch'] = fetch

    # skip
    skips = []
    for i in range(500):
        op = i % 0x48 if i < 0x48 * 3 else rng.randrange(256)
        vm.setup()
        b = bytearray([op])
        for _ in range(16):
            t = rng.choice([0, 1, 2, 3, 0x80, 0x80, 0x81])
            if t == 0x80:
                n = rng.choice([0, 1, 2, 3, 4, 5, 7, 9])
                b += bytes([t, n]) + bytes(rng.randrange(256) for _ in range(n))
            elif t in (1, 2, 3, 0x81):
                lo = rng.randrange(256)
                b += bytes([t, lo, rng.choice([0x4B, 0x7A, 0x80])])
            else:
                b += bytes([t, rng.randrange(256)])
        e.wb(vm.buf[0x4B34] + 0x200, bytes(b))
        e.set_dsw(PC, 0x8200)
        e.call(SKIP, [])
        skips.append(dict(code=bytes(b).hex(), pc=e.dsw(PC) - 0x8200, texts=vm.strings(16)))
    res['skip'] = skips

    # text :14fc (address, slot)
    texts = []
    for i in range(120):
        vm.setup()
        a = rng.choice([0x4B00, 0x4C80, 0x4EF0, 0x7A00, 0x7B80, 0x8000, 0x9000, 0x9DF8])
        n = rng.randrange(0, 12)
        cells = []
        for j in range(n + 1):
            c = rng.randrange(0x20, 0x7F) if j < n else 0
            v = c | (rng.choice([0, 0, 0x100, 0x4100]) if a < 0x8000 else 0)
            if a + j > (0x4EFF if a < 0x7A00 else 0x7BFF if a < 0x8000 else 0x9DFF):
                break
            vm.store(a + j, v)
            cells.append(vm.cell(a + j))
        e.call(TEXT, [3, a])
        texts.append(dict(addr=a, cells=cells, text=vm.strings(3)[2]))
    res['text'] = texts

    # gosub :1b63(1) after the loader read a GOSUB operand
    gos = []
    for i in range(60):
        vm.setup()
        t = rng.choice([1, 2, 3, 0x81])
        lo, hi = rng.randrange(256), rng.choice([0x80, 0x81, 0x9D, 0x4B, rng.randrange(256)])
        e.wb(vm.buf[0x4B34] + 0x300, bytes([0x02, t, lo, hi]))
        e.set_dsw(PC, 0x8300)
        e.call(LOADER, [1])
        before = e.dsw(PC)
        e.call(GOSUB, [1])
        seg, off = e.dsw(0x72DA), e.dsw(0x72D8)
        saved = struct.unpack('<H', e.rb(seg * 16 + off, 2))[0]
        gos.append(dict(type=t, lo=lo, hi=hi, before=before, saved=saved, pc=e.dsw(PC)))
    res['gosub'] = gos

    # compare: the COMPARE handler (numbers through :1afd, texts through :1a27)
    cmps = []
    for i in range(240):
        vm.setup()
        kind = i % 3  # 0 numbers, 1 texts, 2 equal / prefix texts
        b = bytearray([0x0F])
        if kind == 0:
            vals = []
            for _ in range(2):
                t = rng.choice([1, 2, 2, 3])
                v = rng.choice([0, 1, 0x7FFF, 0x8000, 0xFFFF, rng.randrange(0x10000), rng.randrange(8)])
                if t in (1, 3):
                    a = rng.choice([rng.randrange(0x4B00, 0x4F00), rng.randrange(0x7A00, 0x7C00)])
                    vm.store(a, v)
                    v = a
                vals.append(v)
                b += bytes([t, v & 0xFF, v >> 8])
            if rng.random() < 0.25:
                b[4:7] = b[1:4]
        else:
            n1 = rng.choice([0, 1, 2, 3, 4, 6])
            x1 = bytes(rng.randrange(256) for _ in range(n1))
            if kind == 2:
                n2 = rng.choice([n1, n1, max(0, n1 - rng.randrange(1, 3))])
                x2 = x1[:n2]
                if rng.random() < 0.5:
                    x1, x2 = x2, x1
            else:
                x2 = bytes(rng.randrange(256) for _ in range(rng.choice([0, 1, 2, 3, 4, 6])))
            b += bytes([0x80, len(x1)]) + x1 + bytes([0x80, len(x2)]) + x2
        e.wb(vm.buf[0x4B34] + 0x400, bytes(b))
        e.set_dsw(PC, 0x8400)
        for k in range(6):
            e.set_dsb(0x72E0 + k, rng.randrange(2))
        e.call(COMPARE, [])
        cmps.append(dict(code=bytes(b).hex(), cells={'%04X' % a: vm.cell(a) for a in
                                                       [int.from_bytes(b[2:4], 'little'), int.from_bytes(b[5:7], 'little')]
                                                       if kind == 0 and vm.lin(a)[0] is not None},
                         flags=[e.dsb(0x72E0 + k) for k in range(6)], pc=e.dsw(PC) - 0x8400))
    res['compare'] = cmps

    # init :01e8
    inits = []
    for i in range(16):
        vm.setup()
        script = bytearray(rng.randrange(256) for _ in range(0x40))
        for k in range(5):  # vector k: one ignored byte, then a type 1-3 operand
            script[k * 4 + 1] = rng.choice([1, 2, 3])
        e.wb(vm.buf[0x4B34], bytes(script))
        cells = {}
        for a in [0x7EE1, 0x7ED2, 0x7ED3, 0x4BE5, 0x4BE6, 0x4C00, 0x4C1F, 0x4C20, 0x7F79, 0x7F82, 0x7F83, 0x4BFF]:
            v = rng.randrange(1, 0x10000)
            if a >= 0x7C00:
                at = vm.buf[0x4B2C] + (a - 0x7C00) * 2
                e.wb(at, struct.pack('<H', v))
            else:
                vm.store(a, v)
            cells['%04X' % a] = v
        loading = i % 2
        e.set_dsb(0x4B52, loading)
        e.call(INIT, [])
        after = {}
        for a in cells:
            x = int(a, 16)
            after[a] = (struct.unpack('<H', e.rb(vm.buf[0x4B2C] + (x - 0x7C00) * 2, 2))[0] if x >= 0x7C00
                        else vm.cell(x))
        inits.append(dict(script=bytes(script).hex(), loading=loading, before=cells, after=after, prog=vm.prog()))
    res['init'] = inits

    # step: CALL $C01E, tpov_004e:1bed (one square forward on the 16 x 16 wrap, signed byte compares; then the event
    # byte tpov_010b:0034(x, y) -> DS:6D89, the wall ahead tpov_010b:002a(x, y, facing) -> DS:6D88, DS:8850 := 1).
    # The two map readers are trapped: the part checks they get the new square (and facing), the test compares x, y
    # and the redraw flag. Own seed, so the parts above keep their cases.
    srng = random.Random(221002)
    calls = []

    def ev(em):
        calls.append(('ev', em.arg(2) & 0xFF, em.arg(0) & 0xFF))
        em.pop_ret(4, 0x34)

    def wall(em):
        calls.append(('wall', em.arg(4) & 0xFF, em.arg(2) & 0xFF, em.arg(0) & 0xFF))
        em.pop_ret(6, 0x07)

    e.trap_start(0x10B, 0x34, ev)
    e.trap_start(0x10B, 0x2A, wall)
    steps = []
    for i in range(200):
        vm.setup()
        x = srng.choice([0, 1, 14, 15, srng.randrange(16), srng.randrange(16), srng.randrange(256)])
        y = srng.choice([0, 1, 14, 15, srng.randrange(16), srng.randrange(16), srng.randrange(256)])
        f = srng.choice([0, 2, 4, 6, 0, 2, 4, 6, 1, 3, 5, 7, srng.randrange(256)])
        calls.clear()
        e.set_dsb(0x6D85, x)
        e.set_dsb(0x6D86, y)
        e.set_dsb(0x6D87, f)
        e.set_dsb(0x8850, 0)
        e.call(BASE + 0x1BED, [])
        nx, ny = e.dsb(0x6D85), e.dsb(0x6D86)
        if calls != [('ev', nx, ny), ('wall', nx, ny, f)] or e.dsb(0x6D89) != 0x34 or e.dsb(0x6D88) != 0x07:
            raise RuntimeError('step %d: map readers %r' % (i, calls))
        steps.append(dict(x=x, y=y, facing=f, nx=nx, ny=ny, redraw=e.dsb(0x8850)))
    res['step'] = steps

    # save text: SAVE of a text, tpov_004e:1138(addr, far Pascal string). The class (:0718) picks the array: 0 words
    # at [4B28], 1 words at [4B2C] ($7C00 itself: the current character's name, Pascal copy of at most 15 to [6096]),
    # 2 words at [4B30], 3 bytes at [4B34]; the bytes go to addr, addr+1, ... and a 0 after them; other classes store
    # nothing. Only strings that end inside their region (the program indexes past the array's end otherwise).
    trng = random.Random(221003)
    regions = [(0x4B00, 0x4EFF), (0x7C01, 0x7FFF), (0x7A00, 0x7BFF), (0x8000, 0x9DFF)]

    def region_cell(a):
        if 0x7C00 <= a <= 0x7FFF:
            return struct.unpack('<H', e.rb(vm.buf[0x4B2C] + (a - 0x7C00) * 2, 2))[0]
        return vm.cell(a)

    saves = []
    for i in range(240):
        vm.setup()
        n = trng.choice([0, 0, 1, 2, 5, 15, 16, 20, trng.randrange(40), trng.randrange(256)])
        text = bytes(trng.choice([trng.randrange(0x20, 0x7F), trng.randrange(1, 256)]) for _ in range(n))
        kind = i % 6
        if kind == 5:
            a = trng.choice([0x7C00, 0x7C00, 0xC04B, 0xB1, 0x1234, 0xA000])
        else:
            lo, hi = regions[kind % 4]
            if hi - lo < n:
                n, text = 0, b''
            a = trng.choice([lo, hi - n, trng.randrange(lo, hi - n + 1)])
        name_seg, name_off = e.alloc(0x20)
        e.wb(name_seg * 16 + name_off, bytes([3]) + b'OLD' + bytes(0x1C))
        e.set_dsptr(0x6096, (name_seg, name_off))
        cells = {}
        if 0x7C00 <= a <= 0x7FFF or vm.lin(a)[0] is not None:
            for j in range(n + 1):
                region_cell(a + j)  # inside the region (checked above)
                v = trng.randrange(1, 0x100)
                if 0x7C00 <= a + j <= 0x7FFF:
                    e.wb(vm.buf[0x4B2C] + (a + j - 0x7C00) * 2, struct.pack('<H', v))
                else:
                    vm.store(a + j, v)
        sseg, soff = e.alloc(0x100)
        e.wb(sseg * 16 + soff, bytes([n]) + text)
        e.call(SAVETEXT, [a, sseg, soff])
        if a == 0x7C00:
            nb = e.rb(name_seg * 16 + name_off, 0x10)
            got = dict(name=nb[1:1 + nb[0]].hex())
        elif 0x7C00 < a <= 0x7FFF or vm.lin(a)[0] is not None:
            got = dict(cells=[region_cell(a + j) for j in range(n + 1)])
        else:
            nb = e.rb(name_seg * 16 + name_off, 4)
            if nb != bytes([3]) + b'OLD':
                raise RuntimeError('save text %04X wrote the name' % a)
            got = dict(cells=[])
        saves.append(dict(addr=a, text=text.hex(), **got))
    res['savetext'] = saves

    # view: the view distance tpov_004e:04a9(x, y, facing) (COMBAT's cap on $7EC1). Outdoors ($4BE6 = 0) $7EC1 := 2
    # and AL = 2; else up to two squares ahead while the wall reader tpov_010b:06a2(x, y, facing) answers 0. The reader
    # is trapped (its edge wrap is EncounterRules.WallAt's, checked elsewhere): it answers from a random wall table and
    # the part checks it is asked for on-map squares only (the start square stays 2..13). Own seed (222001).
    vrng = random.Random(222001)
    asked = []
    walls = {}

    def wall6a2(em):
        x, y, f = em.arg(4) & 0xFF, em.arg(2) & 0xFF, em.arg(0) & 0xFF
        asked.append((x, y, f))
        em.pop_ret(6, walls.get((x, y, f), 0))

    e.trap_start(0x10B, 0x2A, wall6a2)  # the call stub 0x10B:0x2A (the step's wall reader, tpov_010b:06a2)
    views = []
    for i in range(240):
        vm.setup()
        x, y = vrng.randrange(2, 14), vrng.randrange(2, 14)
        f = vrng.choice([0, 2, 4, 6])
        flag = vrng.choice([0, 1, 1, 1, vrng.randrange(1, 0x10000)])
        walls = {(wx, wy, wf): vrng.choice([0, 0, 0, vrng.randrange(1, 16)])
                 for wx in range(16) for wy in range(16) for wf in (0, 2, 4, 6)
                 if abs(wx - x) <= 2 and abs(wy - y) <= 2}
        asked.clear()
        vm.store(0x4BE6, flag)
        e.wb(vm.buf[0x4B2C] + (0x7EC1 - 0x7C00) * 2, struct.pack('<H', 0x1234))
        al = e.call(BASE + 0x4A9, [x, y, f])[0] & 0xFF
        dist = struct.unpack('<H', e.rb(vm.buf[0x4B2C] + (0x7EC1 - 0x7C00) * 2, 2))[0]
        if any(not (0 <= a <= 15 and 0 <= b <= 15) for a, b, _ in asked):
            raise RuntimeError('view %d asked off the map: %r' % (i, asked))
        views.append(dict(x=x, y=y, facing=f, viewflag=flag, walls=[[a, b, c, walls.get((a, b, c), 0)] for a, b, c in asked],
                          al=al, distance=dist))
    res['view'] = views

    # speed: tpov_004e:1f8b(var fastest, var slowest) over the list at DS:609A (next far pointer rec 0x17F): movement
    # rec 0x198, doubled with effect 0x27, else halved with 0x2A (the effect finder tpov_00e6:2447 runs, the effect
    # list at rec 0xE3, nodes linked through +5); both start from the first record's raw byte. Own seed (222002).
    prng = random.Random(222002)
    speeds = []
    for i in range(200):
        vm.setup()
        recs = []
        for _ in range(prng.randrange(1, 9)):
            rec = bytearray(0x199)
            rec[0x198] = prng.choice([prng.randrange(256), prng.randrange(0, 16), 0, 255, 128])
            ids = [prng.choice([0x27, 0x2A, prng.randrange(256)]) for _ in range(prng.randrange(0, 4))]
            ptrs = []
            for k in ids:
                seg, off = e.alloc(9)
                e.wb(seg * 16 + off, bytes([k]) + bytes(prng.randrange(256) for _ in range(8)))
                ptrs.append((seg, off))
            for k, (seg, off) in enumerate(ptrs):
                nxt = ptrs[k + 1] if k + 1 < len(ptrs) else (0, 0)
                e.wb(seg * 16 + off + 5, struct.pack('<HH', nxt[1], nxt[0]))
            head = ptrs[0] if ptrs else (0, 0)
            rec[0xE3:0xE7] = struct.pack('<HH', head[1], head[0])
            seg, off = e.alloc(0x199)
            recs.append([seg, off, rec, ids])
        for k, r in enumerate(recs):
            nxt = recs[k + 1][:2] if k + 1 < len(recs) else (0, 0)
            r[2][0x17F:0x183] = struct.pack('<HH', nxt[1], nxt[0])
            e.wb(r[0] * 16 + r[1], r[2])
        e.set_dsptr(0x609A, (recs[0][0], recs[0][1]))
        oseg, ooff = e.alloc(2)
        e.wb(oseg * 16 + ooff, b'\xaa\xaa')
        e.call(BASE + 0x1F8B, [oseg, ooff + 1, oseg, ooff])
        slow, fast = e.rb(oseg * 16 + ooff, 2)
        speeds.append(dict(records=[dict(move=r[2][0x198], effects=r[3]) for r in recs], slowest=slow, fastest=fast))
    res['speed'] = speeds

    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, 'w') as f:
        json.dump(res, f)
    print({k: len(v) for k, v in res.items() if isinstance(v, list)})


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
