#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: the camp's memorise routines run by the program itself (por_emu.py, unicorn, the
set-up of cotab_spell_oracle.py) on made-up characters, for GoldBox.Core's CotabMemorizeProgramTests
(docs/re/cotab-spells.md §5).

Usage (run with ``python3 -I``; needs unicorn 2.x; inputs are untrusted data):
    cotab_memorize_oracle.py GAMEDIR OUT.json [N]

Each case is one character (DS:6520) with random memorised slots (+0x1E..+0x71, pending = bit 7), slot bytes
(+300..+0x14A, signed class·5 + level) and, for the preparation time, items with random spell bytes (+0x3C..+0x3E).
Kinds:
- prep: tpov_009d:0032(creature) -> minutes (AX) and the base hours +0x72.
- reset: tpov_009d:018b(creature) -> the record after.
- count: tpov_009d:028e(level, class) for every class 0..2 and level 1..5 (and a few out-of-range pairs) -> AX.
- sort: tpov_009d:086f -> the record after.
s116 (a second generator, so the cases above keep their bytes):
- slotbox: tpov_009d:05d4, the Memorize slot box -> AL, its screen calls in order (the panel line tpov_00ed:1788:
  text, row, pause; each root:5029 print: column, row, colour, text) and :028e's word for every class 0..2, level 1..5.
- memorize: tpov_009d:0955 whole (the check :03a0 answers 1): the spell lists tpov_00af:347c (kind, mode) answered
  from the record as the program builds them (non-empty, pick: one of the listed ids, sometimes another id, or 0),
  the yes/no tpov_0104:11e4 (text, a random answer), the panel lines tpov_00ed:1788 and row-24 lines tpov_00ed:172c
  (text), the redraw tpov_00ed:2a29; the slot box, :028e, :086f, :018b run as they are -> the log, the record after.
- scribe: tpov_009d:0bab whole, the same way (the scroll test tpov_00c2:63b2 and :01ce run as they are; the lists 6
  and 3 answered from the readable items, the hidden byte +0x35 honoured) -> the log, the record and items after.
- finish: tpov_00b6:0960(var done, creature), the rest's memorise finish (the rest display :0615 and the message
  tpov_00c2:648d logged) -> AL, done after, the record after.
- finishScribe: tpov_00b6:0a22(var done, creature), the scribing finish (tpov_00c2:63b2 / :63ff run) -> AL, done,
  the record and items after.
s117 (a third generator, after the others):
- check: tpov_009d:03a0(activity) run as it is (the refusal check of Cast 1, Memorize 2, Scribe 3; 0 and 4 too) with
  the area word [DS:4FB2]+0x1CA, the status +0x195 and the in-play byte +0x196 varied -> AL and the panel line
  tpov_00ed:1788 (text, colour, mode) when it refuses.
N scales the number of cases per kind (default 1).
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cotab_spell_oracle as so  # noqa: E402

U_9D = 0x18F6E
PREP, RESET, COUNT, SORT = U_9D + 0x0032, U_9D + 0x018B, U_9D + 0x028E, U_9D + 0x086F
SPELLS = [1, 2, 3, 9, 15, 21, 23, 33, 40, 47, 51, 58, 64, 70, 81, 82, 85, 94, 99]
PAIRS = [(c, l) for c in range(3) for l in range(1, 6)] + [(0, 0), (1, 6), (3, 1), (2, 7)]
SLOTBOX, MEMORIZE, SCRIBE, CHECK = U_9D + 0x05D4, U_9D + 0x0955, U_9D + 0x0BAB, U_9D + 0x03A0
U_B6 = 0x2AD56  # tpov_00b6:0000 (GAME.OVR 0x2B6B6 = :0960)
FINISH, FINISH_SCRIBE, REST_DRAW = U_B6 + 0x0960, U_B6 + 0x0A22, U_B6 + 0x0615
LIST, PANEL, ROW24 = so.U_00AF + 0x347C, so.U_ED + 0x1788, so.U_ED + 0x172C
REDRAW, CASTMSG = so.U_ED + 0x2A29, so.U_C2 + 0x648D
PRINT = 0x5029  # root:5029(col, row, colour, 0, text far)


class MemoOracle(so.Oracle):
    def run_memo(self, case):
        e = self.e
        cur = self.build(case['creatures'])[0]
        e.set_dsptr(so.CURRENT, cur)
        k = case['kind']
        res = {}
        if k == 'prep':
            res['minutes'] = e.call(PREP, [cur[0], cur[1]])[0] & 0xFFFF
        elif k == 'reset':
            e.call(RESET, [cur[0], cur[1]])
        elif k == 'count':
            res['counts'] = [e.call(COUNT, [lvl, cls])[0] & 0xFFFF for cls, lvl in PAIRS]
        elif k == 'sort':
            e.call(SORT)
        elif k == 'slotbox':
            self.puts = []
            res['al'] = e.call(SLOTBOX)[0] & 0xFF
            res['calls'] = self.puts
            self.puts = None
            res['counts'] = [e.call(COUNT, [lvl, cls])[0] & 0xFFFF for cls, lvl in PAIRS[:15]]
        elif k in ('memorize', 'scribe'):
            self.flow = []
            self.rnd = random.Random(case['run'])
            self.cur = cur
            e.call(MEMORIZE if k == 'memorize' else SCRIBE)
            res['log'] = self.flow
        elif k in ('finish', 'finishScribe'):
            self.flow = []
            done = e.alloc(2)
            e.wb(so.lin(done), bytes([case['done']]))
            res['al'] = e.call(FINISH if k == 'finish' else FINISH_SCRIBE,
                               [cur[0], cur[1], done[0], done[1]])[0] & 0xFF
            res['done'] = e.rb(so.lin(done), 1)[0]
            res['log'] = self.flow
        elif k == 'check':
            # tpov_009d:03a0(activity) -> AL; the area word [DS:4FB2]+0x1CA, the refusal through tpov_00ed:1788
            area = e.alloc(0x400)
            e.wb(so.lin(area) + 0x1CA, struct.pack('<H', case['area']))
            e.set_dsptr(so.AREA, area)
            self.flow = []
            self.real_check = True
            try:
                res['al'] = e.call(CHECK, [case['activity']])[0] & 0xFF
            finally:
                self.real_check = False
            res['log'] = self.flow
        after = self.read_creature(cur)
        res['record'] = after['record']
        if k in ('scribe', 'finishScribe'):
            res['items'] = after['items']
        return res

    # ---- s116: the screen and list traps of the Memorize / Scribe screens ----
    def pstr(self, seg, off):
        n = self.e.rb(seg * 16 + off, 1)[0]
        return bytes(self.e.rb(seg * 16 + off + 1, n)).decode('latin-1')

    def install_screens(self, base_items):
        e = self.e
        self.base_items = base_items
        self.puts = None
        self.flow = []

        self.real_check = False

        def check(em):
            if not self.real_check:  # the "check" cases run the routine itself
                em.pop_ret(2, 1)
        e.trap_ovr(CHECK, check)

        def panel(em):
            # tpov_00ed:1788(creature far, text far, row, pause)
            entry = ['panel', self.pstr(em.arg(6), em.arg(4)), em.arg(2) & 0xFF, em.arg(0) & 0xFF]
            (self.puts if self.puts is not None else self.flow).append(entry)
            em.pop_ret(12)
        e.trap_ovr(PANEL, panel)

        def row24(em):
            self.flow.append(['row', self.pstr(em.arg(2), em.arg(0))])
            em.pop_ret(4)
        e.trap_ovr(ROW24, row24)

        def put(em):
            if self.puts is not None:
                self.puts.append(['put', em.arg(10) & 0xFF, em.arg(8) & 0xFF, em.arg(6) & 0xFF,
                                  self.pstr(em.arg(2), em.arg(0))])
            em.pop_ret(12)
        e.trap_start(0, PRINT, put)

        def redraw(em):
            self.flow.append(['redraw'])
            em.pop_ret(0)
        e.trap_ovr(REDRAW, redraw)

        def yesno(em):
            a = self.rnd.choice('YN')
            self.flow.append(['question', self.pstr(em.arg(8), em.arg(6)), a])
            em.pop_ret(10, ord(a))
        e.trap_ovr(so.YESNO, yesno)

        def spell_list(em):
            # tpov_00af:347c(var listed, var position, mode, kind): kind pushed first
            kind, mode = em.arg(10) & 0xFF, em.arg(8) & 0xFF
            cands = self.candidates(kind)
            pick = 0
            if cands and mode != 0 and self.rnd.random() < 0.85:
                pick = self.rnd.choice(cands + [self.rnd.randrange(1, 101)])
            em.wb(em.arg(2) * 16 + em.arg(0), bytes([1 if cands else 0]))
            if cands:
                em.wb(em.arg(6) * 16 + em.arg(4), bytes(2))
            self.flow.append(['list', kind, mode, 1 if cands else 0, pick])
            em.pop_ret(12, pick)
        e.trap_ovr(LIST, spell_list)

        def rest_draw(em):
            self.flow.append(['restDraw', em.arg(0) & 0xFF])
            em.pop_ret(2)
        e.trap_ovr(REST_DRAW, rest_draw)

        def cast_msg(em):
            # tpov_00c2:648d(creature far, text far, spell): the spell pushed last
            self.flow.append(['message', em.arg(0) & 0xFF, self.pstr(em.arg(4), em.arg(2))])
            em.pop_ret(10)
        e.trap_ovr(CASTMSG, cast_msg)

    def candidates(self, kind):
        """The ids the list would show, as the program builds them (only emptiness and the pick matter here)."""
        r = self.e.rb(so.lin(self.cur), so.REC)
        if kind == 5:
            return [b & 0x7F for b in r[0x1E:0x72] if b > 0x7F]
        if kind == 1:
            return [sp for sp in range(1, 101) if r[0x78 + sp]]
        if kind in (3, 6):
            out = []
            o, sg = struct.unpack('<HH', bytes(r[0x14D:0x151]))
            while (o, sg) != (0, 0):
                it = self.e.rb(sg * 16 + o, so.ITEM)
                if 11 <= self.base_items[16 * it[0x2E]] <= 13 and it[0x35] == 0:
                    for b in it[0x3C:0x3F]:
                        if (b > 0x80) if kind == 6 else (b > 0):
                            out.append(b & 0x7F)
                o, sg = struct.unpack('<HH', bytes(it[0x2A:0x2E]))
            return out
        raise ValueError('list kind %d' % kind)


def make_cases(rng, scale, classes):
    scroll_types = [t for t in range(1, 128) if 11 <= classes[t] <= 13]
    other_types = [t for t in range(1, 128) if not 11 <= classes[t] <= 13]
    cases = []
    for kind in ('prep', 'reset', 'count', 'sort'):
        for _ in range(60 * scale):
            c = so.creature(rng)
            dense = rng.random() < 0.3
            for i in range(84):
                c[0x1E + i] = rng.choice([0, rng.choice(SPELLS), rng.choice(SPELLS) | 0x80] if dense else
                                         [0, 0, 0, 0, rng.choice(SPELLS), rng.choice(SPELLS) | 0x80])
            for i in range(300, 0x14B):
                c[i] = rng.choice([0, 0, 1, 2, 3, rng.randrange(256)])
            c[0x72] = rng.randrange(256)
            items = []
            if kind == 'prep':
                for _ in range(rng.randrange(0, 4)):
                    b = bytearray(bytes.fromhex(so.item(rng)))
                    b[0x2E] = rng.choice(rng.choice([scroll_types, scroll_types, other_types]))
                    for j in range(3):
                        b[0x3C + j] = rng.choice([0, rng.choice(SPELLS), rng.choice(SPELLS) | 0x80, 0x80])
                    items.append(b.hex())
            cases.append({'kind': kind, 'creatures': [so.pack(c, [], items)],
                          'classes': {str(t): classes[t] for t in sorted({bytes.fromhex(i)[0x2E] for i in items})}})
    return cases


SCREEN_KINDS = ('slotbox', 'memorize', 'scribe', 'finish', 'finishScribe')


def make_screen_cases(rng, scale, classes):
    scroll_types = [t for t in range(1, 128) if 11 <= classes[t] <= 13]
    other_types = [t for t in range(1, 128) if not 11 <= classes[t] <= 13]
    cases = []
    for kind in SCREEN_KINDS:
        for _ in range(60 * scale):
            c = so.creature(rng)
            for i in range(84):
                c[0x1E + i] = rng.choice([0, 0, 0, 0, rng.choice(SPELLS), rng.choice(SPELLS) | 0x80,
                                          rng.randrange(1, 101) | rng.choice([0, 0x80]), rng.choice([0, 0, 0, 0x80])])
            if rng.random() < 0.08:  # every slot full: the marking's walk runs on past +0x71
                for i in range(84):
                    c[0x1E + i] = c[0x1E + i] or rng.choice(SPELLS)
            for i in range(300, 0x14B):
                c[i] = rng.choice([0, 0, 0, 1, 2, 3, rng.randrange(256)])
            if rng.random() < 0.15:
                for i in range(300, 0x14B):
                    c[i] = 0
            for sp in range(1, 101):
                c[0x78 + sp] = 1 if rng.random() < 0.15 else 0
            items = []
            if kind in ('scribe', 'finishScribe', 'memorize'):
                for _ in range(rng.randrange(0, 5)):
                    b = bytearray(bytes.fromhex(so.item(rng)))
                    b[0x2E] = rng.choice(rng.choice([scroll_types, scroll_types, scroll_types, other_types]))
                    for j in range(3):
                        sp = rng.choice(SPELLS + [rng.randrange(1, 101)])
                        b[0x3C + j] = rng.choice([0, sp, sp, sp | 0x80, 0x80])
                    b[0x35] = rng.choice([0, 0, 0, 1])
                    b[0x30] = 0xD1 + sum(1 for j in range(3) if b[0x3C + j])
                    items.append(b.hex())
            case = {'kind': kind, 'creatures': [so.pack(c, [], items)], 'run': rng.randrange(2 ** 31),
                    'classes': {str(t): classes[t] for t in sorted({bytes.fromhex(i)[0x2E] for i in items})}}
            if kind.startswith('finish'):
                case['done'] = rng.choice([0, 0, 1])
            cases.append(case)
    return cases


def main(argv):
    if len(argv) not in (3, 4):
        print(__doc__)
        return 2
    o = MemoOracle(argv[1])
    scale = int(argv[3]) if len(argv) == 4 else 1
    rng = random.Random(20261205)
    classes = list(o.e.rb(o.e.ds(0x5D10), 16 * 128))[::16]
    o.install_screens(list(o.e.rb(o.e.ds(0x5D10), 16 * 128)))
    out = []
    cases = make_cases(rng, scale, classes)
    rng2 = random.Random(20261206)
    cases += make_screen_cases(rng2, scale, classes)
    rng3 = random.Random(20261207)  # s117: the refusal check, after the others so their cases stay as they were
    for _ in range(120 * scale):
        c = so.creature(rng3, status=rng3.choice([0, 0, 0, 1, 1, 2, 3, 8, 255]), inplay=rng3.choice([1, 1, 1, 0, 2, 255]))
        cases.append({'kind': 'check', 'creatures': [so.pack(c)], 'activity': rng3.choice([1, 1, 1, 2, 3, 0, 4]),
                      'area': rng3.choice([0, 0, 0, 1, 2, 0x100, 0x8000, 0xFFFF])})
    for i, c in enumerate(cases):
        c['seed'] = o.fresh(rng2 if c['kind'] in SCREEN_KINDS else rng)
        try:
            c['result'] = o.run_memo(c)
        except Exception as x:
            raise RuntimeError('case %d kind %s: %s' % (i, c['kind'], x)) from x
        out.append(c)
    with open(argv[2], 'w') as f:
        json.dump({'source': 'GAME.OVR / START.EXE v1.3 run under unicorn (tools/scripts/cotab_memorize_oracle.py)',
                   'pairs': PAIRS, 'cases': out}, f, separators=(',', ':'))
        f.write('\n')
    print('%d cases' % len(out))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
