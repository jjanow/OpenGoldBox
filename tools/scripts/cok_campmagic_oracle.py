#!/usr/bin/env python3
"""CoK v1.2: the camp's Scribe, its finish while resting, Display and the effect timeout run by the program
(cok_oracle.py, unicorn) on random characters, for CokCampMagicProgramTests and CokCampDisplayProgramTests (lane s227 K).

    python3 -P -E cok_campmagic_oracle.py [GAMEDIR] OUT.json [N]

Kinds:
- scribe: tpov_009a:132b whole; the scroll test tpov_00ba:5728 and the reset :0640 run as they are. Trapped: the check
  :08d8 (1), the lists tpov_00a8:34ec (answered from the items by the list builder's conditions, sometimes another
  id), the yes/no tpov_00fd:177f, the lines tpov_00e6:1883 / :1827 (logged), the redraw tpov_00e6:2c17.
- finish: tpov_00af:0b71(creature, var done) with tpov_00ba:5728 / :575d and the item removal tpov_00e6:1697 real; the
  rest-time line :0764 and the message tpov_00ba:57eb logged, FreeMem silent.
- display: tpov_009a:17ae whole; the list window tpov_00fd:1368 trapped, every node's text and flag +0x29 logged.
- timeout: tpov_00af:0171(count, unit) on random effect lists; the effect removal tpov_00db:01e9 trapped: logged and
  the node unlinked.
Records and items are random bytes; the display rows hold the program's texts (private fixture only).
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu, NEXT  # noqa: E402
from cok_temple_oracle import U00A8, U00BA, U00DB, U00E6, U00FD  # noqa: E402
from por_emu import Emu, UC_X86_REG_DX  # noqa: E402

U009A, REC, ITEM = 0x1A66E, 0x199, 0x3F
FX, ITEMS, NNEXT = 0xE3, 0x143, 5
VIEW_PTR, MODE, FLAGS, COUNT = 0x4B2C, 0x4B49, 0x46B4, 0x67C  # flags: position 1 at DS:46B3 + 1
POINTERS = [(FX, 4), (ITEMS, 4), (0x147, 0x34), (NEXT, 4), (0x183, 4)]
LAST_SPELL = 0x6B


class Oracle:
    def __init__(self, game):
        self.e = e = CokEmu(game)
        self.uaf = e.stubs[0xAF][0]
        e.trap_ovr(U009A + 0x08D8, Emu.ret(2, 1))
        e.trap_ovr(U00A8 + 0x34EC, self._list)
        e.trap_ovr(U00FD + 0x177F, self._yesno)
        e.trap_ovr(U00E6 + 0x1883, self._panel)
        e.trap_ovr(U00E6 + 0x1827, self._row)
        e.trap_ovr(U00E6 + 0x2C17, self._redraw)
        e.trap_ovr(self.uaf + 0x0764, Emu.ret(2))
        e.trap_ovr(U00BA + 0x57EB, self._message)
        e.trap_ovr(U00FD + 0x1368, self._window)
        e.trap_ovr(U00FD + 0x18A1, Emu.ret(4))
        e.trap_ovr(U00DB + 0x01E9, self._remove)
        e.trap_start(0, 0x1280, Emu.ret(2))
        e.trap_start(0, 0xA69F, self._getmem)
        e.trap_start(0, 0xA6B4, Emu.ret(6))

    def _far(self, k):
        return self.e.arg(k + 2) * 16 + self.e.arg(k)

    def _pstr(self, lin):
        return bytes(self.e.rb(lin + 1, self.e.rb(lin, 1)[0])).decode('latin-1')

    def _getmem(self, e):
        seg, off = e.alloc(e.arg(0))
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(2, off)

    def _yesno(self, e):
        a = self.rng.choice('YN')
        self.log.append(['question', self._pstr(self._far(6)), a])
        e.pop_ret(10, ord(a))

    def _panel(self, e):
        self.log.append(['panel', self._pstr(self._far(4))])
        e.pop_ret(12)

    def _row(self, e):
        self.log.append(['row', self._pstr(self._far(0))])
        e.pop_ret(4)

    def _redraw(self, e):
        self.log.append(['redraw'])
        e.pop_ret(0)

    def _message(self, e):
        self.log.append(['message', e.arg(0) & 0xFF])
        e.pop_ret(10)

    def _list(self, e):
        # tpov_00a8:34ec(var listed, var position, mode, kind), kind pushed first
        kind, mode = e.arg(10) & 0xFF, e.arg(8) & 0xFF
        cands = self.candidates(kind)
        pick = 0
        if cands and mode and self.rng.random() < 0.85:
            pick = self.rng.choice(cands * 3 + [self.rng.randrange(1, LAST_SPELL + 1)])
        e.wb(self._far(0), bytes([1 if cands else 0]))
        if cands:
            e.wb(self._far(4), bytes(2))
        self.log.append(['list', kind, mode, 1 if cands else 0, pick])
        e.pop_ret(12, pick)

    def candidates(self, kind):
        order = self.e.rb(self.e.rec_lin(0) + 0x5E, 1)[0]
        out = []
        for it in self.items():
            if it[0x2E] in (0x27, 0x28) and it[0x35] & {1: 0x20, 2: 0x10}.get(order, 0) and not it[0x35] & 7:
                out += [b & 0x7F for b in it[0x3C:0x3F] if (b > 0x80 if kind == 6 else b > 0) and b & 0x7F]
        return out

    def _window(self, e):
        off, seg = e.arg(14), e.arg(16)
        rows = []
        while (off or seg) and len(rows) < 400:
            lin = seg * 16 + off
            rows.append([self._pstr(lin), e.rb(lin + 0x29, 1)[0]])
            off, seg = struct.unpack('<HH', e.rb(lin + 0x2A, 4))
        self.log.append(['window', rows])
        e.pop_ret(40, 0)

    def _remove(self, e):
        node, rec = self._far(0), self._far(6)
        who = [i for i in range(len(e.ptrs)) if e.rec_lin(i) == rec][0]
        lst = self.effect_nodes(who)
        k = lst.index(node)
        self.log.append(['remove', who, k, e.arg(4) & 0xFF])
        nxt = e.rb(node + NNEXT, 4)
        e.wb(lst[k - 1] + NNEXT if k else rec + FX, nxt)
        e.pop_ret(10)

    def effect_nodes(self, i):
        off, seg = struct.unpack('<HH', self.e.rb(self.e.rec_lin(i) + FX, 4))
        out = []
        while off or seg:
            out.append(seg * 16 + off)
            off, seg = struct.unpack('<HH', self.e.rb(out[-1] + NNEXT, 4))
        return out

    def items(self):
        off, seg = struct.unpack('<HH', self.e.rb(self.e.rec_lin(0) + ITEMS, 4))
        out = []
        while off or seg:
            b = bytearray(self.e.rb(seg * 16 + off, ITEM))
            off, seg = struct.unpack_from('<HH', b, 0x2A)
            b[0x2A:0x2E] = bytes(4)
            out.append(b)
        return out

    def link(self, head, size, at, blocks):
        prev = (0, 0)
        for b in reversed(blocks):
            p = self.e.alloc(size)
            b = bytearray(b)
            struct.pack_into('<HH', b, at, prev[1], prev[0])
            self.e.wb(p[0] * 16 + p[1], b)
            prev = p
        self.e.wb(head, struct.pack('<HH', prev[1], prev[0]))

    def record(self):
        rng = self.rng
        r = bytearray(rng.randrange(256) for _ in range(REC))
        for off, n in POINTERS:
            r[off:off + n] = bytes(n)
        name = bytes(rng.randrange(65, 91) for _ in range(rng.randrange(1, 16)))
        r[0:16] = bytes([len(name)]) + name.ljust(15, b'\0')
        r[0x5E] = rng.choice([0, 1, 1, 1, 2, 2, 2])
        for sp in range(1, LAST_SPELL + 1):
            r[0x62 + sp] = rng.random() < 0.2
        for k in range(0x11C, 0x12B):
            r[k] = rng.choice([0, 0, 1, 2, 3])
        return r

    def item(self):
        rng = self.rng
        b = bytearray(rng.randrange(256) for _ in range(ITEM))
        b[0x2E] = rng.choice([0x27, 0x27, 0x28, 0x28, 0x28, 0x26, 0x29, rng.randrange(128)])
        b[0x35] = rng.choice([0x20, 0x10, 0x30, 0x30, 0x30, 0, 0x31, 0x34])
        for j in range(3):
            sp = rng.choice([7, 9, 15, 21, 33, rng.randrange(1, LAST_SPELL + 1)])
            b[0x3C + j] = rng.choice([0, sp, sp, sp | 0x80, 0x80])
        b[0x2F] = rng.choice([99 + sum(1 for x in b[0x3C:0x3F] if x), 99 + sum(1 for x in b[0x3C:0x3F] if x), 100, 101,
                              rng.randrange(256)])
        return b

    def trial(self, kind, seed):
        self.rng = rng = random.Random(seed)
        e, self.log = self.e, []
        n = 1 if kind in ('scribe', 'finish') else rng.randrange(1, 7)
        recs = [self.record() for _ in range(n)]
        e.place([bytes(r) for r in recs])
        t = dict(kind=kind, recs=[r.hex() for r in recs])
        if n == 1 and kind in ('scribe', 'finish'):
            items = [self.item() for _ in range(rng.randrange(0, 6))]
            self.link(e.rec_lin(0) + ITEMS, ITEM, 0x2A, items)
            t['items'] = [bytes(b).hex() for b in self.items()]
        else:
            fx = []
            for i in range(n):
                ids = range(1, 0x5F) if kind == 'display' else range(1, 256)
                lst = [[rng.choice(ids), rng.choice([0, 1, 5, 9, 10, 11, 12, 20, 30, 60, rng.randrange(400), 65535])]
                       for _ in range(rng.choice([0, 1, 2, 3, 5, 8]))]
                fx.append(lst)
                self.link(e.rec_lin(i) + FX, 9, NNEXT, [struct.pack('<BH6x', *x) for x in lst])
            t['effects'] = fx
        if kind == 'scribe':
            e.call(U009A + 0x132B)
        elif kind == 'finish':
            done = e.alloc(2)
            t['done'] = rng.choice([0, 0, 1])
            e.wb(done[0] * 16 + done[1], bytes([t['done']]))
            cur = e.ptrs[0]
            t['al'] = e.call(self.uaf + 0x0B71, [cur[0], cur[1], done[0], done[1]])[0] & 0xFF
            t['doneAfter'] = e.rb(done[0] * 16 + done[1], 1)[0]
        elif kind == 'display':
            e.call(U009A + 0x17AE)
        else:
            view = e.alloc(0x800)
            e.set_dsptr(VIEW_PTR, view)
            e.wb(view[0] * 16 + view[1] + COUNT, struct.pack('<H', n))
            t['camping'] = rng.choice([0, 1, 1])
            e.set_dsb(MODE, 2 if t['camping'] else rng.choice([1, 4, 5]))
            t['flags'] = [rng.choice([0, 0, 1]) for _ in range(8)]
            e.wb(e.ds(FLAGS), bytes(t['flags']))
            t['unit'], t['count'] = rng.choice([(1, rng.randrange(1, 61)), (1, 5), (2, rng.randrange(1, 7)), (3, 1), (3, 2)])
            e.call(self.uaf + 0x0171, [t['count'], t['unit']])
            t['flagsAfter'] = list(e.rb(e.ds(FLAGS), 8))
            t['effectsAfter'] = [[list(struct.unpack('<BH', e.rb(x, 3))) for x in self.effect_nodes(i)] for i in range(n)]
        if 'items' in t:
            t['recordAfter'] = bytes(e.rb(e.rec_lin(0), REC)).hex()
            t['itemsAfter'] = [bytes(b).hex() for b in self.items()]
        t['log'] = self.log
        return t


def main():
    a = sys.argv[1:]
    n = int(a.pop()) if a and a[-1].isdigit() else 1000
    out = a.pop()
    o = Oracle(a[0] if a else None)
    trials = [o.trial(('scribe', 'finish', 'display', 'timeout')[k % 4], 0x132B0000 + k) for k in range(n)]
    with open(out, 'w') as f:
        json.dump(dict(source='cok_campmagic_oracle.py', trials=trials), f, separators=(',', ':'))
    print(len(trials), 'trials')


if __name__ == '__main__':
    main()
