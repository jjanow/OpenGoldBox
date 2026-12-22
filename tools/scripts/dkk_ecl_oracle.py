#!/usr/bin/env python3
"""Death Knights of Krynn v1.10: the script machine run by the program itself (por_emu.py, unicorn), for GoldBox.Core's
DkkEclProgramTests (docs/re/dkk-ecl.md).

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    python3 -P -E dkk_ecl_oracle.py GAMEDIR OUTFILE.json.gz

Each case of "ops" is one instruction at $8000 + n: its opcode goes to DS:C60D and the program's own dispatcher
tpov_002f:2a54 runs it. Units tpov_002f (handlers) and tpov_0041 (operand loader, value fetch, typed reader and writer with the
$7C00 view, texts, IF skip, compares, money and item theft, damage) run for real, and so do the dice tpov_00c5:11e8, the to-hit
and saving throws :0fa9 / :10f8, the damage tpov_00cf:2715, the effect finder :2687, the can-train test :38c7, the unlinking of an
item :1824 and the text, number and Random routines of the run-time library. Every other routine the two units call is trapped
and logged as [unit:offset, words above the return address, last pushed first]; the effect trigger tpov_00c5:055b leaves the
roll alone; menus and inputs answer from the case.

The start state is made up: 1-6 party records (216 bytes + the 220-byte caster part when the class has one), items, effects,
random area cells, position, modes, RandSeed. Stored after the run: the changed cells and state bytes, PC, compare flags, GOSUB stack, position,
the redraw and picture bytes, changed record bytes, item lists, current member, seed.
"loop" is the area loop :2e06 with the script switch :2d28, the run loop :2cd5 and PROGRAM 9's camp call :237e on made-up scripts: the
file loader tpov_0041:0313, the command read tpov_0054:0257, the step :06ec, the camp tpov_0057:3106 and the start menu
tpov_0061:010b are trapped; every dispatched instruction (PC, opcode) and the state at each command read are stored.
"init" is the script init :01c1, "view" the view distance :047d, "step" CALL $C01E's step, "skip" the IF skip for all opcodes.
Nothing from the game's files is stored.
"""
import gzip
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu, SENT_SEG  # noqa: E402
from unicorn import UC_HOOK_CODE  # noqa: E402
from unicorn.x86_const import UC_X86_REG_CS, UC_X86_REG_DX, UC_X86_REG_IP  # noqa: E402

CHAR, CASTER, ITEM, EFF = 0xD8, 0xDC, 0x3F, 9
G, V, T, S = 0x8C2D, 0x8C31, 0x8C35, 0x8C39  # $4B00, $7C00, $7A00, $8000
AREAS = [(0x4B00, 0x400, G), (0x7C00, 0x400, V), (0x7A00, 0x200, T), (0x8000, 0x1E00, S)]
PC, OP, SEED, CUR, HEAD = 0x8C48, 0xC60D, 0x84AC, 0xA2C2, 0xA2C6
BYTES = {'x': 0xC073, 'y': 0xC074, 'facing': 0xC075, 'wall': 0xC076, 'event': 0xC077, 'areaMap': 0xC072,
         'mode': 0x8C4E, 'prev': 0x8C4F, 'covers': 0x8C53, 'leave': 0x8C5A, 'stop': 0x84B4, 'newecl': 0x84B5,
         'picture': 0xDB70, 'sprite': 0xDB72, 'backdrop': 0xDB74, 'position': 0xDB75, 'sky': 0xDB77, 'closeS': 0xDB56,
         'closeP': 0xDB57, 'colour1': 0xC5F6, 'colour2': 0xC5F7, 'bigRedraw': 0xC464, 'undead': 0xDB7D, 'loaded': 0xDB76,
         'count': 0x84BA, 'slot': 0xC611, 'setSprite': 0xC60F, 'setPicture': 0xC610, 'sides': 0xC4CC, 'duel': 0xDB64,
         'filesSince': 0x84B7, 'pieces': 0x84B8, 'files': 0x84B9, 'layout': 0xDB7A, 'disk': 0x98A2, 'fromHall': 0xDB61}
MONEY, TLIST, TEMPLATES, WALLS = 0xBE58, 0xBE64, 0xA2B9, 0xC078


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return open(os.path.join(gamedir, f), 'rb').read()
    raise FileNotFoundError(name)


def lin(p):
    return p[0] * 16 + p[1]


class Oracle:
    # routines trapped with no answer: (unit, offset, argument bytes)
    QUIET = [(0x32, 0x0E), (0x38, 0x7D3), (0x3B, 0x1318), (0x3E, 0x6F3), (0x4B, 0xEC), (0x57, 0x3106), (0x10B, 0xEE),
             (0x92, 0x1717), (0x9A, 0x523), (0xCF, 0x7A5), (0xCF, 0x959), (0xCF, 0xE46), (0xCF, 0x1372), (0xCF, 0x13AE),
             (0xCF, 0x2DB0), (0xCF, 0x2EEA), (0xE5, 0x50B), (0xE2, 0), (0xE9, 0xCB), (0xE9, 0x145D), (0xE9, 0x2156), (0xEF, 0xA6), (0xF2, 0),
             (0xF2, 0xA4), (0xF2, 0x5E7), (0xF2, 0x650), (0xF2, 0x712), (0xF2, 0x7CA), (0xF7, 0xEC5), (0xF7, 0x111B),
             (0x10B, 0x16F)]
    ROOT = [0x10F0, 0x1252, 0x52EB, 0x57AA, 0x5996, 0x59AB, 0x5DC0, 0x5DFD, 0x8854, 0x8878, 0x94CC, 0x51AA]

    # routines without a frame of their own: their argument bytes
    SHORT = {(0xE2, 0): 0, (0xE9, 0x145D): 0, (0xF2, 0): 10, (0xF2, 0x7CA): 0, (0, 0x5996): 0, (0, 0x5DC0): 2, (0, 0x5DFD): 2,
             (0, 0x8854): 0, (0, 0x8878): 0, (0, 0x94CC): 2}

    def __init__(self, gamedir):
        self.e = e = Emu(find(gamedir, 'START.EXE'), find(gamedir, 'GAME.OVR'))
        if e.dseg != 0xBCE:
            raise SystemExit('not Death Knights v1.10 (data segment %#x)' % e.dseg)
        self.unit = {p: fo for fo, _, p in e.units}
        self.size = {p: n for _, n, p in e.units}
        self.log = []
        for u, o in self.QUIET:
            self.ovr(u, o, self.quiet(u, o, self.SHORT.get((u, o)) if (u, o) in self.SHORT else self.nargs(e.O, self.unit[u] + o)))
        for o in self.ROOT:
            e.trap_start(0, o, self.quiet(0, o, self.SHORT[0, o] if (0, o) in self.SHORT else self.nargs(e.S, o)))
        self.ovr(0xE9, 0x2048, self._yesno)
        self.ovr(0xE9, 0x20A3, self._newlist)
        self.ovr(0xE9, 0x1B82, self._vmenu)
        self.ovr(0xE9, 0x0F1B, self._hmenu)
        self.ovr(0xCF, 0x33C9, self._who)
        self.ovr(0x5A, 0x19A2, self._loadrec)
        self.ovr(0xC5, 0x055B, self._trigger)
        self.ovr(0xF7, 0x0513, self._wall)
        self.ovr(0xF7, 0x0616, self._event)
        e.trap_start(0, 0x5717, self._inputnum)
        e.trap_start(0, 0x556D, self._inputstr)
        e.trap_start(0, 0xA2AF, self._getmem)
        e.trap_start(0, 0xA2C4, Emu.ret(6))
        e.trap_start(0, 0x6F3C, Emu.ret(4))
        self.answers = []
        self.steps = None
        at = e.unit_linear(self.unit[0x2F] + 0x2A54)[0]
        e.uc.hook_add(UC_HOOK_CODE, self._dispatched, begin=at, end=at)
        self.ovr(0x41, 0x0313, self._script)
        self.ovr(0x54, 0x0257, self._command)
        self.ovr(0x54, 0x06EC, self._move)
        self.ovr(0x57, 0x3106, self._camp)
        self.ovr(0x61, 0x010B, self._menu)

    def _dispatched(self, uc, addr, size, ud):
        if self.steps is not None:
            self.steps.append([self.e.dsw(PC), self.e.dsb(OP)])

    def _script(self, e):
        k = e.arg(0) & 0xFF
        self.log.append(['script', k, e.dsb(0x98A2)])
        e.wb(self.buf[S], bytes.fromhex(self.case['scripts'][str(k)]).ljust(0x1E00, b'\0'))
        e.pop_ret(2)

    def _command(self, e):
        """The command read: 0x7EC9 := 0 first, L sets bit 1 of $7ECA; when the keys are out the loop is ended by DS:8C5A."""
        e.wb(self.buf[V] + e.dsw(0x842), b'\0')
        self.snapshot()
        if not self.keys:
            e.set_dsb(0x8C5A, 1)
            self.log.append(['out of keys'])
            e.pop_ret(0, 0xFF)
            return
        k = self.keys.pop(0)
        if k == 6:
            a = self.buf[V] + e.dsw(0x844)
            e.wb(a, [e.rb(a)[0] | 2])
        e.pop_ret(0, k)

    def _move(self, e):
        """tpov_0054:06ec's cancel rule with a step east for the walk itself."""
        a = self.buf[V] + e.dsw(0x842)
        cancel, mode = e.rb(a)[0], e.dsb(0x8C4E)
        if mode == 4 and cancel != 0xFF:
            e.set_dsb(0xC073, (e.dsb(0xC073) + 1) & 15)
        elif mode != 3:
            e.wb(a, b'\0')
        e.pop_ret(0)

    def _camp(self, e):
        a = self.camps.pop(0) if self.camps else 0
        self.log.append(['camp', a])
        e.wb(e.arg(2) * 16 + e.arg(0), [a])
        e.pop_ret(4)

    def _menu(self, e):
        self.log.append(['menu'])
        e.set_dsb(0x8C5B, 1 if self.case.get('restart') else 0)
        e.pop_ret(0)

    def snapshot(self):
        o = self.result()
        self.shots.append(dict(steps=self.steps, cells=o['cells'], state=o['state'], flags=o['flags'], current=o['current'],
                               script=self.e.dsb(0xDB6C)))
        self.steps = []

    def loop(self, case):
        self.setup(case)
        e = self.e
        self.keys, self.camps, self.shots, self.steps = list(case['keys']), list(case['camps']), [], []
        e.set_dsb(0x8C57, case['loading'])
        e.set_dsb(0x8C50, case['demo'])
        e.call(self.unit[0x2F] + 0x2E06, limit=2_000_000)
        rest, self.steps = self.steps, None
        e.set_dsb(0x8C57, 0)
        e.set_dsb(0x8C50, 0)
        return dict(case, out=dict(shots=self.shots, rest=rest, log=self.log, members=len(self.result()['party'])))

    def whole(self, case):
        """None for a run that never comes back: a NEWECL in the camp's vector 2 inside PROGRAM 9 puts the old PC into the new script,
        and an opcode without a case leaves PC alone for ever."""
        try:
            return self.loop(case)
        except RuntimeError as x:
            if 'did not return' not in str(x):
                raise
            print('dropped', x, self.steps[-1:])

    @staticmethod
    def nargs(code, at):
        """Argument bytes of the far routine at `at`: its first far return after the epilogue mov sp,bp / pop bp."""
        i = at
        while True:
            i = code.index(b'\x5d', i) + 1
            if code[i - 3:i - 1] != b'\x8b\xe5':
                if code[i - 2] != 0xC9 and code[i - 3:i - 1] != b'\x89\xec':
                    continue
            if code[i] == 0xCB:
                return 0
            if code[i] == 0xCA:
                return struct.unpack_from('<H', code, i + 1)[0]

    def ovr(self, unit, off, fn):
        self.e.trap_ovr(self.unit[unit] + off, fn)

    def quiet(self, u, o, n):
        name = '%x:%04x' % (u, o)

        def f(e):
            self.log.append([name] + [e.arg(k) for k in range(0, n, 2)])
            e.pop_ret(n)
        return f

    def _yesno(self, e):
        a = self.answers.pop(0) & 1
        self.log.append(['yesno', a])
        e.pop_ret(6, e.dsb(0x57C0 if a else 0x57C1))

    def _newlist(self, e):
        n = e.arg(4) & 0xFF
        nodes = [e.alloc(0x2E) for _ in range(n)]
        for i, p in enumerate(nodes):
            q = nodes[i + 1] if i + 1 < n else (0, 0)
            e.wb(lin(p) + 0x2A, struct.pack('<HH', q[1], q[0]))
        h = nodes[0] if nodes else (0, 0)
        e.wb(e.arg(2) * 16 + e.arg(0), struct.pack('<HH', h[1], h[0]))
        self.nodes = nodes
        e.pop_ret(6)

    def _string(self, seg, off):
        b = self.e.rb(seg * 16 + off, 256)
        return b[1:1 + b[0]].hex()

    def _vmenu(self, e):
        n = self.nargs(e.O, self.unit[0xE9] + 0x1B82)
        a = self.answers.pop(0) if self.answers else 0
        e.wb(e.arg(6) * 16 + e.arg(4), struct.pack('<H', a))
        self.log.append(['vmenu', a] + [self._string(*p) for p in self.nodes])
        e.pop_ret(n, 0)

    def _hmenu(self, e):
        n = self.nargs(e.O, self.unit[0xE9] + 0x0F1B)
        a = self.answers.pop(0) if self.answers else 0
        self.log.append(['hmenu', a, self._string(e.arg(6), e.arg(4))])
        ext = self.case.get('extended', 0)
        e.set_dsb(0xC0F8, 1 if ext else 0)  # the first answer of a picks case is an extended key's scan code
        if ext:
            a, self.case = ext, dict(self.case, extended=0)
        e.pop_ret(n, a)

    def _who(self, e):
        n = self.nargs(e.O, self.unit[0xCF] + 0x33C9)
        k = self.answers.pop(0) % len(self.party)
        self.log.append(['who', k, self._string(e.arg(10), e.arg(8))])
        e.set_dsptr(CUR, self.party[k])
        e.pop_ret(n)

    def _loadrec(self, e):
        c = self.case['monster']
        at = e.arg(2) * 16 + e.arg(0)  # pushed: id, flag, record
        self.log.append(['record', e.arg(6) & 0xFF, e.arg(4) & 0xFF])
        e.wb(at, self.build(c))
        e.pop_ret(8)

    def _trigger(self, e):
        self.log.append(['trigger', e.arg(4) & 0xFF])
        e.pop_ret(self.nargs(e.O, self.unit[0xC5] + 0x55B))

    def _wall(self, e):
        k = (e.arg(4) & 0xFF, e.arg(2) & 0xFF, e.arg(0) & 0xFF)
        self.log.append(['wall', *k])
        e.pop_ret(6, self.walls.get(k, self.wall))

    def _event(self, e):
        self.log.append(['event', e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        e.pop_ret(4, 0x34)

    def _inputnum(self, e):
        n = self.nargs(e.S, 0x5717)
        a = self.answers.pop(0) if self.answers else 0
        self.log.append(['num', a])
        e.pop_ret(n, a)

    def _inputstr(self, e):
        n = self.nargs(e.S, 0x556D)
        s = bytes.fromhex(self.case['string'])
        self.log.append(['str'])
        e.wb(e.arg(n + 2) * 16 + e.arg(n), bytes([len(s)]) + s)  # the function result's pointer stays on the stack
        e.pop_ret(n)

    def _getmem(self, e):
        seg, off = e.alloc(e.arg(0))
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(2, off)

    # ---- state
    def chain(self, nodes, size, nxt):
        e = self.e
        ptrs = [e.alloc(size) for _ in nodes]
        for i, (p, h) in enumerate(zip(ptrs, nodes)):
            b = bytearray(bytes.fromhex(h))
            q = ptrs[i + 1] if i + 1 < len(ptrs) else (0, 0)
            struct.pack_into('<HH', b, nxt, q[1], q[0])
            e.wb(lin(p), b)
        return ptrs[0] if ptrs else (0, 0)

    def build(self, m):
        """The 216 bytes with their lists and caster part allocated."""
        e = self.e
        b = bytearray(bytes.fromhex(m['record']))
        rec, caster = b[:CHAR], b[CHAR:]
        if any(rec[0xC2:0xC6]):
            p = e.alloc(CASTER)
            e.wb(lin(p), caster)
            struct.pack_into('<HH', rec, 0xC2, p[1], p[0])
        for at, key, size, nxt in ((0x7D, 'items', ITEM, 0x2A), (0x3A, 'effects', EFF, 5)):
            h = self.chain(m[key], size, nxt)
            struct.pack_into('<HH', rec, at, h[1], h[0])
        return bytes(rec)

    def ptr(self, at):
        o, s = struct.unpack('<HH', self.e.rb(at, 4))
        return s, o

    def nodes_of(self, head, size, nxt):
        out = []
        while head != (0, 0) and len(out) < 200:
            b = bytearray(self.e.rb(lin(head), size))
            n = struct.unpack_from('<HH', b, nxt)
            b[nxt:nxt + 4] = bytes(4)
            out.append(bytes(b).hex())
            head = (n[1], n[0])
        return out

    def dump(self, p):
        rec = bytearray(self.e.rb(lin(p), CHAR))
        c = self.ptr(lin(p) + 0xC2)
        caster = self.e.rb(lin(c), CASTER) if c != (0, 0) else bytes(CASTER)
        items = self.nodes_of(self.ptr(lin(p) + 0x7D), ITEM, 0x2A)
        effects = self.nodes_of(self.ptr(lin(p) + 0x3A), EFF, 5)
        rec[0xC2:0xC6] = bytes([1 if c != (0, 0) else 0, 0, 0, 0])
        for a, n in ((0x3A, 4), (0x7D, 4), (0xB9, 8)):
            rec[a:a + n] = bytes(n)
        return dict(record=(bytes(rec) + caster).hex(), items=items, effects=effects)

    def put(self, a, v):
        for base, n, p in AREAS:
            if base <= a < base + n:
                self.e.wb(self.buf[p] + a - base, [v])
                return
        raise ValueError(hex(a))

    def setup(self, case):
        if 'scripts' in case:
            self.e.set_dsb(0xDB6C, 0x21)  # the running script's id: DkkEclProgramTests starts there too
        e = self.e
        e.reset_heap()
        self.case, self.log = case, []
        self.answers = list(case.get('answers', []))
        self.wall, self.walls = case.get('wall', 0), {}
        self.buf = {}
        for base, n, p in AREAS:
            q = e.alloc(n)
            e.set_dsptr(p, q)
            self.buf[p] = lin(q)
        for a, v in case.get('cells', {}).items():
            self.put(int(a, 16), v)
        code = bytes.fromhex(case.get('code', ''))
        for i, b in enumerate(code):
            self.put(case['at'] + i, b)
        for off in BYTES.values():
            e.set_dsb(off, 0)
        for k, v in case.get('state', {}).items():
            e.set_dsb(BYTES[k], v)
        e.set_dsb(0x8C50, 0)
        e.set_dsb(0xDB78, 0)
        e.set_dsb(0x84B6, 0)
        e.set_dsb(0xDBAA, 0)
        for a in range(0xC5FE, 0xC60D):
            e.set_dsb(a, 0)
        for i, f in enumerate(case.get('flags', [0] * 6)):
            e.set_dsb(0xC606 + i, f)
        head = (0, 0)
        for r in reversed(case.get('gosub', [])):
            p = e.alloc(6)
            e.wb(lin(p), struct.pack('<HHH', r, head[1], head[0]))
            head = p
        e.set_dsptr(0xC5FE, head)
        self.party = [e.alloc(CHAR) for _ in case.get('party', [])]
        for i, m in enumerate(case.get('party', [])):
            b = bytearray(self.build(m))
            q = self.party[i + 1] if i + 1 < len(self.party) else (0, 0)
            struct.pack_into('<HH', b, 0xB9, q[1], q[0])
            e.wb(lin(self.party[i]), b)
        e.set_dsptr(HEAD, self.party[0] if self.party else (0, 0))
        e.set_dsptr(CUR, self.party[case.get('current', 0)] if self.party else (0, 0))
        for i, v in enumerate(case.get('money', [0, 0, 0])):
            e.wb(e.ds(MONEY + 4 * i), struct.pack('<I', v))
        e.set_dsptr(TLIST, self.chain(case.get('treasure', []), ITEM, 0x2A))
        for i in range(8):
            e.set_dsw(WALLS + 2 * i, 0x1111)
        e.set_dsw(PC, case.get('at', 0x8000))
        e.set_dsw(SEED, case.get('seed', 0) & 0xFFFF)
        e.set_dsw(SEED + 2, case.get('seed', 0) >> 16)
        self.before = {p: e.rb(self.buf[p], n) for _, n, p in AREAS}

    def result(self):
        e = self.e
        out = dict(log=self.log, pc=e.dsw(PC), flags=[e.dsb(0xC606 + i) for i in range(6)],
                   state={k: e.dsb(o) for k, o in BYTES.items() if e.dsb(o) != self.case.get('state', {}).get(k, 0)}, seed=e.dsw(SEED) | e.dsw(SEED + 2) << 16)
        cells = {}
        for base, n, p in AREAS:
            now = e.rb(self.buf[p], n)
            cells.update({'%04X' % (base + i): now[i] for i in range(n) if now[i] != self.before[p][i]})
        out['cells'] = cells
        stack, p = [], self.ptr(e.ds(0xC5FE))
        while p != (0, 0) and len(stack) < 40:
            stack.append(struct.unpack('<H', e.rb(lin(p), 2))[0])
            p = self.ptr(lin(p) + 2)
        out['gosub'] = stack
        cur = self.ptr(e.ds(CUR))
        members, p = [], self.ptr(e.ds(HEAD))
        out['current'] = -1
        while p != (0, 0) and len(members) < 80:
            if p == cur:
                out['current'] = len(members)
            members.append(self.dump(p))
            p = self.ptr(lin(p) + 0xB9)
        given = self.case.get('party', [])
        out['party'] = [None if i < len(given) and self.canonical(given[i]) == m else m for i, m in enumerate(members)]
        out['money'] = [struct.unpack('<I', e.rb(e.ds(MONEY + 4 * i), 4))[0] for i in range(3)]
        out['treasure'] = self.nodes_of(self.ptr(e.ds(TLIST)), ITEM, 0x2A)
        if self.case.get('name') == 'NEWECL':
            out['vectors'] = [e.dsw(0x8C3E + 2 * k) for k in range(5)]
        out['walls'] = [e.dsw(WALLS + 2 * i) for i in range(8)]
        return out

    @staticmethod
    def canonical(m):
        b = bytearray(bytes.fromhex(m['record']))
        b[0xC2:0xC6] = bytes([1 if any(b[0xC2:0xC6]) else 0, 0, 0, 0])
        return dict(record=bytes(b).hex(), items=m['items'], effects=m['effects'])

    def run(self, case):
        self.setup(case)
        if case['name'] == 'ADDEP1':
            self.junk()
        self.e.set_dsb(OP, bytes.fromhex(case['code'])[0])
        self.e.call(self.unit[0x2F] + 0x2A54, limit=3_000_000)
        return dict(case, out=self.result())


    def junk(self):
        """ADDEP for the current member tests "in play" through a pointer it has not set: the stack holds 0xEE, so the byte it
        reads is EEEE:EEEE + 200; 1 lets it go on."""
        self.e.wb(0xEEEE * 17 + 200, [1])


# ---- made-up cases

def imm(rng, v=None):
    v = rng.randrange(256) if v is None else v
    return bytes([0, v & 0xFF]) if v < 256 and rng.random() < 0.7 else bytes([2, v & 0xFF, v >> 8 & 0xFF])


VIEW = ([0, 0x312] + list(range(0x10, 0x68)) + list(range(0x72, 0x120)) + [0x2C0, 0x2C1, 0x2CE, 0x33E, 0x382, 0x383])
SPECIAL = [0xB1, 0xFB, 0xFC, 0x33D, 0x35F, 0x3DE, 0xB8, 0xB9, 0xC04B, 0xC04C, 0xC04D, 0xC04E, 0xC04F, 0xC059, 0xC05F, 0x4AFF,
           0x4F00, 0x79FF, 0x9E00, 0xFFFF, 0]


def address(rng, kind=None):
    k = kind or rng.choice('gggttvvvsx')
    return {'g': lambda: rng.choice([0x4BE6, 0x4BE7, 0x4BFD, 0x4BFE, 0x4BEA, rng.randrange(0x4B00, 0x4EE0)]),
            't': lambda: rng.randrange(0x7A00, 0x7BE0), 'v': lambda: 0x7C00 + rng.choice(VIEW),
            's': lambda: rng.randrange(0x9000, 0x9DFE), 'x': lambda: rng.choice(SPECIAL)}[k]()


def mem(rng, a=None):
    a = address(rng) if a is None else a
    return bytes([rng.choice([1, 1, 3]), a & 0xFF, a >> 8])


def value(rng, v=None):
    return mem(rng) if v is None and rng.random() < 0.4 else imm(rng, v)


def text(rng, n=None):
    if rng.random() < 0.25:
        return bytes([0x81, 0x00, 0x90])
    n = rng.randrange(0, 13) if n is None else n
    return bytes([0x80, n]) + bytes(rng.randrange(256) for _ in range(n))


def record(rng):
    b = bytearray(rng.randrange(256) for _ in range(CHAR + CASTER))
    name = bytes(rng.randrange(65, 91) for _ in range(rng.randrange(1, 15)))
    b[0:16] = (bytes([len(name)]) + name).ljust(16, b'\0')
    b[0x20], b[0x21] = rng.randrange(0, 8), rng.randrange(0, 17)
    b[0x24] = rng.randrange(0, 4)
    for i in range(8):
        b[0x45 + i] = rng.choice([0, 0, 0, rng.randrange(1, 18)])
    b[0x45 + rng.randrange(8)] = 1  # ADDEP divides by the number of class levels
    b[0x62:0x66] = struct.pack('<I', rng.choice([rng.randrange(1000), rng.randrange(3_000_000)]))
    b[0x22], b[0x23] = rng.randrange(1, 4), rng.randrange(0, 8)  # knight order and deity pick the experience table
    b[0xB6] = rng.choice([0, 0, 1, 2, 0xFF])
    for i in range(5):
        b[0x2A + i] = rng.randrange(2, 21)
    b[0xC7] = rng.choice([0, 0, 0, 0, 1, 2, 3, 4, 5, 6, 8])
    b[0xC8] = rng.choice([1, 1, 1, 0])
    b[0xC9] = rng.choice([0, 0, 1])
    b[0xCA] = rng.choice([0, 0, 1])
    b[0x29] = rng.choice([1, 1, 2, 0])  # the reader copies this many bytes for a name cell
    b[0xCC] = rng.randrange(20, 70)
    b[0xD6] = rng.choice([rng.randrange(1, 30), rng.randrange(256)])
    b[0x28] = rng.randrange(256)
    for a, n in ((0x3A, 4), (0x7D, 4), (0xB9, 8), (0xC2, 4)):
        b[a:a + n] = bytes(n)
    if b[0x21] in (2, 6, 0x0E):
        b[CHAR:] = bytes(CASTER)
    else:
        b[0xC2] = 1
    return b


def item(rng, kind=None):
    b = bytearray(rng.randrange(256) for _ in range(ITEM))
    b[0x2A:0x2E] = bytes(4)
    b[0x2E] = rng.randrange(1, 60) if kind is None else kind
    b[0x34] = rng.choice([0, 0, 1])
    b[0x37:0x39] = struct.pack('<H', rng.choice([rng.randrange(60), rng.randrange(0x400)]))
    return bytes(b).hex()


def effect(rng):
    return (bytes([rng.choice([0x39, rng.randrange(1, 120)])]) + bytes(rng.randrange(256) for _ in range(4)) + bytes(4)).hex()


def member(rng, bare=False):
    if bare:
        return dict(record=bytes(record(rng)).hex(), items=[], effects=[])
    return dict(record=bytes(record(rng)).hex(), items=[item(rng) for _ in range(rng.choice([0, 0, 1, 2, 4]))],
                effects=[effect(rng) for _ in range(rng.choice([0, 0, 0, 1, 3]))])


def base(rng, code, full=False, **more):
    party = [member(rng) for _ in range(rng.randrange(1, 7))] if full else [member(rng, True)]
    cells = {'%04X' % address(rng, 'gtv'[i % 3]): rng.randrange(256) for i in range(24)}
    for i in range(12):
        cells['%04X' % (0x9000 + i)] = rng.randrange(0x20, 0x7F)
    cells['900C'] = 0
    cells['4BE6'] = rng.choice([0, 1, 1])
    cells['4CF7'] = 0
    cells['7F3E'] = len(party)
    for i in range(1, 4):
        cells['%04X' % (0x4CF8 + i)] = rng.randrange(0, 3)
    st = dict(x=rng.randrange(16), y=rng.randrange(16), facing=rng.choice([0, 2, 4, 6]), wall=rng.randrange(16),
              event=rng.randrange(256), mode=rng.choice([3, 4]), prev=rng.choice([0, 3, 4, 5]))
    case = dict(code=code.hex(), at=0x8000 + rng.randrange(0x20, 0x100), cells=cells, party=party,
                current=rng.randrange(len(party)), state=st, flags=[rng.randrange(2) for _ in range(6)],
                seed=rng.randrange(1 << 32), wall=rng.choice([0, 0, 5]))
    for k, v in more.items():
        if k in ('cells', 'state'):
            case[k].update(v)
        else:
            case[k] = v
    return case


def cases():
    rng = random.Random(231002)
    r = rng.randrange

    def add(name, n, make):
        for i in range(n):
            c = make(i)
            c['name'] = name
            yield c

    def dst():
        return mem(rng)
    yield from add('FLOW', 40, lambda i: base(rng, [bytes([0]), b'\x01' + mem(rng), b'\x02' + mem(rng), b'\x13'][i % 4],
                                              gosub=[r(0x8000, 0x9000) for _ in range(r(3))]))
    yield from add('COMPARE', 60, lambda i: base(rng, b'\x03' + (text(rng) + text(rng) if i % 4 == 0 else
                                                                 value(rng, 7 if i % 3 == 0 else None)
                                                                 + value(rng, 7 if i % 3 == 0 else None))))
    yield from add('MATH', 160, lambda i: base(rng, bytes([[4, 5, 6, 7][i % 4]]) + value(rng) + imm(rng, r(1, 3000))
                                               + dst()))
    yield from add('LOGIC', 60, lambda i: base(rng, bytes([0x2F + i % 2]) + value(rng) + value(rng) + dst()))
    yield from add('CMPAND', 40, lambda i: base(rng, b'\x14' + b''.join(value(rng, r(3)) for _ in range(4))))
    yield from add('RANDOM', 40, lambda i: base(rng, b'\x08' + imm(rng, [0, 255, 1, 5][i % 4] if i < 8 else r(256)) + dst()))
    # every cell of the view through the reader and the writer
    reads = [0x7C00 + k for k in VIEW] + SPECIAL + [0x7C00 + r(1, 0x400) for _ in range(120)]
    yield from add('READ', 2 * len(reads), lambda i: base(rng, b'\x09' + bytes([1 + 2 * (i & 1), reads[i // 2] & 0xFF,
                                                                                 reads[i // 2] >> 8]) + bytes([3, 0x10, 0x4B])))
    yield from add('WRITE', 3 * len(reads), lambda i: base(rng, b'\x09' + [imm(rng, 0), imm(rng, r(1, 256)),
                                                                           imm(rng, rng.choice([1, 0x80, 0x81, r(65536)]))]
                                                           [i % 3] + mem(rng, reads[i // 3])))
    yield from add('SAVETEXT', 40, lambda i: base(rng, b'\x09' + text(rng) + mem(rng, [None, 0x7C00][i % 5 == 0]
                                                                                 or address(rng, 'gts'[i % 3]))))
    yield from add('TABLE', 80, lambda i: base(rng, (b'\x2A' + mem(rng, address(rng, 'gt'[i % 4 == 0]))
                                                     + imm(rng, r(20)) + dst()) if i % 2 == 0 else
                                               (b'\x35' + value(rng) + mem(rng, address(rng, 'gt'[i % 4 == 1]))
                                                + imm(rng, r(20)))))
    yield from add('ON', 40, lambda i: base(rng, bytes([0x25 + i % 2]) + imm(rng, r(6)) + b'\x00\x04'
                                            + b''.join(mem(rng) for _ in range(4))))
    yield from add('LOADCHAR', 30, lambda i: party(rng, b'\x0A' + imm(rng, r(7) | (0x80 if i % 5 == 0 else 0))))
    yield from add('CHKPARTY', 120, lambda i: party(rng, b'\x1E' + [
        b'\x00\x00', b'\x01\x19\x7C', b'\x01\x9F\x7C', bytes([1, 0xA5 + i // 5 % 8, 0x7C]), mem(rng)][i % 5]
        + imm(rng, 0x39 if i % 2 else r(120)) + b''.join(mem(rng, address(rng, 'g')) for _ in range(4))))
    yield from add('ROB', 60, lambda i: party(rng, b'\x28' + imm(rng, i % 2) + imm(rng, rng.choice([0, 50, 100, 150, r(256)]))
                                             + imm(rng, rng.choice([0, 100, r(101), r(256)]))))
    yield from add('FINDITEM', 40, lambda i: party(rng, b'\x32' + imm(rng, r(1, 60))))
    yield from add('FINDSPECIAL', 30, lambda i: party(rng, b'\x3F' + imm(rng, 0x39 if i % 2 else r(120))))
    yield from add('DAMAGE', 200, lambda i: party(rng, b'\x2E' + imm(rng, [r(6), 0x80 | r(32), 0xC0 | r(64), 0x90 | r(16)][i % 4])
                                                 + imm(rng, r(1, 5)) + imm(rng, r(1, 13)) + imm(rng, r(20))
                                                 + imm(rng, [r(60), r(5), 0x80 | r(6), r(5)][i // 4 % 4])))
    yield from add('CLOCK', 10, lambda i: base(rng, b'\x34' + value(rng) + value(rng)))
    yield from add('WHO', 10, lambda i: party(rng, b'\x39' + text(rng), answers=[r(6)]))
    yield from add('ADDNPC', 30, lambda i: party(rng, b'\x36' + imm(rng, r(200)) + imm(rng, r(256)), monster=member(rng)))
    yield from add('SPELL', 60, lambda i: spell(rng, party(rng, b'\x3B' + imm(rng, 77) + mem(rng, address(rng, 'g'))
                                                          + mem(rng, address(rng, 'g')))))
    yield from add('DESTROY', 40, lambda i: destroy(rng, party(rng, b'\x40' + imm(rng, 33))))
    yield from add('ADDEP', 60, lambda i: party(rng, b'\x41' + imm(rng, 1 + i % 2)
                                               + imm(rng, r(65536))))
    yield from add('DUMP', 10, lambda i: party(rng, b'\x3E'))
    yield from add('PRINT', 40, lambda i: base(rng, bytes([0x11 + i % 2]) + (text(rng) if i % 4 else value(rng))))
    yield from add('INPUT', 40, lambda i: base(rng, bytes([0x0F + i % 2]) + imm(rng, 0) + mem(rng, address(rng, 'gt'[i % 3 == 0])),
                                               answers=[r(65536)],
                                               string=bytes(r(32, 0x5B) for _ in range(rng.choice([0, 1, 9]))).hex()))
    yield from add('YESNO', 6, lambda i: base(rng, b'\x22', answers=[i % 2]))
    yield from add('VMENU', 20, lambda i: base(rng, b'\x15' + dst() + text(rng) + b'\x00\x03' + b''.join(
        text(rng, r(1, 9)) for _ in range(3)), answers=[r(3)]))
    yield from add('HMENU', 30, lambda i: base(rng, bytes([0x2B if i % 2 else 0x31]) + dst() + b'\x00\x03' + b''.join(
        text(rng, 3) for _ in range(3)), answers=[r(3)]))
    yield from add('PLAIN', 28, lambda i: base(rng, bytes([[0x1D, 0x23, 0x29, 0x33, 0x3D, 0x3A, 0x23][i % 7]]), state=redraw(rng)))
    yield from add('SOUND', 24, lambda i: base(rng, b'\x2C' + imm(rng, i if i < 9 else 0x80 | r(128))))
    yield from add('JOURNAL', 4, lambda i: base(rng, b'\x1F' + imm(rng, r(60))))
    shown = dict(picture=1, sprite=0)
    yield from add('PICTURE', 60, lambda i: base(rng, b'\x0E' + imm(rng, [255, 0x6F, 0x70, 0x71, r(0x70)][i % 5]), state=dict(
        shown, picture=r(2), sprite=r(2), closeS=r(2), closeP=r(2))))
    yield from add('CALL', 80, lambda i: base(rng, b'\x2D' + mem(rng, [0x2DCB, 0xC01E, 0xC018, 0x2DCB, 0x1234][i % 5]),
                                              state=redraw(rng)))
    yield from add('LOADMON', 80, lambda i: base(rng, b'\x0B' + imm(rng, r(256)) + imm(rng, r(5)) + imm(rng, r(256)),
                                                 cells={'4CF4': rng.choice([0, 1, 2, 3, 4, 5, 6, 255])}, monster=monster(rng, i),
                                                 state=dict(undead=r(9), loaded=r(2), slot=r(8, 40),
                                                            count=rng.choice([0, 5, 60, 61, 62, 63, 64]))))
    yield from add('SETUPMON', 80, lambda i: base(rng, b'\x0C' + imm(rng, rng.choice([255, r(90)])) + imm(rng, r(4))
                                                  + imm(rng, rng.choice([255, r(90)])) + imm(rng, r(16)),
                                                  state=dict(closeS=r(2), closeP=r(2), areaMap=r(2), picture=r(2), sprite=r(2))))
    yield from add('APPROACH', 60, lambda i: base(rng, b'\x0D', cells={'7EC1': rng.choice([0, 1, 1, 2])},
                                                  state=dict(setSprite=rng.choice([255, r(90)]), setPicture=rng.choice([255, r(90)]),
                                                             closeS=r(2), closeP=r(2), areaMap=r(2), picture=r(2), sprite=r(2))))
    yield from add('CLRMON', 8, lambda i: base(rng, b'\x1C', state=dict(undead=3, loaded=1, slot=20, count=9),
                                               money=[r(9999) for _ in range(3)], treasure=[item(rng) for _ in range(r(4))]))
    yield from add('COMBAT', 80, lambda i: healthy(rng, b'\x24', cells=[
        {'4D00': 1}, {'7F6C': 1, '4D00': 0}, {'7EE8': 0, '4D00': 0, '7F6C': 0, 'temple': 1}, {'4D00': 0, '7F6C': 0},
        {'7EC1': r(4)}][i % 5] | {'4CF7': r(2)}, state=dict(redraw(rng), loaded=int(i % 5 == 4), covers=r(2), duel=int(i % 20 == 3))))
    yield from add('TREASURE', 40, lambda i: base(rng, b'\x27' + b''.join(value(rng, r(65536)) for _ in range(3)) + bytes([0, i % 4])
                                                  + b''.join(imm(rng, r(1, 128)) for _ in range(i % 4)), money=[
        rng.choice([0, 65535, r(1 << 32)]) for _ in range(3)], treasure=[item(rng) for _ in range(r(3))]))
    yield from add('SHOP', 20, lambda i: base(rng, b'\x3C' + imm(rng, i % 11), treasure=[item(rng) for _ in range(r(3))]))
    yield from add('LOADFILES', 40, lambda i: base(rng, b'\x21' + imm(rng, [255, 127, r(40), r(40)][i % 4]) + imm(rng) + imm(rng),
                                                   state=pair(rng), cells={'4BC5': 9}))
    yield from add('LOADPIECES', 80, lambda i: base(rng, b'\x37' + b''.join(
        imm(rng, rng.choice([255, 127, r(40), r(40)])) for _ in range(3)), state=pair(rng),
        cells={'4BE7': r(2), '4BE8': r(2)}))


def text_at(rng, a=None):
    """A type 0x81 operand: a text in the cells at a (made there by the case)."""
    a = 0x9000 if a is None else a
    return bytes([0x81, a & 0xFF, a >> 8])


def more_cases():
    """s232: the branches the first cases left out."""
    rng = random.Random(232001)
    r = rng.randrange

    def add(name, n, make):
        for i in range(n):
            yield dict(make(i), name=name)

    def words(a, n=9):
        return {'%04X' % (a + i): r(0x20, 0x7F) if i < n else 0 for i in range(n + 1)}
    skipped = [b'\x00', b'\x03' + imm(rng, 300) + mem(rng, 0x4B20), b'\x01' + mem(rng), b'\x09' + text(rng, 5) + mem(rng, 0x4B30),
               b'\x25' + imm(rng, 1) + b'\x00\x02' + mem(rng) + mem(rng), b'\x15' + mem(rng, 0x4B30) + text(rng, 3)
               + b'\x00\x02' + text(rng, 2) + text(rng, 4)]
    yield from add('IF', 72, lambda i: base(rng, bytes([0x16 + i % 6]) + skipped[i // 6 % 6]))
    text_cells = [0x4B40, 0x7A40, 0x7D80, 0x9000, 0x7C00, 0x5000]
    yield from add('TEXTCELL', 48, lambda i: base(rng, b'\x09' + text_at(rng, text_cells[i % 6]) + mem(
        rng, [0x4C40, 0x7D40, 0x7A90, 0x9100][i // 6 % 4]), cells=words(text_cells[i % 6], r(12)) if i % 6 < 4 else {}))

    def cmpand(i):
        same = [b'\x80\x02AB', b'\x80\x02AB']
        other = [b'\x80\x02AB', b'\x80\x01A']
        num = [bytes([0, 5]), bytes([0, 5])], [bytes([0, 5]), bytes([0, 6])]
        pairs = [same, other, *num]
        return base(rng, b'\x14' + b''.join(pairs[i % 4]) + b''.join(pairs[i // 4 % 4]))
    yield from add('CMPTEXT', 16, cmpand)
    yield from add('EDGE', 16, lambda i: base(rng, b'\x2D' + mem(rng, 0xC01E), state=dict(
        x=[0, 15][i % 2], y=[0, 15][i // 2 % 2], facing=i // 4 * 2)))
    yield from add('PLACE', 24, lambda i: party(rng, b'\x09' + bytes([1 + 2 * (i & 1), [0xB1, 0xB4, 0xEB, 0x71][i // 2 % 4],
                                                                      [0x7E, 0x7E, 0x7C, 0x7C][i // 2 % 4], 3, 0x10, 0x4B])))
    yield from add('STATUS', 24, lambda i: base(rng, b'\x09' + bytes([2, [1, 0, 0x80, 0x81, 1, 0x81][i % 6], [0, 0, 0, 0, 1, 1][i % 6]])
                                                + mem(rng, [0x7D00, 0x7D0C][i // 6 % 2])))
    yield from add('NEWECL', 20, lambda i: newecl(rng, i))
    yield from add('QUESTION', 12, lambda i: base(rng, bytes([[0x31, 0x2B][i % 2]]) + mem(rng, 0x4B30) + bytes([0, 1 + i // 2])
                                                  + b''.join(text(rng, 3) for _ in range(1 + i // 2)), answers=[r(1 + i // 2)]))
    yield from add('ADDEP1', 24, lambda i: inplay(party(rng, b'\x41' + imm(rng, 0) + imm(rng, r(65536)))))
    yield from add('LOADMONS', 24, lambda i: party(rng, b'\x0B' + imm(rng, r(256)) + imm(rng, r(1, 5)) + imm(rng, r(256)),
                                                  cells={'4CF4': r(1, 6)}, monster=monster(rng, i), state=dict(slot=r(8, 40), count=r(9))))
    yield from add('CALLSOUND', 6, lambda i: base(rng, b'\x2D' + mem(rng, [0xB203, 0x6803][i % 2])))


def inplay(c):
    m = c['party'][c['current']]
    b = bytearray(bytes.fromhex(m['record']))
    b[0xC8] = 1
    m['record'] = bytes(b).hex()
    return c


def vectors(rng, entry):
    """The 20 bytes at $8000: five times one ignored byte and a type 1-3 operand."""
    return b''.join(bytes([0, rng.choice([1, 2, 3]), a & 0xFF, a >> 8]) for a in entry)


def newecl(rng, i):
    k = rng.randrange(1, 100)
    script = vectors(rng, [0x8014 + rng.randrange(0x100) for _ in range(5)])
    return base(rng, b'\x20' + imm(rng, k), scripts={str(k): script.hex()}, state=dict(redraw(rng), layout=1), gosub=[1, 2],
                cells={'4C10': 7, '7F7A': 9, '7ED2': 1, '7ED3': 2})


def loops():
    """Whole runs of the area loop: three made-up scripts, a list of keys (0 step, 4 camp, 6 look)."""
    rng = random.Random(232002)
    r = rng.randrange

    def body(ids, menu, camps):
        out = b''
        for _ in range(r(1, 5)):
            k = r(20)
            if k < 5:
                out += b'\x09' + imm(rng, r(256)) + mem(rng, rng.choice([r(0x4C00, 0x4C40), r(0x7F70, 0x7F90)]))
            elif k < 7:
                out += b'\x09' + bytes([0, r(2)]) + mem(rng, rng.choice([0x4BE6, 0x4CF7]))
            elif k == 7:
                out += b'\x09' + bytes([0, rng.choice([1, 255])]) + mem(rng, rng.choice([0x7EC9, 0x7ECA]))
            elif k < 10:
                out += b'\x0A' + imm(rng, r(5))
            elif k == 10:
                out += rng.choice([b'\x3D', b'\x0E\x00\xFF', b'\x0E\x00\x05', b'\x2D\x01\x1E\xC0', b'\x2D\x01\xCB\x2D'])
            elif k == 11:
                out += b'\x21' + imm(rng, rng.choice([127, r(40)])) + bytes([0, 127, 0, 127])
            elif k == 12:
                out += b'\x37' + imm(rng, r(8)) + bytes([0, 127, 0, 127])
            elif k == 13 and camps:  # not in the camp's own vectors: it would never end
                out += b'\x38\x00' + bytes([9])
            elif k == 14 and menu:
                out += b'\x38\x00\x00'
            elif k == 15 and menu:
                out += b'\x2E' + bytes([0, 0xE0, 0, 1, 0, 1, 2, 0xFE, 0x01, 0, 0])
            else:  # count, and switch once when the count is reached
                out += (b'\x04\x00\x01\x01\x00\x7A\x01\x00\x7A' + b'\x03\x01\x00\x7A\x00' + bytes([r(1, 12)])
                        + b'\x16\x20\x00' + bytes([rng.choice(ids)]))
        return out + b'\x00'

    def script(ids, menu):
        at, entry, code = 0x8014, [], b''
        for v in range(5):
            entry.append(at + len(code))
            code += body(ids, menu, v not in (2, 3))
        return (vectors(rng, entry) + code).hex()
    for i in range(240):
        ids = [16, r(20, 60), r(60, 99)]
        menu = i % 4 == 0
        c = base(rng, b'\x00', full=True, name='LOOP')
        c['scripts'] = {str(k): script(ids, menu) for k in [2, *ids]}
        c['cells'].update({'7A00': 0, '4BF2': rng.choice([0, *ids]), '4CF7': r(2), '4BE6': r(2)})
        for a in ('7EC9', '7ECA'):
            c['cells'][a] = 0
        for m in c['party']:
            inplay(dict(party=[m], current=0))
        c.update(demo=int(i % 24 == 5), loading=r(2), restart=int(menu), keys=[rng.choice([0, 0, 0, 4, 6]) for _ in range(r(3, 9))],
                 camps=[r(2) for _ in range(12)])
        c['state'].update(redraw(rng), layout=r(2), disk=1)
        if c['demo']:
            c['cells']['4BF2'] = 0
            c['loading'] = 0
        yield c


def redraw(rng):
    return {k: rng.randrange(2) for k in ('picture', 'sprite', 'backdrop', 'position', 'sky', 'closeS', 'closeP')}


def pair(rng):
    return dict(files=rng.randrange(2), pieces=rng.randrange(2), layout=rng.randrange(2))


def party(rng, code, **more):
    return base(rng, code, full=True, **more)


def monster(rng, i):
    m = member(rng)
    b = bytearray(bytes.fromhex(m['record']))
    b[0xC9] = [1, 1, 0, 1][i % 4]
    b[0x31] = rng.choice([0, 5])
    b[0xD6] = rng.choice([0, 1, 2, rng.randrange(256)])
    b[0x28] = rng.choice([1, 2, rng.randrange(256)])
    m['record'] = bytes(b).hex()
    return m


def healthy(rng, code, **more):
    """COMBAT's case: the step after the fight is trapped, so the party must be one it leaves alone."""
    c = base(rng, code, **more)
    b = bytearray(bytes.fromhex(c['party'][0]['record']))
    b[0xC7], b[0xC8], b[0xC9], b[0xCA], b[0xD6], b[0x3E] = 0, 1, 0, 0, 20, 0
    c['party'][0]['record'] = bytes(b).hex()
    return c


def spell(rng, c):
    for m in c['party']:
        b = bytearray(bytes.fromhex(m['record']))
        if b[0xC2]:
            for i in range(74):
                if b[CHAR + i] == 77 or rng.random() < 0.004:
                    b[CHAR + i] = 77 if rng.random() < 0.5 else 1
            m['record'] = bytes(b).hex()
    return c


def destroy(rng, c):
    for m in c['party']:
        m['items'] = [item(rng, rng.choice([33, 33, None])) for _ in m['items']]
    return c


def direct(o):
    """The routines called on their own."""
    e, u41, rng = o.e, o.unit[0x41], random.Random(231003)
    res = {}
    inits = []
    for i in range(16):
        script = bytearray(rng.randrange(256) for _ in range(0x40))
        for k in range(5):  # vector k: one ignored byte, then a type 1-3 operand
            script[k * 4 + 1] = rng.choice([1, 2, 3])
        c = base(rng, bytes(script), at=0x8000, state=dict(redraw(rng), layout=1), gosub=[1, 2])
        for a in (0x7ED3, 0x7ED2, 0x4BFF, 0x4C00, 0x4C1F, 0x4C20, 0x7F78, 0x7F79, 0x7F82, 0x7F83):
            c['cells']['%04X' % a] = rng.randrange(1, 256)
        o.setup(c)
        loading = i % 2
        e.set_dsb(0x8C57, loading)
        e.call(u41 + 0x1C1)
        out = o.result()
        out['vectors'] = [e.dsw(0x8C3E + 2 * k) for k in range(5)]
        inits.append(dict(c, loading=loading, out=out))
    e.set_dsb(0x8C57, 0)
    res['init'] = inits
    views = []
    for i in range(160):
        x, y = rng.randrange(2, 14), rng.randrange(2, 14)
        f, flag = rng.choice([0, 2, 4, 6]), rng.choice([0, 1, 1, 1])
        o.setup(dict(cells={'4BE6': flag, '7EC1': 77}))
        o.walls = {(a, b, d): rng.choice([0, 0, 0, 7]) for a in range(16) for b in range(16) for d in (0, 2, 4, 6)}
        al = e.call(u41 + 0x47D, [x, y, f])[0] & 0xFF
        views.append(dict(x=x, y=y, facing=f, viewflag=flag, distance=al, cell=e.rb(o.buf[V] + 0x2C1)[0],
                          walls=[[*k[1:], o.walls[tuple(k[1:])]] for k in o.log]))
    res['view'] = views
    skips = []
    for i in range(500):
        op = i % 0x48 if i < 0x48 * 3 else rng.randrange(256)
        b = bytearray([op])
        for _ in range(16):
            t = rng.choice([0, 1, 2, 3, 0x80, 0x81])
            if t == 0x80:
                n = rng.choice([0, 1, 3, 5, 9])
                b += bytes([t, n]) + bytes(rng.randrange(256) for _ in range(n))
            elif t in (1, 2, 3, 0x81):
                b += bytes([t, rng.randrange(256), 0x90])
            else:
                b += bytes([t, rng.randrange(256)])
        o.setup(dict(code=bytes(b).hex(), at=0x8200))
        e.call(u41 + 0x1B48)
        skips.append(dict(code=bytes(b).hex(), length=e.dsw(PC) - 0x8200))
    res['skip'] = skips
    # every opcode byte through the dispatcher: those with no case leave PC alone
    return res


def picks(o):
    """An arrow key in HMENU's menu (0041:1631): in which modes the member pick 0092:2bb2 runs."""
    base = next(c for c in more_cases() if c['name'] == 'QUESTION')
    base = dict(base, party=next(c['party'] for c in loops() if len(c['party']) == 3))
    res = []
    for mode in range(2, 5):
        for cell in range(3):
            for key in (0x48, 0x50):
                c = dict(base, state=dict(base['state'], mode=mode), cells=dict(base['cells'], **{'4CF7': cell}), answers=[0] * 4,
                         extended=key, current=1)
                res.append([mode, cell, key, o.run(c)['out'].get('current', 1)])
    return res


def loads(o):
    """The script loader 0041:0313 itself, with the archive reader root:68e3 giving a made-up block: the file it asks for and the
    script area after it."""
    e, rng, res = o.e, random.Random(232003), []
    at = e.unit_linear(o.unit[0x41] + 0x313)[0]
    trap, seen = e.traps.pop(at), []

    def read(e):  # pushed: name, extension, id, size, pointer
        seen.append([o._string(e.arg(16), e.arg(14)), o._string(e.arg(12), e.arg(10)), e.arg(8) & 0xFF])
        seg, off = e.alloc(len(block))
        e.wb(seg * 16 + off, block)
        e.wb(e.arg(6) * 16 + e.arg(4), struct.pack('<H', len(block)))
        e.wb(e.arg(2) * 16 + e.arg(0), struct.pack('<HH', off, seg))
        e.pop_ret(18)

    e.trap_start(0, 0x68E3, read)
    e.trap_start(0, 0x51AA, Emu.ret(12))
    for i in range(12):
        disk, k = [1, 2, 3, 5][i % 4], rng.randrange(1, 100)
        block = bytes(rng.randrange(256) for _ in range([2, 3, 700, 0x1E02][i // 3]))
        o.setup(dict(cells={}))
        e.wb(o.buf[S], b'\xEE' * 0x1E00)
        e.set_dsb(0x98A2, disk)
        e.call(o.unit[0x41] + 0x313, [k])
        res.append(dict(disk=disk, id=k, block=block.hex(), asked=seen.pop(), area=bytes(e.rb(o.buf[S], 0x1E00)).rstrip(b'\0').hex()))
    del e.traps[0x68E3], e.traps[0x51AA]
    e.traps[at] = trap
    return res


def main(game, out):
    o = Oracle(game)
    e = o.e
    rng = random.Random(231001)
    templates = bytearray(rng.randrange(256) for _ in range(17 * 128))
    for k in range(0, 128, 9):
        templates[17 * k] = 0xFF
    e.wb(e.ds(TEMPLATES), templates)
    temple = e.dsw(0x850)
    cells = {('%04X' % a): e.dsw(a) for a in (0x838, 0x83A, 0x842, 0x844, 0x848, 0x84A, 0x850, 0x85A)}
    ops = []
    for c in [*cases(), *more_cases()]:
        if c['cells'].pop('temple', None):
            c['cells']['%04X' % (0x7C00 + temple)] = 1
        try:
            ops.append(o.run(c))
        except Exception as x:
            raise RuntimeError('%s %s at %x: %s; %s' % (c['name'], c['code'], c['at'], x, o.log[-5:]))
    res = dict(program='DKoK v1.10', cells=cells, templates=bytes(templates).hex(),
               shops=e.rb(e.ds(0), 0x80).hex(), ops=ops, loops=[x for x in map(o.whole, loops()) if x], picks=picks(o), loads=loads(o), **direct(o))
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, 'wb') as raw, gzip.GzipFile(filename='', mode='wb', fileobj=raw, mtime=0) as f:
        f.write(json.dumps(res, separators=(',', ':')).encode())
    print({k: len(v) for k, v in res.items() if isinstance(v, list)})


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
