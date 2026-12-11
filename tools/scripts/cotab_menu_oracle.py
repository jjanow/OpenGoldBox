#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: the turn's menu run by the program itself (por_emu.py, unicorn), for GoldBox.Core's
CotabMenuProgramTests (docs/re/cotab-fight.md "The turn menu").

Usage (run with ``python3 -I``; needs unicorn 2.x; inputs are untrusted data):
    cotab_menu_oracle.py GAMEDIR OUT.json [N]

Cases (fixed seeds), on 1-5 creatures of 0x1A6 bytes made up here (list DS:6524 linked through +0x189, combat
records through +0x18D, no items or effects):
- menu: tpov_0057:03ec(creature) with :0788 (the entries, the sets CS:0x748 / 0x768), :132f (Quick), tpov_00ed:27e4
  (end of actions), tpov_00fe:13d1 and the attacks-left recalculation tpov_008d:0dd4 (no items, no effects) run for
  real. The menu routine tpov_0104:03d8 is scripted (a word of the line it is given, space, Escape, or an extended
  key: Alt-M / Alt-Q / Alt-R / Alt-X, a cursor key, another scan code); it sets DS:72AF as the routine does. The key
  :0788 returned is logged (:0469). Trapped and logged with a scripted done: Move :0b26 (its key), View
  tpov_00af:0b70, Aim tpov_008d:3b25, Use tpov_00af:1583, Cast tpov_008d:276d, Done :1003; logged: Turn
  tpov_008d:1228, the AI tpov_005a:004b, the message tpov_00ed:172c (which of :03ec's three texts), Alt-X
  tpov_008d:48d9 (scripted result); drawing and delays return at once.
- move: tpov_0057:0b26(done, key, creature) on its own, with the key :03ec passes (0x20 for M, or a cursor key) and
  the cost table DS:26A4 from the program. Scripted: the menu routine (cursor keys, Return, Escape, others), the probe
  tpov_0121:0d04 (ground, slot), the flee question tpov_0104:11e4 (Y / N), the flee tpov_008d:0d1b (its end of actions, result 1), the
  put-back tpov_0121:115a (result), the attack by moving :0f03 (done, or left alone), the free attacks
  tpov_008d:0954 and the move tpov_008d:0748 (in play, movement after). tpov_0121:0b3f writes the facing +9 (the
  rest of it draws); tpov_00e3:0e47 logged; tpov_00ed:0bdb (helpless) runs for real (no effects: never).
- done: Done :1003 with :11fa, Guard tpov_00ed:2833, the end of actions, the bandage and the weapon tests run for
  real, the menu routine scripted; the mover forced to flee (combat +0x10 = 1) in about 30% (s162: Guard has no such
  test, SotSB's tpov_0151:2e3b has).
Out: the logs, the records and combat records after, DS:75F4, done. The output goes in tests/fixtures-private/cotab.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_BP, UC_X86_REG_SS  # noqa: E402

REC = 0x1A6
COMBAT = 0x16
UNIT57 = 0xA558
MENU, MENU_KEY, MOVE, ATTACK_MOVE, DONE = 0xA944, 0xA9C1, 0xB07E, 0xB45B, 0xB55B
MENU_READ, MENU_CLEAR, YESNO = 0x3C465, 0x3C87B, 0x3D271
VIEW, USE, AIM, CAST, TURN, ALTX = 0x27BCD, 0x285E0, 0x16E8D, 0x15AD5, 0x14590, 0x17C41
FLEE, FREE_ATTACKS, MOVE_ONE, AI, CAST_BEGUN = 0x14083, 0x13CBC, 0x13AB0, 0xBA86, 0x2F296
DRAW_1356, POS_X, POS_Y, FACE, PROBE, PLACE, SLOT, DRAW_0572, DRAW_09DD = (
    0x41392, 0x40C6E, 0x40C96, 0x40B7B, 0x40D40, 0x41196, 0x40CE6, 0x405AE, 0x40A19)
PANEL, MESSAGE, REDRAW, TERRAIN, BANDAGED = 0x380D2, 0x38DD1, 0x3A465, 0x35E69, 0x38E2D
LIST, ZONE, QUICK_MAGIC, EXTENDED, SLOTS, COSTS, SPEED = 0x6524, 0x4FB2, 0x75F4, 0x72AF, 0x6D4F, 0x26A4, 0x4FC2
# :03ec's three message texts (Alt-M on / off, Alt-X refused), Pascal strings in the unit
TEXTS = {0x3C7: 'magicOn', 0x3D0: 'magicOff', 0x3DA: 'doesNotWork'}
SCANS = [0x48, 0x49, 0x4D, 0x51, 0x50, 0x4F, 0x4B, 0x47]


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            self.ovr = f.read()
        self.e = Emu(exe, self.ovr)
        self.texts = {}
        for off, name in TEXTS.items():
            n = self.ovr[UNIT57 + off]
            self.texts[self.ovr[UNIT57 + off + 1:UNIT57 + off + 1 + n]] = name
        self.ptrs = []
        self.st = {}

    @staticmethod
    def lin(p):
        return p[0] * 16 + p[1]

    def combat(self, p):
        o, s = struct.unpack('<HH', self.e.rb(self.lin(p) + 0x18D, 4))
        return s * 16 + o

    def index(self, seg, off):
        return self.ptrs.index((seg, off)) if (seg, off) in self.ptrs else -1

    def log(self, *x):
        self.st['log'].append(list(x))

    def build(self, records, combats):
        e = self.e
        e.reset_heap()
        self.ptrs = [e.alloc(REC) for _ in records]
        for i, (p, r, cb) in enumerate(zip(self.ptrs, records, combats)):
            r = bytearray(r)
            nxt = self.ptrs[i + 1] if i + 1 < len(self.ptrs) else (0, 0)
            r[0x189:0x18D] = struct.pack('<HH', nxt[1], nxt[0])
            c = e.alloc(0x20)
            r[0x18D:0x191] = struct.pack('<HH', c[1], c[0])
            e.wb(self.lin(p), bytes(r))
            e.wb(self.lin(c), cb)
        head = self.ptrs[0]
        e.set_dsptr(LIST, head)

    def after(self):
        e = self.e
        return ([e.rb(self.lin(p), REC).hex() for p in self.ptrs],
                [e.rb(self.combat(p), COMBAT).hex() for p in self.ptrs])

    # ---- traps ----
    def ret(self, a, nbytes, ax=None):
        self.e.trap_ovr(a, Emu.ret(nbytes, ax))

    def message(self, em):
        sg, off = em.arg(2), em.arg(0)
        n = em.rb(sg * 16 + off)[0]
        self.log('msg', self.texts.get(em.rb(sg * 16 + off + 1, n), 'other'))
        em.pop_ret(4)

    def common(self):
        e = self.e
        for a, n in ((MENU_CLEAR, 0), (DRAW_1356, 8), (PANEL, 4), (REDRAW, 0), (DRAW_0572, 6), (DRAW_09DD, 8)):
            self.ret(a, n)
        e.trap_start(0, 0x6952, Emu.ret(0))
        e.trap_start(0, 0x868C, Emu.ret(2))
        e.trap_start(0, 0x17FD, Emu.ret(8))
        e.trap_ovr(MESSAGE, self.message)


def random_record(rnd, actor):
    r = bytearray(REC)
    r[0] = 4
    r[1:5] = b'NAME'
    r[0x195] = rnd.choice([0, 0, 0, 4, 5, 6])
    r[0x196] = 1 if rnd.random() < 0.9 else 0
    r[0x197] = rnd.choice([0, 0, 1])
    r[0x198] = rnd.choice([0, 1])
    r[0xF7] = rnd.choice([0, 0x7F, 0x80, 0xFF, rnd.randrange(256)])
    if actor:
        r[0x196] = 1 if rnd.random() < 0.92 else 0
        r[0x14C] = rnd.choice([0, 0, 1, 3])
        r[0x109] = rnd.choice([0, 0, 0, 1, 5, 0x80])
        r[0x111] = rnd.choice([0, 0, 3, 0x80])
        r[0x74] = rnd.choice([7, 7, 1])
        for j in range(1, 7):
            r[0x109 + j] = rnd.choice([0, 0, 0, 2, 9])
        r[0xE6] = rnd.choice([0, 1, 4, 8, 12])
        for j in range(84):
            if rnd.random() < 0.02:
                r[0x1E + j] = rnd.choice([1, 5, 0x85])
    return bytes(r)


def random_combat(rnd):
    b = bytearray(COMBAT)
    b[1] = rnd.choice([0, 1])
    b[3] = rnd.choice([5, 10, 20])
    b[6] = rnd.choice([0, 1, 2, 3, 6, 12, 24])
    b[9] = rnd.randrange(8)
    b[0x11] = rnd.choice([0, 0, 1])
    return b


def menu_cases(o, rnd, n):
    e = o.e
    o.common()
    st = o.st

    def menu(em):
        sg, off = em.arg(16), em.arg(14)
        line = em.rb(sg * 16 + off + 1, em.rb(sg * 16 + off)[0]).decode('latin-1')
        words = [w for w in line.split() if w[:1].isalpha()]
        r = st['rnd']
        x = r.random()
        if st['menus'] >= 12:
            key, ext = ord('Q'), 0
            if 'Quick' not in line and 'QUICK' not in line.upper():
                key = 0x10
                ext = 1
        elif x < 0.5 and words:
            key, ext = ord(r.choice(words)[0].upper()), 0
        elif x < 0.6:
            key, ext = r.choice([(0x20, 0), (0, 0)])
        elif x < 0.85:
            key, ext = r.choice([(0x32, 1), (0x10, 1), (0x13, 1), (0x2D, 1), (0x20, 1), (0x37, 1), (0x3B, 1)])
        else:
            key, ext = r.choice(SCANS), 1
        st['menus'] += 1
        o.log('menu', line, key, ext)
        em.wb(em.arg(2) * 16 + em.arg(0), [ext])
        em.set_dsb(EXTENDED, ext)
        em.pop_ret(22, key)

    def key(em):
        bp = em.uc.reg_read(UC_X86_REG_BP)
        o.log('key', em.rb(em.uc.reg_read(UC_X86_REG_SS) * 16 + bp - 1)[0], em.dsb(EXTENDED))

    def sub(name, nbytes, at, with_key=False):
        def f(em):
            d = 1 if st['subs'] >= 5 else st['rnd'].choice([0, 1])
            st['subs'] += 1
            entry = ['sub', name, d] + ([em.arg(4) & 0xFF] if with_key else [])
            st['log'].append(entry)
            em.wb(em.arg(at + 2) * 16 + em.arg(at), [d])
            em.pop_ret(nbytes)
        return f

    def note(name, nbytes, ax=None):
        def f(em):
            o.log('call', name)
            em.pop_ret(nbytes, ax)
        return f

    def altx(em):
        r = st['rnd'].choice([0, 1])
        o.log('call', 'altX', r)
        em.pop_ret(0, r)

    e.trap_ovr(MENU_READ, menu)
    e.trap_ovr(MENU_KEY, key)
    e.trap_ovr(MOVE, sub('move', 10, 0, True))
    e.trap_ovr(VIEW, sub('view', 4, 0))
    e.trap_ovr(USE, sub('use', 4, 0))
    e.trap_ovr(AIM, sub('aim', 20, 4))
    e.trap_ovr(CAST, sub('cast', 8, 0))
    e.trap_ovr(DONE, sub('done', 8, 0))
    e.trap_ovr(TURN, note('turn', 4))
    e.trap_ovr(AI, note('ai', 4))
    e.trap_ovr(CAST_BEGUN, note('castBegun', 10))
    e.trap_ovr(ALTX, altx)
    out = []
    for _ in range(n):
        k = rnd.randint(1, 5)
        recs = [random_record(rnd, j == 0) for j in range(k)]
        cbs = [random_combat(rnd) for _ in range(k)]
        o.build(recs, cbs)
        # a remembered target (+0x0A) for Quick: another creature or none
        for j, p in enumerate(o.ptrs):
            t = rnd.choice([None] + list(range(k)))
            if t is not None:
                tp = o.ptrs[t]
                e.wb(o.combat(p) + 0x0A, struct.pack('<HH', tp[1], tp[0]))
        targets = []
        for p in o.ptrs:
            to, ts = struct.unpack('<HH', e.rb(o.combat(p) + 0x0A, 4))
            targets.append(o.index(ts, to) if (to, ts) != (0, 0) else None)
        zone = e.alloc(0x800)
        e.set_dsptr(ZONE, zone)
        nomagic = rnd.choice([0, 0, 0, 1])
        e.wb(o.lin(zone) + 0x1CA, struct.pack('<H', nomagic))
        quick = rnd.choice([0, 1])
        e.set_dsb(QUICK_MAGIC, quick)
        e.set_dsb(EXTENDED, 0)
        st.update(rnd=random.Random(rnd.getrandbits(32)), log=[], menus=0, subs=0)
        e.call(MENU, list(o.ptrs[0]))
        after, after_combat = o.after()
        out.append({'creatures': [r.hex() for r in recs], 'combat': [bytes(b).hex() for b in cbs],
                    'targets': targets, 'noMagic': nomagic, 'quickMagic': quick, 'log': list(st['log']),
                    'quickMagicAfter': e.dsb(QUICK_MAGIC), 'after': after, 'afterCombat': after_combat})
    return out


def move_cases(o, rnd, n):
    e = o.e
    o.common()
    st = o.st

    def menu(em):
        r = st['rnd']
        x = r.random()
        if st['reads'] >= 14:
            key, ext = 0x0D, 0
        elif x < 0.7:
            key, ext = r.choice(SCANS), 1
        elif x < 0.8:
            key, ext = 0x0D, 0
        elif x < 0.88:
            key, ext = 0, 0
        else:
            key, ext = r.choice([(0x20, 1), (0x37, 1), (0x20, 0), (ord('X'), 0)])
        st['reads'] += 1
        o.log('key', key, ext)
        em.wb(em.arg(2) * 16 + em.arg(0), [ext])
        em.set_dsb(EXTENDED, ext)
        em.pop_ret(22, key)

    def face(em):
        d = em.arg(4) & 0xFF
        p = (em.arg(8), em.arg(6))
        e.wb(o.combat(p) + 9, [d])  # tpov_0121:0b3f's one store (the rest draws)
        em.pop_ret(10)

    def probe(em):
        r = st['rnd']
        d = em.arg(16) & 0xFF
        others = list(range(1, len(o.ptrs)))
        x = r.random()
        slot, ground = 0, r.choice(st['grounds'])
        if x < 0.15 and others:
            t = r.choice(others)
            slot = 2 + t
            tp = o.ptrs[t]
            e.wb(e.ds(SLOTS + 4 * slot), struct.pack('<HH', tp[1], tp[0]))
        elif x < 0.25:
            ground = 0
        for at, v in ((0, 0), (4, 0), (8, ground), (12, slot)):
            e.wb(em.arg(at + 2) * 16 + em.arg(at), [v])
        o.log('look', d, ground, slot)
        em.pop_ret(22)

    def attack(em):
        r = st['rnd'].choice([None, 0, 1])
        who = o.index(em.arg(6), em.arg(4))
        o.log('attack', who, r)
        if r is not None:
            e.wb(em.arg(2) * 16 + em.arg(0), [r])
        em.pop_ret(12)

    def yesno(em):
        a = st['rnd'].choice([ord('Y'), ord('N')])
        o.log('flee?', a)
        em.pop_ret(10, a)

    def flee(em):
        # tpov_008d:0d1b ends with tpov_00ed:27e4 on every path and returns its 1: its stores (combat +0, +3, +6, +7)
        # made here, the rest (the escape roll, the status, the messages) left out
        p = (em.arg(2), em.arg(0))
        cb = o.combat(p)
        for b in (0, 3, 6, 7):
            e.wb(cb + b, [0])
        o.log('flee')
        em.pop_ret(4, 1)

    def place(em):
        r = st['rnd'].choice([0, 1, 1])
        o.log('place', r)
        em.pop_ret(10, r)

    def free(em):
        p = (em.arg(4), em.arg(2))
        if st['rnd'].random() < 0.1:
            e.wb(o.lin(p) + 0x196, [0])
        o.log('free', em.arg(0) & 0xFF, e.rb(o.lin(p) + 0x196)[0])
        em.pop_ret(6)

    def move_one(em):
        r = st['rnd']
        p = (em.arg(4), em.arg(2))
        cb = o.combat(p)
        mv = e.rb(cb + 6)[0]
        cost = 3 if em.arg(0) & 1 else 2
        mv = 0 if cost > mv else mv - cost
        if r.random() < 0.05:
            e.wb(o.lin(p) + 0x196, [0])
        e.wb(cb + 6, [mv])
        o.log('moveOne', em.arg(0) & 0xFF, mv, e.rb(o.lin(p) + 0x196)[0])
        em.pop_ret(6)

    e.trap_ovr(MENU_READ, menu)
    e.trap_ovr(FACE, face)
    e.trap_ovr(PROBE, probe)
    e.trap_ovr(ATTACK_MOVE, attack)
    e.trap_ovr(YESNO, yesno)
    e.trap_ovr(FLEE, flee)
    e.trap_ovr(PLACE, place)
    e.trap_ovr(FREE_ATTACKS, free)
    e.trap_ovr(MOVE_ONE, move_one)
    e.trap_ovr(POS_X, Emu.ret(4, 10))
    e.trap_ovr(POS_Y, Emu.ret(4, 7))
    e.trap_ovr(SLOT, Emu.ret(4, 1))
    e.trap_ovr(TERRAIN, lambda em: (o.log('terrain'), em.pop_ret(6)))
    costs = [e.rb(e.ds(COSTS + 4 * g))[0] for g in range(256)]
    grounds = [g for g in range(1, 0x42) if costs[g]] + [g for g in range(1, 0x42) if costs[g] == 0xFF]
    out = []
    for _ in range(n):
        k = rnd.randint(1, 4)
        recs = [random_record(rnd, j == 0) for j in range(k)]
        recs[0] = recs[0][:0x196] + b'\x01' + recs[0][0x197:]
        cbs = [random_combat(rnd) for _ in range(k)]
        cbs[0][6] = rnd.choice([0, 1, 2, 3, 4, 6, 9, 12, 18, 24])
        o.build(recs, cbs)
        first = rnd.choice([0x20, 0x20] + SCANS)
        st.update(rnd=random.Random(rnd.getrandbits(32)), log=[], reads=0, grounds=grounds)
        done = e.alloc(16)
        e.wb(o.lin(done), [0xEE])
        e.call(MOVE, [*o.ptrs[0], first, *done])
        after, after_combat = o.after()
        out.append({'creatures': [r.hex() for r in recs], 'combat': [bytes(b).hex() for b in cbs], 'first': first,
                    'log': list(st['log']), 'done': e.rb(o.lin(done))[0], 'after': after,
                    'afterCombat': after_combat})
    return out, costs[:0x42]


def done_cases(o, rnd, n):
    e = o.e
    o.common()
    st = o.st

    def menu(em):
        sg, off = em.arg(16), em.arg(14)
        line = em.rb(sg * 16 + off + 1, em.rb(sg * 16 + off)[0]).decode('latin-1')
        words = [w for w in line.split() if w[:1].isalpha()]
        r = st['rnd']
        if st['reads'] >= 10:
            key = ord('E')
        elif r.random() < 0.1:
            key = 0
        else:
            key = ord(r.choice(words)[0].upper())
        st['reads'] += 1
        o.log('menu', line, key)
        em.wb(em.arg(2) * 16 + em.arg(0), [0])
        em.set_dsb(EXTENDED, 0)
        em.pop_ret(22, key)

    def bandaged(em):
        o.log('bandaged', o.index(em.arg(10), em.arg(8)))
        em.pop_ret(12)

    e.trap_ovr(MENU_READ, menu)
    e.trap_ovr(BANDAGED, bandaged)
    out = []
    flee = random.Random(0x2833)    # s162: its own draws, so the cases keep theirs
    for _ in range(n):
        k = rnd.randint(1, 5)
        recs = [random_record(rnd, j == 0) for j in range(k)]
        cbs = [random_combat(rnd) for _ in range(k)]
        for cb in cbs:
            cb[0x13] = rnd.choice([0, 0, 1])
        # the mover forced to flee (+0x10): Guard tpov_00ed:2833 does not test it (SotSB's tpov_0151:2e3b does)
        cbs[0][0x10] = 1 if flee.random() < 0.3 else 0
        o.build(recs, cbs)
        speed = rnd.choice([0, 1, 4, 8, 9])
        e.set_dsb(SPEED, speed)
        st.update(rnd=random.Random(rnd.getrandbits(32)), log=[], reads=0)
        done = e.alloc(16)
        e.wb(o.lin(done), [0xEE])
        e.call(DONE, [*o.ptrs[0], *done])
        after, after_combat = o.after()
        out.append({'creatures': [r.hex() for r in recs], 'combat': [bytes(b).hex() for b in cbs], 'speed': speed,
                    'log': list(st['log']), 'done': e.rb(o.lin(done))[0], 'speedAfter': e.dsb(SPEED),
                    'after': after, 'afterCombat': after_combat})
    return out


def keys_cases(o):
    """tpov_0104:03d8 run for real (ReadKey root:6812 / KeyPressed root:86eb fed, the clock root:5668 and the prompt
    root:5029 trapped) on one BIOS key, then Return: the key returned and its extended flag."""
    e = o.e
    feed = []
    e.trap_start(0, 0x86EB, lambda em: em.pop_ret(0, 1 if feed else 0))
    e.trap_start(0, 0x6812, lambda em: em.pop_ret(0, feed.pop(0)))
    e.trap_start(0, 0x5668, Emu.ret(0, 0))
    e.trap_start(0, 0x5029, Emu.ret(10))
    bios = [(ord(c), 0) for c in '0123456789\\-=,.;mqxz '] + [(0, s) for s in SCANS + [0x10, 0x13, 0x2D, 0x32, 0x3B]]
    out = []
    for ascii_, scan in bios:
        feed[:] = ([0, scan] if ascii_ == 0 else [ascii_]) + [0x0D]
        e.reset_heap()
        e.set_dsptr(ZONE, e.alloc(0x800))
        e.set_dsb(0x4FD3, 5)
        e.set_dsb(0x7247, 0)
        e.set_dsw(0x72B0, 0)
        e.set_dsw(0x72B2, 0)
        e.set_dsb(0x72AE, 1)
        line, prompt, ext = e.alloc(64), e.alloc(64), e.alloc(16)
        b = b'Move View Aim Quick Done'
        e.wb(o.lin(line), bytes([len(b)]) + b)
        ax, _ = e.call(MENU_READ, [prompt[0], 0, line[0], 0, 0xD, 10, 0xF, 1, 0, ext[0], 0])
        out.append({'ascii': ascii_, 'scan': scan, 'key': ax & 0xFF, 'extended': e.rb(o.lin(ext))[0],
                    'flag': e.dsb(EXTENDED), 'left': len(feed)})
    return out


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 400
    menu = menu_cases(Oracle(gamedir), random.Random(0x03EC), count)
    move, costs = move_cases(Oracle(gamedir), random.Random(0x0B26), count)
    done = done_cases(Oracle(gamedir), random.Random(0x1003), count)
    keys = keys_cases(Oracle(gamedir))
    with open(out, 'w') as f:
        json.dump({'source': 'GAME.OVR / START.EXE v1.3 run under unicorn (tools/scripts/cotab_menu_oracle.py)',
                   'costs': costs, 'menu': menu, 'move': move, 'done': done, 'keys': keys}, f, separators=(',', ':'))
    print('menu %d, move %d, done %d, keys %d' % (len(menu), len(move), len(done), len(keys)))


if __name__ == '__main__':
    main()
