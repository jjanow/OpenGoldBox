#!/usr/bin/env python3
"""The area loop with its command routine, step and script switch run by the program itself (por_emu.py, unicorn), for
GoldBox.Core's AreaLoopProgramTests (docs/re/ecl-format.md "Steps, doors and script switches", geo-format.md).

Usage: python3 -I por_arealoop_oracle.py GAMEDIR OUT.json.gz     (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

Each case enters 0x403E as after a Load (DS:49F8 = 1) with made-up area scripts (synthetic ECL blocks whose vectors
SAVE 255 to $6DC9, SAVE 0 to $49E6, NEWECL another script, CALL (taken here as the party's destruction: DS:49FF := 1)
and EXIT), a made-up map, party (1-4 records of por_door_oracle.py's kind), square, facing, clock, Search mode,
the $49FB / $4AB3 / $4AA2 cells and RandSeed. Keys for the command line come through the trapped menu routine
0x2CC8C (letters, arrows and other extended keys); the door menu's answers too (a letter of the line, or Exit). The
loop runs as it is: 0x403E, 0x3EFA, 0x3B19, the command routine 0x17054, the step 0x17438, the forward key 0x16D58,
the move 0x16E06, the overland step 0x16EE3, Bash / Pick / Knock, the seal 0x166CB, the ECL run loop 0x3EB7, the
dispatcher, the script init 0x7689 and the handlers EXIT, SAVE and NEWECL. The run stops at the key read after the
last scripted key (or when the loop ends on DS:49FF). Out: the log (vector runs by script and vector, camp, View,
Cast, member keys, bumps, steps, messages, door lines, the recovery call), and the end state.

Ledger entry. Roots: 0x403E. Trapped (logged / served): O:2CC8C menu, O:196A0 camp menu (scripted flag), O:17CD2
Cast, O:21AED View, O:23819 member key, O:2DCF4 redraw, O:2EEF4 view draw, O:31C34 icon load, O:20D50 recovery,
O:2E55D picture free, O:7814 script load (serves the synthetic block), O:202BB file check, O:3A15 CALL (DS:49FF),
O:2F6FF wall sets, S:3379 interface, S:1307 party list, S:34AB position line, S:36FE overland interface,
S:8BBC sound, S:7DF8 message line, S:41F8 text, S:6BD5 picture free, S:4047 window, S:B1BF / S:B1D4 GetMem / FreeMem.
The overland table is the program's and the door lines its text, so the output goes in tests/fixtures-private.
"""
import gzip
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from por_door_oracle import member  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

AREA_LOOP = 0x403E
O_TRAPS = {0x196A0: 'camp', 0x17CD2: 'cast', 0x21AED: 'view', 0x23819: 'member', 0x2DCF4: 'redraw',
           0x2EEF4: 'viewdraw', 0x31C34: 'icon', 0x20D50: 'recovery', 0x2E55D: 'free', 0x202BB: 'check',
           0x2F6FF: 'wallset'}
O_RET = {0x196A0: 4, 0x17CD2: 0, 0x21AED: 4, 0x23819: 2, 0x2DCF4: 0, 0x2EEF4: 6, 0x31C34: 8, 0x20D50: 2, 0x2E55D: 4,
         0x202BB: 4, 0x2F6FF: 4}
S_TRAPS = {(0xBA, 0x27D9): ('interface', 0), (0xBA, 0x767): ('party', 4), (0xBA, 0x290B): ('posline', 0),
           (0xBA, 0x2B5E): ('overlandui', 0), (0x709, 0xD68): ('message', 6), (0x3F1, 0x2E8): ('text', 14),
           (0x464, 0x2595): ('picfree', 4), (0x3F1, 0x137): ('window', 8)}
SOUND = (0x8AE, 0xDC)
GETMEM, FREEMEM = (0xAF8, 0x23F), (0xAF8, 0x254)
MENU, LOADER, CALL_H, RUN_LOOP = 0x2CC8C, 0x7814, 0x3A15, 0x3EB7
CMD_LO, CMD_HI, STEP_LO, STEP_HI = 0x17054, 0x17438, 0x17438, 0x17772
SCRIPTS = [1, 2, 3, 25, 26]
CLOCK = 0x49C6


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def ptr_bytes(p):
    return struct.pack('<HH', p[1], p[0]) if p else b'\0\0\0\0'


def body(rnd, script):
    """One vector's code: a few actions, then EXIT."""
    code = []
    acts = []
    for _ in range(rnd.choice([0, 0, 1, 1, 2])):
        a = rnd.choice(['cancel', 'cancel', 'newecl', 'newecl', 'kill', 'view0', 'nothing'])
        if a == 'kill' and rnd.random() < 0.6:
            a = 'nothing'
        acts.append(a)
        if a == 'cancel':
            code += [0x09, 0x02, 0xFF, 0x00, 0x01, 0xC9, 0x6D]
        elif a == 'view0':
            code += [0x09, 0x00, 0x00, 0x01, 0xE6, 0x49]
        elif a == 'newecl':
            later = SCRIPTS[SCRIPTS.index(script) + 1:]   # only to a later script: no endless switching
            if not later:
                code += [0x09, 0x00, 0x07, 0x01, 0x00, 0x97]
                continue
            code += [0x20, 0x00, rnd.choice(later)]
            break           # NEWECL ends the run
        elif a == 'kill':
            code += [0x2D, 0x01, 0x34, 0x12]
        else:
            code += [0x09, 0x00, 0x07, 0x01, 0x00, 0x97]   # SAVE #7, [$9700]
    code.append(0x00)
    return code


def block(rnd, script):
    vecs, code = [], []
    for k in range(5):
        vecs.append(0x9914 + len(code))
        b = body(rnd, script)
        if k == 4 and script in (25, 26) and rnd.random() < 0.7:
            b = [0x09, 0x00, 0x00, 0x01, 0xE6, 0x49] + b     # $49E6 := 0: the overland view
        code += b
    out = [0x88, 0x13]
    for v in vecs:
        out += [0x01, 0x01, v & 0xFF, v >> 8]
    return bytes(out + code)


class AreaOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        self.seg_unit = {seg: fo for fo, size, p in e.units for seg in [e.unitseg[p]]}
        self.log = []
        for a, name in O_TRAPS.items():
            e.trap_ovr(a, self._otrap(a, name))
        for (sg, of), (name, n) in S_TRAPS.items():
            e.trap_start(sg, of, self._strap(name, n))
        e.trap_start(*SOUND, self._sound)
        e.trap_start(*GETMEM, self._getmem)
        e.trap_start(*FREEMEM, Emu.ret(6))
        e.trap_ovr(MENU, self._menu)
        e.trap_ovr(LOADER, self._loader)
        e.trap_ovr(CALL_H, self._call)
        e.trap_ovr(RUN_LOOP, self._run)

    # ---- traps ----
    def caller(self):
        ip, cs = struct.unpack('<HH', self.e.rb(self.e.stack(), 4))
        return self.seg_unit.get(cs, -1) + ip

    def _otrap(self, a, name):
        def f(em):
            if name == 'camp':
                o, s = em.arg(0), em.arg(2)
                em.wb(s * 16 + o, [self.camp_flag])
                self.log.append(['camp', self.camp_flag])
            elif name == 'member':
                self.log.append(['member', em.arg(0) & 0xFF])
            elif name in ('cast', 'view', 'recovery'):
                self.log.append([name])
            elif name == 'wallset':
                self.log.append(['wallset', em.arg(2) & 0xFF, em.arg(0) & 0xFF])
            em.pop_ret(O_RET[a])
        return f

    def _strap(self, name, n):
        def f(em):
            if name == 'message':
                self.log.append(['message', em.arg(0) & 0xFF])
            em.pop_ret(n)
        return f

    def _sound(self, em):
        v = em.arg(0)
        self.log.append(['sound', 'bump' if v == em.dsw(0x2622) else 'step' if v == em.dsw(0x2628) else v])
        em.pop_ret(2)

    def _getmem(self, em):
        seg, off = em.alloc(em.arg(0))
        em.uc.reg_write(UC_X86_REG_DX, seg)
        em.pop_ret(2, off)

    def _menu(self, em):
        e = em
        c = self.caller()
        flag = (e.arg(2), e.arg(0))
        so, ss = e.arg(14), e.arg(16)
        text = e.rb(ss * 16 + so, 256)
        text = text[1:1 + text[0]].decode('latin-1')
        if CMD_LO <= c < CMD_HI:
            if not self.keys:
                self.log.append(['end'])
                self.stopped = True
                e.uc.emu_stop()
                return
            ext, key = self.keys.pop(0)
            self.log.append(['key', ext, key])
            e.wb(flag[0] * 16 + flag[1], [ext])
            e.pop_ret(0x12, key)
        else:
            letters = [w[0] for w in text.split() if w]
            pick = self.door_answer(letters)
            self.log.append(['door', ''.join(letters), pick])
            e.wb(flag[0] * 16 + flag[1], [0])
            e.pop_ret(0x12, ord(pick))

    def door_answer(self, letters):
        r = self.rnd.random()
        if r < 0.15 or not letters:
            return 'E'
        return self.rnd.choice(letters)

    def _loader(self, em):
        s = em.arg(0) & 0xFF
        self.log.append(['load', s])
        z = self.zone(0x49DE)
        em.wb(z, bytes(0x1E00))
        em.wb(z, self.blocks[s][2:])
        em.set_dsb(0x557C, 0)
        em.pop_ret(2)

    def _run(self, em):
        # observed only (the run loop runs): the vector by its PC among DS:49E3 (0), 49E5 (1), 49E7 (2), 49E9 (3), 49EB (4)
        pc = em.arg(0)
        vec = [em.dsw(0x49E3 + 2 * k) for k in range(5)]
        self.log.append(['run', em.dsb(0x84DC), vec.index(pc) if pc in vec else -1, em.dsb(0x49FF)])

    def _call(self, em):
        em.set_dsb(0x49FF, 1)
        em.set_dsw(0x49ED, em.dsw(0x49ED) + 4)
        self.log.append(['kill'])
        em.pop_ret(0)

    # ---- memory ----
    def zone(self, ptr):
        o, s = struct.unpack('<HH', self.e.rb(self.e.ds(ptr), 4))
        return s * 16 + o

    def cell_off(self, a):
        if 0x4900 <= a < 0x4D00:
            return self.zone(0x49D2) + 2 * (a - 0x4900)
        if 0x6B00 <= a < 0x6F00:
            return self.zone(0x49D6) + 2 * (a - 0x6B00)
        if 0x9700 <= a < 0x9900:
            return self.zone(0x49DA) + 2 * (a - 0x9700)
        raise KeyError(hex(a))

    def cell(self, a):
        return struct.unpack('<H', self.e.rb(self.cell_off(a), 2))[0]

    def set_cell(self, a, v):
        self.e.wb(self.cell_off(a), struct.pack('<H', v & 0xFFFF))


def run_case(x, rnd, wild, columns):
    e = x.e
    e.reset_heap()
    for ptr, size in ((0x49D2, 0x800), (0x49D6, 0x800), (0x49DA, 0x400), (0x49DE, 0x1E00)):
        e.set_dsptr(ptr, e.alloc(size))
    mp = e.alloc(0x400)
    e.set_dsptr(0x6A5C, mp)
    planes = bytearray(0x400)
    for i in range(256):
        planes[i] = rnd.choice([0, 0, 0, rnd.randrange(256), rnd.randrange(16) << 4, rnd.randrange(16)])
        planes[256 + i] = rnd.choice([0, 0, 0, rnd.randrange(256), rnd.randrange(16) << 4, rnd.randrange(16)])
        planes[512 + i] = rnd.choice([0, 0, rnd.randrange(256)])
        planes[768 + i] = rnd.choice([0xAA, 0xFF, 0xAA, 0xFF, 0x55, 0, rnd.randrange(256), rnd.randrange(256)])
    e.wb(mp[0] * 16 + mp[1], bytes(planes))
    # party
    n = rnd.randrange(1, 5)
    recs = [bytearray(member(rnd)) for _ in range(n)]
    ptrs = [e.alloc(0x11D) for _ in range(n)]
    for i, (p, r) in enumerate(zip(ptrs, recs)):
        r[0x104:0x108] = ptr_bytes(ptrs[i + 1] if i + 1 < n else None)
        r[0x7F:0x83] = bytes(4)        # no effects (the clock's effect timeout walks them)
        r[0xC8:0xCC] = bytes(4)        # no items
        e.wb(p[0] * 16 + p[1], bytes(r))
    e.set_dsptr(0x5D96, ptrs[0])
    cur = rnd.randrange(n)
    e.set_dsptr(0x5D92, ptrs[cur])
    e.set_dsptr(0x4436, ptrs[cur])
    e.set_dsptr(0x6F70, (0, 0))
    e.wb(e.ds(0x471E), bytes(72))
    x.blocks = {s: block(rnd, s) for s in SCRIPTS}
    start = rnd.choice(SCRIPTS)
    z = x.zone(0x49DE)
    e.wb(z, x.blocks[start][2:])
    overland = start in (25, 26) and rnd.random() < 0.6
    # cells
    for a in range(0x4900, 0x4D00):
        x.set_cell(a, 0)
    x.set_cell(0x49F2, start)
    e.set_dsb(0x84DC, start)
    clock = [rnd.randrange(10), rnd.randrange(10), rnd.randrange(6), rnd.randrange(24), rnd.randrange(30),
             rnd.randrange(12), rnd.randrange(300)]
    for i, v in enumerate(clock):
        x.set_cell(CLOCK + i, v)
    cells = {0x6DCA: rnd.choice([0, 0, 1, 2]), 0x49FB: rnd.choice([0, 0, 0, 1]), 0x4AB3: rnd.choice([0, 0xFE]),
             0x4AA2: rnd.choice([0, 0, 1]), 0x6DC9: 0, 0x6DD5: 0}
    if overland:
        cells[0x49C3] = rnd.randrange(16)
        cells[0x49C4] = rnd.randrange(36)
    for a, v in cells.items():
        x.set_cell(a, v)
    px, py, facing = rnd.randrange(16), rnd.randrange(16), rnd.choice([0, 2, 4, 6])
    e.set_dsb(0x6AAD, px)
    e.set_dsb(0x6AAE, py)
    e.set_dsb(0x6AAF, facing)
    wall = (planes[py * 16 + px] >> 4 if facing == 0 else planes[py * 16 + px] & 15 if facing == 2 else
            planes[256 + py * 16 + px] >> 4 if facing == 4 else planes[256 + py * 16 + px] & 15)
    e.set_dsb(0x6AB0, wall)
    e.set_dsb(0x6AB1, planes[512 + py * 16 + px])
    e.wb(e.ds(0x6DDE), bytes([1, 1, 1]))
    # the area map shown only where it is allowed: the trapped redraw 0x2DCF4 would switch it off where $49FB != 0
    e.set_dsb(0x6AAC, rnd.choice([0, 0, 1]) if cells[0x49FB] == 0 else 0)
    mode = rnd.choice([2, 3, 4]) if overland else 1
    e.set_dsb(0x49FA, mode)
    e.set_dsb(0x49F9, mode)
    e.set_dsb(0x49F8, 1)
    for b in (0x49FF, 0x442E, 0x442F, 0x84E2, 0x4430, 0x84E4):
        e.set_dsb(b, 0)
    seed = rnd.randrange(1 << 32)
    e.set_randseed(seed)
    # keys
    keys = []
    for _ in range(rnd.randrange(1, 12)):
        r = rnd.random()
        if r < 0.45:
            keys.append([1, rnd.choice([0x48, 0x48, 0x48, 0x4B, 0x4D, 0x50])])
        elif r < 0.5:
            keys.append([1, rnd.choice([0x47, 0x4F, 0x49, 0x3B])])
        else:
            keys.append([0, ord(rnd.choice('AAASSLLEECVXH'))])
    x.keys = [list(k) for k in keys]
    x.rnd = rnd
    x.camp_flag = rnd.choice([0, 1])
    x.log = []
    x.stopped = False
    case = {'planes': bytes(planes).hex(), 'records': [bytes(r).hex() for r in recs], 'current': cur,
            'blocks': {str(s): b.hex() for s, b in x.blocks.items()}, 'start': start, 'clock': clock,
            'cells': {'%04X' % a: v for a, v in cells.items()}, 'x': px, 'y': py, 'facing': facing, 'wall': wall,
            'event': planes[512 + py * 16 + px], 'areaMap': e.dsb(0x6AAC), 'mode': mode, 'seed': seed, 'keys': keys,
            'camp': x.camp_flag}
    ended = True
    try:
        e.call(AREA_LOOP, limit=20_000_000)
    except RuntimeError:
        if not x.stopped:
            raise
        ended = False
    after = {'%04X' % a: x.cell(a) for a in (0x6DCA, 0x6DC9, 0x6DD5, 0x49F0, 0x49F1, 0x49F2, 0x49E6, 0x49C3,
                                             0x49C4, 0x49FB)}
    recs_after = [e.rb(p[0] * 16 + p[1], 0x11D).hex() for p in ptrs]
    case.update(log=x.log, ended=ended, after=after, script=e.dsb(0x84DC), modeAfter=e.dsb(0x49FA),
                prevModeAfter=e.dsb(0x49F9), xAfter=e.dsb(0x6AAD), yAfter=e.dsb(0x6AAE), facingAfter=e.dsb(0x6AAF),
                wallAfter=e.dsb(0x6AB0), eventAfter=e.dsb(0x6AB1), areaMapAfter=e.dsb(0x6AAC),
                flagsAfter=list(e.rb(e.ds(0x6DDE), 3)), clockAfter=[x.cell(CLOCK + i) for i in range(7)],
                barrierAfter=e.rb(mp[0] * 16 + mp[1] + 768, 256).hex(), seedAfter=e.randseed(),
                recordsAfter=recs_after, dead=e.dsb(0x49FF))
    return case


def main():
    if len(sys.argv) != 3:
        print(__doc__)
        return 2
    gamedir, out = sys.argv[1], sys.argv[2]
    x = AreaOracle(gamedir)
    e = x.e
    rnd = random.Random(20261128)
    wild = e.rb(e.ds(0x3648), 44 * 36)
    columns = [e.dsb(0x3C76 + m) for m in range(8)]
    cases = [run_case(x, rnd, wild, columns) for _ in range(int(os.environ.get('CASES', '500')))]
    with gzip.open(out, 'wt') as f:
        json.dump({'source': 'GAME.OVR v1.3 0x403E under unicorn (tools/scripts/por_arealoop_oracle.py)',
                   'wild': wild.hex(), 'columns': columns, 'cases': cases}, f)
    print('%d cases' % len(cases))
    return 0


if __name__ == '__main__':
    sys.exit(main())
