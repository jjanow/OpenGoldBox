#!/usr/bin/env python3
"""Pools of Darkness v1.10: the effect-handler unit tpov_007c run by the program itself under unicorn (por_emu.py),
for GoldBox.Core's PodEffect*Tests (docs/re/pod-effects.md).

Usage (run with ``python3 -P -E``; inputs are untrusted data):
    pod_handler_oracle.py GAMEDIR OUT.json [N]

- table: DS:A7E6 + 4·id after the builder tpov_007c:32f6 (OVR 0x1DD38), each entry a far pointer to an overlay stub
  entry (resolved to unit:offset), null when unset.
- classes: the class dispatcher tpov_00e2:04dd(class, creature) for every class 0..255 with the per-id trigger
  tpov_00e2:026d logged (the ids in order) and the magic-resistance test tpov_00e2:0406 logged as -1.
- auraSet: the 32-byte Pascal set the trigger tests (tpov_00e2:024d, in its code segment).
- cases: each table handler (creature var, node, removed) called straight through its table entry on made-up records:
  the carrier, the current character DS:9CEE (the carrier itself in a quarter of the cases), the other creature
  (the carrier's combat record +9, also DS:A7E2), the 9-byte node, the cells DS:A7D0..A7E9 and DS:880C random.
  Every call that leaves tpov_007c (an overlay routine of another unit) is trapped: logged with its pushed words
  (pointers named: carrier, current, other, node, combat, var, or 'stack'/'?') and answered from the case's random
  answer (AL); the effect lookup tpov_00ec:27c1 also writes a found node. Out: the cells after, every record's
  changed bytes, the log.
Output holds only the program's addresses and numbers and the made-up records: no game data.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu, STACKSEG  # noqa: E402
from unicorn.x86_const import UC_X86_REG_CS, UC_X86_REG_DX, UC_X86_REG_IP  # noqa: E402

U7C, UE2, UEC = 0x1AA42, 0x31810, 0x33E9E
BUILD = U7C + 0x32F6
TABLE = 0xA7E6
DISPATCH, TRIGGER, RESIST = UE2 + 0x04DD, UE2 + 0x026D, UE2 + 0x0406
AURASET = UE2 + 0x024D
REC, NODE, COMBAT = 0x1FE, 9, 0x40
CELLS = list(range(0xA7D0, 0xA7EA))  # DS:A7D0..A7E9 (A7E2..A7E5 the other creature, a far pointer)
CURRENT, MODE = 0x9CEE, 0x880C
GLOBALS = [0x9CFE, 0x94D5, 0xAE8D, 0xA6E8, 0xAE80, 0xAED7, 0xB16C, 0xAE8A]  # A6E8: 0..15, an index into DS:A583; AED7 0..7
COMBATANTS, PARTY = 0xA583, 0x9CF2  # DS:A583 + 4·i (16 entries, each the other creature); the party list head  # other program bytes the handlers write: random before, read after


class HookEmu(Emu):
    pre = None

    def _intr(self, uc, intno, ud):
        if self.pre and self.pre(uc, intno):
            return
        super()._intr(uc, intno, ud)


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
            self.ovr = f.read()
        self.e = e = HookEmu(exe, self.ovr)
        if e.dseg != 0x9E7:
            raise ValueError('not PoD v1.10 (DS %#x)' % e.dseg)
        self.own = None  # the stub segment of tpov_007c
        self.calls = None  # set while a handler runs: callouts are trapped
        self.answers = None
        self.retbytes = {}
        e.pre = self._pre
        self.strings = {}
        e.trap_start(0x825, 0x0A6F, self._strload)
        e.trap_start(0x825, 0x0AFC, self._strcat)
        e.trap_start(0x825, 0x0A89, self._strstore)
        e.trap_start(0x47F, 0x0498, self._window_text)
        e.trap_start(0x825, 0x023F, self._getmem)
        e.trap_start(0x825, 0x0254, self._freemem)
        e.trap_start(0x47F, 0x0D1A, lambda em: (self.calls is not None and self.calls.append(['delay']), em.pop_ret(0)))

    def _pre(self, uc, intno):
        e = self.e
        cs = uc.reg_read(UC_X86_REG_CS)
        ip = uc.reg_read(UC_X86_REG_IP)
        if intno == 0x3F and cs in e.stubs and self.calls is not None and cs != self.own:
            r = struct.unpack('<H', uc.mem_read(cs * 16 + ip, 2))[0]
            self._callout(cs, r)
            return True
        return False

    def unit_name(self, seg, r):
        fo = self.e.stubs[seg][0]
        return 'tpov_%04x:%04x' % (seg, r), fo + r

    def args_bytes(self, ovroff):
        if ovroff in self.retbytes:
            return self.retbytes[ovroff]
        o = self.ovr
        i = ovroff
        while i < ovroff + 0x4000:
            if o[i] == 0x5D and o[i + 1] == 0xCA:
                n = o[i + 2] | o[i + 3] << 8
                self.retbytes[ovroff] = n
                return n
            if o[i] == 0x5D and o[i + 1] == 0xCB:
                self.retbytes[ovroff] = 0
                return 0
            i += 1
        raise RuntimeError('no retf for %#x' % ovroff)

    def ptrname(self, seg, off):
        for k, (s, o) in self.ptrs.items():
            if (seg, off) == (s, o):
                return k
        if seg == self.e.dseg:
            return 'ds:%04x' % off
        if seg == STACKSEG:
            comp = self.strings.get(off)
            return 'str(%s)' % '+'.join(comp) if comp else 'stack'
        for k, (s, o) in self.ptrs.items():
            if s == seg:
                return '%s+%x' % (k, off - o)
        return '%04x:%04x' % (seg, off)

    def _strload(self, e):  # root 0825:0a6f StrLoad(dest, src): pushed dest then src
        src = (e.arg(2), e.arg(0))
        dest = e.arg(4)
        self.strings[dest] = [self.srcname(*src)]

    def _strcat(self, e):  # root 0825:0afc StrConcat(src): the temp string below
        src = (e.arg(2), e.arg(0))
        dest = e.arg(4)
        if dest in self.strings:
            self.strings[dest].append(self.srcname(*src))

    def _strstore(self, e):  # root 0825:0a89 StrStore(dest, maxlen): the temp string below → dest
        dest, src = e.arg(2), e.arg(6)
        if src in self.strings:
            self.strings[dest] = list(self.strings[src])

    def _window_text(self, e):  # root 047f:0498(7 bytes, text): a text in a window (handler 0x74); logged
        words = [e.arg(k) for k in range(0, 0x12, 2)][::-1]
        seg, off = words[7], words[8]
        name = self.ptrname(seg, off)
        if name == 'stack' and e.rb(seg * 16 + off)[0] == 0:
            name = 'str()'
        if self.calls is not None:
            self.calls.append(['root:047f:0498'] + [w & 0xFF for w in words[:7]] + [name])
        e.pop_ret(0x12)

    def _getmem(self, e):  # GetMem(size) → DX:AX, from the case's pool; logged
        seg, off = e.alloc(e.arg(0))
        self.ptrs['mem%d' % len(self.ptrs)] = (seg, off)
        if self.calls is not None:
            self.calls.append(['getmem', e.arg(0)])
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(2, off)

    def _freemem(self, e):  # FreeMem(ptr, size)
        if self.calls is not None:
            self.calls.append(['freemem', self.ptrname(e.arg(4), e.arg(2)), e.arg(0)])
        e.pop_ret(6)

    def srcname(self, seg, off):
        if seg == self.e.dseg:
            return 'ds:%04x' % off
        if seg in self.e.unitseg.values():
            unit = next(p for p, s in self.e.unitseg.items() if s == seg)
            return 'tpov_%04x:%04x' % (unit, off)
        if seg == STACKSEG and off in self.strings:
            return '+'.join(self.strings[off])
        return self.ptrname(seg, off)

    def _callout(self, seg, r):
        e = self.e
        name, ovroff = self.unit_name(seg, r)
        n = self.args_bytes(ovroff)
        words = [e.arg(k) for k in range(0, n, 2)][::-1]  # pushed order (first pushed first)
        sig = SIG.get(name)
        if sig is None:
            raise RuntimeError('no signature for %s' % name)
        out, i, ptrs = [], 0, []
        for t in sig:
            if t == 'p':
                seg_, off_ = words[i], words[i + 1]
                ptrs.append((seg_, off_))
                out.append(self.ptrname(seg_, off_))
                i += 2
            elif t == 'b':
                out.append(words[i] & 0xFF)
                i += 1
            else:
                out.append(words[i])
                i += 1
        if i != len(words):
            raise RuntimeError('signature %s of %s: %d words' % (sig, name, len(words)))
        ans = self.answers.randrange(256)
        if name in ('tpov_00e2:1374', 'tpov_00e2:13bf'):  # dice (count, sides): 1..count·sides
            cnt, sides = out[0], out[1]
            ans = self.answers.randrange(1, cnt * sides + 1) & 0xFF if cnt and sides else 0
        elif name == 'tpov_00ec:27c1':  # (creature, id, var node): found or not; found → the node 'found'
            ans = self.answers.randrange(2)
            vseg, voff = ptrs[1]
            if ans:
                e.wb(vseg * 16 + voff, struct.pack('<HH', 0, self.found[0]))
        elif name == 'tpov_0102:12d1':  # (creature, level, class): the experience for a level, a long in DX:AX
            ans = self.answers.randrange(0x40000)
            e.uc.reg_write(UC_X86_REG_DX, ans >> 16)
            self.calls.append([name] + out + [ans])
            e.pop_ret(n, ans & 0xFFFF)
            return
        elif name == 'tpov_00ec:2c22':  # the distance: mostly near (the handlers test below 2)
            ans = self.answers.randrange(4)
        elif name == 'tpov_00ec:330e':  # (creature, var item): ranged ammunition found → the item 'item'
            ans = self.answers.randrange(2)
            vseg, voff = ptrs[1]
            if ans:
                e.wb(vseg * 16 + voff, struct.pack('<HH', 0, self.item[0]))
        elif name in ('tpov_00e2:12c9', 'tpov_00ec:29f3', 'tpov_00e2:212c'):
            ans = self.answers.randrange(2)
        if name == 'tpov_00ec:19de':  # (creature, item): the item added, by its bytes
            seg_, off_ = ptrs[1]
            out[1] = e.rb(seg_ * 16 + off_, 0x3F).hex()
        self.calls.append([name] + out + [ans])
        e.pop_ret(n, ans)

    def table(self):
        e = self.e
        e.call(BUILD)
        tab = {}
        for i in range(0, 160):
            off, seg = struct.unpack('<HH', e.rb(e.ds(TABLE + 4 * i), 4))
            if (off, seg) == (0, 0):
                tab[i] = None
                continue
            r = struct.unpack('<H', e.rb(seg * 16 + off + 2, 2))[0]
            tab[i] = ('tpov_%04x:%04x' % (seg, r), (seg, off))
        return tab


# the callouts' parameters in push (Pascal) order: b byte (pushed as a word, high byte not defined), w word, p far
# pointer (named in the log)
SIG = {
    'tpov_00e2:0000': 'pbp', 'tpov_00e2:00bd': 'bppb', 'tpov_00e2:0104': 'pbp', 'tpov_00e2:12c9': 'pbb',
    'tpov_00e2:1374': 'bb', 'tpov_00e2:13bf': 'bb', 'tpov_00e2:13e5': 'pbwbb', 'tpov_00e2:1d19': 'pwbb',
    'tpov_00e2:2039': 'pbwbbbbp', 'tpov_00e2:212c': 'pbb',
    'tpov_00ec:0987': 'pb', 'tpov_00ec:0c95': 'p', 'tpov_00ec:0ebf': 'p', 'tpov_00ec:1712': 'p', 'tpov_00ec:186d': 'pb',
    'tpov_00ec:18ef': 'pp', 'tpov_00ec:19de': 'pp', 'tpov_00ec:1e6d': 'b', 'tpov_00ec:1f07': 'wwwwbb', 'tpov_00ec:1b08': 'ppbb', 'tpov_00ec:1bef': '',
    'tpov_00ec:2601': 'pbp', 'tpov_00ec:27c1': 'pbp', 'tpov_00ec:296e': 'p', 'tpov_00ec:29f3': 'p',
    'tpov_00ec:2a17': '', 'tpov_00ec:2c22': 'pp', 'tpov_00ec:2cf6': 'p', 'tpov_00ec:330e': 'pp',
    'tpov_0102:1276': 'pb', 'tpov_0102:12d1': 'pbb', 'tpov_00aa:36ba': 'pbbb', 'tpov_00ec:1aac': 'p', 'tpov_0102:02f5': 'p', 'tpov_00aa:1845': 'p', 'tpov_0130:08d7': 'bbwbb', 'tpov_0135:0ca2': 'p',
    'tpov_0135:0cca': 'p', 'tpov_0135:0cf2': 'p',
}


def main():
    gamedir, outp = sys.argv[1], sys.argv[2]
    n = int(sys.argv[3]) if len(sys.argv) > 3 else 30
    o = Oracle(gamedir)
    e = o.e
    tab = o.table()
    o.own = 0x7C
    assert e.stubs[0x7C][0] == U7C
    out = {'table': {i: (v[0] if v else None) for i, v in tab.items()}}
    # units named by their stub segment: map to the ledger names through the OVR offset
    out['unitOf'] = {}
    # classes
    log = []
    e.trap_ovr(TRIGGER, lambda em: (log.append(em.arg(0) & 0xFF), em.pop_ret(6)))
    e.trap_ovr(RESIST, lambda em: (log.append(-1), em.pop_ret(4)))
    rp = e.alloc(REC)
    classes = {}
    for cls in range(256):
        log.clear()
        e.call(DISPATCH, [cls, rp[0], rp[1]])
        if log:
            classes[cls] = list(log)
    out['classes'] = classes
    lin = e.unit_linear(AURASET)[0]
    bits = e.rb(lin, 32)
    out['auraSet'] = [i for i in range(256) if bits[i >> 3] >> (i & 7) & 1]
    out['spellTable'] = e.rb(e.ds(0x6518), 0x1020).hex()  # DS:6518..: the handlers read DS:651B / DS:6528 + 16·spell
    out['xpTable'] = e.rb(e.ds(0x71AE), 0xC00).hex()  # DS:71AE + 0x12D·class + 4·level (the level drain)
    out['classTable'] = e.rb(e.ds(0x6DB9), 8).hex()  # DS:6DB9 + class (the level drain)
    out['itemTable'] = e.rb(e.ds(0x94DD), 0x1000).hex()  # DS:94DD + 16·type (handlers 0x42, 0x43)
    out['globalsAt'] = GLOBALS
    out['cases'] = cases(o, tab, n)
    with open(outp, 'w') as f:
        json.dump(out, f, indent=0)


def cases(o, tab, n):
    e = o.e
    global SPELL_IDS
    tbl = e.rb(e.ds(0x6518), 0x810)
    SPELL_IDS = [i for i in range(1, 0x80) if tbl[16 * i + 2] <= 2 and tbl[16 * i + 3] <= 8]
    rng = random.Random(176)
    carrier, cur, other, node, combat, var, found = (e.alloc(REC), e.alloc(REC), e.alloc(REC), e.alloc(NODE),
                                                    e.alloc(COMBAT), e.alloc(4), e.alloc(NODE))
    o.found = found
    # DS:AB3E: a far routine pointer the handlers 0x3A, 0x46, 0x72 call (bbp: id, flag, var found; it sets DS:AD3B,
    # the creature found): pointed at a trapped stub; it finds the other creature when it answers 1
    stub = e.alloc(16)
    e.wb(stub[0] * 16, b'\xcb')

    def pick(em):
        words = [em.arg(k) for k in range(0, 8, 2)][::-1]
        ans = o.answers.randrange(2)
        o.calls.append(['ds:ab3e', words[0] & 0xFF, words[1] & 0xFF, o.ptrname(words[2], words[3]), ans])
        em.wb(words[2] * 16 + words[3], bytes([ans]))
        if ans:
            em.set_dsptr(0xAD3B, other)
        em.pop_ret(8)
    e.trap_start(stub[0], 0, pick)
    o.item = item = e.alloc(0x3F)
    mark = e.heap
    out = []
    for hid in sorted(tab):
        if not tab[hid]:
            continue
        name, entry = tab[hid]
        if not name.startswith('tpov_') or e.stubs[entry[0]][0] != U7C:
            continue
        for k in range(n):
            same = k % 4 == 1
            c = bytearray(rng.randrange(256) for _ in range(REC))
            u = bytearray(rng.randrange(256) for _ in range(REC))
            t = bytearray(rng.randrange(256) for _ in range(REC))
            nd = bytearray(rng.randrange(256) for _ in range(NODE))
            nd[0] = hid
            cb = bytearray(rng.randrange(256) for _ in range(COMBAT))
            for rec in (c, u, t):
                rec[0x1A7:0x1DF] = bytes(0x38)  # no item list, nothing readied
                rec[0x143:0x147] = b'\0\0\0\0'  # no effect list (the lookup is trapped)
                rec[0x1E7:0x1EB] = struct.pack('<HH', 0, combat[0])
            cb[9:13] = struct.pack('<HH', 0, other[0])
            # the known / memorised spells 0x1E..0xAA: 0 or a spell id of PoD's table with its class 0..2 (the level
            # drain's slot count indexes a local array by the class: an out-of-table id would write past it), bit 7 the
            # memorised flag
            for rec in (c, u, t):
                for j in range(0x1E, 0xAB):
                    rec[j] = rng.choice([0, 0, rng.choice(SPELL_IDS), rng.choice(SPELL_IDS) | 0x80])
            # the party list DS:9CF2: carrier, other, then the current character when it is another record
            c[0x1E3:0x1E7] = struct.pack('<HH', 0, other[0])
            t[0x1E3:0x1E7] = struct.pack('<HH', 0, 0 if same else cur[0])
            u[0x1E3:0x1E7] = bytes(4)
            if k % 3 == 1:  # the carrier's item list (+0x1A7): the item 'item' alone, a hammer (type 6, +0x31 'y') or not
                c[0x1A7:0x1AB] = struct.pack('<HH', 0, item[0])
            for rec in (c, u, t):  # the readied weapon (+0x1AB): the item 'item' or nil
                if rng.randrange(2):
                    rec[0x1AB:0x1AF] = struct.pack('<HH', 0, item[0])
            cells = [rng.randrange(256) for _ in CELLS]
            cells[0x12:0x16] = list(struct.pack('<HH', 0, other[0]))
            # the bytes the handlers test, in their ranges most of the time: the lock (A7DB), the save type (A7E6), the
            # pending effect (A7D1), the spell (A7D5), the attack roll (A7DE); alignment, Constitution, initiative
            if k % 4 != 3:
                cells[0x0B] = rng.choice([0, 0, rng.randrange(256)])
                cells[0x16] = rng.randrange(6)
                cells[0x01] = rng.choice([0, 0x0B, 0x22, 0x35, 0x6F, rng.randrange(256)])
                cells[0x05] = rng.choice([0, rng.randrange(1, 0x80), rng.randrange(256)])
                cells[0x0E] = rng.choice([0, rng.randrange(256)])
                for rec in (c, u, t):
                    rec[0x167] = rng.randrange(9)
                    rec[0x1EF] = rng.randrange(2)
                    rec[0x1A6] = rng.randrange(0x14)
                    for j in range(7):  # the levels and old levels (the level drain 0x65 / 0x66)
                        rec[0x151 + j] = rng.choice([0, 0, rng.randrange(13)])
                        rec[0x15F + j] = rng.choice([0, rng.randrange(13)])
                    rec[0x19] = rng.choice([3, 4, 6, 7, 10, 11, 13, 14, 17, 18, 20, 21, rng.randrange(25)])
                cb[3] = rng.choice([0, rng.randrange(256)])
            mode = rng.choice([0, 5, 5, rng.randrange(256)])
            o.ptrs = {'item': item, 'carrier': carrier, 'current': carrier if same else cur, 'other': other, 'node': node,
                      'combat': combat, 'var': var, 'found': found}
            for (seg, _), data in ((carrier, c), (cur, u), (other, t), (node, nd), (combat, cb)):
                e.wb(seg * 16, data)
            e.wb(found[0] * 16, bytes(NODE))
            e.wb(var[0] * 16, struct.pack('<HH', 0, carrier[0]))
            e.set_dsptr(CURRENT, carrier if same else cur)
            for a, v in zip(CELLS, cells):
                e.set_dsb(a, v)
            e.set_dsb(MODE, mode)
            glob = [rng.randrange(16) if a == 0xA6E8 else rng.randrange(8) if a == 0xAED7 else rng.randrange(256)
                    for a in GLOBALS]
            e.set_dsptr(PARTY, carrier)
            e.set_dsptr(0xAB3E, stub)
            e.set_dsptr(0xAD3B, cur if not same else other)
            for i in range(16):
                e.set_dsptr(COMBATANTS + 4 * i, other)
            for a, v in zip(GLOBALS, glob):
                e.set_dsb(a, v)
            removed = rng.randrange(2) if k % 3 == 0 else 0
            nodeptr = item if hid == 0x7F else node  # 0x7F (tpov_007c:3294) is run with an item for its node
            o.calls = []
            o.strings = {}
            e.heap = mark
            it = bytearray(rng.randrange(256) for _ in range(0x3F))
            it[0x2A:0x2E] = b'\0\0\0\0'
            if rng.randrange(2):
                it[0x2E], it[0x31] = 6, 0x79
            e.wb(item[0] * 16, it)
            o.answers = random.Random(rng.randrange(1 << 30))
            err = None
            try:
                e.call(entry, [var[0], 0, nodeptr[0], 0, removed], limit=2_000_000)
            except Exception as x:  # noqa: BLE001
                err = str(x)
            calls, o.calls = o.calls, None

            def diff(seg, before, size):
                after = e.rb(seg * 16, size)
                return [[i, after[i]] for i in range(size) if after[i] != before[i]]
            out.append({'id': hid, 'routine': name, 'removed': removed, 'same': same, 'mode': mode,
                        'carrier': c.hex(), 'current': u.hex(), 'other': t.hex(), 'node': nd.hex(),
                        'combat': cb.hex(), 'cells': cells,
                        'cellsAfter': [e.dsb(a) for a in CELLS], 'modeAfter': e.dsb(MODE),
                        'otherAfter': o.ptrname(*e.dsptr(0xA7E2)), 'globals': glob,
                        'globalsAfter': [e.dsb(a) for a in GLOBALS],
                        'currentAfter': '%04x:%04x' % e.dsptr(CURRENT),
                        'carrierChanged': diff(carrier[0], c, REC),
                        'currentChanged': [] if same else diff(cur[0], u, REC),
                        'otherChanged': diff(other[0], t, REC), 'nodeChanged': diff(node[0], nd, NODE),
                        'combatChanged': diff(combat[0], cb, COMBAT), 'item': it.hex(),
                        'itemChanged': diff(item[0], it, 0x3F), 'calls': calls, 'error': err})
    return out


if __name__ == '__main__':
    main()
